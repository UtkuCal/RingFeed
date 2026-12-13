using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using RingFeed.API.Data;
using RingFeed.API.Models;
using RingFeed.API.Security;

namespace RingFeed.API.Tests;

/// <summary>
/// API'yi bellekte (gerçek ağ olmadan) ayağa kaldırır. Her test sınıfı kendi geçici
/// SQLite veritabanını alır; data.json'daki örnek veri ve admin kullanıcısı otomatik yüklenir.
/// </summary>
public class RingFeedApiFactory : WebApplicationFactory<Program>
{
    public const string AdminPassword = "test-admin-sifre-123";
    public const string EditorPassword = "test-editor-sifre-123";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ringfeed-test-{Guid.NewGuid():N}.db");

    /// <summary>Yüklenen görseller için geçici klasör: testler gerçek uploads klasörüne yazmaz.</summary>
    public string UploadsPath { get; } = Path.Combine(Path.GetTempPath(), $"ringfeed-uploads-{Guid.NewGuid():N}");
    private string? _adminToken;

    public RingFeedApiFactory()
    {
        // DbSeeder admin şifresini bu ortam değişkeninden okur
        Environment.SetEnvironmentVariable("SEED_ADMIN_PASSWORD", AdminPassword);
        // Testler asla geliştirme veritabanına (ringfeed.db) dokunmasın: bağlantı adresi
        // hem ortam değişkeniyle hem de aşağıdaki UseSetting ile geçici dosyaya yönlendirilir.
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", $"Data Source={_dbPath}");
        Environment.SetEnvironmentVariable("Uploads__Path", UploadsPath);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
        builder.UseSetting("Uploads:Path", UploadsPath);
    }

    /// <summary>Admin olarak giriş yapar; token test sınıfı boyunca tekrar kullanılır
    /// (login uç noktasında dakikada 5 deneme sınırı var).</summary>
    public async Task<HttpClient> CreateAdminClientAsync()
    {
        _adminToken ??= await LoginAsync("admin", AdminPassword);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _adminToken);
        return client;
    }

    public async Task<string> LoginAsync(string username, string password)
    {
        var response = await CreateClient().PostAsJsonAsync("/api/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        return body!.AccessToken;
    }

    /// <summary>Rolü olmayan bir kullanıcıyı doğrudan veritabanına ekler (yetki testleri için).</summary>
    public void EnsureEditorUser()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (db.Users.Any(u => u.Username == "editor")) return;
        db.Users.Add(new User
        {
            Username = "editor",
            Email = "editor@ringfeed.local",
            PasswordHash = PasswordHasher.Hash(EditorPassword),
            IsActive = true
        });
        db.SaveChanges();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            try { File.Delete(file); } catch (IOException) { /* geçici dosya, önemli değil */ }
        }
        try { if (Directory.Exists(UploadsPath)) Directory.Delete(UploadsPath, recursive: true); }
        catch (IOException) { /* geçici klasör, önemli değil */ }
    }

    private sealed record LoginResponse(string AccessToken);
}
