using System.Text.Json.Serialization;

namespace RingFeed.API.Models
{
    public class News
    {
        public int Id { get; set; }

        // Hangi şirkete ait olduğu (Company tablosuna Foreign Key)
        public int CompanyId { get; set; }

        public string Category { get; set; } = string.Empty;

        // Önyüzdeki tarih formatı metin olduğu için (örn. "23 Şub 2026") string tutuluyor.
        // Sıralama Id'ye göre yapılır (en yeni = en büyük Id).
        public string Date { get; set; } = string.Empty;

        public string Headline { get; set; } = string.Empty;

        public string Content { get; set; } = string.Empty;

        // Opsiyonel görsel adresi (yalnızca http/https)
        public string? Image { get; set; }

        // Haberi yazan kullanıcı. API cevabında kullanıcı nesnesi (e-posta, hash vb.)
        // asla dışarı verilmez; yalnızca Id gider.
        public int AuthorId { get; set; }
        [JsonIgnore] public User Author { get; set; } = null!;
    }
}
