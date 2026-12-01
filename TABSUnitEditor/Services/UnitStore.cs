using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using TABSUnitEditor.Models;

namespace TABSUnitEditor.Services
{
    public sealed class WriteResult
    {
        public int Written;
        public List<string> Errors = new List<string>();
        public string BackupFolder;
    }

    public sealed class UnitStore
    {
        public InstallInfo Install { get; private set; }
        public List<UnitRecord> Units { get; private set; }
        public List<string> FactionNames { get; private set; }

        string _lastBackupFolder;
        List<string> _lastBackupFiles; // parallel: backup file paths

        public UnitStore(InstallInfo install) { Install = install; Units = new List<UnitRecord>(); FactionNames = new List<string>(); }

        public string AppDataRoot
        {
            get
            {
                var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TJ Ritzs TABS Unit Editor");
                Directory.CreateDirectory(p);
                return p;
            }
        }

        public void Load()
        {
            Units.Clear();
            FactionNames.Clear();
            var factionMap = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase); // key -> faction names
            LoadVanillaFactions(factionMap);
            LoadUcppFactions(factionMap);
            LoadVanillaUnits(factionMap);
            LoadUcppUnits(factionMap);
        }

        // Verified on real files: faction files are *.TABSFaction with
        // { ID:{m_modID,m_ID}, name, units:[{m_modID:-2, m_ID}, ...] } — units are
        // referenced by internal m_ID, NOT folder name. Membership keys are "id:<m_ID>".
        void LoadVanillaFactions(Dictionary<string, List<string>> map)
        {
            var dir = Install.CustomFactionsFolder;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            foreach (var folder in Directory.GetDirectories(dir))
            {
                string fname = Path.GetFileName(folder);
                foreach (var file in Directory.GetFiles(folder))
                {
                    if (!file.EndsWith(".TABSFaction", StringComparison.OrdinalIgnoreCase) &&
                        !file.EndsWith(".faction", StringComparison.OrdinalIgnoreCase) &&
                        !file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
                        !file.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        var text = File.ReadAllText(file);
                        var root = JVal.Parse(text) as JObj;
                        if (root != null)
                        {
                            foreach (var f in new[] { "name", "m_name", "factionName" })
                            {
                                var s = root.GetString(f);
                                if (!string.IsNullOrEmpty(s)) { fname = s; break; }
                            }
                            var unitsArr = root.Get("units") as JArr;
                            if (unitsArr != null)
                            {
                                foreach (var item in unitsArr.Items)
                                {
                                    var o = item as JObj;
                                    var id = o != null ? o.GetNumber("m_ID") : null;
                                    if (!id.HasValue) continue;
                                    string key = "id:" + (long)id.Value;
                                    List<string> list;
                                    if (!map.TryGetValue(key, out list)) { list = new List<string>(); map[key] = list; }
                                    if (!list.Contains(fname)) list.Add(fname);
                                }
                            }
                        }
                        if (!FactionNames.Contains(fname)) FactionNames.Add(fname);
                        // string-token fallback for any non-standard faction files
                        foreach (var token in ExtractStrings(text))
                        {
                            List<string> list;
                            if (!map.TryGetValue(token, out list)) { list = new List<string>(); map[token] = list; }
                            if (!list.Contains(fname)) list.Add(fname);
                        }
                    }
                    catch { }
                }
            }
        }

        static string UnitIdKey(UnitRecord rec)
        {
            if (rec.Json == null) return null;
            var idObj = rec.Json.Get("m_id") as JObj;
            var id = idObj != null ? idObj.GetNumber("m_ID") : null;
            return id.HasValue ? "id:" + (long)id.Value : null;
        }

        void LoadUcppFactions(Dictionary<string, List<string>> map)
        {
            foreach (var sf in Install.UcppSavedFilesFolders)
            {
                foreach (var file in Directory.GetFiles(sf, "MC_FACTION_*.mc"))
                {
                    try
                    {
                        var root = JVal.Parse(File.ReadAllText(file)) as JObj;
                        string fname = Path.GetFileNameWithoutExtension(file);
                        if (fname.StartsWith("MC_FACTION_", StringComparison.OrdinalIgnoreCase)) fname = fname.Substring(11);
                        if (root != null)
                        {
                            var s = root.GetString("m_name") ?? root.GetString("name");
                            if (!string.IsNullOrEmpty(s)) fname = s;
                        }
                        if (!FactionNames.Contains(fname)) FactionNames.Add(fname);
                        foreach (var token in ExtractStrings(File.ReadAllText(file)))
                        {
                            List<string> list;
                            if (!map.TryGetValue(token, out list)) { list = new List<string>(); map[token] = list; }
                            if (!list.Contains(fname)) list.Add(fname);
                        }
                    }
                    catch { }
                }
            }
        }

        static IEnumerable<string> ExtractStrings(string json)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var v = JVal.Parse(json);
                Walk(v, seen);
            }
            catch { }
            return seen;
        }
        static void Walk(JVal v, HashSet<string> acc)
        {
            var o = v as JObj;
            if (o != null)
            {
                foreach (var kv in o.Pairs)
                {
                    acc.Add(kv.Key);
                    var s = kv.Value as JStr;
                    if (s != null) acc.Add(s.Value);
                    Walk(kv.Value, acc);
                }
                return;
            }
            var a = v as JArr;
            if (a != null) foreach (var i in a.Items) Walk(i, acc);
            var str = v as JStr;
            if (str != null) acc.Add(str.Value);
        }

        List<string> Memberships(Dictionary<string, List<string>> map, params string[] keys)
        {
            var result = new List<string>();
            foreach (var k in keys)
            {
                if (string.IsNullOrEmpty(k)) continue;
                List<string> list;
                if (map.TryGetValue(k, out list))
                    foreach (var f in list) if (!result.Contains(f)) result.Add(f);
            }
            return result;
        }

        void LoadVanillaUnits(Dictionary<string, List<string>> map)
        {
            var dir = Install.CustomUnitsFolder;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            foreach (var folder in Directory.GetDirectories(dir))
            {
                var unitFiles = Directory.GetFiles(folder, "*.unit");
                if (unitFiles.Length == 0) continue;
                var rec = new UnitRecord
                {
                    Source = UnitSource.Vanilla,
                    FilePath = unitFiles[0],
                    FolderPath = folder,
                };
                foreach (var iconName in new[] { "icon.png", "logo.png" })
                {
                    var p = Path.Combine(folder, iconName);
                    if (File.Exists(p)) { rec.IconPath = p; break; }
                }
                if (rec.IconPath == null)
                {
                    var pngs = Directory.GetFiles(folder, "*.png");
                    if (pngs.Length > 0) rec.IconPath = pngs[0];
                }
                try { rec.Json = JVal.Parse(File.ReadAllText(rec.FilePath)) as JObj; if (rec.Json == null) rec.ParseError = "Root is not a JSON object."; }
                catch (Exception ex) { rec.ParseError = ex.Message; }
                rec.Factions = Memberships(map, UnitIdKey(rec), Path.GetFileName(folder), rec.Name);
                Units.Add(rec);
            }
        }

        void LoadUcppUnits(Dictionary<string, List<string>> map)
        {
            foreach (var sf in Install.UcppSavedFilesFolders)
            {
                var iconsDir = Path.Combine(Path.GetDirectoryName(sf) ?? sf, "CustomIcons");
                if (!Directory.Exists(iconsDir)) iconsDir = Path.Combine(sf, "CustomIcons");
                foreach (var file in Directory.GetFiles(sf, "MC_UNIT_*.mc"))
                {
                    var rec = new UnitRecord { Source = UnitSource.Ucpp, FilePath = file, FolderPath = sf };
                    try { rec.Json = JVal.Parse(File.ReadAllText(file)) as JObj; if (rec.Json == null) rec.ParseError = "Root is not a JSON object."; }
                    catch (Exception ex) { rec.ParseError = ex.Message; }
                    // icon: m_icon name in CustomIcons (prefix match per research §7.4)
                    if (rec.Json != null && Directory.Exists(iconsDir))
                    {
                        var iconName = rec.Json.GetString("m_icon") ?? rec.Json.GetString("m_iconName") ?? rec.Json.GetString("icon");
                        if (!string.IsNullOrEmpty(iconName))
                        {
                            var exact = Path.Combine(iconsDir, iconName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? iconName : iconName + ".png");
                            if (File.Exists(exact)) rec.IconPath = exact;
                            else
                            {
                                foreach (var p in Directory.GetFiles(iconsDir, "*.png"))
                                {
                                    var n = Path.GetFileNameWithoutExtension(p);
                                    if (n.StartsWith(iconName, StringComparison.OrdinalIgnoreCase) || iconName.StartsWith(n, StringComparison.OrdinalIgnoreCase)) { rec.IconPath = p; break; }
                                }
                            }
                        }
                    }
                    rec.Factions = Memberships(map, rec.Name, Path.GetFileNameWithoutExtension(file));
                    Units.Add(rec);
                }
            }
        }

        // ---- Safe write pipeline: backup -> serialize -> re-parse verify -> atomic replace ----
        public WriteResult WriteUnits(IList<UnitRecord> units)
        {
            var result = new WriteResult();
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var backupDir = Path.Combine(AppDataRoot, "backups", stamp);
            Directory.CreateDirectory(backupDir);
            result.BackupFolder = backupDir;
            _lastBackupFolder = backupDir;
            _lastBackupFiles = new List<string>();

            foreach (var u in units)
            {
                try
                {
                    if (u.Json == null) { result.Errors.Add(u.Name + ": no parsed JSON."); continue; }
                    // backup original
                    var backupName = Sanitize(Path.GetFileName(u.FilePath)) + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".bak";
                    var backupPath = Path.Combine(backupDir, backupName);
                    File.Copy(u.FilePath, backupPath, true);
                    File.WriteAllText(backupPath + ".path", u.FilePath);
                    _lastBackupFiles.Add(backupPath);

                    var json = u.Json.ToJson(true);
                    // verify re-parse
                    var check = JVal.Parse(json) as JObj;
                    if (check == null) { result.Errors.Add(u.Name + ": re-parse failed, not written."); continue; }

                    var tmp = u.FilePath + ".tjtmp";
                    File.WriteAllText(tmp, json, new UTF8Encoding(false));
                    // verify on disk
                    var diskCheck = JVal.Parse(File.ReadAllText(tmp)) as JObj;
                    if (diskCheck == null) { File.Delete(tmp); result.Errors.Add(u.Name + ": disk verify failed."); continue; }
                    File.Copy(tmp, u.FilePath, true);
                    File.Delete(tmp);
                    result.Written++;
                }
                catch (Exception ex) { result.Errors.Add(u.Name + ": " + ex.Message); }
            }
            return result;
        }

        public bool CanUndo { get { return _lastBackupFiles != null && _lastBackupFiles.Count > 0; } }

        public WriteResult UndoLast()
        {
            var result = new WriteResult { BackupFolder = _lastBackupFolder };
            if (!CanUndo) { result.Errors.Add("Nothing to undo."); return result; }
            foreach (var backup in _lastBackupFiles)
            {
                try
                {
                    var target = File.ReadAllText(backup + ".path").Trim();
                    File.Copy(backup, target, true);
                    result.Written++;
                }
                catch (Exception ex) { result.Errors.Add(ex.Message); }
            }
            _lastBackupFiles = null;
            Load();
            return result;
        }

        static string Sanitize(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        // ---- Duplicate / rename / delete ----
        public string Duplicate(UnitRecord u, string newName)
        {
            if (u.Source == UnitSource.Vanilla)
            {
                var dest = Path.Combine(Install.CustomUnitsFolder, Sanitize(newName));
                if (Directory.Exists(dest)) throw new IOException("A unit folder with that name already exists.");
                Directory.CreateDirectory(dest);
                foreach (var f in Directory.GetFiles(u.FolderPath))
                    File.Copy(f, Path.Combine(dest, Path.GetFileName(f)), true);
                var unitFile = Directory.GetFiles(dest, "*.unit")[0];
                // game convention (verified): the .unit filename matches its folder name
                var renamed = Path.Combine(dest, Path.GetFileName(dest) + ".unit");
                if (!string.Equals(unitFile, renamed, StringComparison.OrdinalIgnoreCase))
                {
                    File.Move(unitFile, renamed);
                    unitFile = renamed;
                }
                var json = JVal.Parse(File.ReadAllText(unitFile)) as JObj;
                if (json != null)
                {
                    SetNameField(json, newName);
                    MintFreshVanillaId(json); // factions reference m_ID — a duplicate must not share it
                    File.WriteAllText(unitFile, json.ToJson(true), new UTF8Encoding(false));
                }
                return dest;
            }
            else
            {
                var dest = Path.Combine(u.FolderPath, "MC_UNIT_" + Sanitize(newName) + ".mc");
                if (File.Exists(dest)) throw new IOException("A UC++ unit with that name already exists.");
                var json = JVal.Parse(File.ReadAllText(u.FilePath)) as JObj;
                if (json != null)
                {
                    SetNameField(json, newName);
                    // mint a fresh UC++-range DatabaseID if present (research §7.2: -4000s)
                    MintFreshId(json);
                    File.WriteAllText(dest, json.ToJson(true), new UTF8Encoding(false));
                }
                else File.Copy(u.FilePath, dest);
                return dest;
            }
        }

        public void Rename(UnitRecord u, string newName)
        {
            if (u.Source == UnitSource.Vanilla)
            {
                var dest = Path.Combine(Install.CustomUnitsFolder, Sanitize(newName));
                if (Directory.Exists(dest)) throw new IOException("A unit folder with that name already exists.");
                Directory.Move(u.FolderPath, dest);
                u.FolderPath = dest;
                // keep the .unit filename matching the folder (game convention);
                // faction membership is by m_ID, so renaming folder/file is safe
                var newFile = Path.Combine(dest, Path.GetFileName(dest) + ".unit");
                var oldFile = Path.Combine(dest, Path.GetFileName(u.FilePath));
                if (!string.Equals(oldFile, newFile, StringComparison.OrdinalIgnoreCase) && File.Exists(oldFile))
                    File.Move(oldFile, newFile);
                u.FilePath = newFile;
            }
            else
            {
                var dest = Path.Combine(u.FolderPath, "MC_UNIT_" + Sanitize(newName) + ".mc");
                if (File.Exists(dest)) throw new IOException("A UC++ unit with that name already exists.");
                File.Move(u.FilePath, dest);
                u.FilePath = dest;
            }
            if (u.Json != null) { SetNameField(u.Json, newName); WriteUnits(new[] { u }); }
            u.RefreshAll();
        }

        static void SetNameField(JObj json, string name)
        {
            foreach (var f in new[] { "m_name", "name", "unitName", "m_unitName" })
                if (json.Has(f)) { json.Set(f, new JStr(name)); return; }
            json.Set("m_name", new JStr(name));
        }

        void MintFreshVanillaId(JObj json)
        {
            // Vanilla custom units carry m_id {m_modID:-2, m_ID:<positive int>}; factions
            // reference that m_ID, so a duplicate needs a fresh one not used by any loaded unit.
            var idObj = json.Get("m_id") as JObj;
            if (idObj == null) return;
            var used = new HashSet<long>();
            foreach (var u in Units)
            {
                if (u.Json == null) continue;
                var o = u.Json.Get("m_id") as JObj;
                var v = o != null ? o.GetNumber("m_ID") : null;
                if (v.HasValue) used.Add((long)v.Value);
            }
            var rnd = new Random();
            long fresh;
            do { fresh = rnd.Next(1, int.MaxValue); } while (used.Contains(fresh));
            idObj.Set("m_ID", new JNum(fresh));
        }

        static void MintFreshId(JObj json)
        {
            // UC++ DatabaseIDs live in the -4000s; mint a random one in that range.
            var rnd = new Random();
            foreach (var f in new[] { "m_databaseID", "m_ID", "m_id" })
            {
                var o = json.Get(f) as JObj;
                if (o != null && o.Has("m_ID")) { o.Set("m_ID", new JNum(-4000 - rnd.Next(1, 900))); return; }
                if (json.GetNumber(f).HasValue) { json.Set(f, new JNum(-4000 - rnd.Next(1, 900))); return; }
            }
        }

        public string DeleteToTrash(UnitRecord u)
        {
            var trash = Path.Combine(AppDataRoot, "trash", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(trash);
            if (u.Source == UnitSource.Vanilla)
            {
                var dest = Path.Combine(trash, Path.GetFileName(u.FolderPath));
                Directory.Move(u.FolderPath, dest);
                return dest;
            }
            var destFile = Path.Combine(trash, Path.GetFileName(u.FilePath));
            File.Move(u.FilePath, destFile);
            return destFile;
        }

        // ---- Zip export/import ----
        public void ExportZip(IList<UnitRecord> units, string zipPath)
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (var u in units)
                {
                    if (u.Source == UnitSource.Vanilla)
                    {
                        var folderName = Path.GetFileName(u.FolderPath);
                        foreach (var f in Directory.GetFiles(u.FolderPath))
                            zip.CreateEntryFromFile(f, "Vanilla/" + folderName + "/" + Path.GetFileName(f));
                    }
                    else
                    {
                        zip.CreateEntryFromFile(u.FilePath, "UCpp/" + Path.GetFileName(u.FilePath));
                        if (u.IconPath != null && File.Exists(u.IconPath))
                            zip.CreateEntryFromFile(u.IconPath, "UCpp/CustomIcons/" + Path.GetFileName(u.IconPath));
                    }
                }
            }
        }

        public int ImportZip(string zipPath)
        {
            int count = 0;
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in zip.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string dest = null;
                    if (entry.FullName.StartsWith("Vanilla/", StringComparison.OrdinalIgnoreCase))
                        dest = Path.Combine(Install.CustomUnitsFolder, entry.FullName.Substring(8).Replace('/', Path.DirectorySeparatorChar));
                    else if (entry.FullName.StartsWith("UCpp/", StringComparison.OrdinalIgnoreCase) && Install.UcppSavedFilesFolders.Count > 0)
                    {
                        var rel = entry.FullName.Substring(5);
                        if (rel.StartsWith("CustomIcons/", StringComparison.OrdinalIgnoreCase))
                        {
                            var icons = Path.Combine(Path.GetDirectoryName(Install.UcppSavedFilesFolders[0]) ?? "", "CustomIcons");
                            Directory.CreateDirectory(icons);
                            dest = Path.Combine(icons, entry.Name);
                        }
                        else dest = Path.Combine(Install.UcppSavedFilesFolders[0], entry.Name);
                    }
                    else if (entry.FullName.EndsWith(".unit", StringComparison.OrdinalIgnoreCase))
                        dest = Path.Combine(Install.CustomUnitsFolder, entry.FullName.Replace('/', Path.DirectorySeparatorChar));
                    if (dest == null) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    entry.ExtractToFile(dest, true);
                    count++;
                }
            }
            Load();
            return count;
        }
    }
}
