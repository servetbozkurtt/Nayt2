using System;
using System.Windows.Forms;

namespace Nayt1
{
    /// <summary>Oyunun skill barı: hem Skill sekmesi hem görevler kullanır.</summary>
    public static class SkillBar
    {
        /// <summary>Oyunda miktar kutusu açık olabilir: rakam tuşu basma (kısa süreli).</summary>
        public static volatile bool Hold;

        /// <summary>Skill barının sayfasına (F1-F8) geçip rakamına basar.</summary>
        public static void Press(Game game, string page, string key)
        {
            if (page != null && page.StartsWith("F"))
            {
                game.Press((Keys)Enum.Parse(typeof(Keys), page));
                game.Wait(150);
            }
            game.Press((Keys)Enum.Parse(typeof(Keys), "D" + key));
        }
    }
}
