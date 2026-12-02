using System;
using UnityEngine;
#if GOOGLE_MOBILE_ADS
using GoogleMobileAds.Api;
#endif

namespace Cubora.Game
{
    /// Reklam yönetimi. Google Mobile Ads eklentisi kurulup "GOOGLE_MOBILE_ADS" tanımı eklenene kadar
    /// ekranda sahte "TEST REKLAM" gösterir; böylece oyun akışı editörde denenebilir.
    public class Ads : MonoBehaviour
    {
        // Google'ın herkese açık TEST kimlikleri. Yayından önce kendi AdMob kimliklerinle değiştir.
        public string interstitialId = "ca-app-pub-3940256099942544/1033173712";
        public string rewardedId = "ca-app-pub-3940256099942544/5224354917";

        [Tooltip("Bölüm aralarında en az kaç saniye geçmeden geçiş reklamı gösterilmez")]
        public float interstitialCooldown = 90f;
        [Tooltip("Bu bölümden önce geçiş reklamı gösterilmez")]
        public int firstInterstitialLevel = 3;

        public static bool NoAds { get => PlayerPrefs.GetInt("no_ads", 0) == 1; set { PlayerPrefs.SetInt("no_ads", value ? 1 : 0); PlayerPrefs.Save(); } }

        float lastInterstitial = -999f; int levelsSinceAd;
        public bool Showing { get; private set; }

        /// Bölüm bitince çağrılır; kurallara uyuyorsa geçiş reklamı gösterir.
        public void OnLevelFinished(int level, Action then)
        {
            levelsSinceAd++;
            bool show = !NoAds && level >= firstInterstitialLevel && levelsSinceAd >= 2 && Time.realtimeSinceStartup - lastInterstitial > interstitialCooldown;
            if (!show) { then(); return; }
            levelsSinceAd = 0; lastInterstitial = Time.realtimeSinceStartup;
            ShowInterstitial(then);
        }

#if GOOGLE_MOBILE_ADS
        InterstitialAd interstitial; RewardedAd rewarded;

        void Start()
        {
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.Initialize(_ => { LoadInterstitial(); LoadRewarded(); });
        }

        void LoadInterstitial()
        {
            if (interstitial != null) { interstitial.Destroy(); interstitial = null; }
            InterstitialAd.Load(interstitialId, new AdRequest(), (ad, err) => { if (err == null) interstitial = ad; });
        }

        void LoadRewarded()
        {
            if (rewarded != null) { rewarded.Destroy(); rewarded = null; }
            RewardedAd.Load(rewardedId, new AdRequest(), (ad, err) => { if (err == null) rewarded = ad; });
        }

        public bool RewardedReady => rewarded != null && rewarded.CanShowAd();

        void ShowInterstitial(Action then)
        {
            if (interstitial == null || !interstitial.CanShowAd()) { LoadInterstitial(); then(); return; }
            Showing = true;
            interstitial.OnAdFullScreenContentClosed += () => { Showing = false; LoadInterstitial(); then(); };
            interstitial.OnAdFullScreenContentFailed += _ => { Showing = false; LoadInterstitial(); then(); };
            interstitial.Show();
        }

        public void ShowRewarded(Action<bool> done)
        {
            if (!RewardedReady) { LoadRewarded(); done(false); return; }
            bool earned = false; Showing = true;
            rewarded.OnAdFullScreenContentClosed += () => { Showing = false; LoadRewarded(); done(earned); };
            rewarded.OnAdFullScreenContentFailed += _ => { Showing = false; LoadRewarded(); done(false); };
            rewarded.Show(_ => earned = true);
        }
#else
        // ---- Sahte reklam (editör ve eklentisiz derleme için) ----
        Action<bool> pending; float until; string label;
        public bool RewardedReady => true;

        void ShowInterstitial(Action then) { Fake("Geçiş reklamı (TEST)", 2f, _ => then()); }
        public void ShowRewarded(Action<bool> done) { Fake("Ödüllü reklam (TEST)", 3f, done); }

        void Fake(string text, float seconds, Action<bool> done) { Showing = true; label = text; until = Time.realtimeSinceStartup + seconds; pending = done; }

        void Update()
        {
            if (!Showing || Time.realtimeSinceStartup < until) return;
            Showing = false; var p = pending; pending = null; if (p != null) p(true);
        }

        void OnGUI()
        {
            if (!Showing) return;
            GUI.depth = -100;
            GUI.color = Color.black; GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
            var st = new GUIStyle(GUI.skin.label) { fontSize = Screen.width / 18, alignment = TextAnchor.MiddleCenter }; st.normal.textColor = Color.white;
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), label + "\n" + Mathf.CeilToInt(until - Time.realtimeSinceStartup), st);
        }
#endif
    }
}
