using Microsoft.AspNetCore.Mvc;
using movimientos.app.core.Infrastructure.Interface;

namespace movimientos.app.Controllers
{
    [ApiController]
    [Route("api/comparacion")]
    public class ComparacionController : ControllerBase
    {
        private readonly IComparacionService _comparacionService;

        public ComparacionController(IComparacionService comparacionService)
        {
            _comparacionService = comparacionService;
        }

        [HttpGet("anios")]
        public async Task<IActionResult> GetAniosDisponibles(CancellationToken cancellationToken)
        {
            var anios = await _comparacionService.GetAniosDisponiblesAsync(cancellationToken);
            return Ok(anios);
        }

        [HttpGet]
        public async Task<IActionResult> Comparar(
            [FromQuery] string modo = "mes",
            [FromQuery] int anioA = 0,
            [FromQuery] int? mesA = null,
            [FromQuery] int anioB = 0,
            [FromQuery] int? mesB = null,
            [FromQuery] string alcance = "reales",
            CancellationToken cancellationToken = default)
        {
            var currentYear = DateTime.Now.Year;
            if (anioA <= 0) anioA = currentYear;
            if (anioB <= 0) anioB = currentYear;

            if (string.Equals(modo, "mes", StringComparison.OrdinalIgnoreCase)
                && (!mesA.HasValue || mesA < 1 || mesA > 12 || !mesB.HasValue || mesB < 1 || mesB > 12))
            {
                return BadRequest(new { message = "Para comparar por mes debes indicar mesA y mesB entre 1 y 12." });
            }

            var resultado = await _comparacionService.CompararAsync(modo, anioA, mesA, anioB, mesB, alcance, cancellationToken);
            return Ok(resultado);
        }
    }
}
