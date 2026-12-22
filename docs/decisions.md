# Karar Kaydı

Yeni kararları en üste ekle. Kararlar silinmez; değişirse yeni kayıt açılır ve eskisi "Yerini aldı: #N" diye işaretlenir.

## Şablon

### #N — [Karar başlığı]
- Tarih:
- Durum: Kabul edildi / Yerini aldı: #M
- Bağlam: [Neden bu karara ihtiyaç duyduk]
- Karar: [Ne seçtik]
- Alternatifler: [Neleri değerlendirdik, neden reddettik]
- Sonuçları: [Bu kararın getirdiği kısıtlar ve riskler]

---

### #28 — Harita ayrı bir World sahnesindedir; sunucu onu Fish-Net ile global yükler, client'lar bağlanınca kendiliğinden yükler
- Tarih: 2026-12-22
- Durum: Kabul edildi
- Bağlam: G5'te harita yapılacak. Şu an client (`NetSpike`) ve sunucu (`NetSpikeServer`) için ayrı başlangıç sahneleri var ve ikisi de küçük bir test zemini içeriyor (roadmap → Açık konular, "iki sahne meselesi"). Harita iki sahneye ayrı ayrı kopyalanırsa sunucunun çarpışma hesabı ile client'ın gördüğü dünya ayrışır. İleride taş ve depo ağ nesnesi olacak, bu yüzden sahnenin Fish-Net'le tutarlı yüklenmesi gerekiyor. Süleyman önerdi; Ulaş Fish-Net tarafını kontrol etti, Enes onayladı.
- Karar:
  - **Sahneler:** Harita tek bir **World** sahnesindedir; Süleyman düzenler. Başlangıç sahneleri (client ve sunucu) Ulaş'ındır ve haritayı içermez.
  - **Yükleme:** Sunucu başlayınca World'ü `SceneManager.LoadGlobalScenes` ile additive yükler ve aktif sahne yapar (`PreferredActiveScene`; ışık ayarları World'den gelir). Client'lar bağlanınca, sonradan bağlananlar da dahil, global sahneleri Fish-Net üzerinden kendiliğinden yükler; client kendi başına yükleme yapmaz. World'deki ağ nesneleri (taş, depo) böylece Fish-Net'in sahne nesneleri olarak eşleşir.
  - **World'e Client bileşeni konmaz** (#16). Kamera, HUD, efektler (`WetnessDrips` dahil) ve Client assembly'sindeki her şey client başlangıç sahnesinde kalır ya da çalışma zamanında eklenir. Aksi halde sunucuda "eksik script" uyarısı çıkar.
  - **Görsel ve çarpışma ayrıdır (Enes'in A6'sı):** World'de taş ve depo için sadece collider ve konum bulunur. Model, ışıma, çatlama, su seviyesi ve efektler ayrı bir prefab'dır; client'ta çalışma zamanında üstüne takılır (hortumdaki `Attach` kalıbı) ve taşın canını, deponun doluluğunu 0–1 değer olarak alır. Collider'lar modelden üretilir; elle ayrıca değiştirilmez, model değişince birlikte güncellenir.
  - **Kırılan kristal:** Taş kırılınca havadaki kristalin collider'ı (ayrı bir nesne) hem sunucuda hem client'larda kapanır. Böylece mermiler boşluğa çarpmaz. Kırılma durumu sunucudan gelir; bağlama N3'te Ulaş'ındır.
  - **Doğma noktaları World'dedir** ve küçük bir işaret bileşeniyle bulunur: `SpawnPoint` (Gameplay, takım numarası alanı; -1 = herhangi). Karakter nesnenin +Z yönüne bakarak doğar. Sunucu World yüklendikten sonra bu bileşenleri bulur ve oyuncuları ancak o zaman doğurur. Başlangıç sahnesindeki bir bileşen World'deki nesneye Inspector'dan bağlanamadığı için boş nesne ya da isim/etiket araması yerine bileşen kullanılır.
- Alternatifler:
  - Haritayı iki başlangıç sahnesine kopyalamak: iki kopya ayrışır, her değişiklik iki kez yapılır; reddedildi.
  - Client ve sunucunun World'ü kendi başına (Unity `SceneManager`) yüklemesi: World'deki ağ nesneleri Fish-Net'le eşleşmeyebilir, sonradan bağlanan client'ı ayrıca ele almak gerekir; reddedildi.
  - Tek sahne (başlangıç ve harita birlikte): client'a özel nesneler (kamera, HUD) sunucu sahnesine girer ya da sunucuda eksik script uyarısı verir; reddedildi.
  - Görseli World'deki taşın içine koymak: Client bileşenleri sunucuya girer (#16); reddedildi.
- Sonuçları:
  - Haritanın mesh ve dokuları sunucu derlemesine de girer (sunucunun çarpışma hesabı için collider'lar gerekli). Sunucu derleme boyutu G5'ten sonra ölçülür.
  - World build listesinde hem client hem sunucu hedefinde olmalı.
  - PlayMode testleri şimdilik kendi küçük zeminlerini kurar; World'e bağlı testler G5'ten sonra gelir.
  - Süleyman G5'te ProBuilder paketini ekler (`manifest.json` ve `packages-lock.json`). Ekip pull ettikten sonra Unity paketi kendiliğinden indirir.

### #27 — Mermi görselleri için Gameplay'de `ProjectileFeed` buluşma noktası; sadece görsel ve ses içindir
- Tarih: 2026-12-22
- Durum: Kabul edildi
- Bağlam: N2c'de client'lar mermiyi, namlu püskürmesini ve isabet sıçramasını gösterecek. Sunucunun duyurusu Networking'de (Fish-Net RPC), görseller Client'ta (`Scripts/Client/Net/`). #16'ya göre Networking Client'a, Client da Networking'e ya da Fish-Net'e bağlanamaz. Yerel oyuncu için bu sorun `LocalPlayer` buluşma noktasıyla çözülmüştü. Ulaş önerdi, Süleyman iki şartla onayladı.
- Karar:
  - `Gameplay/Weapons/ProjectileFeed`: statik, ağ kodu içermeyen bir buluşma noktası. Olaylar "mermi doğdu" (sahip, atış sırası, başlangıç, hız, silah ayarı, ateş edenin Transform'u, tahmin mi) ve "isabet oldu" (sahip, atış sırası, nokta, normal, oyuncu mu). Networking yayınlar (owner tahmini ve sunucu RPC'si), Client dinler. Çevrimdışı atıcı da ileride kullanabilir.
  - **Sadece görsel ve ses için kullanılır.** Can, hasar, ıslaklık, su gibi oyun mantığı buna bağlanmaz; onlar sunucu olaylarından yürür (N3). Kanaldaki bilgi tahmin içerebilir ve sunucunun kararıyla çelişebilir.
  - **Abonelikler temizlenir:** Abone olan her bileşen `OnDisable`/`OnDestroy`'da aboneliğini kaldırır. `ProjectileFeed` Play'e girişte sıfırlanır (`LocalPlayer.ResetState` kalıbı). Client durunca yayın yapılmaz.
  - `Gameplay/` Süleyman'ın alanıdır. Bu dosyayı Ulaş ekler; değişiklikleri birlikte konuşulur.
- Alternatifler:
  - Client'ın Networking'e ya da Fish-Net'e bağlanması: #16'daki bağımlılık yönünü bozar, Client kodu Fish-Net'e bağımlı olur; reddedildi.
  - Networking'in görselleri doğrudan oluşturması: Client kodu ve efekt bileşenleri sunucu tarafına girer; reddedildi.
  - Ağ prefab'ına Client bileşeni koymak: sunucuda eksik script uyarısı verir (#16); reddedildi.
- Sonuçları: Ses efektleri (A4) de ileride bu kanalı dinleyebilir. Kanal oyun mantığı için kullanılmaya başlanırsa, ki bu kayıt bunu yasaklıyor, tahmin edilmiş bilgi yüzünden client ile sunucu ayrışır; incelemede buna bakılır.

### #26 — Mermi doğarken gövdeden namluya tarama yapılır; kural çevrimdışı atıcı ve sunucu için ortaktır
- Tarih: 2026-12-21
- Durum: Kabul edildi
- Bağlam: Mermi namludan doğuyor. Namlu, karakterin dikey ekseninden yaklaşık 0,6 m (nişanda 0,65 m) uzakta. Uçuştaki tarama merminin doğduğu tick'te başlamıyor; ilk taranan parça, namludan ilk adımın sonuna kadar. Bu yüzden iki sorun çıkıyordu. Rakip yaklaşık 1 m'den yakınsa namlu rakibin kapsülünün içinde kalıyor ve mermi rakibi vurmadan arkasına gidiyor (raycast, başladığı noktayı içeren collider'ı raporlamaz). Duvara yapışıkken ateş edilince namlu duvarın içine ya da arkasına düşüyor ve mermi duvarın öbür tarafında doğuyor. İki sorun hem Süleyman'ın çevrimdışı atıcısında (`LocalWeaponShooter`) hem de N2b'deki sunucu kodunda (`ServerProjectileSystem`) vardı. N2b incelemesinde fark edildi; Ulaş öneriyi getirdi, Süleyman ortak fonksiyonla ve filtre kuralıyla genişletti.
- Karar:
  - **Çizgi:** Mermi doğmadan önce karakterin dikey ekseninde, namlu yüksekliğindeki noktadan namluya kadar bir çizgi taranır. Başlangıç noktası `rootPos + yukarı * namlu ofsetinin yüksekliği`, bitiş noktası namlu konumu (`AimGeometry.MuzzlePosition`). Normal ve nişan halinde ilgili namlu ofseti kullanılır. Kamera kullanılmaz; kameranın duvarın öbür tarafında olması taramayı etkilemez.
  - **Ortak fonksiyon:** Çizgiyi `Gameplay/Weapons`'taki (`AimGeometry`) tek bir saf fonksiyon hesaplar. Bu fonksiyon fizik çağrısı yapmaz, sadece başlangıç ve bitiş noktalarını verir; Gameplay'de fizik çağrısı olmaması kuralı ve EditMode testleri korunur. Raycast'i ve filtreyi çağıran taraf yapar: çevrimdışında `LocalWeaponShooter` (`TargetDummy`), sunucuda `ServerProjectileSystem` (`NetPlayerMotor`).
  - **Filtre kuralı (iki taraf aynen uygular):**
    - Ateş eden ve takım arkadaşları yok sayılır; tarama onların içinden geçer.
    - Rakibe değerse isabet olur. Mermi doğmaz; taşıdığı su rakibe gider, isabet olayı normal isabetle aynı bilgileri taşır.
    - Duvara, zemine ya da başka bir dünya nesnesine değerse mermi orada biter; dünya isabeti olarak bildirilir.
    - Birden fazla şeye değerse ilk çarpan, yani başlangıca en yakın olan kazanır.
    - Hiçbir şeye değmezse mermi namludan normal şekilde doğar.
    - Bu kural uçuştaki taramanın kuralıyla aynıdır. İleride uçuştaki taramaya yeni bir hedef türü eklenirse (ör. taş, #25) gövde taraması da aynı şekilde davranır.
  - **İş bölümü:** Ortak fonksiyonu ve çevrimdışı atıcıdaki kullanımını Süleyman, G4 merge edildikten sonra ayrı bir branch'te (`feature/gameplay-muzzle-sweep`) yazar ve imzayı Ulaş'a gösterir. Sunucu tarafını Ulaş ayrı ve küçük bir netcode işi olarak bağlar.
- Alternatifler:
  - Hiçbir şey yapmamak: su tabancası savaşında yakın mesafe sık yaşanır, rakibin içinden geçen mermi oyuncuya hata gibi görünür; reddedildi.
  - Namluyu gövdeye yaklaştırmak: tabanca modeli ve nişan pozu (G2b) bozulur, duvar sorunu çözülmez; reddedildi.
  - Namluda küre çakışma kontrolü (`OverlapSphere`): rakibin içindeki namluyu yakalar ama duvarın arkasına düşen namluyu yakalamaz; reddedildi.
  - Kameradan namluya tarama: kamera duvarın öbür tarafında olabilir ve sunucuda gerçek bir kamera yok; reddedildi.
  - Raycast'i ortak fonksiyonun içinde yapmak: Gameplay'e fizik bağımlılığı getirir ve iki tarafın farklı hedef türleri (`TargetDummy`, `NetPlayerMotor`) için ortak bir arayüz gerektirir; reddedildi. Kural bu kayıtta tek yerde tanımlı.
- Sonuçları:
  - Bir atış artık doğduğu tick'te isabet edebilir. N2c'deki görseller bunu desteklemeli: uçuş görseli olmadan namlu efekti ve sıçrama.
  - Sunucu tarafı ve çevrimdışı atıcı aynı fonksiyonu çağırdığı için birinin davranışı değişirse öteki de değişir. İmza değişecekse Süleyman ve Ulaş birlikte karar verir.
  - Fonksiyon gelene kadar iki tarafta da yakın atış boşluğu sürüyor; M1 playtest'inden önce kapanmalı.

### #25 — Taş, depo ve depodan doldurma: başlangıç değerleri (M1)
- Tarih: 2026-12-21
- Durum: Kabul edildi
- Bağlam: G4 (taş ve depo mantığı) başlıyor. GDD taşın depoya su doldurduğunu, depoda etkileşim tuşu basılı tutulunca tüpün dolduğunu ve taşın suyla kırıldığını söylüyor ama sayıları ve bazı kuralları (depo başta dolu mu, taş iyileşir mi, kendi taşına hasar, yakınlık, yeniden doğunca durum) vermiyordu. Süleyman sayıların kafasında canlanmadığını, Unity'de deneyerek ayarlanacağını söyledi; şimdilik önerilen değerler kullanılıyor.
- Karar:
  - Depo 6000 birim su tutar (5 tam tüp). Maç başında doludur.
  - Taş, kırılmadıkça depoya saniyede 100 birim su ekler; depo doluysa fazlası kaybolur.
  - Doldurma: oyuncu kendi deposuna 2 m yakınken **E** (Input System `Interact`) basılı tuttukça tüpüne su akar; hız silahın doldurma hızıdır (boş tüp ~3 sn). Depoda ne kadar varsa o kadar alınır. Birden fazla oyuncu aynı depodan aynı anda doldurabilir. Deneme sahnesindeki geçici R tuşu kalkar.
  - Taşın canı 600'dür. Rakibin her su tabancası isabeti taşa 2 hasar verir (değer silah ayarında; ıslaklık uygulanmaz). Kendi takımının suyu kendi taşına hasar vermez. Taş kendini iyileştirmez.
  - Taşın canı 0 olunca kırılır: depoya artık su eklenmez, depoda kalan su kullanılabilir, o takım yeniden doğamaz (#21: herkese duyuru sesi ve HUD uyarısı).
  - Yeniden doğan oyuncunun canı 100, ıslaklığı 0'dır; tüpündeki su ölmeden önceki kadardır. Bekleme süresi GDD'deki formüldür (5 sn + her 5 dakikada +3 sn, en fazla 20 sn).
  - Bütün değerler ayar dosyasındadır (ScriptableObject); deneme sahnesinde ve M1 playtest'inde ayarlanır.
- Alternatifler: Depo maç başında boş (ilk çatışmaya kadar bekleme olur, açılışı yavaşlatır; reddedildi); taşın yavaşça kendini iyileştirmesi (savunmayı ve baskını anlamsızlaştırabilir, M1'de gerek yok; playtest'ten sonra düşünülebilir); rakip depodan su çalma (GDD'de M2; G4'te yok, ama doldurma kodu takım kontrolüyle yazılır ki M2'de açılabilsin).
- Sonuçları: G4 saf mantık olarak yazılır (taş, depo, doldurma, yeniden doğma süresi) ve test sahnesinde denenir; ağa bağlama N3'te yapılır. Etkileşim tuşu GDD'ye yazıldı. Sayılar deneme yanılmayla değişecek; değişince bu kayda not düşülür.

---

### #24 — Hareket ve atış hız sınırları, sunucunun tick başına bir girdi işlemesine dayanır; Fish-Net'in `DropExcessiveReplicates` ayarı açık kalır
- Tarih: 2026-12-21
- Durum: Kabul edildi
- Bağlam: N2a'da (`feature/net-weapon-input`) ateş girdisi ağa eklendi. Sunucu her girdi için hareketi (`Step`) ve `WeaponMath.TryFire`'ı bir kez çalıştırıyor. Atış aralığı ve yürüme hızı "girdi başına" uygulandığı için, sunucu bir tick'te birden fazla girdi işlerse hileli bir client fazla paket göndererek daha hızlı ateş edebilir ya da daha hızlı koşabilir. Fish-Net'te bunu `PredictionManager`'daki `DropExcessiveReplicates` ayarı belirliyor. Ayar açıkken (varsayılan) sunucu fazla gelen girdileri atar. Kapalıyken 3 saniyeye kadar girdi biriktirir ve kuyruğu boşaltmak için tick başına birden fazla girdi işler. Fish-Net'in kendi açıklaması da bunun hız hilesine yol açabileceğini söylüyor. `code-reviewer` N2a incelemesinde bu bağımlılığı Fish-Net kaynağından doğruladı.
- Karar:
  - Atış aralığı ve hareket hızı ayrıca saniye başına sayılmaz. Sınırı "sunucu tick başına en fazla bir girdi işler" garantisi sağlar.
  - `DropExcessiveReplicates` açık kalır. Bu ayar Fish-Net'te `internal` olduğu için oyun kodu çalışma anında okuyamıyor. Bunun yerine `WeaponNetTests.PredictionManager_DropsExcessiveReplicates` PlayMode testi ayarı reflection ile okur. Ayar kapanırsa ya da Fish-Net alanın adını değiştirirse test kalır.
  - Ağ yöneticisi kodla ve varsayılan ayarlarla kuruluyor; Inspector'dan kazara kapatılamıyor. `PredictionManager`'ı sahneye ya da prefab'a koyan biri bu ayara dokunmamalı.
- Alternatifler:
  - Sunucuda oyuncu başına saniyelik girdi sayacı tutmak: Fish-Net'in zaten yaptığı işi tekrarlar. Gecikme dalgalanmasında meşru oyuncuyu da cezalandırabilir. Şimdilik gerekmiyor; reddedildi.
  - Atış aralığını tick yerine sunucu saatiyle ölçmek: #17 ve #18'deki tick tabanlı, replay'de tekrarlanabilir tasarımı bozar; reddedildi.
  - Ayarı kapatıp bütün girdileri işlemek: Kötü bağlantıda girdi kaybını azaltır ama hız hilesine kapı açar. Sunucu otoriter kuralına aykırı; reddedildi.
- Sonuçları:
  - Kötü bağlantıda bazı girdiler atılabilir. Client kısa süre senkron dışı kalır, reconcile ile düzelir. M1 playtest'inde `-simlatency` ile gözlenir.
  - Fish-Net sürümü yükseltilirken bu test özellikle kontrol edilir. Alan adı değişirse test bilerek kalır; varsayım yeniden doğrulanmadan test sadece güncellenmez.
  - Yeni "girdi başına" mantıklar da (N2b mermi, G4 doldurma) aynı garantiye dayanır, ek sınır yazılmaz.
  - PlayMode testleri henüz CI'da değil (#19). Bu yüzden bu koruma şimdilik sadece yerel test çalıştırmalarında görülüyor.

### #23 — İsabet can götürür ve ıslatır; ıslaklık üç hastalık evresine yol açar, hastalık tek başına öldürmez
- Tarih: 2026-12-19
- Durum: Kabul edildi
- Bağlam: G3 (ıslaklık, hastalık, can) başlıyor. GDD'de "su canı doğrudan azaltmaz, sadece hastalık azaltır" yazıyordu. Süleyman hastalığın öldürmemesini, öldürmek için rakibin vurmaya devam etmesini istedi; iki kural birlikte uygulanınca can hiç 0 olmaz, kimse ölemezdi. Ayrıca hastalığın evreli olması (ağırlaştıkça daha hızlı can kaybı, daha geç iyileşme) istendi.
- Karar:
  - Rakibin her isabeti hem canı azaltır hem ıslaklığı artırır. Değerler silah ayarındadır (su tabancası: 2 can, 4 ıslaklık); diğer silahlar farklı değerler kullanır.
  - Islaklık 0–100. Evreler: Sağlıklı (0–29), Nezle (30–59), Grip (60–84), Zatürre (85–100). Her evrenin saniyelik can kaybı (0/1/1/2; ilk değer 0/1/3/6 idi, G3 playtest'inde hastalık çok hızlı can götürdüğü için Grip 1, Zatürre 2 yapıldı), canı indirebileceği alt sınırı (–/50/30/10) ve kurumaya başlama süresi (3/5/7/10 sn) vardır.
  - Hastalık canı alt sınırın altına indiremez; ölüm sadece isabetle olur. Can 0 olunca oyuncu ölür (yeniden doğma G4/N3).
  - Can sadece sağlıklıyken ve 4 sn vurulmayınca dolar (saniyede 5). Ağır evreden kuruma geç başladığı için iyileşme kendiliğinden uzar; ayrı bir yavaşlatma yoktur.
  - Evre sayısı, isimleri ve bütün değerler ayar dosyasındadır (ScriptableObject); M1 playtest'inde ayarlanır.
  - Zırh veya soğuğa karşı koruma M1'de yoktur; playtest'ten sonra ekipçe konuşulur (GDD → Açık sorular).
- Alternatifler: Suyun sadece ıslatması, canı sadece hastalığın götürmesi (eski GDD; hastalık öldürmezse kimse ölemez; reddedildi); hastayken su can götürür, sağlıklıyken götürmez (daha karmaşık, oyuncuya anlatması zor; reddedildi); bitirme vuruşu: can tabandayken tek isabet öldürür, öncesinde isabet can götürmez (uzun çatışmada hasarı yansıtmıyor; reddedildi); 4 veya daha fazla evre, verem dahil (oyuncu çatışmada evreleri ayırt edemez, her evre ek görsel iş; verem gerçekte ağır bir hastalık, neşeli bir oyunda rahatsız edici olabilir; M1'de 3 evre seçildi, playtest'ten sonra artırılabilir).
- Sonuçları: GDD'deki "su canı doğrudan azaltmaz" kuralı kalktı. HUD (A3) ıslaklık eşiği yerine evre gösterebilmeli; `PlayerHud.SetSickThreshold`/`SetSick` evre bilgisine göre yeniden düşünülebilir (Enes). N3'te can, ıslaklık ve evre senkronize edilir; isabet hesabı N2'de sunucuda yapılır, hasar ve ıslaklık uygulaması G3 mantığını çağırır. Takım arkadaşının isabeti hiçbir şey yapmaz (GDD → Silahlar).

### #22 — Su sırttaki tüpte durur, hortumla tabancaya bağlıdır; tabancadaki mavi hazne süstür
- Tarih: 2026-12-17
- Durum: Kabul edildi
- Bağlam: Karakter modelinin sırtında bir su tüpü, tabanca modelinin üstünde de şeffaf mavi bir hazne var. GDD'de su "silahın haznesine" doluyordu; hangi parçanın suyu taşıdığı belli değildi. G2'de (PR #40, #50) hazne mantığı yazıldı: bitene kadar sıkılır, sadece depodan dolar. Enes GDD'nin güncel olmadığını ve tabancadaki haznenin ne olacağını sordu.
- Karar:
  - Oyuncunun suyu sırttaki tüpte durur. Tüp bir hortumla tabancaya bağlıdır. Oyuncu tüp bitene kadar sıkar; şarjör değiştirme (reload) yoktur.
  - Koddaki `WeaponState.Water` bu tüptür; mantık değişmez. Tüp sadece depodan dolar (G4, etkileşim tuşu basılı); doldurma hızı `WeaponSettings.RefillPerTick` (14/tick, boştan ~2,9 sn).
  - Tabanca modelinin üstündeki şeffaf mavi hazne **silinmez**, süs olarak kalır. Su miktarını göstermez, mantıkta karşılığı yoktur. Süleyman ve Enes'in ortak kararı.
  - Hortum Enes'in işidir (A5). Gelene kadar bağlantı hayali sayılır; namlu ucunun yeri değişirse `MuzzleOffset` / `AimMuzzleOffset` yeniden ölçülür.
  - G4'e kadar deneme sahnesinde R tuşu tüpü geçici olarak doldurur; G4'te kalkar.
- Alternatifler: Suyu tabancanın haznesinde tutmak (sırttaki tüple çelişir, oyuncu suyun nerede olduğunu karıştırır; reddedildi); tabancadaki hazneyi silmek (Enes önerdi; Süleyman görünüşü için kalmasını istedi, ortak kararla kaldı); tabancadaki hazneyi su göstergesi yapmak (ek iş, HUD suyu zaten gösteriyor; M2'de yeniden düşünülebilir).
- Sonuçları: Her silah aynı tüpten mi beslenecek, silah değişince tüp ne olur gibi sorular M2'de (su balonu ve diğer silahlarla) karara bağlanır. Hortum Idle, Run ve Aim pozlarında gövdenin içine girmemelidir.

### #21 — Taş kırılınca herkese 2D kırılma sesi ve HUD uyarısı; olay mesafeden bağımsız bütün client'lara gider
- Tarih: 2026-12-16
- Durum: Kabul edildi
- Bağlam: Taş kırılması oyun durumunu bütün oyuncular için değiştirir; o takım artık yeniden doğamaz (GDD → Yeniden doğma). A4b'de (PR #43) taş kırılma sesi haritadaki herkesin duyduğu 2D ses olarak yapıldı. Enes, Fish-Net'in mesafe koşulları (observer) uzaktaki oyuncuyu dışarıda bırakırsa uzaktaki oyuncunun olayı ve sesi alamayacağını belirtti. Şu an projede observer koşulu yok; her client her nesneyi görüyor.
- Karar:
  - Taş kırılınca tek bir ses çalar: `SFX_StoneBreak`, 2D (`spatialBlend = 0`); oyuncu nerede olursa olsun aynı yükseklikte duyulur. Ayrı bir uyarı sesi yoktur.
  - Sesle aynı anda her oyuncunun ekranında HUD uyarısı çıkar: "[Takım] takımının taşı kırıldı".
  - "Taş kırıldı" olayı mesafeden bağımsız olarak bütün client'lara ulaşır. İleride mesafe koşulu eklenirse taş nesneleri bunun dışında tutulur ya da olay maç düzeyindeki global bir nesneden yayınlanır.
- Alternatifler: Taşın konumundan gelen 3D kırılma sesi (uzaktaki oyuncu duymaz ya da kısık duyar; olay herkesi etkilediği için reddedildi); kırılma sesine ek ayrı bir global uyarı sesi (iki ses gereksiz, kırılma sesi zaten herkese duyuluyor; reddedildi); HUD uyarısı olmadan sadece ses (hangi takımın taşının kırıldığı sesle anlaşılmaz; reddedildi).
- Sonuçları: N3'te taş kırılma olayı bütün client'lara gönderilir (kabul ölçütü). HUD'a yeni bir uyarı alanı gerekir (A3b, Enes); gerçek olaya bağlama G4/N3'te yapılır. 30. dakikada bütün taşlar aynı anda kırılınca birden çok uyarı ve ses üst üste gelir; nasıl gösterileceğine playtest'te bakılır.

### #20 — Yapay zekayla üretilen sesler public repoda tutulur, yayından önce repo private yapılır
- Tarih: 2026-12-16
- Durum: Kabul edildi
- Bağlam: A4 sesleri ElevenLabs Sound Effects ile, ücretli planla üretildi. Ücretli planda ticari kullanım serbest (Terms of Service §1(c)); ElevenCreative Terms Exhibit 4 §2 (09.10.2026) oyun içinde kullanıma izin veriyor ama çıktıyı tek başına satmayı, ses kütüphanesine koymayı ve "isolated audio files or samples" olarak erişime açmayı yasaklıyor. Repo public olduğu için ham ses dosyaları herkes tarafından indirilebilir; bunun bu maddeye girip girmediği sözleşmede açık değil. Enes riski kabul etmeyi önerdi, Ulaş (repo sahibi) onayladı.
- Karar:
  - ElevenLabs sesleri public repoda Git LFS ile tutulur; lisans tablosunda "Repoda dağıtım: belirsiz" olarak işaretlenir.
  - Oyun Steam'de yayınlanmadan önce repo private yapılır (roadmap → M5).
- Alternatifler: Repoyu şimdi private yapmak (GitHub Actions ücretsiz dakikaları ayda 2000'le sınırlanır, Unity CI uzun sürer; #19 public repoya dayanıyor, reddedildi); sesleri ayrı private repoda alt modül olarak tutmak (kurulum ve iş akışı yükü, prototip için fazla, reddedildi); ElevenLabs'e yazılı sormak (cevap beklenmeden ilerlenmek istendi; hâlâ yapılabilir).
- Sonuçları: Repo public kaldığı sürece sesler indirilebilir; ElevenLabs itiraz ederse dosyaların kaldırılması istenebilir ve Git geçmişinden silmek zordur. Private yapmak sadece o andan sonrasını kapatır: o zamana kadar yapılan klon ve fork'lar (fork'lar public kalır) dosyaları içermeye devam eder. Yeni yapay zeka asset'i eklerken aynı soru tekrar sorulur; aracın şartları lisans tablosuna yazılır.

### #19 — PlayMode testleri CI'a iki aşamada eklenir
- Tarih: 2026-12-16
- Durum: Kabul edildi
- Bağlam: Netcode için PlayMode testleri yazılıyor (feature/net-playmode-tests). Şu an CI'da sadece EditMode koşuyor ve `main`'in tek zorunlu kontrolü `EditMode Tests`. Repo public olduğu için Actions dakikaları ücretsiz; LFS CI'da cache'leniyor.
- Karar:
  - PlayMode testleri CI'a eklenir. CI değişikliği, PlayMode testleri yerelde üst üste kararlı geçtikten sonra ayrı bir PR'da yapılır.
  - **Deneme (1 hafta):** PlayMode ayrı bir job olarak koşar (`PlayMode Tests`), zorunlu kontrol değildir. `EditMode Tests` değişmez.
  - **Kalıcı:** Bir hafta boyunca PlayMode testlerinde aralıklı (flaky) bir kalma olmazsa EditMode ve PlayMode tek Unity çalıştırmasında koşar (`testMode: all`) ve zorunlu kontrol olur. Job adı değişirse ruleset'teki zorunlu kontrol adı aynı anda güncellenir.
  - LFS CI'da indirilmeye devam eder, cache'lenir.
- Alternatifler: Baştan `testMode: all` ile tek çalıştırma (deneme süresinde aralıklı bir PlayMode hatası zorunlu kontrolü kırar ve merge'leri durdurur, reddedildi); tek çalıştırma + `continue-on-error` (EditMode hatalarını da gizler, reddedildi); CI'da LFS'i kapatmak (PlayMode sahneleri LFS asset'lerine bağlı olabilir, yanlış sonuç riski; zaten cache'li olduğu için kazancı az, reddedildi).
- Sonuçları: CI iki PR'da değişir. Deneme haftasında Unity iki kez açıldığı için PR başına CI süresi geçici olarak daha uzun olur. Zorunlu kontrol adının değişmesi ruleset güncellemesi gerektirir; bunu repo yöneticisi (Ulaş) yapar.

### #18 — Atış aralığı geri sayımla tutulur, saçılma tohumu tick kullanmaz (#17'nin iki maddesini değiştirir)
- Tarih: 2026-12-16
- Durum: Kabul edildi
- Bağlam: G2 imzaları incelenirken Ulaş şunu buldu: Fish-Net'te sunucudaki `rd.GetTick()` client'ın pakete yazdığı değerdir (`NetworkBehaviour.Prediction.cs`). #17'deki "son atış tick'i" ile atış aralığı mutlak tick'e göre hesaplanırsa hileli bir client tick'i şişirip birkaç kat hızlı ateş edebilir. Saçılma tohumu da aynı değere dayanıyordu.
- Karar:
  - **Atış aralığı geri sayımdır:** `WeaponState`'te son atış tick'i yerine `CooldownTicks` tutulur. Ateş edilince `FireIntervalTicks`'e kurulur, her `TryFire` çağrısında (tick başına bir kez) 1 azalır; 0 iken ateş edilebilir. `TryFire` tick parametresi almaz.
  - **Saçılma tohumu oyuncu id + atış sırasıdır** (`ShotIndex`); tick kullanılmaz. `ShotIndex` reconcile'a giren silah durumundadır.
  - **Tek girdi kaynağı:** `WeaponInput` sadece `Fire` ve `Pitch` taşır; nişan (`Aim`) ve yatay açı (`Yaw`) `MovementInput`'tan okunur. Hareket ve silah girdisi aynı tick'te tek bir örnekleme çağrısıyla alınır; iki ayrı çağrı kuralı (latch'ler yanlış sırada tükenir) hataya açık olduğu için kullanılmaz.
  - Takım (`TeamId`) mermi oluşturulurken verilir. Görsel tekrarı önleme anahtarı `OwnerId + ShotIndex`'tir. Su miktarı tam sayıdır. Sunucudaki nişan raycast'ini N2'de Ulaş yapar; pitch kırpması dışında ek girdi sınırı yoktur. Tick sayısıyla verilen ayarların (`FireIntervalTicks`, `LifetimeTicks`) 30 Hz tick'e bağlı olduğu ayar dosyasında belirtilir.
  - **Hazne:** Maç başında boştur. Ölünce su korunur; yeniden doğuşta silah durumu sıfırlanmaz (GDD → Su tabancası).
- Alternatifler: Mutlak tick'le atış aralığı (client tick'i şişirerek hızlı ateş edebilir, reddedildi); tohumda tick (aynı sebeple, reddedildi); silah girdisi için ayrı örnekleme çağrısı (çağrı sırası hatasına açık, reddedildi).
- Sonuçları: #17'nin "son atış tick'i" ve "tohum: tick + oyuncu id + atış sırası" ifadelerinin yerini bu kayıt alır; #17'nin geri kalanı geçerlidir. `PlayerInputReader`'ın örnekleme imzası değişir; N2'de `NetPlayerMotor` yeni imzaya geçer (Ulaş). Tohum tahmin edilebilir olduğundan hileci saçılmayı önceden hesaplayabilir; saçılma küçük olduğu için kabul edildi.

### #17 — Su tabancası mantığı Gameplay'de saf ve tick tabanlı yazılır, mermiyi ve isabeti sunucu hesaplar
- Tarih: 2026-12-16
- Durum: Kabul edildi; atış aralığı ve saçılma tohumu maddelerinin yerini #18 aldı
- Bağlam: G2 (su tabancası mantığı, Süleyman) ile N2 (ağ üzerinden su mermisi, Ulaş) aynı hesaba ihtiyaç duyuyor: atış izni, hazne, merminin yolu. #14'teki gibi iki yerde yazılırsa client tahmini ile sunucu sonucu ayrışır. Mermi yerçekimiyle düşen uçan bir damla (GDD → Silahlar), anında isabet değil.
- Karar:
  - **Silah durumu saf bir struct'tır** (hazne su miktarı, son atış tick'i). `TryFire(state, input, settings, tick)` yeni durumu ve sonucu (ateş edildi mi, harcanan su) döndürür. Atış aralığı tick sayısıyla hesaplanır; `Time.time` kullanılmaz. Client ateşi tahmin edip replay'de tekrar oynatır; silah durumu reconcile'a girer. Depodan doldurma için `AddWater` aynı durum üzerinde çalışır.
  - **Mermi hesabı saftır:** nişan yönü ve saçılmadan başlangıç hızı; yerçekimiyle tick başına ilerleme (`Step`). Yerçekimi, hız, saçılma, mermi başına su ve ömür silah ayarındadır (ScriptableObject); diğer silahlar aynı hesabı farklı değerlerle kullanır.
  - **Saçılma deterministiktir:** tohum tick + oyuncu id + atış sırasından türetilir; sunucu ve client aynı sapmayı hesaplar, aynı tick'te ateş eden iki oyuncu aynı yöne sapmaz. Nişan alırken saçılma sıfırdır.
  - **Client sadece ateş girdisini ve nişan açısını (yaw, pitch) gönderir.** Çıkış noktasını ve nişan noktasını sunucu karakterden hesaplar. Bunun için gereken kamera geometrisi (omuz ofseti, pivot yüksekliği, mesafe; normal ve nişan hali) Client'taki `CameraConfig`'ten Gameplay'deki bir ayara taşınır; kamera ve sunucu aynı değerleri okur.
  - **Sunucuda mermi başına NetworkObject yoktur:** sunucu hafif bir mermi listesi tutar, client'lar mermiyi sadece görsel olarak gösterir.
  - **İsabeti sunucu hesaplar:** tick başına merminin eski ve yeni konumu arasını tarar. Hedef karakterin kapsülüdür (kemikler değil). Ateş eden kendini vurmaz; mermi takım arkadaşının içinden geçer ve onu etkilemez. İsabette mermi taşıdığı su miktarını bildirir; bunun ıslaklığa çevrilmesi G3'te, taş hasarına çevrilmesi G4'te yapılır.
  - **Zaman:** İsabet sunucu zamanına göre hesaplanır. Sunucu yeni mermiyi ateş edenin gecikmesi kadar ileri sarabilir (catch-up, üst sınırlı); Fish-Net ücretsiz sürümde yapılabildiğini Ulaş N2'de doğrular.
  - G2'de Süleyman silah durumunu, `TryFire`, `AddWater`, mermi hesabını, saçılmayı, kamera geometrisi ayarını, testleri ve çevrimdışı bir deneme sahnesini yazar. Ağ, mermi listesi, çarpışma taraması ve catch-up N2'de Ulaş'ındır.
- Alternatifler: Anında isabet (hitscan; su hissine uymuyor, reddedildi); mermi başına NetworkObject (ağ ve sunucu yükü yüksek, reddedildi); `Time.time` ile atış aralığı (replay'de tekrarlanamaz, reddedildi); sadece tick'ten saçılma tohumu (aynı tick'te ateş eden oyuncular aynı sapar, reddedildi); çıkış noktasını client'ın göndermesi (client'a güvenmek olur, reddedildi); kemiklerle isabet (sunucuda animasyon kapalı, kemikler hareket etmez; reddedildi).
- Sonuçları: N2, G2'nin imzalarına bağlıdır; imza hazır olunca Ulaş'a gösterilir, sonradan değişecekse ikisi birlikte karar verir. Kamera geometrisi ayarı Gameplay'e taşınınca `PlayerCameraRig` oradan okur. Lag compensation olmadığı için yüksek gecikmeli oyuncu hareketli hedefi biraz önden nişan almak zorunda kalabilir; playtest'te değerlendirilir.

### #16 — Client'a özel kod `WaterWar.Client` assembly'sinde; yerel oyuncu `LocalPlayer` üzerinden bulunur
- Tarih: 2026-12-16
- Durum: Kabul edildi
- Bağlam: G1 kamerası Cinemachine kullanıyor. Kamera `WaterWar.Gameplay` içinde kalsaydı, Gameplay'e bağlı olan Networking ve sunucu tarafı da Cinemachine'e bağımlı olurdu; ileride HUD, efekt ve ses gibi sadece client'ta çalışan kodlar da aynı yere girerdi. Ayrıca ağlı oyunda karakteri sunucu oluşturduğu için kameranın "yerel oyuncu hangisi?" sorusuna bir cevap bulması gerekiyor; Networking ise client koduna bağlanmamalı. Süleyman ve Ulaş birlikte karar verdi.
- Karar:
  - Sadece client'ta çalışan kod `WaterWar.Client` assembly'sinde (`Scripts/Client/`) durur: kamera (`PlayerCameraRig`, `CameraConfig`, `LookAngles`), çevrimdışı deneme bileşeni `LocalPlayerMotor`; ileride HUD, efekt ve ses. Asmdef'te `!UNITY_SERVER` kısıtı vardır, sunucu derlemesine girmez.
  - Bağımlılık yönü: Client → Gameplay, Shared. Networking ve Gameplay, Client'a bağlanmaz.
  - `PlayerInputReader` Gameplay'de kalır (#15; netcode onu kullanır).
  - Yerel oyuncu için Gameplay'de küçük bir buluşma noktası olur: `LocalPlayer` (yerel oyuncunun Transform'u ve `PlayerInputReader`'ı + değişince haber veren bir olay). Ağlı oyunda netcode, sahibi olduğu karakter oluşunca `LocalPlayer`'a kaydeder, yok olunca temizler; çevrimdışı sahnede bunu `LocalPlayerMotor` yapar. Kamera `LocalPlayer`'ı dinleyip kaydedilen karakteri takip eder.
  - Ağ prefab'larına (NetworkObject) Client bileşeni konmaz; kamera ayrı prefab olarak sadece client'ta bulunur. Aksi halde `!UNITY_SERVER` yüzünden sunucuda eksik script uyarısı çıkar.
- Alternatifler: Kamerayı Gameplay'de bırakmak (sunucu tarafı client koduna ve Cinemachine'e bağımlı olur, reddedildi); `!UNITY_SERVER` kısıtı olmadan ayrı assembly (bağımlılık ayrılır ama client kodu sunucu derlemesine yine girer, reddedildi); Networking'in kamerayı doğrudan bağlaması (Networking'i Client'a bağlar, ayrımı bozar, reddedildi); kameranın sahnede "Player" etiketiyle oyuncuyu araması (ağda birden fazla oyuncu olduğu için hangisinin yerel olduğunu bilemez, reddedildi).
- Sonuçları: Cinemachine paketinin kendi DLL'i sunucu derlemesine yine de girebilir (paket assembly'si bizim kontrolümüzde değil); gerçek etkisini Ulaş sunucu derleme boyutunu ölçerek doğrular. Editörün aktif platformu Dedicated Server yapılırsa Client derlenmez ve ona bağlı EditMode testleri çalışmaz; testler normal platformda çalıştırılır. Netcode, N1'de `LocalPlayer`'a kayıt ve temizleme çağrılarını ekler.

### #15 — Girdi okuyucu Gameplay'de bir kez yazılır, ne zaman okunacağına netcode karar verir
- Tarih: 2026-12-16
- Durum: Kabul edildi
- Bağlam: #14 ile hareket hesabı (`PlayerMovement.Step`) tek yerde yazıldı. Klavye/fareden `MovementInput` üreten koda hem G1'in yerel deneme karakteri hem N1'in ağ kodu ihtiyaç duyuyor; ikisi ayrı yazılırsa tuş atamaları ve zıplama davranışı ayrışır. Tuş atamaları ve kamera Süleyman'ın alanında. Süleyman ve Ulaş birlikte karar verdi.
- Karar: `PlayerInputReader` (MonoBehaviour) `WaterWar.Gameplay` içinde bir kez yazılır (Süleyman, G1). Tek görevi `MovementInput Sample()` metodudur:
  - Basılı tuşları (hareket, koşma, nişan), son `Sample()` çağrısından beri olan tek seferlik basışları (zıplama) ve kameranın yatay açısını (yaw) döndürür.
  - Tek seferlik basışlar `Update`'te yakalanır, bir sonraki `Sample()`'da verilir ve sıfırlanır; tick'ler arasında (33 ms) kısa basışlar kaybolmaz. `Jump`'ın anlamı "son Sample'dan beri basıldı" olur.
  - Yaw kameradan okunur; kamera değişse de (Cinemachine) okuyucu değişmez.
  - Okuyucu karakteri hareket ettirmez, `Step`'i çağırmaz ve ağdan bağımsızdır. `Sample()`'ı ne zaman çağıracağına (her tick bir kez) ve `IsOwner` kontrolüne ağ kodu karar verir. Yerel deneme sahnesinde bu rolü yerel hareket bileşeni üstlenir.
- Alternatifler: Ağ kodunun kendi girdi okuyucusu (N1'deki geçici WASD kodu; tuş atamaları ve zıplama davranışı iki yerde ayrışır, reddedildi); okuyucunun karakteri kendisi hareket ettirmesi (ağ kodu da hareket ettireceği için karakter iki kez hareket eder, prediction bozulur, reddedildi); girdiyi her `Update`'te okuyup tick'e taşımamak (33 ms'den kısa basışlar kaçar, reddedildi).
- Sonuçları: N1, okuyucunun imzasına bağlıdır; imza hazır olunca Ulaş'a gösterilir, sonradan değişecekse ikisi birlikte karar verir. N1'deki geçici `NetPlayerMotor.BuildInput` bu okuyucuyla değiştirilir.

### #14 — Hareket hesabı Gameplay'de bir kez yazılır, netcode onu çağırır
- Tarih: 2026-12-16
- Durum: Kabul edildi
- Bağlam: M1'de N1 (Ulaş, prediction'lı hareket) ile G1 (Süleyman, saf C# hareket hesabı) aynı hareket kodunu iki kez yazma riski taşıyordu. Prediction'da client ile sunucunun aynı girdiden aynı sonucu bulması gerekir; iki ayrı kod bunu zamanla bozar. Süleyman ve Ulaş birlikte karar verdi.
- Karar: Hareket hesabı `WaterWar.Gameplay` içinde saf C# ve deterministik bir fonksiyon olarak bir kez yazılır (G1): önceki durum + girdi + ayarlar + deltaTime → yeni durum. Fonksiyon `Time.deltaTime`, `Input` gibi global durum ve rastgelelik kullanmaz. Girdi: hareket yönü, zıplama, koşma, nişan alma ve kameranın yatay açısı (yaw). Çarpışmayı `CharacterController` çözer; fonksiyon sadece hızı ve hareket durumunu hesaplar. `WaterWar.Networking` (N1) aynı fonksiyonu client'ta prediction için, sunucuda otoriter simülasyon için çağırır.
- Alternatifler: Gameplay ve Networking'de ayrı hareket kodu (kodlar ayrışır, client ile sunucu sürekli farklı sonuç bulup düzeltme yapar; reddedildi); hareketi tamamen Networking'de yazmak (oynanış mantığı Fish-Net'e bağlanır, EditMode'da test edilemez, roadmap'teki M1 mimarisine aykırı; reddedildi).
- Sonuçları: N1, G1'in arayüzüne bağlıdır. G1'de önce girdi/durum tipleri ve fonksiyon imzası yazılıp Ulaş'a gösterilir; arayüz sonradan değişecekse Süleyman ve Ulaş birlikte karar verir. G1 hazır olana kadar N1 geçici bir hareket kullanabilir, sonra G1'in fonksiyonuna geçer. Sunucu girdiyi doğrular (hareket vektörünün uzunluğu en fazla 1) ve "nişan alırken koşulamaz" gibi kuralları client'a bırakmadan fonksiyonun içinde uygular.

### #13 — Sunucu altyapısı
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: Sunucu otoriter mimari (bkz. #1) için maç sunucusunun nerede çalışacağı belirlenmeli. Sunucu bütçesi aylık en fazla 1500 TL; yapay zeka araç ücretleri bu bütçeye dahil değil.
- Karar: Maç sunucusu Unity + Fish-Net ile Linux için headless (grafik arayüzsüz) derlenir. Geliştirme sırasında (M1–M2) sunucu geliştiricinin kendi bilgisayarında çalışır, para harcanmaz. Dış testler başladığında (M3 civarı) bütçe içinde bir Linux VPS kiralanır; firma o zaman seçilir.
- Alternatifler: Ekip üyesinin kendi makinesinde kalıcı sunucu (Ulaş istemedi, reddedildi); hazır oyun sunucusu hizmetleri (bütçe ve şimdilik gereksiz karmaşıklık yüzünden ertelendi).
- Sonuçları: Sunucu adresi ve erişim bilgileri `.env`'de tutulur, repoya girmez. VPS'in 20 oyunculu maçı kaldırıp kaldırmadığı yük testiyle doğrulanmalı. Steam'de yayın kesinleşirse Steam kayıt ücreti ayrıca planlanmalı.

### #12 — Netcode kütüphanesi: Fish-Net (ücretsiz sürüm)
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: Sunucu otoriter bir 3D shooter'da client-side prediction (girdinin sonucunu sunucuyu beklemeden göstermek) ve isabet doğrulaması şart. Ekip bu sistemleri sıfırdan yazacak deneyimde değil. Karar ekip tarafından tech lead'e bırakıldı.
- Karar: Fish-Net'in ücretsiz sürümü. Prediction yerleşik geliyor. Silahlar havada ilerleyen mermi olarak tasarlanır; bu Pro gerektirmez. Pro alınmaz.
- Alternatifler: Netcode for GameObjects (resmi dokümana göre tam prediction ve server rewind yok, reddedildi); Netcode for Entities (prediction ve rewind var ama ECS mimarisi ekip için çok ağır, reddedildi); Mirror (prediction araştırma aşamasında, lag compensation beta, reddedildi); PurrNet (MIT ve ücretsiz ama prediction ayrı eklentide, lag compensation belgelenmemiş, daha genç, reddedildi); Fish-Net Pro (ücretli kod public repoya konamaz, raycast silahımız olmadığı için gereksiz, ertelendi).
- Sonuçları: M1'in ilk işi 1–2 günlük bir spike: iki client, prediction'lı hareket ve sunucuda doğrulanan bir su mermisi. Başarısız olursa bu karar yeniden açılır. Hitscan (anlık isabetli) bir silah eklenirse lag compensation için Pro veya kendi çözümümüz gerekir. Kaynakların bir kısmı üçüncü parti; teknik lider resmi dokümanı okuyarak doğrulamalı.

### #11 — Motor: Unity, dil: C#
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: 3D, PC, sunucu otoriter multiplayer; kodu çoğunlukla yapay zeka ajanları yazacak; 3 kişi paralel çalışacak.
- Karar: Unity, en güncel LTS sürümü. Üç kişi de tam olarak aynı sürümü (ara sürüm numarası dahil) kurar. Dil C#.
- Alternatifler: Godot 4 (sahne dosyaları merge'e daha uygun ve GDScript Ulaş'ın bildiği Python'a yakın; ama ekipte kimse bilmiyor, 3D ve netcode ekosistemi daha zayıf, yapay zekanın Godot 4 kodu daha az güvenilir, reddedildi); motor sadece client + TypeScript/Python ile ayrı sunucu (oyun mantığı ve çarpışmalar iki dilde iki kez yazılacağı için reddedildi); Unreal (C++, ağır, deneyim yok, reddedildi).
- Sonuçları: Sahne ve prefab dosyaları merge çakışması çıkarabilir; önlem: Force Text serileştirme, Unity'nin merge aracı (UnityYAMLMerge), sistemleri ayrı prefab'larda tutmak, bir sahne üzerinde aynı anda tek kişi çalışmak. Ulaş netcode'u onaylayabilmek için C# okumayı öğrenmeli. Unity Personal belirli bir gelir sınırının altında ücretsiz; şartlar yayından önce yeniden kontrol edilmeli.

### #10 — Görsel tarz ve yapay zekayla asset üretim akışı
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: Asset'lerin çoğu yapay zekayla üretilecek; ekipte 3D deneyimi az. Görsel referans LORT.
- Karar: Stilize, rengarenk, low-poly'ye yakın tarz. İnsanı andıran sade figürler, tek karakter modeli, takım rengi materyalle. Akış: stil rehberi → görselden 3D'ye yapay zeka aracı → Blender'da temizlik → otomatik rig ve hazır animasyonlar. Su efektleri motor içinde parçacık ve shader'la yapılır. Her asset'in kaynağı ve lisansı `docs/assets.md`'de kaydedilir. Ses ve müzik ekibin üyeliği olan ses yapay zekasıyla üretilir.
- Alternatifler: Gerçekçi tarz (yapay zeka modellerindeki geometri ve doku kusurları gerçekçi tarzda göze battığı için reddedildi); tam insan karakterler (animasyon ve model yükü yüzünden reddedildi); takım başına ayrı model (gereksiz iş, reddedildi).
- Sonuçları: Akış henüz denenmedi; M1'de bir karakter ve bir silahla süre sınırlı bir deney yapılır. Public repo yüzünden ticari kullanıma ve yeniden dağıtıma izin vermeyen araçların çıktısı kullanılamaz.

### #9 — Üçüncü şahıs kamera
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: Islaklık görselinin oyuncuya görünmesi ve LORT benzeri his isteniyor.
- Karar: Omuz üstü üçüncü şahıs kamera.
- Alternatifler: Birinci şahıs (nişan almak daha kolay ama oyuncu kendi ıslanmasını göremiyor; ekip üçüncü şahsı seçti).
- Sonuçları: Karakter modeli ve animasyonları her an görünür, kalite yükü artar. Mermi silahtan çıkar ama nişan kameradan alınır; aradaki farkı sunucu çözüp doğrular. Duvar arkasını görme avantajı tasarımda ele alınmalı.

### #8 — Özelliklerin milestone'lara bölünmesi
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: Konsept tartışmasında birçok sistem eklendi (hastalık, silah parçaları, su çalma, sıcak/soğuk su, daralan alan). Hepsini ilk prototipte yapmak M1'i aylarca uzatır.
- Karar: M1 sadece çekirdek savaşı içerir: greybox harita, 2 oyuncu, su tabancası, ıslaklık/hastalık/can, taş + depo + doldurma, yeniden doğma, taş kırma. Diğer sistemler M2 ve sonrasına bırakılır. Dağılım GDD'de tutulur.
- Alternatifler: Bütün sistemleri M1'de yapmak (eğlenceli olup olmadığı test edilmeden aylarca iş yapılacağı için reddedildi).
- Sonuçları: M1 sonunda ilerleme sistemi (silah açma) olmadan sadece savaş hissi test edilebilir.

### #7 — Su bir sayı olarak modellenir, sıvı simülasyonu yok
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: Oyunun merkezinde su var; gerçek sıvı simülasyonu çekici ama pahalı.
- Karar: Su depoda ve silah haznesinde bir sayı olarak tutulur. Görüntüsü parçacık ve shader efektleriyle verilir.
- Alternatifler: Gerçek sıvı simülasyonu (işlemci maliyeti çok yüksek, sunucu otoriter mimaride 20 oyuncuya senkronize etmek ekibin kapasitesini aştığı için reddedildi).
- Sonuçları: Su yerde birikmez, akmaz; suyun fiziksel davranışı sadece görseldir.

### #6 — Tek harita, 5 kat dönme simetrisi
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: 5 takımlı haritada hiçbir base'in diğerlerinden avantajlı olmaması gerekiyor.
- Karar: Yayında tek harita olur. Haritanın 1/5'lik bir dilimi tasarlanır ve 72° döndürülerek 5 kez kopyalanır; ortada ortak bir merkez bulunur.
- Alternatifler: Serbest tasarlanmış asimetrik harita (dengelemesi zor olduğu için reddedildi); birden fazla harita (kapsam yüzünden yayın sonrasına bırakıldı).
- Sonuçları: Asset ve denge işi tek dilim üzerinde yapılır. Harita görsel olarak tekrarlı görünebilir; dilimlere takım rengine göre farklılık verilebilir.

### #5 — İlerleme sadece silah parçalarıyla; mağaza, para ve yükseltme yok
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: Maç içinde güçlenme hissi istendi.
- Karar: Haritada ortak silah parçaları bulunur; parçalar base'deki silah rafına yerleştirilerek takım için yeni silah açılır. Kullanılan parça haritada rastgele bir yerde yeniden doğar. Ölen oyuncu parçalarını ve temel silahlar hariç bütün silahlarını düşürür; düşen silah herkes tarafından alınabilir, yerden alınan silah tekrar düşmez.
- Alternatifler: Bedwars tarzı kaynak parasıyla çalışan mağaza; silah yükseltme seviyeleri (basınç, hazne, pompa). İkisi de ekip tarafından reddedildi; ilerleme yeni silah açmakla sınırlı tutuldu.
- Sonuçları: Para ve ekonomi sistemi yazılmaz. Parça doğma noktaları ve düşen silahlar sunucuda takip edilir.

### #4 — Can, ıslaklık ve hastalık sistemi
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: Su temalı bir oyunda suyun doğrudan can azaltması temaya uymuyor.
- Karar: Su ıslaklık barını doldurur; eşik geçilince hastalık başlar ve canı zamanla azaltır. Bir süre ıslanmayan oyuncunun hastalığı geçer. Islaklık barı ve ıslak karakter görünür olur. Tüm değerler ayar dosyasında tutulur.
- Alternatifler: Suyun canı doğrudan azaltması (ekibin tasarımıyla uyuşmadığı için reddedildi).
- Sonuçları: Hasar dolaylı olduğu için oyuncunun vurduğunu hissetmesi zorlaşabilir; güçlü görsel ve ses geri bildirimi şart. Öldürme süresi playtest'te ayarlanacak.

### #3 — Maç yapısı ve modlar
- Tarih: 2026-12-15
- Durum: Kabul edildi
- Bağlam: Oyuncu sayısı ve multiplayer modeli belirlenmemişti (bkz. #1). 20 oyunculu maçlar yeni bir oyunda eşleştirme sırasının dolmaması riskini taşıyor.
- Karar: Her maçta 5 takım olur; Solo (5 oyuncu), İkili (10) ve Dörtlü (20) modlar vardır. Geliştirme ve ilk yayın sadece Solo modla yapılır, kod takım büyüklüğünü değişken olarak destekler. Her takımın taşı ve deposu olur; taş sağlamken bekleme süresi sonunda yeniden doğulur, taş kırılınca doğulmaz. Son kalan takım kazanır. 25. dakikada uyarı verilir, taşların su üretimi azalır, 30. dakikada bütün taşlar kırılır ve alan daralır.
- Alternatifler: Sadece 20 oyunculu maç (eşleştirme sırasının dolmaması ve 3 kişiyle test edilememesi yüzünden reddedildi); üç modu birden yayında açmak (az oyuncuyu üç sıraya böleceği için ertelendi).
- Sonuçları: Sunucu en fazla 20 oyuncuyu kaldıracak şekilde tasarlanır ama ilk hedef 5 oyuncudur. Maç süresi 30 dakikayla sınırlıdır.

### #2 — Geliştirme yöntemi: vibe coding, netcode için insan onayı
- Tarih: 2026-12-14
- Durum: Kabul edildi
- Bağlam: Ekibin oyun geliştirme deneyimi az; hızlı ilerlemek için kodun büyük kısmını yapay zeka ajanları yazacak. Ama multiplayer oyunda netcode ve sunucu hataları zor tespit edilir ve güvenlik açığı yaratır.
- Karar: Kod Claude Code alt ajanlarıyla yazılır. Netcode ve sunucu kodu teknik lider okuyup onaylamadan merge edilmez. Commit, push ve merge işlemlerini ekip yapar.
- Alternatifler: Tamamen elle yazmak (deneyim ve zaman yetersiz olduğu için reddedildi); tamamen yapay zekaya bırakmak (netcode ve güvenlik riski yüzünden reddedildi).
- Sonuçları: Netcode işleri teknik liderin onayına bağlı olduğu için bu kısımda darboğaz oluşabilir. Ekipten en az bir kişinin kodu gerçekten okuması gerekir.

### #1 — Oyun multiplayer olacak
- Tarih: 2026-12-14
- Durum: Kabul edildi
- Bağlam: Oyunu yayınlayıp sunucuda online çalıştırma hedefi.
- Karar: Oyun multiplayer olacak; oyuncu sayısı ve multiplayer modeli konseptle birlikte belirlenecek.
- Alternatifler: Tek oyunculu oyun (ekibin hedefiyle uyuşmadığı için reddedildi).
- Sonuçları: Netcode, sunucu maliyeti, hile önleme ve eşleştirme işin kapsamına giriyor. Sunucu otoriter mimari zorunlu.
