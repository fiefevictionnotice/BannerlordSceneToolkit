using System;
using TaleWorlds.Library;

namespace PrefabCreatorTool.GUI
{
    // One line of the Pile Look fly-out: every mesh that uses From gets To instead.
    public class PileLookRowVM : ViewModel
    {
        private readonly Action<PileLookRowVM> _onRemove;
        private string _from, _to, _color;

        public PileLookRowVM(string from, string to, string color, Action<PileLookRowVM> onRemove)
        {
            _from = from ?? "";
            _to = to ?? "";
            _color = color ?? "";
            _onRemove = onRemove;
        }

        [DataSourceProperty]
        public string From
        {
            get => _from;
            set { if (value != _from) { _from = value; OnPropertyChangedWithValue(value, nameof(From)); } }
        }

        [DataSourceProperty]
        public string To
        {
            get => _to;
            set { if (value != _to) { _to = value; OnPropertyChangedWithValue(value, nameof(To)); } }
        }

        [DataSourceProperty]
        public string Color
        {
            get => _color;
            set { if (value != _color) { _color = value; OnPropertyChangedWithValue(value, nameof(Color)); } }
        }

        public void ExecuteRemove() => _onRemove?.Invoke(this);
    }
}
