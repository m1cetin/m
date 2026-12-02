using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace Cubora.Game
{
    /// İnternet bağlantısını gerçekten bir sunucuya ulaşarak kontrol eder.
    public class NetCheck : MonoBehaviour
    {
        const string Url = "https://clients3.google.com/generate_204";
        public bool Online { get; private set; }
        public bool Checking { get; private set; }

        public void Check(Action<bool> done = null) { if (!Checking) StartCoroutine(Run(done)); else if (done != null) StartCoroutine(Wait(done)); }

        IEnumerator Wait(Action<bool> done) { while (Checking) yield return null; done(Online); }

        IEnumerator Run(Action<bool> done)
        {
            Checking = true;
            bool ok = false;
            if (Application.internetReachability != NetworkReachability.NotReachable)
            {
                using (var req = UnityWebRequest.Head(Url))
                {
                    req.timeout = 6;
                    yield return req.SendWebRequest();
                    ok = req.result == UnityWebRequest.Result.Success && (req.responseCode == 204 || req.responseCode == 200);
                }
            }
            Online = ok; Checking = false;
            if (done != null) done(ok);
        }
    }
}
