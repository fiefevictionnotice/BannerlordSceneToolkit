using System;
using System.Globalization;
using PrefabSwapperTool.Core;
using TaleWorlds.Library;

namespace PrefabSwapperTool.GUI
{
    // F4 Placement panel: line alignment on top, "let it fall" below. All the work is in
    // Core/PlacementActions (shared with the hotkeys) and Core/PlacementEngine; this class is
    // the buttons, the settings boxes and the status line.
    public class PlacementVM : ViewModel
    {
        private readonly Action _closeAction;
        private readonly Action _beginDragAction;

        private string _statusText = "Select something in the editor, then pick an action.";
        private string _lineText;
        private string _axisLabel;
        private string _uprightLabel;
        private string _handleLabel;
        private string _maxLeanInput;
        private string _groundPercentInput;
        private string _maxHeightInput;
        private string _pileRadiusInput;
        private string _spinLabel;
        private string _childrenLabel;
        private string _groupLabel;
        private string _bodilessLabel;
        private string _contactsLabel;
        private string _undoLabel = "Undo Last";
        private string _pickLabel = "Pick 2 Points";
        private string _lastPickMessage = PlacementActions.LastPickMessage;

        public PlacementVM(Action closeAction, Action beginDragAction)
        {
            _closeAction = closeAction;
            _beginDragAction = beginDragAction;
            _maxLeanInput = PlacementActions.MaxLeanDegrees.ToString("0.##", CultureInfo.InvariantCulture);
            _groundPercentInput = PlacementActions.GroundPercent.ToString("0.#", CultureInfo.InvariantCulture);
            _maxHeightInput = PlacementActions.MaxHeight > 0f ? PlacementActions.MaxHeight.ToString("0.##", CultureInfo.InvariantCulture) : "";
            _pileRadiusInput = PlacementActions.PileRadius < 0f ? "auto" : PlacementActions.PileRadius.ToString("0.##", CultureInfo.InvariantCulture);
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            LineText = PlacementActions.LineDescription();
            switch (PlacementActions.Axis)
            {
                case PlacementEngine.AlignAxis.X: AxisLabel = "Axis: Local X"; break;
                case PlacementEngine.AlignAxis.Y: AxisLabel = "Axis: Local Y"; break;
                case PlacementEngine.AlignAxis.Z: AxisLabel = "Axis: Local Z"; break;
                default: AxisLabel = "Axis: Longest Side"; break;
            }
            UprightLabel = PlacementActions.KeepUpright ? "Keep Upright: On" : "Keep Upright: Off";
            SeparateLabel = PlacementActions.SeparateSupports ? "Supports: Separate Things" : "Supports: Any";
            EndToEndLabel = PlacementActions.FitEndToEnd ? "Several: End To End" : "Several: Each Fills Line";

            HandleLabel = PlacementActions.HoldByOrigin ? "Hold By: Origin" : "Hold By: Center";
            SpinLabel = PlacementActions.PileRandomSpin ? "Pile Button Spin: Random" : "Pile Button Spin: Keep";
            ChildrenLabel = PlacementActions.ChildrenSeparately ? "Parents: Settle Children" : "Parents: Move As One";
            GroupLabel = PlacementActions.AsOnePiece ? "Fall: As One Piece" : "Fall: One By One";
            BodilessLabel = PlacementActions.LandOnBodiless ? "Bodyless: Solid" : "Bodyless: Ignore";
            ContactsLabel = PlacementActions.SettleContacts == 2 ? "Settle: 2 Contacts" : PlacementActions.SettleContacts == 3 ? "Settle: 3 Contacts" : "Settle: Balanced";
            var next = BannerlordSceneToolkit.EditUndo.NextLabel;
            UndoLabel = next == null ? "Undo Last" : "Undo: " + next;
        }

        // Called every tick by the layer: the line and the undo label can change from a hotkey
        // while the panel is open.
        public void RefreshLive()
        {
            var line = PlacementActions.PickHelp ?? PlacementActions.LineDescription();
            if (line != _lineText) LineText = line;
            var next = BannerlordSceneToolkit.EditUndo.NextLabel;
            var label = next == null ? "Undo Last" : "Undo: " + next;
            if (label != _undoLabel) UndoLabel = label;
            var pick = PlacementActions.PickStage > 0 ? "Cancel Picking" : "Pick 2 Points";
            if (pick != _pickLabel) PickLabel = pick;
            if (PlacementActions.LastPickMessage != _lastPickMessage)
            {
                _lastPickMessage = PlacementActions.LastPickMessage;
                if (!string.IsNullOrEmpty(_lastPickMessage)) StatusText = _lastPickMessage;
            }
        }

        private void Report(string message)
        {
            StatusText = message;
            RefreshLabels();
        }

        // Reads the two number boxes into the shared settings. Returns false (with a status
        // message) when a box does not hold a usable number.
        private bool ReadNumbers()
        {
            if (!float.TryParse((MaxLeanInput ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lean) || lean < 0f || lean > 90f)
            {
                StatusText = $"Max Lean '{MaxLeanInput}' is not a number of degrees between 0 and 90.";
                return false;
            }
            float radius;
            var radiusText = (PileRadiusInput ?? "").Trim();
            if (radiusText.Length == 0 || radiusText.Equals("auto", StringComparison.OrdinalIgnoreCase)) radius = -1f;
            else if (!float.TryParse(radiusText, NumberStyles.Float, CultureInfo.InvariantCulture, out radius) || radius < 0f || radius > 200f)
            {
                StatusText = $"Pile Radius '{PileRadiusInput}' is not 'auto' or a number between 0 and 200.";
                return false;
            }
            float ground = 0f;
            var groundText = (GroundPercentInput ?? "").Trim().TrimEnd('%').Trim();
            if (groundText.Length > 0 && (!float.TryParse(groundText, NumberStyles.Float, CultureInfo.InvariantCulture, out ground) || ground < 0f || ground > 100f))
            {
                StatusText = $"To Ground % '{GroundPercentInput}' is not a number between 0 and 100.";
                return false;
            }
            // Max Height: empty, 0 or "off" switches it off.
            float maxHeight = 0f;
            var heightText = (MaxHeightInput ?? "").Trim().TrimEnd('m', 'M').Trim();
            if (heightText.Length > 0 && !heightText.Equals("off", StringComparison.OrdinalIgnoreCase)
                && (!float.TryParse(heightText, NumberStyles.Float, CultureInfo.InvariantCulture, out maxHeight) || maxHeight < 0f || maxHeight > 500f))
            {
                StatusText = $"Max Height '{MaxHeightInput}' is not a number of meters between 0 and 500. Leave it empty or 0 to switch it off.";
                return false;
            }
            PlacementActions.MaxHeight = maxHeight;
            PlacementActions.GroundPercent = ground;
            PlacementActions.MaxLeanDegrees = lean;
            PlacementActions.PileRadius = radius;
            return true;
        }

        // ---------------------------------------------------------------- commands

        public void ExecuteClose() => _closeAction?.Invoke();
        public void ExecuteDragStart() => _beginDragAction?.Invoke();

        public void ExecuteSetLine() => Report(PlacementActions.SetLineFromSelection());
        public void ExecuteClearLine() => Report(PlacementActions.ClearLine());
        public void ExecuteAlign() => Report(PlacementActions.Align());
        public void ExecuteAlignSnap() => Report(PlacementActions.AlignAndSnap());
        public void ExecuteAlignSnapResize() => Report(PlacementActions.AlignSnapResize());
        private string _fitLabel = "Resize: Keep Shape";
        [DataSourceProperty] public string FitLabel { get => _fitLabel; set { if (value != _fitLabel) { _fitLabel = value; OnPropertyChangedWithValue(value, nameof(FitLabel)); } } }
        public void ExecuteToggleFit()
        {
            PlacementActions.FitKeepShape = !PlacementActions.FitKeepShape;
            FitLabel = PlacementActions.FitKeepShape ? "Resize: Keep Shape" : "Resize: Stretch Length";
        }
        private string _separateLabel = "Supports: Any", _endToEndLabel = "Several: End To End";
        [DataSourceProperty] public string SeparateLabel { get => _separateLabel; set { if (value != _separateLabel) { _separateLabel = value; OnPropertyChangedWithValue(value, nameof(SeparateLabel)); } } }
        [DataSourceProperty] public string EndToEndLabel { get => _endToEndLabel; set { if (value != _endToEndLabel) { _endToEndLabel = value; OnPropertyChangedWithValue(value, nameof(EndToEndLabel)); } } }
        public void ExecuteToggleSeparate() { PlacementActions.SeparateSupports = !PlacementActions.SeparateSupports; RefreshLabels(); }
        public void ExecuteToggleEndToEnd() { PlacementActions.FitEndToEnd = !PlacementActions.FitEndToEnd; RefreshLabels(); }
        public void ExecuteSnapOnly() => Report(PlacementActions.SnapOnly());
        public void ExecuteDistribute() => Report(PlacementActions.Distribute());

        // "The next two clicks in the scene are the ends of the line." Pressing it again cancels.
        public void ExecutePickLine()
        {
            Report(PlacementActions.PickStage > 0 ? PlacementActions.CancelPickLine() : PlacementActions.BeginPickLine());
        }

        public void ExecuteCycleAxis()
        {
            PlacementActions.Axis = (PlacementEngine.AlignAxis)(((int)PlacementActions.Axis + 1) % 4);
            RefreshLabels();
        }

        public void ExecuteToggleUpright() { PlacementActions.KeepUpright = !PlacementActions.KeepUpright; RefreshLabels(); }
        public void ExecuteToggleHandle() { PlacementActions.HoldByOrigin = !PlacementActions.HoldByOrigin; RefreshLabels(); }
        public void ExecuteToggleChildren() { PlacementActions.ChildrenSeparately = !PlacementActions.ChildrenSeparately; RefreshLabels(); Report(PlacementActions.ChildrenSeparately ? "Parents: Settle Children. A selected empty parent stays put and each of its children drops, settles or piles on its own." : "Parents: Move As One. A selected empty parent moves as one block with everything under it."); }
        public void ExecuteSelectPiles() => Report(PlacementActions.SelectPilePieces());
        public void ExecuteToggleSpin() { PlacementActions.PileRandomSpin = !PlacementActions.PileRandomSpin; RefreshLabels(); }
        public void ExecuteToggleGroup() { PlacementActions.AsOnePiece = !PlacementActions.AsOnePiece; RefreshLabels(); }
        public void ExecuteCycleContacts()
        {
            PlacementActions.SettleContacts = PlacementActions.SettleContacts == 0 ? 2 : PlacementActions.SettleContacts == 2 ? 3 : 0;
            RefreshLabels();
        }
        public void ExecuteToggleBodiless() { PlacementActions.LandOnBodiless = !PlacementActions.LandOnBodiless; RefreshLabels(); }

        public void ExecuteDrop() { if (ReadNumbers()) Report(PlacementActions.Drop()); }
        public void ExecuteSettle() { if (ReadNumbers()) Report(PlacementActions.Settle()); }
        public void ExecutePile() { if (ReadNumbers()) Report(PlacementActions.Pile()); }

        public void ExecuteUndo()
        {
            ManipulationWatcher.SuppressSelfEdit(1.5f);
            var (ok, message) = BannerlordSceneToolkit.EditUndo.UndoLast();
            Report(message);
        }

        // ---------------------------------------------------------------- bound properties

        [DataSourceProperty]
        public string StatusText
        {
            get => _statusText;
            set { if (value != _statusText) { _statusText = value; OnPropertyChangedWithValue(value, nameof(StatusText)); } }
        }

        [DataSourceProperty]
        public string LineText
        {
            get => _lineText;
            set { if (value != _lineText) { _lineText = value; OnPropertyChangedWithValue(value, nameof(LineText)); } }
        }

        [DataSourceProperty]
        public string AxisLabel
        {
            get => _axisLabel;
            set { if (value != _axisLabel) { _axisLabel = value; OnPropertyChangedWithValue(value, nameof(AxisLabel)); } }
        }

        [DataSourceProperty]
        public string UprightLabel
        {
            get => _uprightLabel;
            set { if (value != _uprightLabel) { _uprightLabel = value; OnPropertyChangedWithValue(value, nameof(UprightLabel)); } }
        }

        [DataSourceProperty]
        public string HandleLabel
        {
            get => _handleLabel;
            set { if (value != _handleLabel) { _handleLabel = value; OnPropertyChangedWithValue(value, nameof(HandleLabel)); } }
        }

        [DataSourceProperty]
        public string MaxLeanInput
        {
            get => _maxLeanInput;
            set { if (value != _maxLeanInput) { _maxLeanInput = value; OnPropertyChangedWithValue(value, nameof(MaxLeanInput)); } }
        }

        [DataSourceProperty]
        public string PileRadiusInput
        {
            get => _pileRadiusInput;
            set { if (value != _pileRadiusInput) { _pileRadiusInput = value; OnPropertyChangedWithValue(value, nameof(PileRadiusInput)); } }
        }

        [DataSourceProperty]
        public string GroundPercentInput
        {
            get => _groundPercentInput;
            set { if (value != _groundPercentInput) { _groundPercentInput = value; OnPropertyChangedWithValue(value, nameof(GroundPercentInput)); } }
        }

        [DataSourceProperty]
        public string MaxHeightInput
        {
            get => _maxHeightInput;
            set { if (value != _maxHeightInput) { _maxHeightInput = value; OnPropertyChangedWithValue(value, nameof(MaxHeightInput)); } }
        }

        [DataSourceProperty]
        public string ChildrenLabel
        {
            get => _childrenLabel;
            set { if (value != _childrenLabel) { _childrenLabel = value; OnPropertyChangedWithValue(value, nameof(ChildrenLabel)); } }
        }

        [DataSourceProperty]
        public string SpinLabel
        {
            get => _spinLabel;
            set { if (value != _spinLabel) { _spinLabel = value; OnPropertyChangedWithValue(value, nameof(SpinLabel)); } }
        }

        [DataSourceProperty]
        public string GroupLabel
        {
            get => _groupLabel;
            set { if (value != _groupLabel) { _groupLabel = value; OnPropertyChangedWithValue(value, nameof(GroupLabel)); } }
        }

        [DataSourceProperty]
        public string ContactsLabel
        {
            get => _contactsLabel;
            set { if (value != _contactsLabel) { _contactsLabel = value; OnPropertyChangedWithValue(value, nameof(ContactsLabel)); } }
        }

        [DataSourceProperty]
        public string BodilessLabel
        {
            get => _bodilessLabel;
            set { if (value != _bodilessLabel) { _bodilessLabel = value; OnPropertyChangedWithValue(value, nameof(BodilessLabel)); } }
        }

        [DataSourceProperty]
        public string UndoLabel
        {
            get => _undoLabel;
            set { if (value != _undoLabel) { _undoLabel = value; OnPropertyChangedWithValue(value, nameof(UndoLabel)); } }
        }

        [DataSourceProperty]
        public string PickLabel
        {
            get => _pickLabel;
            set { if (value != _pickLabel) { _pickLabel = value; OnPropertyChangedWithValue(value, nameof(PickLabel)); } }
        }
    }
}
