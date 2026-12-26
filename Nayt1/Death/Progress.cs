using System;

namespace Nayt1
{
    /// <summary>
    /// Seviye ve EXP yüzdesi.
    /// </summary>
    public class Progress
    {
        public int Level { get; set; }
        public double Exp { get; set; }

        /// <summary>Seviye ve yüzdeyi tek eksende toplar: Lv54 %50 = 5450.</summary>
        public double Total { get { return Level * 100 + Exp; } }

        public override string ToString() { return "Lv" + Level + " %" + Exp.ToString("0.00"); }

        /// <summary>
        /// Ölümden sonra okunan yüzdeye göre yeni durum. Yüzde büyük ölçüde yükseldiyse seviye düşmüştür;
        /// az yükseldiyse beklenmedik bir şey vardır.
        /// </summary>
        public Progress After(double exp)
        {
            if (exp < Exp) return new Progress { Level = Level, Exp = exp };
            if (exp - Exp < 50) throw new InvalidOperationException("EXP arttı; döngü durdu.");
            return new Progress { Level = Level - 1, Exp = exp };
        }

        /// <summary>Hedefin ALTINA düşmeden yapılabilecek en çok ölüm sayısı (aşağı yuvarlanır); loss: ölüm başına yüzde.</summary>
        public static int Deaths(Progress from, Progress to, double loss)
        {
            if (loss <= 0) return 0;
            double need = from.Total - to.Total;
            return need <= 0 ? 0 : (int)Math.Floor(need / loss + 1e-9);
        }
    }
}
