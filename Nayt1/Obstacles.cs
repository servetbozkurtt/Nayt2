using System;
using System.Collections.Generic;
using System.Drawing;

namespace Nayt1
{
    /// <summary>
    /// Yürürken çarpılan yerlerin haritası ve bunların çevresinden yol bulma. Oyunda engelleri okuyacak bir şey yok: yalnızca çarpınca
    /// öğrenilir. Program açık kaldıkça hatırlanır, böylece her doğuşta aynı kapıya yeniden çarpılmaz.
    /// </summary>
    public class Obstacles
    {
        struct Block { public double X, Y, R; }

        // Karakter duvara değerken engelin içinde sayılır (Ahead < Radius): Free yalnızca duvardan uzaklaşan ya da ona paralel yöne izin verir.
        const double Ahead = 1.6, Radius = 2.2, Spacing = 2.5, MaxRadius = 5; // birim
        const int FirstWidth = 1, MaxWidth = 5; // çarpılan yerin iki yanına kaçar parça işaretlenir
        const int Margin = 40, MaxBlocks = 300;
        const double Penalty = 200; // engelli hücre yasak değil, çok pahalı: yanlış öğrenilen engel yolu tümden kapatmasın
        readonly List<Block> blocks = new List<Block>();
        readonly List<Point> hits = new List<Point>();
        readonly HashSet<Point> passed = new HashSet<Point>();

        /// <summary>Şu anki hâli saklar; dönen işlev o hâle geri alır (sıkışınca yanlış yönle öğrenilen engeller atılsın).</summary>
        public Action Save()
        {
            var b = blocks.ToArray(); var h = hits.ToArray();
            return () => { blocks.Clear(); blocks.AddRange(b); hits.Clear(); hits.AddRange(h); };
        }

        public int Count { get { return blocks.Count; } }
        public void Clear() { blocks.Clear(); hits.Clear(); passed.Clear(); }

        /// <summary>
        /// heading yönünde yürürken from noktasında takıldı: önünde, yürüyüşe dik bir duvar varsayılır. Aynı yerde yeniden
        /// takılınca duvar daha geniş sayılır.
        /// </summary>
        public void Add(Point from, double heading)
        {
            int again = hits.FindAll(p => Square(p.X - from.X) + Square(p.Y - from.Y) <= 9).Count;
            hits.Add(from);
            if (hits.Count > MaxBlocks) hits.RemoveAt(0);
            double a = heading * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
            int width = Math.Min(MaxWidth, FirstWidth + again);
            for (int i = -width; i <= width; i++)
            {
                var b = new Block { X = from.X + Ahead * cos - i * Spacing * sin, Y = from.Y + Ahead * sin + i * Spacing * cos, R = Radius };
                int same = blocks.FindIndex(old => Square(old.X - b.X) + Square(old.Y - b.Y) < 1);
                if (same >= 0)
                {
                    // Bilinen engele yeniden çarpıldı: sanılandan büyükmüş, büyüt (yoksa aynı yol yeniden seçilir).
                    b = blocks[same]; b.R = Math.Min(MaxRadius, Math.Max(Radius, b.R) + 0.5); blocks[same] = b;
                    continue;
                }
                if (i != 0 && passed.Contains(new Point((int)Math.Round(b.X), (int)Math.Round(b.Y)))) continue; // oradan geçilmişti
                blocks.Add(b);
            }
            while (blocks.Count > MaxBlocks) blocks.RemoveAt(0);
        }

        /// <summary>Karakter buradan geçti: üstüne düşen engel tahminleri yanlışmış, küçültülür ya da silinir.</summary>
        public void Passed(Point p)
        {
            if (passed.Count > 20000) passed.Clear();
            passed.Add(p);
            if (hits.Exists(h => Square(h.X - p.X) + Square(h.Y - p.Y) <= 2)) return; // duvarın dibi
            for (int i = blocks.Count - 1; i >= 0; i--)
            {
                var b = blocks[i];
                double distance = Math.Sqrt(Square(b.X - p.X) + Square(b.Y - p.Y));
                if (distance >= b.R) continue;
                b.R = distance - 0.2;
                if (b.R < 0.8) blocks.RemoveAt(i); else blocks[i] = b;
            }
        }

        static double Square(double v) { return v * v; }

        /// <summary>İki nokta arası düz yol bilinen engellere girmiyor mu? Engelin içinden başlıyorsa dışarı doğru gitmek serbesttir.</summary>
        public bool Free(Point from, Point to)
        {
            double dx = to.X - from.X, dy = to.Y - from.Y, length = dx * dx + dy * dy;
            foreach (var b in blocks)
            {
                double bx = b.X - from.X, by = b.Y - from.Y, dot = bx * dx + by * dy;
                if (Square(bx) + Square(by) < b.R * b.R) { if (dot > 0) return false; continue; }
                double t = length == 0 ? 0 : Math.Max(0, Math.Min(1, dot / length));
                if (Square(bx - t * dx) + Square(by - t * dy) < b.R * b.R) return false;
            }
            return true;
        }

        /// <summary>from'dan to'ya engelleri dolaşan yol (1 birimlik ızgarada en kısa); from dahil değil, to dahil.</summary>
        public List<Point> Path(Point from, Point to)
        {
            int left = Math.Min(from.X, to.X) - Margin, top = Math.Min(from.Y, to.Y) - Margin;
            int w = Math.Abs(from.X - to.X) + 2 * Margin + 1, h = Math.Abs(from.Y - to.Y) + 2 * Margin + 1;
            var cost = new float[w * h]; var from_ = new int[w * h]; var best = new double[w * h]; var closed = new bool[w * h];
            for (int i = 0; i < cost.Length; i++) { cost[i] = 1; best[i] = double.MaxValue; from_[i] = -1; }
            foreach (var b in blocks)
                for (int y = (int)Math.Floor(b.Y - b.R); y <= b.Y + b.R; y++)
                    for (int x = (int)Math.Floor(b.X - b.R); x <= b.X + b.R; x++)
                        if (x >= left && y >= top && x < left + w && y < top + h && Square(x - b.X) + Square(y - b.Y) < b.R * b.R) cost[(y - top) * w + x - left] = (float)Penalty;

            int start = (from.Y - top) * w + from.X - left, goal = (to.Y - top) * w + to.X - left;
            var open = new SortedSet<Tuple<double, int>>();
            best[start] = 0; open.Add(Tuple.Create(0.0, start));
            while (open.Count > 0)
            {
                var top_ = open.Min; open.Remove(top_);
                int at = top_.Item2;
                if (closed[at]) continue;
                if (at == goal) break;
                closed[at] = true;
                int ax = at % w, ay = at / w;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = ax + dx, y = ay + dy;
                        if ((dx == 0 && dy == 0) || x < 0 || y < 0 || x >= w || y >= h) continue;
                        int next = y * w + x;
                        double value = best[at] + (dx != 0 && dy != 0 ? 1.4142 : 1) * cost[next];
                        if (value >= best[next]) continue;
                        best[next] = value; from_[next] = at;
                        open.Add(Tuple.Create(value + Math.Sqrt(Square(x + left - to.X) + Square(y + top - to.Y)), next));
                    }
            }
            var path = new List<Point>();
            for (int at = goal; at != start && at >= 0; at = from_[at]) path.Add(new Point(at % w + left, at / w + top));
            path.Reverse();
            return path;
        }

        /// <summary>Şimdi yönelinecek nokta: hedef düz gidilebiliyorsa hedef, yoksa yolun düz gidilebilen en uzak noktası.</summary>
        public Point Aim(Point here, Point target)
        {
            if (Free(here, target)) return target;
            var path = Path(here, target);
            for (int i = path.Count - 1; i >= 3; i--) if (Free(here, path[i])) return path[i];
            return path.Count == 0 ? target : path[Math.Min(path.Count - 1, 4)];
        }
    }
}
