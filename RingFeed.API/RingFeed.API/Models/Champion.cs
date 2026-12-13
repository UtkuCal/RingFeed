namespace RingFeed.API.Models
{
    public class Champion
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Holder { get; set; } = string.Empty;

        // Bu şampiyonluğun hangi şirkete ait olduğu (Foreign Key)
        public int CompanyId { get; set; }
    }
}
