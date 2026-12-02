using System;
using System.Collections.Generic;

namespace Cubora.Core
{
    public enum Special { None, RocketH, RocketV, Bomb, ColorBall }

    public struct Piece
    {
        public int Id, Color; public Special Special;
        public bool Empty => Id == 0;
        public const int NoColor = 99; // renk küresinin rengi yok
    }

    public class Cleared { public int Id, X, Y, Color; public Special Special; }
    public class Created { public Piece Piece; public int X, Y; }
    public class Fall { public int Id, X, Y; }                       // taş (X,Y)'ye düşer
    public class Spawn { public Piece Piece; public int X, Y, Above; } // tahtanın üstünden 'Above' sıra yukarıdan gelir

    /// Bir zincir adımı: patlayanlar, oluşan özel taşlar, kırılan buzlar, düşen ve yeni gelen taşlar.
    public class Step
    {
        public int Combo, Score;
        public List<Cleared> Cleared = new List<Cleared>();
        public List<Created> Created = new List<Created>();
        public List<int> IceHitX = new List<int>(), IceHitY = new List<int>();
        public List<Fall> Falls = new List<Fall>();
        public List<Spawn> Spawns = new List<Spawn>();
        public List<Special> Triggered = new List<Special>();
    }

    public class MoveResult
    {
        public List<Step> Steps = new List<Step>();
        public bool Shuffled; // hamle kalmadığı için tahta karıştırıldı
    }

    /// Unity'den bağımsız üçlü eşleştirme kuralları. x sağa, y yukarı (y=0 en alt). Taşlar aşağı düşer.
    public class Match3Board
    {
        public readonly int Width, Height, Colors;
        public readonly bool[,] Hole;
        public readonly int[,] Ice;
        public readonly Piece[,] Grid;
        public readonly int[] Collected;
        public int Score, MovesLeft, IceLeft;
        readonly Random rng; int nextId = 1;
        readonly Level level;

        public Match3Board(Level lv, int seed)
        {
            level = lv; Width = lv.Width; Height = lv.Height; Colors = lv.Colors; MovesLeft = lv.Moves;
            rng = new Random(seed);
            Hole = new bool[Width, Height]; Ice = new int[Width, Height]; Grid = new Piece[Width, Height];
            Collected = new int[Colors];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    char c = lv.Layout[Height - 1 - y][x];
                    Hole[x, y] = c == '#';
                    Ice[x, y] = c == '1' ? 1 : c == '2' ? 2 : 0;
                    IceLeft += Ice[x, y];
                }
            Fill();
            if (!HasMove()) Shuffle();
        }

        public bool Valid(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && !Hole[x, y];

        Piece NewPiece(int color, Special s = Special.None) => new Piece { Id = nextId++, Color = color, Special = s };

        void Fill()
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    if (Hole[x, y]) continue;
                    int c; int guard = 0;
                    do { c = rng.Next(Colors); } while (++guard < 50 && MakesRun(x, y, c));
                    Grid[x, y] = NewPiece(c);
                }
        }

        bool Same(int x, int y, int c) => Valid(x, y) && !Grid[x, y].Empty && Grid[x, y].Color == c;
        bool MakesRun(int x, int y, int c) => (Same(x - 1, y, c) && Same(x - 2, y, c)) || (Same(x, y - 1, c) && Same(x, y - 2, c));

        // ---------- Hedefler ----------
        public bool GoalsDone()
        {
            for (int i = 0; i < Colors; i++) if (level.Collect != null && i < level.Collect.Length && Collected[i] < level.Collect[i]) return false;
            if (level.ClearIce && IceLeft > 0) return false;
            if (Score < level.ScoreGoal) return false;
            return true;
        }

        public int Stars() => !GoalsDone() ? 0 : Score >= level.Star3 ? 3 : Score >= level.Star2 ? 2 : 1;

        public void AddMoves(int n) => MovesLeft += n;

        // ---------- Hamle ----------
        public bool Adjacent(int ax, int ay, int bx, int by) => Math.Abs(ax - bx) + Math.Abs(ay - by) == 1;

        /// Geçersiz hamlede null döner ve tahta değişmez.
        public MoveResult TrySwap(int ax, int ay, int bx, int by)
        {
            if (MovesLeft <= 0 || !Valid(ax, ay) || !Valid(bx, by) || !Adjacent(ax, ay, bx, by)) return null;
            Piece a = Grid[ax, ay], b = Grid[bx, by];
            if (a.Empty || b.Empty) return null;

            var res = new MoveResult();
            Swap(ax, ay, bx, by);

            bool specialCombo = a.Special == Special.ColorBall || b.Special == Special.ColorBall || (a.Special != Special.None && b.Special != Special.None);
            if (specialCombo)
            {
                var clear = new HashSet<int>();
                // a artık (bx,by)'de, b (ax,ay)'de
                if (a.Special == Special.ColorBall && b.Special == Special.ColorBall)
                    for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) clear.Add(K(x, y));
                else if (a.Special == Special.ColorBall || b.Special == Special.ColorBall)
                {
                    var ball = a.Special == Special.ColorBall ? a : b; var other = ball.Id == a.Id ? b : a;
                    int bxp = ball.Id == a.Id ? bx : ax, byp = ball.Id == a.Id ? by : ay;
                    clear.Add(K(bxp, byp));
                    for (int y = 0; y < Height; y++)
                        for (int x = 0; x < Width; x++)
                            if (Valid(x, y) && !Grid[x, y].Empty && Grid[x, y].Color == other.Color)
                            {
                                // renk küresi + özel taş: o renkteki tüm taşlar o özelliği kazanır
                                if (other.Special != Special.None && other.Special != Special.ColorBall)
                                {
                                    var p = Grid[x, y];
                                    p.Special = other.Special == Special.Bomb ? Special.Bomb : (rng.Next(2) == 0 ? Special.RocketH : Special.RocketV);
                                    Grid[x, y] = p;
                                }
                                clear.Add(K(x, y));
                            }
                }
                else
                {
                    // iki özel taş: daha büyük etki
                    bool bombs = a.Special == Special.Bomb && b.Special == Special.Bomb;
                    bool rocketBomb = (a.Special == Special.Bomb) != (b.Special == Special.Bomb);
                    if (bombs) Area(bx, by, 2, clear);
                    else if (rocketBomb) { for (int d = -1; d <= 1; d++) { Row(by + d, clear); Col(bx + d, clear); } }
                    else { Row(by, clear); Col(bx, clear); }
                    clear.Add(K(ax, ay)); clear.Add(K(bx, by));
                    // kendi etkileri tekrar tetiklenmesin
                    var pa = Grid[ax, ay]; pa.Special = Special.None; Grid[ax, ay] = pa;
                    var pb = Grid[bx, by]; pb.Special = Special.None; Grid[bx, by] = pb;
                }
                MovesLeft--;
                var first = new Step { Combo = 1 };
                Resolve(clear, new List<Created>(), first);
                res.Steps.Add(first);
                Cascade(res, 2, ax, ay, bx, by);
                return res;
            }

            var groups = FindGroups();
            if (groups.Count == 0) { Swap(ax, ay, bx, by); return null; }
            MovesLeft--;
            Cascade(res, 1, ax, ay, bx, by);
            return res;
        }

        void Cascade(MoveResult res, int combo, int ax, int ay, int bx, int by)
        {
            while (true)
            {
                var groups = FindGroups();
                if (groups.Count == 0) break;
                var step = new Step { Combo = combo };
                var clear = new HashSet<int>(); var created = new List<Created>();
                foreach (var g in groups)
                {
                    foreach (int k in g.Cells) clear.Add(k);
                    Special sp = g.MaxRun >= 5 ? Special.ColorBall : g.HasH && g.HasV ? Special.Bomb : g.MaxRun == 4 ? (g.LongIsH ? Special.RocketH : Special.RocketV) : Special.None;
                    if (sp == Special.None) continue;
                    int at = g.Cells.Contains(K(ax, ay)) && combo == 1 ? K(ax, ay) : g.Cells.Contains(K(bx, by)) && combo == 1 ? K(bx, by) : g.Center;
                    int color = sp == Special.ColorBall ? Piece.NoColor : g.Color;
                    created.Add(new Created { Piece = NewPiece(color, sp), X = at % Width, Y = at / Width });
                    step.Score += sp == Special.ColorBall ? 200 : sp == Special.Bomb ? 120 : 60;
                }
                Resolve(clear, created, step);
                res.Steps.Add(step);
                combo++;
            }
            if (!HasMove()) { Shuffle(); res.Shuffled = true; }
        }

        int K(int x, int y) => y * Width + x;
        void Row(int y, HashSet<int> s) { if (y < 0 || y >= Height) return; for (int x = 0; x < Width; x++) s.Add(K(x, y)); }
        void Col(int x, HashSet<int> s) { if (x < 0 || x >= Width) return; for (int y = 0; y < Height; y++) s.Add(K(x, y)); }
        void Area(int cx, int cy, int r, HashSet<int> s) { for (int y = cy - r; y <= cy + r; y++) for (int x = cx - r; x <= cx + r; x++) if (x >= 0 && y >= 0 && x < Width && y < Height) s.Add(K(x, y)); }

        /// Patlatma: özel taşları zincirleme tetikler, buzu kırar, sayar, sonra düşürür ve doldurur.
        void Resolve(HashSet<int> clear, List<Created> created, Step step)
        {
            var keep = new HashSet<int>(); foreach (var c in created) keep.Add(K(c.X, c.Y));
            var queue = new Queue<int>(clear); var done = new HashSet<int>();
            while (queue.Count > 0)
            {
                int k = queue.Dequeue(); if (!done.Add(k)) continue;
                int x = k % Width, y = k / Width;
                if (!Valid(x, y) || Grid[x, y].Empty) continue;
                var p = Grid[x, y];
                if (p.Special != Special.None && !(keep.Contains(k) && Grid[x, y].Special == Special.None))
                {
                    var extra = new HashSet<int>();
                    if (p.Special == Special.RocketH) Row(y, extra);
                    else if (p.Special == Special.RocketV) Col(x, extra);
                    else if (p.Special == Special.Bomb) Area(x, y, 1, extra);
                    else if (p.Special == Special.ColorBall)
                    {
                        int target = MostCommonColor();
                        for (int yy = 0; yy < Height; yy++) for (int xx = 0; xx < Width; xx++)
                                if (Valid(xx, yy) && !Grid[xx, yy].Empty && Grid[xx, yy].Color == target) extra.Add(K(xx, yy));
                    }
                    step.Triggered.Add(p.Special);
                    foreach (int e in extra) if (!done.Contains(e)) queue.Enqueue(e);
                }
            }

            foreach (int k in done)
            {
                int x = k % Width, y = k / Width;
                if (!Valid(x, y) || Grid[x, y].Empty) continue;
                var p = Grid[x, y];
                step.Cleared.Add(new Cleared { Id = p.Id, X = x, Y = y, Color = p.Color, Special = p.Special });
                if (p.Color >= 0 && p.Color < Colors) Collected[p.Color]++;
                if (Ice[x, y] > 0) { Ice[x, y]--; IceLeft--; step.IceHitX.Add(x); step.IceHitY.Add(y); }
                Grid[x, y] = default(Piece);
                step.Score += 10 * step.Combo;
            }
            foreach (var c in created) { Grid[c.X, c.Y] = c.Piece; step.Created.Add(c); }
            Score += step.Score;
            Gravity(step);
        }

        int MostCommonColor()
        {
            var n = new int[Colors];
            for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++)
                    if (Valid(x, y) && !Grid[x, y].Empty && Grid[x, y].Color < Colors) n[Grid[x, y].Color]++;
            int best = 0; for (int i = 1; i < Colors; i++) if (n[i] > n[best]) best = i;
            return best;
        }

        void Gravity(Step step)
        {
            for (int x = 0; x < Width; x++)
            {
                var cells = new List<int>(); for (int y = 0; y < Height; y++) if (!Hole[x, y]) cells.Add(y);
                var pieces = new List<Piece>(); foreach (int y in cells) if (!Grid[x, y].Empty) pieces.Add(Grid[x, y]);
                for (int i = 0; i < cells.Count; i++)
                {
                    int y = cells[i];
                    if (i < pieces.Count)
                    {
                        var p = pieces[i];
                        if (Grid[x, y].Id != p.Id) step.Falls.Add(new Fall { Id = p.Id, X = x, Y = y });
                        Grid[x, y] = p;
                    }
                    else
                    {
                        int c; int guard = 0;
                        do { c = rng.Next(Colors); } while (++guard < 4 && MakesRun(x, y, c)); // ara sıra hazır eşleşme gelsin
                        var p = NewPiece(c); Grid[x, y] = p;
                        step.Spawns.Add(new Spawn { Piece = p, X = x, Y = y, Above = i - pieces.Count + 1 });
                    }
                }
            }
        }

        // ---------- Eşleşme bulma ----------
        class Group { public HashSet<int> Cells = new HashSet<int>(); public int Color, MaxRun, Center; public bool HasH, HasV, LongIsH; }

        List<Group> FindGroups()
        {
            var runs = new List<List<int>>(); var runIsH = new List<bool>();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width;)
                {
                    int len = RunLen(x, y, 1, 0);
                    if (len >= 3) { var r = new List<int>(); for (int i = 0; i < len; i++) r.Add(K(x + i, y)); runs.Add(r); runIsH.Add(true); }
                    x += Math.Max(1, len);
                }
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height;)
                {
                    int len = RunLen(x, y, 0, 1);
                    if (len >= 3) { var r = new List<int>(); for (int i = 0; i < len; i++) r.Add(K(x, y + i)); runs.Add(r); runIsH.Add(false); }
                    y += Math.Max(1, len);
                }

            // ortak hücresi olan koşuları birleştir
            var groups = new List<Group>(); var owner = new Dictionary<int, Group>();
            for (int i = 0; i < runs.Count; i++)
            {
                Group g = null;
                foreach (int k in runs[i]) if (owner.TryGetValue(k, out var og)) { g = og; break; }
                if (g == null) { g = new Group { Color = Grid[runs[i][0] % Width, runs[i][0] / Width].Color }; groups.Add(g); }
                foreach (int k in runs[i]) { g.Cells.Add(k); owner[k] = g; }
                if (runIsH[i]) g.HasH = true; else g.HasV = true;
                if (runs[i].Count > g.MaxRun) { g.MaxRun = runs[i].Count; g.LongIsH = runIsH[i]; g.Center = runs[i][runs[i].Count / 2]; }
            }
            return groups;
        }

        int RunLen(int x, int y, int dx, int dy)
        {
            if (!Valid(x, y) || Grid[x, y].Empty || Grid[x, y].Color >= Colors) return 0;
            int c = Grid[x, y].Color, n = 1;
            while (Same(x + dx * n, y + dy * n, c)) n++;
            return n;
        }

        void Swap(int ax, int ay, int bx, int by) { var t = Grid[ax, ay]; Grid[ax, ay] = Grid[bx, by]; Grid[bx, by] = t; }

        // ---------- Olası hamleler ve karıştırma ----------
        public bool HasMove() => FindMove(out _, out _, out _, out _);

        /// İpucu için geçerli bir hamle bulur.
        public bool FindMove(out int ax, out int ay, out int bx, out int by)
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    for (int d = 0; d < 2; d++)
                    {
                        int x2 = x + (d == 0 ? 1 : 0), y2 = y + (d == 1 ? 1 : 0);
                        if (!Valid(x, y) || !Valid(x2, y2)) continue;
                        if (SwapWorks(x, y, x2, y2)) { ax = x; ay = y; bx = x2; by = y2; return true; }
                    }
            ax = ay = bx = by = -1; return false;
        }

        public bool SwapWorks(int ax, int ay, int bx, int by)
        {
            Piece a = Grid[ax, ay], b = Grid[bx, by];
            if (a.Empty || b.Empty) return false;
            if (a.Special == Special.ColorBall || b.Special == Special.ColorBall) return true;
            if (a.Special != Special.None && b.Special != Special.None) return true;
            Swap(ax, ay, bx, by);
            bool ok = RunLen2(ax, ay) || RunLen2(bx, by);
            Swap(ax, ay, bx, by);
            return ok;
        }

        bool RunLen2(int x, int y)
        {
            if (Grid[x, y].Color >= Colors) return false;
            int c = Grid[x, y].Color;
            int h = 1; for (int i = 1; Same(x - i, y, c); i++) h++; for (int i = 1; Same(x + i, y, c); i++) h++;
            int v = 1; for (int i = 1; Same(x, y - i, c); i++) v++; for (int i = 1; Same(x, y + i, c); i++) v++;
            return h >= 3 || v >= 3;
        }

        public void Shuffle()
        {
            var list = new List<Piece>();
            for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) if (Valid(x, y)) list.Add(Grid[x, y]);
            for (int attempt = 0; attempt < 200; attempt++)
            {
                for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = list[i]; list[i] = list[j]; list[j] = t; }
                int n = 0;
                for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) if (Valid(x, y)) Grid[x, y] = list[n++];
                if (FindGroups().Count == 0 && HasMove()) return;
            }
            Fill(); // çok nadir: yeniden doldur
            if (!HasMove()) Shuffle();
        }
    }
}
