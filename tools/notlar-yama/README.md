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

- `iban/IbanYama.cs` — exe'nin yanındaki `iban.txt` içeriğini okur.
- `patcher3/Program.cs` — sınıfı exe'ye kopyalar ve `print_paket_hazirlik` yöntemlerindeki "SAS Smart Suite…"
  `DrawString` çağrısının metin, punto, stil ve sol boşluk değerlerini bu sınıftan geçirir.

```bash
dotnet build iban -c Release -o out/iban && dotnet build patcher3 -c Release -o out/patcher3
dotnet out/patcher3/patcher3.dll "yamali/NetCHIEF Smart.exe" out/iban/ibanhelper.dll IbanYama print_paket_hazirlik "cikti/NetCHIEF Smart.exe"
```

## Paket bölümünde ADRES düğmesi

- `adres/PaketAdresYama.cs` — ALARM düğmesinin yanına, yalnızca paket bölümlerinde görünen "ADRES" düğmesini ve
  telefon / adres penceresini ekler; müşteriyi `lmv_customer` tablosuna yazar ve seçili paket masasına atar.

```bash
dotnet build adres -c Release -o out/adres
dotnet out/patcher2/patcher2.dll "yamali/NetCHIEF Smart.exe" out/adres/adreshelper.dll PaketAdresYama MAINFORM InitializeComponent Kur "cikti/NetCHIEF Smart.exe"
```
