using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RingFeed.API.Models;
using RingFeed.API.Services;

namespace RingFeed.API.Controllers
{
    // Haber görseli yükleme: yalnızca Admin. Dönen göreli yol haberin "image" alanına yazılır.
    [Route("api/upload")]
    [ApiController]
    [Authorize(Roles = Role.Admin)]
    public class UploadController : ControllerBase
    {
        // multipart sınırları ve başlıklar için görsel sınırının üstüne küçük bir pay
        private const long RequestLimit = ImageRules.MaxBytes + 64 * 1024;

        private readonly IImageStorage _storage;

        public UploadController(IImageStorage storage)
        {
            _storage = storage;
        }

        [HttpPost("image")]
        [RequestSizeLimit(RequestLimit)]
        [RequestFormLimits(MultipartBodyLengthLimit = RequestLimit)]
        public async Task<IActionResult> UploadImage()
        {
            // Form elle okunur: sınır aşıldığında ASP.NET'in İngilizce model doğrulama mesajı yerine
            // anlaşılır bir Türkçe mesaj dönebilmek için. Bu yüzden action parametre almaz
            // (parametre olursa çerçeve formu bizden önce okur).
            var cancellationToken = HttpContext.RequestAborted;
            if (!Request.HasFormContentType)
                return BadRequest(new { message = "Görsel multipart/form-data olarak gönderilmeli." });

            IFormCollection form;
            try
            {
                form = await Request.ReadFormAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException)
            {
                return StatusCode(StatusCodes.Status413PayloadTooLarge, new { message = "Görsel en fazla 5 MB olabilir." });
            }

            var file = form.Files.GetFile("file");
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "Bir görsel dosyası seçin." });
            if (file.Length > ImageRules.MaxBytes)
                return StatusCode(StatusCodes.Status413PayloadTooLarge, new { message = "Görsel en fazla 5 MB olabilir." });

            try
            {
                await using var stream = file.OpenReadStream();
                var path = await _storage.SaveAsync(stream, cancellationToken);
                return StatusCode(StatusCodes.Status201Created, new { path, message = "Görsel yüklendi!" });
            }
            catch (ImageValidationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}
