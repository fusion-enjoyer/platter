<p align="center"><img src="assets/logo.png" alt="Platter logosu" width="128"></p>

# Platter

[English](README.md) · **Türkçe**

Platter, bir albüm klasörünü ses CD'sine yazmak için yapılmış küçük ve tek işe yarayan bir araçtır. Müzik klasörünü (FLAC, WAV, AIFF, MP3, M4A/AAC, ALAC, WMA, OGG/Opus) pencereye bırak, CD sürücünü seç, **Yaz**'a bas. Ortaya her CD çalarda çalan standart bir ses CD'si çıkar; çalar destekliyorsa şarkı isimleri de CD-Text olarak diskte bulunur.

> **Durum:** Windows 10 ve 11 için 0.2.3 sürümü; ihtiyaç duyduğu her şey tek bir dosyada. Gerçek disklere yazdı ve bu diskler geri okunduğunda kaynak dosyalarla bit bit aynı çıktı. Linux planlanıyor.

## İndir

`Platter.exe` dosyasını [son sürüm sayfasından](https://github.com/fusion-enjoyer/platter/releases/latest) indir ve çift tıkla; kurulum yok, başka bir şey indirmen de gerekmiyor. Diski yazan program (`cdrecord`) `Platter.exe`'nin içinde; Platter onu ilk kullanımda `%LOCALAPPDATA%\Platter` klasörüne açar.

Platter dijital olarak imzalı değil, bu yüzden Windows "bilinmeyen yayıncı" uyarısı verebilir: **Ek bilgi → Yine de çalıştır**'ı seç. Her sürümde indirdiğin dosyayı karşılaştırabileceğin bir `Platter.exe.sha256` dosyası da var.

<p align="center">
  <img src="docs/screenshots/tr-ready.png" alt="Albüm yüklenmiş Platter" width="320">
  <img src="docs/screenshots/tr-options.png" alt="Koyu görünümde, seçenekler paneli açık Platter" width="440">
</p>

## Kullanım

1. Müziği pencereye bırak: albüm klasörünün tamamını ya da herhangi bir yerden tek tek dosyaları. Her bırakma listeye eklenir.
2. Listeyi düzenle: bir satırı sürükle, diğerleri kayarak ona yer açar (ya da Alt+Yukarı/Aşağı), × ya da Delete ile çıkar, şarkı adına ya da sanatçıya çift tıklayarak (ya da F2) değiştir, Tab ile sonraki alana geç, **A-Z sırala** ile dosya adına göre diz ya da Şarkı, Sanatçı veya Süre başlığına tıklayarak o sütuna göre sırala (tekrar tıklayınca tersine döner).
3. Üstteki disk adını kontrol et; etiketlerden ya da klasör adından dolar ve diske CD-Text olarak yazılır. Her şarkının kendi sanatçısı var, böylece bir mix'te her şarkıya ayrı sanatçı yazılabilir; diskin genel sanatçısı otomatik belirlenir (ortak sanatçı ya da "Various Artists"). `Sanatçı - Şarkı.wav` gibi dosya adları sanatçı ve şarkı olarak ayrılır.
4. Boş bir CD-R tak. Listenin altındaki çubuk, listenin diskin ne kadarını dolduracağını gösterir; sığmazsa kırmızı olur. O zaman durum kartındaki **Sessizliği kırp**, her şarkının başındaki ve sonundaki sessizliği keser; çoğu zaman sığdırmaya yeter.
5. Tek bir şarkıyı kısaltmak için makasına tıkla: dalga formundaki turuncu tutamakları sürükle (ayrıntı için tekerlekle yakınlaştır, Shift+tekerlekle kaydır, çift tıklayınca şarkının tamamını gör; ya da başlangıcı ve bitişi yaz), başını ve sonunu dinle, **Sessizliği bul** ile tutamakları otomatik yerleştir, müziğin ortasından kestiysen 2 saniyelik yumuşak geçiş ekle. Dosyaların hiç değişmez; sadece diske yazılan ses kesilir.

   <p align="center"><img src="docs/screenshots/tr-trim.png" alt="İlk şarkının dalga formu, başlangıç ve bitiş tutamakları ve yumuşak geçişiyle kırpma paneli" width="560"></p>

6. **Yaz**'a bas ve onayla. Platter parçaları hazırlar, diski yazar, kontrol için geri okur ve tepsiyi açar.

Onay vermeden hiçbir şey yazılmaz; onay penceresi neyin nereye yazılacağını açıkça söyler. Çalışırken pencereyi kapatmak yazmayı da durdurur: deneme sırasında disk boş kalır, gerçek yazma sırasında disk kullanılamaz olur.

## Yazdırma geçmişi

Yazdığın her disk hatırlanır. **Yaz**'ın yanındaki saat düğmesi (ya da **Ctrl+H**) yazılan diskleri adı, tarihi ve saatiyle, en yenisi en üstte listeler; birine tıklayınca şarkılarını yazıldıkları sırayla, sanatçıları ve süreleriyle, diskin doğrulanıp doğrulanmadığıyla birlikte görürsün. **Bu listeyi geri yükle**, aynı dosyaları yazıldıkları şarkı adları, sanatçılar ve kesimlerle listeye geri koyar (taşınmış ya da silinmiş dosyalar dışarıda kalır ve sayısı söylenir); böylece aynı disk yeniden yazılabilir. **Geçmişten sil** bir diski unutturur. Geçmiş `%APPDATA%\Platter\history.txt` dosyasında tutulur; denemeler kaydedilmez.

## Seçenekler

**Yaz**'ın yanındaki dişli düğmeye tıkla; seçenekler sağda bir sütun olarak açılır. Bir ayarın ne yaptığını görmek için üstüne ya da yanındaki ⓘ simgesine gel. **F1** (ya da seçeneklerin ve kesme panelinin altındaki kısayollar düğmesi veya kesme paneli başlığındaki klavye simgesi) tüm klavye ve fare kısayollarını gösterir. Seçimlerin `%APPDATA%\Platter\settings.ini` dosyasında hatırlanır.

| Seçenek | Değerler | Varsayılan | Ne yapar |
|---|---|---|---|
| Diske yazma hızı | Otomatik, 4x, 8x, 10x, 16x, 24x | 10x | Yavaş yazma eski çalarlar için daha iyidir. |
| Parçalar arası geçiş süresi | 0 ile 5 saniye arası | 0 saniye | 0, canlı albümlerde ve mix'lerde geçişleri kesintisiz tutar. |
| Uygulama dili | English, Türkçe | Türkçe Windows'ta Türkçe, diğerlerinde English | Platter'ın düğme ve mesaj dili. |
| Şarkı isimleri (CD-Text) | Açık, Kapalı | Açık | Gösteren çalarlar için albüm ve şarkı adlarını yazar. |
| Yazınca doğrula | Açık, Kapalı | Açık | Diskin tamamını geri okuyup dosyalarınla karşılaştırır (birkaç dakika). |
| Önce deneme yazması | Açık, Kapalı | Kapalı | Gerçek yazmadan önce lazer kapalı bir prova yapar; prova başarısız olursa disk boş kalır, başarılı olursa şimdi yazılsın mı diye sorar. |
| Sonra sormadan yaz | Açık, Kapalı | Kapalı | Yalnızca deneme yazmasıyla: başarılı provadan sonra sormadan gerçek yazmaya geçer; bilgisayarın başında olmayacaksan aç. |
| Bitince CD'yi çıkar | Açık, Kapalı | Açık | Sonunda tepsiyi açar. |
| Görünüm | Açık, Koyu | Windows'un ayarına göre | Açık ya da koyu renkler. |

`Platter.exe "albüm\klasörü" --dry-run` her şeyi lazer kapalı prova eder ve hiçbir şey yazmaz.

## Formatlar

| Format | Okuyan | Notlar |
|---|---|---|
| FLAC, WAV, AIFF | Platter'ın kendisi; FLAC'ı Windows çözer (bit bit aynı) | Her yaygın örnekleme hızı, 8-32 bit, monodan 7.1'e |
| MP3, M4A/AAC, ALAC, WMA | Windows (Media Foundation) | Windows 10 ve 11'de yerleşik. Windows "N" sürümlerinde Microsoft'un Media Feature Pack'i gerekir |
| OGG Vorbis, Opus | Microsoft Store'daki "Web Media Extensions" kuruluysa Windows | Kurulu değilse Platter dosyayı okuyamadığını söyler |

Her şey yazmadan önce CD sesine (44.1 kHz, 16 bit, stereo) çevrilir. MP3 ya da M4A'dan yapılan CD, MP3 ya da M4A gibi çalar, daha iyi değil.

## Nasıl çalışır

1. Platter klasördeki müzik dosyalarını bulur ve isme göre sıralar (2, 10'dan önce gelir).
2. Şarkı ve sanatçı adını etiketlerden okur, yoksa dosya adını kullanır.
3. Her dosyanın okunabildiğini ve albümün diske sığdığını kontrol eder.
4. Sürücüye takılı diskin boş bir CD-R olup olmadığını ve ne kadar yer olduğunu sorar.
5. Tek bir onaydan sonra dosyaları çözer ve CD sesine çevirir (44.1 kHz, 16 bit, stereo: örnekleme hızı pencereli sinc filtresiyle değiştirilir, 16 bite inerken dither eklenir; zaten CD kalitesindeki dosyalar bit bit aynen kopyalanır), CD-Text içeren bir cue dosyası yazar ve diski disc-at-once kipinde yazar; bu kip diski kapatır, böylece her yerde çalar.
6. Doğrulama açıksa her ses sektörünü geri okur, sürücünün okuma kaymasını bulur ve diski dosyalarla bayt bayt karşılaştırır.

Yazma işini Jörg Schilling'in [cdrtools](https://sourceforge.net/projects/schilytools/) paketindeki `cdrecord` yapar. Bu projenin GitHub Actions'ı onu kaynağından, iki küçük düzeltmeyle (`tools/cdrecord-patches`: 64 bit Windows'ta sürücüye komut gönderme ve bazı CD çalarların atladığı boşluksuz parça başları) derler (`tools/build-cdrecord.sh`, Cygwin içinde) ve çalıştığı Cygwin DLL'iyle birlikte `Platter.exe`'nin içine koyar. cdrecord CDDL, Cygwin LGPL lisanslıdır; her sürümde ikisinin de birebir kaynağını, düzeltmeleri, lisanslarını ve derleme betiğini içeren bir `cdrecord-source.zip` vardır. Başka bir cdrecord derlemesi kullanmak için `PLATTER_TOOLS` ortam değişkenini onun klasörüne ayarla. FLAC'ı ve sıkıştırılmış formatları Windows'un kendisi çözer.

Ses CD'si megabayt değil dakika tutar: çalar sabit hızda sıkıştırılmamış ses ister (saniyede yaklaşık 176 KB). Bu yüzden 80 dakikalık bir CD-R, dosyaların ne kadar küçük olursa olsun 80 dakika alır.

## Henüz yok

Planlanan: Linux. Yol haritası [AGENTS.md](AGENTS.md) içinde.

## Derleme ve test (Windows)

SDK gerekmez; Windows'la gelen C# derleyicisi yeter.

```
powershell -File tools\get-tools.ps1
powershell -File tools\build.ps1
powershell -File tests\run-tests.ps1
```

- `get-tools.ps1`, geliştirme için `flac`'ı (yalnızca testlerde FLAC dosyası üretmek için) ve hazır bir `cdrecord`'u `tools\bin` klasörüne indirir.
- `build.ps1`, `dist\Platter.exe` dosyasını üretir. `tools\cdrecord` klasöründe `tools/build-cdrecord.sh`'ın derlediği dosyalar (ya da bir CI çalışmasının `cdrecord-windows` çıktısı) varsa exe'nin içine konur; yoksa cdrecord `tools\bin` içinde aranır.
- `run-tests.ps1`, programı derler ve yapay sesle testleri çalıştırır; sürücüne dokunmaz.

## Dizin yapısı

```
src/Core/       arayüzsüz mantık (ileride Linux sürümüyle ortak)
src/Windows/    Windows arayüzü, sürücü erişimi, yazma
assets/         logo
docs/           ekran görüntüleri, sürüm notları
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
