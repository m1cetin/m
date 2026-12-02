namespace Cubora.Core
{
    /// Bölüm tanımı. Layout: üst satır önce; '.' normal, '#' boşluk, '1' tek kat buz, '2' çift kat buz.
    public class Level
    {
        public int Number, Width, Height, Colors, Moves;
        public string[] Layout;
        public int[] Collect;      // renk başına toplanacak taş (0 = yok)
        public bool ClearIce;      // tüm buzları kır
        public int ScoreGoal;      // en az bu kadar puan
        public int Star2, Star3;   // 2 ve 3 yıldız için puan

        static string[] Square(int w, int h)
        {
            var rows = new string[h];
            for (int i = 0; i < h; i++) rows[i] = new string('.', w);
            return rows;
        }

        // Renkler: 0 kırmızı, 1 turuncu, 2 sarı, 3 yeşil, 4 mavi, 5 mor
        public static readonly Level[] All =
        {
            new Level { Number = 1, Width = 7, Height = 7, Colors = 5, Moves = 20, Layout = Square(7, 7),
                Collect = new[] { 15, 0, 0, 0, 0 }, Star2 = 1000, Star3 = 1600 },

            new Level { Number = 2, Width = 7, Height = 8, Colors = 5, Moves = 24, Layout = Square(7, 8),
                Collect = new[] { 0, 0, 20, 0, 20 }, Star2 = 1850, Star3 = 2700 },

            new Level { Number = 3, Width = 8, Height = 8, Colors = 5, Moves = 22, ClearIce = true, Layout = new[] {
                "........",
                "........",
                "..1111..",
                "..1111..",
                "..1111..",
                "..1111..",
                "........",
                "........" }, Star2 = 1450, Star3 = 2500 },

            new Level { Number = 4, Width = 8, Height = 8, Colors = 5, Moves = 22, ScoreGoal = 2200, Layout = new[] {
                "#......#",
                "........",
                "........",
                "........",
                "........",
                "........",
                "........",
                "#......#" }, Star2 = 2300, Star3 = 2550 },

            new Level { Number = 5, Width = 8, Height = 9, Colors = 6, Moves = 26, Layout = Square(8, 9),
                Collect = new[] { 0, 0, 0, 22, 0, 0 }, Star2 = 1600, Star3 = 2300 },

            new Level { Number = 6, Width = 8, Height = 8, Colors = 5, Moves = 25, ClearIce = true, Layout = new[] {
                "........",
                ".1....1.",
                "..1111..",
                "...22...",
                "...22...",
                "..1111..",
                ".1....1.",
                "........" }, Star2 = 2000, Star3 = 3100 },

            new Level { Number = 7, Width = 8, Height = 9, Colors = 6, Moves = 26, Layout = new[] {
                "##....##",
                "#......#",
                "........",
                "........",
                "........",
                "........",
                "........",
                "#......#",
                "##....##" },
                Collect = new[] { 18, 0, 0, 0, 18, 0 }, Star2 = 1600, Star3 = 2300 },

            new Level { Number = 8, Width = 9, Height = 9, Colors = 6, Moves = 34, ClearIce = true, Layout = new[] {
                ".........",
                ".111.111.",
                ".1.....1.",
                ".1..#..1.",
                "...###...",
                ".1..#..1.",
                ".1.....1.",
                ".111.111.",
                "........." }, Star2 = 1750, Star3 = 2500 },

            new Level { Number = 9, Width = 9, Height = 9, Colors = 6, Moves = 28, Layout = new[] {
                "....#....",
                "....#....",
                ".........",
                ".........",
                "##.....##",
                ".........",
                ".........",
                "....#....",
                "....#...." },
                Collect = new[] { 0, 20, 0, 0, 0, 20 }, Star2 = 1700, Star3 = 2200 },

            new Level { Number = 10, Width = 9, Height = 9, Colors = 6, Moves = 36, ClearIce = true, Layout = new[] {
                ".........",
                ".1.....1.",
                "..1...1..",
                "....2....",
                "...111...",
                "....2....",
                "..1...1..",
                ".1.....1.",
                "........." },
                Collect = new[] { 0, 0, 15, 0, 0, 0 }, Star2 = 2300, Star3 = 3200 },
        };
    }
}
