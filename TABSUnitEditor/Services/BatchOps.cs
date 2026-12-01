using System;
using System.Collections.Generic;
using TABSUnitEditor.Models;

namespace TABSUnitEditor.Services
{
    public enum BatchMode { Set, Multiply, Add, Clamp, ScaleToBudget }

    public sealed class DiffLine
    {
        public UnitRecord Unit;
        public StatKind Stat;
        public double? OldValue;
        public double NewValue;
        public string Text
        {
            get
            {
                return Unit.Name + " [" + Unit.SourceBadge + "]  " + StatFields.Label(Stat) + ": " +
                       (OldValue.HasValue ? Fmt(OldValue.Value, Stat) : "(unset)") + " → " + Fmt(NewValue, Stat);
            }
        }
        static string Fmt(double v, StatKind s) { return StatFields.IsInteger(s) ? Math.Round(v).ToString("N0") : v.ToString("0.###"); }
    }

    public static class BatchOps
    {
        public static List<DiffLine> Compute(IList<UnitRecord> units, StatKind stat, BatchMode mode,
            double value, double clampMin, double clampMax, double budget)
        {
            var lines = new List<DiffLine>();
            var usable = new List<UnitRecord>();
            foreach (var u in units) if (u.Json != null) usable.Add(u);

            double factor = 1;
            if (mode == BatchMode.ScaleToBudget)
            {
                double total = 0;
                foreach (var u in usable) total += u.GetStat(stat) ?? 0;
                if (total <= 0) return lines;
                factor = budget / total;
            }

            foreach (var u in usable)
            {
                double? old = u.GetStat(stat);
                double nv;
                switch (mode)
                {
                    case BatchMode.Set: nv = value; break;
                    case BatchMode.Multiply: nv = (old ?? 0) * value; break;
                    case BatchMode.Add: nv = (old ?? 0) + value; break;
                    case BatchMode.Clamp: nv = Math.Max(clampMin, Math.Min(clampMax, old ?? 0)); break;
                    case BatchMode.ScaleToBudget: nv = (old ?? 0) * factor; break;
                    default: nv = old ?? 0; break;
                }
                if (StatFields.IsInteger(stat)) nv = Math.Round(nv);
                if (old.HasValue && Math.Abs(old.Value - nv) < 1e-9) continue;
                lines.Add(new DiffLine { Unit = u, Stat = stat, OldValue = old, NewValue = nv });
            }
            return lines;
        }

        public static void Apply(IList<DiffLine> lines)
        {
            foreach (var l in lines) l.Unit.SetStat(l.Stat, l.NewValue);
        }

        public static List<UnitRecord> UnitsOf(IList<DiffLine> lines)
        {
            var set = new List<UnitRecord>();
            foreach (var l in lines) if (!set.Contains(l.Unit)) set.Add(l.Unit);
            return set;
        }

        public static string Summary(IList<DiffLine> lines, StatKind stat)
        {
            int vanilla = 0, ucpp = 0;
            foreach (var l in lines) { if (l.Unit.Source == UnitSource.Ucpp) ucpp++; else vanilla++; }
            return lines.Count + " change(s) to " + StatFields.Label(stat) +
                   " — Vanilla: " + vanilla + ", UC++: " + ucpp;
        }
    }
}
