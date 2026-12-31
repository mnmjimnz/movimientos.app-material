using System.Globalization;
using System.Text;
using movimientos.app.core.Core.Dtos;
using movimientos.app.core.Infrastructure.Interface;

namespace movimientos.app.core.Infrastructure
{
    public class BackupService : IBackupService
    {
        private readonly IBackupRepository _backupRepository;

        public BackupService(IBackupRepository backupRepository)
        {
            _backupRepository = backupRepository;
        }

        public async Task<BackupScriptDto> GenerateSqlBackupAsync(string origin = "manual", CancellationToken cancellationToken = default)
        {
            var generatedAt = DateTime.Now;
            var databaseName = await _backupRepository.GetDatabaseNameAsync(cancellationToken);
            var tables = await _backupRepository.GetAllTablesWithDataAsync(cancellationToken);

            var totalRows = tables.Sum(t => t.Rows.Count);
            var safeDbName = SanitizeFileNamePart(databaseName);
            var safeOrigin = SanitizeFileNamePart(origin);
            var fileName = $"backup_{safeDbName}_{generatedAt:yyyyMMdd_HHmmss_fff}_{safeOrigin}.sql";

            var sb = new StringBuilder();
            AppendHeader(sb, databaseName, generatedAt, origin, tables.Count, totalRows);

            sb.AppendLine("SET NOCOUNT ON;");
            sb.AppendLine("SET XACT_ABORT ON;");
            sb.AppendLine("BEGIN TRANSACTION;");
            sb.AppendLine();

            foreach (var table in tables)
            {
                AppendTableScript(sb, table);
            }

            sb.AppendLine("COMMIT TRANSACTION;");

            return new BackupScriptDto
            {
                DatabaseName = databaseName,
                FileName = fileName,
                SqlContent = sb.ToString(),
                TotalTables = tables.Count,
                TotalRows = totalRows,
                GeneratedAt = generatedAt
            };
        }

        private static void AppendHeader(
            StringBuilder sb,
            string databaseName,
            DateTime generatedAt,
            string origin,
            int totalTables,
            int totalRows)
        {
            sb.AppendLine("-- =============================================================================");
            sb.AppendLine($"-- Backup SQL de datos - Base de datos: {databaseName}");
            sb.AppendLine($"-- Fecha de generación: {generatedAt:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"-- Origen: {origin}");
            sb.AppendLine($"-- Tablas incluidas: {totalTables} | Total de registros: {totalRows}");
            sb.AppendLine("-- =============================================================================");
            sb.AppendLine($"-- USE {EscapeIdentifier(databaseName)};");
            sb.AppendLine();
        }

        private static void AppendTableScript(StringBuilder sb, BackupTableDataDto table)
        {
            var fullTableName = $"{EscapeIdentifier(table.SchemaName)}.{EscapeIdentifier(table.TableName)}";
            sb.AppendLine($"-- -----------------------------------------------------------------------------");
            sb.AppendLine($"-- Tabla: {fullTableName} ({table.Rows.Count} registros)");
            sb.AppendLine($"-- -----------------------------------------------------------------------------");

            if (table.Rows.Count == 0 || table.Columns.Count == 0)
            {
                sb.AppendLine("-- (Sin registros para respaldar)");
                sb.AppendLine();
                return;
            }

            var hasIdentity = table.Columns.Any(c => c.IsIdentity);
            var columnList = string.Join(", ", table.Columns.Select(c => EscapeIdentifier(c.ColumnName)));

            if (hasIdentity)
            {
                sb.AppendLine($"SET IDENTITY_INSERT {fullTableName} ON;");
            }

            foreach (var row in table.Rows)
            {
                var values = new string[table.Columns.Count];
                for (int i = 0; i < table.Columns.Count; i++)
                {
                    var column = table.Columns[i];
                    row.TryGetValue(column.ColumnName, out var value);
                    values[i] = FormatSqlLiteral(value, column.DataType);
                }

                sb.AppendLine($"INSERT INTO {fullTableName} ({columnList}) VALUES ({string.Join(", ", values)});");
            }

            if (hasIdentity)
            {
                sb.AppendLine($"SET IDENTITY_INSERT {fullTableName} OFF;");
            }

            sb.AppendLine();
        }

        private static string FormatSqlLiteral(object? value, string dataType)
        {
            if (value is null || value is DBNull)
            {
                return "NULL";
            }

            var normalizedType = dataType.ToLowerInvariant();

            switch (value)
            {
                case bool b:
                    return b ? "1" : "0";
                case byte or sbyte or short or ushort or int or uint or long or ulong:
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0";
                case decimal dec:
                    return dec.ToString(CultureInfo.InvariantCulture);
                case double dbl:
                    if (double.IsNaN(dbl) || double.IsInfinity(dbl))
                    {
                        return "NULL";
                    }
                    return dbl.ToString("R", CultureInfo.InvariantCulture);
                case float flt:
                    if (float.IsNaN(flt) || float.IsInfinity(flt))
                    {
                        return "NULL";
                    }
                    return flt.ToString("R", CultureInfo.InvariantCulture);
                case DateTime dt:
                    if (normalizedType == "date")
                    {
                        return $"'{dt:yyyy-MM-dd}'";
                    }
                    if (normalizedType == "smalldatetime")
                    {
                        return $"'{dt:yyyy-MM-ddTHH:mm:ss}'";
                    }
                    return $"'{dt:yyyy-MM-ddTHH:mm:ss.fff}'";
                case DateTimeOffset dto:
                    return $"'{dto:yyyy-MM-ddTHH:mm:ss.fffffffzzz}'";
                case TimeSpan ts:
                    return $"'{ts:hh\\:mm\\:ss\\.fffffff}'";
                case Guid guid:
                    return $"'{guid:D}'";
                case byte[] bytes:
                    return bytes.Length == 0 ? "0x" : $"0x{Convert.ToHexString(bytes)}";
                default:
                    var text = value.ToString() ?? string.Empty;
                    var escaped = text.Replace("'", "''");
                    var isUnicode = normalizedType is "nvarchar" or "nchar" or "ntext" or "xml";
                    return isUnicode ? $"N'{escaped}'" : $"'{escaped}'";
            }
        }

        private static string EscapeIdentifier(string identifier)
        {
            return $"[{identifier.Replace("]", "]]")}]";
        }

        private static string SanitizeFileNamePart(string value)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var cleaned = new string(value.Select(ch => invalidChars.Contains(ch) ? '_' : ch).ToArray());
            return string.IsNullOrWhiteSpace(cleaned) ? "backup" : cleaned;
        }
    }
}
