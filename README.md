# Online Sınav Portalı

Üniversite dersi (**İnternet Programcılığı I**) için geliştirilen, **ASP.NET Core MVC** tabanlı bir online sınav uygulamasıdır.
İki ayrı arayüzden oluşur: öğrencilerin sınava girdiği **herkese açık site** (`/`) ve yöneticilerin kategori, sınav, soru,
kullanıcı ve sonuçları yönettiği **yönetim paneli** (`/Admin`). Ara sınav kapsamı yönetim paneliydi; final kapsamında öğrenci
arayüzü, ASP.NET Identity + rol sistemi ve SignalR ile canlı izleme eklendi.

## İçindekiler

1. [Ödev iş paketleri ve karşılıkları](#ödev-iş-paketleri-ve-karşılıkları)
2. [Özellikler](#özellikler)
3. [Teknolojiler](#teknolojiler)
4. [Veritabanı şeması](#veritabanı-şeması)
5. [Kurulum ve çalıştırma](#kurulum-ve-çalıştırma)
6. [Güvenlik özeti](#güvenlik-özeti)
7. [Proje yapısı](#proje-yapısı)
8. [Testler](#testler)
9. [Ekran Görüntüleri](#ekran-görüntüleri)

## Ödev iş paketleri ve karşılıkları

| İş paketi | Karşılığı | Dosya / sayfa |
|---|---|---|
| **Ara sınav** — Yönetim paneli, giriş | Yönetici girişi, çıkış, oturum | `Areas/Admin/Controllers/AccountController.cs`, `/Admin/Account/Login` |
| Ara sınav — Kategori yönetimi | Listele / ekle / düzenle / sil | `Areas/Admin/Controllers/CategoriesController.cs`, `/Admin/Categories` |
| Ara sınav — Sınav yönetimi | Süre, tarih aralığı, geçme notu, karıştırma, aktif/pasif (AJAX) | `Areas/Admin/Controllers/ExamsController.cs`, `/Admin/Exams` |
| Ara sınav — Soru yönetimi | 5 seçenekli, tek doğru cevaplı sorular | `Areas/Admin/Controllers/QuestionsController.cs`, `/Admin/Questions` |
| Ara sınav — Dashboard | Gerçek verilerle özet kartlar ve son kayıtlar | `Areas/Admin/Controllers/DashboardController.cs`, `/Admin` |
| Ara sınav — Code-First + Repository | Model, `DbContext`, migration'lar, genel/özel repository | `Models/`, `Data/`, `Migrations/`, `Repositories/` |
| **Final** — İki ayrı arayüz | Öğrenci sitesi (`_Layout`) ve yönetim paneli (`_AdminLayout`) | `Views/Shared/_Layout.cshtml`, `Areas/Admin/Views/Shared/_AdminLayout.cshtml` |
| Final — Üyelik (kayıt/giriş/profil) | Kayıt, giriş, profil, parola değiştirme, çıkış | `Controllers/HesapController.cs`, `/Hesap/*` |
| Final — ASP.NET Identity + roller | `AppUser`, roller `Admin` / `Ogrenci`, rol ve kullanıcı yönetimi | `Models/AppUser.cs`, `Data/`, `Areas/Admin/Controllers/{Users,Roles}Controller.cs` |
| Final — Cookie / oturum | `OnlineSinavPortali.Auth` çerezi, kayan süre, güvenlik damgası kontrolü | `Program.cs` |
| Final — Öğrenci sınav akışı | Listeleme, detay, başlama, çözme, teslim, sonuç, Sınavlarım | `Controllers/{Sinavlar,Sinav,Sinavlarim}Controller.cs`, `Views/Sinav*` |
| Final — SignalR (yönetici panelinde) | Canlı bildirim, canlı akış, canlı sonuç satırı | `Hubs/`, `Services/SignalRExamEventNotifier.cs`, `wwwroot/js/admin-live.js`, `/Admin/Live` |
| Final — AJAX (en az bir yerde) | Sınav durumu değiştirme, kullanıcı durumu, cevap kaydetme, canlı arayüz | `wwwroot/js/admin.js`, `wwwroot/js/exam.js` |
| Final — Bootstrap 4+ | Bootstrap 5 (duyarlı/mobil uyumlu) | `wwwroot/lib/bootstrap`, `wwwroot/css/{site,admin}.css` |
| Final — Rol bazlı yetkilendirme | `[Authorize(Roles = ...)]`, erişim reddedildi sayfaları | `AdminControllerBase.cs`, `/Admin/Account/AccessDenied`, `/Hesap/YetkiYok` |

## Özellikler

### Öğrenci tarafı (`/`)
- Ana sayfa, kategori ve arama ile **sınav listesi** (açık / yakında / süresi dolmuş durumları), sınav detayı.
- Üyelik: kayıt (kullanım koşulları onayı), giriş, profil düzenleme, parola değiştirme.
- **Sınav çözme:** geri sayım sayacı, soru gezinme paneli (cevaplanan/boş), cevapların AJAX ile kaydı, teslim onayı.
- **Otomatik teslim:** süre dolunca sınav sunucu tarafında da kapanır ve otomatik teslim edilir; sayfa kapatılsa bile süre işler.
- **Sonuç sayfası:** puan, doğru/yanlış/boş sayısı, geçti/kaldı, doğru cevaplarla inceleme ve **PDF / yazdır** çıktısı.
- **Sınavlarım:** girilen sınavlar, puan ve sonuç durumları, otomatik teslim notu.
- Kullanım Koşulları ve Gizlilik Politikası sayfaları (`/Sayfa/KullanimKosullari`, `/Sayfa/Gizlilik`).

### Yönetici tarafı (`/Admin`)
- Dashboard: toplam sayılar, son sınavlar ve sınav/deneme istatistikleri.
- Kategori / sınav / soru yönetimi; sınavda **tarih aralığı, geçme notu, soru ve seçenek karıştırma**.
- **Kullanıcı yönetimi:** listele/ara/filtrele, oluştur, düzenle, aktif/pasif yap, rol ata, parola sıfırla (son aktif yönetici korunur).
- **Rol yönetimi:** özel rol oluştur/düzenle/sil; sistem rolleri (Yönetici, Öğrenci) korunur.
- **Sonuçlar:** "Zamana göre" (sütun başlıklarından sıralama) ve "Öğrenciye göre" (açılır/kapanır öğrenci grupları, özet istatistikli) görünümler, filtreler, deneme ayrıntısı, **CSV dışa aktarma** (Excel uyumlu, formül enjeksiyonuna karşı kaçışlı).
- **Sınav istatistikleri:** ortalama, geçme oranı, puan dağılımı, soru bazlı doğru oranı.
- **Canlı izleme (SignalR):** yeni kayıt / sınav başlatma / teslim bildirimleri, ilerleme çubukları, canlı akış, bağlantı rozeti.

### Market tarzı sınav özellikleri
Tarih aralığı (başlangıç–bitiş), geçme notu, soru/seçenek karıştırma (öğrenciye özgü ve kalıcı sıra), otomatik teslim,
PDF/yazdır çıktısı, CSV dışa aktarma, istatistikler ve canlı izleme.

## Teknolojiler

| Alan | Teknoloji |
|---|---|
| Çatı | ASP.NET Core MVC (.NET 10), Areas |
| Veritabanı | SQL Server Express (`localhost\SQLEXPRESS`) |
| ORM | Entity Framework Core 10, **Code-First** + Migration |
| Mimari | **Repository Pattern** (genel + özel repository'ler) + **servis katmanı**, ViewModel'ler |
| Kimlik | **ASP.NET Identity** + roller, **cookie** kimlik doğrulama |
| Gerçek zamanlı | **SignalR** (yönetici paneli) |
| AJAX | Fetch API |
| Nesne eşleme | AutoMapper 17 (`Mappings/MappingProfile.cs`) |
| Arayüz | Bootstrap 5, Razor, satır içi SVG ikonlar |
| Test | xUnit (Sqlite in-memory) |

### AutoMapper lisans anahtarı

AutoMapper 15+ lisans anahtarı ister; anahtar olmadan da uygulama çalışır (yalnızca bir uyarı loglanır).
Anahtarınız varsa **repoya yazmayın**; yerel olarak girin:

```powershell
dotnet user-secrets init --project OnlineSinavPortali
dotnet user-secrets set "AutoMapper:LicenseKey" "<anahtar>" --project OnlineSinavPortali
```

(veya `AutoMapper__LicenseKey` ortam değişkeni).

## Veritabanı şeması

Tablolar: Identity tabloları (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, ...), `Categories`, `Exams`, `Questions`,
`Options`, `ExamAttempts`, `AttemptAnswers` (+ `__EFMigrationsHistory`).

```
Category 1 ──< Exam 1 ──< Question 1 ──< Option
                  │
AspNetUsers 1 ──< ExamAttempt >── 1 Exam
                  │
                  └──< AttemptAnswer >── 1 Question   (SelectedOptionId → Option, boş olabilir)
```

| Tablo | Önemli alanlar |
|---|---|
| `Categories` | `Name` (benzersiz) |
| `Exams` | `Title`, `DurationMinutes`, `IsActive`, `StartDate`, `EndDate`, `PassingScore`, `ShuffleQuestions`, `ShuffleOptions`, `CategoryId` |
| `Questions` | `Text`, `Points`, `Order`, `ExamId` |
| `Options` | `Text`, `IsCorrect`, `QuestionId` |
| `ExamAttempts` | `UserId`, `ExamId`, `StartedAt`, `Deadline`, `SubmittedAt`, `Score`, `TotalPoints`, `CorrectCount`, `WrongCount`, `EmptyCount`, `IsPassed`, `QuestionOrder` |
| `AttemptAnswers` | `AttemptId`, `QuestionId`, `SelectedOptionId`, `AnsweredAt` |

**Kısıtlar ve ilişkiler**
- Kategori silinirken bağlı sınav varsa engellenir (`Restrict`); sınav silinirse soruları, soru silinirse seçenekleri silinir (`Cascade`).
- Denemesi olan sınav/soru silinemez; denemesi olan sınavın geçme notu değiştirilemez (sonuçların tutarlılığı).
- **Tek doğru cevap:** formdaki radyo düğmesi, ViewModel doğrulaması ve filtreli benzersiz indeks `UX_Option_Question_SingleCorrect` (`WHERE IsCorrect = 1`).
- **Bir kullanıcı bir sınava bir kez girer:** benzersiz indeks `UX_ExamAttempt_User_Exam`; bir soruya tek cevap: `UX_AttemptAnswer_Attempt_Question`.
- CHECK kısıtları: süre 1–600, puan 1–100, geçme notu 0–100, bitiş tarihi > başlangıç tarihi.
- Tarihler veritabanında **UTC** tutulur, ekranda Türkiye saatine çevrilir (`Helpers/TimeHelper.cs`).

## Kurulum ve çalıştırma

**Gereksinimler:** .NET 10 SDK, SQL Server Express (`localhost\SQLEXPRESS`; farklıysa `appsettings.json` içindeki bağlantı dizesini düzenleyin).

```powershell
# 1) Yerel araçları (dotnet-ef) geri yükle
dotnet tool restore

# 2) Veritabanını oluştur / güncelle (migration'ları uygular)
dotnet ef database update --project OnlineSinavPortali

# 3) İlk yönetici hesabını oluştur (parola gizli sorulur; kodda/repoda parola yoktur)
dotnet run --project OnlineSinavPortali -- create-admin

# 4) (İsteğe bağlı) Sunum için örnek veri ekle
dotnet run --project OnlineSinavPortali -- seed-demo

# 5) Uygulamayı çalıştır
dotnet run --project OnlineSinavPortali
```

Adresler (konsolda yazan portu kullanın): öğrenci sitesi `/`, yönetim paneli `/Admin`.

### Örnek veri (`seed-demo`)
Komut; 5 kategori, 8 sınav (58 soru; açık, "Yakında", süresi dolmuş ve pasif sınavlar, karıştırma açık olanlar), 8 demo öğrenci
(`demo1` … `demo8`, e-posta `demoN@ornek.com`) ve son 2 haftaya yayılmış, teslim edilmiş (bir kısmı otomatik teslim) denemeler ekler.
- **Tekrar çalıştırılabilir:** var olanı silmez/değiştirmez, kopya oluşturmaz; sonunda eklenenlerin özetini yazar.
- Demo öğrencilerin ortak parolası komut çalışırken **gizli girilir**; kodda veya repoda yer almaz.
- Puanlar uygulamanın gerçek puanlama servisiyle hesaplanır.

## Güvenlik özeti

- **Parolalar:** Identity ile hash'lenir; en az 8 karakter, rakam, küçük ve büyük harf; benzersiz e-posta.
- **Hesap kilitleme:** 5 hatalı denemede 10 dakika. Giriş mesajı kullanıcı adı/parola ayrımı yapmaz.
- **Hız sınırı (rate limiting):** giriş (5 dk'da 5), kayıt (30 dk'da 10), parola değiştirme (15 dk'da 5); aşılınca Türkçe uyarı.
- **CSRF:** tüm POST isteklerinde global `AutoValidateAntiforgeryToken`; AJAX istekleri `RequestVerificationToken` başlığı gönderir.
- **Yetkilendirme:** yönetici denetleyicileri `[Authorize(Roles = "Admin")]`, öğrenci işlemleri `Ogrenci` rolü; SignalR hub'ı yalnızca yöneticilere açık; AJAX/hub isteklerinde yönlendirme yerine 401/403.
- **Kendi verisine erişim:** öğrenci yalnızca kendi denemesini görür/değiştirir; süre ve puan sunucuda hesaplanır, doğru cevaplar istemciye çözme sırasında gönderilmez.
- **Oturum:** `HttpOnly` + `SameSite` çerez; güvenlik damgası 1 dakikada bir doğrulanır (pasife alınan/parolası değişen kullanıcı hemen düşer).
- **XSS / enjeksiyon:** Razor kodlaması, canlı arayüzde yalnızca `textContent`; CSV'de formül enjeksiyonu kaçışı; EF Core parametreli sorgular.
- **Gizli bilgi:** repoda parola/anahtar yok (bağlantı dizesi Windows kimlik doğrulaması kullanır; AutoMapper anahtarı user-secrets ile).

## Proje yapısı

```
OnlineSinavPortali/
├── Areas/Admin/            Yönetim paneli (Controllers, Models, Views, _AdminLayout)
├── Cli/                    Komut satırı araçları: create-admin, seed-demo
├── Controllers/            Öğrenci sitesi denetleyicileri (Home, Hesap, Sinavlar, Sinav, Sinavlarim, Sayfa)
├── Data/                   DbContext, rol sabitleri, Identity tohumlayıcı
├── Helpers/                TimeHelper, AttemptLayout, CsvWriter, RoleDisplay, ExamAvailability
├── Hubs/                   SignalR hub (AdminHub) ve olay sözleşmeleri
├── Mappings/               AutoMapper profili
├── Migrations/             EF Core migration'ları
├── Models/                 Entity'ler, ViewModel'ler (Models/Public: öğrenci tarafı)
├── Repositories/           Genel ve özel repository'ler
├── Services/               Puanlama, sınav akışı, kullanıcı/rol yönetimi, istatistik, canlı bildirim
├── Views/                  Öğrenci sitesi görünümleri
└── wwwroot/                css, js (admin, admin-live, exam, site), lib (bootstrap, signalr)
OnlineSinavPortali.Tests/   xUnit testleri
docs/screenshots/           Ekran görüntüleri
```

## Testler

```powershell
dotnet test
```

**145 test**; Sqlite in-memory veritabanıyla gerçek EF sorguları çalıştırılır. Kapsam: puanlama servisi, sınav akışı
(başlama/kaydetme/teslim/süre dolumu), tarih aralığı/erişilebilirlik, soru-seçenek karıştırma, kullanıcı ve rol yönetimi
(son yönetici koruması dahil), sonuç sorguları ve CSV, istatistik hesapları, SignalR bildirimleri ve hub yetkisi, AutoMapper
profil doğrulaması, saat dilimi yardımcıları, demo veri geçerliliği ve rol adı gösterimi.

## Ekran Görüntüleri

Ekran görüntüleri `docs/screenshots` klasörüne eklenecektir (önerilen dosya adları için `docs/screenshots/README.md`).

<!-- ![Ana sayfa](docs/screenshots/01-ana-sayfa.png) -->
