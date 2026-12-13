using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RingFeed.API.Data.Repositories;
using RingFeed.API.Models;
using RingFeed.API.Models.DTOs;
using RingFeed.API.Services;

namespace RingFeed.API.Controllers
{
    // Okuma (GET) herkese açık; ekleme/güncelleme/silme yalnızca Admin rolüne açık.
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Role.Admin)]
    public class DataController : ControllerBase
    {
        private readonly IRingFeedRepository _repo;
        private readonly IImageStorage _images;

        public DataController(IRingFeedRepository repo, IImageStorage images)
        {
            _repo = repo;
            _images = images;
        }

        // ==========================================
        // 1. TÜM VERİLERİ SİTEYE GÖNDERME (GET)
        // ==========================================
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetAllData()
        {
            var companiesRaw = await _repo.GetCompaniesWithDetailsAsync();
            var companiesFormatted = companiesRaw.Select(c => new
            {
                id = c.Id,
                name = c.Name,
                fullName = c.FullName,
                founded = c.Founded,
                owner = c.Owner,
                description = c.Description,
                socials = c.Socials,
                // Id'ler yönetim panelinde düzenleme/silme için gerekli
                champions = c.Champions.OrderBy(ch => ch.Id).Select(ch => new { id = ch.Id, title = ch.Title, holder = ch.Holder }),
                roster = c.Roster.OrderBy(r => r.Id).Select(r => new { id = r.Id, name = r.Name })
            });

            var events = (await _repo.GetAllEventsAsync()).Select(ToEventResponse).ToList();
            var now = DateTime.UtcNow;

            var result = new
            {
                companies = companiesFormatted,
                news = await _repo.GetAllNewsAsync(),
                blogs = await _repo.GetAllBlogsAsync(),
                powerRankings = await _repo.GetAllRankingsAsync(),
                // Ana sayfadaki geri sayım için: henüz başlamamış en yakın şov (yoksa null)
                nextEvent = events.FirstOrDefault(e => e.date > now),
                events
            };

            return Ok(result);
        }

        // ==========================================
        // 2. HABER İŞLEMLERİ
        // ==========================================
        [HttpPost("news")]
        public async Task<IActionResult> AddNews([FromBody] NewsDto dto)
        {
            if (!await _repo.CompanyExistsAsync(dto.CompanyId))
                return BadRequest(new { message = "Seçilen şirket bulunamadı." });

            var authorId = GetCurrentUserId();
            if (authorId == null || !await _repo.UserExistsAsync(authorId.Value))
                return Unauthorized(new { message = "Oturum geçersiz. Lütfen tekrar giriş yapın." });

            var newNews = new News
            {
                Headline = dto.Headline.Trim(),
                Category = dto.Category.Trim(),
                Date = dto.Date.Trim(),
                Content = dto.Content.Trim(),
                Image = NullIfEmpty(dto.Image),
                CompanyId = dto.CompanyId,
                // Yazar istemciden alınmaz; giriş yapmış kullanıcıdır.
                AuthorId = authorId.Value
            };
            await _repo.AddNewsAsync(newNews);
            await _repo.SaveChangesAsync();
            return StatusCode(StatusCodes.Status201Created, new { id = newNews.Id, message = "Haber eklendi!" });
        }

        [HttpPut("news/{id:int}")]
        public async Task<IActionResult> UpdateNews(int id, [FromBody] NewsDto dto)
        {
            var existingNews = await _repo.GetNewsByIdAsync(id);
            if (existingNews == null) return NotFound(new { message = "Haber bulunamadı!" });

            if (!await _repo.CompanyExistsAsync(dto.CompanyId))
                return BadRequest(new { message = "Seçilen şirket bulunamadı." });

            existingNews.Headline = dto.Headline.Trim();
            existingNews.Category = dto.Category.Trim();
            existingNews.Date = dto.Date.Trim();
            existingNews.Content = dto.Content.Trim();
            var oldImage = existingNews.Image;
            existingNews.Image = NullIfEmpty(dto.Image);
            existingNews.CompanyId = dto.CompanyId;
            // Yazar (AuthorId) güncellemede değişmez.

            await _repo.SaveChangesAsync();
            // Görsel değiştiyse ya da kaldırıldıysa eski yüklenmiş dosya diskte yetim kalmasın
            if (oldImage != existingNews.Image) _images.Delete(oldImage);
            return Ok(new { message = "Haber güncellendi!" });
        }

        [HttpDelete("news/{id:int}")]
        public async Task<IActionResult> DeleteNews(int id)
        {
            var newsItem = await _repo.GetNewsByIdAsync(id);
            if (newsItem == null) return NotFound(new { message = "Haber bulunamadı!" });

            _repo.DeleteNews(newsItem);
            await _repo.SaveChangesAsync();
            _images.Delete(newsItem.Image);   // kayıt silindikten sonra (dış adreslere dokunmaz)
            return Ok(new { message = "Haber silindi!" });
        }

        // ==========================================
        // 3. BLOG İŞLEMLERİ
        // ==========================================
        [HttpPost("blog")]
        public async Task<IActionResult> AddBlog([FromBody] BlogDto dto)
        {
            var newBlog = new Blog
            {
                Author = dto.Author.Trim(),
                Category = dto.Category.Trim(),
                Date = dto.Date.Trim(),
                Title = dto.Title.Trim(),
                Excerpt = dto.Excerpt.Trim(),
                Content = dto.Content.Trim()
            };
            await _repo.AddBlogAsync(newBlog);
            await _repo.SaveChangesAsync();
            return StatusCode(StatusCodes.Status201Created, new { id = newBlog.Id, message = "Blog eklendi!" });
        }

        [HttpPut("blog/{id:int}")]
        public async Task<IActionResult> UpdateBlog(int id, [FromBody] BlogDto dto)
        {
            var existingBlog = await _repo.GetBlogByIdAsync(id);
            if (existingBlog == null) return NotFound(new { message = "Blog bulunamadı!" });

            existingBlog.Author = dto.Author.Trim();
            existingBlog.Category = dto.Category.Trim();
            existingBlog.Date = dto.Date.Trim();
            existingBlog.Title = dto.Title.Trim();
            existingBlog.Excerpt = dto.Excerpt.Trim();
            existingBlog.Content = dto.Content.Trim();

            await _repo.SaveChangesAsync();
            return Ok(new { message = "Blog güncellendi!" });
        }

        [HttpDelete("blog/{id:int}")]
        public async Task<IActionResult> DeleteBlog(int id)
        {
            var blogItem = await _repo.GetBlogByIdAsync(id);
            if (blogItem == null) return NotFound(new { message = "Blog bulunamadı!" });

            _repo.DeleteBlog(blogItem);
            await _repo.SaveChangesAsync();
            return Ok(new { message = "Blog silindi!" });
        }

        // ==========================================
        // 4. SIRALAMA İŞLEMLERİ
        // ==========================================
        [HttpPost("ranking")]
        public async Task<IActionResult> AddRanking([FromBody] PowerRankingDto dto)
        {
            if (!await _repo.CompanyExistsAsync(dto.CompanyId))
                return BadRequest(new { message = "Seçilen şirket bulunamadı." });

            var newRank = new PowerRanking
            {
                Rank = dto.Rank,
                Name = dto.Name.Trim(),
                CompanyId = dto.CompanyId,
                Category = dto.Category,
                PreviousRank = dto.PreviousRank
            };
            await _repo.AddRankingAsync(newRank);
            await _repo.SaveChangesAsync();
            return StatusCode(StatusCodes.Status201Created, new { id = newRank.Id, message = "Sıralama eklendi!" });
        }

        [HttpPut("ranking/{id:int}")]
        public async Task<IActionResult> UpdateRanking(int id, [FromBody] PowerRankingDto dto)
        {
            var existingRank = await _repo.GetRankingByIdAsync(id);
            if (existingRank == null) return NotFound(new { message = "Sıralama bulunamadı!" });

            if (!await _repo.CompanyExistsAsync(dto.CompanyId))
                return BadRequest(new { message = "Seçilen şirket bulunamadı." });

            existingRank.Rank = dto.Rank;
            existingRank.Name = dto.Name.Trim();
            existingRank.CompanyId = dto.CompanyId;
            existingRank.Category = dto.Category;
            existingRank.PreviousRank = dto.PreviousRank;

            await _repo.SaveChangesAsync();
            return Ok(new { message = "Sıralama güncellendi!" });
        }

        [HttpDelete("ranking/{id:int}")]
        public async Task<IActionResult> DeleteRanking(int id)
        {
            var rankItem = await _repo.GetRankingByIdAsync(id);
            if (rankItem == null) return NotFound(new { message = "Sıralama bulunamadı!" });

            _repo.DeleteRanking(rankItem);
            await _repo.SaveChangesAsync();
            return Ok(new { message = "Sıralama silindi!" });
        }

        // ==========================================
        // 5. ETKİNLİK (GERİ SAYIM) İŞLEMLERİ
        // ==========================================
        [HttpPost("event")]
        public async Task<IActionResult> AddEvent([FromBody] EventDto dto)
        {
            var ev = new Event { Name = dto.Name.Trim(), StartsAtUtc = dto.StartsAt!.Value.UtcDateTime };
            await _repo.AddEventAsync(ev);
            await _repo.SaveChangesAsync();
            return StatusCode(StatusCodes.Status201Created, new { id = ev.Id, message = "Etkinlik eklendi!" });
        }

        [HttpPut("event/{id:int}")]
        public async Task<IActionResult> UpdateEvent(int id, [FromBody] EventDto dto)
        {
            var ev = await _repo.GetEventByIdAsync(id);
            if (ev == null) return NotFound(new { message = "Etkinlik bulunamadı!" });

            ev.Name = dto.Name.Trim();
            ev.StartsAtUtc = dto.StartsAt!.Value.UtcDateTime;
            await _repo.SaveChangesAsync();
            return Ok(new { message = "Etkinlik güncellendi!" });
        }

        [HttpDelete("event/{id:int}")]
        public async Task<IActionResult> DeleteEvent(int id)
        {
            var ev = await _repo.GetEventByIdAsync(id);
            if (ev == null) return NotFound(new { message = "Etkinlik bulunamadı!" });

            _repo.DeleteEvent(ev);
            await _repo.SaveChangesAsync();
            return Ok(new { message = "Etkinlik silindi!" });
        }

        // ==========================================
        // 6. ŞİRKET İŞLEMLERİ
        // ==========================================
        [HttpPost("company")]
        public async Task<IActionResult> AddCompany([FromBody] CompanyDto dto)
        {
            var name = dto.Name.Trim();
            if (await _repo.CompanyNameTakenAsync(name))
                return Conflict(new { message = $"\"{name}\" adlı bir şirket zaten var." });

            var company = new Company();
            ApplyCompany(company, dto);
            await _repo.AddCompanyAsync(company);
            await _repo.SaveChangesAsync();
            return StatusCode(StatusCodes.Status201Created, new { id = company.Id, message = "Şirket eklendi!" });
        }

        [HttpPut("company/{id:int}")]
        public async Task<IActionResult> UpdateCompany(int id, [FromBody] CompanyDto dto)
        {
            var company = await _repo.GetCompanyByIdAsync(id);
            if (company == null) return NotFound(new { message = "Şirket bulunamadı!" });

            var name = dto.Name.Trim();
            if (await _repo.CompanyNameTakenAsync(name, exceptId: id))
                return Conflict(new { message = $"\"{name}\" adlı başka bir şirket zaten var." });

            ApplyCompany(company, dto);
            await _repo.SaveChangesAsync();
            return Ok(new { message = "Şirket güncellendi!" });
        }

        [HttpDelete("company/{id:int}")]
        public async Task<IActionResult> DeleteCompany(int id)
        {
            var company = await _repo.GetCompanyByIdAsync(id);
            if (company == null) return NotFound(new { message = "Şirket bulunamadı!" });

            // Haberler ve sıralamalar şirketsiz kalmasın: önce onlar taşınmalı ya da silinmeli.
            var (news, rankings) = await _repo.CountCompanyReferencesAsync(id);
            if (news > 0 || rankings > 0)
                return Conflict(new
                {
                    message = $"Bu şirkete bağlı {news} haber ve {rankings} sıralama var. Önce onları başka bir şirkete taşı veya sil."
                });

            var champions = company.Champions.Count;
            var roster = company.Roster.Count;
            _repo.DeleteCompany(company);   // şampiyonluklar ve kadro da silinir (cascade)
            await _repo.SaveChangesAsync();
            return Ok(new { message = $"Şirket silindi ({champions} şampiyonluk ve {roster} kadro kaydıyla birlikte)." });
        }

        // ==========================================
        // 7. ŞAMPİYONLUK İŞLEMLERİ
        // ==========================================
        [HttpPost("champion")]
        public async Task<IActionResult> AddChampion([FromBody] ChampionDto dto)
        {
            if (!await _repo.CompanyExistsAsync(dto.CompanyId))
                return BadRequest(new { message = "Seçilen şirket bulunamadı." });

            var champion = new Champion { CompanyId = dto.CompanyId, Title = dto.Title.Trim(), Holder = dto.Holder.Trim() };
            await _repo.AddChampionAsync(champion);
            await _repo.SaveChangesAsync();
            return StatusCode(StatusCodes.Status201Created, new { id = champion.Id, message = "Şampiyonluk eklendi!" });
        }

        [HttpPut("champion/{id:int}")]
        public async Task<IActionResult> UpdateChampion(int id, [FromBody] ChampionDto dto)
        {
            var champion = await _repo.GetChampionByIdAsync(id);
            if (champion == null) return NotFound(new { message = "Şampiyonluk bulunamadı!" });

            if (!await _repo.CompanyExistsAsync(dto.CompanyId))
                return BadRequest(new { message = "Seçilen şirket bulunamadı." });

            champion.CompanyId = dto.CompanyId;
            champion.Title = dto.Title.Trim();
            champion.Holder = dto.Holder.Trim();
            await _repo.SaveChangesAsync();
            return Ok(new { message = "Şampiyonluk güncellendi!" });
        }

        [HttpDelete("champion/{id:int}")]
        public async Task<IActionResult> DeleteChampion(int id)
        {
            var champion = await _repo.GetChampionByIdAsync(id);
            if (champion == null) return NotFound(new { message = "Şampiyonluk bulunamadı!" });

            _repo.DeleteChampion(champion);
            await _repo.SaveChangesAsync();
            return Ok(new { message = "Şampiyonluk silindi!" });
        }

        // ==========================================
        // 8. KADRO İŞLEMLERİ
        // ==========================================
        // Toplu ekleme: boş isimler atlanır, kadroda zaten olanlar (büyük/küçük harf duyarsız) eklenmez.
        [HttpPost("roster")]
        public async Task<IActionResult> AddRoster([FromBody] RosterAddDto dto)
        {
            if (!await _repo.CompanyExistsAsync(dto.CompanyId))
                return BadRequest(new { message = "Seçilen şirket bulunamadı." });

            var known = new HashSet<string>(await _repo.GetRosterNamesAsync(dto.CompanyId), StringComparer.OrdinalIgnoreCase);
            var added = new List<string>();
            var skipped = new List<string>();
            foreach (var raw in dto.Names)
            {
                var name = (raw ?? string.Empty).Trim();
                if (name.Length == 0) continue;
                if (name.Length > RosterNameMaxLength)
                    return BadRequest(new { message = $"İsimler en fazla {RosterNameMaxLength} karakter olabilir." });
                if (known.Add(name)) added.Add(name);
                else skipped.Add(name);
            }

            if (added.Count == 0)
                return BadRequest(new
                {
                    message = skipped.Count > 0 ? "Girilen isimlerin hepsi zaten kadroda." : "En az bir isim girin.",
                    skipped
                });

            await _repo.AddRosterAsync(added.Select(name => new Roster { CompanyId = dto.CompanyId, Name = name }));
            await _repo.SaveChangesAsync();
            var message = skipped.Count > 0
                ? $"{added.Count} isim eklendi, {skipped.Count} isim zaten kadroda olduğu için atlandı."
                : $"{added.Count} isim eklendi!";
            return StatusCode(StatusCodes.Status201Created, new { added = added.Count, skipped, message });
        }

        // İsim düzeltme ya da başka şirkete transfer
        [HttpPut("roster/{id:int}")]
        public async Task<IActionResult> UpdateRoster(int id, [FromBody] RosterUpdateDto dto)
        {
            var member = await _repo.GetRosterByIdAsync(id);
            if (member == null) return NotFound(new { message = "Kadro kaydı bulunamadı!" });

            if (!await _repo.CompanyExistsAsync(dto.CompanyId))
                return BadRequest(new { message = "Seçilen şirket bulunamadı." });

            var name = dto.Name.Trim();
            var sameRecord = dto.CompanyId == member.CompanyId && string.Equals(name, member.Name, StringComparison.OrdinalIgnoreCase);
            if (!sameRecord && (await _repo.GetRosterNamesAsync(dto.CompanyId)).Contains(name, StringComparer.OrdinalIgnoreCase))
                return Conflict(new { message = $"\"{name}\" seçilen şirketin kadrosunda zaten var." });

            member.CompanyId = dto.CompanyId;
            member.Name = name;
            await _repo.SaveChangesAsync();
            return Ok(new { message = "Kadro kaydı güncellendi!" });
        }

        [HttpDelete("roster/{id:int}")]
        public async Task<IActionResult> DeleteRoster(int id)
        {
            var member = await _repo.GetRosterByIdAsync(id);
            if (member == null) return NotFound(new { message = "Kadro kaydı bulunamadı!" });

            _repo.DeleteRoster(member);
            await _repo.SaveChangesAsync();
            return Ok(new { message = "Kadrodan çıkarıldı!" });
        }

        // ==========================================
        // YARDIMCILAR
        // ==========================================
        private int? GetCurrentUserId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

        private static string? NullIfEmpty(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private const int RosterNameMaxLength = 100;

        private static void ApplyCompany(Company company, CompanyDto dto)
        {
            company.Name = dto.Name.Trim();
            company.FullName = dto.FullName.Trim();
            company.Founded = dto.Founded;
            company.Owner = dto.Owner.Trim();
            company.Description = dto.Description.Trim();

            var socials = new Socials
            {
                Website = NullIfEmpty(dto.Socials?.Website),
                Youtube = NullIfEmpty(dto.Socials?.Youtube),
                Instagram = NullIfEmpty(dto.Socials?.Instagram),
                X = NullIfEmpty(dto.Socials?.X)
            };
            // Hiç link yoksa sitede boş sosyal medya alanı oluşmasın
            var hasAny = (socials.Website ?? socials.Youtube ?? socials.Instagram ?? socials.X) is not null;
            company.Socials = hasAny ? socials : null;
        }

        // SQLite tarihleri "Kind = Unspecified" olarak geri okur; UTC olduğunu belirtiyoruz ki
        // JSON'a sonunda "Z" ile yazılsın ve tarayıcı yerel saate doğru çevirsin.
        private static EventResponse ToEventResponse(Event e) =>
            new(e.Id, e.Name, DateTime.SpecifyKind(e.StartsAtUtc, DateTimeKind.Utc));

        private record EventResponse(int id, string name, DateTime date);
    }
}
