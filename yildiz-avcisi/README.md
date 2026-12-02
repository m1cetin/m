# Yıldız Avcısı

Basit, tek dokunuşlu bir mobil oyun. Parmağınla gemiyi sağa sola sürükle, kayalardan kaç, yıldızları topla. Kalpler can verir. Zaman geçtikçe oyun hızlanır, en yüksek skor telefonda saklanır.

- Tek dosya: `www/index.html` (HTML5 Canvas, harici dosya yok, internet gerekmez)
- Sesler kodla üretilir, telefon titreşimi destekleniyor
- Uygulama arka plana geçince oyun duraklar

## Bilgisayarda deneme
`www/index.html` dosyasını tarayıcıda aç. Fare ile sürükle ya da ok tuşlarını kullan.

## Android uygulamasına çevirme (Capacitor)
Gerekenler: Node.js, Android Studio.

```bash
cd yildiz-avcisi
npm install
npm run android:ekle      # android/ klasörünü oluşturur
npm run android:ac        # Android Studio'da açar
```
Oyunda değişiklik yaptıktan sonra: `npm run android:guncelle`.

Android Studio'da:
1. `capacitor.config.json` içindeki `appId`'yi kendine göre değiştir (örn. `com.mehmet.yildizavcisi`). **Yayınlandıktan sonra değiştirilemez.**
2. Uygulama ikonu: `res` klasörüne sağ tık → New → Image Asset (512×512 PNG'den üret).
3. Ekran yönünü dikeye sabitle: `AndroidManifest.xml` içindeki activity'ye `android:screenOrientation="portrait"` ekle.
4. **Build → Generate Signed App Bundle → Android App Bundle (.aab)**. Yeni bir keystore oluştur ve **dosyayı + şifreyi güvenli bir yere yedekle** (kaybedersen güncelleme yükleyemezsin; Play App Signing kullanmak bu riski azaltır).

## Play Store'a yükleme kontrol listesi
1. **Geliştirici hesabı:** play.google.com/console — tek seferlik 25 $. Kimlik doğrulaması istenir.
2. **Yeni kişisel hesaplarda kapalı test zorunlu:** Üretime çıkmadan önce en az 12 test kullanıcısı uygulamayı 14 gün boyunca yüklü tutmalı (kural güncellenebilir, Console'da kontrol et).
3. **Mağaza sayfası için hazırla:**
   - Uygulama adı (en fazla 30 karakter), kısa açıklama (80), uzun açıklama (4000)
   - İkon: 512×512 PNG
   - Öne çıkan görsel: 1024×500
   - En az 2 telefon ekran görüntüsü
4. **Gizlilik politikası URL'si:** Bu oyun veri toplamıyor; yine de bir sayfa gerekir (ücretsiz bir site/GitHub Pages yeter). Veri güvenliği formunda "veri toplanmıyor" seçilir.
5. **İçerik derecelendirmesi** anketi, **hedef kitle** (çocukları hedefliyorsan ek kurallar var), **reklam içeriyor mu** sorusu.
6. **Hedef API seviyesi:** Google'ın istediği güncel Android sürümünü hedeflemeli (Android Studio'nun güncel şablonu genelde uygundur).
7. .aab dosyasını önce **Dahili/Kapalı test**'e, sonra **Üretim**'e yükle. İnceleme genelde birkaç gün sürer.

## Para kazanma (isteğe bağlı)
- Reklam: AdMob (`@capacitor-community/admob` eklentisi). Eklersen veri güvenliği formunu ve gizlilik politikasını buna göre güncelle.
- Ücretli sürüm ya da uygulama içi satın alma da mümkün.

## Geliştirme fikirleri
- Kalkan / yavaşlatma gibi güçlendirmeler
- Farklı gemi renkleri (yıldızlarla açılan)
- Google Play Games skor tablosu
