namespace RingFeed.API.Models
{
    public class Roster
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;

        // Bu güreşçinin hangi şirkette olduğu (Foreign Key)
        public int CompanyId { get; set; }
    }
}
