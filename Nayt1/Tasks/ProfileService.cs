namespace Nayt1.Tasks
{
    using System;
    using System.IO;
    using Nayt1;

    public class ProfileService
    {
        private const string ProfileFileName = "profile.json";
        private readonly string profilePath;

        public ProfileService()
        {
            profilePath = Path.Combine(Application.StartupPath, ProfileFileName);
        }

        public Profile Load()
        {
            if (File.Exists(profilePath))
            {
                try
                {
                    return Profile.Load(profilePath);
                }
                catch
                {
                    return new Profile();
                }
            }
            return new Profile();
        }

        public void Save(Profile profile)
        {
            try
            {
                profile.Save(profilePath);
            }
            catch { }
        }

        public bool HasProfile() => File.Exists(profilePath);

        public void Delete()
        {
            try { File.Delete(profilePath); } catch { }
        }
    }
}