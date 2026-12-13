# RingFeed

![Build & Test](https://github.com/UtkuCal/RingFeed/actions/workflows/build.yml/badge.svg)

**RingFeed**, profesyonel güreş dünyasını tek yerde toplayan bir web uygulaması: şirketler (WWE, AEW, NJPW…), güncel şampiyonlar ve kadrolar, haberler, blog yazıları, haftalık güç sıralamaları ve bir sonraki büyük şova geri sayım. İçerik, yetkili kullanıcıların giriş yaparak kullandığı bir yönetim panelinden yönetilir.

![Ana sayfa](docs/anasayfa.png)

| Açık tema | Mobil (koyu / açık) |
|---|---|
| ![Açık tema](docs/anasayfa-acik.png) | <img src="docs/mobil-koyu.png" width="45%"> <img src="docs/mobil-acik.png" width="45%"> |

| Haberler | Güç Sıralamaları |
|---|---|
| ![Haberler](docs/haberler.png) | ![Sıralamalar](docs/siralamalar.png) |

| Şirket detayı | Yönetim paneli |
|---|---|
| ![Şirket](docs/sirket.png) | ![Admin](docs/admin.png) |

## Özellikler

- **Vitrin ana sayfa:** manşet, sıradaki şova geri sayım, son dakika, şirkete göre filtrelenen son haberler, podyumlu güç sıralaması, güncel şampiyonlar ve öne çıkan blog yazısı
- **Koyu ve açık tema:** sağ üstteki ☀/☾ düğmesiyle; iki temada yazı karakterleri aynı, yalnızca renkler değişir; tercih hatırlanır
- **Şirket renkleri:** her şirketin rengi haber kartlarında, filtrelerde ve sıralamada tutarlı şekilde kullanılır
- **Şirketler:** kuruluş bilgisi, sosyal medya linkleri, güncel şampiyonlar ve öne çıkan kadro
- **Haberler:** şirkete göre filtreleme, anlık arama, sayfalama, öne çıkan haber kartı ve kayan "son dakika" bandı
- **Blog** yazıları ve **güç sıralamaları** (erkek / kadın, önceki haftaya göre yükseliş/düşüş göstergesi)
- **Geri sayım:** henüz başlamamış en yakın büyük şov ana sayfada gösterilir
- **Yönetim paneli:** solda menü, her bölüm ayrı adreste (`admin.html#haberler`), iki tema, listelerde Türkçe duyarlı arama ve sayfalama. Giriş yapan yönetici haber, blog, sıralama ve etkinlik ekleyip düzenleyip silebilir; şirket bilgilerini, şampiyonlukları ve kadroyu da panelden yönetir (toplu kadro ekleme, güreşçiyi başka şirkete transfer)
- **Haber görseli yükleme:** panelden JPEG/PNG/WebP yükleme ve önizleme; görsel yüklenmeden önce tarayıcıda en fazla 1600 piksele küçültülür ve konum gibi EXIF bilgileri silinir
- **Paylaşılabilir adresler:** her sayfanın ve içeriğin kendi linki var (`#/haberler`, `#/haber/42`, `#/sirket/1`). Tarayıcının geri tuşu çalışır.
- **Mobil uyumlu:** telefonda hamburger menü, tek sütun düzen
- **Erişilebilirlik:** klavyeyle tam kullanım, ekran okuyucu desteği, WCAG AA renk kontrastı (axe-core ile test edildi), hareket azaltma tercihine uyum

## Teknolojiler

| Katman | Kullanılan |
|---|---|
| Backend | ASP.NET Core Web API (.NET 10), Entity Framework Core, SQLite |
| Kimlik doğrulama | ASP.NET Core Bearer Token, PBKDF2 (SHA-256) şifre hash'leme, rol tabanlı yetkilendirme |
| Frontend | HTML, CSS (değişken tabanlı tasarım sistemi), Vanilla JavaScript (framework yok) |
| Diğer | Inter, Oswald (Google Fonts), Font Awesome, SweetAlert2, Swagger (geliştirme ortamında) |

## Proje Yapısı

```
RingFeed/
├── RingFeed.API/RingFeed.API/   # Backend (REST API)
│   ├── Controllers/             # DataController (içerik), AuthController (giriş), UploadController (görsel)
│   ├── Data/                    # AppDbContext, DbSeeder, Repository
│   ├── Models/                  # Entity'ler ve DTO'lar (doğrulama kuralları)
│   ├── Middlewares/             # Global hata yakalama
│   ├── Security/                # Şifre hash'leme
│   ├── Services/                # Görsel depolama (IImageStorage, yerel disk)
│   └── data.json                # İlk çalıştırmada yüklenen örnek veri
├── RingFeed.API/RingFeed.API.Tests/  # API testleri (xUnit)
├── ringfeed/                    # Frontend (statik dosyalar)
│   ├── index.html / app.js      # Herkese açık site
│   ├── admin.html / admin.js    # Yönetim paneli
│   ├── admin.css                # Panel düzeni (sitenin tema değişkenlerini kullanır)
│   ├── config.js                # API adresi (tek yerden ayarlanır)
│   └── utils.js                 # XSS'e karşı escape yardımcıları
├── tests/e2e/                   # Tarayıcı testleri (Playwright + pytest)
├── scripts/                     # İçerik güncelleme betiği ve aylık içerik dosyaları
└── docs/                        # README görselleri
```

## Kurulum ve Çalıştırma

### Gereksinimler

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Statik dosya sunucusu: VS Code **Live Server** eklentisi ya da `python3 -m http.server`

### 1. Backend

```bash
cd RingFeed.API/RingFeed.API

# (Önerilir) Admin şifresini kendin belirle
export SEED_ADMIN_PASSWORD="guclu-bir-sifre"      # Windows PowerShell: $env:SEED_ADMIN_PASSWORD="..."

# HTTPS geliştirme sertifikasına güven (bir kerelik)
dotnet dev-certs https --trust

dotnet run --launch-profile https
```

İlk çalıştırmada `ringfeed.db` oluşturulur ve `data.json` içindeki örnek veri yüklenir. Bu sırada `admin` kullanıcısı da oluşturulur. `SEED_ADMIN_PASSWORD` tanımlı değilse rastgele bir şifre üretilir ve **yalnızca o ilk çalıştırmada** konsola yazdırılır.

- API: `https://localhost:7133` (HTTP: `http://localhost:5292`)
- Swagger arayüzü: `https://localhost:7133/swagger`

> **Not:** Projenin eski bir sürümünden kalma `ringfeed.db` dosyan varsa onu sil. Veritabanı şeması değişti (etkinlikler tablosu, yeni ilişkiler), dosya bir sonraki çalıştırmada yeniden oluşturulur.

### 2. Frontend

`ringfeed/` klasörünü bir statik sunucuyla aç:

```bash
cd ringfeed
python3 -m http.server 5500 --bind 127.0.0.1
```

- Site: `http://127.0.0.1:5500/index.html`
- Yönetim paneli: `http://127.0.0.1:5500/admin.html` (kullanıcı adı `admin`)

API adresi `ringfeed/config.js` dosyasındadır. Frontend'i 5500 dışında bir porttan açarsan o adresi `appsettings.Development.json` dosyasındaki `Cors:AllowedOrigins` listesine eklemelisin. Aksi halde tarayıcı API isteklerini engeller.

<details>
<summary><b>WSL kullanıyorsan</b></summary>

Backend WSL içinde, tarayıcı ise Windows'ta çalışıyorsa, WSL'de güvenilir yapılan geliştirme sertifikası Windows tarayıcısına geçmez. En kolay yol HTTP profilini kullanmak:

```bash
dotnet run --launch-profile http
```

Ardından `ringfeed/config.js` içindeki adresi `http://localhost:5292/api` olarak değiştir.
</details>

## API

Okuma uçları herkese açıktır. Yazma uçları `Admin` rolü ister ve isteklerde `Authorization: Bearer <token>` başlığının gönderilmesi gerekir.

| Metot | Uç | Açıklama | Yetki |
|---|---|---|---|
| `POST` | `/api/auth/login` | Giriş yapar, `accessToken` döner (dakikada 5 deneme sınırı) | — |
| `GET` | `/api/auth/me` | Oturumdaki kullanıcı ve rolleri | Giriş |
| `GET` | `/api/data` | Şirketler, haberler, bloglar, sıralamalar, etkinlikler ve `nextEvent` | — |
| `POST` / `PUT` / `DELETE` | `/api/data/news[/{id}]` | Haber ekle / güncelle / sil | Admin |
| `POST` / `PUT` / `DELETE` | `/api/data/blog[/{id}]` | Blog ekle / güncelle / sil | Admin |
| `POST` / `PUT` / `DELETE` | `/api/data/ranking[/{id}]` | Sıralama ekle / güncelle / sil | Admin |
| `POST` / `PUT` / `DELETE` | `/api/data/event[/{id}]` | Etkinlik (geri sayım) ekle / güncelle / sil | Admin |
| `POST` / `PUT` / `DELETE` | `/api/data/company[/{id}]` | Şirket ekle / güncelle / sil (bağlı haber ya da sıralama varsa `409`) | Admin |
| `POST` / `PUT` / `DELETE` | `/api/data/champion[/{id}]` | Şampiyonluk ekle / güncelle / sil | Admin |
| `POST` / `PUT` / `DELETE` | `/api/data/roster[/{id}]` | Kadroya toplu isim ekle / ismi düzelt veya başka şirkete taşı / çıkar | Admin |
| `POST` | `/api/upload/image` | Haber görseli yükle (`multipart/form-data`, en fazla 5 MB); göreli yol döner (`/uploads/news/...`) | Admin |

Hatalı ya da eksik alan içeren istekler `400` ve alan bazında Türkçe hata mesajlarıyla döner. Örnek istekler için `RingFeed.API.http` dosyasına bak (VS Code REST Client / Visual Studio ile çalıştırılabilir).

## İçerik Güncelleme

Panelden tek tek girmek yerine toplu içerik (şampiyonlar, kadro, güç sıralaması, etkinlikler, haberler) `scripts/content/` altındaki JSON dosyasından çalışan API'ye işlenebilir. API çalışırken:

```powershell
# Önce ne yapılacağını gör (hiçbir şey değişmez)
powershell -ExecutionPolicy Bypass -File .\scripts\update-content.ps1 -DryRun

# Uygula (admin şifresi sorulur)
powershell -ExecutionPolicy Bypass -File .\scripts\update-content.ps1
```

Betik tekrar çalıştırılabilir: aynı başlıklı haber ve aynı adlı etkinlik ikinci kez eklenmez, şampiyonlar ve sıralama zaten güncelse dokunulmaz. Aynı içerik `data.json`'a da işlendiği için sıfırdan kurulan veritabanları da güncel veriyle başlar.

## Testler

Her push'ta GitHub Actions iki test grubunu da otomatik çalıştırır.

**API testleri (xUnit)**: `RingFeed.API/RingFeed.API.Tests`
Uygulamayı bellekte ayağa kaldırır ve her çalıştırmada geçici bir SQLite veritabanı kullanır, geliştirme veritabanına dokunmaz. Giriş, yetki (401/403), doğrulama mesajları, ekleme/güncelleme/silme, haber sıralaması, geri sayım etkinliği, şirket/şampiyonluk/kadro yönetimi (silme kuralı, toplu ekleme, transfer) ve şifre hash'leme test edilir.

```bash
dotnet test RingFeed.API/RingFeed.API.slnx
```
Visual Studio'da: **Test → Test Gezgini → Tümünü Çalıştır**.

**Tarayıcı testleri (Playwright + pytest)**: `tests/e2e`
Siteyi gerçek bir tarayıcıda gezer: ana sayfa, XSS koruması, adres çubuğu ve geri tuşu, modal odağı, Türkçe arama, tema değiştirme, mobil menü, API kapalıyken hata ekranı, admin paneli ve iki temada tüm sayfalarda **axe-core erişilebilirlik taraması**.

```bash
pip install -r tests/e2e/requirements.txt
python -m playwright install chromium

# 1. terminal: API (http profili)
SEED_ADMIN_PASSWORD=e2e-sifre dotnet run --project RingFeed.API/RingFeed.API --launch-profile http
# 2. terminal: site
python -m http.server 5500 --bind 127.0.0.1 --directory ringfeed
# 3. terminal: testler
cd tests/e2e
E2E_ADMIN_PASSWORD=e2e-sifre python -m pytest
```

> Tarayıcı testleri kendi test verisini (bir haber, bir etkinlik ve geçici kadro kayıtları) ekler ve bitince siler; değiştirdikleri şampiyonluğu eski hâline döndürür. Mevcut bir veritabanında çalıştırıyorsan `E2E_ADMIN_PASSWORD` olarak o veritabanındaki admin şifresini ver.

## Güvenlik Notları

- Şifreler PBKDF2-SHA256 (100.000 iterasyon, rastgele salt) ile saklanır. Kaynak kodda şifre bulunmaz.
- API'den gelen tüm metinler HTML'e basılmadan önce escape edilir (XSS koruması). Linklerde ve görsellerde yalnızca `http`/`https` adreslerine izin verilir.
- Görsel yüklemede dosya türü uzantıya göre değil dosyanın ilk baytlarına (imza) göre belirlenir; yalnızca JPEG, PNG ve WebP kabul edilir, SVG reddedilir. Dosya adları sunucuda rastgele üretilir, dosyalar `X-Content-Type-Options: nosniff` ile sunulur. Görseli değişen ya da silinen haberin eski dosyası da diskten silinir.
- CORS yalnızca yapılandırmada listelenen adreslere açıktır. Canlı ortam için `appsettings.json` içindeki `Cors:AllowedOrigins` listesini doldur.
- Hata detayları yalnızca geliştirme ortamında istemciye gösterilir.

## Yol Haritası

- [x] Şirket, şampiyon ve kadro bilgilerinin de panelden yönetilmesi
- [x] Haber görseli yükleme
- [ ] Canlı demo (yüklenen görseller için kalıcı depolama: `IImageStorage` arayüzünün bulut uygulaması)
- [ ] Haber/blog tarihlerinin gerçek tarih alanına (`DateTime`) taşınması
- [ ] Sayfalı API uçları (`/api/news?page=`)
- [ ] EF Core migration'larına geçiş: `dotnet ef migrations add InitialCreate` çalıştırıp eski `ringfeed.db`'yi silmek yeterli, uygulama migration bulduğunda otomatik olarak `Migrate()` kullanır

## Lisans

[MIT](LICENSE) © 2026 Oğulcan Utku Çal
