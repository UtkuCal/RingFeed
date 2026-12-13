namespace RingFeed.API.Models
{
    public class Blog
    {
        public int Id { get; set; }
        public string Author { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;

        // Önyüzde "27 Mar 2026" gibi gösterildiği için metin olarak tutuluyor.
        // Sıralama tarihe göre değil Id'ye göre yapılır (en yeni = en büyük Id).
        public string Date { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Excerpt { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }
}
