using System;
using BannerlordSceneToolkit;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;

namespace MaterialSwapTool.GUI
{
    // F1 - Help: keyboard diagram, shortcut list with rebinding, links. Same layer pattern as
    // ShortcutSettingsLayer (guarded Tick, self-healing after a scene switch).
    public static class HelpLayer
    {
        private static GauntletLayer _layer;
        private static HelpVM _dataSource;
        private static Widget _rootWidget;
        private static readonly PanelDrag Drag = new PanelDrag("HelpPanel", 0f, 0f);
        private static InputKey[] _captureKeys;
        // The keyboard picture is dense, so Help opens 10% bigger than the other panels.
        private const float SizeFactor = 1.1f;

        public static bool IsOpen => _layer != null;

        public static void Toggle() { if (IsOpen) Close(); else Open(); }

        public static void Open()
        {
            if (IsOpen) Close();
            var screen = ScreenManager.TopScreen;
            if (screen == null) { Log.Error("HelpLayer.Open: ScreenManager.TopScreen is null."); return; }
            try
            {
                _dataSource = new HelpVM(Close, Drag.BeginDrag);
                _layer = new GauntletLayer("HelpPanel", 4014) { IsFocusLayer = true };
                BannerlordSceneToolkit.ToolkitCursor.ApplyInputRestrictions(_layer);
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                var movieIdentifier = _layer.LoadMovie("HelpPanel", _dataSource);
                _rootWidget = movieIdentifier.Movie.RootWidget;
                Drag.ApplyInitialPosition(_rootWidget);
                screen.AddLayer(_layer);
                ScreenManager.TrySetFocus(_layer);
                MaterialSwapTool.GUI.PanelScale.Apply(_layer, "HelpPanel", SizeFactor);
                Log.Info("HelpLayer opened.");
            }
            catch (Exception ex)
            {
                Log.Error("HelpLayer.Open failed: " + ex);
                Close();
            }
        }

        public static void Close()
        {
            Keybinds.Capturing = false;
            if (!IsOpen) return;
            try
            {
                _dataSource?.CancelCapture();
                _layer.InputRestrictions.ResetInputRestrictions();
                ScreenManager.TopScreen?.RemoveLayer(_layer);
            }
            catch (Exception ex) { Log.Warn("HelpLayer teardown issue: " + ex.Message); }
            _layer = null; _dataSource = null; _rootWidget = null;
        }

        public static void Tick(float dt)
        {
            if (!IsOpen) return;
            try { TickInner(dt); }
            catch (Exception ex)
            {
                Log.Warn("HelpLayer tick threw (stale layer after a scene switch?): " + ex.Message);
                Keybinds.Capturing = false;
                _layer = null; _dataSource = null; _rootWidget = null;
            }
        }

        private static void TickInner(float dt)
        {
            Drag.Tick(_rootWidget);
            MaterialSwapTool.GUI.PanelScale.HandleHotkeys(_layer, "HelpPanel", true, SizeFactor);

            if (_rootWidget != null && Input.IsKeyPressed(InputKey.LeftMouseButton))
                BannerlordSceneToolkit.PanelFocus.DropFocusOnOutsideClick(_rootWidget);

            // Waiting for the new key of a rebind: the next non-modifier key wins, Esc cancels.
            if (_dataSource != null && _dataSource.CapturingId != null)
            {
                if (Input.IsKeyPressed(InputKey.Escape) || Input.IsKeyReleased(InputKey.Escape))
                {
                    _dataSource.CancelCapture();
                    _dataSource.StatusText = "Rebind cancelled.";
                    return;
                }
                foreach (var k in CaptureKeys())
                {
                    if (!Input.IsKeyPressed(k)) continue;
                    _dataSource.Captured(k, Keybinds.CtrlDown, Keybinds.ShiftDown, Keybinds.AltDown);
                    break;
                }
                return;
            }

            bool exit = _layer.Input.IsHotKeyReleased("Exit") || _layer.Input.IsKeyReleased(InputKey.Escape);
            if (exit && BannerlordSceneToolkit.EscGuard.Active) exit = false;
            if (exit) Close();
        }

        // Every key that may be bound: no modifiers, no mouse, no controller, no Escape.
        private static InputKey[] CaptureKeys()
        {
            if (_captureKeys != null) return _captureKeys;
            var list = new System.Collections.Generic.List<InputKey>();
            foreach (InputKey k in Enum.GetValues(typeof(InputKey)))
            {
                string n = k.ToString();
                if (n.Contains("Controller") || n.Contains("Mouse") || n.Contains("Control") || n.Contains("Shift") || n.Contains("Alt")
                    || n == "Escape" || n == "Invalid" || n == "Extended" || n == "CapsLock" || n == "NumLock") continue;
                list.Add(k);
            }
            _captureKeys = list.ToArray();
            return _captureKeys;
        }
    }
}
