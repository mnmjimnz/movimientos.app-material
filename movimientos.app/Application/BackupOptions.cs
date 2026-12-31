namespace movimientos.app.Application
{
    public class BackupOptions
    {
        public string FolderPath { get; set; } = "Backups";
        public int MaxFilesToKeep { get; set; } = 0;
    }
}
