namespace RingFeed.API.Models
{
    public class PowerRanking
    {
        public int Id { get; set; }
        public int Rank { get; set; }

        // 0 = listeye yeni giren
        public int PreviousRank { get; set; }
        public string Name { get; set; } = string.Empty;
        public int CompanyId { get; set; }
        public string Category { get; set; } = string.Empty; // "men" veya "women"
    }
}
