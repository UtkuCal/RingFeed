using Microsoft.EntityFrameworkCore;
using RingFeed.API.Models;

namespace RingFeed.API.Data.Repositories
{
    // ARAYÜZ (INTERFACE) - Yapılacak işlerin listesi
    public interface IRingFeedRepository
    {
        Task<List<Company>> GetCompaniesWithDetailsAsync();
        Task<bool> CompanyExistsAsync(int id);

        Task<List<News>> GetAllNewsAsync();
        Task<News?> GetNewsByIdAsync(int id);
        Task AddNewsAsync(News news);
        void DeleteNews(News news);

        Task<List<Blog>> GetAllBlogsAsync();
        Task<Blog?> GetBlogByIdAsync(int id);
        Task AddBlogAsync(Blog blog);
        void DeleteBlog(Blog blog);

        Task<List<PowerRanking>> GetAllRankingsAsync();
        Task<PowerRanking?> GetRankingByIdAsync(int id);
        Task AddRankingAsync(PowerRanking ranking);
        void DeleteRanking(PowerRanking ranking);

        Task<List<Event>> GetAllEventsAsync();
        Task<Event?> GetEventByIdAsync(int id);
        Task AddEventAsync(Event ev);
        void DeleteEvent(Event ev);

        // Kullanıcı adı ile aktif kullanıcıyı rolleriyle birlikte getirir (login için)
        Task<User?> GetActiveUserWithRolesAsync(string username);
        Task<bool> UserExistsAsync(int id);

        Task SaveChangesAsync();
    }

    // UYGULAMA (IMPLEMENTATION) - İşlerin yapıldığı yer
    public class RingFeedRepository : IRingFeedRepository
    {
        private readonly AppDbContext _context;
        public RingFeedRepository(AppDbContext context) => _context = context;

        // Okuma sorgularında AsNoTracking: değişiklik takibi gerekmediği için daha hızlı.
        public Task<List<Company>> GetCompaniesWithDetailsAsync() =>
            _context.Companies.AsNoTracking()
                .Include(c => c.Champions)
                .Include(c => c.Roster)
                .OrderBy(c => c.Id)
                .AsSplitQuery()
                .ToListAsync();

        public Task<bool> CompanyExistsAsync(int id) => _context.Companies.AnyAsync(c => c.Id == id);

        // En yeni içerik en üstte: Id büyükten küçüğe.
        public Task<List<News>> GetAllNewsAsync() =>
            _context.News.AsNoTracking().OrderByDescending(n => n.Id).ToListAsync();
        public async Task<News?> GetNewsByIdAsync(int id) => await _context.News.FindAsync(id);
        public async Task AddNewsAsync(News news) => await _context.News.AddAsync(news);
        public void DeleteNews(News news) => _context.News.Remove(news);

        public Task<List<Blog>> GetAllBlogsAsync() =>
            _context.Blogs.AsNoTracking().OrderByDescending(b => b.Id).ToListAsync();
        public async Task<Blog?> GetBlogByIdAsync(int id) => await _context.Blogs.FindAsync(id);
        public async Task AddBlogAsync(Blog blog) => await _context.Blogs.AddAsync(blog);
        public void DeleteBlog(Blog blog) => _context.Blogs.Remove(blog);

        public Task<List<PowerRanking>> GetAllRankingsAsync() =>
            _context.PowerRankings.AsNoTracking().OrderBy(r => r.Category).ThenBy(r => r.Rank).ToListAsync();
        public async Task<PowerRanking?> GetRankingByIdAsync(int id) => await _context.PowerRankings.FindAsync(id);
        public async Task AddRankingAsync(PowerRanking ranking) => await _context.PowerRankings.AddAsync(ranking);
        public void DeleteRanking(PowerRanking ranking) => _context.PowerRankings.Remove(ranking);

        public Task<List<Event>> GetAllEventsAsync() =>
            _context.Events.AsNoTracking().OrderBy(e => e.StartsAtUtc).ToListAsync();
        public async Task<Event?> GetEventByIdAsync(int id) => await _context.Events.FindAsync(id);
        public async Task AddEventAsync(Event ev) => await _context.Events.AddAsync(ev);
        public void DeleteEvent(Event ev) => _context.Events.Remove(ev);

        public Task<User?> GetActiveUserWithRolesAsync(string username) =>
            _context.Users.AsNoTracking()
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .FirstOrDefaultAsync(u => u.Username == username && u.IsActive);

        public Task<bool> UserExistsAsync(int id) => _context.Users.AnyAsync(u => u.Id == id);

        public Task SaveChangesAsync() => _context.SaveChangesAsync();
    }
}
