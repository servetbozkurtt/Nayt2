namespace Nayt1
{
    /// <summary>
    /// Progress tracking for death task.
    /// </summary>
    public class Progress
    {
        public int Level { get; set; }
        public double Exp { get; set; }
        public double Total => Level * 100 + Exp; // Simplified calculation

        /// <summary>
        /// Creates an After progress change.
        /// </summary>
        /// <param name="exp">New EXP value.</param>
        /// <returns>New Progress instance.</returns>
        public Progress After(double exp)
        {
            return new Progress { Level = Level, Exp = exp };
        }

        /// <summary>
        /// Calculates number of deaths needed.
        /// </summary>
        /// <param name="now">Current progress.</param>
        /// <param name="target">Target progress.</param>
        /// <param name="loss">EXP loss per death.</param>
        /// <returns>Number of deaths.</returns>
        public static int Deaths(Progress now, Progress target, double loss)
        {
            if (loss <= 0) return 0;
            double needed = target.Total - now.Total;
            if (needed <= 0) return 0;
            return (int)Math.Ceiling(needed / loss);
        }
    }
}