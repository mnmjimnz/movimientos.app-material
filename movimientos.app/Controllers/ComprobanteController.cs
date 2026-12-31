using Microsoft.AspNetCore.Mvc;
using movimientos.app.Application;
using movimientos.app.core.Core.Dtos;
using movimientos.app.core.Infrastructure.Interface;

namespace movimientos.app.Controllers
{
    [ApiController]
    [Route("api/comprobantes")]
    public class ComprobanteController : ControllerBase
    {
        private readonly IComprobanteService _comprobanteService;
        private readonly IComprobanteStorageService _storageService;

        public ComprobanteController(
            IComprobanteService comprobanteService,
            IComprobanteStorageService storageService)
        {
            _comprobanteService = comprobanteService;
            _storageService = storageService;
        }

        [HttpGet("/api/movimientos/{idMovimiento:int}/comprobantes")]
        public async Task<IActionResult> GetByMovimiento(int idMovimiento, CancellationToken cancellationToken)
        {
            var items = await _comprobanteService.GetByMovimientoIdAsync(idMovimiento, cancellationToken);
            return Ok(items);
        }

        [HttpPost("/api/movimientos/{idMovimiento:int}/comprobantes")]
        [RequestSizeLimit(50 * 1024 * 1024)]
        public async Task<IActionResult> UploadComprobantes(
            int idMovimiento,
            [FromForm] List<IFormFile> files,
            CancellationToken cancellationToken)
        {
            if (files is null || files.Count == 0)
            {
                return BadRequest(new { message = "No se recibieron archivos para subir." });
            }

            if (!await _comprobanteService.MovimientoExistsAsync(idMovimiento, cancellationToken))
            {
                return NotFound(new { message = "El movimiento especificado no existe." });
            }

            var guardados = new List<ComprobanteDto>(files.Count);
            var rutasGuardadas = new List<string>(files.Count);

            try
            {
                foreach (var file in files)
                {
                    var stored = await _storageService.SaveFileAsync(file, cancellationToken);
                    rutasGuardadas.Add(stored.RutaRelativa);

                    var dto = new ComprobanteDto
                    {
                        Id_Movimiento = idMovimiento,
                        Nombre_Original = stored.NombreOriginal,
                        Ruta_Relativa = stored.RutaRelativa,
                        Content_Type = stored.ContentType,
                        Tamano_Bytes = stored.TamanoBytes,
                        Fecha_Subida = DateTime.Now
                    };

                    dto.Id = await _comprobanteService.AddAsync(dto, cancellationToken);
                    guardados.Add(dto);
                }

                return Ok(guardados);
            }
            catch (InvalidOperationException ex)
            {
                foreach (var ruta in rutasGuardadas)
                {
                    _storageService.DeleteFileIfExists(ruta);
                }
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                foreach (var ruta in rutasGuardadas)
                {
                    _storageService.DeleteFileIfExists(ruta);
                }
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    message = $"Error al guardar comprobantes: {ex.Message}"
                });
            }
        }

        [HttpGet("{id:int}/archivo")]
        public async Task<IActionResult> GetArchivo(int id, CancellationToken cancellationToken)
        {
            var comprobante = await _comprobanteService.GetByIdAsync(id, cancellationToken);
            if (comprobante is null)
            {
                return NotFound(new { message = "Comprobante no encontrado." });
            }

            if (!_storageService.TryResolveExistingFilePath(comprobante.Ruta_Relativa, out var fullPath))
            {
                return NotFound(new { message = "El archivo físico del comprobante no existe en almacenamiento." });
            }

            return PhysicalFile(fullPath, comprobante.Content_Type, enableRangeProcessing: true);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteComprobante(int id, CancellationToken cancellationToken)
        {
            var comprobante = await _comprobanteService.GetByIdAsync(id, cancellationToken);
            if (comprobante is null)
            {
                return NotFound(new { message = "Comprobante no encontrado." });
            }

            var deleted = await _comprobanteService.DeleteAsync(id, cancellationToken);
            if (deleted <= 0)
            {
                return BadRequest(new { message = "No se pudo eliminar el registro del comprobante." });
            }

            _storageService.DeleteFileIfExists(comprobante.Ruta_Relativa);
            return Ok(new { message = "Comprobante eliminado." });
        }
    }
}
