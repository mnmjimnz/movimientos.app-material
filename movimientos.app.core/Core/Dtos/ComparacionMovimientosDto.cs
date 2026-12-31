namespace movimientos.app.core.Core.Dtos
{
    public class MovimientoComparacionItemDto
    {
        public int Id { get; set; }
        public decimal Monto { get; set; }
        public int Cantidad { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public int Tipo { get; set; }
        public int Id_Categoria { get; set; }
        public string CategoriaNombre { get; set; } = "Sin categoría";
        public int? Id_subcategoria { get; set; }
        public string? SubcategoriaNombre { get; set; }
        public int? id_metodopago { get; set; }
        public string MetodoPagoNombre { get; set; } = "Sin método";
    }

    public class ComparacionPeriodoResumenDto
    {
        public string Etiqueta { get; set; } = string.Empty;
        public int Anio { get; set; }
        public int? Mes { get; set; }
        public decimal IngresosReales { get; set; }
        public decimal EgresosReales { get; set; }
        public decimal SaldoReal { get; set; }
        public decimal IngresosVirtuales { get; set; }
        public decimal EgresosVirtuales { get; set; }
        public decimal SaldoProyectado { get; set; }
        public int CantidadMovimientos { get; set; }
    }

    public class ComparacionGrupoDto
    {
        public string Nombre { get; set; } = string.Empty;
        public decimal IngresosA { get; set; }
        public decimal IngresosB { get; set; }
        public decimal DiferenciaIngresos { get; set; }
        public decimal? PorcentajeIngresos { get; set; }
        public decimal EgresosA { get; set; }
        public decimal EgresosB { get; set; }
        public decimal DiferenciaEgresos { get; set; }
        public decimal? PorcentajeEgresos { get; set; }
    }

    public class ComparacionSerieTemporalDto
    {
        public int Indice { get; set; }
        public string Etiqueta { get; set; } = string.Empty;
        public decimal IngresosA { get; set; }
        public decimal EgresosA { get; set; }
        public decimal SaldoA { get; set; }
        public decimal IngresosB { get; set; }
        public decimal EgresosB { get; set; }
        public decimal SaldoB { get; set; }
    }

    public class ComparacionMovimientosResultadoDto
    {
        public string Modo { get; set; } = "mes";
        public string Alcance { get; set; } = "reales";
        public ComparacionPeriodoResumenDto PeriodoA { get; set; } = new();
        public ComparacionPeriodoResumenDto PeriodoB { get; set; } = new();
        public List<ComparacionGrupoDto> PorCategoria { get; set; } = new();
        public List<ComparacionGrupoDto> PorMetodoPago { get; set; } = new();
        public List<ComparacionSerieTemporalDto> SerieTemporal { get; set; } = new();
        public List<MovimientoComparacionItemDto> MovimientosA { get; set; } = new();
        public List<MovimientoComparacionItemDto> MovimientosB { get; set; } = new();
    }
}
