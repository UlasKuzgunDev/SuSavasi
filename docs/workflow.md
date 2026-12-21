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
- Yerel oyuncuyu her zaman `LocalPlayer` ile bul (karar #16). `FindWithTag("Player")` kullanma: ağlı oyunda birden çok "Player" etiketli karakter olur ve rastgele biri döner; hata tek oyunculu denemede görünmez.

### Kurulum (her bilgisayarda bir kez)
1. Unity Hub ile 6000.7.0f1 sürümünü kurun.
2. Git LFS'i kurun ve bir kez çalıştırın: `git lfs install`
3. Repo klasöründe Unity'nin merge aracını Git'e tanıtın. Unity'yi farklı bir yere kurduysanız yolu ona göre değiştirin (Unity Hub → Installs → sürümün yanındaki menü → Show in Explorer):
   ```bash
   git config merge.unityyamlmerge.name "Unity SmartMerge"
   git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
   git config merge.unityyamlmerge.recursive binary
   ```
   - Unity başka bir diske kuruluysa (ör. `D:\unity\6000.7.0f1`) yolu ona göre yazın, ters bölü yerine `/` kullanın: `'D:/unity/6000.7.0f1/Editor/Data/Tools/UnityYAMLMerge.exe'`.
   - Linux'ta (Hub varsayılan konumu): `'$HOME/Unity/Hub/Editor/6000.7.0f1/Editor/Data/Tools/UnityYAMLMerge'` (uzantısız).
   - Kontrol: `git config --get merge.unityyamlmerge.driver` çıktısındaki dosya gerçekten var olmalı.
4. Unity'yi komut satırından çalıştırırken PowerShell'de `&` değil `Start-Process ... -Wait` kullanın; `&` Unity'nin bitmesini beklemez.

### Linux notları
- Unity Linux'ta resmi olarak yalnızca Ubuntu ve RHEL'i destekler. Arch ve Flatpak Unity Hub çalışıyor ama resmi destek dışında; editörde açıklanamayan bir hata olursa ilk şüpheli budur.
- Flatpak Hub'da Unity ayarları ve lisans `~/.var/app/com.unity.UnityHub/config/unity3d/` altında durur.
- Flatpak Hub kullanıyorsanız Unity'yi komut satırından (batchmode) doğrudan çalıştırmayın; lisansı göremez ve `No valid Unity Editor license found` hatasıyla (çıkış kodu 198) kapanır. Flatpak'in içinden çalıştırın:
  ```bash
  flatpak run --command=$HOME/Unity/Hub/Editor/6000.7.0f1/Editor/Unity com.unity.UnityHub \
    -batchmode -nographics -quit -projectPath <repo>/Game -logFile - > <gecici-klasor>/unity.log 2>&1
  ```
  - Flatpak'in kendine ait bir `/tmp`'si var; `-logFile /tmp/...` ile yazılan log dışarıdan görünmez. Logu `-logFile -` ile ekrana yazdırıp dosyaya yönlendirin. `-testResults` gibi dosya çıktıları için ev dizininizde, repo dışında bir klasör kullanın.
  - Log'daki `Access token is unavailable` ve `Failed to handshake` satırları zararsızdır; Unity ikinci lisans kanalına bağlanıp devam eder. Lisansın alındığını `Product: Unity Personal` satırından anlarsınız.
- Linux Dedicated Server modülü kuruluysa Unity her açılışta Linux IL2CPP araç zinciri paketlerini (`com.unity.toolchain.linux-x86_64-linux`, `com.unity.sdk.linux-*`, ~365 MB) `Game/Packages/manifest.json`'a kendiliğinden ekler. Bu paketleri commit'lemeyin: araç zinciri paketi bilgisayarın işletim sistemine özeldir ve diğer ekip üyelerinin projesinde gereksiz indirme ve sürekli değişen bir `manifest.json`'a yol açar. Otomatik eklemeyi kapatmak için bir kez çalıştırın:
  ```bash
  flatpak override --user --env=UNITY_DISABLE_LINUX_AUTO_TOOLCHAIN_INSTALLATION=1 com.unity.UnityHub
  ```
  - Bu değişken Unity'nin dokümanında değil, Linux derleme modülünün kodunda geçiyor; Unity sürümü yükseltilince hâlâ çalıştığını kontrol edin.
  - Flatpak kullanmıyorsanız aynı değişkeni kabuk profilinizde (`~/.zshrc`, `~/.bashrc`) `export` edin.
  - IL2CPP ile Linux derlemesi gerekirse (şu an Mono kullanıyoruz) bu paketler gerekir; o zaman ekipçe karar verilir.
  - Ayarı yaptıktan sonra Hub'ı tamamen kapatıp yeniden açın (`flatpak kill com.unity.UnityHub`); açık kalan Hub eski ortamla çalışır ve paketler yine eklenir.

### Sunucu ve client derlemesi (netcode test)
- Editörde `WaterWar → Networking → Build Linux Server` / `Build Linux Client`, ya da batchmode'da `-executeMethod WaterWar.Networking.Editor.NetBuild.BuildLinuxServer` (veya `BuildLinuxClient`). Çıktı `Builds/LinuxServer/`, `Builds/LinuxClient/` (gitignore'da); `-buildPath <klasör>` ile değiştirilebilir. Mono ile derlenir.
- Lokal test: `Builds/LinuxServer/NetSpikeServer.x86_64 -batchmode -nographics` ve iki ayrı terminalde `Builds/LinuxClient/NetSpikeClient.x86_64 -client -address 127.0.0.1`. Ek argümanlar: `-port <n>`, `-simlatency` (150 ms + %2 kayıp), `-netdebug` (saniyede bir oyuncu konumları, su/atış sayısı/bekleme süresi ve her mermi isabeti), `-fulltank` (sadece sunucuya verilir: oyuncular dolu haznelerle doğar; elle mermi denemesi içindir, varsayılan kapalıdır ve sunucunun kendi komut satırından başka hiçbir yerden etkilenmez).
- Her derleme Unity'nin bazı ayar dosyalarını yeniden yazar; commit'lemeden önce geri alın (ekip kararı bekliyor, bkz. `docs/roadmap.md` → Açık konular):
  ```bash
  git restore Game/Assets/Settings Game/ProjectSettings && rm -rf Game/ProjectSettings/Packages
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

## CI (GitHub Actions)
- `.github/workflows/tests.yml` her `main` hedefli pull request'te, `main`'e push'ta ve elle (Actions → Tests → Run workflow) çalışır. Unity 6000.7.0f1 ile Docker içinde EditMode testlerini koşar (GameCI `unity-test-runner`).
- İş adı **`EditMode Tests`**; branch protection'da zorunlu status check olarak bu seçilir. Testler kırmızıysa merge edilmez.
- Test sonuçları PR'daki check'te ve çalıştırmanın "Artifacts" bölümünde (`editmode-test-results`) görülür.
- Secret'lar repo ayarlarında durur (Settings → Secrets and variables → Actions): `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`. Değerleri asla commit'lenmez, loga yazılmaz.
- Fork'tan açılan PR'larda secret olmadığı için test işi lisans adımında başarısız olur. Bilerek atlatılmaz, çünkü GitHub atlanan işi "geçti" sayar. Böyle bir PR'ı ekipten biri kendi repo branch'inden yeniden açar.
- Lisans: CI, ekipten kimsenin kişisel hesabı olmayan ayrı bir **CI Unity hesabı** kullanır (2FA kapalı, e-postası doğrulanmış). Unity 6'da Personal lisans dosyası (`.ulf`) üretildiği bilgisayara bağlı olduğu için GitHub sunucusunda geçersizdir; GameCI bu durumda `UNITY_EMAIL` ve `UNITY_PASSWORD` ile giriş yapıp lisansı kendisi alır. `UNITY_LICENSE` secret'ı yine dolu tutulur (action bekliyor) ama asıl iş e-posta/şifreyle yapılır.
- CI "Unity rejected the account credentials" hatası verirse: CI hesabıyla tarayıcıdan (gizli pencere) giriş yapılabildiğini kontrol edin, sonra secret'ları kopyala-yapıştır yerine terminalden yeniden girin (`gh secret set UNITY_EMAIL -R UlasKuzgunDev/SuSavasi`, aynısı `UNITY_PASSWORD` için). Görünmez boşluk/satır sonu bu hatanın en sık sebebidir. Ayrıntılar: https://game.ci/docs/github/activation
- CI hesabının bilgileri sadece teknik liderde ve GitHub secret'larında durur; kimse Unity Hub'da bu hesapla çalışmaz.
- Unity sürümü değişirse (ekip kararı) `.github/workflows/tests.yml` içindeki `unityVersion` değeri `Game/ProjectSettings/ProjectVersion.txt` ile aynı tutulur. GameCI'ın o sürüm için Docker image'ı yayınlamış olması gerekir.
- Git LFS ücretsiz hesapta ayda 10 GiB bant genişliği verir. Workflow LFS nesnelerini ve `Game/Library` klasörünü cache'ler; yine de gereksiz yere çok sayıda büyük asset commit'lemeyin ve çalıştırmaları boşuna tekrarlamayın.
- Üçüncü taraf action'lar tam commit SHA'sına sabitlenmiştir (secret alırlar). Güncellerken SHA'yı ve yanındaki sürüm yorumunu birlikte değiştirin.
