using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RingFeed.API.Tests;

/// <summary>
/// Haber görseli yükleme: yetki, dosya türü (imza) kontrolü, boyut sınırı, sunma ve yetim dosya temizliği.
/// Kendi geçici veritabanını ve geçici uploads klasörünü kullanır.
/// </summary>
public class UploadApiTests : IClassFixture<RingFeedApiFactory>
{
    // 1x1 piksel geçerli PNG
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private readonly RingFeedApiFactory _factory;
    public UploadApiTests(RingFeedApiFactory factory) => _factory = factory;

    private static MultipartFormDataContent ImageForm(byte[] bytes, string fileName, string contentType)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private async Task<string> UploadPngAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/upload/image", ImageForm(Png, "a.png", "image/png"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("path").GetString()!;
    }

    private string DiskPath(string publicPath) => Path.Combine(_factory.UploadsPath, "news", Path.GetFileName(publicPath));

    private int FileCount() =>
        Directory.Exists(Path.Combine(_factory.UploadsPath, "news"))
            ? Directory.GetFiles(Path.Combine(_factory.UploadsPath, "news")).Length
            : 0;

    private static object News(string? image) => new
    {
        companyId = 1, headline = "Görselli haber", category = "Test", date = "14 Ara 2026", content = "x", image
    };

    [Fact]
    public async Task Yukleme_GirisYapmadan_401()
    {
        var response = await _factory.CreateClient().PostAsync("/api/upload/image", ImageForm(Png, "a.png", "image/png"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GecerliPng_YuklenirVeGuvenliBaslikIleSunulur()
    {
        var client = await _factory.CreateAdminClientAsync();
        var path = await UploadPngAsync(client);

        Assert.Matches(new Regex(@"^/uploads/news/[a-f0-9]{32}\.png$"), path);   // sunucunun ürettiği ad
        Assert.True(File.Exists(DiskPath(path)));

        var served = await _factory.CreateClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal("image/png", served.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", served.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(Png, await served.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("sahte.jpg", "image/jpeg", "<script>alert(1)</script>")]                                   // uzantı yalan söylüyor
    [InlineData("logo.svg", "image/svg+xml", "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>")]
    public async Task GorselOlmayanDosya_400VeDiskeYazilmaz(string fileName, string contentType, string content)
    {
        var client = await _factory.CreateAdminClientAsync();
        var before = FileCount();
        var response = await client.PostAsync("/api/upload/image",
            ImageForm(System.Text.Encoding.UTF8.GetBytes(content), fileName, contentType));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("JPEG, PNG veya WebP", await response.Content.ReadAsStringAsync());
        Assert.Equal(before, FileCount());
    }

    [Fact]
    public async Task BesMegabaytUstu_413VeDiskeYazilmaz()
    {
        var client = await _factory.CreateAdminClientAsync();
        var before = FileCount();
        var big = new byte[6 * 1024 * 1024];
        Png.AsSpan(0, 8).CopyTo(big);   // geçerli PNG imzası, ama sınırın üstünde

        var response = await client.PostAsync("/api/upload/image", ImageForm(big, "buyuk.png", "image/png"));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Contains("5 MB", await response.Content.ReadAsStringAsync());
        Assert.Equal(before, FileCount());
    }

    [Fact]
    public async Task HaberGorseli_DegisinceVeHaberSilininceEskiDosyaSilinir()
    {
        var client = await _factory.CreateAdminClientAsync();
        var first = await UploadPngAsync(client);
        var created = await client.PostAsJsonAsync("/api/data/news", News(first));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var newsId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt32();

        var second = await UploadPngAsync(client);
        var update = await client.PutAsJsonAsync($"/api/data/news/{newsId}", News(second));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.False(File.Exists(DiskPath(first)));   // değiştirilen görsel yetim kalmadı
        Assert.True(File.Exists(DiskPath(second)));

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/data/news/{newsId}")).StatusCode);
        Assert.False(File.Exists(DiskPath(second)));
    }

    [Fact]
    public async Task HaberGorseli_DisAdresKabulEdilir_GecersizGoreliYolReddedilir()
    {
        var client = await _factory.CreateAdminClientAsync();

        var external = await client.PostAsJsonAsync("/api/data/news", News("https://example.com/foto.jpg"));
        Assert.Equal(HttpStatusCode.Created, external.StatusCode);

        var traversal = await client.PostAsJsonAsync("/api/data/news", News("/uploads/news/../../appsettings.json"));
        Assert.Equal(HttpStatusCode.BadRequest, traversal.StatusCode);
    }
}
