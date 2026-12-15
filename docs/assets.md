# Asset Rehberi

Görsel tarz ve kararlar için bkz. `gdd.md` (Art ve ses yönü) ve `decisions.md` #10.

## Akış
1. **Stil rehberi:** Görsel üreten yapay zekayla tek sayfalık rehber üret. Sonraki her üretimde bu sayfayı referans görsel olarak ver.
2. **Konsept görseli:** Asset'in tek, sade, düz arka planlı görselini üret.
3. **Görselden 3D'ye:** Görseli 3D üreten araçlara ver. Aynı görseli 2–3 araçta deneyip karşılaştır.
4. **Blender'da temizlik:** Poligonu düşür (Decimate), ölçeği ve pivot noktasını düzelt, dokuyu sadeleştir, gereksiz parçaları sil.
5. **Rig ve animasyon** (sadece karakter): Otomatik rig ve hazır insan animasyonları.
6. **Motora aktarma:** Dosya formatı ve klasör yapısı tech stack kararından sonra yazılacak.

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
