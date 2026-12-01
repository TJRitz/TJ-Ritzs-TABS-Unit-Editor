using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace TABSUnitEditor.Services
{
    public sealed class InstallInfo
    {
        public string GameFolder;          // ...\Totally Accurate Battle Simulator
        public string CustomUnitsFolder;   // vanilla
        public string CustomFactionsFolder;
        public List<string> UcppSavedFilesFolders = new List<string>();
        public string Description;
    }

    public static class Discovery
    {
        const string GameDirName = "Totally Accurate Battle Simulator";

        public static List<string> SteamLibraryRoots()
        {
            var roots = new List<string>();
            string steam = null;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    if (k != null) steam = k.GetValue("SteamPath") as string;
            }
            catch { }
            if (string.IsNullOrEmpty(steam))
            {
                foreach (var p in new[] { @"C:\Program Files (x86)\Steam", @"C:\Program Files\Steam" })
                    if (Directory.Exists(p)) { steam = p; break; }
            }
            if (!string.IsNullOrEmpty(steam))
            {
                roots.Add(steam);
                var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        foreach (var line in File.ReadAllLines(vdf))
                        {
                            var t = line.Trim();
                            if (t.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase))
                            {
                                int a = t.IndexOf('"', 6);
                                int b = t.IndexOf('"', a + 1);
                                int c = t.IndexOf('"', b + 1);
                                int d = t.IndexOf('"', c + 1);
                                if (a >= 0 && b > a && c > b && d > c)
                                {
                                    var path = t.Substring(c + 1, d - c - 1).Replace("\\\\", "\\");
                                    if (!roots.Contains(path)) roots.Add(path);
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            return roots;
        }

        public static InstallInfo Discover()
        {
            foreach (var root in SteamLibraryRoots())
            {
                var game = Path.Combine(root, "steamapps", "common", GameDirName);
                if (Directory.Exists(game)) return FromGameFolder(game, "Steam");
            }
            // Microsoft Store
            var ms = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData", "LocalLow", "Landfall Games", GameDirName, "CustomContent", "CustomUnits");
            if (Directory.Exists(ms))
            {
                var info = new InstallInfo { Description = "Microsoft Store", CustomUnitsFolder = ms };
                info.CustomFactionsFolder = Path.Combine(Path.GetDirectoryName(ms), "CustomFactions");
                return info;
            }
            return null;
        }

        public static InstallInfo FromGameFolder(string gameFolder, string kind)
        {
            var data = Path.Combine(gameFolder, "TotallyAccurateBattleSimulator_Data", "CustomContent");
            var info = new InstallInfo
            {
                GameFolder = gameFolder,
                Description = kind,
                CustomUnitsFolder = Path.Combine(data, "CustomUnits"),
                CustomFactionsFolder = Path.Combine(data, "CustomFactions"),
            };
            info.UcppSavedFilesFolders.AddRange(FindUcppSavedFiles(gameFolder));
            return info;
        }

        public static InstallInfo FromCustomUnitsFolder(string customUnitsFolder)
        {
            var info = new InstallInfo { Description = "Manual", CustomUnitsFolder = customUnitsFolder };
            var parent = Path.GetDirectoryName(customUnitsFolder);
            if (parent != null) info.CustomFactionsFolder = Path.Combine(parent, "CustomFactions");
            // game folder is two levels up from CustomContent
            try
            {
                var dataDir = Path.GetDirectoryName(parent);
                var game = dataDir == null ? null : Path.GetDirectoryName(dataDir);
                if (game != null && Directory.Exists(game))
                {
                    info.GameFolder = game;
                    info.UcppSavedFilesFolders.AddRange(FindUcppSavedFiles(game));
                }
            }
            catch { }
            return info;
        }

        static IEnumerable<string> FindUcppSavedFiles(string gameFolder)
        {
            var found = new List<string>();
            var roots = new List<string>();
            var bepinex = Path.Combine(gameFolder, "BepInEx", "plugins");
            if (Directory.Exists(bepinex)) roots.Add(bepinex);
            // r2modman / Gale profile roots
            var appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            foreach (var mgr in new[] { "r2modmanPlus-local", "Gale", "r2modman" })
            {
                var p = Path.Combine(appdata, mgr, "TotallyAccurateBattleSimulator", "profiles");
                if (Directory.Exists(p)) roots.Add(p);
                var p2 = Path.Combine(appdata, mgr, "profiles");
                if (Directory.Exists(p2)) roots.Add(p2);
            }
            foreach (var root in roots)
            {
                try
                {
                    foreach (var dir in Directory.GetDirectories(root, "SavedFiles", SearchOption.AllDirectories))
                    {
                        if (Directory.GetFiles(dir, "MC_UNIT_*.mc").Length > 0 && !found.Contains(dir))
                            found.Add(dir);
                    }
                }
                catch { }
            }
            return found;
        }

        public static bool IsGameRunning()
        {
            try { return System.Diagnostics.Process.GetProcessesByName("TotallyAccurateBattleSimulator").Length > 0; }
            catch { return false; }
        }
    }
}
