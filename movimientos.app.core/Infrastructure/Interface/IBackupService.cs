using movimientos.app.core.Core.Dtos;

namespace movimientos.app.core.Infrastructure.Interface
{
    public interface IBackupService
    {
        Task<BackupScriptDto> GenerateSqlBackupAsync(string origin = "manual", CancellationToken cancellationToken = default);
    }
}
