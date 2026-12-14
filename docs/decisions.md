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
