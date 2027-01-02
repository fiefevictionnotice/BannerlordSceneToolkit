using System;
using PrefabCreatorTool.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;

namespace PrefabCreatorTool.GUI
{
    public static class PileGeneratorLayer
    {
        private static GauntletLayer _layer;
        private static PileGeneratorVM _dataSource;
        private static Widget _rootWidget;

        private const float InitialXOffset = -(380f + 60f);
        private const float InitialYOffset = 100f;
        private static readonly PanelDrag Drag = new PanelDrag("PileGeneratorPanel", InitialXOffset, InitialYOffset);

        public static bool IsOpen => _layer != null;
        public static PileGeneratorVM DataSource => _dataSource;   // test hook only
        public static bool IsMouseOverPanel => _layer != null && BannerlordSceneToolkit.PanelFocus.IsMouseOver(_rootWidget);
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
                Log.Error("PileGeneratorLayer.Open: ScreenManager.TopScreen is null.");
                return;
            }

            try
            {
                _dataSource = new PileGeneratorVM(Close, Drag.BeginDrag);
                _layer = new GauntletLayer("PileGeneratorPanel", 4022) { IsFocusLayer = true };
                BannerlordSceneToolkit.ToolkitCursor.ApplyInputRestrictions(_layer);
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                var movieIdentifier = _layer.LoadMovie("PileGeneratorPanel", _dataSource);
                _rootWidget = movieIdentifier.Movie.RootWidget;
                _entriesBox = null; _panel = null; _sizedFor = -1; _sizedHeight = -1f; _sizedWidth = MainWidth;
                Drag.ApplyInitialPosition(_rootWidget);
                screen.AddLayer(_layer);
                ScreenManager.TrySetFocus(_layer);
                MaterialSwapTool.GUI.PanelScale.Apply(_layer, "PileGeneratorPanel");
                // The selection the buttons act on is a snapshot. It used to be refreshed only by
                // the F5 panel, so with F5 closed this panel worked on a stale selection (found
                // 2026-12-29, after the move to F3).
                Core.EntitySelector.RefreshManualSelectionCache();
                Log.Info("PileGeneratorLayer opened.");
            }
            catch (Exception ex)
            {
                Log.Error("PileGeneratorLayer.Open failed: " + ex);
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
                Log.Warn("PileGeneratorLayer teardown issue: " + ex.Message);
            }
            _layer = null;
            _dataSource?.RememberRows(); _dataSource = null;
            _rootWidget = null;
            _entriesBox = null; _panel = null; _sizedFor = -1; _sizedHeight = -1f; _sizedWidth = MainWidth;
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
                _dataSource?.RememberRows(); _dataSource = null;
                _rootWidget = null;
            _entriesBox = null; _panel = null; _sizedFor = -1; _sizedHeight = -1f; _sizedWidth = MainWidth;
            }
        }

        // The row list is as tall as its rows, between one and six of them; past six it
        // scrolls. One row is two lines: 28 + 1 + 24, and 4 below.
        private const float EntryRowHeight = 57f;
        private static Widget _entriesBox;
        private static int _sizedFor = -1;

        private static Widget _panel;
        private static float _sizedHeight = -1f;
        private static float _sizedWidth = MainWidth;
        private const float MainWidth = 700f, LookFlyoutWidth = 578f, LookFlyoutHeight = 32f + 36f + 70f + 36f + 22f + 164f + 24f + 190f + 34f + 36f + 66f + 6f;

        // A root that covers its children did not shrink (measured: the frame ran to the
        // bottom of the screen), so the height is worked out here from what is showing. The
        // numbers are the row heights and bottom margins in PileGeneratorPanel.xml.
        private static void SizeEntryList()
        {
            if (_rootWidget == null || _dataSource == null) return;
            int rows = Math.Max(0, Math.Min(6, _dataSource.EntryCount));
            if (_entriesBox == null) _entriesBox = _rootWidget.FindChild("PileEntriesBox", true);
            if (_panel == null) _panel = _rootWidget.Id == "PanelRoot" ? _rootWidget : _rootWidget.FindChild("PanelRoot", true);
            if (_entriesBox == null || _panel == null) return;

            float list = rows * EntryRowHeight;
            if (rows != _sizedFor) { _entriesBox.SuggestedHeight = list; _sizedFor = rows; }

            float h = 32f                    // top and bottom margin
                    + 36f                    // title
                    + list + 4f              // row list
                    + 36f + 34f + 38f + 38f  // Add Entry, mode, radius / scale, sink / anchor
                    + 40f + 36f + 58f        // Generate row, select / look row, status
                    + 4f * 30f               // four section headers
                    + 30f + 6f;              // Close, slack
            if (_dataSource.ShowPresets) h += 38f + 286f;   // category / search row, list
            if (_dataSource.ShowBrush) h += 78f;
            if (_dataSource.ShowExtras) h += 34f + 40f + 34f;
            if (_dataSource.ShowRecipes) h += 38f + 36f + 38f + 20f + 246f;
            // The Pile Look fly-out stands beside the main column: the panel grows sideways
            // by its width and is at least as tall as the fly-out.
            bool look = _dataSource.ShowLook;
            if (look) h = Math.Max(h, LookFlyoutHeight);
            float w = look ? MainWidth + LookFlyoutWidth : MainWidth;
            if (Math.Abs(w - _sizedWidth) > 0.5f)
            {
                try
                {
                    if (_sizedWidth > 0f && _panel.Size.X > 1f)
                        _rootWidget.PositionXOffset += (w - _sizedWidth) * (_panel.Size.X / _sizedWidth) * 0.5f;
                }
                catch { }
                _panel.SuggestedWidth = w;
                _sizedWidth = w;
            }
            if (Math.Abs(h - _sizedHeight) > 0.5f)
            {
                // The panel is centred on its position, so a change of height would move the
                // title bar. Shift it by half the change (in screen pixels) and the top edge,
                // where the user's eye and mouse are, stays where it was.
                try
                {
                    if (_sizedHeight > 0f && _panel.Size.Y > 1f)
                        _rootWidget.PositionYOffset += (h - _sizedHeight) * (_panel.Size.Y / _sizedHeight) * 0.5f;
                }
                catch { }
                _panel.SuggestedHeight = h;
                _sizedHeight = h;
            }
        }

        private static void TickInner(float dt)
        {
            if (!IsOpen) return;

            Drag.Tick(_rootWidget);
            MaterialSwapTool.GUI.PanelScale.HandleHotkeys(_layer, "PileGeneratorPanel");
            _dataSource?.RefreshBrushLive();
            _dataSource?.RefreshLookLive();
            SizeEntryList();

            // Ctrl/Shift+Backspace clears the focused text field (see TextFieldShortcuts).
            BannerlordSceneToolkit.TextFieldShortcuts.Tick(_rootWidget);

            // Snapshot of the selection, taken as a click begins and before a button handles it.
            if (Input.IsKeyPressed(InputKey.LeftMouseButton))
                Core.EntitySelector.RefreshManualSelectionCache();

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
