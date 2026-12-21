# Yol Haritası

## Mevcut milestone
M1 — Prototip (M0 tamamlandı; ekip paralel çalışıyor)

## Milestone'lar

### M0 — Ön üretim
- [X] Oyun konsepti ve GDD'nin ilk hali
- [X] Ekip rolleri
- [X] Tech stack kararı (decisions.md'ye kayıt); motor seçiminde aynı anda çalışan 3 kişi için merge edilebilirliği değerlendir
- [X] GitHub reposu (public, Ulaş'ın kişisel hesabında)
- [X] `main` için branch protection (ruleset `main-protection`: PR zorunlu, 1 onay, `EditMode Tests` geçmeli, branch güncel olmalı, force push ve silme yasak)
- [X] Motora uygun `.gitignore` ve Git LFS kurulumu; LFS kotası: ücretsiz hesapta 10 GiB depolama + ayda 10 GiB bant genişliği
- [X] CI kurulumu (PR'larda testlerin otomatik çalışması): GameCI, Unity lisansı ayrı CI hesabının e-posta/şifresiyle alınıyor
- [X] Konsepte göre roadmap'i detaylandır
- [X] M1 görevlerini kişilere dağıt ve paralel çalışmaya geç (dağılım aşağıda)

### M1 — Prototip
**Soru:** Su silahlarıyla oyuncularla savaşmak ve taş kırmak iyi hissettiriyor mu?
**Kapsam:** Greybox harita, 2 oyuncu, su tabancası, ıslaklık/hastalık/can, taş + depo + su doldurma, yeniden doğma, taş kırma. Placeholder grafik. Kapsam dışı: silah parçaları, ikinci silah, 5 takım, daralan alan (M2+).
**Tahmini süre:** ~2 hafta.

#### Mimari
- `WaterWar.Gameplay`: Unity'den ve ağdan bağımsız saf oynanış mantığı (saf C# sınıfları), EditMode testli. Tasarım değerleri ScriptableObject ayar dosyalarında.
- `WaterWar.Networking`: bu mantığı Fish-Net ile sunucuda otoriter olarak çalıştırır, client'ta prediction için kullanır, durumu senkronize eder.
- `WaterWar.Shared`: ikisinin ortak kullandığı küçük tipler.
- `WaterWar.Client`: sadece client'ta çalışan kod (kamera, çevrimdışı deneme bileşeni; ileride HUD, efekt, ses). Networking buna bağlanmaz, sunucu derlemesine girmez.

#### Görev dağılımı

**Ulaş — netcode** (branch: `feature/net-<konu>`; dokunduğu yerler: `Scripts/Networking/`, ağ prefab'ları, `DefaultPrefabObjects.asset`, test sahneleri `Scenes/Net*`)
- [X] N1 — Fish-Net spike: lokal sunucu + 2 client, sunucu otoriter ve prediction'lı kapsül hareketi, Linux dedicated server derlemesi (FISHNET define'larının Server hedefinde de olduğunu kontrol et). Karar #12'nin kontrol noktası. (PR #12, #19. 1 sunucu + 2 client, 150 ms gecikme + %2 kayıpta kendi hareket anında, rakip akıcı: #12'nin hareket kısmı doğrulandı; mermi kısmı N2'de. Derleme: `NetBuild` → `Builds/LinuxServer`, `Builds/LinuxClient`, Mono.)
- [X] N1.5 — G1'i ağa bağla: `NetPlayerMotor` → `PlayerMovement.Step` + `CharacterController`, girdi `PlayerInputReader.Sample()`, sahip oyuncu `LocalPlayer`'a kayıtlı, kamera `PlayerCameraRig`. (PR #27, #30.) Ölçüm (#16): `Unity.Cinemachine.dll` sunucu derlemesine giriyor (~0,5 MB, sunucu toplam 98 MB); `WaterWar.Client` sunucuda yok.
- [ ] N2 — Ağ üzerinden su mermisi: client sadece ateş girdisi gönderir; sunucu mermiyi oluşturur, atış hızı/su miktarını doğrular, isabeti hesaplar.
- [ ] N3 — Durum senkronizasyonu: ıslaklık, can, su, taşın canı, yeniden doğma (G2–G4 mantık sınıflarına bağlanır). Kabul ölçütü: taş kırılma olayı mesafeden bağımsız bütün client'lara ulaşır (#21).
- [ ] N4 — Minimal maç akışı: bağlan → base'de doğ → rakibin taşı kırılıp rakip ölünce kazan.
- [X] PlayMode test assembly'si (netcode testleri için): `Tests/PlayMode/Networking/`, Host modunda 9 test (bağlantı, doğma ve zemine oturma, ileri hız, hileli girdi sınırı, geçersiz yaw, `LocalPlayer` kaydı). Girdi `NetPlayerMotor.InputOverride` (internal test kancası) ile veriliyor. Host modunda girdi ağdan serileştirilmeden geçiyor; ayrı client, "girdi gelmedi" yolu ve rakip tahmini kapsanmıyor. Şimdilik sadece yerelde; CI'a ekleme #19.
- [X] Despawn düzeltmesi (`feature/net-despawn-fix`): Host'ta sunucu despawn'ından sonra tick aboneliği birkaç tick kalıyor ve kapalı nesnede `CharacterController.Move` çağrılıyordu. `NetPlayerMotor` artık kapalı nesnede tick'leri atlıyor. Dedicated sunucuda görülmedi. Regresyon testi: `Despawn_ClearsLocalPlayer_WithoutErrors`.
- [ ] Bağlantı zaman aşımı: Tugboat'un varsayılan zaman aşımı 1800 sn; çöken ya da interneti kopan client'ın karakteri sunucuda 30 dk kalıyor. Sunucu ve client başlarken `Tugboat.SetTimeout` ile düşürülecek (öneri 10–15 sn). Değer oyuncu deneyimini etkilediği için ekipçe seçilir.
- [ ] PlayMode testlerini CI'a ekle, deneme aşaması (#19): ayrı, zorunlu olmayan `PlayMode Tests` job'u.

**Süleyman — oynanış mantığı ve harita** (branch: `feature/gameplay-<konu>`; dokunduğu yerler: `Scripts/Gameplay/`, `Scripts/Client/` (kamera ve çevrimdışı deneme), `Config/`, `Tests/EditMode/`, ana sahne, `Scenes/MovementTest`)
- [X] G1 — Hareket ve üçüncü şahıs kamera: hareket hesabı saf C#, testli; Input System kontrolleri. (PR #16, #20, #25; kararlar #14–#16. Netcode bağlantı noktaları: `PlayerMovement.Step`, `PlayerInputReader.Sample()`, `LocalPlayer.Set/Clear`. Deneme sahnesi: `Scenes/MovementTest`.)
- [X] G2 — Su tabancası mantığı: su miktarı, atış hızı, doldurma hızı (ScriptableObject). (PR #40, #50; kararlar #17, #18, #22. Netcode bağlantı noktaları: `WeaponMath.TryFire`, `WeaponMath.Refill`, `AimGeometry.TryBuildProjectile`, `PlayerInputReader.Sample(out WeaponInput)`. Deneme sahnesi: `Scenes/WaterPistolTest`, R geçici doldurma.)
- [X] G2b — Nişan pozu: Aim klibi üst gövde katmanında (Avatar Mask), tabanca `WeaponSocket`'te, normal ve nişan için ayrı mermi çıkış noktası. (PR #39 Enes, #48 Süleyman. Ağdaki diğer oyuncularda poz için gözlemci client'ta `PlayerAnimationDriver.SetAiming` çağrılır, N2/N3.)
- [X] G3 — Islaklık, hastalık ve can mantığı (GDD'ye göre); HUD'un okuyacağı değerleri baştan tanımla. (PR #56. Kurallar #23. Mantık `Scripts/Gameplay/Health/` (`HealthMath`), ayarlar `Config/HealthConfig`. Test mankeni `WaterPistolTest`'te. Sunucuya ve HUD'a bağlama N3'te.)
- [X] G4 — Taş ve depo mantığı: su üretimi, taşın canı, basılı tutarak doldurma, bekleme süresi formülü. (PR #63; kural #25. Mantık `Scripts/Gameplay/Base/` (`StoneDepotMath`, `RespawnMath`), ayarlar `Config/StoneDepotConfig`. Doldurma E (`PlayerInputReader.InteractHeld`); R kalktı. Deneme sahnesi `WaterPistolTest` (küp taş/depo, `TestStoneDepot`). Namlu taraması #26 / PR #65: `AimGeometry.TryMuzzleSweep`. Sunucuya ve HUD'a bağlama N3'te.)
- [ ] G5 — Greybox harita (ProBuilder): 2 base + orta alan. ProBuilder paketini bu görevde ekle, önceden duyur.

**Enes — görsel, ses ve his** (branch: `feature/art-<konu>`; dokunduğu yerler: `Art/`, `Audio/`, UI prefab'ları, kendi test sahneleri `Scenes/Art*`)
- [X] A1 — Asset akışı denemesi (en fazla 1 hafta): su tabancası + karakter, görselden 3D'ye → Blender → Unity, takım rengi materyalle; lisans tablosunu doldur. Adım sürelerini not etme şartı ekip kararıyla kaldırıldı. Sonuçlar: `docs/assets.md` → A1 sonuçları. Yöntem kararı ekipçe verilecek.
- [X] A2 — Su efektleri: su akışı, sıçrama, ıslak karakterden damlama (Particle System, Shader Graph). Prefab'lar ve kullanımı: `docs/assets.md` → Su efektleri (A2). Oyuna bağlama N2 (atış, mermi, isabet) ve G3'te (ıslaklık).
- [X] A3 — HUD (uGUI): ıslaklık barı, can, su, yeniden doğma sayacı; önce sahte değerlerle, G3 sonrası gerçek değerlerle. HUD ve kullanımı: `docs/assets.md` → HUD (A3). Gerçek değerlere bağlama G3/N3'te (`PlayerHud.Set...`).
- [X] A4 — Sesler: atış, ıslanma (taş kırılması sesi ertelendi; prefab hazır, ses dosyası G4 sırasında eklenecek). Ses akışı ve kullanımı: `docs/assets.md` → Ses efektleri (A4). Atış ve ıslanma sesleri efekt prefab'larında, ek bağlama gerekmez.
- [X] A4b — Taş kırılma sesi: haritadaki herkesin duyduğu 2D duyuru sesi (`SFX_StoneBreak`). Ses geçici; değişince aynı adla klasöre koyup `Tools/Art/Create SFX` çalıştır. Oyuna bağlama G4/N3'te; olay bütün oyunculara gitmeli (`docs/assets.md` → Ses efektleri (A4)).
- [X] A3b — Taş kırıldı HUD uyarısı: "[Takım] takımının taşı kırıldı", taş kırılma sesiyle aynı anda (#21). Önce sahte değerle; gerçek olaya bağlama G4/N3'te. Ekranda görünen yazı "[Takım] takımının taşı yok edildi" ("kırıldı" değişti; #21 ve GDD ayrı docs branch'inde güncellenecek). Yapıldı: `PlayerHud.ShowStoneBroken(takımAdı, renk)`, ayrıntı `docs/assets.md` → HUD (A3).
- [X] A5 — Hortum: sırttaki tüpün altından tabancadaki süs haznenin kapağına, kodla çizilen boru ve iki ucunda kovan (#22). Tabanca modeli, namlu ve mermi çıkış noktası değişmedi. Kullanım ve ayarlar: `docs/assets.md` → Hortum (A5). Oyuna bağlama: oyuncu doğunca client'ta `WaterHose.Attach` (N2/N3).
- [ ] A6 — Taş ve depo görselleri (Enes, `feature/art-stone-depot`): takım renginde parlayan kristal taş (~2 m; canı azaldıkça %75/%50/%25'te çatlar, 0'da parçalanır), su seviyesi görünen yarı saydam depo tankı (~1,5 m, taban en fazla ~1–1,2 m, pivot ortada; doldurma menzili depo merkezinden 2 m), doldururken su akışı efekti ve sesi. Taşta takım sembolü; taş collider'ı modele yakın. Değerler `StoneDepotMath.StoneHealthNormalized` / `DepotFillNormalized` (0–1). Parçalanma #21'deki ses ve HUD uyarısıyla aynı anda. Küplerin yerine prefab'ları Süleyman koyar.

#### Sıra ve bağımlılıklar
- Hafta 1: N1 → N2 | G1 → G2 → G3 | A1 + A2
- Hafta 2: N3 → N4 | G4 → G5 | A3 → A4
- N3, G2–G4'e; A3, G3'e bağlı.
- M1 sonu: 3 kişi birlikte prototip maç oynar, `playtester` değerlendirir; "eğlenceli mi?" sorusunun cevabına göre M2 planlanır.

#### Çakışma kuralları
- Ağa bağlı (NetworkObject) prefab'ları sadece Ulaş ekler (`DefaultPrefabObjects.asset` çakışmasın diye).
- Ana sahneye sadece Süleyman dokunur; diğerleri kendi test sahnelerinde çalışır.
- `Game/Packages/manifest.json` değişikliği (paket ekleme/kaldırma) önceden ekibe duyurulur.
- `ProjectSettings/` değişiklikleri duyurulur; aynı anda iki kişi proje ayarı değiştirmez.

#### Açık konular (netcode)
- **Ekip kararı, G5'ten önce:** Sunucu derlemesi şu an kamerasız ayrı bir sahne (`NetSpikeServer.unity`) kullanıyor; client'a özel nesneler (kamera) sunucuda "eksik script" uyarısı verdiği için. Bu geçici. Fish-Net sahneye yerleştirilmiş ağ nesnelerini sahne adıyla eşlediği için ilk gerçek harita sahnesinden önce kalıcı yönteme karar verilmeli: tek sahne + sunucu derlemesinde client'a özel nesneleri ayıklayan derleme adımı, ya da paylaşılan dünya sahnesi + ayrı başlatıcı sahne.
- **Ekip kararı:** Her derleme Unity'nin bazı ayar dosyalarını yeniden yazıyor (`Assets/Settings/*` URP, `GraphicsSettings`, `MultiplayerManager`, `ProjectSettings.asset`'te satır sırası, yeni `ProjectSettings/Packages/com.unity.dedicated-server/`). Şimdilik her derlemeden sonra geri alınıyor (`docs/workflow.md`); bir kez commit'lenip commit'lenmeyeceğine karar verilmeli.
- **M1 playtest'inde ayarlanacak:** Hızlı sağ-sol yön değişimlerinde rakibin ekranında küçük bir fazla gitme görülebiliyor (rakip için 1 tick tahmin). Seçenekler: tahmini kapatmak ya da rakip interpolasyonunu 2 tick'ten artırmak.
- **Ekip kararı (acil değil):** Paket kaybında sunucuda karakter o tick durur; sunucu son girdiyi birkaç tick tekrar kullanabilir. His ve hile yüzeyini etkilediği için birlikte karar verilmeli.

- [ ] Çekirdek döngü oynanabilir halde, placeholder grafiklerle
- [X] İki client'ın bağlandığı en basit multiplayer

### M2 — Vertical slice
- [ ] Oyunun küçük bir parçası, son kaliteye yakın haliyle
- Aday kapsam (M1 sonucuna göre netleşecek): 5 kat simetrik tam harita, 5 takım (Solo), silah parçaları ve silah rafı, su balonu ve diğer silahlar, silah düşürme, su çalma, sıcak/soğuk su, maç sonu ve daralan alan, gerçek asset'ler.

### M3 — Alpha / M4 — Beta / M5 — Yayın
[Vertical slice sonrası detaylandırılacak]
- [ ] M5: Steam'de yayından önce GitHub reposunu private yap (karar #20; ElevenLabs ses lisansı).
