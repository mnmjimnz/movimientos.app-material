using Microsoft.Extensions.Options;

namespace movimientos.app.Application
{
    public class ComprobanteStorageService : IComprobanteStorageService
    {
        private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".webp"] = "image/webp",
            [".gif"] = "image/gif",
            [".pdf"] = "application/pdf"
        };

        private readonly IHostEnvironment _hostEnvironment;
        private readonly IOptions<StorageOptions> _options;
        private readonly ILogger<ComprobanteStorageService> _logger;

        public ComprobanteStorageService(
            IHostEnvironment hostEnvironment,
            IOptions<StorageOptions> options,
            ILogger<ComprobanteStorageService> logger)
        {
            _hostEnvironment = hostEnvironment;
            _options = options;
            _logger = logger;
        }

        public async Task<StoredComprobanteFile> SaveFileAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            if (file is null || file.Length <= 0)
            {
                throw new InvalidOperationException("El archivo enviado está vacío.");
            }

            var maxBytes = _options.Value.MaxFileSizeBytes > 0 ? _options.Value.MaxFileSizeBytes : 10 * 1024 * 1024;
            if (file.Length > maxBytes)
            {
                throw new InvalidOperationException($"El archivo excede el tamaño máximo permitido ({maxBytes / (1024 * 1024)} MB).");
            }

            var extension = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.TryGetValue(extension, out var canonicalContentType))
            {
                throw new InvalidOperationException("Formato no permitido. Solo se aceptan imágenes (JPG, PNG, WEBP, GIF) o PDF.");
            }

            await using var inputStream = file.OpenReadStream();
            if (!await HasValidMagicHeaderAsync(inputStream, extension, cancellationToken))
            {
                throw new InvalidOperationException("El contenido del archivo no coincide con una imagen o PDF válido.");
            }

            inputStream.Position = 0;

            var now = DateTime.Now;
            var yearFolder = now.ToString("yyyy");
            var monthFolder = now.ToString("MM");
            var safeFileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            var relativePath = $"{yearFolder}/{monthFolder}/{safeFileName}";

            var rootPath = ResolveRootDirectory();
            var targetFolder = Path.Combine(rootPath, yearFolder, monthFolder);
            Directory.CreateDirectory(targetFolder);

            var fullPath = Path.Combine(targetFolder, safeFileName);
            await using (var outputStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await inputStream.CopyToAsync(outputStream, cancellationToken);
            }

            var originalName = Path.GetFileName(file.FileName);
            if (originalName.Length > 255)
            {
                originalName = originalName[..255];
            }

            return new StoredComprobanteFile(
                originalName,
                relativePath,
                canonicalContentType,
                file.Length);
        }

        public bool TryResolveExistingFilePath(string rutaRelativa, out string fullPath)
        {
            fullPath = string.Empty;
            if (string.IsNullOrWhiteSpace(rutaRelativa))
            {
                return false;
            }

            var rootFullPath = Path.GetFullPath(ResolveRootDirectory());
            var normalizedPrefix = rootFullPath.EndsWith(Path.DirectorySeparatorChar)
                ? rootFullPath
                : rootFullPath + Path.DirectorySeparatorChar;

            var sanitizedRelative = rutaRelativa.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            var candidate = Path.GetFullPath(Path.Combine(rootFullPath, sanitizedRelative));

            if (!candidate.StartsWith(normalizedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!File.Exists(candidate))
            {
                return false;
            }

            fullPath = candidate;
            return true;
        }

        public void DeleteFileIfExists(string rutaRelativa)
        {
            try
            {
                if (TryResolveExistingFilePath(rutaRelativa, out var fullPath))
                {
                    File.Delete(fullPath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo eliminar el archivo de comprobante {RutaRelativa}.", rutaRelativa);
            }
        }

        private string ResolveRootDirectory()
        {
            var configured = _options.Value.ComprobantesPath;
            if (string.IsNullOrWhiteSpace(configured))
            {
                configured = Path.Combine("Data", "Comprobantes");
            }

            return Path.IsPathRooted(configured)
                ? configured
                : Path.Combine(_hostEnvironment.ContentRootPath, configured);
        }

        private static async Task<bool> HasValidMagicHeaderAsync(Stream stream, string extension, CancellationToken cancellationToken)
        {
            var header = new byte[12];
            var bytesRead = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
            if (bytesRead < 4)
            {
                return false;
            }

            return extension.ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                ".png" => bytesRead >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
                ".gif" => header[0] == 'G' && header[1] == 'I' && header[2] == 'F',
                ".webp" => bytesRead >= 12
                           && header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
                           && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P',
                ".pdf" => header[0] == '%' && header[1] == 'P' && header[2] == 'D' && header[3] == 'F',
                _ => false
            };
        }
    }
}
