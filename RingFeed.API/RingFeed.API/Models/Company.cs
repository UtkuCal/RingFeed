using Microsoft.EntityFrameworkCore;

namespace RingFeed.API.Models
{
    public class Company
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public int Founded { get; set; }
        public string Owner { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        // Sosyal medya linkleri (ayrı tablo yerine Company tablosuna gömülü)
        public Socials? Socials { get; set; }

        // Bire çok (one-to-many) ilişkiler
        public List<Champion> Champions { get; set; } = new();
        public List<Roster> Roster { get; set; } = new();
    }

    [Owned]
    public class Socials
    {
        public string? Website { get; set; }
        public string? Youtube { get; set; }
        public string? Instagram { get; set; }
        public string? X { get; set; }
    }
}
