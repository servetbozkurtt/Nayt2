namespace Nayt1
{
    using System;
    using System.IO;
    using System.Web.Script.Serialization;

    /// <summary>
    /// ProfileService: Profil yükleme, kaydetme ve yönetimi için hizmet sınıfı.
    /// Form1'in profille ilgili doğrudan erişimini soyutlar.
    /// </summary>
    public static class ProfileService
    {
        private const string ProfileFileName = "profile.json";
        private static readonly string _path;

        static ProfileService()
        {
            var folder = System.Windows.Forms.Application.StartupPath;
            _path = Path.Combine(folder, ProfileFileName);
        }

        public static Profile Load()
        {
            if (!File.Exists(_path)) return new Profile();
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            return serializer.Deserialize<Profile>(File.ReadAllText(_path));
        }

        public static void Save(Profile profile)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var tempPath = _path + ".tmp";
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var json = serializer.Serialize(profile);
            File.WriteAllText(tempPath, json);
            if (File.Exists(_path)) File.Replace(tempPath, _path, null);
            else File.Move(tempPath, _path);
        }

        public static void SaveAs(Profile profile, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            File.WriteAllAllText(path, serializer.Serialize(profile));
        }
    }
}