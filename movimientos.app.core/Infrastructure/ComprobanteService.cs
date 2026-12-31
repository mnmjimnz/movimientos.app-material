using movimientos.app.core.Core.Dtos;
using movimientos.app.core.Infrastructure.Interface;

namespace movimientos.app.core.Infrastructure
{
    public class ComprobanteService : IComprobanteService
    {
        private readonly IComprobanteRepository _comprobanteRepository;

        public ComprobanteService(IComprobanteRepository comprobanteRepository)
        {
            _comprobanteRepository = comprobanteRepository;
        }

        public Task<ComprobanteDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => _comprobanteRepository.GetByIdAsync(id, cancellationToken);

        public Task<IReadOnlyList<ComprobanteDto>> GetByMovimientoIdAsync(int idMovimiento, CancellationToken cancellationToken = default)
            => _comprobanteRepository.GetByMovimientoIdAsync(idMovimiento, cancellationToken);

        public Task<IReadOnlyList<ComprobanteDto>> GetByMovimientoIdsAsync(IEnumerable<int> idsMovimientos, CancellationToken cancellationToken = default)
            => _comprobanteRepository.GetByMovimientoIdsAsync(idsMovimientos, cancellationToken);

        public Task<int> AddAsync(ComprobanteDto comprobante, CancellationToken cancellationToken = default)
            => _comprobanteRepository.AddAsync(comprobante, cancellationToken);

        public Task<int> DeleteAsync(int id, CancellationToken cancellationToken = default)
            => _comprobanteRepository.DeleteAsync(id, cancellationToken);

        public Task<bool> MovimientoExistsAsync(int idMovimiento, CancellationToken cancellationToken = default)
            => _comprobanteRepository.MovimientoExistsAsync(idMovimiento, cancellationToken);
    }
}
