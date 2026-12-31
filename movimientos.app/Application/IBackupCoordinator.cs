using movimientos.app.core.Core.Dtos;

namespace movimientos.app.Application
{
    public interface IBackupCoordinator
    {
        bool TryEnqueueStartupBackup();
        Task<(BackupScriptDto Script, string SavedFilePath)> GenerateAndSaveAsync(string origin, CancellationToken cancellationToken = default);
        BackupExecutionStatusDto GetStatus();
    }
}
