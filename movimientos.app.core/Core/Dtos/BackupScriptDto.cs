namespace movimientos.app.core.Core.Dtos
{
    public class BackupScriptDto
    {
        public string DatabaseName { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string SqlContent { get; set; } = string.Empty;
        public int TotalTables { get; set; }
        public int TotalRows { get; set; }
        public DateTime GeneratedAt { get; set; }
    }
}
