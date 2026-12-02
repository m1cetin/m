using System.Collections.Generic;

namespace Cubora.Core
{
    public enum Dir { Up, Down, Left, Right }

    public struct Cube { public int Id, X, Y, Tier; }

    public struct MoveEvent { public int Id, ToX, ToY; public int MergedIntoId; } // MergedIntoId = -1 ise birleşme yok

    /// Unity'den bağımsız oyun kuralları. Kaydırınca tüm küpler o yöne kayar;
    /// aynı renkte (aynı tier) bir küpe çarpan küp onunla birleşir ve bir üst renge geçer.
    public class Board
    {
        public readonly int Width, Height;
        readonly bool[,] walls;
        public List<Cube> Cubes = new List<Cube>();
        public int MovesUsed { get; private set; }
        readonly Stack<(List<Cube>, int)> history = new Stack<(List<Cube>, int)>();
        int nextId;

        public Board(LevelData level)
        {
            Width = level.Width; Height = level.Height;
            walls = new bool[Width, Height];
            foreach (var w in level.Walls) walls[w.x, w.y] = true;
            foreach (var c in level.Cubes) Cubes.Add(new Cube { Id = nextId++, X = c.x, Y = c.y, Tier = c.tier });
        }

        public bool IsWall(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height || walls[x, y];

        int IndexAt(int x, int y) { for (int i = 0; i < Cubes.Count; i++) if (Cubes[i].X == x && Cubes[i].Y == y) return i; return -1; }

        /// Hamleyi uygular. Hiçbir küp hareket etmezse hamle sayılmaz ve boş liste döner.
        public List<MoveEvent> Move(Dir d)
        {
            int dx = d == Dir.Left ? -1 : d == Dir.Right ? 1 : 0;
            int dy = d == Dir.Down ? -1 : d == Dir.Up ? 1 : 0;
            var snapshot = new List<Cube>(Cubes);

            // Gidilen yöne en yakın küpler önce hareket eder
            var order = new List<int>(); foreach (var c in Cubes) order.Add(c.Id);
            order.Sort((a, b) => Key(Find(b), dx, dy).CompareTo(Key(Find(a), dx, dy)));

            var events = new List<MoveEvent>();
            var mergedThisMove = new HashSet<int>();
            foreach (int id in order)
            {
                int i = IndexOf(id); if (i < 0) continue;
                var c = Cubes[i]; int x = c.X, y = c.Y; int mergedInto = -1;
                while (true)
                {
                    int nx = x + dx, ny = y + dy;
                    if (IsWall(nx, ny)) break;
                    int j = IndexAt(nx, ny);
                    if (j >= 0)
                    {
                        var o = Cubes[j];
                        if (o.Tier == c.Tier && !mergedThisMove.Contains(o.Id))
                        {
                            o.Tier++; Cubes[j] = o; mergedThisMove.Add(o.Id); mergedInto = o.Id; x = nx; y = ny;
                        }
                        break;
                    }
                    x = nx; y = ny;
                }
                if (x == c.X && y == c.Y) continue;
                events.Add(new MoveEvent { Id = id, ToX = x, ToY = y, MergedIntoId = mergedInto });
                if (mergedInto >= 0) Cubes.RemoveAt(IndexOf(id));
                else { c.X = x; c.Y = y; Cubes[IndexOf(id)] = c; }
            }
            if (events.Count > 0) { history.Push((snapshot, MovesUsed)); MovesUsed++; }
            return events;
        }

        public bool Undo()
        {
            if (history.Count == 0) return false;
            var (cubes, moves) = history.Pop(); Cubes = cubes; MovesUsed = moves; return true;
        }

        public bool HasTier(int tier) { foreach (var c in Cubes) if (c.Tier >= tier) return true; return false; }

        static int Key(Cube c, int dx, int dy) => c.X * dx + c.Y * dy;
        Cube Find(int id) => Cubes[IndexOf(id)];
        int IndexOf(int id) { for (int i = 0; i < Cubes.Count; i++) if (Cubes[i].Id == id) return i; return -1; }
    }
}
