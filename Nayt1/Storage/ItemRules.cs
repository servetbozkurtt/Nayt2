using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Nayt1
{
    /// <summary>Hangi eşya nereye gider: kullanıcının listedeki seçimleri. Ekrana ve oyuna dokunmaz.</summary>
    public class ItemRules
    {
        readonly List<Bitmap> wanted;
        /// <summary>"Üstümde kalsın" eşyalar. moveOthers açıkken bunlar dışındaki her eşya taşınır.</summary>
        readonly List<Bitmap> kept;
        readonly bool moveOthers;
        /// <summary>"Çöpe at" eşyalar.</summary>
        readonly List<Bitmap> trash;
        /// <summary>Her seçili eşya için: warehouse'a girmeden yalnızca Magic Bag'e mi alınacak (kullanıcı seçer).</summary>
        readonly List<bool> wantedBagOnly;
        readonly List<int> wantedKeep; // üstte kalacak adet; 0 = hepsi gider

        /// <summary>Taşınacak eşya seçili mi?</summary>
        public bool HasTransfers { get { return wanted.Count > 0 || moveOthers; } }
        public bool HasTrash { get { return trash.Count > 0; } }

        public ItemRules(Profile profile)
        {
            wanted = profile.Items.Where(i => i.Store).Select(i => Vision.FromBase64(i.Icon)).ToList();
            wantedBagOnly = profile.Items.Where(i => i.Store).Select(i => i.MagicBagOnly).ToList();
            wantedKeep = profile.Items.Where(i => i.Store).Select(i => i.MagicBagOnly ? 0 : Math.Max(0, i.KeepCount)).ToList(); // bag yığını bölmez
            kept = profile.Items.Where(i => !i.Store).Select(i => Vision.FromBase64(i.Icon)).ToList();
            trash = profile.Items.Where(i => i.Trash && !i.Store).Select(i => Vision.FromBase64(i.Icon)).ToList();
            // Liste boşsa (tarama yapılmadı) hiçbir eşyanın "kalsın" mı "gitsin" mi olduğu bilinmez: her şeyi taşımak tehlikeli, kapalı say.
            moveOthers = profile.MoveOthers && profile.Items.Count > 0;
            DevLog.Write("Depo", "Listede olmayan eşyalar: " + (moveOthers ? "otomatik taşınacak (VIP, sonra Magic Bag); kalacak eşya türü=" + kept.Count : "dokunulmayacak") + " (ayar=" + profile.MoveOthers + ", liste=" + profile.Items.Count + ")");
        }

        /// <summary>Seçili her eşyadan üstte kalacak adet (WantedIndex sırasıyla); çağıran değiştirebilsin diye kopya.</summary>
        public int[] KeepCounts() { return wantedKeep.ToArray(); }

        public bool IsWanted(Bitmap icon)
        {
            if (Vision.IsEmpty(icon)) return false;
            if (wanted.Any(w => Vision.SameItem(w, icon))) return true;
            // Listede hiç olmayan (taramadan sonra gelen) eşya: "kalsın" diye işaretlenmediyse taşınır.
            return moveOthers && !kept.Any(k => Vision.SameItem(k, icon));
        }

        /// <summary>Seçili eşya yalnızca Magic Bag'e alınacaksa true (warehouse'a girmez).</summary>
        public bool BagOnly(Bitmap icon)
        {
            for (int i = 0; i < wanted.Count; i++)
                if (Vision.SameItem(wanted[i], icon)) return wantedBagOnly[i];
            return false;
        }

        public int WantedIndex(Bitmap icon) { return wanted.FindIndex(w => Vision.SameItem(w, icon)); }
        public int KeepOf(Bitmap icon) { int i = WantedIndex(icon); return i < 0 ? 0 : wantedKeep[i]; }

        /// <summary>Magic Bag'e gidebilir mi? Bag yığını bölmeden alır: bir kısmı üstte kalacak eşya oraya gitmez.</summary>
        public bool ForBag(Bitmap icon) { return IsWanted(icon) && KeepOf(icon) == 0; }

        public bool IsTrash(Bitmap icon) { return !Vision.IsEmpty(icon) && trash.Any(t => Vision.SameItem(t, icon)); }
    }
}
