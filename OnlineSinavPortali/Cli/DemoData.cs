namespace OnlineSinavPortali.Cli;

/// <summary>Sınavın tarih aralığı durumu (komutun çalıştığı ana göre hesaplanır).</summary>
public enum DemoWindow
{
    /// <summary>Tarih sınırı yok; her zaman açık.</summary>
    Always,

    /// <summary>Şu an içinde olduğumuz bir tarih aralığı (başlamış, bitmemiş).</summary>
    Running,

    /// <summary>Henüz başlamamış: "Yakında".</summary>
    Upcoming,

    /// <summary>Süresi dolmuş.</summary>
    Closed
}

/// <summary>Demo sorusu: metin, puan, doğru seçeneğin sırası (0-4) ve 5 seçenek.</summary>
public record DemoQuestion(string Text, int Points, int CorrectIndex, string[] Options);

public record DemoExam(
    string Title, string Description, int DurationMinutes, int PassingScore,
    bool ShuffleQuestions, bool ShuffleOptions, bool IsActive, DemoWindow Window,
    DemoQuestion[] Questions);

public record DemoCategory(string Name, string Description, DemoExam[] Exams);

public record DemoStudent(string UserName, string FullName, double Skill, int RegisteredDaysAgo);

/// <summary>seed-demo komutunun eklediği örnek içerik. Hepsi kurgusaldır.</summary>
public static class DemoData
{
    public const string EmailDomain = "ornek.com";

    // Skill: öğrencinin bir soruyu doğru yapma olasılığı (0-1). Farklı seviyeler, istatistikler anlamlı görünsün diye.
    public static readonly DemoStudent[] Students =
    {
        new("demo1", "Ahmet Yılmaz",   0.88, 19),
        new("demo2", "Zeynep Kaya",    0.76, 18),
        new("demo3", "Mehmet Demir",   0.58, 16),
        new("demo4", "Elif Çelik",     0.82, 15),
        new("demo5", "Mustafa Şahin",  0.45, 12),
        new("demo6", "Ayşe Öztürk",    0.67, 9),
        new("demo7", "Emre Arslan",    0.35, 6),
        new("demo8", "Fatma Koç",      0.72, 3),
    };

    private static DemoQuestion Q(string text, int points, int correct, params string[] options) =>
        new(text, points, correct, options);

    public static readonly DemoCategory[] Categories =
    {
        new("Web Programlama", "HTML, CSS ve JavaScript ile web geliştirme temelleri.", new[]
        {
            new DemoExam("HTML ve CSS Temelleri", "Temel HTML etiketleri ve CSS özellikleri üzerine kısa bir sınav.",
                20, 50, ShuffleQuestions: true, ShuffleOptions: true, IsActive: true, DemoWindow.Always, new[]
                {
                    Q("HTML'de en büyük başlık hangi etiketle tanımlanır?", 5, 2, "<h6>", "<head>", "<h1>", "<title>", "<header>"),
                    Q("Bir bağlantı (köprü) oluşturmak için hangi HTML etiketi kullanılır?", 5, 1, "<link>", "<a>", "<href>", "<url>", "<nav>"),
                    Q("CSS'te bir öğenin arka plan rengini değiştiren özellik hangisidir?", 10, 2, "color", "bgcolor", "background-color", "fill", "border-color"),
                    Q("Bir öğenin içeriği ile kenarlığı arasındaki boşluğu belirleyen CSS özelliği hangisidir?", 10, 1, "margin", "padding", "spacing", "border-spacing", "gap"),
                    Q("Aşağıdakilerden hangisi bir CSS sınıf seçicisidir?", 10, 1, "#menu", ".menu", "menu", "*menu", "@menu"),
                    Q("Sayfanın ana gezinme bağlantılarını gruplamak için hangi anlamsal HTML5 etiketi kullanılır?", 10, 2, "<menu>", "<navigate>", "<nav>", "<links>", "<section>"),
                    Q("CSS Flexbox'ta öğeleri ana eksen boyunca hizalamak (örneğin ortalamak) için hangi özellik kullanılır?", 15, 1, "align-items", "justify-content", "flex-wrap", "text-align", "order"),
                    Q("Bir görselin alternatif metnini belirten HTML niteliği hangisidir?", 15, 2, "title", "src", "alt", "caption", "name"),
                }),
            new DemoExam("JavaScript Giriş", "Değişkenler, veri türleri, diziler ve DOM üzerine temel sorular.",
                25, 60, ShuffleQuestions: true, ShuffleOptions: false, IsActive: true, DemoWindow.Running, new[]
                {
                    Q("JavaScript'te değeri sonradan yeniden atanamayan bir değişken tanımlamak için hangi anahtar kelime kullanılır?", 10, 2, "var", "let", "const", "static", "final"),
                    Q("typeof null ifadesinin sonucu nedir?", 10, 2, "\"null\"", "\"undefined\"", "\"object\"", "\"number\"", "\"boolean\""),
                    Q("Bir dizinin sonuna eleman eklemek için hangi yöntem kullanılır?", 10, 1, "pop()", "push()", "shift()", "unshift()", "splice()"),
                    Q("'5' + 3 ifadesinin JavaScript'teki sonucu nedir?", 10, 1, "8", "\"53\"", "NaN", "undefined", "Hata verir"),
                    Q("=== (katı eşitlik) operatörü neyi karşılaştırır?", 15, 2, "Yalnızca değeri", "Yalnızca türü", "Hem değeri hem türü", "Bellek adresini", "Dizinin uzunluğunu"),
                    Q("Kimliği (id) \"baslik\" olan HTML öğesine erişmek için hangisi kullanılır?", 15, 1, "document.getElement(\"baslik\")", "document.getElementById(\"baslik\")", "document.query(\"#baslik\")", "document.id(\"baslik\")", "document.find(\"baslik\")"),
                    Q("Bir dizinin her elemanını bir fonksiyondan geçirip sonuçlardan yeni bir dizi üreten yöntem hangisidir?", 15, 1, "forEach()", "map()", "find()", "some()", "sort()"),
                    Q("await ifadesi hangi tür fonksiyonun içinde kullanılabilir?", 15, 0, "async fonksiyon", "static fonksiyon", "Yapıcı (constructor) fonksiyon", "Getter", "Özyinelemeli fonksiyon"),
                }),
        }),
        new("Veritabanı", "SQL ve ilişkisel veritabanı tasarımı.", new[]
        {
            new DemoExam("SQL Temelleri", "SELECT, WHERE, JOIN ve toplama fonksiyonları üzerine sorular.",
                30, 50, ShuffleQuestions: false, ShuffleOptions: true, IsActive: true, DemoWindow.Always, new[]
                {
                    Q("Tablodan veri okumak için kullanılan SQL komutu hangisidir?", 10, 1, "INSERT", "SELECT", "UPDATE", "READ", "FETCH"),
                    Q("Koşula uyan kayıtları süzmek için hangi anahtar kelime kullanılır?", 10, 2, "FROM", "GROUP BY", "WHERE", "ORDER BY", "HAVING"),
                    Q("Sonuçları büyükten küçüğe sıralamak için hangisi kullanılır?", 10, 2, "ORDER BY ... ASC", "SORT BY ... DESC", "ORDER BY ... DESC", "GROUP BY ... DESC", "ARRANGE ... DESC"),
                    Q("İlişkili tabloları ortak bir sütun üzerinden birleştirmek için hangi ifade kullanılır?", 10, 0, "JOIN", "LINK", "CONNECT", "BIND", "ATTACH"),
                    Q("Bir tablodaki satır sayısını döndüren toplama fonksiyonu hangisidir?", 10, 2, "SUM", "AVG", "COUNT", "MAX", "TOP"),
                    Q("GROUP BY ile oluşturulan gruplara koşul uygulamak için hangi ifade kullanılır?", 15, 1, "WHERE", "HAVING", "LIMIT", "DISTINCT", "ON"),
                    Q("Mevcut kayıtlardaki değerleri değiştirmek için hangi komut kullanılır?", 15, 3, "MODIFY", "ALTER", "CHANGE", "UPDATE", "REPLACE"),
                    Q("Bir tabloyu yapısıyla birlikte veritabanından tamamen kaldıran komut hangisidir?", 20, 2, "DELETE FROM", "TRUNCATE TABLE", "DROP TABLE", "REMOVE TABLE", "ALTER TABLE"),
                }),
            new DemoExam("Veritabanı Tasarımı ve Normalizasyon", "Anahtarlar, ilişkiler ve normal formlar. (Başvuru süresi dolmuştur.)",
                30, 60, ShuffleQuestions: false, ShuffleOptions: false, IsActive: true, DemoWindow.Closed, new[]
                {
                    Q("Bir tablodaki her satırı benzersiz biçimde tanımlayan alana ne ad verilir?", 10, 1, "Yabancı anahtar", "Birincil anahtar", "İndeks", "Görünüm (view)", "Tetikleyici (trigger)"),
                    Q("Başka bir tablonun birincil anahtarına başvuran alana ne ad verilir?", 10, 0, "Yabancı anahtar", "Birincil anahtar", "Bileşik indeks", "Görünüm (view)", "Saklı yordam"),
                    Q("Bir öğrencinin birçok derse, bir dersin de birçok öğrenciye sahip olduğu ilişki hangi türdedir?", 15, 3, "Bire bir", "Bire çok", "Çoka bir", "Çoka çok", "Kendine ilişki"),
                    Q("Birinci Normal Form (1NF) için aşağıdakilerden hangisi şarttır?", 15, 1, "Tabloda yabancı anahtar bulunmaması", "Her alanın bölünemez (atomik) değer içermesi", "Tüm alanların birincil anahtara bağlı olması", "Tabloda en fazla beş sütun olması", "Geçişli bağımlılıkların bulunması"),
                    Q("ER diyagramında bir varlığın (entity) özelliklerine ne ad verilir?", 10, 1, "İlişki", "Nitelik (attribute)", "Kardinalite", "Şema", "Kısıt"),
                    Q("Bir sütundaki değerlerin tekrar etmemesini sağlayan kısıt hangisidir?", 10, 2, "NOT NULL", "DEFAULT", "UNIQUE", "CHECK", "INDEX"),
                }),
        }),
        new("Algoritma", "Temel veri yapıları ve algoritma analizi.", new[]
        {
            new DemoExam("Algoritma ve Veri Yapıları", "Yığın, kuyruk, karmaşıklık ve arama algoritmaları.",
                40, 60, ShuffleQuestions: true, ShuffleOptions: true, IsActive: true, DemoWindow.Always, new[]
                {
                    Q("Yığın (stack) veri yapısı hangi ilkeye göre çalışır?", 10, 1, "FIFO", "LIFO", "Rastgele erişim", "Öncelik sırası", "Sıralı erişim"),
                    Q("Kuyruk (queue) veri yapısında eleman ekleme ve çıkarma ilkesi nedir?", 10, 0, "İlk giren ilk çıkar (FIFO)", "Son giren ilk çıkar (LIFO)", "En büyük önce çıkar", "Rastgele çıkar", "Ortadaki önce çıkar"),
                    Q("Sıralı bir dizide ikili arama (binary search) algoritmasının zaman karmaşıklığı nedir?", 15, 2, "O(1)", "O(n)", "O(log n)", "O(n²)", "O(n log n)"),
                    Q("Aşağıdaki sıralama algoritmalarından hangisinin en kötü durum karmaşıklığı O(n log n)'dir?", 15, 3, "Kabarcık sıralaması", "Seçmeli sıralama", "Hızlı sıralama (quick sort)", "Birleştirme sıralaması (merge sort)", "Eklemeli sıralama"),
                    Q("n elemanlı bir diziyi baştan sona dolaşan tek bir döngünün zaman karmaşıklığı nedir?", 10, 2, "O(1)", "O(log n)", "O(n)", "O(n²)", "O(2ⁿ)"),
                    Q("Özyinelemeli (recursive) bir fonksiyonun sonsuza kadar çalışmaması için hangisi gereklidir?", 10, 1, "Global değişken", "Temel (durma) durumu", "Statik metot", "Dizi parametresi", "Döngü yapısı"),
                    Q("Bağlı listede n. elemana indeksle erişmenin zaman karmaşıklığı nedir?", 15, 2, "O(1)", "O(log n)", "O(n)", "O(n log n)", "O(n²)"),
                    Q("Bir graf üzerinde başlangıç düğümünün önce tüm komşularını, sonra onların komşularını dolaşan arama algoritması hangisidir?", 15, 1, "Derinlik öncelikli arama (DFS)", "Genişlik öncelikli arama (BFS)", "İkili arama", "Kabarcık sıralaması", "Hızlı sıralama"),
                }),
            new DemoExam("Sıralama ve Arama Algoritmaları", "Sıralama ve arama algoritmalarının çalışma mantığı. (Yakında açılacak.)",
                25, 50, ShuffleQuestions: false, ShuffleOptions: true, IsActive: true, DemoWindow.Upcoming, new[]
                {
                    Q("Kabarcık sıralaması (bubble sort) nasıl çalışır?", 10, 1, "Diziyi ortadan ikiye böler", "Komşu elemanları karşılaştırıp gerekirse yer değiştirir", "En küçük elemanı bulup başa taşır", "Elemanları rastgele karıştırır", "Diziyi ters çevirir"),
                    Q("Hızlı sıralamada (quick sort) pivot nedir?", 15, 2, "Dizinin son elemanı olmak zorunda olan değer", "Dizideki en büyük eleman", "Diziyi bölmek için seçilen referans eleman", "Sıralanmış alt dizi", "Yinelenen eleman"),
                    Q("Sıralı olmayan bir dizide eleman aramak için hangisi uygundur?", 10, 0, "Doğrusal arama", "İkili arama", "Üstel arama", "Enterpolasyon araması", "Hiçbiri"),
                    Q("Eklemeli sıralamanın (insertion sort) en iyi durumdaki (dizi zaten sıralı) zaman karmaşıklığı nedir?", 15, 3, "O(n²)", "O(log n)", "O(n log n)", "O(n)", "O(1)"),
                    Q("Kararlı (stable) bir sıralama algoritması ne demektir?", 10, 4, "Her zaman O(n) çalışır", "Ek bellek kullanmaz", "Hiç yer değiştirme yapmaz", "Sıralı diziyi bozmaz", "Eşit anahtarlı elemanların göreli sırasını korur"),
                }),
        }),
        new("Genel Kültür", "Genel kültür ve güncel bilgi soruları.", new[]
        {
            new DemoExam("Genel Kültür Testi", "Türkiye, dünya ve bilim üzerine karışık genel kültür soruları.",
                15, 40, ShuffleQuestions: true, ShuffleOptions: true, IsActive: true, DemoWindow.Always, new[]
                {
                    Q("Türkiye Cumhuriyeti'nin başkenti neresidir?", 5, 2, "İstanbul", "İzmir", "Ankara", "Bursa", "Konya"),
                    Q("Türkiye sınırları içinde doğup denize ulaşan en uzun nehir hangisidir?", 10, 2, "Sakarya", "Yeşilırmak", "Kızılırmak", "Gediz", "Büyük Menderes"),
                    Q("Dünyanın en büyük okyanusu hangisidir?", 5, 2, "Atlas Okyanusu", "Hint Okyanusu", "Büyük Okyanus (Pasifik)", "Arktik Okyanusu", "Güney Okyanusu"),
                    Q("Çanakkale Deniz Zaferi hangi yıl kazanılmıştır?", 10, 2, "1912", "1914", "1915", "1918", "1922"),
                    Q("\"Çalıkuşu\" romanının yazarı kimdir?", 10, 1, "Halide Edib Adıvar", "Reşat Nuri Güntekin", "Yakup Kadri Karaosmanoğlu", "Ömer Seyfettin", "Peyami Safa"),
                    Q("Su hangi iki elementin bileşiğidir?", 5, 0, "Hidrojen ve oksijen", "Azot ve oksijen", "Karbon ve hidrojen", "Hidrojen ve azot", "Oksijen ve karbon"),
                    Q("Güneş Sistemi'ndeki en büyük gezegen hangisidir?", 10, 3, "Satürn", "Neptün", "Dünya", "Jüpiter", "Mars"),
                    Q("Bir futbol takımı sahada en fazla kaç oyuncuyla oynar?", 5, 4, "9", "10", "12", "13", "11"),
                }),
        }),
        new("İngilizce", "İngilizce dil bilgisi ve kelime sınavları.", new[]
        {
            new DemoExam("İngilizce Seviye Tespit", "Temel dil bilgisi ve kelime soruları. (Şu an yayında değil.)",
                20, 50, ShuffleQuestions: false, ShuffleOptions: false, IsActive: false, DemoWindow.Always, new[]
                {
                    Q("She ___ to school every day.", 10, 1, "go", "goes", "going", "gone", "is go"),
                    Q("I ___ a book right now.", 10, 3, "read", "reads", "have read", "am reading", "was read"),
                    Q("They ___ in Istanbul since 2015.", 15, 2, "live", "are living", "have lived", "lived", "will live"),
                    Q("If it rains tomorrow, we ___ at home.", 15, 0, "will stay", "stayed", "would stay", "are staying", "had stayed"),
                    Q("\"Happy\" kelimesinin zıt anlamlısı hangisidir?", 10, 4, "Glad", "Cheerful", "Excited", "Joyful", "Sad"),
                    Q("He is ___ than his brother.", 10, 1, "tall", "taller", "tallest", "more tall", "the tallest"),
                    Q("Which sentence is correct?", 15, 2, "He don't like coffee.", "She have a car.", "They are playing football.", "I is a student.", "We was at home."),
                }),
        }),
    };
}
