# SAS Smart PWA

SAS Smart Suite (restoran adisyon / POS) için **Node.js tabanlı, mobil öncelikli PWA**. Garsonlar telefondan
masa seçip sipariş girer; uygulama SAS sunucusunun mobil API'sine (`SASncps`) bir Express ara katmanı
üzerinden bağlanır.

```
[ Telefon / PWA ] → HTTPS → [ Node.js (Express) proxy ] → HTTP → [ SAS sunucusu :8081 ]
```

## Özellikler

- Giriş (müşteri kodu / kullanıcı / şifre) → bölüm → masa → kategori → ürün → sepet → **sipariş kaydet**
- Açık adisyon detayı ve adisyon yazdırma
- **Bahçe / Salon ayrımı:** SAS'taki Salon masaları iki bölüme ayrılır (varsayılan: Bahçe = 1-15 ve 51, kalanı sıralı Salon)
- **Adisyon notu:** sepette masa geneli bir not (SaveSales `comm` parametresi)
- Masalarda Tümü / Dolu / Boş filtresi; menüde tüm kategorilerde ürün arama
- **Raporlar yalnızca kasiyere** görünür (yetki seviyesi 14'ün altı — orijinal uygulamadaki kural)
- **Ayarlar:** yazı büyüklüğü, kalınlığı ve yazı tipi (cihazda saklanır)
- **Yarım porsiyon:** SAS'ta ürün tipi 2 olan ürünlerde +½ düğmesi (0,5 / 1,5 porsiyon); kasiyer kategori bazında kapatabilir (adı "dürüm" içeren kategorilerde varsayılan kapalı)
- **Menü düzeni (kasiyer):** kasada kullanılmayan kategoriler ve ürünler (örn. "Kurye Bedeli") Ayarlar'dan gizlenir; listeler sunucuda `data/` klasöründe saklanır
- Raporlar: ödemeler ve satışlar (iş günü 06:00 başlangıcına göre)
- PWA: ana ekrana eklenebilir, uygulama kabuğu çevrimdışı açılır, açık/koyu tema
- `SasUsername` / `SasPasswd` header'ları yalnızca sunucuda tutulur; tarayıcıya gitmez
- Sipariş kaydında fiyat ve kullanıcı bilgisi istemciden değil sunucudan alınır

## Teknolojiler

- Sunucu: Node.js + Express (tek bağımlılık); oturumlar bellekte, HttpOnly çerezle
- Arayüz: çatı (framework) kullanmayan tek sayfa uygulama (`public/app.js`), service worker, yerel olarak
  sunulan Inter / Nunito yazı tipleri
- Test: Node'un yerleşik test çalıştırıcısı (`node:test`)

## Kurulum

Node.js 20.6+ gerekir.

```bash
npm install
cp .env.example .env      # SAS_HOST vb. değerleri düzenleyin
npm start                 # http://localhost:3000
```

Gerçek sunucu olmadan denemek için:

```bash
npm run demo              # kasiyer: demo / demo / demo — garson: demo / garson / garson
npm test                  # API testleri (demo verisiyle)
```

`npm run demo` ve `npm test` komutları ortam değişkenini `SAS_MOCK=1 node ...` biçiminde verir; bu yazım
Windows `cmd` altında çalışmaz. Windows'ta demo için `.env` dosyasına `SAS_MOCK=1` yazıp `npm start` kullanın.

## Ayarlar (`.env`)

| Değişken | Açıklama | Varsayılan |
|---|---|---|
| `SAS_HOST` | SAS sunucusunun IP / alan adı | — (zorunlu) |
| `SAS_PORT` | SAS portu | `8081` |
| `SAS_USERNAME`, `SAS_PASSWD` | SAS servisinin beklediği header değerleri | — |
| `PORT` | Bu uygulamanın portu | `3000` |
| `HOST` | Dinlenecek adres | `0.0.0.0` |
| `TRUST_PROXY` | HTTPS reverse proxy arkasındaysa `1` | kapalı |
| `SESSION_HOURS` | Oturum süresi | `12` |
| `SAS_TIMEOUT_MS` | SAS istek zaman aşımı | `8000` |
| `SAS_TABLE_COUNT` | Her bölümdeki masa sayısı (SAS yalnızca açık masaları gönderir; boşlar buna göre çizilir) | `72` |
| `SAS_BAHCE_TABLES` | Bahçe sayılacak masa numaraları; boş bırakılırsa ayrım yapılmaz | `1-15,51` |
| `SAS_REPORT_MAX_AUTH` | Raporları görebilen en yüksek yetki seviyesi | `13` |
| `SAS_LOGIN_USERS` | Giriş ekranında seçilebilecek kullanıcı adları, virgülle (örn. `Yalçın,Ahmet`) | boş |
| `DATA_DIR` | Gizli kategori / ürün listelerinin saklandığı klasör | `./data` |
| `SAS_MOCK` | `1` ise demo verisi kullanılır | kapalı |

## Fiş yazdırma

SAS sunucusu, sipariş kaydedildiğinde (`SaveSales`) fişi kendiliğinden basar. Orijinal mobil
uygulamada (APK) bunu kapatan bir parametre yoktur; kasadaki "Yazdırma !" kutusunun mobil
API'de karşılığı bulunmaz. Yazdırmadan kayıt için SAS Yazılım'ın sunucuya bir parametre eklemesi gerekir.

## Sürüm

Arayüz dosyaları sürümlü adresle yüklenir: `/app.js?v=1.2.0-ab12cd3`. İlk kısım `package.json` içindeki
`version`, ikinci kısım dosyalar değişince kendiliğinden değişen kısa koddur. Telefonlar sunucudaki sürüm
farklıysa kendini yeniler; sürüm Ayarlar ekranında görünür.

## Yayına alma notları

- **PWA kurulumu ve service worker için HTTPS şarttır** (localhost hariç). Uygulamayı
  nginx / Caddy gibi bir reverse proxy veya bir PaaS arkasında HTTPS ile yayınlayın ve
  `TRUST_PROXY=1` yapın (oturum çerezi `Secure` olur).
- Node sunucusu SAS sunucusuna (`SAS_HOST:8081`) ağ üzerinden erişebilmelidir.
- Oturumlar bellekte tutulur; sunucu yeniden başlarsa kullanıcılar tekrar giriş yapar.
  Tek süreç (instance) olarak çalıştırın.

## API (tarayıcı → Node)

| Yol | SAS action |
|---|---|
| `GET /api/version` | — (arayüz sürümü) |
| `GET /api/login-users` | — (`SAS_LOGIN_USERS` listesi) |
| `POST /api/login` `{cc, username, password}` | `Auth!` |
| `POST /api/logout`, `GET /api/me` | — (oturum) |
| `GET /api/branches` | `Branch!?Auth=22` |
| `GET /api/fields` | `Fields!` |
| `GET /api/tables?field=&part=` | `TableStatus!` |
| `GET /api/categories` | `MenuCat!` |
| `GET /api/products?cat=` | `Product!` |
| `POST /api/categories/:id/hidden` `{hidden}`, `POST /api/products/:id/hidden` `{hidden}` | — (kasiyer: menüde gizle / göster) |
| `POST /api/categories/:id/half` `{half}` | — (kasiyer: kategoride yarım porsiyon aç / kapa) |
| `POST /api/orders` `{fid, tid, sid, comm?, items:[{id, quantity, comment}]}` | `SaveSales!` |
| `GET /api/sales/:sid` | `SalesDetails!` |
| `POST /api/sales/:sid/print` | `SalesPrint!` |
| `GET /api/reports/{payments,sales}?start=YYYY-MM-DD&end=YYYY-MM-DD` | `Payments!` / `SalesReport!` |

`version`, `login-users` ve `login` dışındaki tüm yollar oturum ister. `categories` ve `products` yollarına
`?all=1` eklenirse gizli kayıtlar da döner (yalnızca kasiyer).

## Dosya yapısı

```
server.js         Express: oturum, doğrulama, /api rotaları, statik dosyalar
lib/sas.js        SAS istemcisi + yanıt zarfı / DTO dönüştürücüleri
lib/mock.js       Demo modu için sahte SAS sunucusu
public/           PWA (index.html, app.js, styles.css, sw.js, manifest, ikonlar, yazı tipleri)
test/             node:test ile API testleri
data/             Çalışırken oluşur (gizli kategori / ürün ve yarım porsiyon ayarları); git'e girmez
exe.md            Masaüstü NetCHIEF Smart POS programını Node.js ile yeniden yazmak için şartname (bu PWA'nın parçası değil)
eski/             Orijinal masaüstü programın dosyaları (exe, DLL'ler, config.ini, örnek rapor çıktıları); yalnızca başvuru için, PWA bunları kullanmaz
```
