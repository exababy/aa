#!/bin/bash
# Özgün exe'den başlayıp bütün yamaları sırayla uygular ve yamali/ klasörüne yazar:
#   notlar.txt → Netgsm → paket fişinde IBAN → ADRES düğmesi → ürün kutularını sürükleyerek sıralama (root)
# Gerekli: .NET SDK 8. Kullanım: bash tools/notlar-yama/hepsi.sh
set -e; cd "$(dirname "$0")"; export DOTNET_CLI_TELEMETRY_OPTOUT=1
O="../../eski/NetCHIEF Smart.exe"; mkdir -p out/zincir
for p in helper netgsm iban adres sira patcher patcher2 patcher3 diff; do
  (cd $p && dotnet build -c Release -o ../out/$p 2>&1 | grep -E " error |[1-9][0-9]* Error" && exit 1 || true)
done
dotnet out/patcher/patcher.dll "$O" out/helper/helper.dll out/zincir/1.exe > /dev/null
dotnet out/patcher2/patcher2.dll out/zincir/1.exe out/netgsm/netgsmhelper.dll NetgsmYama MAINFORM InitializeComponent Baslat out/zincir/2.exe > /dev/null
dotnet out/patcher3/patcher3.dll out/zincir/2.exe out/iban/ibanhelper.dll IbanYama print_paket_hazirlik out/zincir/3.exe > /dev/null
dotnet out/patcher2/patcher2.dll out/zincir/3.exe out/adres/adreshelper.dll PaketAdresYama MAINFORM InitializeComponent Kur out/zincir/4.exe > /dev/null
dotnet out/patcher2/patcher2.dll out/zincir/4.exe out/sira/sirahelper.dll UrunSiraYama MAINFORM InitializeComponent Kur out/zincir/5.exe > /dev/null
cp out/zincir/5.exe "../../yamali/NetCHIEF Smart.exe"
dotnet out/diff/diff.dll "$O" "../../yamali/NetCHIEF Smart.exe"
