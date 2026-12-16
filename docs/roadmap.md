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
- [ ] N1 — Fish-Net spike: lokal sunucu + 2 client, sunucu otoriter ve prediction'lı kapsül hareketi, Linux dedicated server derlemesi (FISHNET define'larının Server hedefinde de olduğunu kontrol et). Karar #12'nin kontrol noktası.
- [ ] N2 — Ağ üzerinden su mermisi: client sadece ateş girdisi gönderir; sunucu mermiyi oluşturur, atış hızı/su miktarını doğrular, isabeti hesaplar.
- [ ] N3 — Durum senkronizasyonu: ıslaklık, can, su, taşın canı, yeniden doğma (G2–G4 mantık sınıflarına bağlanır).
- [ ] N4 — Minimal maç akışı: bağlan → base'de doğ → rakibin taşı kırılıp rakip ölünce kazan.
- [ ] PlayMode test assembly'si (netcode testleri için) ve Networking assembly'sinin Fish-Net'le ilk gerçek derlemesi (N1 içinde).

**Süleyman — oynanış mantığı ve harita** (branch: `feature/gameplay-<konu>`; dokunduğu yerler: `Scripts/Gameplay/`, `Scripts/Client/` (kamera ve çevrimdışı deneme), `Config/`, `Tests/EditMode/`, ana sahne, `Scenes/MovementTest`)
- [X] G1 — Hareket ve üçüncü şahıs kamera: hareket hesabı saf C#, testli; Input System kontrolleri. (PR #16, #20, #25; kararlar #14–#16. Netcode bağlantı noktaları: `PlayerMovement.Step`, `PlayerInputReader.Sample()`, `LocalPlayer.Set/Clear`. Deneme sahnesi: `Scenes/MovementTest`.)
- [ ] G2 — Su tabancası mantığı: su miktarı, atış hızı, doldurma hızı (ScriptableObject).
- [ ] G3 — Islaklık, hastalık ve can mantığı (GDD'ye göre); HUD'un okuyacağı değerleri baştan tanımla.
- [ ] G4 — Taş ve depo mantığı: su üretimi, taşın canı, basılı tutarak doldurma, bekleme süresi formülü.
- [ ] G5 — Greybox harita (ProBuilder): 2 base + orta alan. ProBuilder paketini bu görevde ekle, önceden duyur.

**Enes — görsel, ses ve his** (branch: `feature/art-<konu>`; dokunduğu yerler: `Art/`, `Audio/`, UI prefab'ları, kendi test sahneleri `Scenes/Art*`)
- [X] A1 — Asset akışı denemesi (en fazla 1 hafta): su tabancası + karakter, görselden 3D'ye → Blender → Unity, takım rengi materyalle; lisans tablosunu doldur. Adım sürelerini not etme şartı ekip kararıyla kaldırıldı. Sonuçlar: `docs/assets.md` → A1 sonuçları. Yöntem kararı ekipçe verilecek.
- [X] A2 — Su efektleri: su akışı, sıçrama, ıslak karakterden damlama (Particle System, Shader Graph). Prefab'lar ve kullanımı: `docs/assets.md` → Su efektleri (A2). Oyuna bağlama N2 (atış, mermi, isabet) ve G3'te (ıslaklık).
- [ ] A3 — HUD (uGUI): ıslaklık barı, can, su, yeniden doğma sayacı; önce sahte değerlerle, G3 sonrası gerçek değerlerle.
- [ ] A4 — Sesler: atış, ıslanma, taş kırılması.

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

- [ ] Çekirdek döngü oynanabilir halde, placeholder grafiklerle
- [ ] İki client'ın bağlandığı en basit multiplayer

### M2 — Vertical slice
- [ ] Oyunun küçük bir parçası, son kaliteye yakın haliyle
- Aday kapsam (M1 sonucuna göre netleşecek): 5 kat simetrik tam harita, 5 takım (Solo), silah parçaları ve silah rafı, su balonu ve diğer silahlar, silah düşürme, su çalma, sıcak/soğuk su, maç sonu ve daralan alan, gerçek asset'ler.

### M3 — Alpha / M4 — Beta / M5 — Yayın
[Vertical slice sonrası detaylandırılacak]
