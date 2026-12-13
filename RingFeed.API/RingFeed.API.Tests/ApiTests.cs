using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace RingFeed.API.Tests;

/// <summary>
/// API'nin uçtan uca davranışı: herkese açık okuma, giriş, yetki, doğrulama ve CRUD.
/// Tüm testler aynı geçici veritabanını paylaşır; her test kendi oluşturduğu kayıtla çalışır.
/// </summary>
public class ApiTests : IClassFixture<RingFeedApiFactory>
{
    private readonly RingFeedApiFactory _factory;
    public ApiTests(RingFeedApiFactory factory) => _factory = factory;

    private static async Task<JsonElement> GetDataAsync(HttpClient client)
    {
        var json = await client.GetStringAsync("/api/data");
        return JsonDocument.Parse(json).RootElement;
    }

    private static object ValidNews(int companyId = 1, string headline = "Test haberi") => new
    {
        companyId,
        headline,
        category = "Duyuru",
        date = "27 Kas 2026",
        content = "Test içeriği"
    };

    // ---------------- Herkese açık okuma ----------------

    [Fact]
    public async Task GetData_SeedVerisiniDoner()
    {
        var data = await GetDataAsync(_factory.CreateClient());

        Assert.Equal(7, data.GetProperty("companies").GetArrayLength());
        Assert.True(data.GetProperty("news").GetArrayLength() >= 110);
        Assert.Equal(20, data.GetProperty("powerRankings").GetArrayLength());
        Assert.True(data.GetProperty("blogs").GetArrayLength() >= 2);
    }

    [Fact]
    public async Task GetData_HaberlerEnYenidenEskiyeSirali()
    {
        var news = (await GetDataAsync(_factory.CreateClient())).GetProperty("news");
        var ids = news.EnumerateArray().Select(n => n.GetProperty("id").GetInt32()).ToList();

        Assert.Equal(ids.OrderByDescending(id => id), ids);
    }

    [Fact]
    public async Task GetData_KullaniciBilgisiSizdirmaz()
    {
        var json = await _factory.CreateClient().GetStringAsync("/api/data");

        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"author\":{", json);
    }

    // ---------------- Giriş ve yetki ----------------

    [Fact]
    public async Task Yazma_GirisYapmadan_401()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/data/news", ValidNews());
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_YanlisSifre_401()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { username = "admin", password = "yanlis-sifre" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_AdminRolunuDoner()
    {
        var client = await _factory.CreateAdminClientAsync();
        var me = JsonDocument.Parse(await client.GetStringAsync("/api/auth/me")).RootElement;

        Assert.Equal("admin", me.GetProperty("username").GetString());
        Assert.Contains("Admin", me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task Yazma_AdminOlmayanKullanici_403()
    {
        _factory.EnsureEditorUser();
        var token = await _factory.LoginAsync("editor", RingFeedApiFactory.EditorPassword);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync("/api/data/news", ValidNews());
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------------- Doğrulama ----------------

    [Fact]
    public async Task HaberEkle_BosBaslik_400VeTurkceMesaj()
    {
        var client = await _factory.CreateAdminClientAsync();
        var response = await client.PostAsJsonAsync("/api/data/news", new
        {
            companyId = 1, headline = "", category = "Duyuru", date = "1 Oca 2026", content = "x"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Başlık alanı zorunludur", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task HaberEkle_JavascriptGorselAdresi_400()
    {
        var client = await _factory.CreateAdminClientAsync();
        var response = await client.PostAsJsonAsync("/api/data/news", new
        {
            companyId = 1, headline = "Başlık", category = "Duyuru", date = "1 Oca 2026", content = "x",
            image = "javascript:alert(1)"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task HaberEkle_OlmayanSirket_400()
    {
        var client = await _factory.CreateAdminClientAsync();
        var response = await client.PostAsJsonAsync("/api/data/news", ValidNews(companyId: 9999));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SiralamaEkle_GecersizKategori_400()
    {
        var client = await _factory.CreateAdminClientAsync();
        var response = await client.PostAsJsonAsync("/api/data/ranking", new
        {
            rank = 1, previousRank = 0, name = "Test", companyId = 1, category = "kids"
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------------- Ekleme / güncelleme / silme ----------------

    [Fact]
    public async Task HaberEkle_ListeninEnUstundeVeYazarGirisYapanKullanici()
    {
        var client = await _factory.CreateAdminClientAsync();
        var headline = $"Yeni haber {Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync("/api/data/news", ValidNews(headline: headline));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var first = (await GetDataAsync(client)).GetProperty("news")[0];
        Assert.Equal(headline, first.GetProperty("headline").GetString());
        Assert.True(first.GetProperty("authorId").GetInt32() > 0);
    }

    [Fact]
    public async Task HaberGuncelleVeSil_Calisir()
    {
        var client = await _factory.CreateAdminClientAsync();
        var created = await client.PostAsJsonAsync("/api/data/news", ValidNews(headline: "Silinecek haber"));
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt32();

        var update = await client.PutAsJsonAsync($"/api/data/news/{id}", ValidNews(headline: "Güncellendi"));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var news = (await GetDataAsync(client)).GetProperty("news").EnumerateArray();
        Assert.Contains(news, n => n.GetProperty("id").GetInt32() == id && n.GetProperty("headline").GetString() == "Güncellendi");

        var delete = await client.DeleteAsync($"/api/data/news/{id}");
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        news = (await GetDataAsync(client)).GetProperty("news").EnumerateArray();
        Assert.DoesNotContain(news, n => n.GetProperty("id").GetInt32() == id);
    }

    [Fact]
    public async Task OlmayanKayit_404()
    {
        var client = await _factory.CreateAdminClientAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/data/news/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/data/blog/999999", new
        {
            author = "a", category = "b", date = "c", title = "d", excerpt = "e", content = "f"
        })).StatusCode);
    }

    // ---------------- Etkinlik / geri sayım ----------------

    [Fact]
    public async Task Etkinlik_GelecektekiEnYakiniNextEventOlur_VeTarihUtc()
    {
        var client = await _factory.CreateAdminClientAsync();
        var startsAt = DateTimeOffset.UtcNow.AddMinutes(30);   // seed'deki etkinlik geçmişte kaldı
        var response = await client.PostAsJsonAsync("/api/data/event", new { name = "Test Şovu", startsAt });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var next = (await GetDataAsync(client)).GetProperty("nextEvent");
        Assert.Equal("Test Şovu", next.GetProperty("name").GetString());
        // Tarayıcının yerel saate doğru çevirmesi için tarih "Z" (UTC) ile bitmeli
        Assert.EndsWith("Z", next.GetProperty("date").GetString());
    }
}
