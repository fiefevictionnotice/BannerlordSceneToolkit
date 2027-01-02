using TaleWorlds.InputSystem;
using System.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.Engine;
using TaleWorlds.Library;

namespace PrefabSwapperTool.Core
{
    // The F4 operations as the user triggers them: read the selection, record an undo step,
    // run PlacementEngine, say what happened. The panel's buttons and the hotkeys both call
    // these, so a hotkey does exactly what its button does, with the panel's current settings.
    //
    // Settings live here as statics rather than on the panel's view model because the hotkeys
    // work with the panel closed, when no view model exists.
    public static class PlacementActions
    {
        // --- Fall settings ---
        public static float MaxLeanDegrees = 50f;
        // Negative = automatic (sized from the pieces). 0 = every piece stays over its own spot.
        public static float PileRadius = -1f;
        public static bool PileRandomSpin = true;
        public static bool AsOnePiece = false;
        public static bool LandOnBodiless = false; // default Ignore (owner, 2026-12-29)
        // Settle: 0 = until balanced, 2 / 3 = until it touches in that many separate places.
        // Contacts must be on at least two different things when two are within reach.
        public static bool SeparateSupports = false;
        public static int SettleContacts = 3; // default 3 contacts (owner, 2026-12-29)
        // A selected empty parent (a pile or brush anchor): false = it moves as one rigid piece
        // with everything under it, true = its children fall one by one and it stays put.
        public static bool ChildrenSeparately = false;
        // Share of the pieces (0-100) that Drop, Settle and Pile push down afterwards until
        // they touch the terrain, and how far into it (metres). See PlacementEngine.ForceToGround.
        public static float GroundPercent = 0f;
        public static float GroundSink = 0.02f;
        // Max height above ground, in metres, for Drop, Settle and Pile. 0 = off. A piece that
        // ends with its top higher than this above the ground under it is pushed straight down
        // into the pile. See PlacementEngine.LimitHeight for the exact rule.
        public static float MaxHeight = 0f;
        private static readonly Random GroundRng = new Random();
        private const int ManyChildren = 10;

        // An empty that only holds other entities: no mesh of its own, at least one child.
        private static List<GameEntity> ContainerChildren(GameEntity e)
        {
            try
            {
                if (e == null || e.Pointer == UIntPtr.Zero || e.MultiMeshComponentCount > 0) return null;
                var kids = e.GetChildren().Where(EntitySelector.IsValidEntity).ToList();
                return kids.Count > 0 ? kids : null;
            }
            catch { return null; }
        }

        // With ChildrenSeparately on, selected empty parents are replaced by their children.
        // With it off, an empty parent with more than ten children earns a warning, because
        // moving a painted pile as one block is rarely what was meant.
        private static List<GameEntity> ResolveParents(List<GameEntity> selection, out string note)
        {
            note = null;
            var top = PlacementEngine.TopLevel(selection);
            if (!ChildrenSeparately)
            {
                foreach (var e in top)
                {
                    var kids = ContainerChildren(e);
                    if (kids != null && kids.Count > ManyChildren)
                    {
                        note = $"WARNING: you didn't select settle for children entities. '{e.Name}' is an empty parent with {kids.Count} children and was moved as one piece. Set Parents: Settle Children on the F4 panel, then run it again (Undo first).";
                        break;
                    }
                }
                return selection;
            }
            var result = new List<GameEntity>();
            var seen = new HashSet<UIntPtr>();
            int opened = 0;
            foreach (var e in top)
            {
                var kids = ContainerChildren(e);
                if (kids == null) { if (seen.Add(e.Pointer)) result.Add(e); continue; }
                opened++;
                foreach (var k in kids) if (seen.Add(k.Pointer)) result.Add(k);
            }
            if (opened > 0) note = $"{opened} empty parent(s) opened: their {result.Count} children moved separately.";
            return result;
        }

        // --- Line settings ---
        public static PlacementEngine.AlignAxis Axis = PlacementEngine.AlignAxis.Auto;
        public static bool KeepUpright = false;
        public static bool HoldByOrigin = true;

        private static PlacementEngine.Options FallOptions(bool tilt) => new PlacementEngine.Options
        {
            Tilt = tilt,
            MaxTiltDegrees = MaxLeanDegrees,
            UseMeshSupports = LandOnBodiless,
            AsGroup = AsOnePiece,
            MaxHeight = MaxHeight,
        };

        private static PlacementEngine.LineOptions LineOptions() => new PlacementEngine.LineOptions
        {
            Axis = Axis,
            Flat = KeepUpright,
            UseOrigin = HoldByOrigin,
        };

        private static bool Ready(out List<GameEntity> selection, out string problem)
        {
            selection = null;
            if (!EntitySelector.HasOpenScene) { problem = "No scene is currently open."; return false; }
            selection = EntitySelector.GetTargets(SelectionMode.Manual);
            if (selection.Count == 0) { problem = "Nothing selected - click an entity in the editor first."; return false; }
            problem = null;
            return true;
        }

        // Runs an operation that moves the selection, with one undo step around it. A run that
        // moved nothing leaves no step behind to eat the next Undo.
        private static string Moving(string label, Func<List<GameEntity>, PlacementEngine.Result> run)
        {
            try
            {
                if (!Ready(out var selection, out var problem)) return problem;
                selection = ResolveParents(selection, out var note);
                BannerlordSceneToolkit.EditUndo.CaptureFrames(label, PlacementEngine.TopLevel(selection));
                ManipulationWatcher.SuppressSelfEdit(1.5f);
                var result = run(selection);
                int grounded = 0;
                // To Ground belongs to the falling tools only. It used to run after Align too and pulled
                // aligned pieces down to the terrain (owner report, 2026-12-29).
                bool falls = label == "Drop" || label == "Settle" || label == "Pile";
                if (result.Success && falls && GroundPercent > 0f)
                    grounded = PlacementEngine.ForceToGround(EntitySelector.CurrentScene, selection, AsOnePiece && label != "Pile", GroundPercent, GroundSink, GroundRng, result.Diag);
                if (!result.Success) BannerlordSceneToolkit.EditUndo.DiscardLast();
                if (result.Diag.Length > 0) Log.Info("[Placement] " + result.Diag.ToString().TrimEnd());
                var summary = result.Summary(label);
                if (GroundPercent > 0f && falls && result.Success) summary += $" To Ground {GroundPercent:0.#}%: {grounded} piece(s) pushed down to the terrain.";
                if (note != null) { Log.Info("[Placement] " + note); summary = note.StartsWith("WARNING") ? note + "  " + summary : summary + "  " + note; }
                return summary;
            }
            catch (Exception ex)
            {
                Log.Error("[Placement] " + label + " failed: " + ex);
                return label + " failed: " + ex.Message;
            }
        }

        public static string Drop() => Moving("Drop", s => PlacementEngine.Drop(EntitySelector.CurrentScene, s, FallOptions(false)));

        public static string Settle() => Moving("Settle", s =>
        {
            var o = FallOptions(true);
            o.MinContacts = SettleContacts;
            o.SeparateSupports = SeparateSupports;
            return PlacementEngine.Drop(EntitySelector.CurrentScene, s, o);
        });

        public static string Pile() => Moving("Pile", s => PlacementEngine.Pile(EntitySelector.CurrentScene, s, FallOptions(true), PileRadius, PileRandomSpin));

        // Selects every piece made by the Pile Generator (F3): generated piles and brush strokes.
        public static string SelectPilePieces()
        {
            try
            {
                if (!EntitySelector.HasOpenScene) return "No scene is currently open.";
                var pieces = PrefabCreatorTool.Core.PileGenerator.FindPilePieces(EntitySelector.CurrentScene);
                if (pieces.Count == 0) return "No pile or brush pieces in this scene (nothing carries a pile_ tag under a pile anchor).";
                MaterialSwapTool.Core.LiveSceneChecks.SetEditorSelection(pieces);
                int anchors = pieces.Select(p => { try { return p.Parent.Pointer; } catch { return UIntPtr.Zero; } }).Distinct().Count();
                return $"Selected {pieces.Count} piece(s) from {anchors} pile(s) / brush stroke(s). Drop, Settle and Pile now act on each piece.";
            }
            catch (Exception ex) { Log.Error("[Placement] SelectPilePieces failed: " + ex); return "Select failed: " + ex.Message; }
        }

        public static string SetLineFromSelection()
        {
            try
            {
                if (!Ready(out var selection, out var problem)) return problem;
                PlacementEngine.SetLineFromSelection(selection, out var message);
                return message;
            }
            catch (Exception ex) { return "Set Line failed: " + ex.Message; }
        }

        public static string ClearLine()
        {
            PlacementEngine.ClearLine();
            return "Line cleared.";
        }

        private const string NoLine = "No line set yet - select two entities (or one long one) and use Set Line From Selection.";

        public static string Align() => !PlacementEngine.HasLine ? NoLine
            : Moving("Align to Line", s => PlacementEngine.AlignToLine(s, LineOptions(), true, false));

        public static string AlignAndSnap() => !PlacementEngine.HasLine ? NoLine
            : Moving("Align + Snap to Line", s => PlacementEngine.AlignToLine(s, LineOptions(), true, true));

        // Resize mode for Align + Snap + Resize: true = the whole piece scales, false = only its length.
        public static bool FitKeepShape = true;
        // Several pieces selected: true = laid end to end along the line, false = each one fills it.
        public static bool FitEndToEnd = true;

        public static string AlignSnapResize() => !PlacementEngine.HasLine ? NoLine
            : Moving("Align + Snap + Resize", s => PlacementEngine.FitToLine(s, LineOptions(), FitKeepShape, FitEndToEnd))
              + $"  Line length {PlacementEngine.LineLength:0.00} m, {(FitKeepShape ? "whole size scaled" : "length only stretched")}, several pieces: {(FitEndToEnd ? "end to end" : "each fills the line")}.";

        public static string SnapOnly() => !PlacementEngine.HasLine ? NoLine
            : Moving("Snap to Line", s => PlacementEngine.AlignToLine(s, LineOptions(), false, true));

        public static string Distribute() => !PlacementEngine.HasLine ? NoLine
            : Moving("Distribute on Line", s => PlacementEngine.DistributeOnLine(s, LineOptions()));

        public static string LineDescription()
        {
            if (!PlacementEngine.HasLine) return "Line: none set";
            var a = PlacementEngine.LineA; var b = PlacementEngine.LineB;
            float heading = (float)(Math.Atan2(b.y - a.y, b.x - a.x) * 180.0 / Math.PI);
            float slope = (float)(Math.Atan2(b.z - a.z, Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y))) * 180.0 / Math.PI);
            return string.Format(CultureInfo.InvariantCulture, "Line: {0:0.00} m long, heading {1:0} deg, slope {2:0.0} deg", PlacementEngine.LineLength, heading, slope);
        }

        // Shows the stored line in the viewport for as long as it is set: a debug line plus a
        // small sphere on each end. Per-frame debug shapes, so nothing is added to the scene.
        // ---------------------------------------------------------------- pick a line with two clicks
        //
        // "The next two clicks in the scene are the ends of the line." No empties are made: a
        // click is read as the point under the cursor (terrain or collision). The clicks also
        // reach the editor, which selects whatever was clicked, so the selection from before
        // is put back once the second click is done.

        public static string LastPickMessage = "";          // the panel shows this in its status box
        public static int PickStage { get; private set; }   // 0 off, 1 waiting for the first end, 2 for the second
        private static Vec3 _pickA;
        private static List<GameEntity> _pickSelection = new List<GameEntity>();
        private static float _restoreIn = -1f;

        public static string PickHelp
        {
            get
            {
                if (PickStage == 1) return "PICKING: click the FIRST end of the line in the scene. Esc cancels (right mouse still moves the view).";
                if (PickStage == 2) return "PICKING: click the SECOND end of the line. Esc cancels (right mouse still moves the view).";
                return null;
            }
        }

        public static string BeginPickLine()
        {
            if (!EntitySelector.HasOpenScene) return "No scene is currently open.";
            try { _pickSelection = EntitySelector.GetLiveManualSelection(); } catch { _pickSelection = new List<GameEntity>(); }
            PickStage = 1;
            _restoreIn = -1f;
            return "Click the first end of the line in the scene, then the second. Esc cancels (right mouse still moves the view).";
        }

        public static string CancelPickLine()
        {
            if (PickStage == 0) return null;
            bool clicked = PickStage == 2;
            PickStage = 0;
            if (clicked) _restoreIn = 0.25f;
            return "Line picking cancelled.";
        }

        // One click. Public so the test hook can click without a mouse.
        public static string PickPoint(Vec3 point)
        {
            if (PickStage == 1)
            {
                _pickA = point;
                PickStage = 2;
                return $"First end at ({point.x:0.0}, {point.y:0.0}, {point.z:0.0}). Click the second end.";
            }
            if (PickStage == 2)
            {
                if (!PlacementEngine.SetLine(_pickA, point, out var message)) return message + " Click the second end somewhere else.";
                PickStage = 0;
                _restoreIn = 0.25f;
                return message + " Now select pieces and use Align, Align + Snap, Snap Only or Distribute.";
            }
            return null;
        }

        // Every frame. Returns a message when something happened, otherwise null.
        public static string TickPick(float dt, bool mouseOverPanel, bool typing)
        {
            // Put the earlier selection back a moment after the last click, once the button is up.
            if (_restoreIn >= 0f && !Input.IsKeyDown(InputKey.LeftMouseButton))
            {
                _restoreIn -= dt;
                if (_restoreIn < 0f)
                {
                    try
                    {
                        ManipulationWatcher.SuppressSelfEdit(1.0f);
                        MaterialSwapTool.Core.LiveSceneChecks.SetEditorSelection(_pickSelection.Where(e => e != null && e.Pointer != UIntPtr.Zero).ToList());
                    }
                    catch (Exception ex) { Log.Warn("[Placement] could not restore the selection after picking: " + ex.Message); }
                }
            }

            if (PickStage == 0) return null;
            if (!EntitySelector.HasOpenScene) { PickStage = 0; return null; }

            if (Input.IsKeyPressed(InputKey.Escape)) { BannerlordSceneToolkit.EscGuard.Swallow(); return CancelPickLine(); } // Esc only: right mouse is the camera (owner, 2026-12-29)

            bool have = ScatterBrush.TryCursor(EntitySelector.CurrentScene, out var cursor);
            if (have && !mouseOverPanel)
            {
                // Marker under the cursor, and a rubber band from the first end.
                BannerlordSceneToolkit.DebugDraw.Sphere(cursor, 0.1f, 0xFF4FD36Au);
                BannerlordSceneToolkit.DebugDraw.Line(cursor, cursor + new Vec3(0f, 0f, 1.0f, 0f), 0xFF4FD36Au);
                if (PickStage == 2) BannerlordSceneToolkit.DebugDraw.Line(_pickA, cursor, 0xFF4FD36Au);
            }
            if (PickStage == 2)
            {
                BannerlordSceneToolkit.DebugDraw.Sphere(_pickA, 0.1f, 0xFFFFD21Fu);
                BannerlordSceneToolkit.DebugDraw.Line(_pickA, _pickA + new Vec3(0f, 0f, 1.0f, 0f), 0xFFFFD21Fu);
            }

            if (typing || mouseOverPanel || !Input.IsKeyPressed(InputKey.LeftMouseButton)) return null;
            if (!have) return "Nothing under the cursor there - click on terrain or on something with collision.";
            return PickPoint(cursor);
        }

        public static void DrawLine()
        {
            if (!PlacementEngine.HasLine) return;
            var a = PlacementEngine.LineA; var b = PlacementEngine.LineB;
            BannerlordSceneToolkit.DebugDraw.Line(a, b, 0xFFFFD21Fu);
            BannerlordSceneToolkit.DebugDraw.Sphere(a, 0.08f, 0xFFFFD21Fu);
            BannerlordSceneToolkit.DebugDraw.Sphere(b, 0.08f, 0xFFFFD21Fu);
        }
    }
}
