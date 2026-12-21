# Oyun Tasarım Dokümanı (GDD)

## Tek cümlede oyun
Su tabancası, su balonu gibi su tabanlı silahlarla insanların hayatta kalmaya çalıştığı bir oyun

## Tür ve platform
- Tür: Takım tabanlı PvP hayatta kalma / arena shooter (son kalan takım kazanır)
- 2D / 3D: 3D
- Platform: PC
- Kamera: Üçüncü şahıs, omuz üstü
- Oyuncu sayısı / multiplayer modeli: Her maçta 5 takım. Oyuncu maçtan önce modu seçer:
  - Solo: 5 takım × 1 oyuncu = 5 oyuncu
  - İkili: 5 takım × 2 oyuncu = 10 oyuncu
  - Dörtlü: 5 takım × 4 oyuncu = 20 oyuncu
- Takımlar renklerle ayrılır.
- Geliştirme ve ilk yayın sadece Solo modla yapılır. İkili ve Dörtlü, oyuncu sayısı yetince açılır. Kod takım büyüklüğünü baştan değişken olarak destekler.

## Hareket ve kamera
- **Hareketler:** Yürüme, koşma (Shift basılı tutulunca) ve zıplama.
- **Zıplama:** Her zıplama için tuşa yeniden basılır; basılı tutmak tekrar zıplatmaz. Sadece yerdeyken zıplanır.
- **Koşma yönü:** Koşma her yöne (yan ve geri de) geçerlidir. Playtest'e göre değişebilir.
- **Havada kontrol:** Havada yön değiştirme şimdilik tam serbesttir (ayar dosyasında 0–1 arası bir oran). Playtest'e göre azaltılabilir.
- **His:** Hız anında tam değerine çıkar, ivme yoktur. İvme yine de ayar dosyasında bir değer olarak durur; playtest'e göre yumuşatılabilir.
- **Karakterin yönü:** Karakter her zaman kameranın baktığı yöne döner; yan ve geri yürürken de nişan yönüne bakar.
- **Kamera:** Omuz üstü üçüncü şahıs (Cinemachine).
- **Nişan alma (sağ tık basılı):** Kamera biraz yakınlaşır. Nişan alırken koşulamaz, yürüme yavaşlar; yavaşlama çarpanı ayar dosyasında durur. Sniper dürbünü bundan ayrı, silahla birlikte (M2+) tasarlanır.
- **Stamina:** M1'de yok, koşma sınırsızdır. Sonra eklenecek (bkz. Açık sorular).
- Bütün hız, zıplama ve kamera değerleri ayar dosyasında durur.

## Maç yapısı
- Süre: en az ~15, en fazla 30 dakika.
- Her takımın base'inde bir **taş** ve bir **depo** vardır. Taş, depoya sürekli su doldurur.
- **Kazanma koşulu:** Hayatta kalan son takım kazanır.
- **Yeniden doğma:** Taşı sağlam olan takımın oyuncusu, bekleme süresi bitince kendi base'inde yeniden doğar. Taşı kırılan takım yeniden doğamaz. Yeniden doğan oyuncunun canı tam, ıslaklığı sıfırdır.
- **Bekleme süresi** (başlangıç değeri, ayar dosyasından değiştirilir): `5 sn + her 5 dakikada +3 sn`, en fazla 20 sn.
- **Taş kırılınca:** Depoya su eklenmez; depoda kalan suyla idare edilir, sonra haritadan su toplanır.
  - Haritadaki herkes taş kırılma sesini duyar (2D ses, mesafeden bağımsız) ve aynı anda ekranda "[Takım] takımının taşı kırıldı" uyarısı görür. Ayrı bir uyarı sesi yoktur.
- **Maç sonu:**
  - 25. dakikada "Taşın kırılmasına son 5 dakika" uyarısı verilir.
  - Sonraki 5 dakikada bütün taşların su üretimi yavaş yavaş azalır.
  - 30. dakikada bütün taşlar kırılır; artık kimse yeniden doğamaz.
  - Maçın uzamasını önlemek için bu aşamada oyun alanı merkeze doğru daralır.

## Can, ıslaklık ve hastalık
- Oyuncunun bir **canı** (100) ve görünür bir **ıslaklık barı** (0–100) vardır.
- Rakibin her isabeti hem **canı azaltır** hem **ıslaklık barını doldurur**. Ne kadar can götürdüğü ve ne kadar ıslattığı silaha özel ayardır (su tabancası: 2 can, 4 ıslaklık). Islak karakterde görsel geri bildirim olur (damlalar vb.).
- Islaklık eşikleri geçtikçe **hastalık** başlar ve ağırlaşır; hastalık canı zamanla azaltır (DoT, zamanla hasar). Hastalık tek başına öldürmez: her evrenin canı indirebileceği bir alt sınırı vardır. Öldürmek için rakibin vurmaya devam etmesi gerekir.
- **Evreler (M1, başlangıç değerleri):**

  | Evre | Islaklık | Can kaybı | Can en fazla şuna düşer | Kurumaya başlama |
  |---|---|---|---|---|
  | Sağlıklı | 0–29 | yok | – | 3 sn |
  | Nezle | 30–59 | saniyede 1 | 50 | 5 sn |
  | Grip | 60–84 | saniyede 1 | 30 | 7 sn |
  | Zatürre | 85–100 | saniyede 2 | 10 | 10 sn |

- **Kuruma:** Oyuncu evresinin süresi kadar ıslanmazsa ıslaklık boşalmaya başlar; ıslaklık düştükçe evre de hafifler. Ağır evreden iyileşmek bu yüzden daha uzun sürer.
- **Can dolması:** Sadece sağlıklıyken ve bir süre (4 sn) vurulmayınca can yavaşça dolar (saniyede 5).
- Evre sayısı, isimleri, eşikler, süreler ve hasar değerleri ayar dosyasında durur; playtest'te değiştirilir.

## Taş ve depo
- Taşa suyla hasar verilir; taşın bir canı vardır (M1 başlangıç değeri: 600; su tabancası isabeti 2). Kendi takımının suyu kendi taşına hasar vermez. Taş kendini iyileştirmez.
- Taş, kırılmadıkça depoya sürekli su ekler (M1: saniyede 100 birim). Depo 6000 birim tutar (5 tam tüp) ve maç başında doludur.
- Değerler ayar dosyasında durur; deneme sahnesinde ve playtest'te ayarlanır (#25).
- **Görünüm:**
  - **Taş:** Takım renginde parlayan büyük bir kristal kaya (~2 m), üstünde ya da kaidesinde takım sembolü. Canı azaldıkça belirgin aşamalarla çatlar (%75, %50, %25); 0 olunca parçalanır. Parçalanma, herkesin duyduğu kırılma sesi ve HUD uyarısıyla aynı anda olur.
  - **Depo:** Yarı saydam bir tank (~1,5 m); içindeki su seviyesi dışarıdan görünür. Doldururken su akışı efekti ve sesi olur.

## Su
- Su bir sayıdır (depoda X birim, oyuncunun sırtındaki tüpte Y birim); gerçek sıvı simülasyonu yoktur, görüntü efektlerle verilir.
- **Tüp:** Oyuncunun suyu sırtındaki tüpte durur; tüp bir hortumla silaha bağlıdır (#22). Tabancanın üstündeki mavi hazne süstür, su tutmaz.
- **Doldurma:** Depoya yakınken (M1: 2 m) etkileşim tuşu **E** basılı tutulunca sırttaki tüpe su dolar; depoda ne kadar varsa o kadar alınır. Su sadece tüpe eklenir.
- **Su çalma:** Aynı mekanik rakip takımın deposunda da çalışır.
- Haritada base'ler dışında da su kaynakları bulunur.
- **Sıcak ve soğuk su** (açık soru, değişebilir):
  - Sadece haritanın ortasındaki özel taşlardan alınır, ortadaki depolarda birikir ve silaha doldurulur.
  - Soğuk su: vurulan oyuncuyu yavaşlatır, ıslaklık barını daha hızlı doldurur.
  - Sıcak su: taşa ekstra hasar verir.

## Silahlar
- İlk yayındaki silahlar (4):
  - Su tabancası (temel)
  - Su balonu (temel, el bombası gibi atılır)
  - Pompalı su tüfeği (yakın mesafe, açılır)
  - Uzun menzilli tazyikli tabanca / sniper (açılır)
- Her oyuncu maça temel silahlarla başlar.
- **Su tabancası (M1):**
  - **Ateş:** Sol tık basılı tutulduğu sürece sürekli fışkırır; sırttaki tüp boşalınca durur. Şarjör değiştirme (reload) yoktur.
  - **Mermi:** Su damlası uçar ve yerçekimiyle düşer; uzağa ateş ederken yukarı nişan almak gerekir (yay çizer). Yerçekimi, mermi hızı ve menzil silaha özel ayardır; diğer silahlar farklı değerler kullanır.
  - **İsabet hassasiyeti:** Kalçadan ateşte biraz saçılma olur; nişan alırken (sağ tık) saçılma olmaz.
  - **Tüp (hazne):** Sadece depodan dolar (bkz. Su); kendiliğinden dolmaz. Boş tüp yaklaşık 3 saniyede dolar. Maç başında boştur. Ölünce su kaybolmaz; yeniden doğan oyuncunun tüpünde ölmeden önceki kadar su olur.
  - **Koşarken ateş:** Koşarken ateş edilebilir; ateş etmek koşmayı durdurmaz. Nişan almak koşmayı iptal eder (bkz. Hareket ve kamera).
  - **Görünüş:** Her atış ayrı bir mermidir; mermilerin izleri birbirine değecek kadar uzundur, basılı tutunca kesintisiz bir su hattı görünür. Görülen su ile sunucunun hesapladığı isabet aynı yoldan geçer.
  - **Değerler:** Tüp büyüklüğü, doldurma hızı, atış hızı, atış başına su, saçılma ve yerçekimi ayar dosyasında durur. Başlangıç değerleri deneme sahnesinde oynanarak bulunur, M1 playtest'inde kesinleşir.
- **Takım arkadaşına ateş:** Takım arkadaşına ateş edilebilir ama hiç etkilenmez; mermi içinden geçer. Ateş eden kendini vuramaz.
- **Silah yükseltmesi, mağaza ve para birimi yoktur.** İlerleme sadece yeni silah açarak olur; eski silahlar da seçenek olarak kalır.
- **Silah rafı:** Base'de açılmış silahlar görünür; açılmamış silahlar saydam önizleme olarak durur.
- **Silah açma:**
  - Haritanın farklı yerlerinde silah parçaları bulunur (hazne, kabza, doldurma kapağı vb.).
  - Parçalar ortaktır; hangi takım önce alırsa onundur.
  - Toplanan parça base'deki önizlemeye yerleştirilir; bütün parçaları tamamlanan silah açılır.
  - Kullanılan parçanın aynısı haritada rastgele bir yerde yeniden doğar.
- Açılmış bir silahı takımdaki herkes istediği kadar alabilir. Envanterde her silahtan en fazla 1 tane bulunur.
- **Ölünce:**
  - Oyuncu üzerindeki bütün parçaları ve temel silahlar hariç bütün silahlarını düşürür.
  - Düşen silahı herkes (rakip takım dahil) alıp kendisi ölene kadar kullanabilir.
  - Yerden alınmış bir silah, onu alan oyuncu ölünce tekrar düşmez.

## Harita
- Tek harita, 5 base.
- 5 kat dönme simetrisi: haritanın 1/5'lik bir dilimi tasarlanır, 72° döndürülerek 5 kez kopyalanır. Hiçbir base avantajlı olmaz.
- Ortada ortak bir merkez vardır; daha değerli kaynaklar (silah parçaları, sıcak/soğuk su) ortaya yakındır.
- İnşa yoktur.

## Çekirdek döngü
- **30 saniyede bir:** Rakiple çatış (ıslat, hastalandır), suyun bitince bir depodan doldur (kendi veya rakibin), parça topla.
- **Birkaç dakikada bir:** Parçaları base'e getirip yeni silah aç; ortaya gidip sıcak/soğuk su al; rakip taşa baskın yap ya da kendi taşını savun.
- **Bir maçta:** Silahlanarak güçlen, rakip taşları kır, 25. dakikadan sonra son kalan takım olmak için hayatta kal.

## Referans oyunlar
- **Bedwars:** Taş kırılınca yeniden doğamama ve ortadaki değerli kaynaklar alınıyor. Mağaza, kaynak parası ve blok inşası alınmıyor.
- **LORT:** Görsel referans: renkli, stilize tarzı ve üçüncü şahıs kamerası alınıyor. Oynanışı (PvE co-op roguelite) alınmıyor.

## Art ve ses yönü
- **Tarz:** Stilize, rengarenk, low-poly'ye yakın; düz veya basit dokulu, yumuşak hatlı, abartılı oranlar.
- **Karakterler:** İnsanı andıran, eksik parçası olmayan sade figürler. Tek karakter modeli; takım rengi materyal/renk değişimiyle verilir.
- **Silahlar:** Silah, onu tutan oyuncunun takım rengini alır; silah el değiştirince (ör. düşen silahı rakip alınca) rengi de değişir.
- **Su:** Parlak, yarı saydam camgöbeği. Hiçbir takım rengi suyla karışacak tonda seçilmez.
- **Takım renkleri:** Beyaz, Pembe, Yeşil, Kırmızı, Sarı. Renk körlüğü için her takımın renginin yanında bir sembolü de olur.
- **Üretim:** Asset'lerin çoğu yapay zeka araçlarıyla üretilir ve Blender'da temizlenir. Akış, promptlar ve lisans kaydı: `docs/assets.md`.
- **Ses ve müzik:** Ekibin üyeliği olan ses üreten yapay zeka aracıyla üretilir; beğenilmezse değiştirilebilir.

## Milestone'lara göre özellikler
- **M1 — Prototip** (soru: su silahlarıyla oyuncularla savaşmak ve taş kırmak iyi hissettiriyor mu?):
  - Greybox harita
  - 2 oyuncu
  - Su tabancası
  - Islaklık/hastalık/can
  - Taş + depo + su doldurma
  - Yeniden doğma
  - Taş kırma
- **M2 ve sonrası:**
  - Silah parçaları ve silah rafı
  - Diğer silahlar
  - Silah düşürme
  - Su çalma
  - Sıcak/soğuk su
  - Maç sonu ve daralan alan
  - 5 takımlı tam harita
  - İkili/Dörtlü modlar (yayından sonra)

## Kapsam dışı
- Gerçek sıvı simülasyonu
- Blok inşası / yıkılabilir yapılar
- Mağaza, para birimi, silah yükseltmesi
- Yayında birden fazla harita
- İlk yayında İkili ve Dörtlü modlar

## Açık sorular
- Zırh veya soğuğa karşı koruma (ıslaklığı ya da hastalığı azaltan): M1 playtest'inden sonra ekipçe konuşulacak. Değerler buna izin verecek şekilde silah ve oyuncu ayarlarında durur; M1'de zırh yoktur.
- Sıcak/soğuk su sistemi kesin değil.
- Yapay zekayla 3D üretim akışı M1'de denendi (A1, sonuçlar `docs/assets.md`); hangi yöntemle devam edileceği ekip kararı bekliyor.
- Kırmızı ile pembenin ve beyaz takımın uzaktan ayırt edilebildiği playtest'te kontrol edilecek.
- Haritada base dışı su kaynaklarının yeri ve miktarı.
- Koşma için stamina sistemi M1'den sonra eklenecek; ne zaman ve nasıl çalışacağı M1 playtest'inden sonra netleşecek.
