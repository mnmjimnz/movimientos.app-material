namespace movimientos.app.Application
{
    public class StorageOptions
    {
        public string ComprobantesPath { get; set; } = "Data/Comprobantes";
        public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024;
    }
}
