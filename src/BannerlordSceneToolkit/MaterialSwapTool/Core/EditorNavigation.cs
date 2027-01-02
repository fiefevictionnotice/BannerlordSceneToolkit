using System;
using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace MaterialSwapTool.Core
{
    // "Go to this position" for any report line that prints world coordinates.
    //
    // MBEditor.ZoomToPosition(Vec3) is a real public static (verified by reflecting
    // TaleWorlds.MountAndBlade.dll: MBEditor.ZoomToPosition + IMBEditor.ZoomToPosition). It is the
    // camera half of what double-clicking an entry in the editor's own scene list does; the other
    // half is selecting the thing. GoTo does both, so a Go button behaves the way the editor
    // already taught you to expect.
    public static class EditorNavigation
    {
        // How close an entity has to be to the printed coordinates to count as "the one that line
        // is about". The coordinates in our reports are printed to 2 decimals, so anything under
        // half a centimetre would be defeated by the rounding itself.
        private const float MatchTolerance = 0.05f;

        public static string GoTo(float x, float y, float z)
        {
            var pos = new Vec3(x, y, z);

            // Camera first, and inline: unlike selection, nothing else is competing to reset it
            // on the same click (see DeferredSelection for why selection cannot be done here).
            try { MBEditor.ZoomToPosition(pos); }
            catch (Exception ex)
            {
                Log.Warn("ZoomToPosition failed: " + ex.Message);
                return "Camera jump failed: " + ex.Message;
            }

            var entity = FindEntityAt(pos, out var distance);
            if (entity == null)
            {
                Log.Info($"[GoTo] moved camera to ({x:F2}, {y:F2}, {z:F2}); no entity within {MatchTolerance}m to select.");
                return $"Jumped to ({x:F2}, {y:F2}, {z:F2}). No entity exactly there to select.";
            }

            LiveSceneChecks.SetEditorSelection(new List<GameEntity> { entity });
            Log.Info($"[GoTo] ({x:F2}, {y:F2}, {z:F2}) -> '{entity.Name}' at {distance:F3}m; camera moved, selection queued.");
            return $"Jumped to '{entity.Name}' at ({x:F2}, {y:F2}, {z:F2}).";
        }

        // Nearest entity within tolerance, not merely the first one found - several entities can
        // share a position closely enough to pass the tolerance test, and the closest is the one
        // whose coordinates got printed.
        private static GameEntity FindEntityAt(Vec3 pos, out float distance)
        {
            distance = float.MaxValue;
            GameEntity best = null;
            try
            {
                if (!EntitySelector.HasOpenScene) return null;
                var all = new List<GameEntity>();
                EntitySelector.CurrentScene.GetEntities(ref all);
                foreach (var e in all)
                {
                    if (!EntitySelector.IsValidEntity(e)) continue;
                    float d;
                    try { d = (e.GetGlobalFrame().origin - pos).Length; } catch { continue; }
                    if (d < distance) { distance = d; best = e; }
                }
            }
            catch (Exception ex) { Log.Warn("FindEntityAt failed: " + ex.Message); return null; }

            return distance <= MatchTolerance ? best : null;
        }
    
        // ---- Numpad . : frame the selection.
        // Moves the camera along the direction it already looks, so that the selection sits in
        // the middle of the view and its bounding sphere spans about FrameFill of the screen
        // height (0.7 of the height is a little over 20% of a 16:9 screen's area). The view
        // direction is not changed: the editor only lets us shift its camera, not turn it.
        public static float FrameFill = 0.95f;
        public static float FrameHalfFovDeg = 30f;   // editor view, vertical half angle (assumed)

        public static string FrameSelection(List<GameEntity> selection)
        {
            try
            {
                var scene = MBEditor.GetEditorSceneView()?.GetScene();
                if (scene == null) return "Frame: no scene.";
                if (selection == null || selection.Count == 0) return "Frame: nothing selected.";
                bool any = false; Vec3 min = default, max = default;
                var stack = new Stack<GameEntity>(selection); int guard = 0;
                while (stack.Count > 0 && guard++ < 20000)
                {
                    var e = stack.Pop();
                    if (e == null) continue;
                    try
                    {
                        Vec3 a = e.GlobalBoxMin, b = e.GlobalBoxMax;
                        if (!Ok(a) || !Ok(b) || (b - a).Length < 1e-4f || (b - a).Length > 20000f) { a = e.GlobalPosition; b = a; }
                        if (Ok(a) && Ok(b))
                        {
                            if (!any) { min = a; max = b; any = true; }
                            else
                            {
                                min = new Vec3(Math.Min(min.x, a.x), Math.Min(min.y, a.y), Math.Min(min.z, a.z));
                                max = new Vec3(Math.Max(max.x, b.x), Math.Max(max.y, b.y), Math.Max(max.z, b.z));
                            }
                        }
                        for (int c = 0; c < e.ChildCount; c++) stack.Push(e.GetChild(c));
                    }
                    catch { }
                }
                if (!any) return "Frame: could not measure the selection.";
                Vec3 center = (min + max) * 0.5f;
                float radius = Math.Max(0.25f, (max - min).Length * 0.5f);
                var cam = scene.LastFinalRenderCameraFrame;
                Vec3 look = -cam.rotation.u;                       // the camera looks along -u
                float ll = look.Length;
                if (!Ok(look) || ll < 1e-4f) return "Frame: could not read the camera.";
                look = look * (1f / ll);
                double half = FrameHalfFovDeg * Math.PI / 180.0;
                float dist = (float)(radius / Math.Sin(Math.Atan(FrameFill * Math.Tan(half))));
                dist = Math.Max(1f, dist);
                Vec3 target = center - look * dist;
                Vec3 delta = target - cam.origin;
                if (!Ok(delta) || delta.Length > 100000f) return "Frame: the move was out of range.";
                MBEditor.ApplyDeltaToEditorCamera(delta);
                Log.Info($"[Frame] {selection.Count} selected, size {(max - min).Length:0.0} m, camera {dist:0.0} m away.");
                return null;
            }
            catch (Exception ex)
            {
                Log.Warn("[Frame] failed: " + ex.Message);
                return "Frame failed: " + ex.Message;
            }
        }

        private static bool Ok(Vec3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        // True while a text box of any open panel has the keyboard, so a typed "." stays a ".".
        public static bool TextFieldHasFocus()
        {
            try
            {
                var layers = TaleWorlds.ScreenSystem.ScreenManager.SortedLayers;
                if (layers == null) return false;
                foreach (var layer in layers)
                {
                    var g = layer as TaleWorlds.Engine.GauntletUI.GauntletLayer;
                    if (g?.UIContext?.EventManager?.FocusedWidget is TaleWorlds.GauntletUI.BaseTypes.EditableTextWidget) return true;
                }
            }
            catch { }
            return false;
        }
}
}
