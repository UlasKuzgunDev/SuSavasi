# Çalışma Düzeni

Üç kişi aynı anda, her biri kendi Claude Code oturumunda çalışıyor. Bu dosya çakışmaları en aza indirmek için uyduğumuz kuralları anlatır.

## Git akışı
- `main` korumalı; kimse doğrudan push'lamaz. Her iş bir branch'te yapılır, pull request ile merge edilir.
- Branch protection'da şunlar açık olur: merge için PR zorunlu, testler (status checks) geçmeli, branch main'e göre güncel olmalı.
- Branch adları: `feature/<özellik>`, `fix/<hata>`, `docs/<konu>`.
- Netcode ve sunucu kodu içeren PR'ları teknik lider onaylar. Diğer PR'ları ekipten herhangi biri onaylayabilir.
- Branch'ler kısa ömürlüdür; bir iş bir iki günü geçecekse parçalara bölünür.
- Uzun süren bir branch'te her gün `git pull origin main` ile güncel kal.
- Commit, push ve merge işlemlerini her zaman insanlar yapar; Claude için bu komutlar `.claude/settings.json` ile yasaklı.

## Gizli bilgiler
Repo public; içine giren her şeyi, sonradan silinse bile git geçmişinde herkes görebilir.
- API anahtarı, şifre, token, sunucu IP'si ve bağlantı bilgisi asla commit'lenmez. Bunlar `.env` dosyasında durur, `.env` repoya girmez; repoda sadece değerleri boş bir `.env.example` bulunur.
- Yanlışlıkla gizli bir bilgi push'landıysa dosyayı silmek yetmez: o anahtarı veya şifreyi hemen değiştirin.
- Lisansı satın alınmış asset'lerin lisansı public repoda dağıtılmaya izin veriyor mu, eklemeden önce kontrol edin.

## Oturum düzeni
1. Oturumdan önce `main`'i pull'la.
2. Ekibe hangi özellik üzerinde çalışacağını ve kabaca hangi dosyalara dokunacağını yaz.
3. İki kişi aynı sisteme dokunacaksa paralel değil sırayla çalışır.
4. Oturum sonunda docs değişikliklerini bekletmeden PR'la ve merge et.

## Karar kaydı
- Kararlar feature branch'inde değil, güncel `main`'den açılan `docs/<konu>` branch'inde yazılır ve hemen merge edilir.
- Böylece herkesin Claude'u en güncel kararları görür ve kayıt numaraları çakışmaz.
- Ortak kararlar (konsept, tech stack, büyük mimari değişiklikler) tek oturumda, ekip birlikteyken alınır.

## Asset'ler
- Görsel, ses ve model dosyaları Git LFS ile takip edilir.
- Binary dosyalar merge edilemez; aynı asset üzerinde aynı anda iki kişi çalışmaz.

## Merge çakışmaları
- Çakışmayı Claude'a çözdürebilirsiniz, ama çözümü commit'lemeden önce mutlaka okuyun.
- Emin olmadığınız bir çakışmada o kodu yazan kişiye sorun.

## Kişisel ayarlar
- Sadece kendi bilgisayarınızda geçerli olacak Claude Code ayarları `.claude/settings.local.json` dosyasına yazılır; bu dosya repoya girmez.
- `~/.claude/CLAUDE.md` içindeki kişisel talimatlarınızın bu projenin kurallarıyla çelişmediğinden emin olun.
