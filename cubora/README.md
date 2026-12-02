# CUBORA (Unity, üçlü eşleştirme, 10 bölüm)

Yan yana gelen taşların yerini değiştir; aynı renkten 3 veya daha fazla taş dizilince patlar, üstteki taşlar düşer, zincirleme kombolar oluşur.

| Eşleşme | Oluşan özel taş | Etkisi |
|---|---|---|
| 4'lü | Roket | Bütün satırı ya da sütunu temizler |
| L veya T şekli | Bomba | Etrafındaki 3x3 alanı patlatır |
| 5'li | Renk küresi | Değiştirildiği renkteki tüm taşları temizler |
| İki özel taş yan yana | Daha büyük patlama | Örneğin iki renk küresi tüm tahtayı temizler |

Bölüm hedefleri: belirli renkte taş toplamak, buzları kırmak ya da puan yapmak. Hamle sayısı sınırlı. Hedef tamamlanınca kalan hamleler bonus puana dönüşür; 3 yıldız puana göre verilir.

**Reklamlar:**
- Kaybedince isteğe bağlı "reklam izle +5 hamle" seçeneği çıkar (her denemede bir kez).
- 3. bölümden sonra, iki bölümde bir ve en az 90 saniye arayla geçiş reklamı gösterilir.

**İnternet:** Bağlantı yoksa oyun açılmaz, "İnternet yok" ekranında bekler. Oyun sırasında bağlantı koparsa da durur.

## Unity'de açma
1. **Unity 2022.3 LTS** ile yeni bir **3D (Built-in)** projesi oluştur.
2. `cubora/Assets/Scripts` klasörünü projenin `Assets` klasörüne kopyala. Eski CUBORA dosyalarını (`Board.cs`, `LevelData.cs`, `CuboraGame.cs`) daha önce kopyaladıysan sil.
3. SampleScene'i aç ve **Play**'e bas.

İnternetsiz denemek istersen: Play sırasında Hierarchy'de **CUBORA** nesnesini seç ve **Match3Game** bileşenindeki **Require Internet** kutusunu kapat. Bu ayar oyunu kapatınca sıfırlanır, yayına giden sürümde açık kalır.

Editörde reklamlar siyah bir "TEST REKLAM" ekranı olarak görünür.

## Gerçek reklamlar (AdMob)
1. Google Mobile Ads Unity eklentisini indir ve projeye aktar (github.com/googleads/googleads-mobile-unity → Releases → .unitypackage).
2. **Assets → Google Mobile Ads → Settings** ekranında Android App ID olarak önce test kimliğini gir: `ca-app-pub-3940256099942544~3347511713`
3. **Player Settings → Scripting Define Symbols** alanına `GOOGLE_MOBILE_ADS` ekle.
4. Yayından önce `Game/Ads.cs` içindeki test reklam kimliklerini ve App ID'yi kendi AdMob kimliklerinle değiştir. Kendi reklamına kendin tıklama; hesabın kapatılabilir.

## Android (.aab)
- Build Settings → **Android** → Switch Platform.
- Player Settings:
  - **Portrait**
  - Package Name: `com.adın.cubora`
  - **IL2CPP** + **ARM64**
- **Build App Bundle** seçili olsun → Build.

## Dosyalar
- `Core/Match3.cs`: oyun kuralları (eşleşme, özel taşlar, düşme, karıştırma). Unity'den bağımsız.
- `Core/Level.cs`: 10 bölüm.
- `Game/Match3Game.cs`: tahta, kontrol, animasyonlar, arayüz, kayıt.
- `Game/Visuals.cs`: kodla üretilen şekiller, butonlar, yıldızlar.
- `Game/Ads.cs`: reklamlar.
- `Game/NetCheck.cs`: internet kontrolü.
- `Game/Sfx.cs`: sesler.

## Nasıl test edildi
- Kurallar bilgisayarın her bölümü yüzlerce kez oynadığı bir testle kontrol edildi. Tahta hiç boş kalmadı ya da kilitlenmedi, her hamle düzgün sayıldı.
- Basit test oyuncusunun kazanma oranı 1. bölümde ~%93, 10. bölümde ~%38. Gerçek oyuncular bu test oyuncusundan daha iyi oynar.
- Tüm kod Unity 2021.3 kütüphanelerine karşı hatasız derlendi. Oyun Unity editöründe hiç çalıştırılmadı.
- AdMob kısmı eklenti olmadan derlenemediği için test edilmedi.

## Henüz yok
Müzik, can sistemi, altın/elmas, günlük ödül, reklamsız satın alma (altyapısı hazır: `Ads.NoAds`), 10'dan sonraki bölümler.
