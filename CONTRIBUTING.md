# Contributing

**English** · [Türkçe](#katkı-vermek)

Thanks for wanting to help. Platter is deliberately small, so the most valuable contributions are bug reports, tests on different drives, and focused fixes.

## Before you start

- For anything bigger than a small fix, open an issue first so we can agree on the idea. Platter has a short [list of things it will not do](AGENTS.md#out-of-scope).
- Check [AGENTS.md](AGENTS.md): it describes the layout, the constraints (C# 5, no SDK, no dependencies, `Core` stays free of Windows-only code) and what was learned about the burning tools.

## Build and test

```
powershell -File tools\get-tools.ps1
powershell -File tests\run-tests.ps1
```

The second command builds the program and runs every test; it must end with `0 failed`.

## Making a change

1. Fork the repository and create a branch.
2. Keep the change focused: one idea per pull request.
3. Add or update a test when you change `src/Core`.
4. Every user-visible text goes through `L.S("English", "Türkçe")`. If you don't speak Turkish, write the English and say so in the pull request; it will be translated.
5. If users will notice the change, update `README.md`, `README.tr.md` and `CHANGELOG.md`.
6. Never commit music, binaries, personal paths or e-mail addresses.
7. Open the pull request and describe what changed and how you tested it. If you tested on real hardware, name the drive model and disc brand.

## About AI-assisted contributions

This project was itself written with an AI assistant, so you are welcome to use one too. You are responsible for what you submit: build it, run the tests, read the diff, and don't paste output you haven't understood.

## License

By contributing you agree that your work is released under the [MIT License](LICENSE).

---

# Katkı vermek

Yardım etmek istediğin için teşekkürler. Platter bilerek küçük tutuluyor; en değerli katkılar hata bildirimleri, farklı sürücülerde denemeler ve odaklı düzeltmeler.

## Başlamadan önce

- Küçük bir düzeltmeden büyük her şey için önce bir issue aç, fikirde anlaşalım. Platter'ın yapmayacağı şeylerin [kısa bir listesi](AGENTS.md#out-of-scope) var.
- [AGENTS.md](AGENTS.md) dosyasına bak: dizin yapısını, kısıtları (C# 5, SDK yok, bağımlılık yok, `Core` Windows'a özel kod içermez) ve yazma araçlarıyla ilgili öğrendiklerimizi anlatır.

## Derleme ve test

```
powershell -File tools\get-tools.ps1
powershell -File tests\run-tests.ps1
```

İkinci komut programı derler ve tüm testleri çalıştırır; `0 failed` ile bitmeli.

## Değişiklik yapmak

1. Depoyu fork'la ve bir dal aç.
2. Değişikliği odaklı tut: her pull request'te tek fikir.
3. `src/Core` içinde değişiklik yapıyorsan test ekle ya da güncelle.
4. Kullanıcının gördüğü her metin `L.S("English", "Türkçe")` üzerinden geçer. Türkçe bilmiyorsan İngilizcesini yaz ve pull request'te belirt; çevrilir.
5. Kullanıcı değişikliği fark edecekse `README.md`, `README.tr.md` ve `CHANGELOG.md` dosyalarını güncelle.
6. Müzik, çalıştırılabilir dosya, kişisel yol ya da e-posta adresi commit'leme.
7. Pull request'i aç; neyi değiştirdiğini ve nasıl denediğini yaz. Gerçek cihazda denediysen sürücü modelini ve disk markasını belirt.

## Yapay zekâ destekli katkılar

Bu proje de bir yapay zekâ asistanıyla yazıldı, sen de kullanabilirsin. Gönderdiğinden sen sorumlusun: derle, testleri çalıştır, değişikliği oku ve anlamadığın bir çıktıyı yapıştırma.

## Lisans

Katkı vererek çalışmanın [MIT Lisansı](LICENSE) ile yayınlanmasını kabul etmiş olursun.
