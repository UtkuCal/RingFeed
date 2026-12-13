using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RingFeed.API.Models;
using RingFeed.API.Security;

namespace RingFeed.API.Data
{
    public static class DbSeeder
    {
        public static void Seed(AppDbContext context, ILogger logger)
        {
            // Projede migration varsa onları uygula; yoksa şemayı modelden oluştur.
            // (İlk migration'ı eklediğinde kod değiştirmeden Migrate()'e geçer.)
            if (context.Database.GetMigrations().Any())
                context.Database.Migrate();
            else
                context.Database.EnsureCreated();

            var admin = SeedAdmin(context, logger);
            SeedContent(context, admin, logger);
        }

        // Admin rolü ve admin kullanıcısı: her biri yalnızca yoksa oluşturulur.
        private static User SeedAdmin(AppDbContext context, ILogger logger)
        {
            var adminRole = context.Roles.FirstOrDefault(r => r.Name == Role.Admin);
            if (adminRole == null)
            {
                adminRole = new Role { Name = Role.Admin };
                context.Roles.Add(adminRole);
                context.SaveChanges();
            }

            var admin = context.Users.FirstOrDefault(u => u.Username == "admin");
            if (admin != null) return admin;

            // Şifre kaynak kodda tutulmuyor: SEED_ADMIN_PASSWORD ortam değişkeni varsa o kullanılır,
            // yoksa rastgele bir şifre üretilip SADECE ilk oluşturmada konsola yazılır.
            var rawPassword = Environment.GetEnvironmentVariable("SEED_ADMIN_PASSWORD");
            if (string.IsNullOrWhiteSpace(rawPassword))
            {
                rawPassword = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(12));
                logger.LogWarning("SEED_ADMIN_PASSWORD tanımlı değil. Oluşturulan admin şifresi: {Password} (bir daha gösterilmeyecek)", rawPassword);
            }

            admin = new User
            {
                Username = "admin",
                Email = "admin@ringfeed.local",
                PasswordHash = PasswordHasher.Hash(rawPassword),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            admin.UserRoles.Add(new UserRole { User = admin, Role = adminRole });
            context.Users.Add(admin);
            context.SaveChanges();
            return admin;
        }

        // Örnek içerik: yalnızca veritabanında hiç şirket yoksa data.json'dan yüklenir.
        private static void SeedContent(AppDbContext context, User admin, ILogger logger)
        {
            if (context.Companies.Any()) return;

            var filePath = Path.Combine(AppContext.BaseDirectory, "data.json");
            if (!File.Exists(filePath))
            {
                logger.LogWarning("data.json bulunamadı ({Path}); örnek veri yüklenmedi.", filePath);
                return;
            }

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var data = JsonSerializer.Deserialize<SeedData>(File.ReadAllText(filePath), options);
            if (data == null) return;

            using var tx = context.Database.BeginTransaction();

            // 1) Şirketler. JSON'daki id ile veritabanının ürettiği id farklı olabilir;
            //    bu yüzden eşleştirme tablosu tutup haber/sıralama referanslarını ona göre çeviriyoruz.
            var companyIdMap = new Dictionary<int, int>();
            var seedCompanies = data.Companies ?? new List<CompanySeedDto>();
            var companies = seedCompanies.Select(c => new Company
            {
                Name = c.Name,
                FullName = c.FullName,
                Founded = c.Founded,
                Owner = c.Owner,
                Description = c.Description,
                Socials = c.Socials,
                Champions = (c.Champions ?? new List<ChampionSeedDto>())
                    .Select(ch => new Champion { Title = ch.Title, Holder = ch.Holder })
                    .ToList(),
                Roster = (c.Roster ?? new List<string>())
                    .Select(name => new Roster { Name = name })
                    .ToList()
            }).ToList();

            context.Companies.AddRange(companies);
            context.SaveChanges(); // Id'ler burada oluşur

            for (int i = 0; i < seedCompanies.Count; i++)
                companyIdMap[seedCompanies[i].Id] = companies[i].Id;

            int MapCompany(int jsonId) =>
                companyIdMap.TryGetValue(jsonId, out var dbId)
                    ? dbId
                    : throw new InvalidOperationException($"data.json: {jsonId} id'li şirket bulunamadı.");

            // 2) Haberler ve bloglar. JSON en yeniden eskiye sıralı; veritabanına eskiden yeniye
            //    ekliyoruz ki "en büyük Id = en yeni" kuralı admin panelinden eklenenlerle de tutarlı olsun.
            if (data.News != null)
            {
                context.News.AddRange(data.News.OrderBy(n => n.Id).Select(n => new News
                {
                    CompanyId = MapCompany(n.CompanyId),
                    Category = n.Category,
                    Date = n.Date,
                    Headline = n.Headline,
                    Content = n.Content,
                    Image = n.Image,
                    AuthorId = admin.Id
                }));
            }

            if (data.Blogs != null)
            {
                context.Blogs.AddRange(data.Blogs.OrderBy(b => b.Id).Select(b => new Blog
                {
                    Author = b.Author,
                    Category = b.Category,
                    Date = b.Date,
                    Title = b.Title,
                    Excerpt = b.Excerpt,
                    Content = b.Content
                }));
            }

            if (data.PowerRankings != null)
            {
                context.PowerRankings.AddRange(data.PowerRankings.Select(r => new PowerRanking
                {
                    Rank = r.Rank,
                    PreviousRank = r.PreviousRank,
                    Name = r.Name,
                    CompanyId = MapCompany(r.CompanyId),
                    Category = r.Category
                }));
            }

            if (data.Events != null)
            {
                context.Events.AddRange(data.Events.Select(e => new Event
                {
                    Name = e.Name,
                    StartsAtUtc = e.Date.UtcDateTime
                }));
            }

            context.SaveChanges();
            tx.Commit();
            logger.LogInformation("Örnek veri yüklendi: {Companies} şirket, {News} haber.", companies.Count, data.News?.Count ?? 0);
        }
    }

    // ---- data.json'un yapısıyla birebir eşleşen ara sınıflar ----
    // (Gerçek modellere doğrudan deserialize etmek yerine; böylece JSON'daki id'ler
    //  veritabanına yazılmaz ve roster gibi farklı şekilli alanlar dönüştürülebilir.)

    public class SeedData
    {
        public List<CompanySeedDto>? Companies { get; set; }
        public List<NewsSeedDto>? News { get; set; }
        public List<PowerRankingSeedDto>? PowerRankings { get; set; }
        public List<BlogSeedDto>? Blogs { get; set; }
        public List<EventSeedDto>? Events { get; set; }
    }

    public class CompanySeedDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public int Founded { get; set; }
        public string Owner { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public Socials? Socials { get; set; }
        public List<ChampionSeedDto>? Champions { get; set; }
        public List<string>? Roster { get; set; }
    }

    public class ChampionSeedDto
    {
        public string Title { get; set; } = string.Empty;
        public string Holder { get; set; } = string.Empty;
    }

    public class NewsSeedDto
    {
        public int Id { get; set; }
        public int CompanyId { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string Headline { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string? Image { get; set; }
    }

    public class BlogSeedDto
    {
        public int Id { get; set; }
        public string Author { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Excerpt { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }

    public class PowerRankingSeedDto
    {
        public int Rank { get; set; }
        public int PreviousRank { get; set; }
        public string Name { get; set; } = string.Empty;
        public int CompanyId { get; set; }
        public string Category { get; set; } = string.Empty;
    }

    public class EventSeedDto
    {
        public string Name { get; set; } = string.Empty;
        public DateTimeOffset Date { get; set; }
    }
}
