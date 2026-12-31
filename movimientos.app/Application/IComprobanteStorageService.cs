namespace movimientos.app.Application
{
    public sealed record StoredComprobanteFile(
        string NombreOriginal,
        string RutaRelativa,
        string ContentType,
        long TamanoBytes);

    public interface IComprobanteStorageService
    {
        Task<StoredComprobanteFile> SaveFileAsync(IFormFile file, CancellationToken cancellationToken = default);
        bool TryResolveExistingFilePath(string rutaRelativa, out string fullPath);
        void DeleteFileIfExists(string rutaRelativa);
    }
}
