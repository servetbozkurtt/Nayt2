namespace Nayt1
{
    public class Item
    {
        public string Icon { get; set; }
        public string Label { get; set; }
        public bool Store { get; set; }
        /// <summary>Store=true iken: warehouse'a hiç girme, yalnızca Magic Bag'e al (kullanıcı seçer).</summary>
        public bool MagicBagOnly { get; set; }
        /// <summary>VIP'e aktarılırken üstte kalacak adet (yığınlar için). 0 = hepsi gider.</summary>
        public int KeepCount { get; set; }
        /// <summary>Ağırlık kapasiteye yaklaşınca çöpe atılacak eşya (taşınmaz, VIP/Magic Bag'e girmez).</summary>
        public bool Trash { get; set; }
    }
}
