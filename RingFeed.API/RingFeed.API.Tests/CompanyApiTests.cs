using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

// Test sınıflarının her biri kendi API örneğini ve geçici veritabanını kullanır; fabrika bağlantı
// adresini ortam değişkeniyle de verdiği için sınıflar aynı anda değil, sırayla çalıştırılır.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace RingFeed.API.Tests;

/// <summary>
/// Yönetim panelinden şirket, şampiyonluk ve kadro yönetimi.
/// Ayrı bir veritabanı kullanır: ApiTests'teki "7 şirket" gibi sayım testlerini etkilemez.
/// </summary>
public class CompanyApiTests : IClassFixture<RingFeedApiFactory>
{
    private readonly RingFeedApiFactory _factory;
    public CompanyApiTests(RingFeedApiFactory factory) => _factory = factory;

    private static async Task<JsonElement> GetDataAsync(HttpClient client) =>
        JsonDocument.Parse(await client.GetStringAsync("/api/data")).RootElement;

    private static async Task<JsonElement?> GetCompanyAsync(HttpClient client, int id)
    {
        foreach (var c in (await GetDataAsync(client)).GetProperty("companies").EnumerateArray())
            if (c.GetProperty("id").GetInt32() == id) return c;
        return null;
    }

    private static async Task<int> ReadIdAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt32();

    private static object ValidCompany(string name, string? website = "https://example.com") => new
    {
        name,
        fullName = $"{name} Wrestling",
        founded = 2015,
        owner = "Test Sahibi",
        description = "Test şirketi",
        socials = new { website }
    };

    private async Task<(HttpClient Client, int CompanyId)> CreateCompanyAsync(string name)
    {
        var client = await _factory.CreateAdminClientAsync();
        var response = await client.PostAsJsonAsync("/api/data/company", ValidCompany(name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (client, await ReadIdAsync(response));
    }

    // ---------------- Okuma ----------------

    [Fact]
    public async Task GetData_SampiyonVeKadroIdIleDoner()
    {
        var wwe = (await GetDataAsync(_factory.CreateClient())).GetProperty("companies")[0];

        var champion = wwe.GetProperty("champions")[0];
        Assert.True(champion.GetProperty("id").GetInt32() > 0);
        Assert.False(string.IsNullOrEmpty(champion.GetProperty("holder").GetString()));

        var member = wwe.GetProperty("roster")[0];
        Assert.True(member.GetProperty("id").GetInt32() > 0);
        Assert.False(string.IsNullOrEmpty(member.GetProperty("name").GetString()));
    }

    // ---------------- Yetki ve doğrulama ----------------

    [Fact]
    public async Task Yazma_GirisYapmadan_401()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/data/company", ValidCompany("X"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync("/api/data/champion/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/data/roster",
            new { companyId = 1, names = new[] { "Biri" } })).StatusCode);
    }

    [Fact]
    public async Task SirketEkle_GecersizVeri_400VeTurkceMesaj()
    {
        var client = await _factory.CreateAdminClientAsync();
        var response = await client.PostAsJsonAsync("/api/data/company", new
        {
            name = "", fullName = "x", founded = 1500, owner = "o", description = "d",
            socials = new { website = "http://guvensiz.example" }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Kısa ad alanı zorunludur", body);
        Assert.Contains("1800 ile 2100", body);
        Assert.Contains("https://", body);
    }

    [Fact]
    public async Task SirketEkle_AyniKisaAd_409()
    {
        var client = await _factory.CreateAdminClientAsync();
        var response = await client.PostAsJsonAsync("/api/data/company", ValidCompany("wwe"));   // büyük/küçük harf duyarsız
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---------------- Şirket ----------------

    [Fact]
    public async Task SirketEkleVeGuncelle_SiteVerisindeGorunur()
    {
        var (client, id) = await CreateCompanyAsync("GCW");
        var company = (await GetCompanyAsync(client, id))!.Value;
        Assert.Equal("GCW", company.GetProperty("name").GetString());
        Assert.Equal("https://example.com", company.GetProperty("socials").GetProperty("website").GetString());

        // Tüm sosyal medya linkleri boşaltılınca socials alanı null olur
        var update = await client.PutAsJsonAsync($"/api/data/company/{id}", ValidCompany("GCW", website: null));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        company = (await GetCompanyAsync(client, id))!.Value;
        Assert.Equal(JsonValueKind.Null, company.GetProperty("socials").ValueKind);
    }

    [Fact]
    public async Task SirketSil_BagliHaberVarsa_409VeSilinmez()
    {
        var client = await _factory.CreateAdminClientAsync();
        var response = await client.DeleteAsync("/api/data/company/1");   // WWE: seed'de haberleri var

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("haber", await response.Content.ReadAsStringAsync());
        Assert.NotNull(await GetCompanyAsync(client, 1));
    }

    [Fact]
    public async Task SirketSil_SampiyonlukVeKadroylaBirlikteSilinir()
    {
        var (client, id) = await CreateCompanyAsync("DEL");
        var champion = await client.PostAsJsonAsync("/api/data/champion", new { companyId = id, title = "Kemer", holder = "Biri" });
        var championId = await ReadIdAsync(champion);
        await client.PostAsJsonAsync("/api/data/roster", new { companyId = id, names = new[] { "Biri", "Öteki" } });

        var delete = await client.DeleteAsync($"/api/data/company/{id}");
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        Assert.Null(await GetCompanyAsync(client, id));
        // Bağlı şampiyonluk da gitti
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/data/champion/{championId}")).StatusCode);
    }

    // ---------------- Şampiyonluk ----------------

    [Fact]
    public async Task Sampiyonluk_EkleSahibiDegistirSil()
    {
        var (client, id) = await CreateCompanyAsync("CHP");
        var created = await client.PostAsJsonAsync("/api/data/champion", new { companyId = id, title = "Dünya Kemeri", holder = "Eski Şampiyon" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var championId = await ReadIdAsync(created);

        var update = await client.PutAsJsonAsync($"/api/data/champion/{championId}", new { companyId = id, title = "Dünya Kemeri", holder = "Yeni Şampiyon" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var champion = (await GetCompanyAsync(client, id))!.Value.GetProperty("champions")[0];
        Assert.Equal("Yeni Şampiyon", champion.GetProperty("holder").GetString());

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/data/champion/{championId}")).StatusCode);
        Assert.Equal(0, (await GetCompanyAsync(client, id))!.Value.GetProperty("champions").GetArrayLength());
    }

    [Fact]
    public async Task Sampiyonluk_OlmayanSirket_400()
    {
        var client = await _factory.CreateAdminClientAsync();
        var response = await client.PostAsJsonAsync("/api/data/champion", new { companyId = 9999, title = "Kemer", holder = "Biri" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------------- Kadro ----------------

    [Fact]
    public async Task Kadro_TopluEkleme_BosVeTekrarlariAtlar()
    {
        var (client, id) = await CreateCompanyAsync("ROS");
        var response = await client.PostAsJsonAsync("/api/data/roster",
            new { companyId = id, names = new[] { "Effy", " ", "Mance Warner", "effy" } });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2, body.GetProperty("added").GetInt32());
        Assert.Equal("effy", body.GetProperty("skipped")[0].GetString());

        var roster = (await GetCompanyAsync(client, id))!.Value.GetProperty("roster");
        Assert.Equal(new[] { "Effy", "Mance Warner" }, roster.EnumerateArray().Select(r => r.GetProperty("name").GetString()));

        // Hepsi zaten kadrodaysa hiçbir şey eklenmez
        var again = await client.PostAsJsonAsync("/api/data/roster", new { companyId = id, names = new[] { "EFFY" } });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Kadro_BaskaSirketeTasinir_AyniIsimVarsa409()
    {
        var (client, from) = await CreateCompanyAsync("TRF");
        var (_, to) = await CreateCompanyAsync("TRT");
        await client.PostAsJsonAsync("/api/data/roster", new { companyId = from, names = new[] { "Transfer Edilen" } });
        await client.PostAsJsonAsync("/api/data/roster", new { companyId = to, names = new[] { "Zaten Orada" } });
        var memberId = (await GetCompanyAsync(client, from))!.Value.GetProperty("roster")[0].GetProperty("id").GetInt32();

        var conflict = await client.PutAsJsonAsync($"/api/data/roster/{memberId}", new { companyId = to, name = "zaten orada" });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        var move = await client.PutAsJsonAsync($"/api/data/roster/{memberId}", new { companyId = to, name = "Transfer Edilen" });
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);
        Assert.Equal(0, (await GetCompanyAsync(client, from))!.Value.GetProperty("roster").GetArrayLength());
        Assert.Equal(2, (await GetCompanyAsync(client, to))!.Value.GetProperty("roster").GetArrayLength());

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/data/roster/{memberId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/data/roster/{memberId}")).StatusCode);
    }
}
