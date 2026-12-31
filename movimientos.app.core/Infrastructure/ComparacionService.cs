using movimientos.app.core.Core.Dtos;
using movimientos.app.core.Infrastructure.Interface;

namespace movimientos.app.core.Infrastructure
{
    public class ComparacionService : IComparacionService
    {
        private static readonly string[] NombresMeses =
        {
            "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio",
            "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"
        };

        private static readonly string[] NombresMesesCortos =
        {
            "Ene", "Feb", "Mar", "Abr", "May", "Jun",
            "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"
        };

        private readonly IComparacionRepository _comparacionRepository;

        public ComparacionService(IComparacionRepository comparacionRepository)
        {
            _comparacionRepository = comparacionRepository;
        }

        public async Task<IReadOnlyList<int>> GetAniosDisponiblesAsync(CancellationToken cancellationToken = default)
        {
            var dbYears = await _comparacionRepository.GetAniosDisponiblesAsync(cancellationToken);
            var currentYear = DateTime.Now.Year;

            return dbYears
                .Concat(new[] { currentYear - 1, currentYear, currentYear + 1 })
                .Distinct()
                .OrderByDescending(y => y)
                .ToList();
        }

        public async Task<ComparacionMovimientosResultadoDto> CompararAsync(
            string modo,
            int anioA,
            int? mesA,
            int anioB,
            int? mesB,
            string alcance = "reales",
            CancellationToken cancellationToken = default)
        {
            var modoNormalizado = NormalizeModo(modo);
            var alcanceNormalizado = NormalizeAlcance(alcance);

            int? mesFiltroA = modoNormalizado == "mes" ? ValidateMes(mesA, nameof(mesA)) : null;
            int? mesFiltroB = modoNormalizado == "mes" ? ValidateMes(mesB, nameof(mesB)) : null;

            var taskA = _comparacionRepository.GetMovimientosPorPeriodoAsync(anioA, mesFiltroA, cancellationToken);
            var taskB = _comparacionRepository.GetMovimientosPorPeriodoAsync(anioB, mesFiltroB, cancellationToken);
            await Task.WhenAll(taskA, taskB);

            var allA = taskA.Result;
            var allB = taskB.Result;

            var filtradosA = FilterByAlcance(allA, alcanceNormalizado);
            var filtradosB = FilterByAlcance(allB, alcanceNormalizado);

            var etiquetaA = BuildPeriodoLabel(anioA, mesFiltroA);
            var etiquetaB = BuildPeriodoLabel(anioB, mesFiltroB);

            return new ComparacionMovimientosResultadoDto
            {
                Modo = modoNormalizado,
                Alcance = alcanceNormalizado,
                PeriodoA = BuildResumen(etiquetaA, anioA, mesFiltroA, allA),
                PeriodoB = BuildResumen(etiquetaB, anioB, mesFiltroB, allB),
                PorCategoria = BuildGroupComparison(filtradosA, filtradosB, m => m.CategoriaNombre),
                PorMetodoPago = BuildGroupComparison(filtradosA, filtradosB, m => m.MetodoPagoNombre),
                SerieTemporal = modoNormalizado == "anio"
                    ? BuildSerieMensual(filtradosA, filtradosB)
                    : BuildSerieDiaria(anioA, mesFiltroA!.Value, anioB, mesFiltroB!.Value, filtradosA, filtradosB),
                MovimientosA = filtradosA,
                MovimientosB = filtradosB
            };
        }

        private static string NormalizeModo(string modo)
        {
            return string.Equals(modo, "anio", StringComparison.OrdinalIgnoreCase) ? "anio" : "mes";
        }

        private static string NormalizeAlcance(string alcance)
        {
            if (string.Equals(alcance, "virtuales", StringComparison.OrdinalIgnoreCase))
            {
                return "virtuales";
            }

            if (string.Equals(alcance, "todos", StringComparison.OrdinalIgnoreCase))
            {
                return "todos";
            }

            return "reales";
        }

        private static int ValidateMes(int? mes, string paramName)
        {
            if (!mes.HasValue || mes.Value < 1 || mes.Value > 12)
            {
                throw new ArgumentOutOfRangeException(paramName, "El mes debe estar entre 1 y 12.");
            }

            return mes.Value;
        }

        private static string BuildPeriodoLabel(int anio, int? mes)
        {
            return mes.HasValue ? $"{NombresMeses[mes.Value - 1]} {anio}" : anio.ToString();
        }

        private static List<MovimientoComparacionItemDto> FilterByAlcance(
            IReadOnlyList<MovimientoComparacionItemDto> items,
            string alcance)
        {
            return alcance switch
            {
                "reales" => items.Where(m => m.Tipo is 0 or 1).ToList(),
                "virtuales" => items.Where(m => m.Tipo is 2 or 3).ToList(),
                _ => items.ToList()
            };
        }

        private static ComparacionPeriodoResumenDto BuildResumen(
            string etiqueta,
            int anio,
            int? mes,
            IReadOnlyList<MovimientoComparacionItemDto> items)
        {
            var ingresosReales = items.Where(m => m.Tipo == 1).Sum(m => m.Monto);
            var egresosReales = items.Where(m => m.Tipo == 0).Sum(m => m.Monto);
            var saldoReal = ingresosReales - egresosReales;

            var ingresosVirtuales = items.Where(m => m.Tipo == 3).Sum(m => m.Monto);
            var egresosVirtuales = items.Where(m => m.Tipo == 2).Sum(m => m.Monto);
            var saldoProyectado = saldoReal + ingresosVirtuales - egresosVirtuales;

            return new ComparacionPeriodoResumenDto
            {
                Etiqueta = etiqueta,
                Anio = anio,
                Mes = mes,
                IngresosReales = ingresosReales,
                EgresosReales = egresosReales,
                SaldoReal = saldoReal,
                IngresosVirtuales = ingresosVirtuales,
                EgresosVirtuales = egresosVirtuales,
                SaldoProyectado = saldoProyectado,
                CantidadMovimientos = items.Count
            };
        }

        private static List<ComparacionGrupoDto> BuildGroupComparison(
            IReadOnlyList<MovimientoComparacionItemDto> itemsA,
            IReadOnlyList<MovimientoComparacionItemDto> itemsB,
            Func<MovimientoComparacionItemDto, string> keySelector)
        {
            var dictA = GroupTotals(itemsA, keySelector);
            var dictB = GroupTotals(itemsB, keySelector);

            var keys = dictA.Keys
                .Union(dictB.Keys, StringComparer.OrdinalIgnoreCase)
                .Distinct(StringComparer.OrdinalIgnoreCase);

            return keys.Select(key =>
            {
                dictA.TryGetValue(key, out var totalsA);
                dictB.TryGetValue(key, out var totalsB);

                return new ComparacionGrupoDto
                {
                    Nombre = key,
                    IngresosA = totalsA.Ingresos,
                    IngresosB = totalsB.Ingresos,
                    DiferenciaIngresos = totalsB.Ingresos - totalsA.Ingresos,
                    PorcentajeIngresos = CalculatePercentageDelta(totalsA.Ingresos, totalsB.Ingresos),
                    EgresosA = totalsA.Egresos,
                    EgresosB = totalsB.Egresos,
                    DiferenciaEgresos = totalsB.Egresos - totalsA.Egresos,
                    PorcentajeEgresos = CalculatePercentageDelta(totalsA.Egresos, totalsB.Egresos)
                };
            })
            .OrderByDescending(g => Math.Max(g.EgresosA, g.EgresosB))
            .ThenByDescending(g => Math.Max(g.IngresosA, g.IngresosB))
            .ThenBy(g => g.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToList();
        }

        private static Dictionary<string, (decimal Ingresos, decimal Egresos)> GroupTotals(
            IReadOnlyList<MovimientoComparacionItemDto> items,
            Func<MovimientoComparacionItemDto, string> keySelector)
        {
            return items
                .GroupBy(keySelector, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => (
                        Ingresos: g.Where(m => IsIngreso(m.Tipo)).Sum(m => m.Monto),
                        Egresos: g.Where(m => IsEgreso(m.Tipo)).Sum(m => m.Monto)
                    ),
                    StringComparer.OrdinalIgnoreCase);
        }

        private static List<ComparacionSerieTemporalDto> BuildSerieMensual(
            IReadOnlyList<MovimientoComparacionItemDto> itemsA,
            IReadOnlyList<MovimientoComparacionItemDto> itemsB)
        {
            var mapA = itemsA.GroupBy(m => m.Fecha.Month).ToDictionary(g => g.Key, g => g.ToList());
            var mapB = itemsB.GroupBy(m => m.Fecha.Month).ToDictionary(g => g.Key, g => g.ToList());

            var serie = new List<ComparacionSerieTemporalDto>(12);
            for (int mes = 1; mes <= 12; mes++)
            {
                mapA.TryGetValue(mes, out var listA);
                mapB.TryGetValue(mes, out var listB);

                var ingA = listA?.Where(m => IsIngreso(m.Tipo)).Sum(m => m.Monto) ?? 0m;
                var egrA = listA?.Where(m => IsEgreso(m.Tipo)).Sum(m => m.Monto) ?? 0m;
                var ingB = listB?.Where(m => IsIngreso(m.Tipo)).Sum(m => m.Monto) ?? 0m;
                var egrB = listB?.Where(m => IsEgreso(m.Tipo)).Sum(m => m.Monto) ?? 0m;

                serie.Add(new ComparacionSerieTemporalDto
                {
                    Indice = mes,
                    Etiqueta = NombresMesesCortos[mes - 1],
                    IngresosA = ingA,
                    EgresosA = egrA,
                    SaldoA = ingA - egrA,
                    IngresosB = ingB,
                    EgresosB = egrB,
                    SaldoB = ingB - egrB
                });
            }

            return serie;
        }

        private static List<ComparacionSerieTemporalDto> BuildSerieDiaria(
            int anioA,
            int mesA,
            int anioB,
            int mesB,
            IReadOnlyList<MovimientoComparacionItemDto> itemsA,
            IReadOnlyList<MovimientoComparacionItemDto> itemsB)
        {
            var maxDays = Math.Max(DateTime.DaysInMonth(anioA, mesA), DateTime.DaysInMonth(anioB, mesB));
            var mapA = itemsA.GroupBy(m => m.Fecha.Day).ToDictionary(g => g.Key, g => g.ToList());
            var mapB = itemsB.GroupBy(m => m.Fecha.Day).ToDictionary(g => g.Key, g => g.ToList());

            var serie = new List<ComparacionSerieTemporalDto>(maxDays);
            for (int dia = 1; dia <= maxDays; dia++)
            {
                mapA.TryGetValue(dia, out var listA);
                mapB.TryGetValue(dia, out var listB);

                var ingA = listA?.Where(m => IsIngreso(m.Tipo)).Sum(m => m.Monto) ?? 0m;
                var egrA = listA?.Where(m => IsEgreso(m.Tipo)).Sum(m => m.Monto) ?? 0m;
                var ingB = listB?.Where(m => IsIngreso(m.Tipo)).Sum(m => m.Monto) ?? 0m;
                var egrB = listB?.Where(m => IsEgreso(m.Tipo)).Sum(m => m.Monto) ?? 0m;

                serie.Add(new ComparacionSerieTemporalDto
                {
                    Indice = dia,
                    Etiqueta = $"Día {dia}",
                    IngresosA = ingA,
                    EgresosA = egrA,
                    SaldoA = ingA - egrA,
                    IngresosB = ingB,
                    EgresosB = egrB,
                    SaldoB = ingB - egrB
                });
            }

            return serie;
        }

        private static decimal? CalculatePercentageDelta(decimal baseValue, decimal compareValue)
        {
            if (baseValue == 0m)
            {
                return compareValue == 0m ? 0m : null;
            }

            return Math.Round(((compareValue - baseValue) / Math.Abs(baseValue)) * 100m, 2);
        }

        private static bool IsIngreso(int tipo) => tipo is 1 or 3;
        private static bool IsEgreso(int tipo) => tipo is 0 or 2;
    }
}
