<p align="center"><img src="assets/logo.png" alt="Platter logosu" width="128"></p>

# Platter

[English](README.md) · **Türkçe**

Platter, bir albüm klasörünü ses CD'sine yazmak için yapılmış küçük ve tek işe yarayan bir araçtır. FLAC ya da WAV dosyalarının olduğu klasörü pencereye bırak, CD sürücünü seç, **Yaz**'a bas. Ortaya her çalarda çalan standart bir ses CD'si çıkar; çalar destekliyorsa şarkı isimleri de CD-Text olarak diskte bulunur.

> **Durum:** erken geliştirme aşamasında. İlk Windows sürümü yapılıyor, Linux sonra gelecek. Henüz yayınlanmış bir sürüm yok.

## Hedefler

- Tek pencere, tek düğme. Proje dosyası ya da sihirbaz yok.
- Küçük ve taşınabilir: kurulum yok, arka planda çalışan bir şey yok.
- Her yerde çalması: standart, kapatılmış (finalize) ses CD'si.
- Yazmadan önce dürüst kontroller: biçim, toplam süre, boş disk.
- İsteğe bağlı, yazdıktan sonra diski geri okuyarak doğrulama.

## Planlanan seçenekler

| Seçenek | Değerler | Varsayılan |
|---|---|---|
| Yazma hızı | Otomatik / 4x / 8x / 10x / 16x | 10x |
| Şarkı isimleri (CD-Text) | Açık / Kapalı | Açık |
| Yazdıktan sonra doğrula | Açık / Kapalı | Açık |
| Önce deneme yazması (lazer kapalı) | Açık / Kapalı | Kapalı |
| Parçalar arası boşluk | Yok / 2 sn | Yok |
| Bitince CD'yi çıkar | Açık / Kapalı | Açık |
| Dil | English / Türkçe | Sistem dili |

## Nasıl çalışacak

1. Platter klasördeki ses dosyalarını bulur ve isme göre sıralar.
2. Şarkı ve sanatçı adını etiketlerden okur, yoksa dosya adını kullanır.
3. Her dosyanın 44.1 kHz / 16 bit stereo olduğunu ve toplam sürenin diske sığdığını kontrol eder.
4. Takılı diskin boş bir CD-R olduğunu kontrol eder.
5. Tek bir onaydan sonra dosyaları çözer, diski disc-at-once kipinde yazar ve kapatır.

Yazma işini [cdrtools](https://cdrtools.sourceforge.net/)'un `cdrecord` aracı, FLAC çözmeyi [Xiph FLAC](https://xiph.org/flac/) araçları yapar. İkisi de bu depoda bulunmaz; `tools/` altındaki bir betik onları resmi kaynaklarından getirecek.

## Derleme ve test (Windows)

SDK gerekmez; Windows'la gelen C# derleyicisi yeter.

```
powershell -File tools\get-tools.ps1
powershell -File tools\build.ps1
powershell -File tests\run-tests.ps1
```

- `get-tools.ps1`, `flac` ve `cdrecord`'u resmî kaynaklarından `tools\bin` klasörüne indirir ve SHA-256 özetlerini kontrol eder.
- `build.ps1`, `dist\Platter.exe` dosyasını üretir (yaklaşık 50 KB).
- `run-tests.ps1`, programı derler ve yapay sesle testleri çalıştırır; sürücüne dokunmaz.

Platter klasörü yükleyebiliyor, şarkı ve sanatçı adlarını okuyor, parçaları kontrol ediyor, CD sürücülerini listeliyor, sürücüdeki diskin boş olup olmadığını söylüyor ve albümü şarkı isimleriyle yazıyor. Seçenekler paneli henüz yapılmadı.

Hiçbir şey yazmadan denemek için `dist\Platter.exe "albüm\klasörü" --dry-run` çalıştır: tüm adımları lazer kapalı geçer ve diski boş bırakır.

## Dizin yapısı

```
src/Core/       arayüzsüz mantık
src/Windows/    Windows arayüzü
assets/         logo
docs/           belgeler ve ekran görüntüleri
tools/          yardımcı betikler
```

## Bu proje hakkında

Platter tamamen bir yapay zekâ asistanı olan Claude ile yazıldı. Yazar, bir albümü CD'ye yazmak için tek ve basit bir araç istedi; büyük, karmaşık ve eskimiş yazma paketleriyle uğraşmak istemediği için bu araç ortaya çıktı.

Olduğu gibi yayınlanıyor. MIT lisansı altında dilediğin gibi kullanabilir, değiştirebilir ve fork'layabilirsin. Yazar, yapay zekâyla yazılmış kod tartışmalarıyla ilgilenmiyor; farklı olmasını istersen fork'la.

Katkılar memnuniyetle karşılanır: [CONTRIBUTING.md](CONTRIBUTING.md). Yapay zekâ kodlama ajanları [AGENTS.md](AGENTS.md) ile başlamalı. Güvenlik bildirimleri: [SECURITY.md](SECURITY.md). Değişiklikler: [CHANGELOG.md](CHANGELOG.md).

## Yasal not

Platter'ı yalnızca sahibi olduğun ya da kopyalama iznin bulunan müziklerle kullan.

## Lisans

[MIT](LICENSE)
