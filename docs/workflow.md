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

## Unity
- Sürüm: **6000.7.0f1** (Unity 6.7 LTS). Herkes tam olarak bu sürümü kullanır. Sürüm yükseltmesi ekip kararıdır, tek kişi yapmaz.
- Unity projesi repo kökünde değil, `Game/` klasöründedir.
- Proje ayarları (Edit → Project Settings → Editor): Version Control = Visible Meta Files, Asset Serialization = Force Text. Bunlar varsayılan; değiştirmeyin.
- Proje hiçbir Unity Cloud hesabına veya organizasyonuna bağlanmaz (Project Settings → Services'te bağlı görünüyorsa Unlink). Bağlanırsa `ProjectSettings.asset`'e kişisel hesap bilgisi girer ve dosya her açılışta değişir.
- Her dosyanın yanındaki `.meta` dosyası da commit'lenir. `.meta` olmadan dosyanın referansları bozulur.
- Bir sahne (`.unity`) üzerinde aynı anda tek kişi çalışır. Sistemler mümkün olduğunca ayrı prefab'larda tutulur.
- `Library/`, `Temp/`, `Logs/` gibi klasörler her bilgisayarda Unity tarafından üretilir ve repoya girmez.

### Kurulum (her bilgisayarda bir kez)
1. Unity Hub ile 6000.7.0f1 sürümünü kurun.
2. Git LFS'i kurun ve bir kez çalıştırın: `git lfs install`
3. Repo klasöründe Unity'nin merge aracını Git'e tanıtın. Unity'yi farklı bir yere kurduysanız yolu ona göre değiştirin (Unity Hub → Installs → sürümün yanındaki menü → Show in Explorer):
   ```bash
   git config merge.unityyamlmerge.name "Unity SmartMerge"
   git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
   git config merge.unityyamlmerge.recursive binary
   ```

## Asset'ler
- Görsel, ses ve model dosyaları Git LFS ile takip edilir.
- Binary dosyalar merge edilemez; aynı asset üzerinde aynı anda iki kişi çalışmaz.

## Merge çakışmaları
- Çakışmayı Claude'a çözdürebilirsiniz, ama çözümü commit'lemeden önce mutlaka okuyun.
- Emin olmadığınız bir çakışmada o kodu yazan kişiye sorun.

## Kişisel ayarlar
- Sadece kendi bilgisayarınızda geçerli olacak Claude Code ayarları `.claude/settings.local.json` dosyasına yazılır; bu dosya repoya girmez.
- `~/.claude/CLAUDE.md` içindeki kişisel talimatlarınızın bu projenin kurallarıyla çelişmediğinden emin olun.
