using Microsoft.EntityFrameworkCore;
using RingFeed.API.Models;

namespace RingFeed.API.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        // Kimlik doğrulama tabloları
        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<UserRole> UserRoles => Set<UserRole>();

        // İçerik tabloları
        public DbSet<Company> Companies => Set<Company>();
        public DbSet<News> News => Set<News>();
        public DbSet<PowerRanking> PowerRankings => Set<PowerRanking>();
        public DbSet<Blog> Blogs => Set<Blog>();
        public DbSet<Event> Events => Set<Event>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Aynı kullanıcı adı / e-posta ile ikinci bir hesap açılamaz
            modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();
            modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();
            modelBuilder.Entity<Role>().HasIndex(r => r.Name).IsUnique();

            // UserRole için birleşik (composite) primary key
            modelBuilder.Entity<UserRole>()
                .HasKey(ur => new { ur.UserId, ur.RoleId });

            modelBuilder.Entity<UserRole>()
                .HasOne(ur => ur.User)
                .WithMany(u => u.UserRoles)
                .HasForeignKey(ur => ur.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserRole>()
                .HasOne(ur => ur.Role)
                .WithMany(r => r.UserRoles)
                .HasForeignKey(ur => ur.RoleId)
                .OnDelete(DeleteBehavior.Cascade);

            // Haber -> Yazar (kullanıcı silinirse haberleri yetim kalmasın diye Restrict)
            modelBuilder.Entity<News>()
                .HasOne(n => n.Author)
                .WithMany(u => u.News)
                .HasForeignKey(n => n.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            // Haber -> Şirket: artık olmayan bir şirket Id'si yazılamaz
            modelBuilder.Entity<News>()
                .HasOne<Company>()
                .WithMany()
                .HasForeignKey(n => n.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);

            // Sıralama -> Şirket
            modelBuilder.Entity<PowerRanking>()
                .HasOne<Company>()
                .WithMany()
                .HasForeignKey(r => r.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Event>().HasIndex(e => e.StartsAtUtc);
        }
    }
}
