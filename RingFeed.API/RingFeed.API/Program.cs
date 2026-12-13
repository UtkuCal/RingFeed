using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using RingFeed.API.Data;
using RingFeed.API.Data.Repositories;
using RingFeed.API.Middlewares;
using RingFeed.API.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. VERİTABANI
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. REPOSITORY (Dependency Injection)
builder.Services.AddScoped<IRingFeedRepository, RingFeedRepository>();

// Haber görselleri: şimdilik yerel disk. Canlı ortamda yalnızca IImageStorage uygulaması değişir.
builder.Services.AddSingleton<LocalImageStorage>();
builder.Services.AddSingleton<IImageStorage>(sp => sp.GetRequiredService<LocalImageStorage>());

builder.Services.AddControllers()
    // Türkçe karakterler JSON'da "\u0131" gibi kaçırılmadan yazılsın
    .AddJsonOptions(o => o.JsonSerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 3. KİMLİK DOĞRULAMA (Bearer Token)
// ASP.NET Core'un yerleşik bearer token desteği: /api/auth/login'de üretilen token,
// "Authorization: Bearer <token>" başlığıyla doğrulanır. Ek paket veya gizli anahtar gerekmez;
// token'lar Data Protection anahtarlarıyla şifrelenir.
builder.Services
    .AddAuthentication(BearerTokenDefaults.AuthenticationScheme)
    .AddBearerToken(options =>
    {
        options.BearerTokenExpiration = TimeSpan.FromHours(
            builder.Configuration.GetValue("Auth:TokenLifetimeHours", 4));
    });
builder.Services.AddAuthorization();

// 4. LOGIN DENEMESİ SINIRI (kaba kuvvet / brute-force saldırılarına karşı)
// Aynı IP adresinden dakikada en fazla 5 login denemesi.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

// 5. CORS: yalnızca appsettings'te listelenen adreslerdeki frontend API'ye erişebilir.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins)
              .WithHeaders("Content-Type", "Authorization")
              .WithMethods("GET", "POST", "PUT", "DELETE"));
});

var app = builder.Build();

// 6. VERİTABANI OLUŞTURMA + ÖRNEK VERİ (SEEDING)
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");
    DbSeeder.Seed(context, logger);
}

// 7. GLOBAL HATA YÖNETİMİ: en başta ki tüm boru hattını kapsasın.
app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// 8. YÜKLENEN GÖRSELLER: yalnızca uploads klasörü /uploads adresinden sunulur.
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(app.Services.GetRequiredService<LocalImageStorage>().RootPath),
    RequestPath = "/uploads",
    OnPrepareResponse = ctx =>
    {
        // Tarayıcı türü tahmin etmeye çalışmasın; dosya adları benzersiz olduğu için uzun süre önbelleklenebilir.
        ctx.Context.Response.Headers.XContentTypeOptions = "nosniff";
        ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    }
});

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Entegrasyon testlerinin (WebApplicationFactory<Program>) uygulamaya erişebilmesi için
public partial class Program { }
