using UnityEngine;

namespace Cubora.Game
{
    /// Ses dosyası gerektirmeyen, kodla üretilen kısa efektler.
    public class Sfx : MonoBehaviour
    {
        AudioSource src, pitched;
        AudioClip swap, bad, match, special, win, click, fail, star;
        public static bool On { get => PlayerPrefs.GetInt("sound", 1) == 1; set { PlayerPrefs.SetInt("sound", value ? 1 : 0); PlayerPrefs.Save(); } }

        void Awake()
        {
            src = gameObject.AddComponent<AudioSource>();
            pitched = gameObject.AddComponent<AudioSource>();
            swap = Tone("swap", new[] { 392f, 523f }, 0.05f, 0.18f);
            bad = Tone("bad", new[] { 220f, 196f }, 0.07f, 0.22f);
            match = Tone("match", new[] { 660f, 880f }, 0.06f, 0.22f);
            special = Tone("special", new[] { 523f, 784f, 1047f, 1319f }, 0.05f, 0.25f);
            win = Tone("win", new[] { 523f, 659f, 784f, 1047f, 1319f }, 0.1f, 0.28f);
            click = Tone("click", new[] { 1046f }, 0.03f, 0.15f);
            fail = Tone("fail", new[] { 392f, 330f, 262f }, 0.14f, 0.25f);
            star = Tone("star", new[] { 1319f, 1568f }, 0.07f, 0.22f);
        }

        static AudioClip Tone(string name, float[] notes, float noteLen, float vol)
        {
            const int rate = 44100; int per = (int)(rate * noteLen);
            var data = new float[per * notes.Length];
            for (int n = 0; n < notes.Length; n++)
                for (int i = 0; i < per; i++)
                {
                    float t = i / (float)rate, env = Mathf.Exp(-5f * i / per) * Mathf.Min(1f, i / 200f);
                    data[n * per + i] = (Mathf.Sin(2 * Mathf.PI * notes[n] * t) * 0.8f + Mathf.Sin(4 * Mathf.PI * notes[n] * t) * 0.2f) * env * vol;
                }
            var c = AudioClip.Create(name, data.Length, 1, rate, false); c.SetData(data, 0); return c;
        }

        void Play(AudioClip c) { if (On) src.PlayOneShot(c); }
        public void Swap() => Play(swap);
        public void Bad() => Play(bad);
        public void Special() => Play(special);
        public void Win() => Play(win);
        public void Click() => Play(click);
        public void Fail() => Play(fail);
        public void Star() => Play(star);
        /// Kombo arttıkça ses incelir.
        public void Match(int combo) { if (!On) return; pitched.pitch = Mathf.Min(2f, 1f + (combo - 1) * 0.12f); pitched.PlayOneShot(match); }
    }
}
