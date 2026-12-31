namespace movimientos.app.Application
{
    public class BackupExecutionStatusDto
    {
        public bool StartupBackupTriggered { get; set; }
        public bool StartupBackupCompleted { get; set; }
        public bool IsRunning { get; set; }
        public string? LastOrigin { get; set; }
        public DateTime? LastBackupAt { get; set; }
        public string? LastBackupFileName { get; set; }
        public string? LastBackupFilePath { get; set; }
        public int LastTotalTables { get; set; }
        public int LastTotalRows { get; set; }
        public string? LastError { get; set; }
    }
}
