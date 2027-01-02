using System;
using System.Collections.Generic;
using System.Linq;
using BannerlordSceneToolkit;
using TaleWorlds.Library;

namespace MaterialSwapTool.GUI
{
    public class TerrainPresetRowVM : ViewModel
    {
        private readonly Action<TerrainPresetRowVM> _pick;
        public readonly TerrainPreset Preset;
        public TerrainPresetRowVM(TerrainPreset p, bool current, Action<TerrainPresetRowVM> pick)
        {
            Preset = p; _pick = pick;
            RowColor = current ? "#2f5a3aFF" : "#1c1c1cFF";
        }
        [DataSourceProperty] public string Title => Preset.Id;
        [DataSourceProperty] public string Sub => Preset.Layers.Count + " layers, " + Preset.Season + (Preset.Naval ? ", Naval DLC" : "");
        [DataSourceProperty] public string RowColor { get; }
        public void ExecutePick() => _pick?.Invoke(this);
    }

    public class TerrainLayerRowVM : ViewModel
    {
        private readonly Action<TerrainLayerRowVM> _pick;
        public readonly int Index;
        public TerrainLayerRowVM(int index, TerrainPresetLayer l, bool current, Action<TerrainLayerRowVM> pick)
        {
            Index = index; _pick = pick;
            RowColor = current ? "#2f5a3aFF" : "#1c1c1cFF";
            Title = (index + 1) + ". " + l.Name + (l.MeshBlend ? " (mesh blend)" : "");
            Sub = l.Diffuse + (string.IsNullOrEmpty(l.Physics) ? "" : ", " + l.Physics) + (l.Flora.Count > 0 ? ", " + l.Flora.Count + " flora" : "");
        }
        [DataSourceProperty] public string Title { get; }
        [DataSourceProperty] public string Sub { get; }
        [DataSourceProperty] public string RowColor { get; }
        public void ExecutePick() => _pick?.Invoke(this);
    }

    // Terrain layer presets panel (Ctrl+Shift+L). The work is in Core/TerrainLayerPresets.cs.
    public class TerrainPresetsVM : ViewModel
    {
        private static string _group = "All";
        private static string _currentId;
        private static int _layer = -1;
        private static bool _sameEverySeason = true;
        private static string _saveName = "";

        private readonly Action _close, _drag;
        private MBBindingList<TerrainPresetRowVM> _rows = new MBBindingList<TerrainPresetRowVM>();
        private MBBindingList<TerrainLayerRowVM> _layers = new MBBindingList<TerrainLayerRowVM>();
        private string _status = "Pick a preset on the left to see its layers. Replace swaps this scene's layers for the preset's and keeps your paint; Add puts layers in unpainted. The scene is saved and loaded again each time.";
        private int _seenFinished = SceneRoundTrip.Finished;
        private List<string> _sceneLayers = new List<string>();
        private string _sceneError;

        public TerrainPresetsVM(Action close, Action drag)
        {
            _close = close; _drag = drag;
            TerrainLayerPresets.EnsureLoaded();
            if (TerrainLayerPresets.LoadError != null) _status = "Could not read the presets file: " + TerrainLayerPresets.LoadError;
            ReadScene();
            Refresh();
        }

        private static TerrainPreset Current => TerrainLayerPresets.Presets.FirstOrDefault(p => p.Id == _currentId);

        private void ReadScene() { _sceneLayers = TerrainLayerPresets.SceneLayers(out _sceneError); }

        [DataSourceProperty]
        public MBBindingList<TerrainPresetRowVM> Rows
        {
            get => _rows;
            set { if (value != _rows) { _rows = value; OnPropertyChangedWithValue(value, nameof(Rows)); } }
        }

        [DataSourceProperty]
        public MBBindingList<TerrainLayerRowVM> Layers
        {
            get => _layers;
            set { if (value != _layers) { _layers = value; OnPropertyChangedWithValue(value, nameof(Layers)); } }
        }

        [DataSourceProperty]
        public string StatusText
        {
            get => _status;
            set { if (value != _status) { _status = value; OnPropertyChangedWithValue(value, nameof(StatusText)); } }
        }

        [DataSourceProperty]
        public string SaveNameInput
        {
            get => _saveName;
            set { if (value != _saveName) { _saveName = value ?? ""; OnPropertyChangedWithValue(value, nameof(SaveNameInput)); } }
        }

        [DataSourceProperty] public string GroupLabel => "Show: " + _group;
        [DataSourceProperty] public string SeasonLabel => _sameEverySeason ? "Look: as on the source map, in every season" : "Look: exact copy, season by season";

        [DataSourceProperty]
        public string SceneText
        {
            get
            {
                if (_sceneError != null) return "This scene: " + _sceneError;
                return "This scene (as last saved), " + _sceneLayers.Count + " of " + TerrainLayerPresets.MaxLayers + " layers: " + string.Join(", ", _sceneLayers.Select((n, i) => (i + 1) + " " + n));
            }
        }

        [DataSourceProperty]
        public string DetailText
        {
            get
            {
                var p = Current;
                if (p == null) return "No preset picked.";
                string s = p.Id + " - " + p.Group + ". " + p.Note;
                if (p.Naval) s += (TerrainLayerPresets.NavalLoaded() ? " Uses Naval DLC textures." : " Uses Naval DLC textures, and the Naval DLC module is not in the Modules folder: those layers will show as missing texture.") ;
                return s.Trim();
            }
        }

        private void Refresh()
        {
            var rows = new MBBindingList<TerrainPresetRowVM>();
            foreach (var p in TerrainLayerPresets.Presets)
            {
                if (_group != "All" && !string.Equals(p.Group, _group, StringComparison.OrdinalIgnoreCase)) continue;
                rows.Add(new TerrainPresetRowVM(p, p.Id == _currentId, Pick));
            }
            Rows = rows;
            var layers = new MBBindingList<TerrainLayerRowVM>();
            var cur = Current;
            if (cur != null)
                for (int i = 0; i < cur.Layers.Count; i++) layers.Add(new TerrainLayerRowVM(i, cur.Layers[i], i == _layer, PickLayer));
            Layers = layers;
            OnPropertyChanged(nameof(GroupLabel)); OnPropertyChanged(nameof(SeasonLabel)); OnPropertyChanged(nameof(SceneText)); OnPropertyChanged(nameof(DetailText));
        }

        private void Pick(TerrainPresetRowVM row)
        {
            _currentId = row.Preset.Id; _layer = -1;
            StatusText = TerrainLayerPresets.Describe(row.Preset, TerrainLayerPresets.Mode.Replace, -1, _sceneLayers);
            Refresh();
        }

        private void PickLayer(TerrainLayerRowVM row)
        {
            _layer = row.Index;
            var p = Current;
            if (p != null)
            {
                var l = p.Layers[row.Index];
                StatusText = $"{l.Name}: texture {l.Diffuse}, tiling {l.Scale}, physics {l.Physics}" + (l.MeshBlend ? ", mesh blend layer" : "") + (l.Flora.Count > 0 ? ". Flora: " + string.Join(", ", l.Flora) : ". No layer flora.");
            }
            Refresh();
        }

        public void Tick()
        {
            if (SceneRoundTrip.Busy) StatusText = SceneRoundTrip.Status;
            else if (SceneRoundTrip.Finished != _seenFinished)
            {
                _seenFinished = SceneRoundTrip.Finished;
                StatusText = SceneRoundTrip.LastResult;
                ReadScene();
                OnPropertyChanged(nameof(SceneText));
            }
        }

        public void ExecuteGroup()
        {
            var groups = new List<string> { "All" };
            groups.AddRange(TerrainLayerPresets.Presets.Select(p => p.Group).Distinct(StringComparer.OrdinalIgnoreCase));
            int at = groups.FindIndex(g => string.Equals(g, _group, StringComparison.OrdinalIgnoreCase));
            _group = groups[(at + 1) % groups.Count];
            Refresh();
        }

        public void ExecuteSeason() { _sameEverySeason = !_sameEverySeason; OnPropertyChanged(nameof(SeasonLabel)); }

        private void Do(TerrainLayerPresets.Mode mode)
        {
            var p = Current;
            if (p == null) { StatusText = "Pick a preset first."; return; }
            ReadScene();
            string what = TerrainLayerPresets.Describe(p, mode, _layer, _sceneLayers);
            if (what.Contains("not possible") || what.Contains("pick a layer")) { StatusText = what; return; }
            TerrainLayerPresets.Apply(p, mode, _layer, _sameEverySeason, out string msg);
            StatusText = msg;
        }

        public void ExecuteReplace() => Do(TerrainLayerPresets.Mode.Replace);
        public void ExecuteAddAll() => Do(TerrainLayerPresets.Mode.AddAll);
        public void ExecuteAddOne() => Do(TerrainLayerPresets.Mode.AddOne);

        public void ExecuteSave()
        {
            StatusText = TerrainLayerPresets.SaveCurrent(_saveName);
            Refresh();
        }

        public void ExecuteTakeBack()
        {
            if (!SceneRoundTrip.RestoreLast(out string err)) StatusText = err;
        }

        public void ExecuteClose() => _close?.Invoke();
        public void ExecuteDragStart() => _drag?.Invoke();
    }
}
