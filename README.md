# Open Shortcut

Windows için **Shift + Shift** ile açılan radyal kısayol tekerleği. Tekerlek açıkken fareyle bir yöne gidip sol tıklayın; seçili işlem anında başlar. Uygulama sistem tepsisinde sessizce çalışır ve Windows ile birlikte otomatik başlar.

## İndirme

Hazır sürümü [Releases](https://github.com/0bera1/open-shortcuts/releases/latest) sayfasından indirebilirsiniz:

1. `OpenShortcut-v1.0.0-win-x64.exe` dosyasını indirin.
2. Çalıştırın; ilk açılışta ayarlar penceresi gelir ve uygulama sistem tepsisine yerleşir. Kurulum gerekmez (.NET 8 Desktop Runtime dahil paketlenmiştir, 64 bit Windows 10/11).
3. Masaüstünde kısayol isterseniz exe'ye sağ tık → **Kısayol oluştur** deyin. Windows ile birlikte başlatma varsayılan olarak açıktır (Ayarlar → Genel).

> Exe dijital olarak imzalı olmadığı için Windows SmartScreen ilk çalıştırmada "Windows bilgisayarınızı korudu" uyarısı gösterebilir; **Daha fazla bilgi** → **Yine de çalıştır** ile devam edebilirsiniz.

## Özellikler

- **Shift + Shift tetikleyicisi:** Shift tuşuna art arda iki kez basmak tekerleği açar. Eşik ayarlardan 250–700 ms arasında değiştirilebilir.
- **Dört yönlü tekerlek:** Merkezde o an seçili olan işlemin adı görünür.
- **Tam ekran koruması:** Ön plandaki pencere tam ekransa (oyunlar, videolar, tarayıcı tam ekranı) tekerlek açılmaz. Normal büyütülmüş pencereler engellenmez.
- **Açık/koyu tema, boyut, saydamlık, konum ve ipucu ayarları** canlı önizlemeyle birlikte.
- **Otomatik kayıt:** Değişiklikler anında uygulanır ve `%APPDATA%\OpenShortcut\settings.json` dosyasına kaydedilir.
- **Tek örnek:** Uygulama zaten çalışıyorsa ikinci kez açmak yalnızca ayarlar penceresini öne getirir.
- **Sistem tepsisi:** Tepsi simgesine sol tıklamak ayarları açar; sağ tık menüsünde **Ayarları aç** ve **Çıkış** bulunur.

## Varsayılan kısayollar

| Yön | İşlem |
| --- | --- |
| Yukarı | Görev Yöneticisi |
| Sağ | Varsayılan Tarayıcı |
| Aşağı | Bu Bilgisayar |
| Sol | Terminal |

Tekerlekte kullanılabilecek 16 işlem vardır: Varsayılan Tarayıcı, Terminal, Bu Bilgisayar, Görev Yöneticisi, Dosya Gezgini, Hesap Makinesi, Not Defteri, Komut İstemi, PowerShell, Paint, Ayarlar, Denetim Masası, Ekran Alıntısı, Geri Dönüşüm Kutusu, İndirilenler ve Belgeler.

## Kullanım

1. Uygulamayı açın (masaüstü kısayolu veya exe); yalnızca ayarlar penceresi açılır.
2. Herhangi bir uygulamadayken **Shift + Shift** yapın; tekerlek imlecin yanında (veya seçilen konumda) açılır.
3. Fareyle yukarı, sağa, aşağı veya sola gidin; merkezde seçili işlemin adı görünür.
4. **Sol tık:** seçili işlemi açar. **Sağ tık**, **orta tık**, **Esc** veya tekerleğin dışına tıklamak: kapatır.
5. Tekerlek açıkken **Shift + Shift** yapmak da tekerleği kapatır.

## Ayar sayfaları

- **Kısayollar:** Dört yön için işlem seçimi, yönleri varsayılana döndürme ve fareyle gezilebilen canlı önizleme.
- **Görünüm:** Açık/koyu tema, açılış konumu (imlecin yanında / ekranın ortasında), boyut (%50–%125), saydamlık (%65–%100) ve ipuçlarını gösterme.
- **Genel:** Windows ile birlikte başlatma, çift dokunma aralığı, tam ekran koruması bilgisi, ayar dosyası konumu, tüm ayarları sıfırlama.

## Çalıştırma ve dosya konumları

- İndirilen sürüm (Releases): `OpenShortcut-v1.0.0-win-x64.exe` — tek dosya, self-contained; .NET kurulumu gerektirmez.
- Yerel çıktılar: `dist\OpenShortcut.exe` (framework-dependent, .NET 8 Desktop Runtime gerektirir), `release\OpenShortcut.exe` (self-contained, sıkıştırılmış tek dosya).
- Windows ile başlatma: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` altında `OpenShortcut` değeri `"<exe yolu>" --background` olarak yazılır. Uygulama her açılışta bu değeri kendi konumuyla eşitler; ayarlardan kapatıldığında değer silinir.
- Ayarlar: `%APPDATA%\OpenShortcut\settings.json`
- Hata günlüğü (varsa): `%APPDATA%\OpenShortcut\errors.log`

## Geliştirme

Gereksinimler: Windows 10/11 ve .NET 8 SDK (veya daha yeni SDK).

```powershell
# Derleme
dotnet build OpenShortcut.csproj -c Release

# Geliştirme sırasında çalıştırma
dotnet run --project OpenShortcut.csproj

# Tek dosyalık yayın (framework-dependent, küçük)
dotnet publish OpenShortcut.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist

# Tek dosyalık yayın (self-contained, Release varlığı; .NET gerektirmez)
dotnet publish OpenShortcut.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o release
```

### Proje yapısı

```
Assets\        Uygulama simgesi (app.ico ve PNG türevleri)
Controls\      RadialMenuView (tekerlek çizimi), IconView, IconPool, IconData
Models\        AppSettings, ActionCatalog, ActionId, Direction, ShortcutAction
Services\      KeyboardHookService, FullscreenDetector, ActionLauncher,
               SettingsService, StartupService, TrayIconService
Themes\        Styles.xaml (renkler, tipler, özel denetim stilleri)
Views\         SettingsWindow, OverlayWindow
tools\IconGen\ Uygulama simgesini programla üreten ayrı araç
dist\          Framework-dependent yayın çıktısı (git dışı)
release\       Self-contained yayın çıktısı (git dışı)
```

### Teknoloji

- C# 12 / .NET 8, WPF (`net8.0-windows`)
- Sistem tepsisi için Windows Forms `NotifyIcon`
- Global Shift + Shift algılama için düşük seviyeli klavye kancası (`WH_KEYBOARD_LL`)
- Simge yolları: [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) (MIT)

## Lisans

Bu proje [MIT Lisansı](LICENSE) ile lisanslanmıştır. © 2026 0bera1

Üçüncü taraf bileşenlerin lisansları için [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) dosyasına bakın.
