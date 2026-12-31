namespace movimientos.app.core.Core.Dtos
{
    public class BackupColumnMetadataDto
    {
        public string ColumnName { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        public bool IsIdentity { get; set; }
        public bool IsComputed { get; set; }
        public bool IsNullable { get; set; }
    }

    public class BackupTableDataDto
    {
        public string SchemaName { get; set; } = "dbo";
        public string TableName { get; set; } = string.Empty;
        public List<BackupColumnMetadataDto> Columns { get; set; } = new();
        public List<Dictionary<string, object?>> Rows { get; set; } = new();
    }
}
