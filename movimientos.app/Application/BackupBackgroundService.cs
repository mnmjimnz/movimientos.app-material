namespace movimientos.app.Application
{
    public class BackupBackgroundService : BackgroundService
    {
        private readonly BackupCoordinator _coordinator;
        private readonly ILogger<BackupBackgroundService> _logger;

        public BackupBackgroundService(
            BackupCoordinator coordinator,
            ILogger<BackupBackgroundService> logger)
        {
            _coordinator = coordinator;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var origin in _coordinator.StartupQueueReader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await _coordinator.GenerateAndSaveAsync(origin, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Falló la ejecución en segundo plano del backup ({Origin}).", origin);
                }
            }
        }
    }
}
