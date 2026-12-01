using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using TABSUnitEditor.Models;
using TABSUnitEditor.Services;

namespace TABSUnitEditor
{
    public partial class MainWindow : Window
    {
        UnitStore _store;
        readonly ObservableCollection<UnitRecord> _view = new ObservableCollection<UnitRecord>();
        UnitRecord _inspected;
        readonly Dictionary<StatKind, TextBox> _inspectorBoxes = new Dictionary<StatKind, TextBox>();

        public MainWindow()
        {
            InitializeComponent();
            UnitGrid.ItemsSource = _view;
            Loaded += (s, e) => Initialize();
        }

        void Initialize()
        {
            var install = Discovery.Discover();
            if (install == null)
            {
                Status("Couldn't find TABS automatically. Use “Open CustomUnits folder…” to point at your CustomUnits folder.");
                return;
            }
            LoadStore(install);
        }

        void LoadStore(InstallInfo install)
        {
            try
            {
                _store = new UnitStore(install);
                _store.Load();
                FactionFilter.Items.Clear();
                FactionFilter.Items.Add("All factions");
                foreach (var f in _store.FactionNames) FactionFilter.Items.Add(f);
                FactionFilter.SelectedIndex = 0;
                ApplyFilter();
                int vanilla = 0, ucpp = 0, broken = 0;
                foreach (var u in _store.Units) { if (u.Source == UnitSource.Ucpp) ucpp++; else vanilla++; if (u.ParseError != null) broken++; }
                var msg = "Loaded " + _store.Units.Count + " units (" + vanilla + " vanilla" + (ucpp > 0 ? ", " + ucpp + " UC++" : "") + ") from " + install.Description + ".";
                if (broken > 0) msg += " " + broken + " unit(s) have broken JSON and are shown but can't be edited.";
                if (Discovery.IsGameRunning()) msg += " TABS is running — edits apply after you restart the game.";
                Status(msg);
            }
            catch (Exception ex) { Status("Load failed: " + ex.Message); }
        }

        void Status(string text) { StatusText.Text = text; }

        // ---- filtering ----
        void Filter_Changed(object sender, RoutedEventArgs e) { if (_store != null) ApplyFilter(); }
        void ApplyFilter()
        {
            _view.Clear();
            var q = (SearchBox.Text ?? "").Trim().ToLowerInvariant();
            var faction = FactionFilter.SelectedItem as string;
            var source = (SourceFilter.SelectedItem as ComboBoxItem) != null ? (string)((ComboBoxItem)SourceFilter.SelectedItem).Content : "All";
            foreach (var u in _store.Units)
            {
                if (source == "Vanilla" && u.Source != UnitSource.Vanilla) continue;
                if (source == "UC++" && u.Source != UnitSource.Ucpp) continue;
                if (!string.IsNullOrEmpty(faction) && faction != "All factions" && !u.Factions.Contains(faction)) continue;
                if (q.Length > 0 && u.Name.ToLowerInvariant().IndexOf(q) < 0) continue;
                _view.Add(u);
            }
            UpdateSelectionText();
        }

        void UpdateSelectionText()
        {
            int sel = 0;
            foreach (var u in _view) if (u.Selected) sel++;
            SelectionText.Text = sel + " of " + _view.Count + " visible units selected";
        }

        List<UnitRecord> CheckedUnits()
        {
            var list = new List<UnitRecord>();
            foreach (var u in _view) if (u.Selected) list.Add(u);
            return list;
        }

        // ---- window chrome ----
        void Min_Click(object sender, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
        void Max_Click(object sender, RoutedEventArgs e) { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
        void Close_Click(object sender, RoutedEventArgs e) { Close(); }

        void Theme_Changed(object sender, SelectionChangedEventArgs e)
        {
            var item = ThemePicker.SelectedItem as ComboBoxItem;
            if (item == null) return;
            App.ApplyTheme((string)item.Tag);
            ThemeLabel.Text = (string)item.Content;
        }

        // ---- toolbar ----
        void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Title = "Pick any .unit file inside your CustomUnits folder (or the folder itself via a unit file)", Filter = "Unit files (*.unit)|*.unit|All files (*.*)|*.*" };
            // Folder picking via file dialog: user picks a .unit, we take its grandparent (CustomUnits).
            if (dlg.ShowDialog() == true)
            {
                var unitFolder = Path.GetDirectoryName(dlg.FileName);
                var customUnits = Path.GetDirectoryName(unitFolder);
                if (customUnits != null) LoadStore(Discovery.FromCustomUnitsFolder(customUnits));
            }
        }
        void Refresh_Click(object sender, RoutedEventArgs e)
        {
            if (_store != null) LoadStore(_store.Install);
            else Initialize();
        }
        void SelectAll_Click(object sender, RoutedEventArgs e) { foreach (var u in _view) u.Selected = true; UpdateSelectionText(); }
        void SelectNone_Click(object sender, RoutedEventArgs e) { foreach (var u in _view) u.Selected = false; UpdateSelectionText(); }

        // ---- batch ----
        void Mode_Changed(object sender, SelectionChangedEventArgs e)
        {
            var item = ModePicker.SelectedItem as ComboBoxItem;
            bool clamp = item != null && (string)item.Tag == "Clamp";
            ClampPanel.Visibility = clamp ? Visibility.Visible : Visibility.Collapsed;
            ValuePanel.Visibility = clamp ? Visibility.Collapsed : Visibility.Visible;
        }

        StatKind SelectedStat()
        {
            var item = StatPicker.SelectedItem as ComboBoxItem;
            return (StatKind)Enum.Parse(typeof(StatKind), (string)item.Tag);
        }
        BatchMode SelectedMode()
        {
            var item = ModePicker.SelectedItem as ComboBoxItem;
            return (BatchMode)Enum.Parse(typeof(BatchMode), (string)item.Tag);
        }
        static bool TryNum(string text, out double v)
        {
            return double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        void PreviewBatch_Click(object sender, RoutedEventArgs e)
        {
            var units = CheckedUnits();
            if (units.Count == 0) { MessageBox.Show("Tick at least one unit first (the checkbox column), or use “Select all visible”.", "Nothing selected"); return; }
            double value, cmin, cmax;
            if (!TryNum(ValueBox.Text, out value)) value = 0;
            if (!TryNum(ClampMinBox.Text, out cmin)) cmin = 0;
            if (!TryNum(ClampMaxBox.Text, out cmax)) cmax = 0;
            var stat = SelectedStat();
            var lines = BatchOps.Compute(units, stat, SelectedMode(), value, cmin, cmax, value);
            if (lines.Count == 0) { MessageBox.Show("That operation changes nothing for the selected units.", "No changes"); return; }
            var dlg = new DiffWindow(BatchOps.Summary(lines, stat), lines) { Owner = this };
            if (dlg.ShowDialog() != true) return;
            BatchOps.Apply(lines);
            var result = _store.WriteUnits(BatchOps.UnitsOf(lines));
            UndoBtn.IsEnabled = _store.CanUndo;
            ApplyFilter();
            var msg = "Wrote " + result.Written + " unit(s). Backup: " + result.BackupFolder;
            if (result.Errors.Count > 0) msg += "\n\nProblems:\n" + string.Join("\n", result.Errors.ToArray());
            Status(msg.Replace("\n", " "));
            MessageBox.Show(msg, "Batch applied");
        }

        void Undo_Click(object sender, RoutedEventArgs e)
        {
            var r = _store.UndoLast();
            UndoBtn.IsEnabled = _store.CanUndo;
            ApplyFilter();
            Status("Undo restored " + r.Written + " unit file(s).");
        }

        // ---- unit actions ----
        UnitRecord FocusedUnit()
        {
            var u = UnitGrid.SelectedItem as UnitRecord;
            if (u != null) return u;
            var c = CheckedUnits();
            return c.Count > 0 ? c[0] : null;
        }
        static string Prompt(string title, string label, string initial)
        {
            var dlg = new PromptWindow(title, label, initial);
            return dlg.ShowDialog() == true ? dlg.Value : null;
        }
        void Duplicate_Click(object sender, RoutedEventArgs e)
        {
            var u = FocusedUnit(); if (u == null) { MessageBox.Show("Select a unit first."); return; }
            var name = Prompt("Duplicate unit", "New unit name:", u.Name + " copy");
            if (string.IsNullOrWhiteSpace(name)) return;
            try { _store.Duplicate(u, name.Trim()); LoadStore(_store.Install); Status("Duplicated as “" + name.Trim() + "”."); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Duplicate failed"); }
        }
        void Rename_Click(object sender, RoutedEventArgs e)
        {
            var u = FocusedUnit(); if (u == null) { MessageBox.Show("Select a unit first."); return; }
            var name = Prompt("Rename unit", "New name:", u.Name);
            if (string.IsNullOrWhiteSpace(name)) return;
            try { _store.Rename(u, name.Trim()); LoadStore(_store.Install); Status("Renamed to “" + name.Trim() + "”. Note: faction files that referenced the old name may need the unit re-added in-game."); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Rename failed"); }
        }
        void Delete_Click(object sender, RoutedEventArgs e)
        {
            var units = CheckedUnits();
            if (units.Count == 0) { var u = FocusedUnit(); if (u != null) units.Add(u); }
            if (units.Count == 0) { MessageBox.Show("Select unit(s) first."); return; }
            if (MessageBox.Show("Move " + units.Count + " unit(s) to the editor's trash folder? They can be recovered from there.", "Delete units", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            foreach (var u in units) { try { _store.DeleteToTrash(u); } catch (Exception ex) { MessageBox.Show(u.Name + ": " + ex.Message); } }
            LoadStore(_store.Install);
            Status("Deleted " + units.Count + " unit(s) to trash.");
        }
        void Export_Click(object sender, RoutedEventArgs e)
        {
            var units = CheckedUnits();
            if (units.Count == 0) { MessageBox.Show("Tick the units to export first."); return; }
            var dlg = new SaveFileDialog { Filter = "Zip files (*.zip)|*.zip", FileName = "tabs-units.zip" };
            if (dlg.ShowDialog() != true) return;
            _store.ExportZip(units, dlg.FileName);
            Status("Exported " + units.Count + " unit(s) to " + dlg.FileName);
        }
        void Import_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Zip files (*.zip)|*.zip" };
            if (dlg.ShowDialog() != true) return;
            try { int n = _store.ImportZip(dlg.FileName); ApplyFilter(); Status("Imported " + n + " file(s)."); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Import failed"); }
        }

        // ---- inspector ----
        void UnitGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var u = UnitGrid.SelectedItem as UnitRecord;
            if (u != null) ShowInspector(u);
        }
        void UnitGrid_DoubleClick(object sender, RoutedEventArgs e)
        {
            var u = UnitGrid.SelectedItem as UnitRecord;
            if (u != null) { u.Selected = !u.Selected; UpdateSelectionText(); }
        }
        void ShowInspector(UnitRecord u)
        {
            _inspected = u;
            InspectorTitle.Text = u.Name;
            var meta = u.SourceBadge + " • " + u.FilePath;
            if (!string.IsNullOrEmpty(u.BaseInfo)) meta += "\nBase: " + u.BaseInfo;
            if (!string.IsNullOrEmpty(u.WeaponInfo)) meta += "\nWeapons: " + u.WeaponInfo;
            if (!string.IsNullOrEmpty(u.FactionsText)) meta += "\nFactions: " + u.FactionsText;
            if (u.ParseError != null) meta += "\n⚠ Broken JSON: " + u.ParseError;
            InspectorMeta.Text = meta;
            InspectorFields.Children.Clear();
            _inspectorBoxes.Clear();
            foreach (StatKind stat in Enum.GetValues(typeof(StatKind)))
            {
                InspectorFields.Children.Add(new TextBlock { Text = StatFields.Label(stat) + " (" + StatFields.Field(u.Source, stat) + ")", Margin = new Thickness(0, 6, 0, 2) });
                var box = new TextBox { Text = u.GetStat(stat).HasValue ? u.GetStat(stat).Value.ToString("R", CultureInfo.InvariantCulture) : "" };
                InspectorFields.Children.Add(box);
                _inspectorBoxes[stat] = box;
            }
            InspectorFields.Children.Add(new TextBlock { Text = "Description (unitDescription)", Margin = new Thickness(0, 6, 0, 2) });
            var desc = new TextBox { Name = "DescBox", Text = u.Json != null ? (u.Json.GetString("unitDescription") ?? "") : "", AcceptsReturn = true, MinHeight = 48 };
            InspectorFields.Children.Add(desc);
            RawJsonBox.Text = u.Json != null ? u.Json.ToJson(true) : "";
        }
        void SaveInspector_Click(object sender, RoutedEventArgs e)
        {
            if (_inspected == null || _inspected.Json == null) return;
            foreach (var kv in _inspectorBoxes)
            {
                double v;
                if (TryNum(kv.Value.Text, out v)) _inspected.SetStat(kv.Key, v);
            }
            foreach (var child in InspectorFields.Children)
            {
                var tb = child as TextBox;
                if (tb != null && tb.Name == "DescBox") _inspected.Json.Set("unitDescription", new JStr(tb.Text));
            }
            var r = _store.WriteUnits(new[] { _inspected });
            UndoBtn.IsEnabled = _store.CanUndo;
            _inspected.RefreshAll();
            RawJsonBox.Text = _inspected.Json.ToJson(true);
            Status("Saved " + _inspected.Name + ". Backup: " + r.BackupFolder);
        }
        void SaveRaw_Click(object sender, RoutedEventArgs e)
        {
            if (_inspected == null) return;
            try
            {
                var parsed = JVal.Parse(RawJsonBox.Text) as JObj;
                if (parsed == null) { MessageBox.Show("Raw JSON must be a JSON object."); return; }
                _inspected.Json = parsed;
                var r = _store.WriteUnits(new[] { _inspected });
                UndoBtn.IsEnabled = _store.CanUndo;
                _inspected.RefreshAll();
                ShowInspector(_inspected);
                Status("Saved raw JSON for " + _inspected.Name + ".");
            }
            catch (Exception ex) { MessageBox.Show("JSON error: " + ex.Message, "Not saved"); }
        }
    }
}
