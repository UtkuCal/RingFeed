namespace RingFeed.API.Models
{
    // Ana sayfadaki geri sayımda gösterilen büyük şovlar
    public class Event
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;

        // Her zaman UTC olarak saklanır
        public DateTime StartsAtUtc { get; set; }
    }
}
