using System.Collections.Generic;

namespace Cubora.Core
{
    public class LevelData
    {
        public int Number, Width, Height, TargetTier, BestMoves;
        public Dir[] Solution;
        public List<(int x, int y)> Walls = new List<(int x, int y)>();
        public List<(int x, int y, int tier)> Cubes = new List<(int x, int y, int tier)>();

        public int MoveLimit => BestMoves + 4;
        public int Stars(int moves) => moves <= BestMoves ? 3 : moves <= BestMoves + 2 ? 2 : 1;

        // Koordinat: x sağa, y yukarı (ekranda ileri). Tier 0 = mavi 2, 1 = sarı 4, 2 = mor 8, 3 = kırmızı 16.
        // Her bölümün en kısa çözümü bir çözücüyle doğrulandı.
        public static readonly LevelData[] All =
        {
            new LevelData { Number = 1, Width = 4, Height = 4, TargetTier = 1, BestMoves = 2,
                Solution = new[] { Dir.Up, Dir.Left },
                Walls = { (2, 1) },
                Cubes = { (0, 0, 0), (3, 3, 0) } },

            new LevelData { Number = 2, Width = 4, Height = 4, TargetTier = 2, BestMoves = 2,
                Solution = new[] { Dir.Left, Dir.Up },
                Walls = { (1, 2) },
                Cubes = { (0, 0, 0), (3, 0, 0), (3, 3, 1) } },

            new LevelData { Number = 3, Width = 5, Height = 5, TargetTier = 2, BestMoves = 3,
                Solution = new[] { Dir.Down, Dir.Left, Dir.Left },
                Walls = { (2, 2), (2, 4), (2, 1) },
                Cubes = { (4, 4, 0), (1, 1, 0), (3, 3, 0), (0, 0, 0) } },

            new LevelData { Number = 4, Width = 5, Height = 5, TargetTier = 2, BestMoves = 4,
                Solution = new[] { Dir.Up, Dir.Right, Dir.Up, Dir.Left },
                Walls = { (4, 2), (0, 3), (2, 4), (2, 0) },
                Cubes = { (2, 2, 0), (0, 1, 1), (1, 0, 0), (3, 4, 0), (0, 4, 0) } },

            new LevelData { Number = 5, Width = 5, Height = 5, TargetTier = 3, BestMoves = 5,
                Solution = new[] { Dir.Left, Dir.Down, Dir.Right, Dir.Down, Dir.Left },
                Walls = { (1, 3), (3, 1), (2, 2), (0, 0) },
                Cubes = { (1, 0, 0), (4, 1, 0), (0, 4, 0), (3, 4, 0), (4, 4, 1), (0, 2, 1) } },
        };
    }
}
