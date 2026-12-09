using System;
using System.Drawing;
using System.IO;

namespace QingRunEyeCare
{
    internal sealed class AppSettings
    {
        private const int Magic = 0x51455331;
        private const int Version = 1;

        internal string SelectedThemeId = "beans";
        internal int Intensity = 70;
        internal Color CustomTint = Color.FromArgb(220, 235, 214);

        internal static string DataDirectory
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(root, "QingRunEyeCare");
            }
        }

        internal static string FilePath
        {
            get { return Path.Combine(DataDirectory, "settings.dat"); }
        }

        internal static AppSettings Load()
        {
            AppSettings settings = new AppSettings();
            try
            {
                if (!File.Exists(FilePath))
                {
                    return settings;
                }

                using (FileStream stream = File.OpenRead(FilePath))
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
                    {
                        return settings;
                    }

                    string theme = reader.ReadString();
                    int intensity = reader.ReadInt32();
                    int argb = reader.ReadInt32();
                    if (!string.IsNullOrWhiteSpace(theme) && theme.Length <= 32)
                    {
                        settings.SelectedThemeId = theme;
                    }
                    settings.Intensity = Math.Max(20, Math.Min(90, intensity));
                    settings.CustomTint = Color.FromArgb(argb);
                }
            }
            catch
            {
                // Corrupt preferences are ignored. They never affect display state.
            }
            return settings;
        }

        internal void Save()
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                string temporary = FilePath + ".tmp";
                using (FileStream stream = File.Create(temporary))
                using (BinaryWriter writer = new BinaryWriter(stream))
                {
                    writer.Write(Magic);
                    writer.Write(Version);
                    writer.Write(SelectedThemeId ?? "beans");
                    writer.Write(Math.Max(20, Math.Min(90, Intensity)));
                    writer.Write(CustomTint.ToArgb());
                }

                if (File.Exists(FilePath))
                {
                    File.Replace(temporary, FilePath, null);
                }
                else
                {
                    File.Move(temporary, FilePath);
                }
            }
            catch
            {
                try
                {
                    if (File.Exists(FilePath + ".tmp"))
                    {
                        File.Delete(FilePath + ".tmp");
                    }
                }
                catch
                {
                }
            }
        }
    }
}
