using System.Collections;
using System.Collections.Generic;
using Cubora.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Cubora.Game
{
    /// Oyunun tamamı: menü, bölüm haritası, 3D tahta, kaydırma kontrolü, animasyon, kayıt.
    /// Sahneye bir şey eklemen gerekmez; oyun açılınca kendini kurar.
    public class CuboraGame : MonoBehaviour
    {
        enum State { Menu, Levels, Settings, Playing, Animating, Won, Lost }

        [Header("Oynanış")]
        public float moveTime = 0.14f;
        public float minSwipePixels = 40f;

        [Header("Renkler")]
        public Color[] tierColors =
        {
            new Color(0.16f, 0.48f, 0.98f), // mavi   (2)
            new Color(0.98f, 0.78f, 0.12f), // sarı   (4)
            new Color(0.62f, 0.25f, 0.95f), // mor    (8)
            new Color(0.94f, 0.22f, 0.25f), // kırmızı(16)
            new Color(0.15f, 0.80f, 0.55f), // yeşil  (32)
        };
        public Color floorColor = new Color(0.78f, 0.76f, 0.80f);
        public Color wallColor = new Color(0.45f, 0.44f, 0.50f);
        public Color islandColor = new Color(0.50f, 0.42f, 0.38f);
        public Color background = new Color(0.10f, 0.14f, 0.38f);

        State state = State.Menu;
        LevelData level; Board board; Sfx sfx; Camera cam;
        Transform boardRoot, menuRoot, decorRoot;
        readonly Dictionary<int, GameObject> cubeViews = new Dictionary<int, GameObject>();
        readonly List<(Transform t, Vector3 spin, float bob, Vector3 home)> decor = new List<(Transform, Vector3, float, Vector3)>();
        int earnedStars; bool showHint; float stateTime;
        Vector2 pressPos; bool pressing;
        const float Pitch = 52f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindObjectOfType<CuboraGame>() == null) new GameObject("CUBORA").AddComponent<CuboraGame>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            sfx = gameObject.AddComponent<Sfx>();

            cam = Camera.main;
            if (cam == null) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; cam.gameObject.AddComponent<AudioListener>(); }
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = background;
            cam.orthographic = true; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100f;
            cam.transform.rotation = Quaternion.Euler(Pitch, 0f, 0f);
            cam.transform.position = cam.transform.rotation * new Vector3(0, 0, -30f);

            foreach (var l in FindObjectsOfType<Light>()) Destroy(l.gameObject);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.15f; sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.4f;
            sun.transform.rotation = Quaternion.Euler(58f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.78f);

            BuildDecor();
            BuildMenuCluster();
            SetState(State.Menu);
        }

        void SetState(State s) { state = s; stateTime = 0; if (menuRoot) menuRoot.gameObject.SetActive(s == State.Menu || s == State.Settings); }

        // ---------- 3D sahne ----------
        void BuildDecor()
        {
            decorRoot = new GameObject("Decor").transform;
            var rnd = new System.Random(3);
            for (int i = 0; i < 16; i++)
            {
                var c = tierColors[i % tierColors.Length] * 0.55f; c.a = 1;
                var t = Visuals.Block(c, 0.6f, decorRoot).transform;
                t.localScale = Vector3.one * (0.25f + (float)rnd.NextDouble() * 0.35f);
                var home = new Vector3((float)rnd.NextDouble() * 14f - 7f, -5f - (float)rnd.NextDouble() * 4f, (float)rnd.NextDouble() * 18f - 7f);
                t.position = home; t.rotation = Random.rotation;
                decor.Add((t, Random.onUnitSphere * 25f, (float)rnd.NextDouble() * 6f, home));
            }
        }

        void BuildMenuCluster()
        {
            menuRoot = new GameObject("MenuCubes").transform;
            menuRoot.position = new Vector3(0, 1.2f, 1.2f);
            Color[] cols = { tierColors[0], tierColors[1], tierColors[2], tierColors[1], tierColors[2], tierColors[0], tierColors[1], tierColors[2] };
            int k = 0;
            for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) for (int z = 0; z < 2; z++)
                    {
                        var t = Visuals.Block(cols[k++], 0.75f, menuRoot).transform;
                        t.localPosition = new Vector3(x - 0.5f, y - 0.5f, z - 0.5f) * 1.02f;
                        t.localScale = Vector3.one * 0.98f;
                    }
            menuRoot.localScale = Vector3.one * 1.3f;
        }

        static int Stars(int n) => PlayerPrefs.GetInt("stars_" + n, 0);
        static bool Unlocked(int n) => n == 1 || Stars(n - 1) > 0;
        static int Value(int tier) => 2 << tier; // 2, 4, 8, 16...

        void StartLevel(int n)
        {
            StopAllCoroutines();
            level = LevelData.All[n - 1];
            board = new Board(level);
            showHint = false;
            BuildBoard();
            SetState(State.Playing);
        }

        void ClearBoard() { if (boardRoot != null) Destroy(boardRoot.gameObject); boardRoot = null; cubeViews.Clear(); }

        void BuildBoard()
        {
            ClearBoard();
            boardRoot = new GameObject("Board").transform;
            var rnd = new System.Random(level.Number);

            // Havada duran ada
            var island = Visuals.Block(islandColor, 0.1f, boardRoot).transform;
            island.localScale = new Vector3(board.Width + 0.5f, 1.0f, board.Height + 0.5f);
            island.position = new Vector3(0, -0.75f, 0);
            var under = Visuals.Block(islandColor * 0.75f, 0.1f, boardRoot).transform;
            under.localScale = new Vector3(board.Width - 0.4f, 1.2f, board.Height - 0.4f);
            under.position = new Vector3(0, -1.6f, 0);

            for (int x = 0; x < board.Width; x++)
                for (int y = 0; y < board.Height; y++)
                {
                    bool wall = board.IsWall(x, y);
                    float shade = 0.92f + (float)rnd.NextDouble() * 0.12f;
                    var col = (wall ? wallColor : floorColor) * shade; col.a = 1;
                    var t = Visuals.Block(col, wall ? 0.15f : 0.25f, boardRoot).transform;
                    t.localScale = wall ? new Vector3(0.94f, 0.85f, 0.94f) : new Vector3(0.96f, 0.3f, 0.96f);
                    t.position = Cell(x, y) + Vector3.up * (wall ? 0.28f : -0.15f);
                }
            foreach (var c in board.Cubes) cubeViews[c.Id] = MakeCube(c);
            FrameCamera();
        }

        void FrameCamera()
        {
            float size = Mathf.Max(board.Width, board.Height);
            cam.orthographicSize = size * 0.78f / Mathf.Min(1f, cam.aspect * 1.25f);
            cam.transform.position = cam.transform.rotation * new Vector3(0, 0, -30f) + new Vector3(0, 0, -0.5f);
        }

        GameObject MakeCube(Cube c)
        {
            var go = Visuals.Block(TierColor(c.Tier), 0.8f, boardRoot);
            go.transform.localScale = Vector3.one * 0.8f;
            go.transform.position = Cell(c.X, c.Y) + Vector3.up * 0.4f;

            var label = new GameObject("Value").AddComponent<TextMesh>();
            label.transform.SetParent(go.transform, false);
            label.transform.localPosition = new Vector3(0, 0.505f, 0);
            label.transform.localRotation = Quaternion.Euler(90, 0, 0);
            label.font = Visuals.GetFont(); label.GetComponent<MeshRenderer>().material = label.font.material;
            label.fontSize = 96; label.characterSize = 0.06f; label.fontStyle = FontStyle.Bold;
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center; label.color = Color.white;
            label.text = Value(c.Tier).ToString();
            return go;
        }

        void Recolor(GameObject go, int tier)
        {
            go.GetComponent<MeshRenderer>().material.color = TierColor(tier);
            go.GetComponentInChildren<TextMesh>().text = Value(tier).ToString();
        }

        Color TierColor(int tier) => tierColors[Mathf.Clamp(tier, 0, tierColors.Length - 1)];
        Vector3 Cell(int x, int y) => new Vector3(x - (board.Width - 1) / 2f, 0, y - (board.Height - 1) / 2f);

        // ---------- Döngü ve girdi ----------
        void Update()
        {
            stateTime += Time.deltaTime;
            float time = Time.time;
            foreach (var d in decor)
            {
                d.t.Rotate(d.spin * Time.deltaTime, Space.World);
                d.t.position = d.home + Vector3.up * Mathf.Sin(time * 0.6f + d.bob) * 0.4f;
            }
            if (menuRoot.gameObject.activeSelf)
            {
                menuRoot.rotation = Quaternion.Euler(-20f + Mathf.Sin(time) * 4f, time * 30f, 0);
                cam.orthographicSize = 5.5f / Mathf.Min(1f, cam.aspect * 1.25f);
                cam.transform.position = cam.transform.rotation * new Vector3(0, 0, -30f);
            }

            if (state != State.Playing) { pressing = false; return; }
            if (KeyDir(out var kd)) { DoMove(kd); return; }

            if (PointerPressed(out var p)) { pressing = p.y > Screen.height * 0.16f && p.y < Screen.height * 0.8f; pressPos = p; }
            else if (pressing && PointerReleased(out var r))
            {
                pressing = false;
                var delta = r - pressPos;
                float threshold = Screen.dpi > 0 ? minSwipePixels * Screen.dpi / 160f : minSwipePixels;
                if (delta.magnitude >= threshold) DoMove(SwipeToDir(delta));
            }
        }

        /// Ekrandaki kaydırma yönünü kamera açısına göre tahta yönüne çevirir.
        Dir SwipeToDir(Vector2 d)
        {
            Vector2 sx = cam.WorldToScreenPoint(Vector3.right) - cam.WorldToScreenPoint(Vector3.zero);
            Vector2 sy = cam.WorldToScreenPoint(Vector3.forward) - cam.WorldToScreenPoint(Vector3.zero);
            float ax = Vector2.Dot(d, sx.normalized), ay = Vector2.Dot(d, sy.normalized);
            if (Mathf.Abs(ax) >= Mathf.Abs(ay)) return ax > 0 ? Dir.Right : Dir.Left;
            return ay > 0 ? Dir.Up : Dir.Down;
        }

#if ENABLE_INPUT_SYSTEM
        static bool PointerPressed(out Vector2 p) { var ptr = Pointer.current; p = ptr != null ? ptr.position.ReadValue() : Vector2.zero; return ptr != null && ptr.press.wasPressedThisFrame; }
        static bool PointerReleased(out Vector2 p) { var ptr = Pointer.current; p = ptr != null ? ptr.position.ReadValue() : Vector2.zero; return ptr != null && ptr.press.wasReleasedThisFrame; }
        static bool KeyDir(out Dir d)
        {
            var k = Keyboard.current; d = Dir.Up; if (k == null) return false;
            if (k.upArrowKey.wasPressedThisFrame) { d = Dir.Up; return true; }
            if (k.downArrowKey.wasPressedThisFrame) { d = Dir.Down; return true; }
            if (k.leftArrowKey.wasPressedThisFrame) { d = Dir.Left; return true; }
            if (k.rightArrowKey.wasPressedThisFrame) { d = Dir.Right; return true; }
            return false;
        }
#else
        static bool PointerPressed(out Vector2 p) { p = Input.mousePosition; return Input.GetMouseButtonDown(0); }
        static bool PointerReleased(out Vector2 p) { p = Input.mousePosition; return Input.GetMouseButtonUp(0); }
        static bool KeyDir(out Dir d)
        {
            d = Dir.Up;
            if (Input.GetKeyDown(KeyCode.UpArrow)) { d = Dir.Up; return true; }
            if (Input.GetKeyDown(KeyCode.DownArrow)) { d = Dir.Down; return true; }
            if (Input.GetKeyDown(KeyCode.LeftArrow)) { d = Dir.Left; return true; }
            if (Input.GetKeyDown(KeyCode.RightArrow)) { d = Dir.Right; return true; }
            return false;
        }
#endif

        // ---------- Hamle ve animasyon ----------
        void DoMove(Dir d)
        {
            var events = board.Move(d);
            if (events.Count == 0) return; // hiçbir küp kıpırdamadı, hamle sayılmaz
            StartCoroutine(Animate(events));
        }

        IEnumerator Animate(List<MoveEvent> events)
        {
            SetState(State.Animating);
            sfx.Move();
            var from = new Dictionary<int, Vector3>();
            foreach (var e in events) from[e.Id] = cubeViews[e.Id].transform.position;

            for (float t = 0; t < 1f; t += Time.deltaTime / moveTime)
            {
                float k = 1f - (1f - t) * (1f - t);
                foreach (var e in events)
                    cubeViews[e.Id].transform.position = Vector3.Lerp(from[e.Id], Cell(e.ToX, e.ToY) + Vector3.up * 0.4f, k);
                yield return null;
            }

            bool merged = false;
            foreach (var e in events)
            {
                var view = cubeViews[e.Id];
                view.transform.position = Cell(e.ToX, e.ToY) + Vector3.up * 0.4f;
                if (e.MergedIntoId < 0) continue;
                merged = true;
                Destroy(view); cubeViews.Remove(e.Id);
                var target = cubeViews[e.MergedIntoId];
                int tier = board.Cubes.Find(c => c.Id == e.MergedIntoId).Tier;
                Recolor(target, tier);
                StartCoroutine(Pop(target.transform));
                StartCoroutine(Burst(target.transform.position, TierColor(tier)));
            }
            if (merged) sfx.Merge();

            if (board.HasTier(level.TargetTier)) { yield return new WaitForSeconds(0.45f); Win(); }
            else if (board.MovesUsed >= level.MoveLimit) { yield return new WaitForSeconds(0.25f); sfx.Fail(); SetState(State.Lost); }
            else SetState(State.Playing);
        }

        IEnumerator Pop(Transform t)
        {
            for (float a = 0; a < 1f; a += Time.deltaTime / 0.3f)
            {
                if (t == null) yield break;
                t.localScale = Vector3.one * 0.8f * (1f + Mathf.Sin(a * Mathf.PI) * 0.35f);
                t.localRotation = Quaternion.Euler(0, Mathf.Sin(a * Mathf.PI) * 25f, 0);
                yield return null;
            }
            if (t != null) { t.localScale = Vector3.one * 0.8f; t.localRotation = Quaternion.identity; }
        }

        IEnumerator Burst(Vector3 pos, Color color)
        {
            var bits = new List<(Transform t, Vector3 v)>();
            for (int i = 0; i < 16; i++)
            {
                var c = i % 3 == 0 ? new Color(1f, 0.9f, 0.5f) : color;
                var b = Visuals.Block(c, 0.9f, boardRoot).transform; b.localScale = Vector3.one * 0.13f; b.position = pos;
                bits.Add((b, (Random.insideUnitSphere + Vector3.up * 1.2f) * 3.5f));
            }
            for (float a = 0; a < 1f; a += Time.deltaTime / 0.55f)
            {
                foreach (var (t, v) in bits)
                    if (t != null) { t.position += (v + Vector3.down * a * 6f) * Time.deltaTime; t.localScale = Vector3.one * 0.13f * (1f - a); t.Rotate(v * 40f * Time.deltaTime); }
                yield return null;
            }
            foreach (var (t, _) in bits) if (t != null) Destroy(t.gameObject);
        }

        void Win()
        {
            earnedStars = level.Stars(board.MovesUsed);
            if (earnedStars > Stars(level.Number)) { PlayerPrefs.SetInt("stars_" + level.Number, earnedStars); PlayerPrefs.Save(); }
            sfx.Win();
            SetState(State.Won);
        }

        void Undo()
        {
            if (!board.Undo()) return;
            StopAllCoroutines();
            BuildBoard();
            SetState(State.Playing);
        }

        void GoMenu() { StopAllCoroutines(); ClearBoard(); SetState(State.Menu); }
        void GoLevels() { StopAllCoroutines(); ClearBoard(); SetState(State.Levels); }

        // ---------- Arayüz ----------
        GUIStyle gold, blue, round, title, h1, txt, small, darkTxt;
        Texture2D panelTex, ribbonTex, starOn, starOff, dim, nodeGold, nodeLocked, dot;
        int stylesFor = -1;
        float U => Mathf.Min(Screen.width, Screen.height) / 100f;

        void Styles()
        {
            if (stylesFor == Screen.width * 10000 + Screen.height) return;
            stylesFor = Screen.width * 10000 + Screen.height;
            var f = Visuals.GetFont();
            GUIStyle Btn(Texture2D tex, Color text, float size)
            {
                var s = new GUIStyle { font = f, fontSize = Mathf.RoundToInt(U * size), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, border = new RectOffset(24, 24, 24, 24), richText = true };
                s.normal.background = s.hover.background = tex; s.active.background = tex;
                s.normal.textColor = s.hover.textColor = s.active.textColor = text;
                return s;
            }
            if (panelTex == null)
            {
                panelTex = Visuals.Rounded(new Color(0.16f, 0.22f, 0.52f, 0.95f), new Color(0.10f, 0.14f, 0.38f, 0.95f), new Color(0.35f, 0.48f, 0.95f), shadow: 0);
                ribbonTex = Visuals.Rounded(new Color(1f, 0.86f, 0.35f), new Color(0.96f, 0.62f, 0.12f), new Color(0.72f, 0.38f, 0.05f));
                starOn = Visuals.Star(new Color(1f, 0.78f, 0.15f), new Color(0.85f, 0.45f, 0.05f));
                starOff = Visuals.Star(new Color(0.18f, 0.22f, 0.42f), new Color(0.08f, 0.10f, 0.25f));
                dim = Visuals.Solid(new Color(0.03f, 0.05f, 0.18f, 0.72f));
                nodeGold = Visuals.Circle(new Color(0.30f, 0.55f, 1f), new Color(0.13f, 0.28f, 0.80f), new Color(1f, 0.78f, 0.2f));
                nodeLocked = Visuals.Circle(new Color(0.45f, 0.46f, 0.52f), new Color(0.30f, 0.31f, 0.36f), new Color(0.22f, 0.22f, 0.26f));
                dot = Visuals.Circle(new Color(1f, 0.9f, 0.6f, 0.8f), new Color(1f, 0.8f, 0.4f, 0.8f), new Color(1f, 0.8f, 0.4f, 0.8f), 32, 0);
            }
            gold = Btn(ribbonTex, new Color(0.40f, 0.20f, 0.02f), 5.5f);
            blue = Btn(Visuals.Rounded(new Color(0.36f, 0.60f, 1f), new Color(0.16f, 0.36f, 0.90f), new Color(0.08f, 0.18f, 0.55f)), Color.white, 4.2f);
            round = Btn(panelTex, Color.white, 4.2f);
            var lbl = new GUIStyle { font = f, alignment = TextAnchor.MiddleCenter, richText = true, wordWrap = true, fontStyle = FontStyle.Bold };
            lbl.normal.textColor = Color.white;
            title = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 17) };
            h1 = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 8) };
            txt = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 5) };
            small = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 3.8f) };
            darkTxt = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 5.5f) }; darkTxt.normal.textColor = new Color(0.40f, 0.20f, 0.02f);
        }

        bool Button(Rect r, string s, GUIStyle st) { if (GUI.Button(r, s, st)) { sfx.Click(); return true; } return false; }
        Rect C(float yFrac, float w, float h) => new Rect((Screen.width - w * U) / 2f, yFrac * Screen.height, w * U, h * U);
        static void Shadowed(Rect r, string s, GUIStyle st)
        {
            var c = st.normal.textColor; st.normal.textColor = new Color(0.02f, 0.04f, 0.18f, 0.7f);
            GUI.Label(new Rect(r.x + 3, r.y + 4, r.width, r.height), s, st);
            st.normal.textColor = c; GUI.Label(r, s, st);
        }
        void StarsRow(float cx, float y, float size, int count, float pop = 1f)
        {
            for (int i = 0; i < 3; i++)
            {
                float s = size * (i == 1 ? 1.2f : 1f) * (i < count ? pop : 1f);
                var r = new Rect(cx + (i - 1) * size * 1.15f - s / 2f, y - (i == 1 ? size * 0.25f : 0) + (size - s) / 2f, s, s);
                GUI.DrawTexture(r, i < count ? starOn : starOff);
            }
        }

        void OnGUI()
        {
            Styles();
            float W = Screen.width, H = Screen.height;
            switch (state)
            {
                case State.Menu:
                    Shadowed(new Rect(0, H * 0.50f, W, U * 22), "CUB<color=#FFC43A>ORA</color>", title);
                    Shadowed(new Rect(0, H * 0.50f + U * 19, W, U * 8), "Bir hamle her şeyi değiştirebilir!", txt);
                    if (Button(C(0.68f, 66, 15), "OYNA", gold)) { int n = 1; while (n < LevelData.All.Length && Unlocked(n + 1)) n++; StartLevel(n); }
                    if (Button(C(0.68f + U * 18 / H, 66, 12), "Bölümler", blue)) GoLevels();
                    if (Button(C(0.68f + U * 33 / H, 66, 12), "Ayarlar", blue)) SetState(State.Settings);
                    break;

                case State.Settings:
                    GUI.DrawTexture(new Rect(0, 0, W, H), dim);
                    GUI.Box(C(0.3f, 80, 60), GUIContent.none, round);
                    Shadowed(new Rect(0, H * 0.3f + U * 5, W, U * 12), "Ayarlar", h1);
                    if (Button(C(0.3f + U * 22 / H, 62, 12), "Ses: " + (Sfx.On ? "Açık" : "Kapalı"), blue)) Sfx.On = !Sfx.On;
                    if (Button(C(0.3f + U * 40 / H, 62, 13), "Tamam", gold)) SetState(State.Menu);
                    break;

                case State.Levels: LevelMap(W, H); break;

                case State.Playing: case State.Animating: case State.Won: case State.Lost:
                    Hud(W, H);
                    if (state == State.Won) WinPanel(W, H);
                    if (state == State.Lost) LosePanel(W, H);
                    break;
            }
        }

        void Hud(float W, float H)
        {
            GUI.enabled = state == State.Playing;
            float top = U * 6;
            Shadowed(new Rect(0, top, W, U * 9), "Seviye " + level.Number, h1);
            StarsRow(W / 2, top + U * 11, U * 8, level.Stars(board.MovesUsed));
            if (Button(new Rect(W - U * 16, top, U * 12, U * 12), "II", blue)) GoMenu();

            float py = top + U * 23, pw = U * 30, ph = U * 17;
            GUI.Box(new Rect(U * 6, py, pw, ph), GUIContent.none, round);
            GUI.Label(new Rect(U * 6, py + U * 1.5f, pw, U * 6), "Hamle", small);
            GUI.Label(new Rect(U * 6, py + U * 7, pw, U * 9), (level.MoveLimit - board.MovesUsed).ToString(), h1);
            GUI.Box(new Rect(W - U * 6 - pw, py, pw, ph), GUIContent.none, round);
            GUI.Label(new Rect(W - U * 6 - pw, py + U * 1.5f, pw, U * 6), "Hedef", small);
            var hx = W - U * 6 - pw + U * 5;
            var prev = GUI.color; GUI.color = TierColor(level.TargetTier);
            GUI.DrawTexture(new Rect(hx, py + U * 8, U * 7, U * 7), Texture2D.whiteTexture); GUI.color = prev;
            GUI.Label(new Rect(hx + U * 8, py + U * 7, pw - U * 13, U * 9), Value(level.TargetTier).ToString(), h1);

            if (showHint)
            {
                var hr = new Rect(U * 6, H - U * 42, W - U * 12, U * 16);
                GUI.Box(hr, GUIContent.none, round);
                GUI.Label(hr, "Çözüm: " + SolutionText(), txt);
            }
            float by = H - U * 22, bw = U * 26;
            if (Button(new Rect(W / 2 - bw * 1.5f - U * 4, by, bw, U * 14), "Geri Al", blue)) Undo();
            if (Button(new Rect(W / 2 - bw / 2, by, bw, U * 14), "İpucu", blue)) showHint = !showHint;
            if (Button(new Rect(W / 2 + bw / 2 + U * 4, by, bw, U * 14), "Baştan", blue)) StartLevel(level.Number);
            GUI.enabled = true;
        }

        void WinPanel(float W, float H)
        {
            GUI.DrawTexture(new Rect(0, 0, W, H), dim);
            float pop = Mathf.Clamp01(stateTime * 3f);
            float pulse = 1f + Mathf.Sin(stateTime * 4f) * 0.04f;
            var c = GUI.color; GUI.color = new Color(1, 1, 1, pop);
            Shadowed(new Rect(0, H * 0.16f, W, U * 22), "<color=#FFC43A>Harika!</color>", title);
            StarsRow(W / 2, H * 0.16f + U * 30, U * 20 * pop, earnedStars, pulse);
            GUI.Box(C(0.16f + U * 56 / H, 86, 16), GUIContent.none, gold);
            GUI.Label(C(0.16f + U * 56 / H, 86, 15), "Bölüm Tamamlandı!", darkTxt);
            Shadowed(new Rect(0, H * 0.16f + U * 76, W, U * 8), $"{board.MovesUsed} hamle  •  en iyi {level.BestMoves}", txt);
            GUI.color = c;

            bool hasNext = level.Number < LevelData.All.Length;
            float y = H * 0.16f + U * 92;
            if (Button(new Rect(W / 2 - U * 36, y, U * 72, U * 16), hasNext ? "Sonraki Seviye  ›" : "Tüm bölümler bitti!", gold)) { if (hasNext) StartLevel(level.Number + 1); else GoLevels(); }
            if (Button(new Rect(W / 2 - U * 36, y + U * 20, U * 34, U * 13), "Ana Menü", blue)) GoMenu();
            if (Button(new Rect(W / 2 + U * 2, y + U * 20, U * 34, U * 13), "Tekrar", blue)) StartLevel(level.Number);
        }

        void LosePanel(float W, float H)
        {
            GUI.DrawTexture(new Rect(0, 0, W, H), dim);
            Shadowed(new Rect(0, H * 0.3f, W, U * 14), "Hamleler bitti", h1);
            Shadowed(new Rect(0, H * 0.3f + U * 13, W, U * 8), "Bir daha dene, bu sefer olacak!", txt);
            if (Button(C(0.3f + U * 28 / H, 72, 15), "Tekrar Dene", gold)) StartLevel(level.Number);
            if (Button(C(0.3f + U * 47 / H, 72, 12), "Son hamleyi geri al", blue)) Undo();
        }

        void LevelMap(float W, float H)
        {
            Shadowed(new Rect(0, U * 8, W, U * 12), "Bölümler", h1);
            int count = LevelData.All.Length;
            Vector2 Pos(int i) => new Vector2(W / 2 + Mathf.Sin(i * 1.4f) * U * 22, H * 0.80f - i * (H * 0.62f / (count - 1)));
            for (int i = 0; i < count - 1; i++)
                for (int k = 1; k < 4; k++)
                {
                    var p = Vector2.Lerp(Pos(i), Pos(i + 1), k / 4f);
                    GUI.DrawTexture(new Rect(p.x - U * 1.5f, p.y - U * 1.5f, U * 3, U * 3), dot);
                }
            for (int i = 0; i < count; i++)
            {
                int n = i + 1; var p = Pos(i); bool open = Unlocked(n);
                float s = U * 20 * (open && Stars(n) == 0 ? 1f + Mathf.Sin(Time.time * 4f) * 0.06f : 1f);
                var r = new Rect(p.x - s / 2, p.y - s / 2, s, s);
                GUI.DrawTexture(r, open ? nodeGold : nodeLocked);
                Shadowed(r, n.ToString(), h1);
                if (open) { StarsRow(p.x, p.y + s * 0.42f, U * 6, Stars(n)); if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { sfx.Click(); StartLevel(n); } }
            }
            if (Button(new Rect(W / 2 - U * 30, H - U * 20, U * 60, U * 13), "Ana Menü", blue)) GoMenu();
        }

        string SolutionText()
        {
            var parts = new List<string>();
            foreach (var d in level.Solution) parts.Add(d switch { Dir.Up => "Yukarı", Dir.Down => "Aşağı", Dir.Left => "Sola", _ => "Sağa" });
            return string.Join(" → ", parts) + (board.MovesUsed > 0 ? "\n(Baştan başlayarak)" : "");
        }
    }
}
