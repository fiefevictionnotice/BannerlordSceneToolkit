using System;
using BannerlordSceneToolkit;
using TaleWorlds.Library;

namespace MaterialSwapTool.GUI
{
    // Wind Sway panel (Ctrl+Shift+W): axis, angle and speed for Core/WindSway.cs.
    public class WindSwayVM : ViewModel
    {
        private const string On = "#4fb96aFF", Off = "#55585cFF";
        private static char _axis = 'x';
        private static float _angle = 6f, _speed = 1f;
        private readonly Action _close, _drag;
        private string _status = "Select the piece(s), pick an axis, then Apply. The piece is moved under an empty holder at scale 1 so it keeps its size.";

        public WindSwayVM(Action close, Action drag) { _close = close; _drag = drag; }

        [DataSourceProperty] public string AxisXColor => _axis == 'x' ? On : Off;
        [DataSourceProperty] public string AxisYColor => _axis == 'y' ? On : Off;
        [DataSourceProperty] public string AxisZColor => _axis == 'z' ? On : Off;
        [DataSourceProperty] public string AngleText => _angle.ToString("0.#") + " deg each way";
        [DataSourceProperty] public string SpeedText => "speed " + _speed.ToString("0.00");
        [DataSourceProperty]
        public string StatusText
        {
            get => _status;
            set { if (value != _status) { _status = value; OnPropertyChangedWithValue(value, nameof(StatusText)); } }
        }

        public void ExecuteAxis(string a)
        {
            _axis = string.IsNullOrEmpty(a) ? 'x' : char.ToLowerInvariant(a[0]);
            OnPropertyChanged(nameof(AxisXColor)); OnPropertyChanged(nameof(AxisYColor)); OnPropertyChanged(nameof(AxisZColor));
        }

        public void ExecuteAngle(string d)
        {
            float.TryParse(d, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float step);
            _angle = Math.Max(0.5f, Math.Min(90f, _angle + step));
            OnPropertyChanged(nameof(AngleText));
        }

        public void ExecuteSpeed(string d)
        {
            float.TryParse(d, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float step);
            _speed = Math.Max(0.05f, Math.Min(20f, _speed + step));
            OnPropertyChanged(nameof(SpeedText));
        }

        public void ExecuteApply() { StatusText = WindSway.Apply(Core.SelectionMemory.GetSelection(), _axis, _angle, _speed); }
        public void ExecuteStop() { StatusText = WindSway.Stop(Core.SelectionMemory.GetSelection()); }
        public void ExecuteClose() => _close?.Invoke();
        public void ExecuteDragStart() => _drag?.Invoke();
    }
}
