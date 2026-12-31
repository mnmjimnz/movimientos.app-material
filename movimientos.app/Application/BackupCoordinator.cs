using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using movimientos.app.core.Core.Dtos;
using movimientos.app.core.Infrastructure.Interface;

namespace movimientos.app.Application
{
    public class BackupCoordinator : IBackupCoordinator
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHostEnvironment _hostEnvironment;
        private readonly IOptions<BackupOptions> _options;
        private readonly ILogger<BackupCoordinator> _logger;
        private readonly Channel<string> _startupQueue = Channel.CreateUnbounded<string>();
        private readonly SemaphoreSlim _stateLock = new(1, 1);
        private readonly object _statusSync = new();

        private int _startupTriggered;
        private readonly BackupExecutionStatusDto _status = new();

        public BackupCoordinator(
            IServiceScopeFactory scopeFactory,
            IHostEnvironment hostEnvironment,
            IOptions<BackupOptions> options,
            ILogger<BackupCoordinator> logger)
        {
            _scopeFactory = scopeFactory;
            _hostEnvironment = hostEnvironment;
            _options = options;
            _logger = logger;
        }

        internal ChannelReader<string> StartupQueueReader => _startupQueue.Reader;

        public bool TryEnqueueStartupBackup()
        {
            if (Interlocked.CompareExchange(ref _startupTriggered, 1, 0) != 0)
            {
                return false;
            }

            lock (_statusSync)
            {
                _status.StartupBackupTriggered = true;
            }

            _startupQueue.Writer.TryWrite("startup");
            _logger.LogInformation("Backup automático inicial encolado tras la carga del index.");
            return true;
        }

        public async Task<(BackupScriptDto Script, string SavedFilePath)> GenerateAndSaveAsync(
            string origin,
            CancellationToken cancellationToken = default)
        {
            await _stateLock.WaitAsync(cancellationToken);
            try
            {
                SetRunningState(true, origin);

                using var scope = _scopeFactory.CreateScope();
                var backupService = scope.ServiceProvider.GetRequiredService<IBackupService>();
                var script = await backupService.GenerateSqlBackupAsync(origin, cancellationToken);

                var folderPath = ResolveBackupDirectory();
                Directory.CreateDirectory(folderPath);

                var fullPath = Path.Combine(folderPath, script.FileName);
                await File.WriteAllTextAsync(fullPath, script.SqlContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken);

                ApplyRetentionPolicy(folderPath);

                lock (_statusSync)
                {
                    _status.IsRunning = false;
                    _status.LastOrigin = origin;
                    _status.LastBackupAt = script.GeneratedAt;
                    _status.LastBackupFileName = script.FileName;
                    _status.LastBackupFilePath = fullPath;
                    _status.LastTotalTables = script.TotalTables;
                    _status.LastTotalRows = script.TotalRows;
                    _status.LastError = null;
                    if (origin.Equals("startup", StringComparison.OrdinalIgnoreCase))
                    {
                        _status.StartupBackupCompleted = true;
                    }
                }

                _logger.LogInformation(
                    "Backup SQL ({Origin}) generado en {FilePath}. Tablas: {Tables}, Registros: {Rows}.",
                    origin,
                    fullPath,
                    script.TotalTables,
                    script.TotalRows);

                return (script, fullPath);
            }
            catch (Exception ex)
            {
                lock (_statusSync)
                {
                    _status.IsRunning = false;
                    _status.LastOrigin = origin;
                    _status.LastError = ex.Message;
                }

                _logger.LogError(ex, "Error al generar el backup SQL ({Origin}).", origin);
                throw;
            }
            finally
            {
                _stateLock.Release();
            }
        }

        public BackupExecutionStatusDto GetStatus()
        {
            lock (_statusSync)
            {
                return new BackupExecutionStatusDto
                {
                    StartupBackupTriggered = _status.StartupBackupTriggered,
                    StartupBackupCompleted = _status.StartupBackupCompleted,
                    IsRunning = _status.IsRunning,
                    LastOrigin = _status.LastOrigin,
                    LastBackupAt = _status.LastBackupAt,
                    LastBackupFileName = _status.LastBackupFileName,
                    LastBackupFilePath = _status.LastBackupFilePath,
                    LastTotalTables = _status.LastTotalTables,
                    LastTotalRows = _status.LastTotalRows,
                    LastError = _status.LastError
                };
            }
        }

        private void SetRunningState(bool isRunning, string origin)
        {
            lock (_statusSync)
            {
                _status.IsRunning = isRunning;
                _status.LastOrigin = origin;
            }
        }

        private string ResolveBackupDirectory()
        {
            var configuredPath = _options.Value.FolderPath;
            if (string.IsNullOrWhiteSpace(configuredPath))
            {
                configuredPath = "Backups";
            }

            return Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(_hostEnvironment.ContentRootPath, configuredPath);
        }

        private void ApplyRetentionPolicy(string folderPath)
        {
            var maxFiles = _options.Value.MaxFilesToKeep;
            if (maxFiles <= 0)
            {
                return;
            }

            var files = new DirectoryInfo(folderPath)
                .GetFiles("backup_*.sql")
                .OrderByDescending(f => f.CreationTimeUtc)
                .Skip(maxFiles)
                .ToList();

            foreach (var oldFile in files)
            {
                try
                {
                    oldFile.Delete();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo eliminar el archivo de backup antiguo {FileName}.", oldFile.Name);
                }
            }
        }
    }
}
