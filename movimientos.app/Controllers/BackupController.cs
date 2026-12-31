using System.Text;
using Microsoft.AspNetCore.Mvc;
using movimientos.app.Application;

namespace movimientos.app.Controllers
{
    [ApiController]
    [Route("api/backup")]
    public class BackupController : ControllerBase
    {
        private readonly IBackupCoordinator _backupCoordinator;

        public BackupController(IBackupCoordinator backupCoordinator)
        {
            _backupCoordinator = backupCoordinator;
        }

        [HttpPost("startup")]
        public IActionResult TriggerStartupBackup()
        {
            var enqueued = _backupCoordinator.TryEnqueueStartupBackup();
            if (enqueued)
            {
                return Accepted(new
                {
                    started = true,
                    message = "Proceso de backup SQL inicial iniciado en segundo plano."
                });
            }

            return Ok(new
            {
                started = false,
                message = "El backup SQL inicial ya fue ejecutado en este inicio de aplicación."
            });
        }

        [HttpPost("manual")]
        public async Task<IActionResult> GenerateManualBackup(CancellationToken cancellationToken)
        {
            try
            {
                var (script, _) = await _backupCoordinator.GenerateAndSaveAsync("manual", cancellationToken);
                var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(script.SqlContent);
                return File(bytes, "application/sql; charset=utf-8", script.FileName);
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    message = $"No se pudo generar el backup SQL: {ex.Message}"
                });
            }
        }

        [HttpGet("status")]
        public IActionResult GetStatus()
        {
            return Ok(_backupCoordinator.GetStatus());
        }
    }
}
