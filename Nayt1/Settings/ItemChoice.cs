namespace Nayt1
{
    /// <summary>"Ne olsun" açılır listesinin seçenekleri ve Item ile dönüşümü. Metinler yalnızca burada tanımlı.</summary>
    public static class ItemChoice
    {
        public const string Keep = "Üstümde kalsın";
        public const string Warehouse = "VIP'e Aktar";
        public const string BagOnly = "Sadece Magic Bag'e al";
        public const string Trash = "Çöpe at";
        public static readonly string[] All = { Keep, Warehouse, BagOnly, Trash };

        public static string Of(Item item) { return item.Trash && !item.Store ? Trash : !item.Store ? Keep : item.MagicBagOnly ? BagOnly : Warehouse; }

        public static void Apply(Item item, string choice)
        {
            item.Store = choice == Warehouse || choice == BagOnly;
            item.MagicBagOnly = choice == BagOnly;
            item.Trash = choice == Trash;
        }
    }
}
