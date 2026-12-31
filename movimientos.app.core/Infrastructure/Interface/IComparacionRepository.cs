using movimientos.app.core.Core.Dtos;

namespace movimientos.app.core.Infrastructure.Interface
{
    public interface IComparacionRepository
    {
        Task<IReadOnlyList<int>> GetAniosDisponiblesAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<MovimientoComparacionItemDto>> GetMovimientosPorPeriodoAsync(int anio, int? mes, CancellationToken cancellationToken = default);
    }
}
