using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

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

    public class Profile
    {
        public string ProcessName { get; set; }
        public string InventoryKey { get; set; }
        public bool DryRun { get; set; }
        public double BagOpacity { get; set; }
        public double BagSeconds { get; set; }
        public List<Item> Items { get; set; }
        public bool Hammer { get; set; }
        public string HammerKey { get; set; }
        public string HammerPage { get; set; }
        /// <summary>Arayüz ölçeği (1920x1080 kaydına göre). 0 = otomatik: 1, ekran/1920 ve ekran/1080 denenir. Otomatik bulamazsa elle girilir.</summary>
        public double UiScale { get; set; }
        /// <summary>Nayt1 penceresi her zaman diğer pencerelerin üstünde (oyun üstünde Alt+Tab gerekmez).</summary>
        public bool AlwaysOnTop { get; set; }
        /// <summary>Listede "Üstümde kalsın" olmayan HER eşya (taramadan sonra gelenler dahil) çanta dolunca taşınır: önce VIP, VIP yoksa/doluysa Magic Bag.
        /// Kapalıysa yalnızca listede VIP'e Aktar/Magic Bag seçilenler taşınır.</summary>
        public bool MoveOthers { get; set; }
        /// <summary>Kapasite ile mevcut ağırlık farkı bu değere ya da altına inince "çöpe at" eşyaları atılır.</summary>
        public double TrashFreeWeight { get; set; }
        /// <summary>Ağırlık dolunca "çöpe at" eşyaları kendiliğinden at: envanter belli aralıkla açılıp ağırlığa bakılır.</summary>
        public bool AutoTrash { get; set; }
        /// <summary>Aktarımdan sonra çanta, VIP ve Magic Bag'lerin hepsi doluysa Town at.</summary>
        public bool TownWhenFull { get; set; }
        /// <summary>Aktarım süresince Genie'nin Attack modunu kapat.</summary>
        public bool GenieControl { get; set; }
        /// <summary>Aktarımdan önce yürünecek nokta (haritadaki x, y). 0 = yürümeden, bulunulan yerde aktar.</summary>
        public int GenieX { get; set; }
        public int GenieY { get; set; }
        /// <summary>Genie çalışırken karakter bir yere takılırsa kurtar.</summary>
        public bool UnstuckGenie { get; set; }
        /// <summary>Konum ve EXP bu kadar saniye değişmezse takılmış sayılır.</summary>
        public int UnstuckSeconds { get; set; }
        /// <summary>Ölüm döngüsünde her doğuştan sonra koşulup canavar aranacak nokta. 0 = belirlenmemiş.</summary>
        public int DeathX { get; set; }
        public int DeathY { get; set; }
        /// <summary>Ölüm döngüsünde yürürken sıkışınca Gate skilli kullan (doğma noktasına ışınlar), sonra oradan yürü.</summary>
        public bool DeathGate { get; set; }
        public string GatePage { get; set; }
        public string GateKey { get; set; }
        /// <summary>Zamanlı skiller (Skill sekmesi).</summary>
        public List<TimedSkill> Skills { get; set; }

        public Profile()
        {
            ProcessName = "KnightOnLine";
            AlwaysOnTop = false;
            MoveOthers = false;
            TrashFreeWeight = 25.0;
            AutoTrash = false;
            UnstuckGenie = false;
            UnstuckSeconds = 30;
            DeathGate = false;
            GatePage = "F2";
            GateKey = "0";
            Skills = new List<TimedSkill>();
            InventoryKey = "I";
            DryRun = false;
            BagOpacity = 0.45; // videoda: dolu 0.56-0.66, sönük faz < 0.37
            BagSeconds = 4;
            Items = new List<Item>();
            Hammer = false;
            HammerKey = "7";
            HammerPage = "F1";
        }

        /// <summary>Envanter tuşu; boş bırakılmışsa 'I'. Test düğmesi ve StoreTask aynı kuralı kullanır.</summary>
        public System.Windows.Forms.Keys InventoryKeyOrDefault()
        {
            return string.IsNullOrWhiteSpace(InventoryKey)
                ? System.Windows.Forms.Keys.I
                : (System.Windows.Forms.Keys)System.Enum.Parse(typeof(System.Windows.Forms.Keys), InventoryKey, true);
        }

        public static Profile Load(string path)
        {
            if (!File.Exists(path)) return new Profile();
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Profile>(File.ReadAllText(path));
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(this));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
