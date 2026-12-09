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

## Dizin yapısı

```
src/Core/       arayüzsüz mantık
src/Windows/    Windows arayüzü
assets/         logo
docs/           belgeler ve ekran görüntüleri
tools/          yardımcı betikler
```

## Yasal not

Platter'ı yalnızca sahibi olduğun ya da kopyalama iznin bulunan müziklerle kullan.

## Lisans

[MIT](LICENSE)
