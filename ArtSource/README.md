# ArtSource

Blender kaynak scriptleri burada durur. `Game/Assets` içine koymuyoruz, çünkü Unity `.blend` dosyasını import etmek için bilgisayarda Blender kurulu olmasını ister ve CI'da Blender yok. Unity'ye sadece scriptin ürettiği `.fbx` girer (`Game/Assets/_Project/Art/...`).

## Bir build scriptini çalıştırma
Komutlar repo kökünden çalıştırılır. Blender yolu bu makineye özeldir (Steam kurulumu); kendi bilgisayarına göre değiştir.
```bash
"C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" --background --factory-startup --python ArtSource/Weapons/WaterPistol/build_water_pistol.py
```
- Script her çalıştırmada aynı sonucu yeniden üretir; FBX'i elle düzenleme, scripti düzenle.
- Önizleme render'ı için sonuna `-- --render-dir <klasör>` ekle. Klasör repo dışında olmalı, script repo içindeki klasörü reddeder. FBX yolunu değiştirmek için `--fbx <yol>`.

## Sürüm notu
Steam'deki Blender kendiliğinden güncellenir. Her scriptin ilk satırlarında hangi Blender sürümü için yazıldığı belirtilir; script hata verirse önce sürümü kontrol et.

## İçerik
- `Weapons/WaterPistol/`: oyuncak su tabancası (Tank, Body, Grip, Cap, Muzzle)
- `Characters/Player/`: oyuncu karakteri, tek mesh (`Player`), 5 materyal slotu; takım rengi `M_TeamColor` slotundan verilir
