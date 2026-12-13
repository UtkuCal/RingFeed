using Microsoft.EntityFrameworkCore;
using RingFeed.API.Models;

namespace RingFeed.API.Data.Repositories
{
    // ARAYÜZ (INTERFACE) - Yapılacak işlerin listesi
    public interface IRingFeedRepository
    {
        Task<List<Company>> GetCompaniesWithDetailsAsync();
        Task<bool> CompanyExistsAsync(int id);
        Task<Company?> GetCompanyByIdAsync(int id);
        Task<bool> CompanyNameTakenAsync(string name, int? exceptId = null);
        Task<(int News, int Rankings)> CountCompanyReferencesAsync(int id);
        Task AddCompanyAsync(Company company);
        void DeleteCompany(Company company);

        Task<Champion?> GetChampionByIdAsync(int id);
        Task AddChampionAsync(Champion champion);
        void DeleteChampion(Champion champion);

        Task<Roster?> GetRosterByIdAsync(int id);
        Task<List<string>> GetRosterNamesAsync(int companyId);
        Task AddRosterAsync(IEnumerable<Roster> members);
        void DeleteRoster(Roster member);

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

        // Şirket silinirken şampiyonluk ve kadro da silinsin diye birlikte yüklenir (cascade).
        public Task<Company?> GetCompanyByIdAsync(int id) =>
            _context.Companies.Include(c => c.Champions).Include(c => c.Roster)
                .AsSplitQuery().FirstOrDefaultAsync(c => c.Id == id);

        // Kısa ad (WWE, AEW...) sitede renk ve filtre için kullanılır: büyük/küçük harf duyarsız tekil olmalı.
        public Task<bool> CompanyNameTakenAsync(string name, int? exceptId = null)
        {
            var lowered = name.ToLower();
            return _context.Companies.AnyAsync(c => c.Name.ToLower() == lowered && (exceptId == null || c.Id != exceptId.Value));
        }

        public async Task<(int News, int Rankings)> CountCompanyReferencesAsync(int id) =>
            (await _context.News.CountAsync(n => n.CompanyId == id),
             await _context.PowerRankings.CountAsync(r => r.CompanyId == id));

        public async Task AddCompanyAsync(Company company) => await _context.Companies.AddAsync(company);
        public void DeleteCompany(Company company) => _context.Companies.Remove(company);

        // Champion ve Roster için DbSet tanımlı değil; DbSet eklemek tablo adını değiştirir
        // (Champion -> Champions) ve mevcut veritabanını bozar. Bu yüzden Set<T>() kullanılıyor.
        public async Task<Champion?> GetChampionByIdAsync(int id) => await _context.Set<Champion>().FindAsync(id);
        public async Task AddChampionAsync(Champion champion) => await _context.Set<Champion>().AddAsync(champion);
        public void DeleteChampion(Champion champion) => _context.Set<Champion>().Remove(champion);

        public async Task<Roster?> GetRosterByIdAsync(int id) => await _context.Set<Roster>().FindAsync(id);
        public Task<List<string>> GetRosterNamesAsync(int companyId) =>
            _context.Set<Roster>().AsNoTracking().Where(r => r.CompanyId == companyId).Select(r => r.Name).ToListAsync();
        public Task AddRosterAsync(IEnumerable<Roster> members) => _context.Set<Roster>().AddRangeAsync(members);
        public void DeleteRoster(Roster member) => _context.Set<Roster>().Remove(member);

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
