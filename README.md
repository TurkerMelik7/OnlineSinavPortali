# Online Sınav Portalı

Üniversite dersi için geliştirilen, **ASP.NET Core MVC** tabanlı bir online sınav yönetim uygulamasıdır.
Bu sürüm **ara sınav kapsamını** içerir: yöneticinin giriş yapıp kategori, sınav ve soru yönettiği yönetim paneli.

> Kullanıcı (öğrenci) paneli, SignalR, ASP.NET Identity ve rol yönetimi **final kapsamındadır**; bu sürümde yoktur.

## Teknolojiler

| Alan | Teknoloji |
|---|---|
| Çatı | ASP.NET Core MVC (.NET 10), Areas |
| Veritabanı | SQL Server 2025 Express (`localhost\SQLEXPRESS`) |
| ORM | Entity Framework Core 10, Code-First + Migration |
| Mimari | Repository Pattern (genel + özel repository'ler), ViewModel'ler |
| Arayüz | Bootstrap 5, Razor, satır içi SVG ikonlar |
| Kimlik doğrulama | ASP.NET Identity (AppUser, roller: Admin / Ogrenci) + cookie oturumu |
| AJAX | Fetch API (sınav aktif/pasif durumu) |
| Nesne eşleme | AutoMapper 17 (entity ↔ ViewModel, `Mappings/MappingProfile.cs`) |
| Test | xUnit |

## Özellikler

- **Yönetici girişi:** kullanıcı adı + parola, çıkış (POST + antiforgery), oturum süresi 30 dakika, "beni hatırla" 7 gün.
- **Kategori yönetimi:** listeleme, ekleme, düzenleme, silme. Bağlı sınavı olan kategori silinemez.
- **Sınav yönetimi:** listeleme, kategoriye göre filtre, oluşturma, düzenleme, silme, süre belirleme, aktif/pasif yapma (AJAX ile sayfa yenilenmeden).
- **Soru yönetimi:** sınava bağlı soruları listeleme, ekleme, düzenleme, silme; 5 seçenekli çoktan seçmeli sorular, soru puanı ve **tek doğru cevap** kuralı.
- **Dashboard:** toplam kategori, toplam sınav, aktif sınav, toplam soru ve son eklenen sınavlar (veritabanından gerçek veri).
- Silme işlemlerinde onay penceresi, Türkçe başarı/hata bildirimleri, mobil uyumlu menü ve sayfalar.

### AutoMapper lisans anahtarı

AutoMapper 15+ lisans anahtarı ister; anahtar olmadan da uygulama çalışır (yalnızca bir uyarı loglanır).
Anahtarınız varsa **repoya yazmayın**; yerel olarak girin:

```powershell
dotnet user-secrets init --project OnlineSinavPortali
dotnet user-secrets set "AutoMapper:LicenseKey" "<anahtar>" --project OnlineSinavPortali
```

(veya `AutoMapper__LicenseKey` ortam değişkeni).

## Veritabanı

Tablolar: Identity tabloları (`AspNetUsers`, `AspNetRoles`, ...), `Categories`, `Exams`, `Questions`, `Options` (+ `__EFMigrationsHistory`).

```
Category 1 ──< Exam 1 ──< Question 1 ──< Option
```

- Kategori silinirken bağlı sınav varsa veritabanı da engeller (`Restrict`).
- Sınav silinirse soruları, soru silinirse seçenekleri de silinir (`Cascade`).
- **Tek doğru cevap kuralı üç katmanda korunur:** formdaki radyo düğmesi, `QuestionViewModel` doğrulaması ve `Options` tablosundaki filtreli benzersiz indeks (`UX_Option_Question_SingleCorrect`, `WHERE IsCorrect = 1`).
- Sınav süresi (1–600) ve soru puanı (1–100) için `CHECK` kısıtları vardır.

## Kurulum ve çalıştırma

### Gereksinimler

- .NET 10 SDK
- SQL Server Express (örnek adı `SQLEXPRESS`; LocalDB kullanılmaz)
- Git

### Adımlar

```powershell
# 1) Depoyu indirin
git clone <depo-adresi>
cd OnlineSinavPortali

# 2) Yerel araçları (dotnet-ef) geri yükleyin
dotnet tool restore

# 3) Veritabanını oluşturun (OnlineSinavPortaliDB, tüm tablolar)
dotnet ef database update --project OnlineSinavPortali

# 4) İlk yönetici hesabını oluşturun (aşağıya bakın)
dotnet run --project OnlineSinavPortali -- create-admin

# 5) Uygulamayı çalıştırın
dotnet run --project OnlineSinavPortali --launch-profile http
```

Ardından tarayıcıda **http://localhost:5201/Admin** adresine gidin; giriş sayfasına yönlendirilirsiniz.

### Bağlantı dizesi

Varsayılan bağlantı `OnlineSinavPortali/appsettings.json` içindedir (Windows kimlik doğrulaması, parola içermez):

```
Server=localhost\SQLEXPRESS;Database=OnlineSinavPortaliDB;Trusted_Connection=True;TrustServerCertificate=True;
```

Farklı bir SQL Server kullanacaksanız dosyayı değiştirmek yerine ortam değişkeniyle geçersiz kılabilirsiniz:

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=...;Database=OnlineSinavPortaliDB;..."
```

## Yönetici hesabı nasıl oluşturulur?

Kaynak kodda, veritabanı betiklerinde veya yapılandırmada **hazır yönetici parolası yoktur**. Hesap, terminalde etkileşimli bir komutla oluşturulur:

```powershell
dotnet run --project OnlineSinavPortali -- create-admin
```

Komut sırayla **kullanıcı adı**, **ad soyad**, **e-posta** ve **parola**yı (iki kez, ekrana yazılmadan) sorar. Kullanıcı Identity ile oluşturulur ve `Admin` rolü verilir; kullanıcı adı zaten varsa mevcut kullanıcıya Admin rolü eklemek teklif edilir.

- Parola komut satırı argümanı olarak alınmaz; böylece terminal geçmişine düşmez.
- Parola en az 8 karakter olmalı; rakam, küçük ve büyük harf içermelidir. E-posta ve kullanıcı adı benzersizdir.
- Veritabanına parolanın kendisi değil, Identity'nin parola hash'i (PBKDF2) yazılır.

## Güvenlik özeti

- Cookie: `HttpOnly`, `SameSite=Strict`, canlı ortamda `Secure`; güvenlik damgası 1 dakikada bir doğrulanır.
- Tüm POST isteklerinde antiforgery belirteci zorunludur (AJAX isteği belirteci başlıkla gönderir).
- Giriş sayfası dışındaki tüm yönetim denetleyicileri `[Authorize(Roles = "Admin")]` ile korunur; AJAX isteklerinde yetkisiz erişim `401` döner.
- Giriş denemelerine hız sınırı: IP başına 5 dakikada 5 deneme; ayrıca 5 hatalı parola denemesinde hesap 10 dakika kilitlenir.
- Hatalı girişte kullanıcı adının var olup olmadığı belli edilmez; loglara parola veya kullanıcı adı yazılmaz.
- Çıktılar Razor tarafından HTML kodlanır (XSS koruması).

## Proje yapısı

```
OnlineSinavPortali/
├── Areas/Admin/            Yönetim paneli (Controllers, Views, ViewModels)
├── Cli/                    create-admin komutu
├── Data/                   ApplicationDbContext (ilişkiler, kısıtlar)
├── Migrations/             EF Core migration'ları
├── Models/                 Entity'ler ve ViewModel'ler
├── Repositories/           IRepository, GenericRepository, özel repository'ler
├── Services/               Türkçe Identity hata mesajları, claim üretici
└── wwwroot/                css/admin.css, js/admin.js (AJAX ve silme onayı)
OnlineSinavPortali.Tests/   Birim testleri (yeni testler sonraki adımda)
```

## Testler

```powershell
dotnet test
```

Şu an test içermez; yeni testler sonraki adımda eklenecek.
