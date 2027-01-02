using HarmonyLib;
using PrefabSwapperTool.Backup;
using PrefabSwapperTool.GUI;
using TaleWorlds.InputSystem;
using TaleWorlds.MountAndBlade;

namespace PrefabSwapperTool.Patches
{
    // Own independent Harmony patch on MBEditor.TickSceneEditorPresentation - split out of
    // MaterialSwapTool (which patches the same native method) specifically to isolate the
    // Prefab Swapper/Distribution tool as its own mod for crash A/B diagnosis. Harmony
    // explicitly supports multiple patches on one method via its own patch-chaining, so this
    // poses no contention risk running alongside MaterialSwapTool's own patch.
    [HarmonyPatch(typeof(MBEditor), nameof(MBEditor.TickSceneEditorPresentation))]
    public static class MBEditorTickScenePresentationPatch
    {
        private const InputKey ToggleKey = InputKey.F6;

        // F4 Placement (line alignment, drop / settle / pile). Rides on this tool's patch and
        // toggle rather than getting a fourth Harmony patch of its own.
        //
        //   F4                 panel
        //   Ctrl+F4            set the line from the selection
        //   Shift+F4           align the selection to the line
        //   Ctrl+Shift+F4      align + snap the selection onto the line
        //   Shift+Home         align + snap + resize (fit the piece between the line ends)
        //   Shift+End          settle (fall, then tip until it rests)
        //   Ctrl+End           drop (straight down, rotation untouched)
        //   Ctrl+Shift+End     pile
        //
        // Every combination hangs off F4 or End on purpose: the editor's own single-key actions
        // fire even with modifiers held, so a letter key would also trigger whatever the editor
        // does with that letter.
        private const InputKey PlacementKey = InputKey.F4;

        private static void TickPlacement(float dt)
        {
            try
            {
                bool ctrl = Input.IsKeyDown(InputKey.LeftControl) || Input.IsKeyDown(InputKey.RightControl);
                bool shift = Input.IsKeyDown(InputKey.LeftShift) || Input.IsKeyDown(InputKey.RightShift);
                bool alt = Input.IsKeyDown(InputKey.LeftAlt) || Input.IsKeyDown(InputKey.RightAlt);
                bool typing = PlacementLayer.IsFocusedOnInput || PrefabSwapperLayer.IsFocusedOnInput;

                string message = null;
                // Keys come from the shared list (Core/Keybinds.cs; rebindable on the F1 screen).
                if (BannerlordSceneToolkit.Keybinds.Pressed("panel.placement")) PlacementLayer.Toggle();
                // Set line: with something selected takes the line from it; with nothing
                // selected it starts the two-click pick.
                else if (BannerlordSceneToolkit.Keybinds.Pressed("placement.line")) message = Core.EntitySelector.GetLiveManualSelection().Count > 0 ? Core.PlacementActions.SetLineFromSelection() : Core.PlacementActions.BeginPickLine();
                else if (BannerlordSceneToolkit.Keybinds.Pressed("placement.align")) message = Core.PlacementActions.Align();
                else if (BannerlordSceneToolkit.Keybinds.Pressed("placement.alignsnap")) message = Core.PlacementActions.AlignAndSnap();
                else if (!typing && BannerlordSceneToolkit.Keybinds.Pressed("placement.alignsnapresize")) message = Core.PlacementActions.AlignSnapResize();
                else if (!typing && BannerlordSceneToolkit.Keybinds.Pressed("placement.pile")) message = Core.PlacementActions.Pile();
                else if (!typing && BannerlordSceneToolkit.Keybinds.Pressed("placement.settle")) message = Core.PlacementActions.Settle();
                else if (!typing && BannerlordSceneToolkit.Keybinds.Pressed("placement.drop")) message = Core.PlacementActions.Drop();

                var picked = Core.PlacementActions.TickPick(dt, PlacementLayer.IsMouseOverPanel, typing);
                if (picked != null) { message = picked; Core.PlacementActions.LastPickMessage = picked; }

                if (message != null)
                {
                    Log.Info("[Placement] hotkey -> " + message);
                    try { MBEditor.AddEditorWarning("Scene Toolkit: " + message); } catch { }
                }

                PlacementLayer.Tick(dt);
                Core.PlacementActions.DrawLine();
            }
            catch (System.Exception ex)
            {
                Log.Warn("[Placement] tick failed: " + ex.Message);
            }
        }

        // Skipping the native camera-tick call for one frame while a text field in our own
        // panel is focused - same WASD-vs-typing fix as MaterialSwapTool's own patch.
        public static bool Prefix()
        {
            return !(PlacementLayer.IsFocusedOnInput || PrefabSwapperLayer.IsFocusedOnInput || PrefabHistoryLayer.IsFocusedOnInput || SwapSetBrowserLayer.IsFocusedOnInput || TextureSetBrowserLayer.IsFocusedOnInput);
        }

        public static void Postfix(float dt)
        {
            if (!MBEditor.IsEditModeOn) return;

            if (BannerlordSceneToolkit.Keybinds.Pressed("panel.swapper"))
                PrefabSwapperLayer.Toggle();

            TickPlacement(dt);

            PrefabSwapperLayer.Tick(dt);
            PrefabHistoryLayer.Tick(dt);
            SwapSetBrowserLayer.Tick(dt);
            TextureSetBrowserLayer.Tick(dt);
            BackupManager.Tick(dt);
            BannerlordSceneToolkit.ToolkitHints.Tick();
            Core.PlacementTestHook.Tick();
        }
    }
}
