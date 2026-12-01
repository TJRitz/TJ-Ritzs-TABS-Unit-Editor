using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using TABSUnitEditor.Services;

namespace TABSUnitEditor.Models
{
    public enum UnitSource { Vanilla, Ucpp }

    public enum StatKind { Cost, Health, Size, Mass, Speed, AttackSpeed, Damage }

    public static class StatFields
    {
        // Field-name mapping per source (research.md §2, §7.2).
        public static string Field(UnitSource src, StatKind stat)
        {
            switch (stat)
            {
                case StatKind.Cost: return src == UnitSource.Ucpp ? "m_customCost" : "customCost";
                case StatKind.Health: return "m_health";
                case StatKind.Size: return "m_sizeMultiplier";
                case StatKind.Mass: return "m_massMultiplier";
                case StatKind.Speed: return "m_movementSpeedMuiltiplier"; // game typo, verbatim
                case StatKind.AttackSpeed: return src == UnitSource.Ucpp ? "m_attackSpeedMultiplier" : "attackSpeedMultiplier";
                case StatKind.Damage: return src == UnitSource.Ucpp ? "m_damageMultiplier" : "damageMultiplier";
            }
            return "";
        }
        public static string CostFlagField(UnitSource src) { return src == UnitSource.Ucpp ? "m_useCustomCost" : "useCustomCost"; }
        public static string Label(StatKind stat)
        {
            switch (stat)
            {
                case StatKind.Cost: return "Cost";
                case StatKind.Health: return "Health";
                case StatKind.Size: return "Size";
                case StatKind.Mass: return "Mass";
                case StatKind.Speed: return "Speed";
                case StatKind.AttackSpeed: return "Attack speed";
                case StatKind.Damage: return "Damage";
            }
            return stat.ToString();
        }
        public static bool IsInteger(StatKind stat) { return stat == StatKind.Cost || stat == StatKind.Health; }
    }

    public sealed class UnitRecord : INotifyPropertyChanged
    {
        public UnitSource Source { get; set; }
        public string SourceBadge { get { return Source == UnitSource.Ucpp ? "UC++" : "Vanilla"; } }
        public string FilePath { get; set; }          // .unit or .mc file
        public string FolderPath { get; set; }        // vanilla: unit folder; UC++: SavedFiles folder
        public string IconPath { get; set; }
        public JObj Json { get; set; }
        public string ParseError { get; set; }
        public List<string> Factions { get; set; }
        public string FactionsText { get { return Factions == null || Factions.Count == 0 ? "" : string.Join(", ", Factions.ToArray()); } }

        bool _selected;
        public bool Selected { get { return _selected; } set { if (_selected != value) { _selected = value; Raise("Selected"); } } }

        public string Name
        {
            get
            {
                if (Json != null)
                {
                    foreach (var f in new[] { "m_name", "name", "unitName", "m_unitName", "m_displayName" })
                    {
                        var s = Json.GetString(f);
                        if (!string.IsNullOrEmpty(s)) return StripTmpTags(s);
                    }
                }
                if (Source == UnitSource.Ucpp)
                {
                    var fn = Path.GetFileNameWithoutExtension(FilePath ?? "");
                    if (fn.StartsWith("MC_UNIT_", StringComparison.OrdinalIgnoreCase)) return fn.Substring(8);
                    return fn;
                }
                return Path.GetFileName(FolderPath ?? "");
            }
        }

        // m_name can carry TextMeshPro rich-text tags (verified: "<#STOLEN><#FF7777>AT-ST1 STAR WARS").
        // Display strips them; the raw JSON value is never altered.
        static string StripTmpTags(string s)
        {
            int i;
            while ((i = s.IndexOf("<#", StringComparison.Ordinal)) >= 0)
            {
                int j = s.IndexOf('>', i);
                if (j < 0) break;
                s = s.Remove(i, j - i + 1);
            }
            return s.Trim();
        }

        public double? GetStat(StatKind stat)
        {
            if (Json == null) return null;
            return Json.GetNumber(StatFields.Field(Source, stat));
        }
        public void SetStat(StatKind stat, double value)
        {
            Json.Set(StatFields.Field(Source, stat), new JNum(value));
            if (stat == StatKind.Cost) Json.Set(StatFields.CostFlagField(Source), new JBool(true));
            Raise("CostText"); Raise("HealthText"); Raise("SizeText"); Raise("MassText"); Raise("SpeedText"); Raise("AttackSpeedText"); Raise("DamageText");
        }

        static string Fmt(double? v, bool integer)
        {
            if (!v.HasValue) return "—";
            return integer ? Math.Round(v.Value).ToString("N0") : v.Value.ToString("0.###");
        }
        public string CostText { get { return Fmt(GetStat(StatKind.Cost), true); } }
        public string HealthText { get { return Fmt(GetStat(StatKind.Health), true); } }
        public string SizeText { get { return Fmt(GetStat(StatKind.Size), false); } }
        public string MassText { get { return Fmt(GetStat(StatKind.Mass), false); } }
        public string SpeedText { get { return Fmt(GetStat(StatKind.Speed), false); } }
        public string AttackSpeedText { get { return Fmt(GetStat(StatKind.AttackSpeed), false); } }
        public string DamageText { get { return Fmt(GetStat(StatKind.Damage), false); } }

        public string BaseInfo
        {
            get
            {
                if (Json == null) return "";
                var b = Json.Get("m_unitBase") as JObj;
                if (b != null)
                {
                    var id = b.GetNumber("m_ID");
                    if (id.HasValue) return Catalog.BaseName((long)id.Value);
                }
                var bid = Json.GetNumber("m_unitBase_id");
                if (bid.HasValue) return Catalog.BaseName((long)bid.Value);
                return "";
            }
        }
        public string WeaponInfo
        {
            get
            {
                if (Json == null) return "";
                var parts = new List<string>();
                var rw = Json.GetString("m_rightWeapon_name"); if (!string.IsNullOrEmpty(rw)) parts.Add(rw);
                var lw = Json.GetString("m_leftWeapon_name"); if (!string.IsNullOrEmpty(lw)) parts.Add(lw);
                if (parts.Count == 0)
                {
                    var r = Json.Get("m_rightWeapon") as JObj;
                    if (r != null && r.GetNumber("m_ID").HasValue) parts.Add("weapon #" + (long)r.GetNumber("m_ID").Value);
                }
                return string.Join(" + ", parts.ToArray());
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        void Raise(string p) { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(p)); }
        public void RefreshAll() { Raise("Name"); Raise("CostText"); Raise("HealthText"); Raise("SizeText"); Raise("MassText"); Raise("SpeedText"); Raise("AttackSpeedText"); Raise("DamageText"); Raise("FactionsText"); Raise("BaseInfo"); Raise("WeaponInfo"); }
    }

    // Documented-ID catalogs (research.md §2). Runtime Unity asset extraction is a
    // later enhancement; v1 ships the community-documented base IDs.
    public static class Catalog
    {
        static readonly Dictionary<long, string> Bases = new Dictionary<long, string>
        {
            { 1760500345, "Wobbler" },
            { 1146934227, "Horse" },
            { 162532997, "Raptor" },
            { 1620026876, "Tank" },
        };
        public static string BaseName(long id)
        {
            string n;
            return Bases.TryGetValue(id, out n) ? n + " (" + id + ")" : "base #" + id;
        }
    }
}
