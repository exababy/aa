# Özgün exe'den başlayıp dört yamayı sırayla uygular: notlar → Netgsm → IBAN alt yazısı → ADRES düğmesi
set -e; cd "$(dirname "$0")"; export DOTNET_CLI_TELEMETRY_OPTOUT=1; O="/home/user/aa/eski/NetCHIEF Smart.exe"; T=out/zincir; rm -rf $T; mkdir -p $T
for p in helper netgsm iban adres; do (cd $p && dotnet build -c Release -o ../out/$p 2>&1 | grep -E " error |Error\(s\)" | grep -v "0 Error" || true); done
dotnet out/patcher/patcher.dll "$O" out/helper/helper.dll $T/1.exe | grep "bağlandı" || true
dotnet out/patcher2/patcher2.dll $T/1.exe out/netgsm/netgsmhelper.dll NetgsmYama MAINFORM InitializeComponent Baslat $T/2.exe | grep "bağlandı" || true
dotnet out/patcher3/patcher3.dll $T/2.exe out/iban/ibanhelper.dll IbanYama print_paket_hazirlik $T/3.exe | grep "bağlandı" || true
dotnet out/patcher2/patcher2.dll $T/3.exe out/adres/adreshelper.dll PaketAdresYama MAINFORM InitializeComponent Kur "$T/NetCHIEF Smart.exe" | grep "bağlandı" || true
rm $T/1.exe $T/2.exe $T/3.exe; dotnet out/diff/diff.dll "$O" "$T/NetCHIEF Smart.exe"
