using System;
using MaterialSwapTool.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace MaterialSwapTool.GUI
{
    // Separate window from the main panel, not a replacement for it - opens beside it (anchored
    // right vs. the main panel's centered position) and can be closed independently. Same
    // hosting/drag pattern as MaterialSwapLayer, just a second, smaller instance of it.
    public static class PresetBrowserLayer
    {
        private static GauntletLayer _layer;
        private static PresetBrowserVM _dataSource;
        private static Widget _rootWidget;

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

        // Both panels' roots use HorizontalAlignment="Center" as their base position, so this
        // offset is measured from the same shared screen-center reference the main panel uses -
        // not from the screen edge, which is what put the browser miles away on wide monitors.
        // Main panel half-width (380, matching MaterialSwapPanel.xml's SuggestedWidth="760") +
        // a gap + this panel's own half-width (390, matching PresetBrowserPanel.xml's
        // SuggestedWidth="780"). The gap here (120) is deliberately generous: an earlier value
        // (20) was analytically correct but produced a visible ~52px OVERLAP in practice,
        // meaning something about how PositionXOffset actually maps to on-screen pixels isn't
        // fully understood yet (possibly a UI scale factor). Over-correcting rather than
        // fine-tuning blind - if this still overlaps or leaves a huge gap, that's useful data
        // for figuring out the actual relationship.
        private const float InitialXOffset = 380f + 120f + 390f;

        // Matches MaterialSwapLayer.InitialYOffset so both panels move down together. Only used
        // the first time this panel is ever opened - PanelDrag restores the last dragged position
        // after that.
        private const float InitialYOffset = 100f;
        private static readonly PanelDrag Drag = new PanelDrag("PresetBrowserPanel", InitialXOffset, InitialYOffset);

        public static void Open(Action<string, PresetLoadMode, bool> onChosen)
        {
            if (IsOpen) { Close(); }

            var screen = ScreenManager.TopScreen;
            if (screen == null)
            {
                Log.Error("PresetBrowserLayer.Open: ScreenManager.TopScreen is null.");
                return;
            }

            try
            {
                _dataSource = new PresetBrowserVM(Close, Drag.BeginDrag, onChosen);
                _layer = new GauntletLayer("PresetBrowserPanel", 4001) { IsFocusLayer = true };
                BannerlordSceneToolkit.ToolkitCursor.ApplyInputRestrictions(_layer);
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                var movieIdentifier = _layer.LoadMovie("PresetBrowserPanel", _dataSource);
                _rootWidget = movieIdentifier.Movie.RootWidget;
                Drag.ApplyInitialPosition(_rootWidget);
                screen.AddLayer(_layer);
                ScreenManager.TrySetFocus(_layer);
                MaterialSwapTool.GUI.PanelScale.Apply(_layer, "PresetBrowserPanel");
                Log.Info("PresetBrowserLayer opened.");
            }
            catch (Exception ex)
            {
                Log.Error("PresetBrowserLayer.Open failed: " + ex);
                Close();
            }
        }

        public static void Close()
        {
            // Opened FROM this panel, makes no sense without it.
            CulturePresetGeneratorLayer.Close();
            PresetHistoryLayer.Close();

            if (!IsOpen) return;
            try
            {
                _layer.InputRestrictions.ResetInputRestrictions();
                ScreenManager.TopScreen?.RemoveLayer(_layer);
            }
            catch (Exception ex)
            {
                Log.Warn("PresetBrowserLayer teardown issue: " + ex.Message);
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
            MaterialSwapTool.GUI.PanelScale.HandleHotkeys(_layer, "PresetBrowserPanel");

            // Ctrl/Shift+Backspace clears the focused text field (see TextFieldShortcuts).
            BannerlordSceneToolkit.TextFieldShortcuts.Tick(_rootWidget);

            // See the matching comment in MaterialSwapLayer.Tick - a click outside this panel's
            // bounds never reaches our widget tree, so a focused search/filter textbox never
            // naturally loses focus and keeps eating keystrokes. Force it explicitly.
            if (_rootWidget != null && Input.IsKeyPressed(InputKey.LeftMouseButton))
            {
                BannerlordSceneToolkit.PanelFocus.DropFocusOnOutsideClick(_rootWidget);
            }

            bool exit = _layer.Input.IsHotKeyReleased("Exit") || _layer.Input.IsKeyReleased(InputKey.Escape);
            if (exit && BannerlordSceneToolkit.EscGuard.Active) exit = false;   // Esc was used by a tool (Pick 2 Points)
            if (exit) Close();
        }
    }
}
