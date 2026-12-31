using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using movimientos.app.core.Core.Dtos;
using movimientos.app.core.Infrastructure.Interface;

namespace movimientos.app.core.Infrastructure
{
    public class BackupRepository : IBackupRepository
    {
        private readonly string _connectionString;

        public BackupRepository(IOptions<ConnectionString> connectionString)
        {
            _connectionString = connectionString.Value.Connection
                ?? throw new InvalidOperationException("La cadena de conexión no está configurada.");
        }

        public async Task<string> GetDatabaseNameAsync(CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand("SELECT DB_NAME()", connection);
            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result?.ToString() ?? "FinanzasDB";
        }

        public async Task<IReadOnlyList<BackupTableDataDto>> GetAllTablesWithDataAsync(CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var tables = await GetUserTablesAsync(connection, cancellationToken);
            var foreignKeys = await GetForeignKeysAsync(connection, cancellationToken);
            var orderedTables = SortTablesByDependencies(tables, foreignKeys);

            var result = new List<BackupTableDataDto>(orderedTables.Count);

            foreach (var table in orderedTables)
            {
                var columns = await GetColumnsAsync(connection, table.ObjectId, cancellationToken);
                var insertableColumns = columns
                    .Where(c => !c.IsComputed && !IsRowVersionType(c.DataType))
                    .ToList();

                var rows = insertableColumns.Count > 0
                    ? await ReadTableRowsAsync(connection, table.SchemaName, table.TableName, insertableColumns, cancellationToken)
                    : new List<Dictionary<string, object?>>();

                var selfReferences = foreignKeys
                    .Where(fk => fk.ChildObjectId == table.ObjectId && fk.ParentObjectId == table.ObjectId)
                    .ToList();

                if (selfReferences.Count > 0 && rows.Count > 1)
                {
                    rows = SortSelfReferencingRows(rows, selfReferences[0].ChildColumnName, selfReferences[0].ParentColumnName);
                }

                result.Add(new BackupTableDataDto
                {
                    SchemaName = table.SchemaName,
                    TableName = table.TableName,
                    Columns = insertableColumns,
                    Rows = rows
                });
            }

            return result;
        }

        private static async Task<List<TableRef>> GetUserTablesAsync(SqlConnection connection, CancellationToken cancellationToken)
        {
            const string sql = @"
                SELECT s.name AS SchemaName, t.name AS TableName, t.object_id AS ObjectId
                FROM sys.tables t
                INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
                WHERE t.is_ms_shipped = 0
                  AND t.name <> 'sysdiagrams'
                ORDER BY s.name, t.name;";

            var tables = new List<TableRef>();
            await using var command = new SqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                tables.Add(new TableRef(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetInt32(2)));
            }

            return tables;
        }

        private static async Task<List<ForeignKeyRef>> GetForeignKeysAsync(SqlConnection connection, CancellationToken cancellationToken)
        {
            const string sql = @"
                SELECT
                    fk.parent_object_id AS ChildObjectId,
                    cp.name AS ChildColumnName,
                    fk.referenced_object_id AS ParentObjectId,
                    cr.name AS ParentColumnName
                FROM sys.foreign_keys fk
                INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                INNER JOIN sys.columns cp ON fkc.parent_object_id = cp.object_id AND fkc.parent_column_id = cp.column_id
                INNER JOIN sys.columns cr ON fkc.referenced_object_id = cr.object_id AND fkc.referenced_column_id = cr.column_id;";

            var fks = new List<ForeignKeyRef>();
            await using var command = new SqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                fks.Add(new ForeignKeyRef(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetInt32(2),
                    reader.GetString(3)));
            }

            return fks;
        }

        private static async Task<List<BackupColumnMetadataDto>> GetColumnsAsync(
            SqlConnection connection,
            int objectId,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                SELECT
                    c.name AS ColumnName,
                    ty.name AS DataType,
                    c.is_identity AS IsIdentity,
                    c.is_computed AS IsComputed,
                    c.is_nullable AS IsNullable
                FROM sys.columns c
                INNER JOIN sys.types ty ON c.user_type_id = ty.user_type_id
                WHERE c.object_id = @ObjectId
                ORDER BY c.column_id;";

            var columns = new List<BackupColumnMetadataDto>();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.AddWithValue("@ObjectId", objectId);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                columns.Add(new BackupColumnMetadataDto
                {
                    ColumnName = reader.GetString(0),
                    DataType = reader.GetString(1),
                    IsIdentity = reader.GetBoolean(2),
                    IsComputed = reader.GetBoolean(3),
                    IsNullable = reader.GetBoolean(4)
                });
            }

            return columns;
        }

        private static async Task<List<Dictionary<string, object?>>> ReadTableRowsAsync(
            SqlConnection connection,
            string schemaName,
            string tableName,
            IReadOnlyList<BackupColumnMetadataDto> columns,
            CancellationToken cancellationToken)
        {
            var columnList = string.Join(", ", columns.Select(c => EscapeIdentifier(c.ColumnName)));
            var orderByColumn = columns.FirstOrDefault(c => c.IsIdentity)?.ColumnName ?? columns[0].ColumnName;
            var sql = $"SELECT {columnList} FROM {EscapeIdentifier(schemaName)}.{EscapeIdentifier(tableName)} ORDER BY {EscapeIdentifier(orderByColumn)};";

            var rows = new List<Dictionary<string, object?>>();
            await using var command = new SqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var row = new Dictionary<string, object?>(columns.Count, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < columns.Count; i++)
                {
                    row[columns[i].ColumnName] = await reader.IsDBNullAsync(i, cancellationToken)
                        ? null
                        : reader.GetValue(i);
                }
                rows.Add(row);
            }

            return rows;
        }

        private static List<TableRef> SortTablesByDependencies(List<TableRef> tables, List<ForeignKeyRef> foreignKeys)
        {
            var tableById = tables.ToDictionary(t => t.ObjectId);
            var inDegree = tables.ToDictionary(t => t.ObjectId, _ => 0);
            var dependents = tables.ToDictionary(t => t.ObjectId, _ => new HashSet<int>());

            foreach (var fk in foreignKeys)
            {
                if (fk.ChildObjectId == fk.ParentObjectId)
                {
                    continue;
                }

                if (!tableById.ContainsKey(fk.ChildObjectId) || !tableById.ContainsKey(fk.ParentObjectId))
                {
                    continue;
                }

                if (dependents[fk.ParentObjectId].Add(fk.ChildObjectId))
                {
                    inDegree[fk.ChildObjectId]++;
                }
            }

            var queue = new Queue<int>(tables.Where(t => inDegree[t.ObjectId] == 0).Select(t => t.ObjectId));
            var sorted = new List<TableRef>(tables.Count);

            while (queue.Count > 0)
            {
                var currentId = queue.Dequeue();
                sorted.Add(tableById[currentId]);

                foreach (var childId in dependents[currentId])
                {
                    inDegree[childId]--;
                    if (inDegree[childId] == 0)
                    {
                        queue.Enqueue(childId);
                    }
                }
            }

            // Append any remaining tables if a circular dependency exists
            if (sorted.Count < tables.Count)
            {
                var visited = sorted.Select(t => t.ObjectId).ToHashSet();
                sorted.AddRange(tables.Where(t => !visited.Contains(t.ObjectId)));
            }

            return sorted;
        }

        private static List<Dictionary<string, object?>> SortSelfReferencingRows(
            List<Dictionary<string, object?>> rows,
            string fkColumn,
            string pkColumn)
        {
            var ordered = new List<Dictionary<string, object?>>(rows.Count);
            var insertedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var remaining = new List<Dictionary<string, object?>>(rows);

            while (remaining.Count > 0)
            {
                var nextRound = new List<Dictionary<string, object?>>();
                var progressed = false;

                foreach (var row in remaining)
                {
                    row.TryGetValue(fkColumn, out var parentKeyObj);
                    var parentKey = parentKeyObj?.ToString();

                    if (parentKeyObj is null || insertedKeys.Contains(parentKey!))
                    {
                        ordered.Add(row);
                        if (row.TryGetValue(pkColumn, out var pkObj) && pkObj is not null)
                        {
                            insertedKeys.Add(pkObj.ToString()!);
                        }
                        progressed = true;
                    }
                    else
                    {
                        nextRound.Add(row);
                    }
                }

                if (!progressed)
                {
                    // Cycle or orphan reference: append remaining rows to avoid data loss
                    ordered.AddRange(nextRound);
                    break;
                }

                remaining = nextRound;
            }

            return ordered;
        }

        private static bool IsRowVersionType(string dataType)
        {
            return dataType.Equals("timestamp", StringComparison.OrdinalIgnoreCase)
                || dataType.Equals("rowversion", StringComparison.OrdinalIgnoreCase);
        }

        private static string EscapeIdentifier(string identifier)
        {
            return $"[{identifier.Replace("]", "]]")}]";
        }

        private sealed record TableRef(string SchemaName, string TableName, int ObjectId);
        private sealed record ForeignKeyRef(int ChildObjectId, string ChildColumnName, int ParentObjectId, string ParentColumnName);
    }
}
