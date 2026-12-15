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

### 1. Stil rehberi
```
Art style guide sheet for a stylized low-poly 3D third-person multiplayer game about water gun battles. Bright, saturated, cheerful colors, simple flat shading with soft gradients, chunky rounded shapes, slightly exaggerated proportions, toy-like feel. Layout on a clean white background with labeled sections: a color palette row; five team color swatches (white, pink, green, red, yellow); water shown as bright translucent cyan with white highlights; one sample character; one sample toy water pistol; one glowing magical stone crystal; sample environment props (rocks, a small tree, a wooden crate, a water tank).
```

### 2. Karakter
```
Character concept for a stylized low-poly 3D game. Simplified humanoid figure, not a realistic human: rounded head with simple dot eyes and no other facial details, chunky torso, short sturdy arms and legs, mitten-like hands with a separate thumb, all limbs present. Wearing a simple tank top and shorts in plain light gray, sneakers. A-pose, front view, full body, orthographic, plain white background, flat even lighting, no shadows, no props, game asset concept.
```
Yan ve arka görünüş gerekirse sonuna şunu ekle: `character turnaround sheet showing front, side and back views, same character, same pose`

### 3. Su tabancası
```
Stylized low-poly toy water pistol, chunky plastic toy design, bright colors. Three clearly separate parts: a translucent cyan water tank on top, a grip handle, and a round refill cap on the tank. Short nozzle at the front. Side view, single object, plain white background, flat even lighting, no shadows, game asset concept.
```
Tank, kabza ve kapak ayrı parçalar olarak görünüyor; silah açma sistemindeki parçalarla birebir eşleşiyor.

### 4. Su taşı ve depo
```
Stylized low-poly magical stone crystal resting on a small rock pedestal, glowing softly with cyan light, small water droplets floating around it. Next to it, a chunky wooden and metal water tank with a visible water level window and a tap. Front three-quarter view, plain white background, flat even lighting, no shadows, game asset concept.
```

### 5. Ses efektleri (ses yapay zekası için)
```
Short toy water pistol squirt, plastic pump click followed by a quick water spray, cartoony, 0.5 seconds
```
```
Water balloon bursting on impact, rubbery pop and big splash, cartoony, 1 second
```
```
Magical crystal cracking and shattering, glassy crack, deep rumble, sparkling shards, 2 seconds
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
