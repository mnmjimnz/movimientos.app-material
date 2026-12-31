using movimientos.app.core.Core.Dtos;

namespace movimientos.app.core.Infrastructure.Interface
{
    public interface IBackupRepository
    {
        Task<string> GetDatabaseNameAsync(CancellationToken cancellationToken = default);
        Task<IReadOnlyList<BackupTableDataDto>> GetAllTablesWithDataAsync(CancellationToken cancellationToken = default);
    }
}
