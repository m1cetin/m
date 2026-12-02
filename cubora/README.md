# CUBORA (Unity, ilk 5 bölüm)

Kaydırınca tahtadaki tüm küpler o yöne kayar. Aynı renkteki iki küp çarpışınca birleşir ve bir üst küpe dönüşür (2 → 4 → 8 → 16). Bölümün hedef küpünü, hamle sınırı dolmadan oluştur.

## Unity'de açma
1. Unity Hub'da **Unity 2022.3 LTS veya Unity 6** ile yeni bir **3D** projesi oluştur (Built-in ya da URP fark etmez).
2. Bu klasördeki `Assets/Scripts` klasörünü projenin `Assets` klasörüne kopyala.
3. Herhangi bir sahneyi aç ve **Play**'e bas. Oyun kendini kurar, sahneye bir şey eklemen gerekmez.
   - Editörde fareyle sürükleyerek ya da ok tuşlarıyla oynayabilirsin.
4. İstersen yuvarlak, kalın bir font ekle (örneğin ücretsiz "Fredoka"). Dosyayı `Assets/Resources/Fonts/Cubora.ttf` adıyla koyduğunda oyun onu otomatik kullanır.

## Android (.aab) çıktısı
- File → Build Settings → **Android** → Switch Platform
- Player Settings:
  - Default Orientation: **Portrait**
  - Package Name: `com.adın.cubora` (yayından sonra değiştirilemez)
  - Scripting Backend: **IL2CPP**, Target Architectures: **ARM64** (Play Store bunu zorunlu tutuyor)
- Build App Bundle (.aab) seçeneğini işaretle → Build

## Dosyalar
- `Core/Board.cs`: oyun kuralları (kayma, birleşme, geri alma). Unity'ye bağımlı değil.
- `Core/LevelData.cs`: 5 bölüm. Hepsinin çözülebildiği bir çözücüyle doğrulandı; en kısa çözümler 2, 2, 3, 4, 5 hamle.
- `Game/CuboraGame.cs`: sahne, kontrol, animasyon, arayüz, kayıt (PlayerPrefs).
- `Game/Visuals.cs`: kodla üretilen yuvarlak küpler, butonlar, yıldızlar.
- `Game/Sfx.cs`: kodla üretilen sesler. Ses ayarlardan açılıp kapatılabiliyor.

## Henüz yapılmayanlar
Kilit/anahtar ve ışınlanma noktaları, 5'ten sonraki bölümler, günlük bulmaca, arka plan müziği, AdMob, elmas/altın ve kostüm sistemi.
