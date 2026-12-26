namespace Nayt1
{
    /// <summary>Bekleme süresi dolunca otomatik basılan skill/tuş.</summary>
    public class TimedSkill
    {
        public string Name { get; set; }
        /// <summary>Skill barı sayfası ("F1".."F8" ya da boş = sayfa değiştirme).</summary>
        public string Page { get; set; }
        /// <summary>Basılacak rakam tuşu (0-9).</summary>
        public string Key { get; set; }
        /// <summary>Basıldıktan sonra bir sonrakine kadar beklenecek süre (sn).</summary>
        public double CooldownSeconds { get; set; }
        public bool Enabled { get; set; }
        /// <summary>"Süre" (yalnızca bekleme süresi), "HP altında" ya da "MP altında" (pot/heal).</summary>
        public string Trigger { get; set; }
        /// <summary>Trigger HP/MP ise eşik yüzdesi: oran bunun altına inince basılır.</summary>
        public int Percent { get; set; }
    }
}
