using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BannerlordSceneToolkit;
using PrefabCreatorTool.Core;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace PrefabSwapperTool.Core
{
    // Scatter brush: hold the paint key and move the mouse, and prefabs from a list are thrown
    // down around the cursor. Written for this toolkit on top of its own parts:
    //   - where the cursor is: the editor view's mouse ray, cast against terrain and collision
    //   - making a piece: PileGenerator.CreatePiece (so recipes, texture sets and
    //     "Physics: Delete" rows work exactly as they do in the Pile Generator)
    //   - landing it: PlacementEngine.LandOne (the F4 Settle), so pieces sit on terrain, on
    //     collision, on props without collision and on each other
    //   - undo: one EditUndo step per stroke
    // One stroke = paint key down to paint key up. Its pieces go under one anchor empty.
    // The buttons are on the Pile Generator panel (F5): the brush paints that panel's rows.
    public static class ScatterBrush
    {
        public enum PaintKey { LeftCtrl, LeftAlt, B, MiddleMouse }

        // ---- settings (the F4 panel writes these)
        public static bool Armed;
        public static PaintKey Key = PaintKey.LeftCtrl;
        public static float Radius = 2f;          // metres around the cursor
        public const float MinRadius = 0.1f, MaxRadius = 100f;
        // Goes up by one each time [ or ] changes Radius, so the panel can copy the new value
        // into its Radius boxes (the boxes are what BeforeStroke reads back).
        public static int RadiusKeyEdits;
        public static int PerStamp = 3;           // pieces thrown each time the brush stamps
        public static float ScaleMin = 1f, ScaleMax = 1f;
        // Random size in percent either way, and the pile's Sink text: as in PileGenerator.
        public static float ScaleJitter = 0f;
        public static string Sink = "";
        public static bool Settle = true;         // false = stay upright, just fall
        public static bool RemoveCollision;       // strip physics from every painted piece
        // Pieces land on the terrain and ignore every entity, each other included. For floor
        // pieces (planks, rugs, straw, tiles): painted overlapping, they otherwise land on one
        // another and tip away from the ground.
        public static bool TerrainOnly;
        public static float DropHeight = 3f;      // how far above the surface under the cursor things still count as "below"

        // What gets painted. Count is the weight; PresetName and DeletePhysics come along when
        // the list was taken from a pile recipe.
        public static List<PileEntry> Palette = new List<PileEntry>();
        public static string PaletteSource = "nothing chosen";
        public static string LastMessage = "";

        // Set by the Pile Generator panel, which owns the brush's buttons. BeforeStroke runs at
        // the start of every stroke and copies the panel's rows and number boxes in here, so
        // an edit takes effect on the next stroke; it returns what is wrong, or null.
        // OwnerOpen says whether that panel is still open: closing it switches the brush off.
        public static Func<string> BeforeStroke;
        public static Func<bool> OwnerOpen;

        // ---- palette
        // "crate_a, bd_sack_a:3" - a number after a colon is how often that prefab is picked
        // compared with the others.
        public static bool SetPaletteFromText(string text, out string message)
        {
            var list = new List<PileEntry>();
            foreach (var raw in (text ?? "").Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var item = raw.Trim();
                if (item.Length == 0) continue;
                int weight = 1;
                int colon = item.LastIndexOf(':');
                if (colon > 0)
                {
                    if (!int.TryParse(item.Substring(colon + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out weight) || weight < 1)
                    {
                        message = $"'{item}': the number after the colon must be 1 or more.";
                        return false;
                    }
                    item = item.Substring(0, colon).Trim();
                }
                list.Add(new PileEntry { PrefabName = item, Count = weight, SnapToSurface = true });
            }
            if (list.Count == 0) { message = "Type at least one prefab name."; return false; }
            Palette = list;
            PaletteSource = "typed list";
            message = $"Brush list: {list.Count} prefab(s).";
            return true;
        }

        public static bool SetPaletteFromSelection(List<GameEntity> selection, out string message)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in selection ?? new List<GameEntity>())
            {
                string name = null;
                try { name = e.GetPrefabName(); } catch { }
                if (string.IsNullOrWhiteSpace(name)) continue;
                counts[name] = counts.TryGetValue(name, out var c) ? c + 1 : 1;
            }
            if (counts.Count == 0) { message = "Nothing selected is a prefab instance - select placed prefabs to paint more of them."; return false; }
            Palette = counts.Select(kv => new PileEntry { PrefabName = kv.Key, Count = kv.Value, SnapToSurface = true }).ToList();
            PaletteSource = "selection";
            message = $"Brush list taken from the selection: {counts.Count} prefab(s).";
            return true;
        }

        public static bool SetPaletteFromRecipe(string recipeName, out string message)
        {
            try
            {
                // A saved recipe of that name wins; a shipped preset (by id or name) is the fallback.
                PileRecipe recipe;
                try { recipe = PileRecipeStore.Load(recipeName); }
                catch
                {
                    var shipped = PilePresets.Find(recipeName);
                    if (shipped == null) throw;
                    recipe = PilePresets.CopyRecipe(shipped);
                }
                var list = recipe.Entries.Where(e => !string.IsNullOrWhiteSpace(e.PrefabName) && e.Count >= 1).ToList();
                if (list.Count == 0) { message = $"Recipe '{recipeName}' has no usable rows."; return false; }
                Palette = list;
                PaletteSource = "recipe " + recipeName;
                message = $"Brush list taken from recipe '{recipeName}': {list.Count} prefab(s), with its texture sets and physics settings.";
                return true;
            }
            catch (Exception ex) { message = "Could not load that recipe: " + ex.Message; return false; }
        }

        public static string PaletteText() =>
            string.Join(", ", Palette.Select(e => e.Count > 1 ? $"{e.PrefabName}:{e.Count}" : e.PrefabName));

        // ---- cursor
        // Where the mouse points in the world: the first thing the view's mouse ray meets,
        // terrain or collision.
        public static bool TryCursor(Scene scene, out Vec3 point)
        {
            point = default;
            try
            {
                var view = MBEditor.GetEditorSceneView();
                if (view == null || scene == null) return false;
                Vec3 near = default, far = default;
                view.TranslateMouse(ref near, ref far, 2000f);
                if (!Finite(near) || !Finite(far) || (far - near).Length < 0.01f) return false;
                bool engine = scene.RayCastForClosestEntityOrTerrain(near, far, out float distance, out Vec3 hit, out WeakGameEntity hitEntity, 0.01f) && Finite(hit);
                // Outer meshes have no collision, so the engine's ray goes straight through
                // them: their baked surface is asked as well and the nearer hit wins.
                if (MeshShapes.RayCast(scene, near, far, out float shapeDist, out Vec3 shapeHit) && (!engine || shapeDist < (hit - near).Length))
                {
                    point = shapeHit;
                    return true;
                }
                if (!engine) return false;
                point = hit;
                return true;
            }
            catch { return false; }
        }

        // The highest surface under (x, y) at or below fromZ. Used by the test hook to walk a
        // stroke without a mouse.
        public static bool SurfaceBelow(Scene scene, float x, float y, float fromZ, out Vec3 point)
        {
            point = default;
            try
            {
                var a = new Vec3(x, y, fromZ, 0f); var b = new Vec3(x, y, fromZ - 500f, 0f);
                bool engine = scene.RayCastForClosestEntityOrTerrain(a, b, out float d, out Vec3 hit, out WeakGameEntity e, 0.01f) && Finite(hit);
                // An outer mesh surface between fromZ and what the engine found is higher.
                if (MeshShapes.TopBelow(scene, x, y, fromZ, out float sz) && (!engine || sz > hit.z)) { point = new Vec3(x, y, sz, 0f); return true; }
                if (engine) { point = hit; return true; }
            }
            catch { }
            return false;
        }

        private static bool Finite(Vec3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        // ---- stroke
        private static PileGenerator.GenerateResult _stroke;
        private static string _strokeTag;
        private static Vec3 _lastStamp;
        private static bool _hasLastStamp;
        private static int _strokeCounter;
        private static readonly Random Rng = new Random();
        private static readonly Dictionary<string, PrefabCreatorTool.Core.ColorPreset> PresetCache = new Dictionary<string, PrefabCreatorTool.Core.ColorPreset>(StringComparer.OrdinalIgnoreCase);

        public static bool Painting => _stroke != null;
        public static int StrokePieces => _stroke?.Placed.Count ?? 0;
        public static List<GameEntity> LastStrokePieces = new List<GameEntity>();

        public static bool BeginStroke(Scene scene, Vec3 at, out string error)
        {
            error = null;
            if (_stroke != null) return true;
            if (BeforeStroke != null)
            {
                try { error = BeforeStroke(); } catch (Exception ex) { error = ex.Message; }
                if (error != null) return false;
            }
            if (Palette.Count == 0) { error = "The brush has no prefabs - type a list, use the selection or pick a recipe."; return false; }
            _strokeCounter++;
            var frame = MatrixFrame.Identity;
            frame.origin = at;
            if (!PileGenerator.CreateAnchor(scene, frame, $"Brush_{DateTime.Now:HHmmss}_{_strokeCounter}", out var anchor, out _strokeTag, out error)) return false;
            _stroke = new PileGenerator.GenerateResult { AnchorEntity = anchor };
            _hasLastStamp = false;
            PresetCache.Clear();
            ManipulationWatcher.SuppressSelfEdit(1.5f);
            return true;
        }

        // Throws PerStamp pieces around `at`. Returns how many were made.
        public static int Stamp(Scene scene, Vec3 at)
        {
            if (_stroke == null) return 0;
            int made = 0;
            int total = Palette.Sum(e => Math.Max(1, e.Count));
            var opt = new PlacementEngine.Options { Tilt = Settle, MaxTiltDegrees = PlacementActions.MaxLeanDegrees, UseMeshSupports = PlacementActions.LandOnBodiless, TerrainOnly = TerrainOnly };
            ManipulationWatcher.SuppressSelfEdit(1.5f);

            for (int i = 0; i < Math.Max(1, PerStamp); i++)
            {
                // weighted pick
                int roll = Rng.Next(total);
                PileEntry entry = Palette[0];
                foreach (var e in Palette) { roll -= Math.Max(1, e.Count); if (roll < 0) { entry = e; break; } }

                // Four random spots inside the ring; the piece goes to the lowest one. With one
                // spot per piece a dense stroke stacked barrels 6 m high (measured): nothing
                // rolls off in this tool, so pieces have to be aimed at the gaps.
                float x = at.x, y = at.y, lowest = float.MaxValue;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    double ang = Rng.NextDouble() * Math.PI * 2.0;
                    double dist = Math.Sqrt(Rng.NextDouble()) * Math.Max(0f, Radius);
                    float px = at.x + (float)(Math.Cos(ang) * dist), py = at.y + (float)(Math.Sin(ang) * dist);
                    if (TerrainOnly) { x = px; y = py; break; }   // nothing stacks: any spot will do
                    float h = SurfaceBelow(scene, px, py, at.z + DropHeight, out var under) ? under.z : at.z;
                    if (h < lowest) { lowest = h; x = px; y = py; }
                }

                float yaw = (float)(Rng.NextDouble() * Math.PI * 2.0);
                // A row with its own Size uses that; the others use the brush Scale.
                float scale = entry.PickScale(Rng, ScaleMin, ScaleMax, ScaleJitter);
                float c = (float)Math.Cos(yaw) * scale, s = (float)Math.Sin(yaw) * scale;
                // Scale lives in the lengths of the basis vectors in this engine.
                var rot = new Mat3(new Vec3(c, s, 0f, 0f), new Vec3(-s, c, 0f, 0f), new Vec3(0f, 0f, scale, 0f));

                float ground = at.z;
                if (TerrainOnly) { try { ground = scene.GetTerrainHeight(new Vec2(x, y), true); } catch { } }
                else { try { ground = Math.Max(ground, scene.GetTerrainHeight(new Vec2(x, y), true)); } catch { } }
                var frame = new MatrixFrame(rot, new Vec3(x, y, ground, 0f));
                if (entry.LayDown) frame = PileGenerator.TipOver(frame, Rng);

                PrefabCreatorTool.Core.ColorPreset preset = null;
                if (!string.IsNullOrWhiteSpace(entry.PresetName) && !PresetCache.TryGetValue(entry.PresetName, out preset))
                {
                    try { preset = PrefabCreatorTool.Core.ColorPresetStore.Load(entry.PresetName); } catch (Exception ex) { Log.Warn($"[Brush] texture set '{entry.PresetName}' failed to load: {ex.Message}"); }
                    PresetCache[entry.PresetName] = preset;
                }

                var paint = RemoveCollision && !entry.DeletePhysics
                    ? new PileEntry { PrefabName = entry.PrefabName, Count = entry.Count, PresetName = entry.PresetName, SnapToSurface = true, DeletePhysics = true, LayDown = entry.LayDown }
                    : entry;

                var piece = PileGenerator.CreatePiece(scene, _stroke.AnchorEntity, _strokeTag, paint, frame, preset, _stroke.Placed.Count, _stroke);
                if (piece == null) continue;
                made++;

                // A row with Snap off stays where it was put, at the height of the surface.
                if (!entry.SnapToSurface) continue;

                // The piece starts just above the highest thing around its spot (looked for up
                // to DropHeight above the surface under the cursor, so a roof or a floor
                // overhead is never landed on). Starting lower than that put pieces INSIDE a
                // stack that was taller than the start height, and they stayed 10 cm sunk
                // into it (measured).
                float localTop = Math.Max(ground, lowest < float.MaxValue ? lowest : ground);
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI / 4.0;
                    float r = (k % 2 == 0 ? 0.45f : 0.9f) * scale;
                    if (TerrainOnly)
                    {
                        // Only the ground counts, so start above the highest ground nearby.
                        try { float t = scene.GetTerrainHeight(new Vec2(x + (float)Math.Cos(a) * r, y + (float)Math.Sin(a) * r), true); if (t > localTop) localTop = t; } catch { }
                        continue;
                    }
                    if (SurfaceBelow(scene, x + (float)Math.Cos(a) * r, y + (float)Math.Sin(a) * r, at.z + DropHeight, out var near) && near.z > localTop) localTop = near.z;
                }
                entry.PickSink(Rng, Sink, out opt.SinkFraction, out opt.SinkMeters);
                PlacementEngine.LandOne(scene, piece, localTop + 0.3f, opt, out _);
            }

            _lastStamp = at;
            _hasLastStamp = true;
            return made;
        }

        public static string EndStroke()
        {
            if (_stroke == null) return null;
            var stroke = _stroke;
            _stroke = null;
            string message;
            try
            {
                if (stroke.Placed.Count == 0)
                {
                    try { stroke.AnchorEntity?.Scene?.RemoveEntity(stroke.AnchorEntity, 0); } catch { }
                    message = stroke.Failed.Count > 0 ? "Brush: nothing placed. " + stroke.Failed[0] : "Brush: nothing placed.";
                }
                else
                {
                    if (stroke.PendingPhysicsStrip.Count > 0)
                        stroke.PhysicsCleared = PileGenerator.StripPhysics(stroke.PendingPhysicsStrip);
                    try { MBEditor.UpdateSceneTree(true); } catch { }
                    EditUndo.CaptureCreated($"Brush stroke ({stroke.Placed.Count} piece(s))", stroke.Placed.Concat(new[] { stroke.AnchorEntity }));
                    message = $"Brush: {stroke.Placed.Count} piece(s) under '{stroke.AnchorEntity.Name}'.";
                    if (stroke.Failed.Count > 0) message += $" {stroke.Failed.Count} failed: {stroke.Failed[0]}";
                    if (stroke.TextureFailed.Count > 0) message += $" {stroke.TextureFailed.Count} without their texture set.";
                }
                LastStrokePieces = stroke.Placed.ToList();
            }
            catch (Exception ex) { message = "Brush: stroke ended with an error: " + ex.Message; Log.Error("[Brush] EndStroke failed: " + ex); }
            Log.Info("[Brush] " + message);
            LastMessage = message;
            return message;
        }

        // ---- per-frame input
        private static float _held;          // how long the paint key has been down
        private static bool _blocked;        // another key joined in: treat it as a shortcut, not a stroke
        private const float HoldDelay = 0.15f;

        private static bool PaintKeyDown()
        {
            switch (Key)
            {
                case PaintKey.LeftAlt: return Input.IsKeyDown(InputKey.LeftAlt);
                case PaintKey.B: return Input.IsKeyDown(InputKey.B);
                case PaintKey.MiddleMouse: return Input.IsKeyDown(InputKey.MiddleMouseButton);
                default: return Input.IsKeyDown(InputKey.LeftControl);
            }
        }

        // Ctrl and Alt are also the start of shortcuts (Ctrl+S, Ctrl+Z, Ctrl+F4...). Any of
        // these arriving while the paint key is down means "shortcut", and painting stops until
        // the paint key is let go.
        private static readonly InputKey[] ShortcutKeys =
        {
            InputKey.S, InputKey.Z, InputKey.Y, InputKey.C, InputKey.V, InputKey.X, InputKey.A, InputKey.D, InputKey.G,
            InputKey.F4, InputKey.F5, InputKey.F6, InputKey.F7, InputKey.F8, InputKey.F9, InputKey.End, InputKey.Tab,
            InputKey.LeftMouseButton, InputKey.RightMouseButton,
        };

        // [ shrinks and ] grows the brush while it is on. One press = one step of about 15%;
        // holding the key repeats. Works during a stroke too.
        private static float _resizeHeld;
        private static float _resizeNext;
        private static void TickResizeKeys(float dt)
        {
            bool shrink = Input.IsKeyDown(InputKey.OpenBraces), grow = Input.IsKeyDown(InputKey.CloseBraces);
            if (shrink == grow) { _resizeHeld = 0f; _resizeNext = 0f; return; }
            bool step = _resizeHeld <= 0f;
            _resizeHeld += Math.Max(dt, 0.001f);
            if (!step && _resizeHeld >= 0.35f)
            {
                _resizeNext -= dt;
                if (_resizeNext <= 0f) { step = true; _resizeNext = 0.06f; }
            }
            if (!step) return;
            StepRadius(grow);
        }

        public static void StepRadius(bool grow)
        {
            float r = Radius * (grow ? 1.15f : 1f / 1.15f);
            if (grow && r - Radius < 0.1f) r = Radius + 0.1f;
            if (!grow && Radius - r < 0.1f) r = Radius - 0.1f;
            r = (float)Math.Round(Math.Max(MinRadius, Math.Min(MaxRadius, r)), 1);
            if (Math.Abs(r - Radius) < 0.0001f) return;
            Radius = r;
            RadiusKeyEdits++;
        }

        public static void Tick(float dt, bool typing)
        {
            if (Armed && OwnerOpen != null)
            {
                bool open = false;
                try { open = OwnerOpen(); } catch { }
                if (!open) { Armed = false; LastMessage = "Brush off (the Pile Generator panel was closed)."; }
            }
            if (!Armed) { if (_stroke != null) EndStroke(); _held = 0f; _blocked = false; return; }
            if (!EntitySelector.HasOpenScene) return;
            var scene = EntitySelector.CurrentScene;

            if (!typing) TickResizeKeys(dt);

            bool down = !typing && PaintKeyDown();
            if (!down)
            {
                if (_stroke != null) EndStroke();
                _held = 0f; _blocked = false;
            }
            else
            {
                _held += dt;
                if (Key == PaintKey.LeftCtrl || Key == PaintKey.LeftAlt)
                    foreach (var k in ShortcutKeys)
                        if (Input.IsKeyDown(k)) { _blocked = true; break; }
                if (_blocked && _stroke != null) EndStroke();
            }

            bool haveCursor = TryCursor(scene, out var cursor);
            if (haveCursor) DrawRing(cursor, Radius, _stroke != null ? 0xFFFF9A2Eu : 0xFF4FD36Au);

            bool wait = (Key == PaintKey.LeftCtrl || Key == PaintKey.LeftAlt) && _held < HoldDelay;
            if (!down || _blocked || wait || !haveCursor) return;

            if (_stroke == null)
            {
                if (!BeginStroke(scene, cursor, out var error)) { LastMessage = "Brush: " + error; _blocked = true; return; }
            }
            float step = Math.Max(0.3f, Radius * 0.75f);
            if (!_hasLastStamp || (new Vec2(cursor.x - _lastStamp.x, cursor.y - _lastStamp.y)).Length >= step)
                Stamp(scene, cursor);
        }

        private static void DrawRing(Vec3 center, float radius, uint color)
        {
            const int n = 32;
            var up = new Vec3(0f, 0f, 0.08f, 0f);
            Vec3 prev = center + new Vec3(radius, 0f, 0f, 0f) + up;
            for (int i = 1; i <= n; i++)
            {
                double a = i * 2.0 * Math.PI / n;
                var p = center + new Vec3((float)Math.Cos(a) * radius, (float)Math.Sin(a) * radius, 0f, 0f) + up;
                DebugDraw.Line(prev, p, color);
                prev = p;
            }
            DebugDraw.Line(center, center + new Vec3(0f, 0f, 0.6f, 0f), color);
        }
    }
}
