using movimientos.app.core.Core.Dtos;

namespace movimientos.app.core.Infrastructure.Interface
{
    public interface IComparacionService
    {
        Task<IReadOnlyList<int>> GetAniosDisponiblesAsync(CancellationToken cancellationToken = default);
        Task<ComparacionMovimientosResultadoDto> CompararAsync(
            string modo,
            int anioA,
            int? mesA,
            int anioB,
            int? mesB,
            string alcance = "reales",
            CancellationToken cancellationToken = default);
    }
}
