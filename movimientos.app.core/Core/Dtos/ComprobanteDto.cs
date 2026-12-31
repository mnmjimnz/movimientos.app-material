namespace movimientos.app.core.Core.Dtos
{
    public class ComprobanteDto
    {
        public int Id { get; set; }
        public int Id_Movimiento { get; set; }
        public string Nombre_Original { get; set; } = string.Empty;
        public string Ruta_Relativa { get; set; } = string.Empty;
        public string Content_Type { get; set; } = string.Empty;
        public long Tamano_Bytes { get; set; }
        public DateTime Fecha_Subida { get; set; }
    }
}
