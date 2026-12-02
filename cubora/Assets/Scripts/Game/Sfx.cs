using UnityEngine;

namespace Cubora.Game
{
    /// Ses dosyası gerektirmeyen, kodla üretilen kısa efektler.
    public class Sfx : MonoBehaviour
    {
        AudioSource src;
        AudioClip move, merge, win, click, fail;
        public static bool On { get => PlayerPrefs.GetInt("sound", 1) == 1; set { PlayerPrefs.SetInt("sound", value ? 1 : 0); PlayerPrefs.Save(); } }

        void Awake()
        {
            src = gameObject.AddComponent<AudioSource>();
            move = Tone("move", new[] { 220f }, 0.07f, 0.25f);
            merge = Tone("merge", new[] { 523f, 784f }, 0.09f, 0.3f);
            win = Tone("win", new[] { 523f, 659f, 784f, 1047f }, 0.11f, 0.3f);
            click = Tone("click", new[] { 880f }, 0.03f, 0.2f);
            fail = Tone("fail", new[] { 330f, 247f }, 0.15f, 0.3f);
        }

        static AudioClip Tone(string name, float[] notes, float noteLen, float vol)
        {
            const int rate = 44100; int per = (int)(rate * noteLen);
            var data = new float[per * notes.Length];
            for (int n = 0; n < notes.Length; n++)
                for (int i = 0; i < per; i++)
                {
                    float t = i / (float)rate, env = Mathf.Exp(-5f * i / per);
                    data[n * per + i] = Mathf.Sin(2 * Mathf.PI * notes[n] * t) * env * vol;
                }
            var c = AudioClip.Create(name, data.Length, 1, rate, false); c.SetData(data, 0); return c;
        }

        void Play(AudioClip c) { if (On) src.PlayOneShot(c); }
        public void Move() => Play(move);
        public void Merge() => Play(merge);
        public void Win() => Play(win);
        public void Click() => Play(click);
        public void Fail() => Play(fail);
    }
}
