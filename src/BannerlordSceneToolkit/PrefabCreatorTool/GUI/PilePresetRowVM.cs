using System;
using System.Linq;
using PrefabCreatorTool.Core;
using TaleWorlds.Library;

namespace PrefabCreatorTool.GUI
{
    // One line in the Pile Generator's Presets list (the shipped presets, Core/PilePresets.cs).
    // Unlike a saved recipe card it has no Delete: a preset is part of the tool.
    public class PilePresetRowVM : ViewModel
    {
        private readonly Action<PilePresetRowVM> _onLoad;

        public PilePreset Preset { get; }

        public PilePresetRowVM(PilePreset preset, bool showCategory, Action<PilePresetRowVM> onLoad)
        {
            Preset = preset;
            _onLoad = onLoad;
            var r = preset.Recipe;
            int pieces = r.Entries.Sum(e => Math.Max(0, e.Count));
            Name = r.Name;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            CountText = pieces.ToString(inv) + " pcs, " + r.ScatterRadius.ToString("0.#", inv) + " m";
            NoteText = (showCategory ? preset.Category + ": " : "") + (preset.Note ?? "");
            HintText = (preset.Note ?? "") + " Loading it replaces the rows, radius, scale and max height above; nothing is placed until Generate. Rows: "
                + string.Join(", ", r.Entries.Select(e => e.PrefabName + " x" + e.Count.ToString(inv))) + ".";
        }

        [DataSourceProperty] public string Name { get; set; }
        [DataSourceProperty] public string CountText { get; set; }
        [DataSourceProperty] public string NoteText { get; set; }
        [DataSourceProperty] public string HintText { get; set; }

        public void ExecuteLoad() => _onLoad?.Invoke(this);
    }
}
