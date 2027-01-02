using System;
using BannerlordSceneToolkit;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;

namespace MaterialSwapTool.GUI
{
    // Wind Sway panel (Ctrl+Shift+W). Same layer pattern as ShortcutSettingsLayer.
    public static class WindSwayLayer
    {
        private static GauntletLayer _layer;
        private static WindSwayVM _dataSource;
        private static Widget _rootWidget;
        private static readonly PanelDrag Drag = new PanelDrag("WindSwayPanel", 0f, 0f);

        public static bool IsOpen => _layer != null;

        public static void Toggle() { if (IsOpen) Close(); else Open(); }

        public static void Open()
        {
            if (IsOpen) Close();
            var screen = ScreenManager.TopScreen;
            if (screen == null) { Log.Error("WindSwayLayer.Open: ScreenManager.TopScreen is null."); return; }
            try
            {
                _dataSource = new WindSwayVM(Close, Drag.BeginDrag);
                _layer = new GauntletLayer("WindSwayPanel", 4015) { IsFocusLayer = true };
                BannerlordSceneToolkit.ToolkitCursor.ApplyInputRestrictions(_layer);
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                var movieIdentifier = _layer.LoadMovie("WindSwayPanel", _dataSource);
                _rootWidget = movieIdentifier.Movie.RootWidget;
                Drag.ApplyInitialPosition(_rootWidget);
                screen.AddLayer(_layer);
                ScreenManager.TrySetFocus(_layer);
                MaterialSwapTool.GUI.PanelScale.Apply(_layer, "WindSwayPanel");
                Log.Info("WindSwayLayer opened.");
            }
            catch (Exception ex)
            {
                Log.Error("WindSwayLayer.Open failed: " + ex);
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
            catch (Exception ex) { Log.Warn("WindSwayLayer teardown issue: " + ex.Message); }
            _layer = null; _dataSource = null; _rootWidget = null;
        }

        public static void Tick(float dt)
        {
            if (!IsOpen) return;
            try { TickInner(dt); }
            catch (Exception ex)
            {
                Log.Warn("WindSwayLayer tick threw (stale layer after a scene switch?): " + ex.Message);
                    _layer = null; _dataSource = null; _rootWidget = null;
            }
        }

        private static void TickInner(float dt)
        {
            Drag.Tick(_rootWidget);
            MaterialSwapTool.GUI.PanelScale.HandleHotkeys(_layer, "WindSwayPanel");

            if (_rootWidget != null && Input.IsKeyPressed(InputKey.LeftMouseButton))
                BannerlordSceneToolkit.PanelFocus.DropFocusOnOutsideClick(_rootWidget);

            bool exit = _layer.Input.IsHotKeyReleased("Exit") || _layer.Input.IsKeyReleased(InputKey.Escape);
            if (exit && BannerlordSceneToolkit.EscGuard.Active) exit = false;
            if (exit) Close();
        }
    }
}
