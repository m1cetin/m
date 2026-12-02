using System.Collections;
using System.Collections.Generic;
using Cubora.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Cubora.Game
{
    /// Taşların hafif sallanması, seçili taşın nabzı, renk küresinin dönmesi.
    public class PieceView : MonoBehaviour
    {
        public Transform shape, orbit; public Quaternion baseRot; public float phase;
        public bool selected, hinted; public float baseScale = 1f, squash;
        void Update()
        {
            float t = Time.time;
            if (shape != null) shape.localRotation = Quaternion.Euler(0, Mathf.Sin(t * 1.3f + phase) * 10f, 0) * baseRot;
            if (orbit != null) orbit.Rotate(0, 0, 180f * Time.deltaTime, Space.Self);
            float s = selected ? 1.12f + Mathf.Sin(t * 10f) * 0.05f : hinted ? 1f + Mathf.Abs(Mathf.Sin(t * 5f)) * 0.15f : 1f;
            transform.localScale = new Vector3(1f + squash, 1f - squash, 1f) * baseScale * s;
        }
    }

    /// CUBORA: üçlü eşleştirme. Menü, bölüm haritası, tahta, animasyonlar, reklam ve internet kontrolü.
    /// Sahneye bir şey eklemen gerekmez; oyun açılınca kendini kurar.
    public class Match3Game : MonoBehaviour
    {
        enum State { Menu, Map, Settings, Intro, Playing, Busy, Won, Lost, Paused }

        [Header("Ayarlar")]
        public float swapTime = 0.16f;
        public float fallSpeed = 11f;
        public int bonusPerMove = 40;
        public float hintDelay = 5f;
        [Tooltip("Kapalıysa internet kontrolü yapılmaz (sadece editörde denemek için)")]
        public bool requireInternet = true;

        public Color[] colors =
        {
            new Color(0.95f, 0.23f, 0.30f), // kırmızı küp
            new Color(1.00f, 0.55f, 0.15f), // turuncu küre
            new Color(1.00f, 0.84f, 0.18f), // sarı para
            new Color(0.30f, 0.85f, 0.35f), // yeşil kapsül
            new Color(0.20f, 0.55f, 1.00f), // mavi elmas
            new Color(0.68f, 0.35f, 1.00f), // mor altıgen
        };
        static readonly string[] ColorNames = { "kırmızı", "turuncu", "sarı", "yeşil", "mavi", "mor" };
        Color background = new Color(0.09f, 0.12f, 0.36f);

        State state = State.Menu; float stateTime;
        bool offline = true, firstCheckDone;
        float netTimer;
        Sfx sfx; Ads ads; NetCheck net; Camera cam;
        Level level; Match3Board board; Transform boardRoot, menuRoot, decorRoot;
        readonly Dictionary<int, PieceView> views = new Dictionary<int, PieceView>();
        GameObject[,] tiles;
        int selX = -1, selY = -1, pressX, pressY; bool pressing; Vector2 pressPos;
        float idle; PieceView hintA, hintB;
        bool usedContinue; int earnedStars; string comboText; float comboTime;
        float shownScore;
        readonly List<(Transform t, Vector3 spin, Vector3 home, float phase)> decor = new List<(Transform, Vector3, Vector3, float)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindObjectOfType<Match3Game>() == null) new GameObject("CUBORA").AddComponent<Match3Game>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            sfx = gameObject.AddComponent<Sfx>();
            ads = gameObject.AddComponent<Ads>();
            net = gameObject.AddComponent<NetCheck>();

            cam = Camera.main;
            if (cam == null) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; cam.gameObject.AddComponent<AudioListener>(); }
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = background;
            cam.orthographic = true; cam.nearClipPlane = 0.1f; cam.farClipPlane = 60f;
            cam.transform.rotation = Quaternion.identity;
            cam.transform.position = new Vector3(0, 0, -20f);

            foreach (var l in FindObjectsOfType<Light>()) Destroy(l.gameObject);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.15f; sun.color = new Color(1f, 0.97f, 0.92f);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.35f;
            sun.transform.rotation = Quaternion.Euler(35f, 25f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.80f);

            BuildDecor();
            BuildMenuCluster();
            SetState(State.Menu);
            CheckNet();
        }

        void SetState(State s) { state = s; stateTime = 0; if (menuRoot) menuRoot.gameObject.SetActive(s == State.Menu || s == State.Settings); }

        // ---------- İnternet ----------
        void CheckNet()
        {
            if (!requireInternet) { offline = false; firstCheckDone = true; return; }
            net.Check(ok => { offline = !ok; firstCheckDone = true; });
        }
        void OnApplicationPause(bool paused) { if (!paused) CheckNet(); }

        void StartLevelOnline(int n)
        {
            if (!requireInternet) { StartLevel(n); return; }
            net.Check(ok =>
            {
                offline = !ok;
                if (ok) StartLevel(n);
            });
        }

        // ---------- Dekor ----------
        void BuildDecor()
        {
            decorRoot = new GameObject("Decor").transform;
            var rnd = new System.Random(5);
            for (int i = 0; i < 18; i++)
            {
                var c = colors[i % colors.Length] * 0.45f; c.a = 1;
                var t = Visuals.Block(c, 0.6f, decorRoot).transform;
                t.localScale = Vector3.one * (0.3f + (float)rnd.NextDouble() * 0.5f);
                var home = new Vector3((float)rnd.NextDouble() * 12f - 6f, (float)rnd.NextDouble() * 22f - 11f, 8f + (float)rnd.NextDouble() * 6f);
                t.position = home; t.rotation = Random.rotation;
                decor.Add((t, Random.onUnitSphere * 30f, home, (float)rnd.NextDouble() * 6f));
            }
        }

        void BuildMenuCluster()
        {
            menuRoot = new GameObject("MenuCubes").transform;
            menuRoot.position = new Vector3(0, 2.2f, 0);
            int k = 0;
            for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) for (int z = 0; z < 2; z++)
                    {
                        var t = Visuals.Block(colors[(k++ * 2 + 1) % colors.Length], 0.8f, menuRoot).transform;
                        t.localPosition = new Vector3(x - 0.5f, y - 0.5f, z - 0.5f) * 1.03f;
                        t.localScale = Vector3.one * 0.98f;
                    }
            menuRoot.localScale = Vector3.one * 1.5f;
        }

        // ---------- Bölüm ----------
        static int Stars(int n) => PlayerPrefs.GetInt("stars_" + n, 0);
        static int Best(int n) => PlayerPrefs.GetInt("best_" + n, 0);
        static bool Unlocked(int n) => n == 1 || Stars(n - 1) > 0;
        static int Current() { int n = 1; while (n < Level.All.Length && Unlocked(n + 1)) n++; return n; }

        void StartLevel(int n)
        {
            StopAllCoroutines();
            level = Level.All[n - 1];
            board = new Match3Board(level, System.Environment.TickCount);
            usedContinue = false; selX = -1; idle = 0; comboTime = 0; shownScore = 0;
            BuildBoard();
            SetState(State.Intro);
        }

        Vector3 Cell(int x, int y) => new Vector3(x - (board.Width - 1) / 2f, y - (board.Height - 1) / 2f, 0);

        void ClearBoard() { if (boardRoot != null) Destroy(boardRoot.gameObject); boardRoot = null; views.Clear(); hintA = hintB = null; }

        void BuildBoard()
        {
            ClearBoard();
            boardRoot = new GameObject("Board").transform;
            tiles = new GameObject[board.Width, board.Height];
            for (int y = 0; y < board.Height; y++)
                for (int x = 0; x < board.Width; x++)
                {
                    if (!board.Valid(x, y)) continue;
                    var frame = Visuals.Block(new Color(0.07f, 0.10f, 0.30f), 0.3f, boardRoot).transform;
                    frame.localScale = new Vector3(1.12f, 1.12f, 0.3f); frame.position = Cell(x, y) + new Vector3(0, 0, 0.55f);
                    UpdateTile(x, y);
                }
            for (int y = 0; y < board.Height; y++)
                for (int x = 0; x < board.Width; x++)
                    if (board.Valid(x, y)) AddView(board.Grid[x, y], Cell(x, y), 0f);
            FrameCamera();
        }

        void UpdateTile(int x, int y)
        {
            if (tiles[x, y] != null) Destroy(tiles[x, y]);
            int ice = board.Ice[x, y];
            Color c = ice == 2 ? new Color(0.88f, 0.97f, 1f) : ice == 1 ? new Color(0.55f, 0.86f, 1f) : ((x + y) % 2 == 0 ? new Color(0.20f, 0.27f, 0.64f) : new Color(0.25f, 0.33f, 0.74f));
            var t = Visuals.Block(c, ice > 0 ? 0.95f : 0.35f, boardRoot).transform;
            t.localScale = new Vector3(0.95f, 0.95f, ice > 0 ? 0.24f : 0.14f);
            t.position = Cell(x, y) + new Vector3(0, 0, 0.32f);
            tiles[x, y] = t.gameObject;
        }

        void FrameCamera()
        {
            float aspect = Mathf.Max(0.3f, cam.aspect);
            float byHeight = (board.Height + 0.6f) / 2f / 0.62f;   // tahta ekran yüksekliğinin ~%62'si
            float byWidth = (board.Width + 0.6f) / 2f / aspect;
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);
            cam.transform.position = new Vector3(0, cam.orthographicSize * 0.12f, -20f);
        }

        PieceView AddView(Piece p, Vector3 pos, float startScale)
        {
            var root = new GameObject("P" + p.Id); root.transform.SetParent(boardRoot, false);
            root.transform.position = pos;
            var v = root.AddComponent<PieceView>(); v.phase = p.Id * 0.7f;
            if (p.Special == Special.ColorBall)
            {
                var core = Visuals.Shape(Visuals.Prim(PrimitiveType.Sphere), new Color(0.95f, 0.95f, 1f), 0.95f, root.transform).transform;
                core.localScale = Vector3.one * 0.62f;
                var orbit = new GameObject("Orbit").transform; orbit.SetParent(root.transform, false);
                for (int i = 0; i < 6; i++)
                {
                    var b = Visuals.Block(colors[i], 0.9f, orbit).transform; float a = i * Mathf.PI / 3f;
                    b.localPosition = new Vector3(Mathf.Cos(a) * 0.36f, Mathf.Sin(a) * 0.36f, -0.2f); b.localScale = Vector3.one * 0.18f;
                }
                v.orbit = orbit;
            }
            else
            {
                Color c = colors[p.Color];
                Transform s;
                switch (p.Color)
                {
                    case 0: s = Visuals.Block(c, 0.75f, root.transform).transform; s.localScale = Vector3.one * 0.64f; v.baseRot = Quaternion.Euler(-18, 22, 0); break;
                    case 1: s = Visuals.Shape(Visuals.Prim(PrimitiveType.Sphere), c, 0.85f, root.transform).transform; s.localScale = Vector3.one * 0.78f; v.baseRot = Quaternion.identity; break;
                    case 2: s = Visuals.Shape(Visuals.Prim(PrimitiveType.Cylinder), c, 0.9f, root.transform).transform; s.localScale = new Vector3(0.78f, 0.09f, 0.78f); v.baseRot = Quaternion.Euler(-70, 0, 0); break;
                    case 3: s = Visuals.Shape(Visuals.Prim(PrimitiveType.Capsule), c, 0.8f, root.transform).transform; s.localScale = new Vector3(0.48f, 0.4f, 0.48f); v.baseRot = Quaternion.Euler(0, 0, -40); break;
                    case 4: s = Visuals.Block(c, 0.9f, root.transform).transform; s.localScale = new Vector3(0.58f, 0.58f, 0.5f); v.baseRot = Quaternion.Euler(-15, 0, 45); break;
                    default: s = Visuals.Shape(Visuals.HexPrism(), c, 0.8f, root.transform).transform; s.localScale = Vector3.one * 0.84f; v.baseRot = Quaternion.Euler(-12, 0, 0); break;
                }
                v.shape = s;
                if (p.Special == Special.RocketH || p.Special == Special.RocketV)
                {
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var bar = Visuals.Block(Color.white, 0.9f, root.transform).transform;
                        bar.localScale = p.Special == Special.RocketH ? new Vector3(0.86f, 0.1f, 0.1f) : new Vector3(0.1f, 0.86f, 0.1f);
                        bar.localPosition = (p.Special == Special.RocketH ? new Vector3(0, i * 0.13f, 0) : new Vector3(i * 0.13f, 0, 0)) + new Vector3(0, 0, -0.42f);
                    }
                }
                else if (p.Special == Special.Bomb)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        var dot = Visuals.Shape(Visuals.Prim(PrimitiveType.Sphere), new Color(1f, 0.95f, 0.6f), 0.95f, root.transform).transform;
                        dot.localScale = Vector3.one * 0.2f;
                        dot.localPosition = new Vector3((i % 2) * 0.66f - 0.33f, (i / 2) * 0.66f - 0.33f, -0.35f);
                    }
                }
            }
            v.baseScale = startScale; root.transform.localScale = Vector3.one * startScale;
            views[p.Id] = v;
            return v;
        }

        // ---------- Döngü ve girdi ----------
        void Update()
        {
            stateTime += Time.deltaTime;
            float time = Time.time;
            foreach (var d in decor)
            {
                d.t.Rotate(d.spin * Time.deltaTime, Space.World);
                d.t.position = d.home + new Vector3(0, Mathf.Sin(time * 0.5f + d.phase) * 0.5f, 0);
            }
            if (menuRoot.gameObject.activeSelf)
            {
                menuRoot.rotation = Quaternion.Euler(-25f + Mathf.Sin(time) * 5f, time * 35f, 0);
                cam.orthographicSize = 6.5f / Mathf.Min(1f, cam.aspect * 1.6f);
                cam.transform.position = new Vector3(0, 0, -20f);
            }

            netTimer += Time.deltaTime;
            if (netTimer > 20f && state != State.Busy) { netTimer = 0; CheckNet(); }
            if (offline || ads.Showing) { pressing = false; return; }

            if (state == State.Intro && stateTime > 1.8f) SetState(State.Playing);
            if (state != State.Playing) { pressing = false; return; }

            idle += Time.deltaTime;
            if (idle > hintDelay && hintA == null) ShowHint();

            if (PointerPressed(out var p))
            {
                if (CellAt(p, out int x, out int y)) { pressing = true; pressPos = p; pressX = x; pressY = y; idle = 0; ClearHint(); }
            }
            else if (pressing && PointerHeld(out var h))
            {
                var d = h - pressPos;
                float cellPx = Screen.height / (2f * cam.orthographicSize);
                if (d.magnitude > cellPx * 0.4f)
                {
                    pressing = false; Deselect();
                    int dx = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (int)Mathf.Sign(d.x) : 0, dy = dx == 0 ? (int)Mathf.Sign(d.y) : 0;
                    TrySwap(pressX, pressY, pressX + dx, pressY + dy);
                }
            }
            if (pressing && PointerReleased(out _))
            {
                pressing = false;
                if (selX >= 0 && board.Adjacent(selX, selY, pressX, pressY)) { int sx = selX, sy = selY; Deselect(); TrySwap(sx, sy, pressX, pressY); }
                else if (selX == pressX && selY == pressY) Deselect();
                else Select(pressX, pressY);
            }
        }

        bool CellAt(Vector2 screen, out int x, out int y)
        {
            var w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 20f));
            x = Mathf.RoundToInt(w.x + (board.Width - 1) / 2f); y = Mathf.RoundToInt(w.y + (board.Height - 1) / 2f);
            return board.Valid(x, y);
        }

        void Select(int x, int y)
        {
            Deselect();
            selX = x; selY = y;
            if (views.TryGetValue(board.Grid[x, y].Id, out var v)) v.selected = true;
            sfx.Click();
        }

        void Deselect()
        {
            if (selX >= 0 && board.Valid(selX, selY) && views.TryGetValue(board.Grid[selX, selY].Id, out var v)) v.selected = false;
            selX = selY = -1;
        }

        void ShowHint()
        {
            if (!board.FindMove(out int ax, out int ay, out int bx, out int by)) return;
            views.TryGetValue(board.Grid[ax, ay].Id, out hintA); views.TryGetValue(board.Grid[bx, by].Id, out hintB);
            if (hintA) hintA.hinted = true; if (hintB) hintB.hinted = true;
        }

        void ClearHint()
        {
            if (hintA) hintA.hinted = false; if (hintB) hintB.hinted = false;
            hintA = hintB = null;
        }

#if ENABLE_INPUT_SYSTEM
        static bool PointerPressed(out Vector2 p) { var ptr = Pointer.current; p = ptr != null ? ptr.position.ReadValue() : Vector2.zero; return ptr != null && ptr.press.wasPressedThisFrame; }
        static bool PointerHeld(out Vector2 p) { var ptr = Pointer.current; p = ptr != null ? ptr.position.ReadValue() : Vector2.zero; return ptr != null && ptr.press.isPressed; }
        static bool PointerReleased(out Vector2 p) { var ptr = Pointer.current; p = ptr != null ? ptr.position.ReadValue() : Vector2.zero; return ptr != null && ptr.press.wasReleasedThisFrame; }
#else
        static bool PointerPressed(out Vector2 p) { p = Input.mousePosition; return Input.GetMouseButtonDown(0); }
        static bool PointerHeld(out Vector2 p) { p = Input.mousePosition; return Input.GetMouseButton(0); }
        static bool PointerReleased(out Vector2 p) { p = Input.mousePosition; return Input.GetMouseButtonUp(0); }
#endif

        // ---------- Hamle ve animasyon ----------
        void TrySwap(int ax, int ay, int bx, int by)
        {
            if (!board.Valid(ax, ay) || !board.Valid(bx, by)) return;
            StartCoroutine(SwapRoutine(ax, ay, bx, by));
        }

        IEnumerator SwapRoutine(int ax, int ay, int bx, int by)
        {
            SetState(State.Busy); ClearHint(); idle = 0;
            var va = views[board.Grid[ax, ay].Id]; var vb = views[board.Grid[bx, by].Id];
            Vector3 pa = Cell(ax, ay), pb = Cell(bx, by);
            sfx.Swap();
            yield return MovePair(va.transform, vb.transform, pa, pb, swapTime);

            var res = board.TrySwap(ax, ay, bx, by);
            if (res == null)
            {
                sfx.Bad();
                yield return MovePair(va.transform, vb.transform, pb, pa, swapTime);
                SetState(State.Playing); yield break;
            }

            foreach (var step in res.Steps) yield return PlayStep(step);
            if (res.Shuffled)
            {
                comboText = "Karıştırılıyor"; comboTime = 1.2f;
                yield return new WaitForSeconds(0.5f);
                foreach (var v in views.Values) Destroy(v.gameObject);
                views.Clear();
                for (int y = 0; y < board.Height; y++) for (int x = 0; x < board.Width; x++) if (board.Valid(x, y)) StartCoroutine(Grow(AddView(board.Grid[x, y], Cell(x, y), 0.01f), 0.25f));
                yield return new WaitForSeconds(0.3f);
            }

            if (board.GoalsDone()) yield return FinishWin();
            else if (board.MovesLeft <= 0) { yield return new WaitForSeconds(0.3f); sfx.Fail(); SetState(State.Lost); }
            else SetState(State.Playing);
        }

        IEnumerator MovePair(Transform a, Transform b, Vector3 pa, Vector3 pb, float time)
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / time)
            {
                float k = Mathf.SmoothStep(0, 1, t);
                a.position = Vector3.Lerp(pa, pb, k) + new Vector3(0, 0, -0.3f * Mathf.Sin(k * Mathf.PI));
                b.position = Vector3.Lerp(pb, pa, k);
                yield return null;
            }
            a.position = pb; b.position = pa;
        }

        IEnumerator PlayStep(Step step)
        {
            if (step.Combo >= 2) { comboText = step.Combo >= 5 ? "Muhteşem!" : step.Combo >= 4 ? "Harika!" : step.Combo >= 3 ? "Süper!" : "Güzel!"; comboTime = 1.1f; }
            sfx.Match(step.Combo);
            if (step.Triggered.Count > 0 || step.Created.Count > 0) sfx.Special();

            int bits = 0; Vector3 center = Vector3.zero;
            foreach (var c in step.Cleared)
            {
                Vector3 pos = Cell(c.X, c.Y); center += pos;
                if (c.Special == Special.RocketH) StartCoroutine(Beam(pos, true));
                else if (c.Special == Special.RocketV) StartCoroutine(Beam(pos, false));
                else if (c.Special == Special.Bomb || c.Special == Special.ColorBall) StartCoroutine(Ring(pos, c.Special == Special.Bomb ? 1.6f : 3f));
                if (views.TryGetValue(c.Id, out var v)) { views.Remove(c.Id); StartCoroutine(Vanish(v)); }
                if (bits < 120) { bits += 6; StartCoroutine(Burst(pos, c.Color < colors.Length ? colors[c.Color] : Color.white, 6)); }
            }
            for (int i = 0; i < step.IceHitX.Count; i++) { UpdateTile(step.IceHitX[i], step.IceHitY[i]); StartCoroutine(Burst(Cell(step.IceHitX[i], step.IceHitY[i]) + new Vector3(0, 0, -0.2f), new Color(0.85f, 0.97f, 1f), 5)); }
            if (step.Cleared.Count > 0) StartCoroutine(Popup("+" + step.Score, center / step.Cleared.Count));
            yield return new WaitForSeconds(0.17f);

            foreach (var c in step.Created) StartCoroutine(Grow(AddView(c.Piece, Cell(c.X, c.Y), 0.01f), 0.22f));

            // Düşme ve yeni taşlar
            var movers = new List<(Transform t, Vector3 from, Vector3 to)>();
            foreach (var f in step.Falls) if (views.TryGetValue(f.Id, out var v)) movers.Add((v.transform, v.transform.position, Cell(f.X, f.Y)));
            foreach (var s in step.Spawns)
            {
                var start = Cell(s.X, board.Height - 1 + s.Above);
                var v = AddView(s.Piece, start, 1f);
                movers.Add((v.transform, start, Cell(s.X, s.Y)));
            }
            float maxDist = 0; foreach (var m in movers) maxDist = Mathf.Max(maxDist, Vector3.Distance(m.from, m.to));
            float total = Mathf.Max(0.08f, Mathf.Sqrt(maxDist) / Mathf.Sqrt(fallSpeed) * 0.45f);
            for (float t = 0; t < total; t += Time.deltaTime)
            {
                foreach (var m in movers)
                {
                    if (m.t == null) continue;
                    float own = Mathf.Max(0.08f, Mathf.Sqrt(Vector3.Distance(m.from, m.to)) / Mathf.Sqrt(fallSpeed) * 0.45f);
                    float k = Mathf.Clamp01(t / own); k *= k; // yerçekimi gibi hızlanır
                    m.t.position = Vector3.LerpUnclamped(m.from, m.to, k);
                }
                yield return null;
            }
            foreach (var m in movers) if (m.t != null) { m.t.position = m.to; StartCoroutine(Squash(m.t)); }
            yield return new WaitForSeconds(0.06f);
        }

        IEnumerator Vanish(PieceView v)
        {
            v.enabled = false;
            var t = v.transform; Vector3 s0 = t.localScale;
            for (float a = 0; a < 1f; a += Time.deltaTime / 0.16f)
            {
                if (t == null) yield break;
                t.localScale = s0 * (a < 0.3f ? 1f + a : (1.3f * (1f - a) / 0.7f));
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }

        IEnumerator Grow(PieceView v, float time)
        {
            for (float a = 0; a < 1f; a += Time.deltaTime / time)
            {
                if (v == null) yield break;
                v.baseScale = a < 0.7f ? a / 0.7f * 1.2f : 1.2f - (a - 0.7f) / 0.3f * 0.2f;
                yield return null;
            }
            if (v != null) v.baseScale = 1f;
        }

        IEnumerator Squash(Transform t)
        {
            var v = t.GetComponent<PieceView>(); if (v == null) yield break;
            for (float a = 0; a < 1f; a += Time.deltaTime / 0.12f)
            {
                if (t == null) yield break;
                float k = Mathf.Sin(a * Mathf.PI) * 0.12f;
                v.squash = k;
                yield return null;
            }
            if (v != null) v.squash = 0;
        }

        IEnumerator Burst(Vector3 pos, Color color, int count)
        {
            var bits = new List<(Transform t, Vector3 v)>();
            for (int i = 0; i < count; i++)
            {
                var b = Visuals.Block(i % 3 == 0 ? Color.white : color, 0.9f, boardRoot).transform;
                b.localScale = Vector3.one * 0.14f; b.position = pos + new Vector3(0, 0, -0.5f);
                Vector2 dir = Random.insideUnitCircle.normalized;
                bits.Add((b, new Vector3(dir.x, dir.y + 0.6f, 0) * Random.Range(3f, 5.5f)));
            }
            for (float a = 0; a < 1f; a += Time.deltaTime / 0.5f)
            {
                foreach (var bt in bits)
                    if (bt.t != null) { bt.t.position += (bt.v + Vector3.down * a * 9f) * Time.deltaTime; bt.t.localScale = Vector3.one * 0.14f * (1f - a); bt.t.Rotate(bt.v * 60f * Time.deltaTime); }
                yield return null;
            }
            foreach (var bt in bits) if (bt.t != null) Destroy(bt.t.gameObject);
        }

        IEnumerator Beam(Vector3 pos, bool horizontal)
        {
            var b = Visuals.Block(new Color(1f, 0.95f, 0.7f), 1f, boardRoot).transform;
            b.position = pos + new Vector3(0, 0, -0.6f);
            float len = horizontal ? board.Width + 1 : board.Height + 1;
            for (float a = 0; a < 1f; a += Time.deltaTime / 0.3f)
            {
                if (b == null) yield break;
                float th = 0.35f * (1f - a);
                b.localScale = horizontal ? new Vector3(len * Mathf.Min(1f, a * 3f), th, 0.1f) : new Vector3(th, len * Mathf.Min(1f, a * 3f), 0.1f);
                b.position = horizontal ? new Vector3(0, pos.y, -0.6f) : new Vector3(pos.x, 0, -0.6f);
                yield return null;
            }
            if (b != null) Destroy(b.gameObject);
        }

        IEnumerator Ring(Vector3 pos, float radius)
        {
            var parts = new List<Transform>();
            for (int i = 0; i < 16; i++) { var p = Visuals.Block(new Color(1f, 0.85f, 0.4f), 1f, boardRoot).transform; p.localScale = Vector3.one * 0.2f; parts.Add(p); }
            for (float a = 0; a < 1f; a += Time.deltaTime / 0.35f)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i] == null) continue;
                    float ang = i / (float)parts.Count * Mathf.PI * 2f;
                    parts[i].position = pos + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0) * radius * a + new Vector3(0, 0, -0.6f);
                    parts[i].localScale = Vector3.one * 0.25f * (1f - a);
                }
                yield return null;
            }
            foreach (var p in parts) if (p != null) Destroy(p.gameObject);
        }

        IEnumerator Popup(string text, Vector3 pos)
        {
            var tm = new GameObject("Popup").AddComponent<TextMesh>();
            tm.transform.SetParent(boardRoot, false);
            tm.font = Visuals.GetFont(); tm.GetComponent<MeshRenderer>().material = tm.font.material;
            tm.text = text; tm.fontSize = 80; tm.characterSize = 0.05f; tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter; tm.color = Color.white;
            for (float a = 0; a < 1f; a += Time.deltaTime / 0.7f)
            {
                if (tm == null) yield break;
                tm.transform.position = pos + new Vector3(0, a * 0.8f, -1.2f);
                var c = Color.white; c.a = 1f - a * a; tm.color = c;
                yield return null;
            }
            if (tm != null) Destroy(tm.gameObject);
        }

        IEnumerator FinishWin()
        {
            yield return new WaitForSeconds(0.35f);
            // Kalan hamleler bonus puan olur
            if (board.MovesLeft > 0)
            {
                comboText = "Bonus!"; comboTime = 1.2f;
                int left = board.MovesLeft;
                for (int i = 0; i < left; i++)
                {
                    board.Score += bonusPerMove; board.MovesLeft--;
                    sfx.Star();
                    yield return new WaitForSeconds(Mathf.Max(0.04f, 0.12f - i * 0.01f));
                }
            }
            earnedStars = board.Stars();
            int n = level.Number;
            if (earnedStars > Stars(n)) PlayerPrefs.SetInt("stars_" + n, earnedStars);
            if (board.Score > Best(n)) PlayerPrefs.SetInt("best_" + n, board.Score);
            PlayerPrefs.Save();
            sfx.Win();
            SetState(State.Won);
        }

        void LeaveLevel(System.Action then)
        {
            StopAllCoroutines();
            ads.OnLevelFinished(level.Number, then);
        }

        void GoMenu() { StopAllCoroutines(); ClearBoard(); SetState(State.Menu); }
        void GoMap() { StopAllCoroutines(); ClearBoard(); SetState(State.Map); }

        // ---------- Arayüz ----------
        GUIStyle gold, blue, green, panel, title, h1, h2, txt, small, darkTxt;
        Texture2D starOn, starOff, dim, nodeOpen, nodeLocked, dot, circle, barBg, barFill;
        int stylesFor = -1;
        float U => Mathf.Min(Screen.width, Screen.height) / 100f;

        void Styles()
        {
            int key = Screen.width * 10000 + Screen.height;
            if (stylesFor == key) return;
            stylesFor = key;
            font = Visuals.GetFont();
            if (starOn == null)
            {
                starOn = Visuals.Star(new Color(1f, 0.80f, 0.15f), new Color(0.85f, 0.45f, 0.05f));
                starOff = Visuals.Star(new Color(0.20f, 0.24f, 0.46f), new Color(0.08f, 0.10f, 0.25f));
                dim = Visuals.Solid(new Color(0.03f, 0.05f, 0.18f, 0.75f));
                nodeOpen = Visuals.Circle(new Color(0.36f, 0.62f, 1f), new Color(0.14f, 0.32f, 0.85f), new Color(1f, 0.80f, 0.22f));
                nodeLocked = Visuals.Circle(new Color(0.42f, 0.44f, 0.52f), new Color(0.28f, 0.29f, 0.35f), new Color(0.2f, 0.2f, 0.25f));
                dot = Visuals.Circle(new Color(1f, 0.9f, 0.6f, 0.85f), new Color(1f, 0.8f, 0.4f, 0.85f), new Color(1f, 0.8f, 0.4f, 0.85f), 32, 0);
                circle = Visuals.Circle(Color.white, new Color(0.85f, 0.85f, 0.85f), new Color(1, 1, 1, 0.9f), 64, 3);
                barBg = Visuals.Rounded(new Color(0.08f, 0.11f, 0.32f), new Color(0.06f, 0.08f, 0.25f), new Color(0.30f, 0.42f, 0.90f), shadow: 0);
                barFill = Visuals.Rounded(new Color(1f, 0.86f, 0.35f), new Color(0.96f, 0.60f, 0.12f), new Color(0.96f, 0.60f, 0.12f), shadow: 0, borderW: 0);
            }
            gold = Btn(Visuals.Rounded(new Color(1f, 0.86f, 0.35f), new Color(0.96f, 0.62f, 0.12f), new Color(0.72f, 0.38f, 0.05f)), new Color(0.40f, 0.20f, 0.02f), 5.5f);
            blue = Btn(Visuals.Rounded(new Color(0.36f, 0.60f, 1f), new Color(0.16f, 0.36f, 0.90f), new Color(0.08f, 0.18f, 0.55f)), Color.white, 4.5f);
            green = Btn(Visuals.Rounded(new Color(0.45f, 0.90f, 0.45f), new Color(0.20f, 0.68f, 0.28f), new Color(0.08f, 0.40f, 0.12f)), Color.white, 4.5f);
            panel = Btn(Visuals.Rounded(new Color(0.17f, 0.23f, 0.55f, 0.96f), new Color(0.10f, 0.14f, 0.40f, 0.96f), new Color(0.36f, 0.50f, 0.98f), shadow: 0), Color.white, 4.5f);
            var lbl = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, richText = true, wordWrap = true, fontStyle = FontStyle.Bold };
            lbl.normal.textColor = Color.white;
            title = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 17) };
            h1 = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 9) };
            h2 = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 6.5f) };
            txt = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 4.8f) };
            small = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 3.6f) };
            darkTxt = new GUIStyle(lbl) { fontSize = Mathf.RoundToInt(U * 5.5f) }; darkTxt.normal.textColor = new Color(0.40f, 0.20f, 0.02f);
        }

        Font font;
        GUIStyle Btn(Texture2D tex, Color text, float size)
        {
            var s = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(U * size), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, border = new RectOffset(24, 24, 24, 24), richText = true, wordWrap = true };
            s.normal.background = s.hover.background = s.active.background = tex;
            s.normal.textColor = s.hover.textColor = s.active.textColor = text;
            return s;
        }

        bool Button(Rect r, string s, GUIStyle st) { if (GUI.Button(r, s, st)) { sfx.Click(); return true; } return false; }
        Rect C(float y, float w, float h) => new Rect((Screen.width - w * U) / 2f, y, w * U, h * U);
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
                GUI.DrawTexture(new Rect(cx + (i - 1) * size * 1.15f - s / 2f, y - (i == 1 ? size * 0.25f : 0) + (size - s) / 2f, s, s), i < count ? starOn : starOff);
            }
        }

        void OnGUI()
        {
            Styles();
            float W = Screen.width, H = Screen.height;
            GUI.enabled = !offline;
            switch (state)
            {
                case State.Menu: MenuScreen(W, H); break;
                case State.Settings: SettingsScreen(W, H); break;
                case State.Map: MapScreen(W, H); break;
                default:
                    if (board == null) break;
                    Hud(W, H);
                    if (state == State.Intro) IntroPanel(W, H);
                    if (state == State.Won) WinPanel(W, H);
                    if (state == State.Lost) LosePanel(W, H);
                    if (state == State.Paused) PausePanel(W, H);
                    break;
            }
            GUI.enabled = true;
            if (comboTime > 0)
            {
                comboTime -= Time.deltaTime;
                float a = Mathf.Clamp01(comboTime * 2f), s = 1f + (1.1f - comboTime) * 0.3f;
                var c = GUI.color; GUI.color = new Color(1, 1, 1, a);
                var m = GUI.matrix; GUIUtility.ScaleAroundPivot(Vector2.one * s, new Vector2(W / 2, H * 0.42f));
                Shadowed(new Rect(0, H * 0.42f - U * 10, W, U * 20), "<color=#FFD23F>" + comboText + "</color>", title);
                GUI.matrix = m; GUI.color = c;
            }
            if (offline) OfflinePanel(W, H);
        }

        void MenuScreen(float W, float H)
        {
            Shadowed(new Rect(0, H * 0.48f, W, U * 22), "CUB<color=#FFC43A>ORA</color>", title);
            Shadowed(new Rect(0, H * 0.48f + U * 19, W, U * 8), "Eşleştir, patlat, kazan!", txt);
            float y = H * 0.66f;
            if (Button(C(y, 66, 16), "OYNA  (Bölüm " + Current() + ")", gold)) StartLevelOnline(Current());
            if (Button(C(y + U * 20, 66, 13), "Bölümler", blue)) SetState(State.Map);
            if (Button(C(y + U * 36, 66, 13), "Ayarlar", blue)) SetState(State.Settings);
        }

        void SettingsScreen(float W, float H)
        {
            GUI.DrawTexture(new Rect(0, 0, W, H), dim);
            float y = H * 0.3f;
            GUI.Box(C(y, 80, 62), GUIContent.none, panel);
            Shadowed(new Rect(0, y + U * 4, W, U * 12), "Ayarlar", h1);
            if (Button(C(y + U * 20, 62, 13), "Ses: " + (Sfx.On ? "Açık" : "Kapalı"), blue)) Sfx.On = !Sfx.On;
            if (Button(C(y + U * 40, 62, 14), "Tamam", gold)) SetState(State.Menu);
        }

        void MapScreen(float W, float H)
        {
            Shadowed(new Rect(0, U * 8, W, U * 12), "Bölümler", h1);
            int count = Level.All.Length;
            for (int i = 0; i < count - 1; i++)
                for (int k = 1; k < 3; k++)
                {
                    var p = Vector2.Lerp(MapPos(i, count, W, H), MapPos(i + 1, count, W, H), k / 3f);
                    GUI.DrawTexture(new Rect(p.x - U * 1.3f, p.y - U * 1.3f, U * 2.6f, U * 2.6f), dot);
                }
            for (int i = 0; i < count; i++)
            {
                int n = i + 1; var p = MapPos(i, count, W, H); bool open = Unlocked(n);
                float s = U * 15 * (open && Stars(n) == 0 ? 1f + Mathf.Sin(Time.time * 4f) * 0.07f : 1f);
                var r = new Rect(p.x - s / 2, p.y - s / 2, s, s);
                GUI.DrawTexture(r, open ? nodeOpen : nodeLocked);
                Shadowed(r, n.ToString(), h2);
                if (open)
                {
                    StarsRow(p.x, p.y + s * 0.4f, U * 4.5f, Stars(n));
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { sfx.Click(); StartLevelOnline(n); }
                }
            }
            if (Button(new Rect(W / 2 - U * 30, H - U * 17, U * 60, U * 12), "Ana Menü", blue)) SetState(State.Menu);
        }

        Vector2 MapPos(int i, int count, float W, float H) => new Vector2(W / 2 + Mathf.Sin(i * 1.25f) * U * 24, H * 0.83f - i * (H * 0.66f / (count - 1)));

        void Hud(float W, float H)
        {
            float top = U * 5;
            bool canPress = state == State.Playing;
            var prevEnabled = GUI.enabled; GUI.enabled = prevEnabled && canPress;
            if (Button(new Rect(W - U * 15, top, U * 11, U * 11), "II", blue)) SetState(State.Paused);
            GUI.enabled = prevEnabled;
            Shadowed(new Rect(0, top, W, U * 10), "Seviye " + level.Number, h2);

            // Hamle paneli
            float py = top + U * 13, ph = U * 22;
            GUI.Box(new Rect(U * 4, py, U * 24, ph), GUIContent.none, panel);
            GUI.Label(new Rect(U * 4, py + U * 2, U * 24, U * 6), "Hamle", small);
            Shadowed(new Rect(U * 4, py + U * 8, U * 24, U * 12), board.MovesLeft.ToString(), h1);

            // Hedef paneli
            float gx = U * 31, gw = W - U * 35;
            GUI.Box(new Rect(gx, py, gw, ph), GUIContent.none, panel);
            GUI.Label(new Rect(gx, py + U * 2, gw, U * 6), "Hedef", small);
            var goals = new List<(int color, int left)>();
            if (level.Collect != null) for (int i = 0; i < level.Collect.Length; i++) if (level.Collect[i] > 0) goals.Add((i, Mathf.Max(0, level.Collect[i] - board.Collected[i])));
            int items = goals.Count + (level.ClearIce ? 1 : 0) + (level.ScoreGoal > 0 ? 1 : 0);
            float slot = gw / Mathf.Max(1, items), ix = gx;
            foreach (var g in goals)
            {
                var c = GUI.color; GUI.color = colors[g.color];
                GUI.DrawTexture(new Rect(ix + slot / 2 - U * 9, py + U * 9.5f, U * 8, U * 8), circle); GUI.color = c;
                if (g.left == 0) GUI.DrawTexture(new Rect(ix + slot / 2 + U * 0.5f, py + U * 9.5f, U * 8, U * 8), starOn);
                else Shadowed(new Rect(ix + slot / 2, py + U * 8, U * 10, U * 11), g.left.ToString(), h2);
                ix += slot;
            }
            if (level.ClearIce)
            {
                var c = GUI.color; GUI.color = new Color(0.6f, 0.88f, 1f);
                GUI.DrawTexture(new Rect(ix + slot / 2 - U * 9, py + U * 9.5f, U * 8, U * 8), circle); GUI.color = c;
                if (board.IceLeft == 0) GUI.DrawTexture(new Rect(ix + slot / 2 + U * 0.5f, py + U * 9.5f, U * 8, U * 8), starOn);
                else Shadowed(new Rect(ix + slot / 2, py + U * 8, U * 10, U * 11), board.IceLeft.ToString(), h2);
                ix += slot;
            }
            if (level.ScoreGoal > 0)
                Shadowed(new Rect(ix, py + U * 8, slot, U * 11), Mathf.Max(0, level.ScoreGoal - board.Score) == 0 ? "Tamam" : level.ScoreGoal.ToString(), txt);

            // Puan çubuğu ve yıldız işaretleri
            shownScore = Mathf.MoveTowards(shownScore, board.Score, Mathf.Max(40f, Mathf.Abs(board.Score - shownScore) * 4f) * Time.deltaTime);
            float by = py + ph + U * 3, bw = W - U * 8, bh = U * 6;
            GUI.Box(new Rect(U * 4, by, bw, bh), GUIContent.none, new GUIStyle { normal = { background = barBg }, border = new RectOffset(24, 24, 24, 24) });
            float fill = Mathf.Clamp01(shownScore / (level.Star3 * 1.1f));
            if (fill > 0.02f) GUI.Box(new Rect(U * 4, by, Mathf.Max(U * 6, bw * fill), bh), GUIContent.none, new GUIStyle { normal = { background = barFill }, border = new RectOffset(24, 24, 24, 24) });
            float[] marks = { 0.33f, level.Star2 / (level.Star3 * 1.1f), 1f / 1.1f };
            for (int i = 0; i < 3; i++)
            {
                bool lit = i == 0 ? board.GoalsDone() : shownScore >= (i == 1 ? level.Star2 : level.Star3);
                GUI.DrawTexture(new Rect(U * 4 + bw * marks[i] - U * 4, by - U * 1.5f, U * 8, U * 8), lit ? starOn : starOff);
            }
            GUI.Label(new Rect(U * 4, by + bh + U * 1, bw, U * 6), "Puan: " + Mathf.RoundToInt(shownScore), small);
        }

        void IntroPanel(float W, float H)
        {
            float a = Mathf.Clamp01(stateTime * 4f) * Mathf.Clamp01((1.8f - stateTime) * 4f);
            var c = GUI.color; GUI.color = new Color(1, 1, 1, a);
            var r = C(H * 0.45f, 84, 26);
            GUI.Box(r, GUIContent.none, panel);
            GUI.Label(new Rect(r.x, r.y + U * 2, r.width, U * 10), "Seviye " + level.Number, h2);
            GUI.Label(new Rect(r.x + U * 3, r.y + U * 11, r.width - U * 6, U * 13), GoalText(), txt);
            GUI.color = c;
        }

        string GoalText()
        {
            var parts = new List<string>();
            if (level.Collect != null) for (int i = 0; i < level.Collect.Length; i++) if (level.Collect[i] > 0) parts.Add(level.Collect[i] + " " + ColorNames[i]);
            string s = parts.Count > 0 ? string.Join(" ve ", parts.ToArray()) + " taş topla" : "";
            if (level.ClearIce) s += (s.Length > 0 ? ", " : "") + "tüm buzları kır";
            if (level.ScoreGoal > 0) s += (s.Length > 0 ? ", " : "") + level.ScoreGoal + " puan yap";
            return s + "!";
        }

        void WinPanel(float W, float H)
        {
            GUI.DrawTexture(new Rect(0, 0, W, H), dim);
            float pop = Mathf.Clamp01(stateTime * 3f), pulse = 1f + Mathf.Sin(stateTime * 4f) * 0.04f;
            var c = GUI.color; GUI.color = new Color(1, 1, 1, pop);
            float y = H * 0.14f;
            Shadowed(new Rect(0, y, W, U * 22), "<color=#FFC43A>Harika!</color>", title);
            int shown = Mathf.Min(earnedStars, Mathf.FloorToInt(stateTime * 3f));
            StarsRow(W / 2, y + U * 32, U * 20 * pop, shown, pulse);
            GUI.Box(C(y + U * 50, 86, 16), GUIContent.none, gold);
            GUI.Label(C(y + U * 50, 86, 15), "Bölüm Tamamlandı!", darkTxt);
            Shadowed(new Rect(0, y + U * 70, W, U * 8), "Skorun", txt);
            Shadowed(new Rect(0, y + U * 77, W, U * 14), board.Score.ToString("N0"), h1);
            GUI.color = c;

            bool hasNext = level.Number < Level.All.Length;
            float by = y + U * 97;
            if (Button(C(by, 72, 16), hasNext ? "Sonraki Seviye  ›" : "Tüm bölümler bitti!", gold))
            { int next = level.Number + 1; LeaveLevel(() => { if (hasNext) StartLevelOnline(next); else GoMap(); }); }
            if (Button(new Rect(W / 2 - U * 36, by + U * 20, U * 34, U * 13), "Ana Menü", blue)) LeaveLevel(GoMenu);
            if (Button(new Rect(W / 2 + U * 2, by + U * 20, U * 34, U * 13), "Tekrar", blue)) { int n = level.Number; LeaveLevel(() => StartLevelOnline(n)); }
        }

        void LosePanel(float W, float H)
        {
            GUI.DrawTexture(new Rect(0, 0, W, H), dim);
            float y = H * 0.26f;
            Shadowed(new Rect(0, y, W, U * 14), "Hamleler bitti!", h1);
            Shadowed(new Rect(0, y + U * 14, W, U * 8), "Hedefe çok az kaldı.", txt);
            float by = y + U * 30;
            if (!usedContinue)
            {
                if (Button(C(by, 76, 16), "Reklam izle: +5 hamle", green))
                    ads.ShowRewarded(ok => { if (ok) { usedContinue = true; board.AddMoves(5); SetState(State.Playing); } });
                by += U * 20;
            }
            if (Button(C(by, 76, 15), "Tekrar Dene", gold)) { int n = level.Number; LeaveLevel(() => StartLevelOnline(n)); }
            if (Button(C(by + U * 19, 76, 12), "Ana Menü", blue)) LeaveLevel(GoMenu);
        }

        void PausePanel(float W, float H)
        {
            GUI.DrawTexture(new Rect(0, 0, W, H), dim);
            float y = H * 0.28f;
            GUI.Box(C(y, 82, 82), GUIContent.none, panel);
            Shadowed(new Rect(0, y + U * 4, W, U * 12), "Duraklatıldı", h2);
            if (Button(C(y + U * 18, 64, 14), "Devam Et", gold)) SetState(State.Playing);
            if (Button(C(y + U * 35, 64, 12), "Baştan Başla", blue)) StartLevelOnline(level.Number);
            if (Button(C(y + U * 50, 64, 12), "Ses: " + (Sfx.On ? "Açık" : "Kapalı"), blue)) Sfx.On = !Sfx.On;
            if (Button(C(y + U * 65, 64, 12), "Ana Menü", blue)) GoMenu();
        }

        void OfflinePanel(float W, float H)
        {
            GUI.enabled = true;
            GUI.DrawTexture(new Rect(0, 0, W, H), dim);
            float y = H * 0.32f;
            GUI.Box(C(y, 84, 60), GUIContent.none, panel);
            Shadowed(new Rect(0, y + U * 4, W, U * 12), firstCheckDone ? "İnternet yok" : "Bağlanıyor...", h2);
            GUI.Label(new Rect(W / 2 - U * 38, y + U * 17, U * 76, U * 18), "CUBORA'yı oynamak için internet bağlantısı gerekiyor.", txt);
            if (firstCheckDone && Button(C(y + U * 40, 60, 14), net.Checking ? "Kontrol ediliyor..." : "Tekrar Dene", gold)) CheckNet();
        }
    }
}
