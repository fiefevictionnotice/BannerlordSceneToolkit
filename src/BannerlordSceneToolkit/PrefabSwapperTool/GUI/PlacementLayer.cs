using System;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;

namespace PrefabSwapperTool.GUI
{
    // F4 Placement panel (line alignment + drop / settle / pile). Same layer pattern as
    // PrefabSwapperLayer, including its two guards against a scene switch tearing the screen
    // down underneath a static layer reference.
    public static class PlacementLayer
    {
        private static GauntletLayer _layer;
        private static PlacementVM _dataSource;
        private static Widget _rootWidget;

        private static readonly PanelDrag Drag = new PanelDrag("PlacementPanel", 0f, 100f);

        public static bool IsOpen => _layer != null;
        public static bool IsMouseOverPanel => _layer != null && BannerlordSceneToolkit.PanelFocus.IsMouseOver(_rootWidget);

        public static bool IsFocusedOnInput
        {
            get
            {
                if (_layer == null) return false;
                try { return _layer.IsFocusedOnInput(); }
                catch (Exception ex)
                {
                    Log.Warn("PlacementLayer.IsFocusedOnInput threw (stale layer after a scene switch?): " + ex.Message);
                    _layer = null;
                    return false;
                }
            }
        }

        public static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public static void Open()
        {
            if (IsOpen) return;

            var screen = ScreenManager.TopScreen;
            if (screen == null)
            {
                Log.Error("PlacementLayer.Open: ScreenManager.TopScreen is null.");
                return;
            }

            try
            {
                _dataSource = new PlacementVM(Close, Drag.BeginDrag);
                _layer = new GauntletLayer("PlacementPanel", 4013) { IsFocusLayer = true };
                BannerlordSceneToolkit.ToolkitCursor.ApplyInputRestrictions(_layer);
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                var movieIdentifier = _layer.LoadMovie("PlacementPanel", _dataSource);
                _rootWidget = movieIdentifier.Movie.RootWidget;
                Drag.ApplyInitialPosition(_rootWidget);
                screen.AddLayer(_layer);
                ScreenManager.TrySetFocus(_layer);
                MaterialSwapTool.GUI.PanelScale.Apply(_layer, "PlacementPanel");
                Core.EntitySelector.RefreshManualSelectionCache();
                Log.Info("PlacementLayer opened.");
            }
            catch (Exception ex)
            {
                Log.Error("PlacementLayer.Open failed: " + ex);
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
            catch (Exception ex)
            {
                Log.Warn("PlacementLayer teardown issue: " + ex.Message);
            }
            _layer = null;
            _dataSource = null;
            _rootWidget = null;
        }

        public static void Tick(float dt)
        {
            if (!IsOpen) return;
            try { TickInner(dt); }
            catch (Exception ex)
            {
                Log.Warn("PlacementLayer.Tick threw (stale layer after a scene switch?): " + ex.Message);
                _layer = null;
                _dataSource = null;
                _rootWidget = null;
            }
        }

        private static void TickInner(float dt)
        {
            Drag.Tick(_rootWidget);
            MaterialSwapTool.GUI.PanelScale.HandleHotkeys(_layer, "PlacementPanel");
            BannerlordSceneToolkit.TextFieldShortcuts.Tick(_rootWidget);
            _dataSource?.RefreshLive();

            if (Input.IsKeyPressed(InputKey.LeftMouseButton))
            {
                Core.EntitySelector.RefreshManualSelectionCache();
                if (_rootWidget != null) BannerlordSceneToolkit.PanelFocus.DropFocusOnOutsideClick(_rootWidget);
            }

            bool exit = _layer.Input.IsHotKeyReleased("Exit") || _layer.Input.IsKeyReleased(InputKey.Escape);
            if (exit && BannerlordSceneToolkit.EscGuard.Active) exit = false;   // Esc was used by a tool (Pick 2 Points)
            if (exit) Close();
        }
    }
}
