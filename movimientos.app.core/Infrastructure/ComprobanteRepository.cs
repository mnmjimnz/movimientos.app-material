using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using movimientos.app.core.Core.Dtos;
using movimientos.app.core.Infrastructure.Interface;

namespace movimientos.app.core.Infrastructure
{
    public class ComprobanteRepository : IComprobanteRepository
    {
        private readonly string _connectionString;
        private static readonly SemaphoreSlim SchemaLock = new(1, 1);
        private static bool _tableVerified;

        public ComprobanteRepository(IOptions<ConnectionString> connectionString)
        {
            _connectionString = connectionString.Value.Connection
                ?? throw new InvalidOperationException("La cadena de conexión no está configurada.");
        }

        public async Task<ComprobanteDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            await using var connection = await OpenConnectionWithSchemaAsync(cancellationToken);
            const string sql = @"
                SELECT id AS Id, id_movimiento AS Id_Movimiento, nombre_original AS Nombre_Original,
                       ruta_relativa AS Ruta_Relativa, content_type AS Content_Type,
                       tamano_bytes AS Tamano_Bytes, fecha_subida AS Fecha_Subida
                FROM MovimientoComprobantes
                WHERE id = @Id;";

            return await connection.QuerySingleOrDefaultAsync<ComprobanteDto>(
                new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
        }

        public async Task<IReadOnlyList<ComprobanteDto>> GetByMovimientoIdAsync(int idMovimiento, CancellationToken cancellationToken = default)
        {
            await using var connection = await OpenConnectionWithSchemaAsync(cancellationToken);
            const string sql = @"
                SELECT id AS Id, id_movimiento AS Id_Movimiento, nombre_original AS Nombre_Original,
                       ruta_relativa AS Ruta_Relativa, content_type AS Content_Type,
                       tamano_bytes AS Tamano_Bytes, fecha_subida AS Fecha_Subida
                FROM MovimientoComprobantes
                WHERE id_movimiento = @IdMovimiento
                ORDER BY fecha_subida DESC, id DESC;";

            var result = await connection.QueryAsync<ComprobanteDto>(
                new CommandDefinition(sql, new { IdMovimiento = idMovimiento }, cancellationToken: cancellationToken));
            return result.ToList();
        }

        public async Task<IReadOnlyList<ComprobanteDto>> GetByMovimientoIdsAsync(IEnumerable<int> idsMovimientos, CancellationToken cancellationToken = default)
        {
            var ids = idsMovimientos.Distinct().ToArray();
            if (ids.Length == 0)
            {
                return Array.Empty<ComprobanteDto>();
            }

            await using var connection = await OpenConnectionWithSchemaAsync(cancellationToken);
            const string sql = @"
                SELECT id AS Id, id_movimiento AS Id_Movimiento, nombre_original AS Nombre_Original,
                       ruta_relativa AS Ruta_Relativa, content_type AS Content_Type,
                       tamano_bytes AS Tamano_Bytes, fecha_subida AS Fecha_Subida
                FROM MovimientoComprobantes
                WHERE id_movimiento IN @Ids
                ORDER BY fecha_subida DESC, id DESC;";

            var result = await connection.QueryAsync<ComprobanteDto>(
                new CommandDefinition(sql, new { Ids = ids }, cancellationToken: cancellationToken));
            return result.ToList();
        }

        public async Task<int> AddAsync(ComprobanteDto comprobante, CancellationToken cancellationToken = default)
        {
            await using var connection = await OpenConnectionWithSchemaAsync(cancellationToken);
            const string sql = @"
                INSERT INTO MovimientoComprobantes
                    (id_movimiento, nombre_original, ruta_relativa, content_type, tamano_bytes, fecha_subida)
                VALUES
                    (@Id_Movimiento, @Nombre_Original, @Ruta_Relativa, @Content_Type, @Tamano_Bytes, @Fecha_Subida);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            var newId = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(sql, comprobante, cancellationToken: cancellationToken));
            return newId;
        }

        public async Task<int> DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            await using var connection = await OpenConnectionWithSchemaAsync(cancellationToken);
            const string sql = "DELETE FROM MovimientoComprobantes WHERE id = @Id;";
            return await connection.ExecuteAsync(
                new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
        }

        public async Task<bool> MovimientoExistsAsync(int idMovimiento, CancellationToken cancellationToken = default)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            const string sql = "SELECT COUNT(1) FROM Movimientos WHERE id = @IdMovimiento;";
            var count = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(sql, new { IdMovimiento = idMovimiento }, cancellationToken: cancellationToken));
            return count > 0;
        }

        private async Task<SqlConnection> OpenConnectionWithSchemaAsync(CancellationToken cancellationToken)
        {
            var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            if (_tableVerified)
            {
                return connection;
            }

            await SchemaLock.WaitAsync(cancellationToken);
            try
            {
                if (!_tableVerified)
                {
                    const string ensureSql = @"
                        IF OBJECT_ID(N'dbo.MovimientoComprobantes', N'U') IS NULL
                        BEGIN
                            CREATE TABLE MovimientoComprobantes (
                                id INT IDENTITY(1,1) PRIMARY KEY,
                                id_movimiento INT NOT NULL,
                                nombre_original NVARCHAR(255) NOT NULL,
                                ruta_relativa NVARCHAR(500) NOT NULL,
                                content_type NVARCHAR(100) NOT NULL,
                                tamano_bytes BIGINT NOT NULL,
                                fecha_subida DATETIME2 NOT NULL DEFAULT GETDATE(),
                                CONSTRAINT FK_MovimientoComprobantes_Movimientos
                                    FOREIGN KEY (id_movimiento) REFERENCES Movimientos(id) ON DELETE CASCADE
                            );
                        END;";

                    await connection.ExecuteAsync(new CommandDefinition(ensureSql, cancellationToken: cancellationToken));
                    _tableVerified = true;
                }
            }
            finally
            {
                SchemaLock.Release();
            }

            return connection;
        }
    }
}
