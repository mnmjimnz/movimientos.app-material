using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using movimientos.app.core.Core.Dtos;
using movimientos.app.core.Infrastructure.Interface;

namespace movimientos.app.core.Infrastructure
{
    public class ComparacionRepository : IComparacionRepository
    {
        private readonly string _connectionString;

        public ComparacionRepository(IOptions<ConnectionString> connectionString)
        {
            _connectionString = connectionString.Value.Connection
                ?? throw new InvalidOperationException("La cadena de conexión no está configurada.");
        }

        public async Task<IReadOnlyList<int>> GetAniosDisponiblesAsync(CancellationToken cancellationToken = default)
        {
            const string sql = @"
                SELECT DISTINCT YEAR(fecha) AS Anio
                FROM Movimientos
                ORDER BY Anio DESC;";

            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var anios = (await connection.QueryAsync<int>(new CommandDefinition(sql, cancellationToken: cancellationToken))).ToList();
            return anios;
        }

        public async Task<IReadOnlyList<MovimientoComparacionItemDto>> GetMovimientosPorPeriodoAsync(
            int anio,
            int? mes,
            CancellationToken cancellationToken = default)
        {
            const string sql = @"
                SELECT
                    M.id AS Id,
                    M.monto AS Monto,
                    M.cantidad AS Cantidad,
                    ISNULL(M.descripcion, '') AS Descripcion,
                    M.fecha AS Fecha,
                    M.tipo AS Tipo,
                    M.id_categoria AS Id_Categoria,
                    ISNULL(C.nombre, 'Sin categoría') AS CategoriaNombre,
                    M.id_subcategoria AS Id_subcategoria,
                    SC.nombre AS SubcategoriaNombre,
                    M.id_metodopago AS id_metodopago,
                    ISNULL(MP.metodo, 'Sin método') AS MetodoPagoNombre
                FROM Movimientos M
                LEFT JOIN Categoria C ON M.id_categoria = C.id
                LEFT JOIN Categoria SC ON M.id_subcategoria = SC.id
                LEFT JOIN MetodoPago MP ON M.id_metodopago = MP.id
                WHERE YEAR(M.fecha) = @Anio
                  AND (@Mes IS NULL OR MONTH(M.fecha) = @Mes)
                ORDER BY M.fecha DESC, M.id DESC;";

            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var result = await connection.QueryAsync<MovimientoComparacionItemDto>(
                new CommandDefinition(sql, new { Anio = anio, Mes = mes }, cancellationToken: cancellationToken));

            return result.ToList();
        }
    }
}
