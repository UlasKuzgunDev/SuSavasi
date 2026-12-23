# Asset Rehberi

Görsel tarz ve kararlar için bkz. `gdd.md` (Art ve ses yönü) ve `decisions.md` #10.

## Akış
1. **Stil rehberi:** Görsel üreten yapay zekayla tek sayfalık rehber üret. Sonraki her üretimde bu sayfayı referans görsel olarak ver.
2. **Konsept görseli:** Asset'in tek, sade, düz arka planlı görselini üret.
3. **Görselden 3D'ye:** Görseli 3D üreten araçlara ver. Aynı görseli 2–3 araçta deneyip karşılaştır.
4. **Blender'da temizlik:** Poligonu düşür (Decimate), ölçeği ve pivot noktasını düzelt, dokuyu sadeleştir, gereksiz parçaları sil.
5. **Rig ve animasyon** (sadece karakter): Otomatik rig ve hazır insan animasyonları.
6. **Motora aktarma:** Aşağıdaki "Motora aktarma kuralları"na göre.

A1'de bu akışın yanında iki yol daha denendi: modeli Blender Python script'iyle kodla üretmek ve ChatGPT'de GPT Astra ile doğrudan 3D model üretmek. Sonuçlar "A1 sonuçları" bölümünde. Hangi yolla devam edileceği ekip kararı bekliyor.

## Motora aktarma kuralları
- **Format:** Unity'ye sadece FBX girer. `.blend` ve diğer kaynak dosyalar `Game/Assets` içine konmaz (Unity `.blend`'i içe aktarmak için Blender ister; CI'da Blender yok). Kaynaklar ve onları FBX'e çeviren Blender script'leri repo kökündeki `ArtSource/` klasöründe durur (bkz. `ArtSource/README.md`).
- **Klasörler:** `Game/Assets/_Project/Art/Characters/<Ad>/`, `Art/Weapons/<Ad>/`, materyaller `Art/Materials/`, takım materyalleri `Art/Materials/Team/`.
- **Ölçek ve yön:** 1 birim = 1 m. Unity'de ileri +Z, yukarı +Y; kök objede rotation 0, scale 1. Blender'da model -Y'ye bakar ve FBX `axis_forward='-Z'`, `axis_up='Y'`, `bake_space_transform=True` ile dışa aktarılır.
- **Pivot:** Karakterde ayakların arasında, yerde. Silahta elin tuttuğu yerde (kabzanın üstü). Silahta namlunun ucunda `Muzzle` adlı boş obje bulunur; namlu efekti buradan çıkar (merminin çıkış noktası için bkz. Mermi çıkış noktası).
- **Materyaller:** Doku yerine düz renkli materyaller. Materyal slotunun adı `Art/Materials/` altındaki materyalin adıyla aynı olur; `Art/Editor/ModelMaterialPostprocessor.cs` içe aktarmada eşleştirir. Eksik materyalleri Unity'de **Tools → Art → Create Materials** oluşturur.
- **Takım rengi:** Adı `M_TeamColor` olan her slot (karakter ve silah) oyunda takım materyaliyle (`Art/Materials/Team/`) değiştirilir.
- **Karakter rig'i:** `Art/Characters/` altındaki modeller içe aktarılırken `Art/Editor/CharacterImportPostprocessor.cs` ile Humanoid ayarlanır; `Idle`, `Run` ve `Aim` klipleri döngüye alınır. Klip ayarları Inspector'dan değil bu script'ten değiştirilir.
- **Silah tutma:** Karakterde sağ elin altında `WeaponSocket` kemiği vardır (`Armature/Hips/Spine/Chest/RightShoulder/RightUpperArm/RightLowerArm/RightHand/WeaponSocket`). Silah bunun çocuğu yapılır, yerel konum ve dönüş sıfırlanır; namlu karakterin önüne bakar. Idle ve Run'da sağ el silahı göğüs hizasında önde tutar; `Aim` (sadece üst gövde, Avatar Mask ile oynatılır) silahı omuz/göz hizasına kaldırır.
- **Mermi çıkış noktası:** Sunucu animasyon oynatmadığı için mermi socket'ten değil, ayar dosyasındaki sabit değerden çıkar (karakter köküne göre, Unity ekseni: x sağ, y yukarı, z ileri, metre). Normal duruş (Idle/Run): (0,18, 0,97, 0,56). Nişan (Aim): (0,14, 1,11, 0,64). Mermi karakterin ileri yönünde atılır. Animasyon değişirse bu değerler yeniden ölçülür.
- **FBX'i sadece model değişince commit'le:** Her export, model aynı olsa da farklı byte'lar üretir; gereksiz commit LFS kotasını yer.

## A1 sonuçları
M1, 2026-12-16. Hedef: su tabancası ve karakteri modelden Unity'ye kadar getirmek.

| Asset | Yöntem | Sonuç | Not |
|---|---|---|---|
| Su tabancası (ilk sürüm) | Blender Python script'i (Claude ajanı yazdı) | 524 tris; çalıştı, kaldırıldı | Basit ve kutu gibi. Üç denemede çıktı. İlk export Unity'de ters yöne bakıyordu (eksen hatası), sonradan düzeltildi. |
| Su tabancası (şu anki) | ChatGPT, GPT Astra → `.glb` → dönüştürme script'i (`convert_water_pistol.py`) | 1206 tris; kullanılıyor | Görsel olarak script'le yapılandan açıkça daha iyi. Gövde, tank ve kapak ayrı ve doğru adlı geldi, ölçek tutuyordu. Kabza gövdeyle tek parça. |
| Su tabancası (HQ deneyi) | GPT Astra → `SplashRush.glb` → `ArtSource/LookDev/WaterPistolHQ/convert_water_pistol_hq.py` | 9252 tris, 11 materyal, 3 doku (1024², BaseColor/Normal/MetallicSmoothness, ortak atlas); deney, oyunda kullanılmıyor | Gövde, takım rengi, kabza, tetik, tank, kapak ayrı parça. Dokulu; "doku yerine düz renk" kuralına aykırı. |
| Karakter | Blender Python script'i | 3332 tris, 1,8 m; kullanılıyor | Stil rehberindeki manken figürüne uyuyor. Eller ve omuzlar basit. |
| Karakter rig'i ve animasyon | Blender Python script'i: 21 kemik, script'le ağırlık, Idle (2 sn), Run (0,67 sn) ve Aim (1 sn, sadece üst gövde; sonradan eklendi) | Unity'de Humanoid olarak tanındı | Unity'nin Humanoid eşlemesi kemik yüksekliklerine çok hassas; doğru değerler deneme yanılmayla bulundu. En geniş adımda kalça ile uyluk hafifçe iç içe giriyor. |

Öğrenilenler:
- Kodla üretim basit, geometrik objelerde hızlı ve tekrarlanabilir; ölçek, pivot ve üçgen sayısı baştan doğru çıkıyor. Organik ve detaylı şekillerde görünüşü zayıf kalıyor.
- GPT Astra (ChatGPT) daha iyi görünen bir model verdi. Projeye uydurmak için yine bir dönüştürme script'i gerekti (pivot, `Muzzle`, yön, materyal adları).
- Görselden 3D'ye araçlar (asıl planlanan akış) A1'de denenmedi; ekipte bu araçların aboneliği yok.
- Eksen yönü en kolay atlanan hata: her yeni asset'te Unity'de `Muzzle`/yön kontrolü yapılmalı.
- Unity'deki elle yapılan işler (materyal oluşturma ve bağlama, Humanoid ayarı) Editor script'leriyle otomatiğe bağlandı.

Açık konular:
- **Yöntem kararı (ekip):** Asset'ler kodla mı, GPT Astra ile mi, ikisinin karışımıyla mı (ör. silah ve objeler Astra, karakter rig'i script) üretilecek? Karar `decisions.md`'ye yazılır; #10'u etkiler.
- **Silah parçaları (M2):** GDD'deki parça sistemi kabzayı ayrı parça olarak sayıyor; Astra tabancasında kabza gövdeyle tek parça. M2'de ayrılması gerekebilir.
- **Tam animasyon seti:** GDD'deki hareketler (yürüme, geri/yan yürüme, zıplama, nişan alma) için animasyonlar M1 görevlerinde yok; kimin yapacağı belirlenmeli.
- **CI testi önerisi:** Karakterin Humanoid kaldığını ve Idle/Run/Aim kliplerinin varlığını kontrol eden bir EditMode testi, kemik yükseklikleri bozulursa bunu yakalar. `Tests/EditMode` Süleyman'ın alanında; birlikte karar verilmeli.

## Look-dev deneyi: HQ tabanca
Deney, oyunun asset'i değil. Model `Art/LookDev/WaterPistolHQ/` altında durur (`WaterPistol.fbx`'in yerine geçmedi). Unity'de `Tools/Art/Create HQ Pistol (LookDev)` URP Lit materyallerini (`M_HQ_*`), takım varyantlarını (`M_HQ_TeamColor_Pink/Green/Yellow`) ve prefab'ı üretir; `Tools/Art/Place HQ Pistol In Stylized Scene` sahnedeki `HQ Pistol Slot`'a koyar.

Oyuna almak için gerekenler:
- **Takım kararı:** Model dokulu, mevcut kural düz renk. Ekip dokulu asset'e karar vermeli (`decisions.md`).
- **`MuzzleOffset` / `AimMuzzleOffset` yeniden ölçülmeli:** HQ tabancada `Muzzle`, pivota (kabza üstü) göre (0, 0,0081, 0,2632) (sağ, yukarı, ileri). Mevcut tabancayla aynı pivot kuralı, ama namlu 0,26 m ileride ve ucu hafif yukarıda; ayar dosyasındaki değerler farklı bir tabanca için hesaplanmıştı.
- **Hortum kapak çapası:** Son çapa `WeaponSocket`'e göre (0, 0,167, 0,043) idi (eski tabanca kapağı). HQ kapağın üstü (0, 0,1076, 0,0355); `WaterHose` `Anchor Specs` #6 ve #7 buna göre güncellenmeli (#6, kapağın ~4 cm üstü ve geri).
- Tank şeffaf (`M_HQ_Lagoon`, alfa 0,63); sunucu derlemesine girmemeli (zaten sadece client).

### Önerilen asset bütçesi (deneme, ekip onayı bekliyor)

| Tür | Üçgen | Materyal | LOD |
|---|---|---|---|
| Karakter | 15–30k | 1–2 | Evet |
| Ana silah | 8–15k | 1–2 | Evet |
| Büyük obje (taş, depo, bina) | 5–15k | 1–3 | Evet |
| Küçük obje (kaya, sandık, çit) | 0,5–3k | 1 | Gerekirse |

HQ tabancada 11 materyal tek doku atlasını paylaşıyor; oyuna alınırsa 1–2 materyale birleştirilir. LOD'lar oyuna alınırken Blender script'iyle üretilir.

## Su efektleri (A2)
Efekt prefab'ları `Art/Effects/Prefabs/` altındadır ve Unity'de `Tools/Art/Create Water FX` menüsüyle oluşturulur. Menü eksik olanı oluşturur, var olanı ezmez; bir prefab'ı baştan üretmek için önce onu silin. Parçacık materyali `Art/Effects/Materials/M_WaterParticle` (Shader Graph: `Art/Effects/Shaders/SG_WaterParticle`); menü onu bulamazsa ya da shader'ı hatalıysa yedek materyalle devam eder ve konsola uyarı yazar. Deneme sahnesi `Scenes/ArtWaterFx` (`Tools/Art/Create Water FX Test Scene`); build listesine eklenmez, içindeki önizleme bileşeni sadece editörde derlenir.

Kullanım (1 birim = 1 m):

| Prefab | Ne zaman | Nasıl | Kim yok eder |
|---|---|---|---|
| `FX_WaterMuzzle` | Atışta | `Instantiate(prefab, muzzle.position, muzzle.rotation)`; yerel +Z yönüne püskürür. Silahla gitmesi için `Muzzle`'ın çocuğu yapılabilir. | Kendisi |
| `FX_WaterProjectile` | Mermi uçarken | Mermi objesinin çocuğu olarak konur; hareketi mermi yapar. Ağlı mermi prefab'ının içine konabilir (bizim script'imiz yok). Çarpınca ani kesilmesin: efekti mermiden ayır (`SetParent(null)`), içindeki her `ParticleSystem` için `Stop(false, ParticleSystemStopBehavior.StopEmitting)`, sonra `Destroy(go, 0.6f)`. Mermi yok edilirken efekt hâlâ çocuğuysa damlalar ve iz anında kaybolur. Örnek: `WaterFxPreview.EndShot`. | Sahibi |
| `FX_WaterSplash` | İsabette | `Instantiate(prefab, hit.point, Quaternion.LookRotation(hit.normal))`; yerel +Z yüzey normalidir. | Kendisi |
| `FX_WetDrips` | Islak oyuncu | Karakterin köküne `localPosition = 0` ile çocuk olarak konur; `GetComponent<WetnessDrips>().SetWetness(0..1)`. Değer değişmezse bir şey yapmaz, her kare çağrılabilir. Damla sayısı ıslaklığın karesiyle artar. | Karakterle birlikte |

Kurallar:
- `FX_WetDrips` bizim `WetnessDrips` bileşenini (`WaterWar.Client`) içerir; karar #16 gereği ağ prefab'ına (NetworkObject) konmaz, sadece client'ta çalışma zamanında eklenir. Diğer üç prefab yalnızca Unity'nin kendi bileşenlerini içerir.
- Efektler görüntüdür; isabet, ıslaklık ve su miktarına sunucu karar verir. Client efekti sunucudan gelen olaya göre oynatır.
- Parçacık sayıları ve renkler başlangıç değeridir; oyun içinde denenip ayarlanır.
- Basılı tutunca kesintisiz akış: ardışık mermilerin izleri birbirine değmelidir. Koşul `FX_WaterProjectile` iz süresi (TrailRenderer Time) × saniyedeki atış sayısı > 1; mermi hızından bağımsızdır. Şu an 0,2 sn × 8 atış = 1,6. G2'de atış hızı değişirse iz süresi de güncellenir.

## HUD (A3)
HUD prefab'ı `Art/UI/HUD.prefab`, Unity'de `Tools/Art/Create HUD` menüsüyle oluşturulur (var olanı ezmez). Deneme sahnesi `Scenes/ArtHud` (`Tools/Art/Create HUD Test Scene`); içindeki `HudPreview` sahte değerleri oynatır, sadece editörde derlenir, sahne build listesine eklenmez. Deneme tuşları: 1 tek taş uyarısı, 2 beş uyarı birden, 3 sıradaki hastalık evresi (animasyonu durdurur), 4 animasyonu aç/kapat. Evreler `HealthSettings.Default` değerlerinden hesaplanır. Yazılar şimdilik Unity'nin eski `Text` bileşeniyle; kendi fontumuz seçilince TextMeshPro'ya geçilir (tek yer: `HudCreator.CreateText`).

Yerleşim (Süleyman onayladı): sol altta can barı ve üstünde ıslaklık barı (her hastalık evresi için bir eşik çizgisiyle; hastayken barın üstünde evre adı), sağ altta su barı ve "12 / 30", ortada nişangâh, ortada gizli yeniden doğma katmanı.

Kullanım (`WaterWar.Client.Hud.PlayerHud`):

| Metot | Ne zaman |
|---|---|
| `SetHealth(float current, float max)` | Can değişince |
| `SetWetness(float 0..1)` | Islaklık değişince |
| `SetStageThresholds(IReadOnlyList<float> 0..1)` | Bir kez, ayar dosyasındaki hasta evrelerin başlangıç ıslaklıklarıyla (`MinWetness / MaxWetness`, sağlıklı evre hariç) |
| `SetSicknessStage(int evre, string ad)` | Evre değişince (0 = sağlıklı); barın rengi ve evre adı değişir. Evreye HUD değil çağıran karar verir (`HealthMath.StageIndex` / `StageName`) |
| `SetWater(int current, int max)` | Hazne değişince (su tam sayı, karar #18) |
| `ShowRespawnCountdown(float saniye)` / `ShowCannotRespawn()` / `HideRespawn()` | Ölünce, beklerken, doğunca; taş kırıksa "Yeniden doğamazsın" |
| `ShowStoneBroken(string takımAdı, Color takımRengi)` | Bir takımın taşı kırılınca (her client'ta); ekranın ortasının biraz üstünde "<Takım> takımının taşı yok edildi" yazar |

Kurallar:
- HUD sadece client'tadır (`WaterWar.Client`, karar #16): her client'ta yerel oyuncu için bir kez oluşturulur, ağ prefab'ının (NetworkObject) içine konmaz. Yerel oyuncu `LocalPlayer` üzerinden bulunur; `FindWithTag` kullanılmaz.
- HUD değer göstermekten başka bir şey yapmaz; değerlere sunucu karar verir. Prefab boş başlar (barlar 0, yazılar "0 / 0"); oyuncu doğunca bütün değerler bir kez gönderilir, sonra değiştikçe.
- Hatalı değerler (NaN, negatif, sonsuz, max ≤ 0) hata vermez, güvenli değere kırpılır.
- Renkler ve boyutlar başlangıç değeridir; prefab'da Inspector'dan ayarlanır.
- Hastalık evresi: sağlıklıyken açık mavi bar, yazı yok; Nezle sarı-yeşil, Grip turuncu, Zatürre kırmızı. Ad ıslaklık barının hemen üstünde, aynı renkte ve koyu dış çizgili yazılır (renk körü oyuncu adı okur). Evre ağırlaşınca ad 0,25 sn büyüyüp küçülür; hafifleyince, ilk değerde ve aynı evrede bu olmaz. Renkler `PlayerHud` Inspector'ında `Wetness Color`, `Sick Color` (ilk hasta evre) ve `Worse Stage Colors` (sonraki evreler; liste yetmezse sonuncusu), animasyon `Stage Pop Duration` / `Stage Pop Scale`, yazı boyutu `WetnessBar/StageName` nesnesindedir. Eşik çizgileri `SickThreshold` çizgisinin kopyalarıdır; görünümünü değiştirmek için onu düzenlemek yeter.
- Var olan HUD prefab'ına `Tools/Art/Create HUD` yalnız eksik evre adını ekler.
- Bar dolguları (can, ıslaklık, su) kenarlıksız düz beyaz `Art/UI/HudFill.png` sprite'ını kullanır (`Image Type: Filled`), böylece dolgu tam değerde dik bir kenarla biter; yuvarlak yerleşik sprite uçları sivriltiyordu. `Tools/Art/Create HUD` var olan prefab'da yalnız yerleşik (veya boş) dolgu sprite'ını bununla değiştirir; elle seçilmiş başka bir sprite'a dokunmaz.
- Eşik çizgileri `SetStageThresholds` çağrılana kadar gizlidir.
- Taş uyarısı: takım adı ve rengi çağıran koddan gelir. Yazı kalıbı `PlayerHud` Inspector'ında `Alert Format` alanındadır (varsayılan `{0} takımının taşı yok edildi`, `{0}` takım rengiyle yazılır). Uyarılar ekranın tam ortasının 120 px üstünde, 60 punto büyük yazıyla çıkar; en fazla 5 uyarı yukarı doğru dizilir (yeni olan en altta, nişangâha en yakın), her biri 4 sn görünür, son 0,5 sn solar; takım adı 24 karaktere kırpılır, `<` `>` temizlenir. Deneme sahnesinde 1: tek uyarı, 2: beş uyarı birden. Var olan HUD prefab'ına `Tools/Art/Create HUD` yalnız eksik uyarı alanını ekler; yerleşimi değiştirince `Tools/Art/Rebuild HUD Stone Alerts` yalnız `StoneAlerts` alt ağacını yeniler.

## Hortum (A5)
Karar #22: su sırttaki tüpte durur, bir hortum tüpü tabancaya bağlar; tabancadaki mavi hazne süs olarak kalır. Hortum modelden gelmez, kodla çizilir: `WaterWar.Client.Effects.WaterHose` her karede animasyondan sonra (`LateUpdate`) çapalardan geçen yumuşak bir eğri boyunca 6 kenarlı bir boru ağı üretir; iki ucuna, hortumdan biraz kalın (yarıçap 0,03 m, boy 3,5 cm) kısa birer bağlantı kovanı (fitting) konur. Fizik ve sallanma yoktur. Eğri bütün çapalardan geçtiği için uçlar tüpten ve tabancadan kopmaz; kol kalkınca hortum kendiliğinden uzar (Idle ~1,44 m, Aim ~1,59 m).

Oluşturma: `Tools/Art/Create Water Hose` materyali (`Art/Materials/M_Hose`, koyu yeşilimsi gri; kovanlar aynı materyali kullanır) ve prefab'ı (`Art/Effects/Prefabs/FX_WaterHose`) üretir; var olanı ezmez. Deneme sahnesi `Scenes/ArtHose` (`Tools/Art/Create Hose Test Scene`): Idle, Run ve Aim pozunda üç karakter, tabancalı ve hortumlu; build listesine eklenmez, poz bileşeni (`HosePosePreview`) sadece editörde derlenir.

Çalışma zamanında bağlama (sadece client, karar #16; ağ prefab'ına konmaz):

```csharp
WaterHose.Attach(hosePrefab, playerModelRoot);   // hosePrefab: FX_WaterHose'daki WaterHose bileşeni
```

`playerModelRoot` içinde `Chest`, `Spine`, `RightLowerArm` ve `WeaponSocket` kemikleri bulunan karakter modelidir (`Player.fbx` örneği). `Attach` önce bütün kemikleri bulur, sonra kemiklere görünmez çapa objeleri ekler ve hortumu çocuk olarak koyar; aynı karaktere ikinci çağrı mevcut hortumu döndürür, kemik eksikse uyarı verip `null` döner (çapa bırakmaz). Tabanca ayrı bağlanır (`WeaponSocket`'in çocuğu); hortum tabancaya değil `WeaponSocket`'e bağlıdır, tabanca değişse de çalışır. Çapa eksikse hortum gizlenir.

Çapalar ve ayar (`FX_WaterHose` prefab'ında `WaterHose → Anchor Specs`; konumlar kemiğin yerel uzayında, metre; sıra tüpten tabancayadır). İlk iki ve son iki çapa uçlardaki çıkış yönünü ve kovan eksenini belirler:

| # | Kemik | Yerel konum | Yeri |
|---|---|---|---|
| 0 | `Chest` | (0, -0,10, -0,245) | Sırt tüpünün tam alt orta noktası (kovan burada) |
| 1 | `Chest` | (0, -0,19, -0,245) | 9 cm dik aşağı; hortum tüpten düz aşağı çıkar |
| 2 | `Spine` | (0,18, -0,11, -0,27) | Kalçanın arkası, aşağıda |
| 3 | `Spine` | (0,34, 0,10, 0,10) | Sağ yanda, kalçanın dışında |
| 4 | `RightLowerArm` | (0,18, 0,10, 0,12) | Dirseğin dış yanı; hortum kolun yanından geçer, kol kalkınca onunla gider |
| 5 | `WeaponSocket` | (0,16, 0,24, 0) | Tabancanın üstünde, dışında; hortum yukarıdan yaklaşır |
| 6 | `WeaponSocket` | (0,04, 0,21, 0,03) | Kapağın hemen üstü; kovan ekseni (hafif eğik) |
| 7 | `WeaponSocket` | (0, 0,167, 0,043) | Tabancadaki süs haznenin kapağının üstü (kovan burada) |

Hortum süs haznenin kapağına bağlanır (karar #22: hazne süstür, bu sadece görsel bağlantı noktasıdır; tabanca modeline dokunulmadı). Kapağın konumu `WeaponSocket`'e göre (0, 0,167, 0,043) (modelin `Cap` parçası). Kabza ucuna ve tabancanın arkasına bağlamak denendi: kabza ucu hortumu yumruğun içinden geçiriyordu, arka yüz ise elin arkasında 1 cm yarıçaplı sert bir dirsek yaptırıyordu. Eğri "centripetal" Catmull-Rom'dur (çapalar arası mesafe çok farklıyken kıvrılıp düğümlenmez). Yarıçap, kenar sayısı, bölüm sayısı ve kovan ölçüleri `WaterHose`'un Inspector alanlarındadır. Çapa değişince prefab'daki değerleri elle düzelt (ya da prefab'ı silip menüyü yeniden çalıştır; varsayılanlar `WaterHose.cs` içinde).

Kontrol: `Tools/Art/Check Hose Clearance` karakteri Idle, Run (8 kare), Aim (4 kare) ve Aim+Run (4 kare) pozlarında örnekler. Hortumun orta çizgisinin gövdeye (el ve baş dahil, sırt tüpü hariç) ve tabancaya uzaklığından hortum yarıçapını çıkarıp Console'a yazar; negatif değer gövdeye girmek demektir. Ayrıca en sıkı bükülme yarıçapını (`bend`) yazar; ölçüt: en sıkı bükülme ≥ 4 cm (şu an 4,6 cm), altı sert kıvrım sayılır. Uçlardaki kovan boyu (3,5 cm) sayılmaz. Animasyon, model veya çapa değişince çalıştır. Son ölçüm: gövdeye (el ve baş dahil) en az 51 mm, tabancaya (kapak yanı) en az 12 mm, en sıkı bükülme 4,6–5,1 cm; hortum boyu Idle ~1,44 m, Aim ~1,59 m.

Notlar:
- Tabanca FBX'i, dönüştürme script'i, prefab'ı ve `Muzzle` değişmedi; `MuzzleOffset` / `AimMuzzleOffset` aynı kalır.
- Hortum sadece görüntüdür; sunucu bilmez. Gözlemci client'larda da aynı `Attach` çağrılır.
- Hortum bileşeni `LateUpdate`'te çalışır (`DefaultExecutionOrder(100)`); animasyon ve `PlayerAnimationDriver`'dan sonra gelir.

## Ses efektleri (A4)
Ses dosyaları `Audio/SFX/` altındadır ve adın başı hangi sese bağlanacağını belirler: `SFX_Shot_`, `SFX_WetHit_`, `SFX_StoneBreak_` (ör. `SFX_Shot_01.wav`, `SFX_Shot_02.wav`). Unity'nin okuduğu formatlar `.wav`, `.mp3`, `.ogg`, `.aif`; `.m4a` okunmaz, önce dönüştürülür. Kısa seslerde `.wav` tercih edilir (`.mp3` başa kısa bir boşluk ekler). Dosya eklendikten sonra `Tools/Art/Create SFX` çalıştırılır; menü klipleri prefab'lara bağlar, eksik bileşeni ekler, elle değiştirilmiş AudioSource ayarlarını ezmez. Klasörde bir sesin dosyası yoksa var olan bağlantıyı silmez, uyarı verir. Import ayarları (`AudioImportPostprocessor`) dosya ilk girdiğinde bir kez uygulanır: SFX mono, Decompress On Load, Vorbis; `Audio/Music/` Streaming.

Deneme sahnesi `Scenes/ArtSfx` (`Tools/Art/Create SFX Test Scene`): 1 tek atış, 2 basılı tutunca saniyede 8 atış, 3 kameradan 3/15/30 m'de su çarpması, 4 taş kırılması. Build listesine eklenmez.

| Ses | Nerede | Nasıl çalar |
|---|---|---|
| Atış (`SFX_Shot_`) | `FX_WaterMuzzle` | Efekt oluşturulunca kendiliğinden; ek kod gerekmez. |
| Islanma (`SFX_WetHit_`) | `FX_WaterSplash` | Efekt oluşturulunca kendiliğinden. Su bir yüzeye ya da oyuncuya çarpınca çalar; yakındaki herkes duyar (3D ses). |
| Taş kırılması (`SFX_StoneBreak_`) | `Audio/Prefabs/SFX_StoneBreak` | Haritadaki herkese duyuru: **2D ses**, oyuncu nerede olursa olsun aynı yükseklikte duyulur; klip stereo kalır. G4/N3'te taş kırılınca her client'ta `Instantiate(prefab)`; kendini yok eder. **Netcode:** "taş kırıldı" olayı mesafeye bakılmadan bütün oyunculara gönderilmeli (Fish-Net observer koşulları uzaktaki oyuncuyu dışarıda bırakmamalı). |

Kurallar:
- Her ses `RandomOneShot` (`WaterWar.Client`) ile çalar: listeden rastgele bir klip, perde 0,92–1,08 arası, ses düzeyi ±%5. Aynı klip art arda çalmaz. Aynı sesten aynı anda en fazla `maxVoices` tanesi çalar (atış ve ıslanma 4, taş 2); fazlası sessiz kalır, efekt yine görünür.
- Her sesten 3–4 farklı versiyon üretilmesi önerilir; tek klip basılı ateşte tekrar ediyormuş gibi duyulur.
- Efekt objesi ses bitene kadar yaşar; ses çalmazsa efektin kendi süresiyle yok olur.
- Sesler sadece client'tadır (karar #16); ağ prefab'ına (NetworkObject) konmaz. Sunucu sesi bilmez, efekti oynatan olay sesi de çalar.
- Ses düzeyi ve duyulma mesafesi (min 2 m, max 35 m) başlangıç değeridir; prefab'daki AudioSource'tan ayarlanır. Taş sesinin 2D olması (`spatialBlend = 0`) tasarım kuralıdır: `Tools/Art/Create SFX` her çalıştığında bunu zorlar ve taş kliplerini stereo içe aktarır (diğer SFX mono).
- 30. dakikada bütün taşlar aynı anda kırılır (GDD); aynı anda en fazla 2 taş sesi çalar. O ana özel bir ses gerekip gerekmediğine playtest'te karar verilir.
- AudioMixer henüz yok; ayarlar menüsünde ses düzeyi gerektiğinde eklenir.


## Taş ve depo (A6)
Modeller `ArtSource/Props/StoneDepot/build_stone_depot.py` ile üretilir (`Art/Props/Stone/Stone.fbx`, `Art/Props/Depot/Depot.fbx`). Harita sunucunun da yüklediği `World` sahnesinde durduğu için her obje iki ayrı prefab'dır:

| Prefab | Nerede | İçinde ne var |
|---|---|---|
| `StoneColliders`, `DepotColliders` | `World` sahnesine konur (sunucu da yükler) | Sadece convex `MeshCollider`; script ve görsel yok |
| `StoneVisual`, `DepotVisual` | Client'ta, collider prefab'ının altına `Attach` ile eklenir | Görsel, efekt, ses; collider yok |

```csharp
StoneVisual stone = StoneVisual.Attach(stonePrefab, stoneColliders.transform, teamColor);
stone.SetHealth(healthNormalized);   // 0..1; her tick çağrılabilir

DepotVisual depot = DepotVisual.Attach(depotPrefab, depotColliders.transform, teamColor);
depot.SetFill(fillNormalized);       // 0..1
depot.Pour();                        // doldurma süren her tick'te; son çağrıdan 0,15 sn sonra durur
```

- **Aşamalar:** 0,75'ten büyük sağlam; (0,50–0,75] ilk çatlak; (0,25–0,50] ikinci; (0–0,25] parçalı ve titrek; 0 kırık. Her aşamada parlaklık da düşer.
- **Kırılma:** Sağlam gösterilen taş 0'a inince parçalar saçılır. İlk `SetHealth` değeri 0 ise (maça sonradan katılan) patlama oynamaz.
- **Sadece sunucu değeri:** `SetHealth` yalnızca sunucudan gelen değerle çağrılır. Gerçek değer gelmeden varsayılan 1 gönderilirse, maça sonradan katılan oyuncu patlama görür.
- **Ses ve uyarı:** `StoneVisual` ses çalmaz ve HUD uyarısı vermez. Canı 0 yapan olay aynı karede `SFX_StoneBreak` ve `PlayerHud.ShowStoneBroken` çağırır (karar #21).
- **Collider grupları:** `StoneColliders/Intact` (kristal `Intact/Collider_Star`) ve `StoneColliders/Broken` (başta kapalı). Kırılınca `Intact` kapanır, `Broken` açılır. Bunu Ulaş N3'te, sunucudan gelen kırılma olayıyla sunucuda ve bütün client'larda birlikte yapacak. %25 aşamasında `Intact/Collider_BladeTip_1` de kapatılmalı (o bıçağın ucu kopuk).
- **Doldurma sesi:** `Audio/SFX/SFX_Refill_01.wav` (henüz yok, depo sessiz çalışır). Dosyayı ekleyip **Tools → Art → Create SFX** çalıştır.
- **Menüler:** **Tools → Art → Create Stone And Depot** (prefab ve materyaller; var olanı ezmez, baştan üretmek için önce sil) ve **Tools → Art → Create Stone Depot Test Scene** (`Scenes/ArtStoneDepot`, build listesine eklenmez).
- **Test sahnesi tuşları (Play):** 1–5 taş seç, 0 hepsi; Yukarı/Aşağı can; B kır; R sıfırla; Sol/Sağ depo seviyesi; Boşluk (basılı) doldurma; V bloom; F yakın/uzak kamera.
- **Bloom:** Sahneye özel iki volume (`ArtStoneDepot_BloomOn/Off`). Ortak volume profillerine dokunulmadı.

## Look-dev deneyi: HQ karakter
Deney, oyunun asset'i değil. Kaynak: GPT Astra `SplashKid.glb` (`ArtSource/LookDev/CharacterHQ/`). Model `Art/LookDev/CharacterHQ/SplashKid.fbx`, dokular `Textures/`, materyaller ve prefab aynı klasörde. Mevcut karakterin (`Art/Characters/Player`) yerine geçmedi.

- **Model:** 1,8 m, A-pose (kollar ~44°). Gövde (`Body`) 12.356 + sırt tankı (`Tank`) 6.528 = 18.884 tris; bütçe önerisi 15–30k içinde. Gövde tek parça (kafa, saç, şapka, eller dahil), manifold, 0 kopuk parça. Tank ayrı mesh, iki materyal (`Outfit`, şeffaf `Aqua`).
- **Rig (script):** `build_character_hq.py` mevcut oyuncuyla aynı 21 kemiği ve hiyerarşiyi üretir (`Hips` … `RightHand` + deformasyon yapmayan `WeaponSocket`). Eklem yerleri gövde mesh'inden ölçülür (omuz, bilek, kasık, ayakkabı üstü, boynun en dar yeri); dirsek ve diz eklemleri görünmediği için oranla konur. Gövde Blender "automatic weights" (ısı haritası) ile ağırlıklandı, en çok 4 kemik; `Tank` %100 `Chest`. Her elde 15 parmak kemiği var (Thumb, Index, Middle, Ring, Little; Proximal, Intermediate, Distal; toplam 30), eller açık poz. Çıktı yönü ve eksenler `build_player.py` ile aynı.
- **Humanoid:** `CharacterImportPostprocessor` bu klasörü de Humanoid yapar. Unity 21 kemiğin hepsini kendiliğinden eşledi (avatar geçerli); mevcut `AC_Player` kontrolcüsü (Idle, Run, Aim) Humanoid retarget ile çalışıyor. Editör testlerinde pozu kilitlerken `Animator.cullingMode = AlwaysAnimate` gerekir, yoksa edit modunda animasyon uygulanmaz.
- **Dokular (2048², tek atlas):** `HQChar_BaseColor` (alfa = su bölgesi), `HQChar_Normal`, `HQChar_TeamMask_Roughness_Metallic` (R takım maskesi, ikili: tişört ve şapkanın saf beyaz alanları; G pürüzlülük; B metalik), `HQChar_MetallicSmoothness` (Unity paketi: metalik R, pürüzsüzlük alfa).
- **Takım rengi:** `WaterWar/LookDevStylized` shader'ına isteğe bağlı `_TEAMMASK` (`_TeamMaskMap` R, `_TeamColor`) ve `_SmoothnessFromAlpha` eklendi; mevcut materyaller değişmedi. `M_HQChar_Outfit_Pink/Green/Yellow` (renk `Art/Materials/Team`'den), `M_HQChar_Aqua` URP Lit şeffaf. Stylized shader'ın metalik desteği yok; metalik harita kullanılmaz.
- **Menüler:** `Tools/Art/Create HQ Character (LookDev)` (doku ayarı, Humanoid kontrolü, materyaller, prefab), `Tools/Art/Place HQ Characters In Stylized Scene` (üç çocuk, Idle/Run/Aim kilitli poz, HQ tabanca; hortum ayrı menüyle eklenir), `Tools/Art/Capture HQ Character Shots`, `Tools/Art/Report HQ Character Avatar`. Testler: `CharacterHqModelTests`.
- **Tabanca tutuşu:** `WeaponSocket` bu elin büyüklüğüne göre ayarlandı (bileğe göre 5,5 cm ileri, 2,5 cm yukarı; `build_player.py` 7 / 4 cm). HQ tabanca sahnede örnekte 1,0 ölçekle tutulur (`HeldPistolScale`); prefab'ın kendisi aynı.
- **Parmak tutuşu (look-dev):** Unity 30 parmak kemiğini kendiliğinden eşlemez; `LookDevCharacterHQCreator.EnsureFingerMapping` bunları ada göre Humanoid avatara ekler (avatar 51 kemik, geçerli). `Tools/Art/Create HQ Character Grip (LookDev)` (tekrar çalıştırılabilir) `Art/LookDev/CharacterHQ/Animations/` altında üretir: `HQ_HandGrip.anim` (Humanoid parmak kasları; sağ el kabzayı sarar, işaret parmağı tetik hizasında; sol el hafif kıvrık), `AM_HQ_Fingers.mask` (yalnız iki elin parmakları) ve `AC_PlayerHQ.controller` (`AC_Player` kopyası + ağırlığı 1 olan override "Grip" katmanı). Katman her durumda (Idle, Run, Aim, ileride Jump) çalışır; nişan almadan da ateş edilebilir. Stilize sahnedeki çocuklar `AC_PlayerHQ` kullanır. Tabanca örneği soket uzayında `HeldPistolOffset` (−0,031, 0,020, 0,012) + `HeldPistolRotation` (birim; namlu elin ileri yönü +Z boyunca, ölçülen yumruk eksenine eğmek namluyu yukarı kaldırdı) ile yerleşir; değerler `LookDevCharacterHQGripMeasure` ile ölçüldü (kabza ekseni ve merkezi tabanca mesh köşelerinden, yumruk ekseni ve merkezi parmak eklemlerinden; Idle, Run ve Aim aynı çıkar, el rijit). İşaret parmağı kası 0,15 / −0,2 / −0,25 (tetiğe yakın, hafif kıvrık).
- **Kabza yumruğun içinde:** tabanca ofseti ve ölçeği `LookDevCharacterHQFistFit` ile ölçülerek bulundu (yumruğun ışın-örtülme alanına göre kabza üst kısmı parmakların içinde, çerçeve dışarıda, tetik işaret parmağına yakın); ölçek 1,0'a indi (1,3'te kabza 5 cm kalındı, parmaklara sığmıyordu). Hortum kabza altı çapası artık `HeldPistolOffset`ten türetilir; hortumda `FinalGripShift` 0,015 / `FinalExitLength` 0,215.
- **Kabza kısaltma (look-dev):** `convert_water_pistol_hq.py` kabzayı alttan `GRIP_SHORTEN` = 15 mm kısaltır (kabza ekseni boyunca, alt blok rijit yukarı, 2–9 cm arası sıkıştırılır); `--grip-shorten 0` özgün şekli verir. Aynı script tetik ve tetik korumasını geri çekme adımını (`TRIGGER_BACK`, `--trigger-back`) de içerir ama KAPALI (0): 15 mm geri çekmek tetiği işaret parmağından uzaklaştırdı (parmak-tetik yüzey aralığı 1,5 cm → 2,1 cm). Ölçüm (`LookDevCharacterHQFistFit`, aynı ofset): kabza üst örtülmesi 0,85 → 0,86, alt kabza örtülmesi 0,23 → 0,38, dışarıda kalan alt köşe oranı 0,08 → 0,00. İşaret parmağı yayılması (Spread) -0,6 yapıldı: tetik aralığı 1,5 → 1,2 cm. `PistolButtLocal` (−0,002, −0,091, −0,022), hortum `FinalGripShift` 0,015 (kovan-yumruk çakışması 2,3 mm vardı, 6 mm açıklık oldu). Son ağaçta `LookDevCharacterHQFistFit` ile yeniden ölçüldü: üst örtülme 0,86, alt dışarıda kalan 0,00, parmak-tetik yüzey aralığı 1,2 cm (önceki "1,2 cm" bir tarama tahminiydi, şimdi ölçüm). Eller 1,15x ve 1,25x ölçeklenip tabanca dünya boyutu korunarak (yerel ölçek 1/H) denendi: yuva yerel uzayında el aynı kaldığından yalnız tabanca küçülür; aralık 1,1 cm (1,15x) ve 1,3 cm (1,25x), işaret parmağı kemik boşluğu en iyi tarama pozunda 4,6 mm ve 1,4 mm'ye düştü, ilerleme yok; el ölçeği uygulanmadı. Tarama aralığı genişletildi (Spread -1,0): `Index` Spread -1, Stretch (0,5, ·, ·) ile aralık 0,2 cm ve kemik boşluğu 8,6 mm ölçüldü, ama yakalamada parmak tetiğin üstünden geçip yine tetiğe oturmadı (uygulanmadı).
- **Koşu döngüsü (look-dev):** `Animations/HQ_Run.fbx`, iskelet ve karakter mesh'i içeren (yalnız klip kullanılır), 14 karelik (30 fps, 0,467 s) stilize koşu döngüsü; Blender'da elle pozlanır. Yeniden üretmek için: `blender --background --factory-startup --python ArtSource/LookDev/CharacterHQ/build_hq_run.py` (pozlar `hq_run_poses.py`; `HQ_RUN_RENDER_DIR` ortam değişkeni önizleme karelerini yazar). Sonra Unity'de `Tools/Art/Import HQ Run Cycle (LookDev)` (tekrar çalıştırılabilir): Humanoid, SplashKid avatarı (Copy From Other; Blender betiği `SplashKidRoot` boşunu atar, mesh ve armatür kalır, böylece düğüm ağacı SplashKid.fbx ile aynı olur), loop time + loop pose, kök dönüşü ve Y poza gömülü ("Original" tabanlı: ileri eğim ve pelvis zıplaması korunur), kök hareketi yok; `AC_PlayerHQ` içindeki Run (`RunBlend` = 1) girdisini `HQ_Run` yapar. `AC_Player` değişmez. Kontrol görüntüleri: `LookDevCharacterHQCapture.CaptureRun` (`-executeMethod` ile; yeşil çocuğu dört fazda çeker; çıktı klasörü `LOOKDEV_SHOT_DIR`). Önizleme: `ArtLookDevStylized` sahnesinde Play, yeşil çocuk yerinde koşar.
- **Zıplama (look-dev):** `Animations/` altında dört take: `HQ_JumpStart` (9 kare, döngüsüz), `HQ_JumpAir` (21 kare, döngülü), `HQ_Land` (10 kare, döngüsüz), `HQ_JumpPreview` (41 kare, döngülü; yalnız önizleme, pelvis Y yayı dahil). Üretim: `blender --background --factory-startup --python ArtSource/LookDev/CharacterHQ/build_hq_jump.py` (pozlar `hq_jump_poses.py`). Sonra Unity'de `Tools/Art/Import HQ Jump Takes (LookDev)` (tekrar çalıştırılabilir): `HQ_Run` ile aynı ayarlar (Humanoid, SplashKid avatarı, kök Y "Original", kök hareketi yok); döngü bayrakları JumpAir ve JumpPreview'da açık, JumpStart ve Land'de kapalı. `AC_PlayerHQ`'ya `JumpStart → JumpAir → Land → Locomotion` durumlarını ekler; `AC_Player` değişmez. `Tools/Art/Place HQ Jump Preview Kid In Stylized Scene` sahneye `HQ_JumpPreview` döngüsünü oynayan dördüncü çocuğu koyar (`AC_HQJumpPreview`, tabanca ve parmak tutuşu diğerleriyle aynı).
- **Zıplama bağlama notu (ekip için):** `AC_PlayerHQ` şablondur, oyun koduna bağlı DEĞİL; bu iş için oyun koduna dokunulmadı.
  - Animasyonu süren script `Scripts/Gameplay/Player/PlayerAnimationDriver.cs` (`RunBlend` ve `PlaybackSpeed` orada yazılıyor). Zıplama için bu script ya da yanına küçük bir sürücü Animator'a aşağıdaki iki parametreyi vermeli.
  - `Jump` (trigger): zıplama başladığı karede bir kez `SetTrigger("Jump")`. Sunucu `PlayerMovement.Step` içinde `input.Jump` ile `state.IsGrounded` birlikte true iken zıplamayı başlatır; görsel taraf bunu hareket durumundaki `IsGrounded` true → false geçişinden ya da pozitif dikey hızdan çıkarmalı (ağ karakterinde de çalışsın diye girdiden değil durumdan).
  - `IsGrounded` (bool): her kare `MovementState.IsGrounded` değeri. Kaynaklar: yerel oyuncuda `LocalPlayerMotor` (`controller.isGrounded` ile yazar), uzaktaki/ağ karakterinde `NetPlayerMotor.cs` (eşlenen durum).
  - `JumpAir → Land` geçişi `IsGrounded == true` ile tetiklenir; havadayken mutlaka false yazılmalı (zıplamayı başlatırken `Jump` ile birlikte false).
  - Yürüyüşten düşme (zıplamadan havaya çıkma) için `Jump` yerine aynı durumlara girecek ayrı bir geçiş gerekir; şablonda yok.
  - Gerçek `AC_Player`'a taşırken: klipleri ve durumları kopyala, `Aim` ve `Grip` katmanlarının üst gövdeyi/parmakları ezmesini kontrol et.
  - `PlayerAnimationDriver` ağ/oynanış tarafına yakın olduğundan değişiklik ekiple birlikte planlanmalı.

Oyuna almak için gerekenler / bilinen eksikler:
- **Takım ve doku kararı:** model dokulu; mevcut kural düz renk ve `M_TeamColor` slotu.
- **Hortum (varyant A, look-dev):** `FX_WaterHoseHQ` (`Art/LookDev/CharacterHQ/`) ayrı bir prefab'dır; eski `FX_WaterHose` ve `WaterHose.cs` değişmedi. Güzergah: tankın alt halkası, 13 cm düz aşağı, sırt altı, sağ kalça dışı, kabza altı hızlı bağlantı (6 çapa: `Chest` x2, `Hips` x2, `WeaponSocket` x2, yarıçap 1,3 cm, kovan 2,1 cm yarıçap / 4,5 cm boy). Çapa konumları Blender planından türetildi ama dönüşüm yalnız `WeaponSocket` için doğru çıktı; `Chest` ve `Hips` kemiklerinde Unity y/z eksenleri Blender ile aynı kalıyor, bu yüzden Unity'de ölçülüp düzeltildi (tank halkası ve kabza ucu Unity'de doğrulandı). Hortum takım renginde: `M_HQ_Hose_Pink/Green/Yellow` (takım renginin biraz koyu ve doygun hali, kovanlar da aynı materyal); her çocuğun hortum renderer'ına sahnede atanır. Sahnede 4 çocuğa (Idle, Run, Aim, zıplama önizlemesi) `Attach` ile eklenir ve sahneye kaydedilir; Play'de ek kod gerekmez. Menüler: `Tools/Art/Create HQ Water Hose (LookDev)`, `Tools/Art/Attach HQ Water Hoses In Stylized Scene` (yeniden çalıştırılabilir), `Tools/Art/Check HQ Water Hose Clearance`, `Tools/Art/Verify HQ Water Hose Anchors`. Ölçüm (Idle, HQ_Run 8 kare, Aim, HQ_JumpPreview 8 kare): gövdeye (eller dahil) en az 8,6 mm, en sıkı bükülme 4,5 cm, kovan-yumruk arası 3 mm, tabancaya 34 mm. Eksik: kovan ile hortum aynı materyalde (metal gri ayrı kovan için `WaterHose` değişmeli); kovanın ağzı yakından hafif tırtıklı; oyuna alınırken `AC_Player` parmak katmanı ve gerçek takım materyal sistemi ile yeniden doğrulanmalı. Testler: `HqWaterHoseTests`.
- **Mermi çıkış noktası:** `MuzzleOffset` / `AimMuzzleOffset` bu karakter ve büyütülmüş tabanca için yeniden ölçülmeli.
- **Parmak tutuşu yalnız look-dev kontrolcüsünde:** gerçek `AC_Player` parmak katmanı içermez. İşaret parmağının tetikteki konumu yakın planda doğrulanmadı; parmak perdesinde aşırı kıvrımda küçük sivri üçgenler var (3 m kamerada görünmez).
- **LOD yok;** 18,9k tris, sunucu derlemesine girmemeli (zaten look-dev).
- Boyun ile baş arası kemik aralığı mevcut rig'den kısa (0,13 m, eskide 0,20 m); Humanoid eşleşti ama kemik yüksekliği değiştirilirse ilk bu kontrol edilir.

## Look-dev (deneme)
Deneysel, oyun kuralı değil: ekip stil kararını vermeden farklı görünüşleri yan yana denemek için. Her şey `Art/LookDev/`, `Art/Editor/LookDev*`, `Scripts/Client/LookDev/` ve `Scenes/ArtLookDev*` altındadır; paylaşılan URP ayarlarına, oyun sahnelerine ve oynanış koduna dokunmaz.

- `Tools/Art/Create LookDev Scene`: toon deneyi (`Scenes/ArtLookDev`).
- `Tools/Art/Create Stylized LookDev Scene`: yumuşak ışıklı, canlı renkli stilize deney (`Scenes/ArtLookDevStylized`); materyalleri (`M_*_Stylized`), prosedürel dokuları (`Art/LookDev/Textures`: çim, taş, ahşap), gökyüzünü (`M_LookDevSkyStylized`) ve `Stylized` ruh halini de üretir; var olan hiçbir dosyayı ezmez. Sahnede 3 takım oyuncusu (hortum ve tabanca ile), su efekti önizlemesi, yer tutucu taş ve mevcut tabancanın yanında gelecekteki yüksek kaliteli tabanca için boş bir kaide (`HQ Pistol Slot`) vardır.
- Ayrı menüler: `Create LookDev Materials`, `Create LookDev Moods`, `Create LookDev Textures`, `Create LookDev Stylized Assets`.
- Sahneyi Play moduna alınca: `1`-`4` ruh hali (Stylized, Noon, Afternoon, Overcast), `T` materyal modu (Original, Toon, Stylized), sürükle/ok tuşları yörünge, tekerlek yakınlaştırma, `P`/`F12` ekran görüntüsü (editörde `LookDevScreenshots` klasörüne, repo dışına), `H` kısayol listesi.
- `Tools/Art/Capture Stylized LookDev Shots`: Play moduna girmeden sabit bakış açılarından görüntü alır; çıktı klasörünü `LOOKDEV_SHOT_DIR` ortam değişkeni belirler. Komut satırında `-nographics` olmadan çalıştırılmalıdır.
- Shader'lar: `WaterWar/LookDevToon` (bant gölgeli), `WaterWar/LookDevStylized` (yumuşak sarma ışığı, soğuk gölge tonu, kenar ışığı, yumuşak speküler, normal/pürüzlülük/emisyon haritası, isteğe bağlı dünya UV'si), `WaterWar/LookDevSky` (gradyan gökyüzü, güneş, bulutlar). Hepsi Forward+ ve SRP Batcher uyumludur.

## Bütçeler (başlangıç tahmini, motor seçilince ve testten sonra güncellenecek)
| Asset | Üçgen (tris) sınırı | Doku boyutu |
|---|---|---|
| Karakter | 10.000 | 1024×1024 |
| Silah | 3.000 | 512×512 |
| Küçük obje (kasa, taş) | 1.500 | 512×512 |

## Görselden 3D'ye üretim için ipuçları
- Görselde tek obje olsun, arka plan düz beyaz, gölge yok, ışık eşit.
- Karakteri A-pose'da (kollar yanlara 45° açık) ve önden üret. Görselden 3D'ye araçlar bu pozda daha temiz sonuç verir, rig de kolaylaşır.
- Araç izin veriyorsa "low-poly" seçeneğini veya hedef poligon sayısını seç.
- Karakterin kıyafetinde takım rengi alacak bölümleri açık gri üret; renk motor içinde verilecek.

## Promptlar
Yapay zeka araçları İngilizce promptlarla genelde daha iyi çalışır. Sonucu beğenmezsen tarz kelimelerini değil, sadece tarif edilen objeyi değiştir; böylece bütün asset'ler aynı tarzda kalır.

Rehberin ilk hali fazla parlak ve yapmacık bulundu (v1). Aşağıdaki promptlar v2: mat yüzey, kontrollü renk, parlama yok. Başka oyunların ekran görüntülerini referans görsel olarak verme; tarzı kopyalamış oluruz.

### 1. Stil rehberi (v2)
```
Art direction sheet for a 3D third-person multiplayer game about water gun battles. Stylized low-poly 3D with clean flat-shaded faces, matte surfaces, soft diffuse lighting, subtle ambient occlusion, no glossy shine, no specular highlights. Colorful but slightly muted, natural color harmony, not neon, not oversaturated. Hand-crafted indie game look, grounded and readable, simple shapes. No logo, no title text, no mascot, no exaggerated facial expressions. Plain light gray background with small section labels: a color palette row; five team color swatches (white, pink, green, red, yellow), each with a thin dark outline; water as translucent light cyan; one character (simple mannequin-like humanoid with a round head and dot eyes, wearing a visor cap and a small water tank backpack); one toy water pistol; one water crystal on a rock base; one water tank; environment props (rocks, a small tree, a wooden crate).
```
Hâlâ yapmacık gelirse sona şunlardan birini ekleyip dene:
- `looks like a handmade clay diorama`
- `soft pastel palette, calm afternoon light`

### 2. Karakter (v2)
```
3D character model sheet for a stylized low-poly game. Simple mannequin-like humanoid, not a realistic human: large round head with two small black dot eyes and no other facial features, sturdy torso, short arms and legs, mitten-like hands with a separate thumb, all limbs present. Wearing a plain light gray tank top, light gray shorts, light gray sneakers, a light gray visor cap, and a small translucent cyan water tank worn as a backpack with two light gray straps. A-pose with arms clearly separated from the body at 45 degrees, legs slightly apart, hands not touching the body. Turnaround showing front, side and back views of the same character in the same pose. Matte surfaces, soft even lighting, no shadows, no glossy highlights, plain white background, orthographic view, game asset concept.
```
Açık gri bölümler (tişört, şapka, askılar) motor içinde takım rengine boyanacak.

### 3. Su tabancası
```
Stylized low-poly toy water pistol, chunky plastic toy design, bright colors. Three clearly separate parts: a translucent cyan water tank on top, a grip handle, and a round refill cap on the tank. Short nozzle at the front. Side view, single object, plain white background, flat even lighting, no shadows, game asset concept.
```
Tank, kabza ve kapak ayrı parçalar olarak görünüyor; silah açma sistemindeki parçalarla birebir eşleşiyor.

### 4. Su taşı (v2)
```
Single object: a stylized low-poly magical water crystal standing upright on a small rock base. Faceted crystal fading from light cyan at the edges to deep blue in the core, soft inner glow, large clean flat-shaded faces. Matte cool gray rock base. No floating particles, no water drops. Front three-quarter view, centered, plain white background, soft even lighting, no shadows, game asset concept.
```
Uçuşan damlalar bilerek çıkarıldı: 3D araç onları anlamsız şekillere çevirir; damlalar motor içinde efektle yapılacak. Koyu mavi çekirdek kristali sudan ayırt etmek için.

### 5. Depo (v2, ikisinden birini seçin)
Ahşap fıçı:
```
Single object: a stylized low-poly wooden water barrel tank standing on four short legs, two metal bands, a large front window showing the water level inside, a metal tap near the bottom. Simple shapes, large flat-shaded faces, minimal surface detail, no wood grain texture, no bolts, matte surfaces. Front three-quarter view, centered, plain white background, soft even lighting, no shadows, game asset concept.
```
Plastik tank:
```
Single object: a stylized low-poly large plastic water tank, translucent light cyan body showing the water level inside, sturdy gray plastic base, round screw cap on top, small orange tap near the bottom. Simple shapes, large flat-shaded faces, matte surfaces. Front three-quarter view, centered, plain white background, soft even lighting, no shadows, game asset concept.
```

### 6. Ses efektleri (ses yapay zekası için)
```
Short toy water pistol squirt, plastic pump click followed by a quick water spray, cartoony, 0.5 seconds
```
```
Water balloon bursting on impact, rubbery pop and big splash, cartoony, 1 second
```
Taş kırılma (v2; v1 fazla cam kırılması gibiydi):
```
Video game objective destroyed sound: a magical crystal core bursts apart. Short rising energy charge, then a punchy deep explosion boom layered with chunky crystal shattering, ending in a bright magical shimmer and a short triumphant tail. Rewarding and satisfying, arcade game feel, not realistic glass breaking. 2 seconds
```
```
Heavy crystalline burst for a game: punchy low thump, crunchy crystal crack, sparkling magical whoosh outward, short victorious chime at the end. Powerful and rewarding, stylized, not glass, 2.5 seconds
```
```
Player gets hit by water, small wet splat, cartoony, 0.3 seconds
```
```
Upbeat playful match music loop, light percussion, plucky synths and marimba, cheerful and energetic, seamless loop, 60 seconds
```

## Lisans kaydı
Repo public: buraya giren her asset dağıtılmış sayılır. Bir aracı kullanmadan önce kullanım şartlarında ticari kullanım (commercial use) ve yeniden dağıtım (redistribution) maddelerini oku. Her asset'i eklerken aşağıya bir satır yaz.

| Asset | Araç / kaynak | Plan (ücretsiz / ücretli) | Ticari kullanım | Repoda dağıtım | Not |
|---|---|---|---|---|---|
| Su tabancası (`ArtSource/Weapons/WaterPistol/AquaPop.glb`, `WaterPistol.fbx`) | ChatGPT, GPT Astra (yapay zeka üretimi) | Ekip üyesinin ChatGPT hesabı | Evet | Evet | OpenAI Kullanım Şartları (1 Ocak 2026): çıktının sahibi kullanıcıdır, haklar kullanıcıya devredilir. Tek kısıt: yapay zeka çıktısı insan yapımı gibi gösterilmez. Şartlar 2026-12-16'da okundu: https://openai.com/policies/terms-of-use/ |
| Su tabancası (`ArtSource/LookDev/WaterPistolHQ/SplashRush.glb`, `Art/LookDev/WaterPistolHQ/` (look-dev deneyi, oyunda kullanılmıyor)) | ChatGPT, GPT Astra (yapay zeka üretimi) | Ekip üyesinin ChatGPT hesabı | Evet | Evet | OpenAI Kullanım Şartları (1 Ocak 2026): çıktının sahibi kullanıcıdır, haklar kullanıcıya devredilir. Tek kısıt: yapay zeka çıktısı insan yapımı gibi gösterilmez. Şartlar 2026-12-16'da okundu: https://openai.com/policies/terms-of-use/ |
| Karakter (`Player.fbx`), rig ve animasyonlar | Blender Python script'i (`ArtSource/Characters/Player/build_player.py`), Claude ajanı yazdı | Ücretsiz (Blender) | Evet | Evet | Kendi üretimimiz; dış kaynak yok. |
| Materyaller (`Art/Materials/`) | Unity, Editor script'i | Ücretsiz | Evet | Evet | Kendi üretimimiz. |
| Su efektleri (`Art/Effects/`: prefab'lar, `T_WaterDroplet`, materyaller) | Unity, Editor script'i (`WaterFxCreator.cs`) | Ücretsiz | Evet | Evet | Kendi üretimimiz; doku script'le üretiliyor. |
| Su parçacığı shader'ı (`SG_WaterParticle`) | Unity Shader Graph, elle (Enes) | Ücretsiz | Evet | Evet | Kendi üretimimiz. |
| HUD (`Art/UI/HUD.prefab`) | Unity, Editor script'i (`HudCreator.cs`); Unity'nin yerleşik UI sprite'ları ve `LegacyRuntime.ttf` fontu | Ücretsiz | Evet | Evet | Kendi üretimimiz; sprite ve font Unity ile gelir. |
| Atış sesi (`Audio/SFX/SFX_Shot_01.wav`), ıslanma sesi (`SFX_WetHit_01.mp3`), taş kırılma sesi (`SFX_StoneBreak_01.mp3`, geçici, değişebilir); versiyonlar `SFX_Shot_02–04.wav`, `SFX_WetHit_02–04.wav` | ElevenLabs Sound Effects (yapay zeka üretimi); atış sesi ffmpeg ile `.wav`'a çevrildi, baştaki sessizlik kırpıldı. `_02–04` versiyonları `_01`'lerden ffmpeg ile türetildi (perde, EQ, hız; ses yüksekliği `_01`'e eşitlendi), aynı lisansa tabidir | Ücretli (Enes'in hesabı) | Evet (ücretli planda; Terms of Service §1(c)) | Belirsiz | ElevenCreative Terms Exhibit 4 §2 (09.10.2026): oyun içinde kullanım serbest; çıktıyı tek başına satmak, ses kütüphanesine koymak ve "isolated audio files or samples" olarak erişime açmak yasak. Public repoda ham dosya bu maddeye girebilir. Ekip riski kabul etti; yayından önce repo private yapılacak. Şartlar 2026-12-16'da okundu: https://elevenlabs.io/creative-terms |
| Ses altyapısı (`RandomOneShot`, `SfxCreator.cs`, `SFX_StoneBreak.prefab`) | Unity, Editor script'i | Ücretsiz | Evet | Evet | Kendi üretimimiz. |
| Taş ve depo modelleri (`Art/Props/Stone/Stone.fbx`, `Art/Props/Depot/Depot.fbx`) | Blender Python script'i (`ArtSource/Props/StoneDepot/build_stone_depot.py`), Claude ajanı yazdı | Ücretsiz (Blender) | Evet | Evet | Kendi üretimimiz; dış kaynak yok. |
| Taş ve depo efektleri (shader'lar `StoneStar`, `StoneGlowSprite`; parçacıklar, materyaller, prefab'lar) | Unity, Editor script'leri (`StoneDepotCreator.cs`, `MaterialCreator.cs`) ve elle yazılan shader, Claude ajanı yazdı | Ücretsiz | Evet | Evet | Kendi üretimimiz; dış kaynak ve doku yok. |
