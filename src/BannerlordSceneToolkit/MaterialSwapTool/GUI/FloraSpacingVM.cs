using System;
using System.Globalization;
using BannerlordSceneToolkit;
using TaleWorlds.Library;

namespace MaterialSwapTool.GUI
{
    // Too-close flora panel (Ctrl+Shift+F). The work is in Core/FloraSpacing.cs.
    public class FloraSpacingVM : ViewModel
    {
        private readonly Action _close, _drag;
        private string _status = "Removes painted flora that stands closer than the distance to another plant, and nothing else. Pick where (whole scene, marked nodes or a painted area), press Preview to see what would go, then Apply.";
        private string _distance = FloraSpacing.MinDistance.ToString("0.##", CultureInfo.InvariantCulture);
        private string _radius = FloraSpacing.BrushRadius.ToString("0.#", CultureInfo.InvariantCulture);
        private int _seenFinished = SceneRoundTrip.Finished;
        private float _seenRadius = FloraSpacing.BrushRadius;
        private int _seenMarks = -1;

        public FloraSpacingVM(Action close, Action drag)
        {
            _close = close; _drag = drag;
            FloraSpacing.OwnerOpen = () => FloraSpacingLayer.IsOpen;
        }

        [DataSourceProperty]
        public string StatusText
        {
            get => _status;
            set { if (value != _status) { _status = value; OnPropertyChangedWithValue(value, nameof(StatusText)); } }
        }

        [DataSourceProperty]
        public string DistanceInput
        {
            get => _distance;
            set
            {
                if (value == _distance) return;
                _distance = value ?? "";
                OnPropertyChangedWithValue(value, nameof(DistanceInput));
                if (float.TryParse(_distance.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float d) && d > 0f) FloraSpacing.MinDistance = Math.Min(200f, d);
            }
        }

        [DataSourceProperty]
        public string KindsInput
        {
            get => FloraSpacing.KindFilter;
            set { if (value != FloraSpacing.KindFilter) { FloraSpacing.KindFilter = value ?? ""; OnPropertyChangedWithValue(value, nameof(KindsInput)); } }
        }

        [DataSourceProperty]
        public string KindDistancesInput
        {
            get => FloraSpacing.KindDistances;
            set { if (value != FloraSpacing.KindDistances) { FloraSpacing.KindDistances = value ?? ""; OnPropertyChangedWithValue(value, nameof(KindDistancesInput)); } }
        }

        [DataSourceProperty]
        public string RadiusInput
        {
            get => _radius;
            set
            {
                if (value == _radius) return;
                _radius = value ?? "";
                OnPropertyChangedWithValue(value, nameof(RadiusInput));
                if (float.TryParse(_radius.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float r) && r > 0f)
                { FloraSpacing.BrushRadius = Math.Max(1f, Math.Min(300f, r)); _seenRadius = FloraSpacing.BrushRadius; }
            }
        }

        [DataSourceProperty] public string KeepLabel => FloraSpacing.KeepLarger ? "Keeps: the larger plant" : "Keeps: a random one";
        [DataSourceProperty]
        public string AreaLabel => FloraSpacing.Area == FloraSpacing.AreaMode.WholeScene ? "Where: whole scene"
            : FloraSpacing.Area == FloraSpacing.AreaMode.Nodes ? "Where: marked nodes" : "Where: painted area";
        [DataSourceProperty] public string BrushLabel => FloraSpacing.Tool == FloraSpacing.MarkTool.Brush ? "Brush: ON" : "Brush: off";
        [DataSourceProperty] public string BrushColor => FloraSpacing.Tool == FloraSpacing.MarkTool.Brush ? "#4fb96aFF" : "#FFFFFFFF";
        [DataSourceProperty] public string NodesLabel => FloraSpacing.Tool == FloraSpacing.MarkTool.Nodes ? "Mark nodes: ON" : "Mark nodes: off";
        [DataSourceProperty] public string NodesColor => FloraSpacing.Tool == FloraSpacing.MarkTool.Nodes ? "#4fb96aFF" : "#FFFFFFFF";
        [DataSourceProperty] public string MarksText => FloraSpacing.MarksText();
        [DataSourceProperty]
        public string HowText
        {
            get
            {
                if (FloraSpacing.Tool == FloraSpacing.MarkTool.Brush) return "Brush: hold Left Ctrl and move the mouse over the ground to paint the area. Hold Shift as well to rub marks out. [ and ] change the size.";
                if (FloraSpacing.Tool == FloraSpacing.MarkTool.Nodes) return "Nodes: hold Left Ctrl and click a terrain node to mark it; click again to unmark. The node under the mouse is outlined in white.";
                return "Kinds: words found in the flora names, separated by commas (tree, pine, bush). Empty = every kind. Own distances: name=distance, for example oak=4, pine=3.";
            }
        }

        private void RefreshLabels()
        {
            OnPropertyChanged(nameof(KeepLabel)); OnPropertyChanged(nameof(AreaLabel)); OnPropertyChanged(nameof(BrushLabel)); OnPropertyChanged(nameof(BrushColor));
            OnPropertyChanged(nameof(NodesLabel)); OnPropertyChanged(nameof(NodesColor)); OnPropertyChanged(nameof(MarksText)); OnPropertyChanged(nameof(HowText));
        }

        // Called every frame by the layer.
        public void Tick()
        {
            if (Math.Abs(FloraSpacing.BrushRadius - _seenRadius) > 0.001f)
            {
                _seenRadius = FloraSpacing.BrushRadius;
                _radius = _seenRadius.ToString("0.#", CultureInfo.InvariantCulture);
                OnPropertyChanged(nameof(RadiusInput));
            }
            int marks = FloraSpacing.Circles.Count * 100003 + FloraSpacing.Nodes.Count + (int)FloraSpacing.Area * 7;
            if (marks != _seenMarks) { _seenMarks = marks; RefreshLabels(); }
            if (SceneRoundTrip.Busy) StatusText = SceneRoundTrip.Status;
            else if (SceneRoundTrip.Finished != _seenFinished) { _seenFinished = SceneRoundTrip.Finished; StatusText = SceneRoundTrip.LastResult; }
        }

        public void ExecuteKeep() { FloraSpacing.KeepLarger = !FloraSpacing.KeepLarger; RefreshLabels(); }

        public void ExecuteArea()
        {
            FloraSpacing.Area = (FloraSpacing.AreaMode)(((int)FloraSpacing.Area + 1) % 3);
            if (FloraSpacing.Area == FloraSpacing.AreaMode.WholeScene) FloraSpacing.Tool = FloraSpacing.MarkTool.Off;
            RefreshLabels();
        }

        public void ExecuteBrush()
        {
            bool on = FloraSpacing.Tool != FloraSpacing.MarkTool.Brush;
            FloraSpacing.Tool = on ? FloraSpacing.MarkTool.Brush : FloraSpacing.MarkTool.Off;
            if (on) FloraSpacing.Area = FloraSpacing.AreaMode.Brush;
            RefreshLabels();
        }

        public void ExecuteNodes()
        {
            bool on = FloraSpacing.Tool != FloraSpacing.MarkTool.Nodes;
            FloraSpacing.Tool = on ? FloraSpacing.MarkTool.Nodes : FloraSpacing.MarkTool.Off;
            if (on) FloraSpacing.Area = FloraSpacing.AreaMode.Nodes;
            RefreshLabels();
        }

        public void ExecuteRadius(string d)
        {
            float.TryParse(d, NumberStyles.Float, CultureInfo.InvariantCulture, out float f);
            FloraSpacing.BrushRadius = (float)Math.Round(Math.Max(1f, Math.Min(300f, FloraSpacing.BrushRadius * (f > 0 ? 1.25f : 0.8f))), 1);
        }

        public void ExecuteClear() { FloraSpacing.ClearMarks(); StatusText = "Marks cleared."; RefreshLabels(); }
        public void ExecutePreview() { StatusText = FloraSpacing.Preview(); }

        public void ExecuteApply()
        {
            FloraSpacing.Apply(out string msg);
            StatusText = msg;
            RefreshLabels();
        }

        public void ExecuteTakeBack()
        {
            if (!SceneRoundTrip.RestoreLast(out string err)) StatusText = err;
        }

        public void ExecuteClose() => _close?.Invoke();
        public void ExecuteDragStart() => _drag?.Invoke();
    }
}
