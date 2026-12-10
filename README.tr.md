<p align="center"><img src="assets/logo.png" alt="Platter logosu" width="128"></p>

# Platter

[English](README.md) · **Türkçe**

Platter, bir albüm klasörünü ses CD'sine yazmak için yapılmış küçük ve tek işe yarayan bir araçtır. FLAC ya da WAV dosyalarının olduğu klasörü pencereye bırak, CD sürücünü seç, **Yaz**'a bas. Ortaya her CD çalarda çalan standart bir ses CD'si çıkar; çalar destekliyorsa şarkı isimleri de CD-Text olarak diskte bulunur.

> **Durum:** Windows sürümü çalışıyor; gerçek disklere yazdı ve bu diskler geri okunduğunda kaynak dosyalarla bit bit aynı çıktı. Henüz hazır paketlenmiş bir sürüm yok; aşağıdaki gibi kaynaktan derlenir. Linux planlanıyor.

<p align="center">
  <img src="docs/screenshots/tr-ready.png" alt="Albüm yüklenmiş ve sürücüde boş CD-R olan Platter" width="320">
  <img src="docs/screenshots/tr-options.png" alt="Seçenekler paneli açık Platter" width="320">
</p>

## Kullanım

1. Müziği pencereye bırak: albüm klasörünün tamamını ya da herhangi bir yerden tek tek dosyaları. Her bırakma listeye eklenir.
2. Listeyi düzenle: satırları sürükleyerek sırala (ya da Alt+Yukarı/Aşağı), × ya da Delete ile çıkar, şarkı adına çift tıklayarak (ya da F2) değiştir, **A-Z sırala** ile dosya adına göre diz.
3. Üstteki disk adını ve sanatçıyı kontrol et; etiketlerden ya da klasör adından dolar ve diske CD-Text olarak yazılır. `Sanatçı - Şarkı.wav` gibi dosya adları sanatçı ve şarkı olarak ayrılır.
4. Boş bir CD-R tak. Listenin altındaki çubuk, listenin diskin ne kadarını dolduracağını gösterir; sığmazsa kırmızı olur.
5. **Yaz**'a bas ve onayla. Platter parçaları hazırlar, diski yazar, kontrol için geri okur ve tepsiyi açar.

Onay vermeden hiçbir şey yazılmaz; onay penceresi neyin nereye yazılacağını açıkça söyler.

## Seçenekler

Sürücü listesinin üstündeki **Seçenekler**'e tıkla. Seçimlerin `%APPDATA%\Platter\settings.ini` dosyasında hatırlanır.

| Seçenek | Değerler | Varsayılan | Ne yapar |
|---|---|---|---|
| Yazma hızı | Otomatik, 4x, 8x, 10x, 16x, 24x | 10x | Yavaş yazma eski çalarlar için daha iyidir. |
| Parçalar arası | Yok, 2 saniye | Yok | "Yok", canlı albümlerde ve mix'lerde geçişleri kesintisiz tutar. |
| Dil | Windows dili, English, Türkçe | Windows dili | Arayüz dili. |
| Şarkı isimleri (CD-Text) | Açık, Kapalı | Açık | Gösteren çalarlar için albüm ve şarkı adlarını yazar. |
| Yazınca doğrula | Açık, Kapalı | Açık | Diskin tamamını geri okuyup dosyalarınla karşılaştırır (birkaç dakika). |
| Önce deneme yazması | Açık, Kapalı | Kapalı | Gerçek yazmadan önce lazer kapalı bir prova yapar; prova başarısız olursa disk boş kalır. |
| Bitince CD'yi çıkar | Açık, Kapalı | Açık | Sonunda tepsiyi açar. |

`Platter.exe "albüm\klasörü" --dry-run` her şeyi lazer kapalı prova eder ve hiçbir şey yazmaz.

## Nasıl çalışır

1. Platter klasördeki FLAC ve WAV dosyalarını bulur ve isme göre sıralar (2, 10'dan önce gelir).
2. Şarkı ve sanatçı adını FLAC etiketlerinden okur, yoksa dosya adını kullanır.
3. Her dosyanın 44.1 kHz / 16 bit stereo olduğunu ve albümün diske sığdığını kontrol eder.
4. Sürücüye takılı diskin boş bir CD-R olup olmadığını ve ne kadar yer olduğunu sorar.
5. Tek bir onaydan sonra dosyaları sade WAV'a çevirir, CD-Text içeren bir cue dosyası yazar ve diski disc-at-once kipinde yazar; bu kip diski kapatır, böylece her yerde çalar.
6. Doğrulama açıksa her ses sektörünü geri okur, sürücünün okuma kaymasını bulur ve diski dosyalarla bayt bayt karşılaştırır.

Yazma işini [cdrtools](https://cdrtools.sourceforge.net/)'un `cdrecord` aracı, FLAC çözmeyi [Xiph FLAC](https://xiph.org/flac/) araçları yapar. İkisi de bu depoda bulunmaz; `tools/get-tools.ps1` onları resmî kaynaklarından indirir ve SHA-256 özetlerini kontrol eder.

Ses CD'si megabayt değil dakika tutar: çalar sabit hızda sıkıştırılmamış ses ister (saniyede yaklaşık 176 KB). Bu yüzden 80 dakikalık bir CD-R, dosyaların ne kadar küçük olursa olsun 80 dakika alır.

## Henüz yok

Planlanan: MP3 ve M4A desteği, sonra Linux. Yol haritası [AGENTS.md](AGENTS.md) içinde.

## Derleme ve test (Windows)

SDK gerekmez; Windows'la gelen C# derleyicisi yeter.

```
powershell -File tools\get-tools.ps1
powershell -File tools\build.ps1
powershell -File tests\run-tests.ps1
```

- `get-tools.ps1`, `flac` ve `cdrecord`'u `tools\bin` klasörüne indirir.
- `build.ps1`, `dist\Platter.exe` dosyasını üretir (yaklaşık 75 KB). `dist` içinden çalıştır; araçları `tools\bin` içinde bulur.
- `run-tests.ps1`, programı derler ve yapay sesle testleri çalıştırır; sürücüne dokunmaz.

## Dizin yapısı

```
src/Core/       arayüzsüz mantık (ileride Linux sürümüyle ortak)
src/Windows/    Windows arayüzü, sürücü erişimi, yazma
assets/         logo
docs/           ekran görüntüleri
tools/          derleme ve yardımcı betikler
tests/          test betiği
```

## Bu proje hakkında

Platter tamamen bir yapay zekâ asistanı olan Claude ile yazıldı. Yazar, bir albümü CD'ye yazmak için tek ve basit bir araç istedi; büyük, karmaşık ve eskimiş yazma paketleriyle uğraşmak istemediği için bu araç ortaya çıktı.

Olduğu gibi yayınlanıyor. MIT lisansı altında dilediğin gibi kullanabilir, değiştirebilir ve fork'layabilirsin. Yazar, yapay zekâyla yazılmış kod tartışmalarıyla ilgilenmiyor; farklı olmasını istersen fork'la.

Katkılar memnuniyetle karşılanır: [CONTRIBUTING.md](CONTRIBUTING.md). Yapay zekâ kodlama ajanları [AGENTS.md](AGENTS.md) ile başlamalı. Güvenlik bildirimleri: [SECURITY.md](SECURITY.md). Değişiklikler: [CHANGELOG.md](CHANGELOG.md).

## Yasal not

Platter'ı yalnızca sahibi olduğun ya da kopyalama iznin bulunan müziklerle kullan.

## Lisans

[MIT](LICENSE)
