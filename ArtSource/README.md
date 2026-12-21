# ArtSource

Blender kaynak scriptleri ve kaynak modeller burada durur. `Game/Assets` içine koymuyoruz, çünkü Unity `.blend` dosyasını import etmek için bilgisayarda Blender kurulu olmasını ister ve CI'da Blender yok. Unity'ye sadece scriptin ürettiği `.fbx` girer (`Game/Assets/_Project/Art/...`).

## Bir scripti çalıştırma
Komutlar repo kökünden çalıştırılır. Blender yolu bu makineye özeldir (Steam kurulumu); kendi bilgisayarına göre değiştir.
```bash
"C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" --background --factory-startup --python ArtSource/Weapons/WaterPistol/convert_water_pistol.py
```
- Script her çalıştırmada aynı sonucu yeniden üretir; FBX'i elle düzenleme, scripti düzenle.
- Önizleme render'ı için sonuna `-- --render-dir <klasör>` ekle. Klasör repo dışında olmalı, script repo içindeki klasörü reddeder. FBX yolunu değiştirmek için `--fbx <yol>`.

## Sürüm notu
Steam'deki Blender kendiliğinden güncellenir. Her scriptin ilk satırlarında hangi Blender sürümü için yazıldığı belirtilir; script hata verirse önce sürümü kontrol et.

## İçerik
- `Weapons/WaterPistol/`: oyuncak su tabancası. `AquaPop.glb`, GPT Astra ile üretilen kaynak modeldir (Git LFS ile takip edilir). `convert_water_pistol.py` bu modeli Blender'a alır, oyunun silah kurallarına uyarlar (Body, Tank, Cap, Muzzle; 0,31 m uzunluk; pivot elin tuttuğu yer; materyaller `M_TeamColor`, `M_PistolTank`, `M_PistolCap`, `M_PistolDetail`) ve FBX olarak dışa aktarır. Modeli değiştirmek için yeni `AquaPop.glb` koyup scripti yeniden çalıştır.
- `Characters/Player/`: oyuncu karakteri, tek mesh (`Player`), 5 materyal slotu; takım rengi `M_TeamColor` slotundan verilir
- `LookDev/WaterPistolHQ/`: deney. `SplashRush.glb` (GPT Astra, dokulu, 9252 tris) ve `convert_water_pistol_hq.py`. Script pivotu kabza üstüne koyar, `Muzzle` ekler, dokuları (BaseColor, Normal, MetallicSmoothness) `Art/LookDev/WaterPistolHQ/Textures/` altına PNG yazar ve FBX'i `Art/LookDev/WaterPistolHQ/` altına verir. Materyalleri Unity'de `Tools/Art/Create HQ Pistol (LookDev)` oluşturur.
