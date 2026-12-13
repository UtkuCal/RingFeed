using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace RingFeed.API.Middlewares
{
    // Yakalanmamış tüm hataları tek yerde loglar ve istemciye standart bir JSON cevap döner.
    public class ExceptionMiddleware
    {
        // Türkçe karakterler "\u0131" gibi kaçırılmadan, okunur şekilde yazılsın
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
        };

        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMiddleware> _logger;
        private readonly IHostEnvironment _env;

        public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IHostEnvironment env)
        {
            _next = next;
            _logger = logger;
            _env = env;
        }

        public async Task InvokeAsync(HttpContext httpContext)
        {
            try
            {
                await _next(httpContext);
            }
            catch (BadHttpRequestException ex) when (!httpContext.Response.HasStarted)
            {
                // İstemci hatası (örn. 413: istek gövdesi çok büyük): 500 değil, asıl durum kodu dönsün.
                httpContext.Response.Clear();
                httpContext.Response.ContentType = "application/json; charset=utf-8";
                httpContext.Response.StatusCode = ex.StatusCode;
                var message = ex.StatusCode == StatusCodes.Status413PayloadTooLarge
                    ? "Gönderilen dosya çok büyük."
                    : "İstek okunamadı.";
                await httpContext.Response.WriteAsync(JsonSerializer.Serialize(new { statusCode = ex.StatusCode, message }, JsonOptions));
            }
            catch (Exception ex)
            {
                // Exception nesnesini doğrudan veriyoruz: mesajla birlikte stack trace de loglanır.
                _logger.LogError(ex, "İşlenmeyen hata: {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);

                // Cevap gönderilmeye başlandıysa artık durum kodu değiştirilemez.
                if (httpContext.Response.HasStarted) throw;

                httpContext.Response.Clear();
                httpContext.Response.ContentType = "application/json; charset=utf-8";
                httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

                var response = new
                {
                    statusCode = 500,
                    message = "Sunucu tarafında beklenmedik bir hata oluştu. Lütfen daha sonra tekrar deneyin.",
                    // Hata detayı yalnızca geliştirme ortamında gösterilir; canlıda iç bilgi sızdırmaz.
                    detail = _env.IsDevelopment() ? ex.Message : null
                };

                await httpContext.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
            }
        }
    }
}
