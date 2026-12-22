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
        public double SwordRedness { get; set; }

        public Profile()
        {
            ProcessName = "KnightOnLine";
            InventoryKey = "I";
            DryRun = true;
            BagOpacity = 0.45; // videoda: dolu 0.56-0.66, sönük faz < 0.37
            BagSeconds = 4;
            Items = new List<Item>();
            Hammer = true;
            HammerKey = "7";
            HammerPage = "F1";
            SwordRedness = 40; // videoda: kırık 72-73, yanıp sönme dolu evresi 73-94, gri evre < 0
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
