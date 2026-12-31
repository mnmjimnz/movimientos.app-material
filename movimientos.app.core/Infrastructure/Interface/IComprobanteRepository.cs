using movimientos.app.core.Core.Dtos;

namespace movimientos.app.core.Infrastructure.Interface
{
    public interface IComprobanteRepository
    {
        Task<ComprobanteDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ComprobanteDto>> GetByMovimientoIdAsync(int idMovimiento, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ComprobanteDto>> GetByMovimientoIdsAsync(IEnumerable<int> idsMovimientos, CancellationToken cancellationToken = default);
        Task<int> AddAsync(ComprobanteDto comprobante, CancellationToken cancellationToken = default);
        Task<int> DeleteAsync(int id, CancellationToken cancellationToken = default);
        Task<bool> MovimientoExistsAsync(int idMovimiento, CancellationToken cancellationToken = default);
    }
}
