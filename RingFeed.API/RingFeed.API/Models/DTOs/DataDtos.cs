using System.ComponentModel.DataAnnotations;

namespace RingFeed.API.Models.DTOs
{
    // [ApiController] sayesinde bu kurallara uymayan istekler otomatik olarak
    // 400 Bad Request + hata detaylarıyla geri döner; controller'a hiç ulaşmaz.

    internal static class Msg
    {
        public const string Required = "{0} alanı zorunludur.";
        public const string MaxLength = "{0} en fazla {1} karakter olabilir.";
        public const string Range = "{0} değeri {1} ile {2} arasında olmalıdır.";
    }

    public class NewsDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir şirket seçin.")]
        [Display(Name = "Şirket")]
        public int CompanyId { get; set; }

        [Required(ErrorMessage = Msg.Required), StringLength(200, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Başlık")]
        public string Headline { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(50, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Kategori")]
        public string Category { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(30, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Tarih")]
        public string Date { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(10000, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "İçerik")]
        public string Content { get; set; } = string.Empty;

        // Opsiyonel: http(s) adresi ya da panelden yüklenmiş bir görselin göreli yolu (/uploads/news/...).
        // Göreli yol sayesinde site başka bir adrese taşındığında yüklenen görseller bozulmaz.
        [StringLength(500, ErrorMessage = Msg.MaxLength)]
        [RegularExpression(@"^(https?://\S+|/uploads/news/[a-f0-9]{32}\.(jpg|png|webp))$",
            ErrorMessage = "Görsel adresi http:// veya https:// ile başlamalı ya da panelden yüklenmiş olmalı.")]
        [Display(Name = "Görsel adresi")]
        public string? Image { get; set; }
    }

    public class BlogDto
    {
        [Required(ErrorMessage = Msg.Required), StringLength(100, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Yazar")]
        public string Author { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(50, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Kategori")]
        public string Category { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(30, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Tarih")]
        public string Date { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(200, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Başlık")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(500, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Özet")]
        public string Excerpt { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(50000, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "İçerik")]
        public string Content { get; set; } = string.Empty;
    }

    public class PowerRankingDto
    {
        [Range(1, 100, ErrorMessage = Msg.Range)]
        [Display(Name = "Sıra")]
        public int Rank { get; set; }

        // 0 = listeye yeni giren
        [Range(0, 100, ErrorMessage = Msg.Range)]
        [Display(Name = "Önceki sıra")]
        public int PreviousRank { get; set; }

        [Required(ErrorMessage = Msg.Required), StringLength(100, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Ad")]
        public string Name { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir şirket seçin.")]
        [Display(Name = "Şirket")]
        public int CompanyId { get; set; }

        [Required(ErrorMessage = Msg.Required), RegularExpression("^(men|women)$", ErrorMessage = "Kategori 'men' veya 'women' olmalı.")]
        [Display(Name = "Kategori")]
        public string Category { get; set; } = string.Empty;
    }

    public class EventDto
    {
        [Required(ErrorMessage = Msg.Required), StringLength(150, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Ad")]
        public string Name { get; set; } = string.Empty;

        // Saat dilimi bilgisiyle birlikte gönderilmeli, örn. "2026-02-28T19:00:00-06:00"
        [Required(ErrorMessage = Msg.Required)]
        [Display(Name = "Başlangıç zamanı")]
        public DateTimeOffset? StartsAt { get; set; }
    }

    // ---------------- Şirket / şampiyonluk / kadro ----------------

    public class SocialsDto
    {
        // Sosyal medya linkleri opsiyonel; yalnızca https adresleri kabul edilir.
        [StringLength(300, ErrorMessage = Msg.MaxLength)]
        [RegularExpression(@"^https://\S+$", ErrorMessage = "{0} https:// ile başlamalı.")]
        [Display(Name = "Website")]
        public string? Website { get; set; }

        [StringLength(300, ErrorMessage = Msg.MaxLength)]
        [RegularExpression(@"^https://\S+$", ErrorMessage = "{0} https:// ile başlamalı.")]
        [Display(Name = "YouTube")]
        public string? Youtube { get; set; }

        [StringLength(300, ErrorMessage = Msg.MaxLength)]
        [RegularExpression(@"^https://\S+$", ErrorMessage = "{0} https:// ile başlamalı.")]
        [Display(Name = "Instagram")]
        public string? Instagram { get; set; }

        [StringLength(300, ErrorMessage = Msg.MaxLength)]
        [RegularExpression(@"^https://\S+$", ErrorMessage = "{0} https:// ile başlamalı.")]
        [Display(Name = "X")]
        public string? X { get; set; }
    }

    public class CompanyDto
    {
        [Required(ErrorMessage = Msg.Required), StringLength(20, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Kısa ad")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(100, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Tam ad")]
        public string FullName { get; set; } = string.Empty;

        [Range(1800, 2100, ErrorMessage = Msg.Range)]
        [Display(Name = "Kuruluş yılı")]
        public int Founded { get; set; }

        [Required(ErrorMessage = Msg.Required), StringLength(100, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Sahip")]
        public string Owner { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(2000, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Açıklama")]
        public string Description { get; set; } = string.Empty;

        // İç içe nesne de [ApiController] tarafından doğrulanır
        public SocialsDto? Socials { get; set; }
    }

    public class ChampionDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir şirket seçin.")]
        [Display(Name = "Şirket")]
        public int CompanyId { get; set; }

        [Required(ErrorMessage = Msg.Required), StringLength(100, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Kemer adı")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(150, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Şampiyon")]
        public string Holder { get; set; } = string.Empty;
    }

    // Kadroya toplu ekleme: aynı anda birden fazla isim gönderilebilir.
    public class RosterAddDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir şirket seçin.")]
        [Display(Name = "Şirket")]
        public int CompanyId { get; set; }

        [Required(ErrorMessage = Msg.Required)]
        [MinLength(1, ErrorMessage = "En az bir isim girin.")]
        [MaxLength(100, ErrorMessage = "Tek seferde en fazla 100 isim eklenebilir.")]
        [Display(Name = "İsimler")]
        public List<string> Names { get; set; } = new();
    }

    // Kadrodaki bir ismi düzeltmek ya da güreşçiyi başka şirkete taşımak için.
    public class RosterUpdateDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir şirket seçin.")]
        [Display(Name = "Şirket")]
        public int CompanyId { get; set; }

        [Required(ErrorMessage = Msg.Required), StringLength(100, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Ad")]
        public string Name { get; set; } = string.Empty;
    }

    public class LoginDto
    {
        [Required(ErrorMessage = Msg.Required), StringLength(100, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Kullanıcı adı")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = Msg.Required), StringLength(200, ErrorMessage = Msg.MaxLength)]
        [Display(Name = "Şifre")]
        public string Password { get; set; } = string.Empty;
    }
}
