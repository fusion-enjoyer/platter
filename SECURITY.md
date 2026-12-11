# Security policy

**English** · [Türkçe](#güvenlik-politikası)

## Supported versions

Only the latest release (and the `main` branch) receives fixes.

## Reporting a vulnerability

Please **don't open a public issue** for a security problem. Use GitHub's private reporting instead: open the repository's **Security** tab and choose **Report a vulnerability**. Include what you found, how to reproduce it and which version you used.

You can expect a first answer within about a week. Platter is a hobby project maintained by one person, so there is no formal service level.

## What counts

Platter runs on your computer with your permissions. It reads audio files you point it at, starts `cdrecord` (and `flac`, if it is installed) as separate programs and writes to an optical drive. Examples of relevant problems: a crafted audio file or tag that makes the program run commands or write outside its temporary folder, or a way to make Platter run a different `cdrecord` than the one it carries.

`cdrecord` and the Cygwin DLL it needs are built from source by this project's GitHub Actions and carried inside `Platter.exe`; each release attaches that exact source as `cdrecord-source.zip`. Platter unpacks them to `%LOCALAPPDATA%\Platter` and the first time it needs them in a session compares their SHA-256 with its own copy, rewriting any file that differs. `tools/get-tools.ps1`, used only for development, downloads its tools from their official sources and checks pinned SHA-256 checksums. Vulnerabilities in the tools themselves should be reported to their own projects.

---

# Güvenlik politikası

## Desteklenen sürümler

Yalnızca son sürüm (ve `main` dalı) düzeltme alır.

## Açık bildirme

Güvenlik sorunları için lütfen **herkese açık issue açma**. Bunun yerine GitHub'ın özel bildirim özelliğini kullan: deponun **Security** sekmesini aç ve **Report a vulnerability**'yi seç. Ne bulduğunu, nasıl tekrarlanacağını ve hangi sürümü kullandığını yaz.

Yaklaşık bir hafta içinde ilk yanıtı bekleyebilirsin. Platter tek kişinin bakımını yaptığı bir hobi projesi, bu yüzden resmî bir hizmet süresi yok.

## Neler kapsamda

Platter bilgisayarında senin yetkilerinle çalışır. Gösterdiğin ses dosyalarını okur, `cdrecord`'u (ve kuruluysa `flac`'ı) ayrı programlar olarak başlatır ve optik sürücüye yazar. İlgili sorunlara örnek: özel hazırlanmış bir ses dosyasının ya da etiketin programa komut çalıştırtması ya da geçici klasörü dışına yazdırması, ya da Platter'ın içinde taşıdığından başka bir `cdrecord` çalıştırmasının sağlanması.

`cdrecord` ve ihtiyaç duyduğu Cygwin DLL'i bu projenin GitHub Actions'ı tarafından kaynak koddan derlenir ve `Platter.exe`'nin içinde taşınır; her sürüm bu kaynağın aynısını `cdrecord-source.zip` olarak ekler. Platter bunları `%LOCALAPPDATA%\Platter` klasörüne açar ve her oturumda onlara ilk ihtiyaç duyduğunda SHA-256 özetlerini kendi kopyasıyla karşılaştırır, farklı olan dosyayı yeniden yazar. Yalnızca geliştirmede kullanılan `tools/get-tools.ps1` araçlarını resmî kaynaklarından indirir ve sabitlenmiş SHA-256 özetleriyle kontrol eder. Araçların kendi açıklarını kendi projelerine bildir.
