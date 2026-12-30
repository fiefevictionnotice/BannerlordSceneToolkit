using System;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;

namespace MaterialSwapTool.GUI
{
    // Opens to the LEFT of the main panel (negative X offset), mirroring how PresetBrowserLayer
    // opens to the right - same shared screen-center reference, same math, opposite sign.
    public static class DocumentationLayer
    {
        private static GauntletLayer _layer;
        private static DocumentationVM _dataSource;
        private static Widget _rootWidget;

        // Main panel half-width (380) + a gap + this panel's own half-width (341, matching
        // DocumentationPanel.xml's SuggestedWidth="682"), negated to land on the left side. Only
        // used the first time this panel is ever opened - PanelDrag restores the last dragged
        // position after that.
        private const float InitialXOffset = -(380f + 60f + 341f);

        // Matches MaterialSwapLayer.InitialYOffset so both panels move down together.
        private const float InitialYOffset = 100f;
        private static readonly PanelDrag Drag = new PanelDrag("DocumentationPanel", InitialXOffset, InitialYOffset);

        public static bool IsOpen => _layer != null;
        // CONFIRMED CRASH CAUSE (2026-08-19, full dump analysis): the engine's own
        // GauntletLayer.IsFocusedOnInput() throws a NullReferenceException if the layer's
        // underlying native movie/screen was torn down without our code being told - a scene
        // switch tears down the whole screen/layer stack, but nothing clears this static _layer
        // field, so the very next tick's Prefix check calls into a dead layer and crashes the
        // whole game. "Crashes every time you change from one loaded scene to another." Treating
        // that as "not focused" (and self-healing by clearing _layer, same as a real Close())
        // instead of letting it crash is the correct, safe fallback.
        public static bool IsFocusedOnInput
        {
            get
            {
                if (_layer == null) return false;
                try { return _layer.IsFocusedOnInput(); }
                catch (Exception ex)
                {
                    Log.Warn("IsFocusedOnInput threw (stale layer after a scene switch?): " + ex.Message);
                    _layer = null;
                    return false;
                }
            }
        }

        public static void Open()
        {
            if (IsOpen) return;

            var screen = ScreenManager.TopScreen;
            if (screen == null)
            {
                Log.Error("DocumentationLayer.Open: ScreenManager.TopScreen is null.");
                return;
            }

            try
            {
                _dataSource = new DocumentationVM(Close, Drag.BeginDrag);
                _layer = new GauntletLayer("DocumentationPanel", 4002) { IsFocusLayer = true };
                BannerlordSceneToolkit.ToolkitCursor.ApplyInputRestrictions(_layer);
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                var movieIdentifier = _layer.LoadMovie("DocumentationPanel", _dataSource);
                _rootWidget = movieIdentifier.Movie.RootWidget;
                Drag.ApplyInitialPosition(_rootWidget);
                screen.AddLayer(_layer);
                ScreenManager.TrySetFocus(_layer);
                MaterialSwapTool.GUI.PanelScale.Apply(_layer, "DocumentationPanel");
                Log.Info("DocumentationLayer opened.");
            }
            catch (Exception ex)
            {
                Log.Error("DocumentationLayer.Open failed: " + ex);
                Close();
            }
        }

        public static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        // Opens the window (if it is not open) with the named pages moved to the top of the
        // list, the first one unfolded. Pages are matched by the start of their title.
        public static void ShowTopics(params string[] titleStarts)
        {
            if (!IsOpen) Open();
            try { _dataSource?.BringToTop(titleStarts); }
            catch (Exception ex) { Log.Warn("DocumentationLayer.ShowTopics: " + ex.Message); }
        }

        public static void Close()
        {
            if (!IsOpen) return;
            try
            {
                _layer.InputRestrictions.ResetInputRestrictions();
                ScreenManager.TopScreen?.RemoveLayer(_layer);
            }
            catch (Exception ex)
            {
                Log.Warn("DocumentationLayer teardown issue: " + ex.Message);
            }
            _layer = null;
            _dataSource = null;
            _rootWidget = null;
        }

        // GUARDED. A scene switch tears down the whole screen/layer stack while this class's
        // static _layer still points at it, so the next tick calls into a dead layer -
        // _layer.Input throws and takes the editor down with it. IsFocusedOnInput has always
        // self-healed from exactly this; Tick never did, and a crash during a scene load is
        // the symptom. Treat a throw as "this layer is gone" and clear it, same as a Close().
        public static void Tick(float dt)
        {
            if (!IsOpen) return;
            try { TickInner(dt); }
            catch (Exception ex)
            {
                Log.Warn("Tick threw (stale layer after a scene switch?): " + ex.Message);
                _layer = null;
                _dataSource = null;
                _rootWidget = null;
            }
        }

        private static void TickInner(float dt)
        {
            if (!IsOpen) return;

            Drag.Tick(_rootWidget);
            MaterialSwapTool.GUI.PanelScale.HandleHotkeys(_layer, "DocumentationPanel");

            // Ctrl/Shift+Backspace clears the focused text field (see TextFieldShortcuts).
            BannerlordSceneToolkit.TextFieldShortcuts.Tick(_rootWidget);

            bool exit = _layer.Input.IsHotKeyReleased("Exit") || _layer.Input.IsKeyReleased(InputKey.Escape);
            if (exit && BannerlordSceneToolkit.EscGuard.Active) exit = false;   // Esc was used by a tool (Pick 2 Points)
            if (exit) Close();
        }
    }
}
