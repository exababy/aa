# notlar-yama

Eski `NetCHIEF Smart.exe` içindeki **Açıklama** penceresinin hazır not düğmelerini, exe'nin yanındaki
`notlar.txt` dosyasından okuyacak şekilde yamalar (kaynak kodu ve yeniden derleme gerekmez).

- `helper/NotlarYama.cs` — pencere açılırken çalışan kod (dosyayı okur, düğmeleri ızgaraya dizer).
- `patcher/Program.cs` — bu kodu Mono.Cecil ile exe'deki `ACIKLAMA` sınıfına kopyalar ve
  `InitializeComponent` sonuna çağrısını ekler.

```bash
dotnet build helper -c Release -o out/helper
dotnet build patcher -c Release -o out/patcher
dotnet out/patcher/patcher.dll "eski/NetCHIEF Smart.exe" out/helper/helper.dll "yamali/NetCHIEF Smart.exe"
```

## Netgsm çağrı kayıtları

- `netgsm/NetgsmYama.cs` — Netgsm Netsantral görüşme kayıtlarını (`api.netgsm.com.tr/netsantral/report`) düzenli
  aralıkla okur, gelen aramaları programın kendi veritabanı bağlantısıyla `lmv_calls` tablosuna yazar; Çağrı Merkezi
  ekranı bunları kendi koduyla listeler. Ayarlar exe'nin yanındaki `netgsm.ini` dosyasındadır.
- `patcher2/Program.cs` — yardımcı sınıfın tamamını exe'ye kopyalar ve `MAINFORM.InitializeComponent` sonuna
  `NetgsmYama.Baslat()` çağrısını ekler.

```bash
dotnet build netgsm -c Release -o out/netgsm
dotnet build patcher2 -c Release -o out/patcher2
dotnet out/patcher2/patcher2.dll "yamali/NetCHIEF Smart.exe" out/netgsm/netgsmhelper.dll NetgsmYama MAINFORM InitializeComponent Baslat "cikti/NetCHIEF Smart.exe"
```

## Paket fişinde IBAN

- `iban/IbanYama.cs` — exe'nin yanındaki `iban.txt` içeriğini okur ve "Şirket IBAN Bilgileri" başlığıyla çizer.
- `patcher3/Program.cs` — sınıfı exe'ye kopyalar; `print_paket_hazirlik` yöntemlerinde ürün başlığından önce
  `IbanYama.Ciz` çağrısını, kâğıt boyu hesabına `IbanYama.KagitBoyu` çağrısını ekler.

Dört yamanın tamamını özgün exe'den başlayarak uygulamak için: `hepsi.sh` (yollar betiğin içinde).

## Paket bölümünde ADRES düğmesi

- `adres/PaketAdresYama.cs` — ALARM düğmesinin yanına, yalnızca paket bölümlerinde görünen "ADRES" düğmesini ve
  telefon / adres penceresini ekler; müşteriyi `lmv_customer` tablosuna yazar ve seçili paket masasına atar.

```bash
dotnet build adres -c Release -o out/adres
dotnet out/patcher2/patcher2.dll "yamali/NetCHIEF Smart.exe" out/adres/adreshelper.dll PaketAdresYama MAINFORM InitializeComponent Kur "cikti/NetCHIEF Smart.exe"
```

## Ürün kutularını sürükleyerek sıralama (root)

- `sira/UrunSiraYama.cs` — `root` kullanıcısı için satış ekranındaki ürün kutularına sürükle-bırak ekler; yeni sırayı
  o gruptaki ürünlerin `pdasort` değerlerine yazar ve grubu programın kendi koduyla yeniden yükler.

## Hepsini uygulamak ve denetlemek

- `hepsi.sh` — özgün exe'den başlayıp bütün yamaları sırayla uygular, `yamali/` klasörüne yazar ve farkı listeler.
- `diff/` — özgün ve yamalı exe'yi yöntem yöntem karşılaştıran araç.
