using System;
using System.Collections.Generic;
using System.Linq;
using BannerlordSceneToolkit;
using TaleWorlds.Library;

namespace MaterialSwapTool.GUI
{
    public class DecorRowVM : ViewModel
    {
        private readonly Action<DecorRowVM> _pick, _place;
        public readonly DecorSet Set;

        public DecorRowVM(DecorSet set, bool current, Action<DecorRowVM> pick, Action<DecorRowVM> place)
        {
            Set = set; _pick = pick; _place = place;
            RowColor = current ? "#2f5a3aFF" : "#1c1c1cFF";
        }

        [DataSourceProperty] public string Title => Set.Name;
        [DataSourceProperty] public string Sub => Set.Category;
        [DataSourceProperty] public string RowColor { get; }

        public void ExecutePick() => _pick?.Invoke(this);
        public void ExecutePlace() => _place?.Invoke(this);
    }

    // Decoration Sets panel (Ctrl+Shift+D). The work is in Core/DecorSets.cs; the sets themselves
    // are in ReferenceData\decor_sets.json.
    public class DecorSetsVM : ViewModel
    {
        private static string _search = "";
        private static string _category = "All";
        private static string _currentId;
        private static float _density = 1f;

        private readonly Action _close, _drag;
        private MBBindingList<DecorRowVM> _rows = new MBBindingList<DecorRowVM>();
        private string _status = "Select the table, rack, shelf or floor piece(s) to dress, then press Place on a set. With nothing selected the set is laid out on the ground where the camera is looking.";

        public DecorSetsVM(Action close, Action drag)
        {
            _close = close; _drag = drag;
            DecorSets.EnsureLoaded();
            if (DecorSets.LoadError != null) _status = "Could not read decor_sets.json: " + DecorSets.LoadError;
            Refresh();
        }

        [DataSourceProperty]
        public MBBindingList<DecorRowVM> Rows
        {
            get => _rows;
            set { if (value != _rows) { _rows = value; OnPropertyChangedWithValue(value, nameof(Rows)); } }
        }

        [DataSourceProperty]
        public string SearchTerm
        {
            get => _search;
            set { if (value != _search) { _search = value ?? ""; OnPropertyChangedWithValue(value, nameof(SearchTerm)); Refresh(); } }
        }

        [DataSourceProperty]
        public string StatusText
        {
            get => _status;
            set { if (value != _status) { _status = value; OnPropertyChangedWithValue(value, nameof(StatusText)); } }
        }

        [DataSourceProperty] public string CategoryLabel => "Show: " + _category;
        [DataSourceProperty] public string DensityText => "Amount " + (_density * 100f).ToString("0") + "%";
        [DataSourceProperty] public string CountText { get; private set; } = "";

        [DataSourceProperty]
        public string DetailText
        {
            get
            {
                var s = Current;
                return s == null ? "No set picked yet." : s.Name + "\n" + s.Hint;
            }
        }

        private static DecorSet Current => DecorSets.Sets.FirstOrDefault(s => s.Id == _currentId);

        private void Refresh()
        {
            var rows = new MBBindingList<DecorRowVM>();
            string[] words = (_search ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var s in DecorSets.Sets)
            {
                if (_category != "All" && !string.Equals(s.Category, _category, StringComparison.OrdinalIgnoreCase)) continue;
                string hay = s.Name + " " + s.Category + " " + s.Hint + " " + s.Id;
                if (words.Any(w => hay.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                rows.Add(new DecorRowVM(s, s.Id == _currentId, Pick, PlaceRow));
            }
            Rows = rows;
            CountText = rows.Count + " of " + DecorSets.Sets.Count + " sets";
            OnPropertyChanged(nameof(CountText));
            OnPropertyChanged(nameof(CategoryLabel));
            OnPropertyChanged(nameof(DensityText));
            OnPropertyChanged(nameof(DetailText));
        }

        private void Pick(DecorRowVM row)
        {
            _currentId = row.Set.Id;
            StatusText = row.Set.Hint;
            Refresh();
        }

        private void PlaceRow(DecorRowVM row)
        {
            _currentId = row.Set.Id;
            ExecutePlace();
            Refresh();
        }

        public void ExecutePlace()
        {
            var s = Current;
            if (s == null) { StatusText = "Pick a set first."; return; }
            StatusText = DecorSets.Place(s, _density, Core.SelectionMemory.GetSelection());
        }

        public void ExecuteReroll() { StatusText = DecorSets.Reroll(_density); }
        public void ExecuteUndo() { StatusText = DecorSets.Undo(); }

        public void ExecuteReload()
        {
            DecorSets.EnsureLoaded(true);
            StatusText = DecorSets.LoadError != null ? "Could not read decor_sets.json: " + DecorSets.LoadError : $"Read {DecorSets.Sets.Count} sets from decor_sets.json.";
            Refresh();
        }

        public void ExecuteCategory()
        {
            var cats = new List<string> { "All" };
            cats.AddRange(DecorSets.Sets.Select(s => s.Category).Distinct(StringComparer.OrdinalIgnoreCase));
            int at = cats.FindIndex(c => string.Equals(c, _category, StringComparison.OrdinalIgnoreCase));
            _category = cats[(at + 1) % cats.Count];
            Refresh();
        }

        public void ExecuteDensity(string d)
        {
            float.TryParse(d, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float step);
            _density = Math.Max(0.25f, Math.Min(3f, _density + step));
            OnPropertyChanged(nameof(DensityText));
        }

        public void ExecuteClose() => _close?.Invoke();
        public void ExecuteDragStart() => _drag?.Invoke();
    }
}
