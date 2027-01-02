using System;
using System.Collections.Generic;
using System.Linq;
using BannerlordSceneToolkit;
using TaleWorlds.Library;

namespace MaterialSwapTool.GUI
{
    public class WeaponRowVM : ViewModel
    {
        private readonly Action<WeaponRowVM> _pick, _place;
        public readonly WeaponPreset Preset;
        public readonly string PieceId;      // null on a preset row; "" is the "(none)" row

        public WeaponRowVM(string title, string sub, WeaponPreset preset, string pieceId, bool current,
                           Action<WeaponRowVM> pick, Action<WeaponRowVM> place)
        {
            Title = title; Sub = sub; Preset = preset; PieceId = pieceId; _pick = pick; _place = place;
            RowColor = current ? "#2f5a3aFF" : "#1c1c1cFF";
        }

        [DataSourceProperty] public string Title { get; }
        [DataSourceProperty] public string Sub { get; }
        [DataSourceProperty] public string RowColor { get; }
        [DataSourceProperty] public bool ShowPlace => Preset != null;

        public void ExecutePick() => _pick?.Invoke(this);
        public void ExecutePlace() => _place?.Invoke(this);
    }

    // Weapon Assembler panel (Ctrl+Shift+G): pick a native multiplayer weapon, or build one piece
    // by piece, and place it in the scene. The work is in Core/WeaponAssembler.cs.
    public class WeaponAssemblerVM : ViewModel
    {
        private const string On = "#4fb96aFF", Off = "#55585cFF";
        private const int MaxRows = 150;
        private static readonly string[] Kinds = { "All", "Sword", "Axe", "Mace", "Polearm", "Thrown", "Shield", "Ranged" };

        // Kept between openings of the panel.
        private static string _tab = "Presets";
        private static string _search = "";
        private static int _kind, _orientation;
        private static bool _multiplayerOnly = true;
        private static WeaponPreset _build;

        private readonly Action _close, _drag;
        private MBBindingList<WeaponRowVM> _rows = new MBBindingList<WeaponRowVM>();
        private string _status = "Click a weapon to load it, or Place to put it where the camera is looking. The piece tabs swap single pieces of the loaded weapon.";

        public WeaponAssemblerVM(Action close, Action drag)
        {
            _close = close; _drag = drag;
            WeaponAssembler.EnsureLoaded();
            if (WeaponAssembler.LoadError != null) _status = "Could not read the game's crafting data: " + WeaponAssembler.LoadError;
            Refresh();
        }

        [DataSourceProperty]
        public MBBindingList<WeaponRowVM> Rows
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

        [DataSourceProperty] public string TabPresetsColor => _tab == "Presets" ? On : Off;
        [DataSourceProperty] public string TabBladeColor => _tab == "Blade" ? On : Off;
        [DataSourceProperty] public string TabGuardColor => _tab == "Guard" ? On : Off;
        [DataSourceProperty] public string TabHandleColor => _tab == "Handle" ? On : Off;
        [DataSourceProperty] public string TabPommelColor => _tab == "Pommel" ? On : Off;
        [DataSourceProperty] public string KindLabel => "Show: " + Kinds[_kind];
        [DataSourceProperty] public string PoolLabel => _multiplayerOnly ? "Pieces: multiplayer" : "Pieces: all";
        [DataSourceProperty] public string OrientationLabel => WeaponAssembler.Orientations[_orientation];
        [DataSourceProperty] public string TemplateLabel => _build?.Template ?? (_build?.Mesh != null ? "single mesh" : "no type");
        [DataSourceProperty] public string CountText { get; private set; } = "";

        [DataSourceProperty]
        public string BuildText
        {
            get
            {
                if (_build == null) return "Nothing loaded yet.";
                if (!string.IsNullOrEmpty(_build.Mesh)) return $"{_build.Name}  ({_build.Id})\nOne mesh: {_build.Mesh}";
                var lines = new List<string> { $"{_build.Name}  ({_build.Id})" };
                foreach (string type in WeaponAssembler.SlotTypes)
                {
                    WeaponAssembler.Templates.TryGetValue(_build.Template ?? "", out WeaponTemplate t);
                    if (t != null && !t.Has(type)) continue;
                    lines.Add(_build.Slots.TryGetValue(type, out WeaponSlot s) && !string.IsNullOrEmpty(s.PieceId)
                        ? $"{type}: {s.PieceId}  {s.Scale}%"
                        : $"{type}: none");
                }
                return string.Join("\n", lines);
            }
        }

        private void Changed()
        {
            foreach (string n in new[] { nameof(TabPresetsColor), nameof(TabBladeColor), nameof(TabGuardColor), nameof(TabHandleColor),
                                         nameof(TabPommelColor), nameof(KindLabel), nameof(PoolLabel), nameof(OrientationLabel),
                                         nameof(TemplateLabel), nameof(BuildText) })
                OnPropertyChanged(n);
        }

        private static bool Match(string term, params string[] fields)
        {
            if (string.IsNullOrWhiteSpace(term)) return true;
            foreach (string word in term.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (!fields.Any(f => f != null && f.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)) return false;
            return true;
        }

        private void Refresh()
        {
            var rows = new MBBindingList<WeaponRowVM>();
            int total = 0;
            if (_tab == "Presets")
            {
                string kind = Kinds[_kind];
                foreach (var p in WeaponAssembler.Presets)
                {
                    if (kind != "All" && p.Kind != kind) continue;
                    string what = p.Template ?? p.Kind;
                    if (!Match(_search, p.Name, p.Id, what, p.Kind)) continue;
                    if (++total > MaxRows) continue;
                    rows.Add(new WeaponRowVM(p.Name, p.Id + "  ·  " + what, p, null, _build != null && _build.Id == p.Id, Pick, PlaceRow));
                }
            }
            else if (_build == null || string.IsNullOrEmpty(_build.Template))
            {
                StatusText = "Load a crafted weapon from Presets first, or pick a weapon type with the < > buttons, then choose its pieces here.";
            }
            else
            {
                _build.Slots.TryGetValue(_tab, out WeaponSlot slot);
                string current = slot?.PieceId ?? "";
                WeaponAssembler.Templates.TryGetValue(_build.Template, out WeaponTemplate t);
                if (t != null && !t.Has(_tab))
                    StatusText = $"A {_build.Template} has no {_tab.ToLowerInvariant()}.";
                else
                {
                    if (_tab != "Handle") rows.Add(new WeaponRowVM("(none)", "leave this piece out", null, "", current == "", Pick, null));
                    foreach (var p in WeaponAssembler.PiecesFor(_build.Template, _tab, _multiplayerOnly).OrderBy(x => x.Id, StringComparer.OrdinalIgnoreCase))
                    {
                        if (!Match(_search, p.Name, p.Id, p.Mesh)) continue;
                        if (++total > MaxRows) continue;
                        rows.Add(new WeaponRowVM(p.Id, p.Name + "  ·  " + ((p.Next + p.Prev) * 100f).ToString("0") + " cm", null, p.Id, p.Id == current, Pick, null));
                    }
                }
            }
            Rows = rows;
            CountText = total > MaxRows ? $"showing {MaxRows} of {total} - type in Search to narrow it" : $"{total} shown";
            OnPropertyChanged(nameof(CountText));
            Changed();
        }

        private void Pick(WeaponRowVM row)
        {
            if (row.Preset != null)
            {
                _build = WeaponAssembler.Copy(row.Preset);
                StatusText = $"Loaded {row.Preset.Name}. Place puts it where the camera is looking.";
            }
            else if (_build != null && row.PieceId != null)
            {
                if (row.PieceId == "") _build.Slots.Remove(_tab);
                else
                {
                    int scale = _build.Slots.TryGetValue(_tab, out WeaponSlot old) ? old.Scale : 100;
                    _build.Slots[_tab] = new WeaponSlot { PieceId = row.PieceId, Scale = scale };
                }
                MarkCustom();
                StatusText = row.PieceId == "" ? $"{_tab} removed." : $"{_tab} set to {row.PieceId}.";
            }
            Refresh();
        }

        private static void MarkCustom()
        {
            if (_build == null || _build.Id.StartsWith("custom_", StringComparison.Ordinal)) return;
            _build.Name = "Custom (from " + _build.Name + ")";
            _build.Id = "custom_" + _build.Id;
        }

        private void PlaceRow(WeaponRowVM row)
        {
            if (row.Preset == null) return;
            _build = WeaponAssembler.Copy(row.Preset);
            ExecutePlace();
            Refresh();
        }

        public void ExecutePlace()
        {
            if (_build == null) { StatusText = "Load a weapon first."; return; }
            StatusText = WeaponAssembler.Place(_build, _orientation, out _);
        }

        public void ExecuteTab(string tab)
        {
            _tab = string.IsNullOrEmpty(tab) ? "Presets" : tab;
            Refresh();
        }

        public void ExecuteKind()
        {
            _kind = (_kind + 1) % Kinds.Length;
            _tab = "Presets";
            Refresh();
        }

        public void ExecutePool() { _multiplayerOnly = !_multiplayerOnly; Refresh(); }

        public void ExecuteOrientation()
        {
            _orientation = (_orientation + 1) % WeaponAssembler.Orientations.Length;
            Changed();
        }

        public void ExecuteTemplate(string d)
        {
            var order = WeaponAssembler.TemplateOrder;
            if (order.Count == 0) return;
            int step = d == "-1" ? -1 : 1;
            int at = _build?.Template != null ? order.IndexOf(_build.Template) : -1;
            string next = order[((at < 0 ? (step > 0 ? -1 : 0) : at) + step + order.Count) % order.Count];
            var old = _build;
            _build = new WeaponPreset { Id = "custom_" + next.ToLowerInvariant(), Name = "Custom " + next, Template = next, Kind = WeaponAssembler.KindOf(next) };
            if (old != null && WeaponAssembler.Templates.TryGetValue(next, out WeaponTemplate t))
                foreach (var kv in old.Slots)
                    if (t.Has(kv.Key) && (t.Usable.Count == 0 || t.Usable.Contains(kv.Value.PieceId)))
                        _build.Slots[kv.Key] = new WeaponSlot { PieceId = kv.Value.PieceId, Scale = kv.Value.Scale };
            StatusText = $"Weapon type: {next}. Pieces that do not fit this type were dropped.";
            Refresh();
        }

        public void ExecuteRandom()
        {
            string template = _build?.Template;
            if (string.IsNullOrEmpty(template))
            {
                StatusText = "Pick a weapon type first (load a crafted weapon, or use the < > buttons).";
                return;
            }
            var b = WeaponAssembler.RandomBuild(template, _multiplayerOnly);
            if (b == null) { StatusText = "No pieces found for " + template + "."; return; }
            _build = b;
            StatusText = "Random " + template + (_multiplayerOnly ? " from multiplayer pieces." : " from all pieces.");
            Refresh();
        }

        public void ExecuteScale(string d)
        {
            if (_build == null || _build.Slots.Count == 0) { StatusText = "Only crafted weapons have a piece size."; return; }
            int.TryParse(d, out int step);
            var targets = _tab == "Presets" ? _build.Slots.Values.ToList()
                        : (_build.Slots.TryGetValue(_tab, out WeaponSlot s) ? new List<WeaponSlot> { s } : new List<WeaponSlot>());
            if (targets.Count == 0) { StatusText = $"There is no {_tab.ToLowerInvariant()} to resize."; return; }
            foreach (var t in targets) t.Scale = Math.Max(50, Math.Min(200, t.Scale + step));
            MarkCustom();
            StatusText = (_tab == "Presets" ? "All pieces" : _tab) + (step > 0 ? " made bigger." : " made smaller.");
            Changed();
        }

        public void ExecuteClose() => _close?.Invoke();
        public void ExecuteDragStart() => _drag?.Invoke();
    }
}
