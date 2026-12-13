using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RingFeed.API.Data.Repositories;
using RingFeed.API.Models;
using RingFeed.API.Models.DTOs;

namespace RingFeed.API.Controllers
{
    // Okuma (GET) herkese açık; ekleme/güncelleme/silme yalnızca Admin rolüne açık.
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Role.Admin)]
    public class DataController : ControllerBase
    {
        private readonly IRingFeedRepository _repo;

        public DataController(IRingFeedRepository repo)
        {
            _repo = repo;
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
                champions = c.Champions.Select(ch => new { title = ch.Title, holder = ch.Holder }),
                roster = c.Roster.Select(r => r.Name).ToList()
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
            existingNews.Image = NullIfEmpty(dto.Image);
            existingNews.CompanyId = dto.CompanyId;
            // Yazar (AuthorId) güncellemede değişmez.

            await _repo.SaveChangesAsync();
            return Ok(new { message = "Haber güncellendi!" });
        }

        [HttpDelete("news/{id:int}")]
        public async Task<IActionResult> DeleteNews(int id)
        {
            var newsItem = await _repo.GetNewsByIdAsync(id);
            if (newsItem == null) return NotFound(new { message = "Haber bulunamadı!" });

            _repo.DeleteNews(newsItem);
            await _repo.SaveChangesAsync();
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
        // YARDIMCILAR
        // ==========================================
        private int? GetCurrentUserId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

        private static string? NullIfEmpty(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        // SQLite tarihleri "Kind = Unspecified" olarak geri okur; UTC olduğunu belirtiyoruz ki
        // JSON'a sonunda "Z" ile yazılsın ve tarayıcı yerel saate doğru çevirsin.
        private static EventResponse ToEventResponse(Event e) =>
            new(e.Id, e.Name, DateTime.SpecifyKind(e.StartsAtUtc, DateTimeKind.Utc));

        private record EventResponse(int id, string name, DateTime date);
    }
}
