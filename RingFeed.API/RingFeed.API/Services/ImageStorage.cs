using System.Text.RegularExpressions;

namespace RingFeed.API.Services
{
    /// <summary>
    /// Haber görsellerinin saklandığı yer. Şimdilik yerel disk (<see cref="LocalImageStorage"/>);
    /// canlı ortamda disk kalıcı değilse yalnızca bu arayüzün başka bir uygulaması yazılır
    /// (örn. bulut depolama), denetleyiciler değişmez.
    /// </summary>
    public interface IImageStorage
    {
        /// <summary>Dosyayı doğrular, kaydeder ve sitede kullanılacak göreli yolu döner
        /// (örn. <c>/uploads/news/3f2a...e1.jpg</c>).</summary>
        /// <exception cref="ImageValidationException">Dosya izin verilen bir görsel değilse.</exception>
        Task<string> SaveAsync(Stream content, CancellationToken cancellationToken = default);

        /// <summary>Yol bu depolamaya aitse dosyayı siler; dış adresleri (https://...) yok sayar.</summary>
        void Delete(string? path);
    }

    /// <summary>Kullanıcıya gösterilebilecek doğrulama hatası (mesajı Türkçe).</summary>
    public class ImageValidationException(string message) : Exception(message);

    public static class ImageRules
    {
        public const long MaxBytes = 5 * 1024 * 1024;
        public const string PublicPrefix = "/uploads/news/";

        // Sunucunun ürettiği dosya adları: 32 karakter hex + izin verilen uzantı
        private static readonly Regex OwnedPath = new(@"^/uploads/news/[a-f0-9]{32}\.(jpg|png|webp)$", RegexOptions.Compiled);

        public static bool IsOwnedPath(string? path) => path != null && OwnedPath.IsMatch(path);

        /// <summary>
        /// Dosya türünü uzantıya ya da istemcinin bildirdiği türe göre değil, ilk baytlara (imza) göre belirler.
        /// SVG bilerek desteklenmez: içine çalıştırılabilir betik gömülebilir.
        /// </summary>
        public static string? DetectExtension(ReadOnlySpan<byte> header)
        {
            if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
                return "jpg";
            if (header.Length >= 8 && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
                return "png";
            if (header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8))
                return "webp";
            return null;
        }
    }

    /// <summary>Görselleri API'nin içerik klasöründeki <c>uploads/news</c> altına yazar.</summary>
    public class LocalImageStorage : IImageStorage
    {
        private readonly string _newsDir;
        private readonly ILogger<LocalImageStorage> _logger;

        /// <summary>Statik dosya olarak <c>/uploads</c> adresinden sunulan kök klasör.</summary>
        public string RootPath { get; }

        public LocalImageStorage(IConfiguration configuration, IWebHostEnvironment env, ILogger<LocalImageStorage> logger)
        {
            RootPath = Path.GetFullPath(Path.Combine(env.ContentRootPath, configuration["Uploads:Path"] ?? "uploads"));
            _newsDir = Path.Combine(RootPath, "news");
            Directory.CreateDirectory(_newsDir);
            _logger = logger;
        }

        public async Task<string> SaveAsync(Stream content, CancellationToken cancellationToken = default)
        {
            // Sınırı aşan bir akış belleğe tamamen okunmasın: en fazla MaxBytes + 1 bayt kopyalanır.
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + read > ImageRules.MaxBytes)
                    throw new ImageValidationException("Görsel en fazla 5 MB olabilir.");
                buffer.Write(chunk, 0, read);
            }

            if (buffer.Length == 0) throw new ImageValidationException("Görsel dosyası boş.");

            var extension = ImageRules.DetectExtension(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 12)))
                ?? throw new ImageValidationException("Yalnızca JPEG, PNG veya WebP görseller yüklenebilir.");

            // Dosya adı kullanıcıdan alınmaz: klasör dışına yazma (path traversal) ve ad çakışması olmaz.
            var fileName = $"{Guid.NewGuid():N}.{extension}";
            await using (var file = new FileStream(Path.Combine(_newsDir, fileName), FileMode.CreateNew, FileAccess.Write))
            {
                buffer.Position = 0;
                await buffer.CopyToAsync(file, cancellationToken);
            }
            return ImageRules.PublicPrefix + fileName;
        }

        public void Delete(string? path)
        {
            if (!ImageRules.IsOwnedPath(path)) return;
            var fullPath = Path.Combine(_newsDir, Path.GetFileName(path!));
            try
            {
                File.Delete(fullPath);   // dosya yoksa hata vermez
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Silinemeyen bir görsel kaydı engellememeli; yalnızca loglanır.
                _logger.LogWarning(ex, "Görsel silinemedi: {Path}", fullPath);
            }
        }
    }
}
