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
