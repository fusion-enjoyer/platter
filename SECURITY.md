# Security policy

**English** · [Türkçe](#güvenlik-politikası)

## Supported versions

Only the latest release (and the `main` branch) receives fixes.

## Reporting a vulnerability

Please **don't open a public issue** for a security problem. Use GitHub's private reporting instead: open the repository's **Security** tab and choose **Report a vulnerability**. Include what you found, how to reproduce it and which version you used.

You can expect a first answer within about a week. Platter is a hobby project maintained by one person, so there is no formal service level.

## What counts

Platter runs on your computer with your permissions. It reads audio files you point it at, starts helper programs (`cdrecord`, `flac`) and writes to an optical drive. Examples of relevant problems: a crafted audio file or tag that makes the program run commands or write outside its temporary folder, or a way to make the helper-tool download accept an unverified file.

The helper tools are downloaded from their official sources and checked against pinned SHA-256 checksums (`tools/get-tools.ps1`). Vulnerabilities in the tools themselves should be reported to their own projects.

---

# Güvenlik politikası

## Desteklenen sürümler

Yalnızca son sürüm (ve `main` dalı) düzeltme alır.

## Açık bildirme

Güvenlik sorunları için lütfen **herkese açık issue açma**. Bunun yerine GitHub'ın özel bildirim özelliğini kullan: deponun **Security** sekmesini aç ve **Report a vulnerability**'yi seç. Ne bulduğunu, nasıl tekrarlanacağını ve hangi sürümü kullandığını yaz.

Yaklaşık bir hafta içinde ilk yanıtı bekleyebilirsin. Platter tek kişinin bakımını yaptığı bir hobi projesi, bu yüzden resmî bir hizmet süresi yok.

## Neler kapsamda

Platter bilgisayarında senin yetkilerinle çalışır. Gösterdiğin ses dosyalarını okur, yardımcı programları (`cdrecord`, `flac`) başlatır ve optik sürücüye yazar. İlgili sorunlara örnek: özel hazırlanmış bir ses dosyasının ya da etiketin programa komut çalıştırtması ya da geçici klasörü dışına yazdırması, ya da yardımcı araç indirmesinin doğrulanmamış bir dosyayı kabul etmesi.

Yardımcı araçlar resmî kaynaklarından indirilir ve sabitlenmiş SHA-256 özetleriyle kontrol edilir (`tools/get-tools.ps1`). Araçların kendi açıklarını kendi projelerine bildir.
