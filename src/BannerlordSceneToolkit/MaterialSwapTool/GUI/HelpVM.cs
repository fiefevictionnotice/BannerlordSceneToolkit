using System;
using System.Collections.Generic;
using System.Text;
using BannerlordSceneToolkit;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;

namespace MaterialSwapTool.GUI
{
    // F2 - Help (F1 is taken by the editor itself). Three tabs:
    //   Keyboard      - a drawn keyboard; each key is colored by who uses it on the chosen
    //                   modifier row (toolkit / editor / both / free). Click a key for details.
    //   Shortcut list - every toolkit shortcut from Keybinds, with rebinding and reset.
    //   Help          - buttons to the documentation panels and the web pages.
    // The key-color properties (KC_<key>, LC_<row>) are generated: see HelpVM.Keys.g.cs.
    public partial class HelpVM : ViewModel
    {
        private const string ColToolkit = "#4fb96aFF", ColNative = "#3b78c9FF", ColBoth = "#c9484eFF",
                             ColFree = "#55585cFF", ColSelected = "#e0b040FF", ColFixed = "#7a7d82FF",
                             ColTabOn = "#4fb96aFF", ColTabOff = "#55585cFF", ColCapture = "#e0b040FF";

        private readonly Action _closeAction;
        private readonly Action _beginDragAction;
        private int _tab;
        private bool _ctrl, _shift, _alt;
        private string _selectedKey = "";
        private string _statusText = "", _detailText = "";
        private string _capturingId;
        private MBBindingList<HelpBindRowVM> _bindings = new MBBindingList<HelpBindRowVM>();

        public HelpVM(Action closeAction, Action beginDragAction)
        {
            _closeAction = closeAction;
            _beginDragAction = beginDragAction;
            RebuildList();
            _detailText = "Click a key to see what it does on this modifier row.";
            _statusText = "Editor keys are from the official shortcut list and cannot be changed. Toolkit keys can: Shortcut list tab.";
        }

        public string CapturingId => _capturingId;

        // ------------------------------------------------------------- tabs

        [DataSourceProperty] public bool IsKeyboardTab => _tab == 0;
        [DataSourceProperty] public bool IsListTab => _tab == 1;
        [DataSourceProperty] public bool IsHelpTab => _tab == 2;
        [DataSourceProperty] public string TabKeyboardColor => _tab == 0 ? ColTabOn : ColTabOff;
        [DataSourceProperty] public string TabListColor => _tab == 1 ? ColTabOn : ColTabOff;
        [DataSourceProperty] public string TabHelpColor => _tab == 2 ? ColTabOn : ColTabOff;

        public void ExecuteTab(string which)
        {
            CancelCapture();
            int.TryParse(which, out _tab);
            OnPropertyChanged(nameof(IsKeyboardTab)); OnPropertyChanged(nameof(IsListTab)); OnPropertyChanged(nameof(IsHelpTab));
            OnPropertyChanged(nameof(TabKeyboardColor)); OnPropertyChanged(nameof(TabListColor)); OnPropertyChanged(nameof(TabHelpColor));
            if (_tab == 0) RefreshKeys();
        }

        [DataSourceProperty]
        public string HelpIntroText =>
            (Keybinds.Get("help.open")?.Combo ?? "F2") + " opens this screen from anywhere in the editor (F1 is the editor's own key and opens the modding docs). The first three buttons open panels inside the editor; " +
            "the others open a page in your web browser.";

        [DataSourceProperty]
        public string StatusText
        {
            get => _statusText;
            set { if (value != _statusText) { _statusText = value; OnPropertyChangedWithValue(value, nameof(StatusText)); } }
        }

        [DataSourceProperty]
        public string DetailText
        {
            get => _detailText;
            set { if (value != _detailText) { _detailText = value; OnPropertyChangedWithValue(value, nameof(DetailText)); } }
        }

        [DataSourceProperty]
        public MBBindingList<HelpBindRowVM> Bindings
        {
            get => _bindings;
            set { if (value != _bindings) { _bindings = value; OnPropertyChangedWithValue(value, nameof(Bindings)); } }
        }

        // ------------------------------------------------------------- keyboard

        public void ExecuteLayer(string which)
        {
            _ctrl = which.IndexOf('C') >= 0; _shift = which.IndexOf('S') >= 0; _alt = which.IndexOf('A') >= 0;
            RefreshKeys();
            RefreshDetail();
        }

        public void ExecuteKey(string name)
        {
            _selectedKey = name ?? "";
            RefreshKeys();
            RefreshDetail();
        }

        private string LayerColor(string which)
        {
            bool c = which.IndexOf('C') >= 0, s = which.IndexOf('S') >= 0, a = which.IndexOf('A') >= 0;
            return (c == _ctrl && s == _shift && a == _alt) ? ColTabOn : ColTabOff;
        }

        private string KeyColor(string name)
        {
            if (name == _selectedKey) return ColSelected;
            if (!Enum.TryParse(name, out InputKey key)) return ColFree;
            var tk = new List<Keybind>(); var nat = new List<NativeKey>();
            Keybinds.FindUsers(key, _ctrl, _shift, _alt, null, tk, nat);
            if (tk.Count > 0 && nat.Count > 0) return ColBoth;
            if (tk.Count > 0) return ColToolkit;
            if (nat.Count > 0) return ColNative;
            return ColFree;
        }

        private void RefreshKeys()
        {
            foreach (var n in KeyNames) OnPropertyChanged("KC_" + n);
            foreach (var n in LayerNames) OnPropertyChanged("LC_" + n);
        }

        private void RefreshDetail()
        {
            if (string.IsNullOrEmpty(_selectedKey) || !Enum.TryParse(_selectedKey, out InputKey key))
            {
                DetailText = "Click a key to see what it does on this modifier row.";
                return;
            }
            var sb = new StringBuilder();
            var tk = new List<Keybind>(); var nat = new List<NativeKey>();
            Keybinds.FindUsers(key, _ctrl, _shift, _alt, null, tk, nat);
            sb.Append(Keybinds.ComboText(key, _ctrl, _shift, _alt)).Append(":  ");
            if (tk.Count == 0 && nat.Count == 0) sb.Append("free.");
            foreach (var b in tk) sb.Append("\nToolkit (").Append(b.Tool).Append("): ").Append(b.Title).Append(" - ").Append(b.Description);
            foreach (var n in nat) sb.Append("\nEditor: ").Append(n.Text);
            if (tk.Count > 0 && nat.Count > 0) sb.Append("\nBoth fire on this combination. Rebind the toolkit one in the Shortcut list tab.");

            // The same key with other modifiers, so one click shows everything on that key.
            var others = new List<string>();
            foreach (var b in Keybinds.All)
                if (b.Key == key && !(b.Ctrl == _ctrl && b.Shift == _shift && b.Alt == _alt)) others.Add(b.Combo + " = " + b.Title);
            foreach (var n in Keybinds.Native)
                if (n.Key == key && !(n.Ctrl == _ctrl && n.Shift == _shift && n.Alt == _alt))
                    others.Add(Keybinds.ComboText(n.Key, n.Ctrl, n.Shift, n.Alt) + " = editor: " + n.Text);
            if (others.Count > 0) sb.Append("\nOn other rows:  ").Append(string.Join(";  ", others));
            DetailText = sb.ToString();
        }

        // ------------------------------------------------------------- editor keys in the list

        private static bool _showNative;

        [DataSourceProperty] public string ShowNativeText => _showNative ? "Editor keys: shown" : "Editor keys: hidden";
        [DataSourceProperty] public string ShowNativeColor => _showNative ? ColNative : ColTabOff;

        public void ExecuteToggleNative()
        {
            CancelCapture();
            _showNative = !_showNative;
            RebuildList();
            OnPropertyChanged(nameof(ShowNativeText)); OnPropertyChanged(nameof(ShowNativeColor));
            StatusText = _showNative ? "Editor keys are listed below the toolkit ones. They belong to the editor and cannot be changed here."
                                     : "Editor keys hidden from the list.";
        }

        private void RebuildList()
        {
            _bindings.Clear();
            foreach (var b in Keybinds.All) _bindings.Add(new HelpBindRowVM(this, b));
            if (!_showNative) return;
            foreach (var n in Keybinds.Native)
                _bindings.Add(new HelpBindRowVM(this, new Keybind
                {
                    Id = "native:" + _bindings.Count, Tool = "Editor", Title = n.Text, Description = "Built into the editor. Cannot be changed here.",
                    Key = n.Key, Ctrl = n.Ctrl, Shift = n.Shift, Alt = n.Alt, DefKey = n.Key, DefCtrl = n.Ctrl, DefShift = n.Shift, DefAlt = n.Alt, Fixed = true,
                }));
        }

        // ------------------------------------------------------------- rebinding

        public void BeginCapture(Keybind b)
        {
            if (b.Fixed) { StatusText = "'" + b.Title + "' is fixed and cannot be changed here. " + b.Description; return; }
            CancelCapture();
            _capturingId = b.Id;
            Keybinds.Capturing = true;
            foreach (var r in _bindings) r.Refresh();
            StatusText = "Press the new key combination for '" + b.Title + "' (now " + b.Combo + "). Esc cancels.";
        }

        public void CancelCapture()
        {
            if (_capturingId == null) return;
            _capturingId = null;
            Keybinds.Capturing = false;
            foreach (var r in _bindings) r.Refresh();
        }

        // Called by the layer with the key that was pressed while capturing.
        public void Captured(InputKey key, bool ctrl, bool shift, bool alt)
        {
            string id = _capturingId;
            if (id == null) return;
            var b = Keybinds.Get(id);
            CancelCapture();
            string problem = Keybinds.Rebind(id, key, ctrl, shift, alt, out string warning);
            foreach (var r in _bindings) r.Refresh();
            RefreshKeys();
            StatusText = problem ?? ("'" + b.Title + "' is now " + b.Combo + "." + (warning != null ? " " + warning : ""));
        }

        public void ResetOne(Keybind b)
        {
            CancelCapture();
            Keybinds.Reset(b.Id);
            foreach (var r in _bindings) r.Refresh();
            RefreshKeys();
            StatusText = "'" + b.Title + "' is back on " + b.Combo + ".";
        }

        public void ExecuteResetAll()
        {
            CancelCapture();
            Keybinds.ResetAll();
            foreach (var r in _bindings) r.Refresh();
            RefreshKeys(); RefreshDetail();
            StatusText = "All toolkit shortcuts are back on their default keys.";
        }

        // ------------------------------------------------------------- links

        public void ExecuteOpenDocs() { DocumentationLayer.Open(); }
        public void ExecuteOpenTechDocs() { TechnicalDocsLayer.Open(); }
        public void ExecuteOpenSwitches() { ShortcutSettingsLayer.Open(); }
        public void ExecuteOpenGithub() { OpenUrl("https://github.com/fiefevictionnotice/BannerlordSceneToolkit"); }
        public void ExecuteOpenGuides() { OpenUrl("https://github.com/fiefevictionnotice/BannerlordSceneToolkit/tree/HEAD/guides"); }
        public void ExecuteOpenNativeKeys() { OpenUrl("https://moddocs.bannerlord.com/editor/scene-editor/editor_shortcuts/"); }
        public void ExecuteOpenModDocs() { OpenUrl("https://moddocs.bannerlord.com/"); }
        public void ExecuteOpenWiki() { OpenUrl("https://docs.bannerlordmodding.lt/"); }

        private void OpenUrl(string url)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                StatusText = "Opened in your browser: " + url;
            }
            catch (Exception ex) { StatusText = "Could not open " + url + ": " + ex.Message; }
        }

        public void ExecuteClose() { CancelCapture(); _closeAction?.Invoke(); }
        public void ExecuteDragStart() => _beginDragAction?.Invoke();

        public override void OnFinalize()
        {
            CancelCapture();
            base.OnFinalize();
        }

        internal static string CaptureColor => ColCapture;
        internal static string FixedColor => ColFixed;
        internal static string ChangedColor => "#3ba1c9FF";
        internal static string DefaultColor => ColToolkit;
    }

    public class HelpBindRowVM : ViewModel
    {
        private readonly HelpVM _owner;
        private readonly Keybind _bind;

        public HelpBindRowVM(HelpVM owner, Keybind bind) { _owner = owner; _bind = bind; }

        [DataSourceProperty] public string Tool => _bind.Tool;
        [DataSourceProperty] public string Title => _bind.Title;
        [DataSourceProperty] public string Description => _bind.Description;

        [DataSourceProperty]
        public string ComboText => _owner.CapturingId == _bind.Id ? "press a key..." : _bind.Combo;

        [DataSourceProperty]
        public string ComboColor =>
            _owner.CapturingId == _bind.Id ? HelpVM.CaptureColor
            : _bind.Fixed ? HelpVM.FixedColor
            : _bind.IsDefault ? HelpVM.DefaultColor : HelpVM.ChangedColor;

        [DataSourceProperty] public bool CanReset => !_bind.Fixed && !_bind.IsDefault;

        public void ExecuteRebind() => _owner.BeginCapture(_bind);
        public void ExecuteReset() => _owner.ResetOne(_bind);

        public void Refresh()
        {
            OnPropertyChanged(nameof(ComboText));
            OnPropertyChanged(nameof(ComboColor));
            OnPropertyChanged(nameof(CanReset));
        }
    }
}
