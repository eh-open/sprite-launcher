using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace ResolutionLauncher
{
    internal sealed class Game
    {
        public static readonly Game[] All = {
            new Game("hi3", "崩坏3", true),
            new Game("hsr", "崩坏：星穹铁道", true),
            new Game("zzz", "绝区零", true),
            new Game("gi", "原神", true),
            new Game("petit-planet", "星布谷地", false)
        };

        public readonly string Id;
        private readonly string name;
        public readonly bool UseUnityArguments;

        private Game(string id, string name, bool useUnityArguments)
        {
            Id = id;
            this.name = name;
            UseUnityArguments = useUnityArguments;
        }

        public string GetArguments(Size size, bool useDx12 = false)
        {
            return UseUnityArguments
                ? string.Format(CultureInfo.InvariantCulture,
                    "-screen-fullscreen 0 -screen-width {0} -screen-height {1}", size.Width, size.Height) + (Id == "zzz" && useDx12 ? " -use-d3d12" : "")
                : string.Empty;
        }

        public override string ToString() { return name; }
    }

    public sealed class Profile
    {
        public const int MinWidth = 320;
        public const int MinHeight = 200;
        public const int MaxDimension = 16384;
        public string ExePath { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool UseDx12 { get; set; }

        public Profile()
        {
            ExePath = string.Empty;
            Width = 2520;
            Height = 1080;
        }

        internal Size Size { get { return new Size(Width, Height); } }

        internal static int Clamp(int value, int minimum)
        {
            return Math.Min(MaxDimension, Math.Max(minimum, value));
        }
    }

    internal sealed class ProfileStore
    {
        private readonly string path;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly Dictionary<string, Profile> profiles;

        public static string DefaultPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ResolutionLauncher", "profiles.json"); }
        }

        public ProfileStore(string path)
        {
            this.path = path;
            // Read directly so access failures are not mistaken for a missing file.
            try
            {
                profiles = json.Deserialize<Dictionary<string, Profile>>(File.ReadAllText(path));
                if (profiles == null) throw new InvalidDataException("配置内容不是游戏配置表。");
            }
            catch (FileNotFoundException) { profiles = new Dictionary<string, Profile>(); }
            catch (DirectoryNotFoundException) { profiles = new Dictionary<string, Profile>(); }
        }

        public Profile Get(string id)
        {
            Profile profile;
            return profiles.TryGetValue(id, out profile) && profile != null ? profile : new Profile();
        }

        public void Save(string id, Profile profile)
        {
            var updated = new Dictionary<string, Profile>(profiles);
            updated[id] = profile;
            var folder = Path.GetDirectoryName(path);
            Directory.CreateDirectory(folder);
            var temp = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temp, json.Serialize(updated));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                profiles[id] = profile;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
