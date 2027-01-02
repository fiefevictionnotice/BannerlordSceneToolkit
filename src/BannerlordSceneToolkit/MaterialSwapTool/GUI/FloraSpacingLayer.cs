using System;
using BannerlordSceneToolkit;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;

namespace MaterialSwapTool.GUI
{
    // Too-close flora panel (Ctrl+Shift+F). Same layer pattern as ShortcutSettingsLayer.
    public static class FloraSpacingLayer
    {
        private static GauntletLayer _layer;
        private static FloraSpacingVM _dataSource;
        private static Widget _rootWidget;
        private static readonly PanelDrag Drag = new PanelDrag("FloraSpacingPanel", 0f, 0f);

        public static bool IsOpen => _layer != null;

        // True while the Search box has the keyboard, so typing does not also drive the editor.
        // The engine call throws on a layer that a scene switch already tore down.
        public static bool IsFocusedOnInput
        {
            get
            {
                if (_layer == null) return false;
                try { return _layer.IsFocusedOnInput(); }
                catch (Exception ex)
                {
                    Log.Warn("FloraSpacingLayer.IsFocusedOnInput threw (stale layer after a scene switch?): " + ex.Message);
                    _layer = null; _dataSource = null; _rootWidget = null;
                    return false;
                }
            }
        }

        public static void Toggle() { if (IsOpen) Close(); else Open(); }

        public static void Open()
        {
            if (IsOpen) Close();
            var screen = ScreenManager.TopScreen;
            if (screen == null) { Log.Error("FloraSpacingLayer.Open: ScreenManager.TopScreen is null."); return; }
            try
            {
                _dataSource = new FloraSpacingVM(Close, Drag.BeginDrag);
                _layer = new GauntletLayer("FloraSpacingPanel", 4018) { IsFocusLayer = true };
                BannerlordSceneToolkit.ToolkitCursor.ApplyInputRestrictions(_layer);
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                var movieIdentifier = _layer.LoadMovie("FloraSpacingPanel", _dataSource);
                _rootWidget = movieIdentifier.Movie.RootWidget;
                Drag.ApplyInitialPosition(_rootWidget);
                screen.AddLayer(_layer);
                ScreenManager.TrySetFocus(_layer);
                MaterialSwapTool.GUI.PanelScale.Apply(_layer, "FloraSpacingPanel");
                Log.Info("FloraSpacingLayer opened.");
            }
            catch (Exception ex)
            {
                Log.Error("FloraSpacingLayer.Open failed: " + ex);
                Close();
            }
        }

        public static void Close()
        {
            if (!IsOpen) return;
            try
            {
                _layer.InputRestrictions.ResetInputRestrictions();
                ScreenManager.TopScreen?.RemoveLayer(_layer);
            }
            catch (Exception ex) { Log.Warn("FloraSpacingLayer teardown issue: " + ex.Message); }
            _layer = null; _dataSource = null; _rootWidget = null;
        }

        public static void Tick(float dt)
        {
            if (!IsOpen) return;
            try { TickInner(dt); }
            catch (Exception ex)
            {
                Log.Warn("FloraSpacingLayer tick threw (stale layer after a scene switch?): " + ex.Message);
                    _layer = null; _dataSource = null; _rootWidget = null;
            }
        }

        private static void TickInner(float dt)
        {
            Drag.Tick(_rootWidget);
            _dataSource?.Tick();
            MaterialSwapTool.GUI.PanelScale.HandleHotkeys(_layer, "FloraSpacingPanel");

            if (_rootWidget != null && Input.IsKeyPressed(InputKey.LeftMouseButton))
                BannerlordSceneToolkit.PanelFocus.DropFocusOnOutsideClick(_rootWidget);

            bool exit = _layer.Input.IsHotKeyReleased("Exit") || _layer.Input.IsKeyReleased(InputKey.Escape);
            if (exit && BannerlordSceneToolkit.EscGuard.Active) exit = false;
            if (exit) Close();
        }
    }
}
