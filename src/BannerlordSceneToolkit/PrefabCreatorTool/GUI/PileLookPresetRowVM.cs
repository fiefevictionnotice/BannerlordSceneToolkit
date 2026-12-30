using System;
using TaleWorlds.Library;

namespace PrefabCreatorTool.GUI
{
    // One preset in the Pile Look fly-out's list. Clicking it loads it into the lines.
    public class PileLookPresetRowVM : ViewModel
    {
        private readonly Action<PileLookPresetRowVM> _onLoad;
        public readonly string Name;
        private readonly string _label, _kind;

        public PileLookPresetRowVM(string name, string kind, Action<PileLookPresetRowVM> onLoad)
        {
            Name = name ?? "";
            _label = Name;
            _kind = kind ?? "";
            _onLoad = onLoad;
        }

        [DataSourceProperty] public string Label { get => _label; set { } }
        [DataSourceProperty] public string Kind { get => _kind; set { } }

        public void ExecuteLoad() => _onLoad?.Invoke(this);
    }
}
