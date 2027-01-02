using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using PrefabSwapperTool.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Path = System.IO.Path;

namespace BannerlordSceneToolkit
{
    // Decoration Sets (2026-12-31): dresses a surface in one go - food on a table, weapons on a
    // rack, crates in a corner, a camp around a fire.
    //
    // WHERE: every selected entity becomes its own area (its top surface, following its own
    // rotation), so selecting ten tables dresses ten tables. With nothing selected the set is laid
    // out on the ground where the camera is looking, at the set's own default size.
    //
    // WHAT: the sets live in ReferenceData\decor_sets.json (editable; "Reload" in the panel reads
    // it again). A set is a list of groups; a group is a list of candidate items, how many, and a
    // layout. Items are native prefab names, or "weapon:<kind>" for a weapon built by the Weapon
    // Assembler (kinds: Any, Sword, Axe, Mace, Polearm, Thrown, Shield, Ranged, a crafting
    // template name, several joined with |, or id=<multiplayer item id>).
    //
    // Layouts: scatter, center, row, grid, ring, settings (place settings along the long edges,
    // with companion items), seats (outside the long edges, facing in, on the floor), lean
    // (upright and tilted, in a row), tripod (poles leaning together), stuck (tip in the ground),
    // flat (lying down).
    //
    // Everything placed for one area hangs under one empty holder ("decor_<set id>"), so a whole
    // arrangement can be moved, copied or deleted as one thing.
    public sealed class DecorCompanion
    {
        [JsonProperty("items")] public List<string> Items = new List<string>();
        [JsonProperty("du")] public float Du;             // along the edge (metres)
        [JsonProperty("dv")] public float Dv;             // toward the middle of the table (metres)
        [JsonProperty("chance")] public float Chance = 1f;
        [JsonProperty("onTop")] public bool OnTop;        // sits on top of the main item (food on a plate)
        [JsonProperty("yaw")] public string Yaw = "random";
    }

    public sealed class DecorGroup
    {
        [JsonProperty("items")] public List<string> Items = new List<string>();
        [JsonProperty("count")] public float[] Count = { 1f, 1f };
        [JsonProperty("layout")] public string Layout = "scatter";
        [JsonProperty("scale")] public float[] Scale = { 1f, 1f };
        [JsonProperty("yaw")] public string Yaw;          // random | along | across | out | in | a number of degrees
        [JsonProperty("yawOffset")] public float YawOffset;
        [JsonProperty("yawJitter")] public float YawJitter = -1f;
        [JsonProperty("tilt")] public float Tilt;          // degrees (lean / stuck: the most it leans)
        [JsonProperty("offset")] public float Offset;      // row / lean: sideways position, -1..1 of the half width; ring / tripod: radius
        [JsonProperty("spacing")] public float Spacing = 0.7f;
        [JsonProperty("fill")] public float Fill = 0.9f;   // settings / seats: chance that a place is used
        [JsonProperty("stack")] public float Stack;        // chance that another one goes on top
        [JsonProperty("chance")] public float Chance = 1f; // chance that the whole group appears
        [JsonProperty("sink")] public float Sink;          // metres pushed into the surface
        [JsonProperty("overlap")] public float Overlap;    // 0 = no touching, 1 = may sit inside each other
        [JsonProperty("ends")] public bool Ends;           // settings / seats: also the two short ends
        [JsonProperty("with")] public List<DecorCompanion> With = new List<DecorCompanion>();
        [JsonProperty("pose")] public string Pose;         // shelfrow: "stand" turns a lying item on its edge (a book on a shelf)
        [JsonProperty("gap")] public float[] Gap = { 0f, 0.012f };   // shelfrow: space between neighbours (metres)
    }

    public sealed class DecorSet
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("category")] public string Category = "Other";
        [JsonProperty("hint")] public string Hint = "";
        [JsonProperty("ground")] public float[] Ground = { 2f, 2f };   // length, width when nothing is selected
        // true: items may land on any part of the selected piece, not only near its very top
        // (the bed of a cart sits well below the top of its sides and wheels).
        [JsonProperty("anyHeight")] public bool AnyHeight;
        // Which flat parts of a selected piece to use. Empty: its top. "main": its biggest flat
        // part (the bed of a cart). "shelves": every shelf, each filled on its own; the roof of
        // a cabinet is left out.
        [JsonProperty("levels")] public string Levels;
        // Nothing selected: one of these is made where the camera looks, and dressed.
        [JsonProperty("spawn")] public List<string> Spawn = new List<string>();
        [JsonProperty("groups")] public List<DecorGroup> Groups = new List<DecorGroup>();
    }

    public sealed class DecorFile
    {
        [JsonProperty("sets")] public List<DecorSet> Sets = new List<DecorSet>();
        // Props modelled hanging or held upright (garlic strings, sausages, a pan, tools): laid
        // on their side whenever they are put down on a surface.
        [JsonProperty("layDown")] public List<string> LayDown = new List<string>();
    }

    public static class DecorSets
    {
        public static List<DecorSet> Sets = new List<DecorSet>();
        public static string LoadError;
        private static bool _loaded;
        private static readonly HashSet<string> Missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly List<GameEntity> LastHolders = new List<GameEntity>();
        private static List<Area> _lastAreas;
        private static DecorSet _lastSet;
        private static float _lastDensity = 1f;

        private static string FilePath => Path.Combine(BasePath.Name, "Modules", "BannerlordSceneToolkit", "ReferenceData", "decor_sets.json");

        private static HashSet<string> LayDown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void EnsureLoaded(bool force = false)
        {
            if (_loaded && !force) return;
            _loaded = true; LoadError = null;
            try
            {
                var file = JsonConvert.DeserializeObject<DecorFile>(File.ReadAllText(FilePath));
                Sets = (file?.Sets ?? new List<DecorSet>()).Where(s => s != null && !string.IsNullOrEmpty(s.Id) && s.Groups != null && s.Groups.Count > 0).ToList();
                foreach (var s in Sets) if (string.IsNullOrEmpty(s.Name)) s.Name = s.Id;
                LayDown = new HashSet<string>(file?.LayDown ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
                Missing.Clear();
                MaterialSwapTool.Log.Info($"[Decor] loaded {Sets.Count} sets from {FilePath}");
            }
            catch (Exception ex)
            {
                Sets = new List<DecorSet>();
                LoadError = ex.Message;
                MaterialSwapTool.Log.Warn("[Decor] could not read decor_sets.json: " + ex);
            }
        }

        // ---------- areas ----------

        private sealed class Area
        {
            public Vec3 Center;             // middle of the top
            public Vec2 Ax, Ay;             // long and short direction (unit, horizontal)
            public float Hu, Hv;            // half length, half width
            public float Height;            // of the thing itself (0 on the ground)
            public PlacementEngine.Surface Surface;   // null = the ground
            public string Name;
            public bool AnyHeight;
            public bool Bed;                                   // cargo floor: any open part that is level under the whole item (a cart bed, even a tilted one)
            public float Level = float.NaN;                    // height of this shelf (NaN: the top of the piece)
            public float Clear = float.PositiveInfinity;       // free height above the shelf
            public float Yaw => (float)Math.Atan2(Ax.y, Ax.x) - (float)(Math.PI / 2.0);   // yaw whose forward (+Y) runs along Ax
        }

        private static Area AreaOf(GameEntity e)
        {
            var corners = new List<Vec3>();
            var roots = new[] { e };
            if (!PlacementEngine.Measure(roots, out Vec3 min, out Vec3 max, corners) || corners.Count == 0) return null;
            var surface = PlacementEngine.Surface.From(roots);
            if (surface == null) return null;

            Vec3 s = e.GetGlobalFrame().rotation.s;
            var ax = new Vec2(s.x, s.y);
            if (ax.Length < 1e-4f) ax = new Vec2(1f, 0f);
            ax.Normalize();
            var ay = new Vec2(-ax.y, ax.x);

            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            foreach (var c in corners)
            {
                float u = c.x * ax.x + c.y * ax.y, v = c.x * ay.x + c.y * ay.y;
                u0 = Math.Min(u0, u); u1 = Math.Max(u1, u); v0 = Math.Min(v0, v); v1 = Math.Max(v1, v);
            }
            float cu = (u0 + u1) * 0.5f, cv = (v0 + v1) * 0.5f;
            var a = new Area
            {
                Center = new Vec3(ax.x * cu + ay.x * cv, ax.y * cu + ay.y * cv, max.z),
                Ax = ax, Ay = ay, Hu = (u1 - u0) * 0.5f, Hv = (v1 - v0) * 0.5f,
                Height = max.z - min.z, Surface = surface, Name = e.Name
            };
            if (a.Hv > a.Hu) { var t = a.Ax; a.Ax = a.Ay; a.Ay = new Vec2(-t.x, -t.y); float h = a.Hu; a.Hu = a.Hv; a.Hv = h; }
            return a;
        }

        // The flat parts of a piece, found by looking down through its mesh on a grid: every
        // height that turns up under a good share of the grid is a shelf.
        private static List<Area> LevelsOf(Area a, string mode)
        {
            var result = new List<Area>();
            try
            {
                const int nu = 30, nv = 14;
                var zs = new List<float>(); var us = new List<float>(); var vs = new List<float>(); var clear = new List<float>();
                for (int i = 0; i < nu; i++)
                    for (int j = 0; j < nv; j++)
                    {
                        float u = (-1f + 2f * (i + 0.5f) / nu) * a.Hu, v = (-1f + 2f * (j + 0.5f) / nv) * a.Hv;
                        float x = a.Center.x + a.Ax.x * u + a.Ay.x * v, y = a.Center.y + a.Ax.y * u + a.Ay.y * v;
                        float from = a.Center.z + 0.05f, above = float.PositiveInfinity;
                        for (int k = 0; k < 14; k++)
                        {
                            if (!a.Surface.MeshTopBelow(x, y, from, out float z)) break;
                            // Both faces of a board turn up; one within 6 cm of the last is the same board.
                            if (above - z > 0.12f) { zs.Add(z); us.Add(u); vs.Add(v); clear.Add(above - z); above = z; }
                            from = z - 0.09f;
                        }
                    }
                if (zs.Count == 0) { result.Add(a); return result; }

                var order = Enumerable.Range(0, zs.Count).OrderByDescending(i => zs[i]).ToList();
                var groups = new List<List<int>>();
                foreach (int i in order)
                {
                    if (groups.Count == 0 || zs[groups[groups.Count - 1][0]] - zs[i] > 0.05f) groups.Add(new List<int>());
                    groups[groups.Count - 1].Add(i);
                }
                int need = Math.Max(12, (int)(nu * nv * 0.10f));
                float du = a.Hu / nu, dv = a.Hv / nv;
                var found = new List<KeyValuePair<int, Area>>();
                foreach (var g in groups)
                {
                    if (g.Count < need) continue;
                    var cl = g.Select(i => clear[i]).OrderBy(c => c).ToList();
                    float free = cl[cl.Count / 4];           // most of the shelf has at least this much room
                    if (free < 0.14f) continue;
                    if (g.Select(i => zs[i]).Max() < a.Center.z - a.Height + 0.06f) continue;   // the floor under the piece
                    float z = g.Select(i => zs[i]).OrderBy(c => c).ElementAt(g.Count / 2);
                    float u0 = g.Min(i => us[i]) - du, u1 = g.Max(i => us[i]) + du, v0 = g.Min(i => vs[i]) - dv, v1 = g.Max(i => vs[i]) + dv;
                    float cu = (u0 + u1) * 0.5f, cv = (v0 + v1) * 0.5f;
                    found.Add(new KeyValuePair<int, Area>(g.Count, new Area
                    {
                        Center = new Vec3(a.Center.x + a.Ax.x * cu + a.Ay.x * cv, a.Center.y + a.Ax.y * cu + a.Ay.y * cv, z),
                        Ax = a.Ax, Ay = a.Ay, Hu = (u1 - u0) * 0.5f, Hv = (v1 - v0) * 0.5f, Height = a.Height,
                        Surface = a.Surface, Name = a.Name, Level = z, Clear = free
                    }));
                }
                if (found.Count == 0) { result.Add(a); return result; }
                if (string.Equals(mode, "main", StringComparison.OrdinalIgnoreCase))
                {
                    var roomy = found.Where(f => f.Value.Clear > 0.3f).ToList();
                    result.Add((roomy.Count > 0 ? roomy : found).OrderByDescending(f => f.Key).First().Value);
                    return result;
                }
                // Planks of one shelf at slightly different heights are one shelf: keep the biggest.
                var kept = new List<KeyValuePair<int, Area>>();
                foreach (var f in found.OrderByDescending(f => f.Key))
                    if (!kept.Any(k => Math.Abs(k.Value.Level - f.Value.Level) < 0.2f)) kept.Add(f);
                found = kept.OrderByDescending(f => f.Value.Level).ToList();
                var levels = found.Select(f => f.Value).ToList();
                if (levels.Count >= 2 && float.IsPositiveInfinity(levels[0].Clear)) levels.RemoveAt(0);   // the roof
                result.AddRange(levels);
            }
            catch (Exception ex) { MaterialSwapTool.Log.Warn("[Decor] could not find the shelves: " + ex.Message); result.Clear(); result.Add(a); }
            return result;
        }

        private static void AddAreas(List<Area> areas, Area a, DecorSet set)
        {
            if (string.IsNullOrEmpty(set.Levels)) { areas.Add(a); return; }
            if (string.Equals(set.Levels, "main", StringComparison.OrdinalIgnoreCase)) { a.Bed = true; areas.Add(a); return; }
            areas.AddRange(LevelsOf(a, set.Levels));
        }

        private static readonly List<GameEntity> LastSpawned = new List<GameEntity>();

        private static Area GroundArea(Scene scene, DecorSet set)
        {
            MatrixFrame cam = scene.LastFinalRenderCameraFrame;
            Vec3 look = -cam.rotation.u;
            if (look.Length < 1e-5f) return null;
            look.Normalize();
            Vec3 point = cam.origin + look * 5f;
            try
            {
                if (scene.RayCastForClosestEntityOrTerrain(cam.origin + look * 0.5f, cam.origin + look * 80f, out float _, out Vec3 hit, out WeakGameEntity _, 0.02f)
                    && !float.IsNaN(hit.x))
                    point = hit;
            }
            catch { }
            var ax = new Vec2(cam.rotation.s.x, cam.rotation.s.y);
            if (ax.Length < 1e-4f) ax = new Vec2(1f, 0f);
            ax.Normalize();
            float len = set.Ground != null && set.Ground.Length > 0 ? set.Ground[0] : 2f;
            float wid = set.Ground != null && set.Ground.Length > 1 ? set.Ground[1] : len;
            return new Area { Center = point, Ax = ax, Ay = new Vec2(-ax.y, ax.x), Hu = Math.Max(len, wid) * 0.5f, Hv = Math.Min(len, wid) * 0.5f, Name = "ground" };
        }

        private static bool GroundAt(Scene scene, float x, float y, float zFrom, out float z)
        {
            z = 0f;
            try
            {
                if (scene.RayCastForClosestEntityOrTerrain(new Vec3(x, y, zFrom), new Vec3(x, y, zFrom - 60f), out float _, out Vec3 hit, out WeakGameEntity _, 0.02f)
                    && !float.IsNaN(hit.z))
                { z = hit.z; return true; }
            }
            catch { }
            return false;
        }

        private static bool HeightAt(Scene scene, Area a, float x, float y, out float z)
        {
            if (a.Surface != null && a.Bed) return a.Surface.MeshTopBelow(x, y, a.Center.z + 0.05f, out z);
            if (a.Surface != null && !float.IsNaN(a.Level))
            {
                if (!a.Surface.MeshTopBelow(x, y, a.Level + 0.08f, out z)) return false;
                return Math.Abs(z - a.Level) < 0.08f;
            }
            if (a.Surface != null)
            {
                if (!a.Surface.TopAt(x, y, out z)) return false;
                // The top only: not a bench or a shelf far below it.
                return a.AnyHeight || z >= a.Center.z - Math.Max(0.12f, a.Height * 0.3f);
            }
            return GroundAt(scene, x, y, a.Center.z + 3f, out z);
        }

        // ---------- placing ----------

        private sealed class Spot { public float X, Y, R, Top, H; }

        private sealed class Run
        {
            public Scene Scene; public Area A; public Random Rng; public GameEntity Holder;
            public readonly List<Spot> Spots = new List<Spot>();
            public GameEntity LastE; public Vec3 LastMin, LastMax;   // the item PlaceOne made last, and its box
            public int Placed, Skipped; public float MaxTop = float.NegativeInfinity;
            public float BedZ = float.NaN;   // top of the straw bedding in a crate (NaN: none)
        }

        private static float Rand(Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
        private static float Rad(float deg) => deg * (float)(Math.PI / 180.0);

        public static string Place(DecorSet set, float density, IList<GameEntity> selection)
        {
            Scene scene = LiveScene.Current;
            if (scene == null) return "No scene is open.";
            if (set == null) return "Pick a set first.";
            var areas = new List<Area>();
            var chosen = (selection ?? new List<GameEntity>()).Where(e => e != null && e.Pointer != UIntPtr.Zero && !IsOurs(e)).ToList();
            int unusable = 0;
            foreach (var e in chosen)
            {
                var a = AreaOf(e);
                if (a == null || a.Hu < 0.05f) { unusable++; continue; }
                AddAreas(areas, a, set);
            }
            LastSpawned.Clear();
            if (chosen.Count == 0)
            {
                var g = GroundArea(scene, set);
                if (g == null) return "Could not work out where the camera is looking.";
                GameEntity made = null;
                if (set.Spawn != null && set.Spawn.Count > 0)
                {
                    var rng0 = new Random();
                    Mat3 rot = Mat3.Identity;
                    rot.RotateAboutUp(g.Yaw + (float)(Math.PI / 2.0));
                    Vec3 at = g.Center;
                    if (GroundAt(scene, at.x, at.y, at.z + 3f, out float gz)) at.z = gz;
                    made = Make(scene, set.Spawn[rng0.Next(set.Spawn.Count)], new MatrixFrame(rot, at), "upright", rng0, out _);
                    if (made != null)
                    {
                        try { EditorFrameSync.Sync(made); } catch { }
                        LastSpawned.Add(made);
                        var a = AreaOf(made);
                        if (a != null) { AddAreas(areas, a, set); }
                    }
                }
                if (made == null) areas.Add(g);
            }
            if (areas.Count == 0) return "None of the selected pieces has a shape to put things on.";
            string msg = PlaceOn(scene, set, density, areas);
            if (unusable > 0) msg += $" {unusable} selected piece(s) had no usable shape.";
            return msg;
        }

        private static bool IsOurs(GameEntity e)
        {
            for (var p = e; p != null; p = p.Parent)
                if ((p.Name ?? "").StartsWith("decor_", StringComparison.Ordinal)) return true;
            return false;
        }

        private static string PlaceOn(Scene scene, DecorSet set, float density, List<Area> areas)
        {
            LastHolders.Clear();
            _lastAreas = areas; _lastSet = set; _lastDensity = density;
            var rng = new Random();
            int placed = 0, skipped = 0;
            foreach (var a in areas)
            {
                a.AnyHeight = set.AnyHeight;
                GameEntity holder = null;
                try
                {
                    holder = GameEntity.CreateEmpty(scene, true, false, true);
                    if (holder == null) continue;
                    holder.Name = "decor_" + set.Id;
                    var hf = MatrixFrame.Identity;
                    hf.origin = a.Center;
                    holder.SetGlobalFrame(in hf, true);
                    var run = new Run { Scene = scene, A = a, Rng = rng, Holder = holder };
                    foreach (var g in set.Groups)
                    {
                        if (g == null || g.Items == null || g.Items.Count == 0) continue;
                        if (g.Chance < 1f && rng.NextDouble() > g.Chance) continue;
                        try { PlaceGroup(run, g, density); }
                        catch (Exception ex) { MaterialSwapTool.Log.Warn($"[Decor] group '{g.Layout}' of '{set.Id}' failed: {ex.Message}"); }
                    }
                    placed += run.Placed; skipped += run.Skipped;
                    if (run.Placed == 0) { try { holder.Remove(0); } catch { } continue; }
                    try { EditorFrameSync.Sync(holder); } catch { }
                    LastHolders.Add(holder);
                }
                catch (Exception ex)
                {
                    MaterialSwapTool.Log.Warn("[Decor] area failed: " + ex);
                    try { holder?.Remove(0); } catch { }
                }
            }
            try { MBEditor.UpdateSceneTree(true); } catch { }
            string where = areas.Count == 1 ? (areas[0].Surface == null ? "on the ground where the camera looks" : $"on '{areas[0].Name}'") : $"on {areas.Count} pieces";
            string msg = placed == 0
                ? $"{set.Name}: nothing fitted {where}. Try a bigger surface or a lower density."
                : $"{set.Name}: placed {placed} item(s) {where}. Re-roll tries another arrangement; save the scene to keep it.";
            if (skipped > 0 && placed > 0) msg += $" {skipped} did not fit.";
            if (Missing.Count > 0) msg += $" {Missing.Count} prefab name(s) in the sets file do not exist (see tool.log).";
            MaterialSwapTool.Log.Info("[Decor] " + msg);
            return msg;
        }

        // For tests: where the last arrangement's holders are and how many items each has.
        public static readonly List<string> FloorDebug = new List<string>();

        public static string LastInfo()
        {
            var lines = new List<string>(FloorDebug);
            FloorDebug.Clear();
            foreach (var e in LastSpawned)
                try { lines.Add($"spawned {e.Name} {e.GetGlobalFrame().origin}"); } catch { }
            foreach (var h in LastHolders)
                try
                {
                    lines.Add($"holder {h.Name} {h.GetGlobalFrame().origin} children {h.GetChildren().Count()}");
                    foreach (var c in h.GetChildren().Take(14)) lines.Add($"  - {c.Name} {c.GetGlobalFrame().origin}");
                }
                catch { }
            return string.Join("\n", lines);
        }

        public static string Undo(bool keepSpawned = false)
        {
            int n = 0;
            foreach (var h in LastHolders)
                try { if (h != null && h.Pointer != UIntPtr.Zero) { h.Remove(0); n++; } } catch { }
            LastHolders.Clear();
            if (!keepSpawned)
            {
                foreach (var e in LastSpawned)
                    try { if (e != null && e.Pointer != UIntPtr.Zero) { e.Remove(0); n++; } } catch { }
                LastSpawned.Clear();
            }
            try { MBEditor.UpdateSceneTree(true); } catch { }
            return n == 0 ? "Nothing to remove." : $"Removed the last arrangement ({n} holder(s)).";
        }

        public static string Reroll(float density)
        {
            if (_lastSet == null || _lastAreas == null) return "Place a set first.";
            Scene scene = LiveScene.Current;
            if (scene == null) return "No scene is open.";
            Undo(true);
            return PlaceOn(scene, _lastSet, density, _lastAreas);
        }

        private static void PlaceGroup(Run run, DecorGroup g, float density)
        {
            Area a = run.A;
            string layout = (g.Layout ?? "scatter").ToLowerInvariant();

            if (layout == "settings" || layout == "seats")
            {
                PlaceSeats(run, g, layout == "seats", density);
                return;
            }
            if (layout == "shelfrow") { PlaceShelfRow(run, g, density); return; }
            if (layout == "lid") { PlaceLid(run, g); return; }
            if (layout == "bedding") { PlaceBedding(run, g); return; }
            if (layout == "fill") { PlaceFill(run, g, density); return; }

            float lo = g.Count != null && g.Count.Length > 0 ? g.Count[0] : 1f;
            float hi = g.Count != null && g.Count.Length > 1 ? g.Count[1] : lo;
            int n = (int)Math.Round(Rand(run.Rng, lo, hi) * density);
            if (lo >= 1f && n < 1) n = 1;
            if (n <= 0) return;

            int cols = 1, rows = 1;
            if (layout == "grid")
            {
                cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(n * a.Hu / Math.Max(0.05f, a.Hv))));
                rows = Math.Max(1, (int)Math.Ceiling(n / (float)cols));
            }
            float phase = Rand(run.Rng, 0f, 6.283f);
            // On a table top the middle of an item stays inside the inner 85 percent of the top
            // (owner's rule, 2027-01-01): nothing is centred near the edge. PlaceOne then also
            // checks that the top is really there under the item.
            float edge = IsTop(a) ? 0.85f : 1f;

            // A row or ring never holds more than fit side by side.
            if (layout == "row" || layout == "ring")
            {
                var d0 = ProbeDims(run, g.Items[0]);
                if (d0 != null)
                {
                    string r0 = (g.Yaw ?? (layout == "ring" ? "in" : "along")).ToLowerInvariant();
                    float sc = g.Scale != null && g.Scale.Length > 1 ? g.Scale[1] : 1f;
                    float lo0 = Math.Min(d0[0], d0[1]) * sc, hi0 = Math.Max(d0[0], d0[1]) * sc;
                    if (layout == "row")
                    {
                        float extent = (r0 == "longalong" || r0 == "random") ? hi0 : lo0;
                        n = Math.Min(n, Math.Max(1, (int)Math.Floor(a.Hu * 2f * 0.98f / Math.Max(0.05f, extent))));
                    }
                    else
                    {
                        float radius = (g.Offset > 0f ? g.Offset : 0.75f) * Math.Min(a.Hu, a.Hv);
                        n = Math.Min(n, Math.Max(1, (int)Math.Floor(6.2832f * radius / Math.Max(0.05f, lo0 * 1.05f))));
                    }
                }
            }

            for (int i = 0; i < n; i++)
            {
                bool packed = layout == "scatter" || layout == "stuck" || layout == "flat";
                int tries = packed ? (a.Bed ? 70 : 24) : 1;
                string spec = g.Items[run.Rng.Next(g.Items.Count)];
                string pose = layout == "stuck" ? "stuck" : layout == "flat" ? "flat" : (layout == "lean" || layout == "tripod") ? "lean" : "upright";

                float u = 0f, v = 0f, yaw, tilt = 0f;
                switch (layout)
                {
                    case "center":
                        u = Rand(run.Rng, -0.04f, 0.04f); v = Rand(run.Rng, -0.04f, 0.04f); break;
                    case "row":
                    case "lean":
                        u = (-1f + 2f * (i + 0.5f) / n) * a.Hu * (layout == "row" ? edge : 0.92f) + Rand(run.Rng, -0.03f, 0.03f);
                        v = g.Offset * a.Hv; break;
                    case "grid":
                        u = (-1f + 2f * ((i % cols) + 0.5f) / cols) * a.Hu * Math.Min(0.95f, edge + 0.05f) + Rand(run.Rng, -0.03f, 0.03f);
                        v = (-1f + 2f * ((i / cols) + 0.5f) / rows) * a.Hv * Math.Min(0.95f, edge + 0.05f) + Rand(run.Rng, -0.03f, 0.03f); break;
                    case "ring":
                    case "tripod":
                        {
                            float radius = layout == "tripod" ? (g.Offset > 0f ? g.Offset : 0.45f) : (g.Offset > 0f ? g.Offset : 0.75f) * Math.Min(a.Hu, a.Hv);
                            float ang = phase + 6.2832f * i / n;
                            u = radius * (float)Math.Cos(ang); v = radius * (float)Math.Sin(ang); break;
                        }
                }

                // Direction the item faces, as a yaw about the vertical.
                float areaYaw = a.Yaw;
                string rule = g.Yaw ?? (packed || layout == "center" ? "random" : (layout == "ring" || layout == "tripod") ? "in" : "along");
                float jitter = g.YawJitter >= 0f ? g.YawJitter : (rule == "random" ? 0f : 6f);

                bool ok = false;
                float[] dims = rule.StartsWith("long", StringComparison.OrdinalIgnoreCase) ? ProbeDims(run, spec) : null;
                for (int t = 0; t < tries && !ok; t++)
                {
                    if (packed) { u = Rand(run.Rng, -a.Hu, a.Hu) * edge; v = Rand(run.Rng, -a.Hv, a.Hv) * edge; }
                    yaw = YawFor(rule, areaYaw, u, v, a, run.Rng, dims) + Rad(g.YawOffset) + Rad(Rand(run.Rng, -jitter, jitter));
                    if (pose == "lean") tilt = layout == "tripod" ? -1f : Rad(g.Tilt > 0f ? g.Tilt : 10f);
                    else if (pose == "stuck") tilt = Rad(Rand(run.Rng, 0f, g.Tilt > 0f ? g.Tilt : 18f));
                    float scale = g.Scale != null && g.Scale.Length > 1 ? Rand(run.Rng, g.Scale[0], g.Scale[1]) : 1f;
                    scale = FitScale(run, spec, pose, scale);
                    if (scale < 0f) break;

                    float overlap = g.Overlap;
                    ok = PlaceOne(run, spec, u, v, yaw, pose, tilt, scale, g.Sink, packed || layout == "grid", overlap, float.NaN, out Spot spot);
                    if (!ok && !packed) break;
                    if (ok && g.Stack > 0f)
                    {
                        int level = 0;
                        while (level < 2 && spot.Top - run.A.Center.z < 1.2f && run.Rng.NextDouble() < g.Stack)
                        {
                            string more = g.Items[run.Rng.Next(g.Items.Count)];
                            if (!PlaceOne(run, more, u + Rand(run.Rng, -0.03f, 0.03f), v + Rand(run.Rng, -0.03f, 0.03f),
                                          yaw + Rad(Rand(run.Rng, -25f, 25f)), pose, tilt, scale, 0f, false, 1f, spot.Top, out Spot upper)) break;
                            spot = upper; level++;
                        }
                    }
                }
                if (!ok) run.Skipped++;
            }
        }

        // The lid of an open crate, taken off: leaning against its side, lying on the floor
        // beside it, or pushed half way across the top. One lid, sized to the crate.
        private static void PlaceLid(Run run, DecorGroup g)
        {
            Area a = run.A;
            if (a.Surface == null || g.Items.Count == 0) return;
            string spec = g.Items[run.Rng.Next(g.Items.Count)];
            foreach (var it in g.Items)
            {
                string stem = it.Replace("_lid", "");
                if (!string.IsNullOrEmpty(a.Name) && a.Name.IndexOf(stem, StringComparison.OrdinalIgnoreCase) >= 0) { spec = it; break; }
            }
            var d = ProbeDims(run, spec);
            if (d == null) { run.Skipped++; return; }
            bool longIsX = d[0] >= d[1];
            float lidLong = Math.Max(d[0], d[1]);
            float scale = Math.Max(0.5f, Math.Min(2f, a.Hu * 2f / Math.Max(0.05f, lidLong)));
            if (Math.Abs(scale - 1f) < 0.12f) scale = 1f;

            bool heaped = false;
            foreach (var sp in run.Spots) if (sp.Top > a.Center.z - 0.02f) heaped = true;
            if (run.MaxTop > a.Center.z - 0.02f) heaped = true;
            double pick = run.Rng.NextDouble();
            int sign = run.Rng.Next(2) == 0 ? -1 : 1;
            bool ok;
            if (pick < 0.2 && !heaped)
            {
                // Pushed aside on top, so the crate is half open.
                float u = sign * a.Hu * Rand(run.Rng, 0.3f, 0.55f), v = Rand(run.Rng, -0.04f, 0.04f);
                float yaw = a.Yaw + (longIsX ? (float)(Math.PI / 2.0) : 0f) + Rad(Rand(run.Rng, -14f, 14f));
                ok = PlaceOne(run, spec, u, v, yaw, "upright", 0f, scale, 0f, false, 1f, a.Center.z, out _);
            }
            else
            {
                bool lean = pick < 0.65;
                // Leaning: the lid's short side stands up when it can (against a long side of the
                // crate), else it stands on end against a short side.
                bool end = lean ? !longIsX : run.Rng.Next(3) == 0;
                float ou = end ? sign : 0f, ov = end ? 0f : sign;
                float half = end ? a.Hu : a.Hv;
                float dx = a.Ax.x * ou + a.Ay.x * ov, dy = a.Ax.y * ou + a.Ay.y * ov;
                float yawOut = (float)Math.Atan2(dy, dx) - (float)(Math.PI / 2.0);
                if (lean)
                {
                    float tilt = Rad(g.Tilt > 0f ? g.Tilt : 68f);
                    float depth = d[1] * scale * (float)Math.Cos(tilt) + d[2] * scale * (float)Math.Sin(tilt);
                    float dist = half + depth * 0.5f + 0.015f;
                    ok = PlaceOne(run, spec, ou * dist, ov * dist, yawOut + Rad(g.YawOffset) + Rad(Rand(run.Rng, -3f, 3f)), "lean", tilt, scale, 0f, false, 1f, float.NegativeInfinity, out _);
                }
                else
                {
                    float dist = half + lidLong * scale * 0.5f + Rand(run.Rng, 0.04f, 0.22f);
                    ok = PlaceOne(run, spec, ou * dist, ov * dist, Rand(run.Rng, 0f, 6.2832f), "upright", 0f, scale, 0f, false, 1f, float.NegativeInfinity, out _);
                }
            }
            if (!ok) run.Skipped++;
        }

        // Things standing side by side along a shelf, touching or nearly: books, bottles, jars.
        private static void PlaceShelfRow(Run run, DecorGroup g, float density)
        {
            Area a = run.A;
            float lo = g.Count != null && g.Count.Length > 0 ? g.Count[0] : 99f;
            float hi = g.Count != null && g.Count.Length > 1 ? g.Count[1] : lo;
            int n = Math.Max(1, (int)Math.Round(Rand(run.Rng, lo, hi) * density));
            float span = a.Hu * 2f - 0.04f;
            float use = span * Math.Min(1f, Math.Max(0.1f, g.Fill * Math.Min(1f, density)));
            bool fromLeft = run.Rng.Next(2) == 0;
            float slack = span - use;
            float cursor = -a.Hu + 0.02f + (g.Ends ? slack * 0.5f : (fromLeft ? 0f : slack));
            float end = cursor + use;
            string pose = string.Equals(g.Pose, "stand", StringComparison.OrdinalIgnoreCase) ? "stand" : "upright";
            float g0 = g.Gap != null && g.Gap.Length > 0 ? g.Gap[0] : 0f, g1 = g.Gap != null && g.Gap.Length > 1 ? g.Gap[1] : g0;
            float jitter = g.YawJitter >= 0f ? g.YawJitter : 3f;
            int fails = 0;
            for (int i = 0; i < n && cursor < end - 0.02f && fails < 6; )
            {
                string spec = g.Items[run.Rng.Next(g.Items.Count)];
                float yaw = YawFor(g.Yaw ?? "along", a.Yaw, 0f, 0f, a, run.Rng, ProbeDims(run, spec)) + Rad(g.YawOffset) + Rad(Rand(run.Rng, -jitter, jitter));
                float scale = g.Scale != null && g.Scale.Length > 1 ? Rand(run.Rng, g.Scale[0], g.Scale[1]) : 1f;
                scale = FitScale(run, spec, pose, scale);
                if (scale < 0f) { fails++; continue; }
                float u0 = Math.Min(cursor + 0.06f, a.Hu - 0.03f), v0 = g.Offset * a.Hv;
                if (!PlaceOne(run, spec, u0, v0, yaw, pose, 0f, scale, g.Sink, false, 1f, float.NaN, out Spot sp) || run.LastE == null) { fails++; cursor += 0.03f; continue; }
                float dx = run.LastMax.x - run.LastMin.x, dy = run.LastMax.y - run.LastMin.y;
                float hu = 0.5f * (Math.Abs(a.Ax.x) * dx + Math.Abs(a.Ax.y) * dy), hv = 0.5f * (Math.Abs(a.Ay.x) * dx + Math.Abs(a.Ay.y) * dy);
                // Its real extent along and across the shelf, from the corners of its parts.
                var cs = new List<Vec3>();
                if (PlacementEngine.Measure(new[] { run.LastE }, out Vec3 _, out Vec3 _, cs) && cs.Count > 0)
                {
                    float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                    foreach (var c in cs)
                    {
                        float pu = c.x * a.Ax.x + c.y * a.Ax.y, pv = c.x * a.Ay.x + c.y * a.Ay.y;
                        a0 = Math.Min(a0, pu); a1 = Math.Max(a1, pu); b0 = Math.Min(b0, pv); b1 = Math.Max(b1, pv);
                    }
                    hu = (a1 - a0) * 0.5f; hv = (b1 - b0) * 0.5f;
                    // where its middle really is along the shelf, relative to where it was asked to go
                    float mid = (a0 + a1) * 0.5f - (a.Center.x * a.Ax.x + a.Center.y * a.Ax.y);
                    u0 = mid;
                }
                if (cursor + 2f * hu > end + 0.01f || hv > a.Hv * 1.2f)
                {
                    Kill(run.LastE); run.Placed--; fails++;
                    if (sp != null) run.Spots.Remove(sp);
                    continue;
                }
                float shift = cursor + hu - u0;
                try
                {
                    MatrixFrame f = run.LastE.GetGlobalFrame();
                    f.origin.x += a.Ax.x * shift; f.origin.y += a.Ax.y * shift;
                    run.LastE.SetGlobalFrame(in f, true);
                    if (sp != null) { sp.X += a.Ax.x * shift; sp.Y += a.Ax.y * shift; sp.R = Math.Max(hu, hv); }
                }
                catch { }
                cursor += 2f * hu + Rand(run.Rng, g0, g1);
                i++; fails = 0;
            }
        }

        private static float YawFor(string rule, float areaYaw, float u, float v, Area a, Random rng, float[] dims = null)
        {
            switch ((rule ?? "random").ToLowerInvariant())
            {
                case "longalong":
                case "longacross":
                    {
                        // Turn the item so its longer side runs along (or across) the area.
                        bool longIsY = dims == null || dims[1] >= dims[0];
                        float yaw = areaYaw + (longIsY ? 0f : (float)(Math.PI / 2.0)) + (rng.Next(2) == 0 ? 0f : (float)Math.PI);
                        return rule.Equals("longalong", StringComparison.OrdinalIgnoreCase) ? yaw : yaw + (float)(Math.PI / 2.0);
                    }
                case "random": return Rand(rng, 0f, 6.2832f);
                case "along": return areaYaw + (rng.Next(2) == 0 ? 0f : (float)Math.PI);
                case "across": return areaYaw + (float)(Math.PI / 2.0);
                case "out":
                case "in":
                    {
                        // World direction from the middle of the area to this spot.
                        float dx = a.Ax.x * u + a.Ay.x * v, dy = a.Ax.y * u + a.Ay.y * v;
                        if (Math.Abs(dx) + Math.Abs(dy) < 1e-4f) return areaYaw;
                        float yawOut = (float)Math.Atan2(dy, dx) - (float)(Math.PI / 2.0);   // forward (+Y) points away from the middle
                        return rule.Equals("out", StringComparison.OrdinalIgnoreCase) ? yawOut : yawOut + (float)Math.PI;
                    }
                default:
                    return float.TryParse(rule, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float deg)
                        ? areaYaw + Rad(deg) : areaYaw;
            }
        }

        // Place settings (on the top, just inside the long edges) or seats (on the floor, just
        // outside them, facing in).
        private static void PlaceSeats(Run run, DecorGroup g, bool seats, float density)
        {
            Area a = run.A;
            float spacing = Math.Max(0.3f, g.Spacing);
            var places = new List<float[]>();    // u, v, side direction (as yaw facing outward)
            int along = Math.Max(1, (int)Math.Floor(a.Hu * 2f / spacing));
            for (int side = -1; side <= 1; side += 2)
                for (int j = 0; j < along; j++)
                    places.Add(new[] { (-1f + 2f * (j + 0.5f) / along) * a.Hu, side, 0f });
            if (g.Ends && a.Hv * 2f >= spacing * 0.8f)
                for (int side = -1; side <= 1; side += 2)
                    places.Add(new[] { side, 0f, 1f });   // marks an end place

            float fill = Math.Min(1f, g.Fill * density);
            foreach (var p in places)
            {
                if (run.Rng.NextDouble() > fill) continue;
                bool end = p[2] > 0.5f;
                // Outward unit direction in area coordinates.
                float ou = end ? p[0] : 0f, ov = end ? 0f : p[1];
                string spec = g.Items[run.Rng.Next(g.Items.Count)];
                float scale = g.Scale != null && g.Scale.Length > 1 ? Rand(run.Rng, g.Scale[0], g.Scale[1]) : 1f;

                // Measured first at the middle to learn its size, then moved to the edge.
                float probeR = ProbeRadius(run, spec, scale);
                if (probeR <= 0f) { run.Skipped++; continue; }
                float inset = seats ? -(probeR + 0.12f) : (probeR + 0.06f);
                float u = end ? ou * (a.Hu - inset) : p[0];
                float v = end ? 0f : ov * (a.Hv - inset);

                float dx = a.Ax.x * ou + a.Ay.x * ov, dy = a.Ax.y * ou + a.Ay.y * ov;
                float yawOut = (float)Math.Atan2(dy, dx) - (float)(Math.PI / 2.0);
                float yaw = (seats ? yawOut + (float)Math.PI : yawOut) + Rad(g.YawOffset) + Rad(Rand(run.Rng, -5f, 5f));
                var sd = ProbeDims(run, spec);
                // A long thing (a bench) lies along the edge whatever way it was modelled.
                if (sd != null && sd[1] > sd[0] * 1.5f) yaw += (float)(Math.PI / 2.0);
                if (g.Yaw == "random") yaw = Rand(run.Rng, 0f, 6.2832f);

                Spot spot = null;
                bool placed = false;
                // A place setting that would hang over the edge is tried further in.
                for (int step = 0; step < (seats ? 1 : 4) && !placed; step++)
                {
                    float more = inset + 0.07f * step;
                    float uu = end ? ou * (a.Hu - more) : p[0], vv = end ? 0f : ov * (a.Hv - more);
                    placed = PlaceOne(run, spec, uu, vv, yaw, "upright", 0f, scale, g.Sink, false, 1f, seats ? float.NegativeInfinity : float.NaN, out spot);
                    if (placed) { u = uu; v = vv; }
                }
                if (!placed) { run.Skipped++; continue; }

                foreach (var c in g.With ?? new List<DecorCompanion>())
                {
                    if (c?.Items == null || c.Items.Count == 0 || run.Rng.NextDouble() > c.Chance) continue;
                    // du runs along the edge (to the right when facing the table), dv toward the middle.
                    float ru = end ? 0f : -ov, rv = end ? ou : 0f;
                    // du is measured from the rim of the main item, so a cup never sits inside a plate.
                    float du = c.OnTop || Math.Abs(c.Du) < 1e-4f ? c.Du : Math.Sign(c.Du) * (probeR + Math.Abs(c.Du));
                    float cu = u + ru * du - ou * c.Dv, cv = v + rv * du - ov * c.Dv;
                    float cyaw = c.Yaw == "random" ? Rand(run.Rng, 0f, 6.2832f) : yaw;
                    PlaceOne(run, c.Items[run.Rng.Next(c.Items.Count)], cu, cv, cyaw, "upright", 0f, 1f, 0f, false, 1f, c.OnTop ? spot.Top : float.NaN, out _);
                }
            }
        }

        // Size of an item as it comes (no rotation): x and y extent. Measured once per name.
        private static readonly Dictionary<string, float[]> DimCache = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase);

        private static float[] ProbeDims(Run run, string spec)
        {
            if (spec.StartsWith("weapon:", StringComparison.OrdinalIgnoreCase)) return new[] { 0.16f, 0.16f, 1f };
            if (DimCache.TryGetValue(spec, out float[] d)) return d;
            GameEntity e = Make(run.Scene, spec, new MatrixFrame(Mat3.Identity, run.A.Center + new Vec3(0f, 0f, 2f)), "upright", run.Rng, out _);
            if (e == null) return null;
            d = new[] { 0.3f, 0.3f, 0.3f };
            if (PlacementEngine.Measure(new[] { e }, out Vec3 min, out Vec3 max)) d = new[] { Math.Max(0.01f, max.x - min.x), Math.Max(0.01f, max.y - min.y), Math.Max(0.01f, max.z - min.z) };
            try { e.Remove(0); } catch { }
            DimCache[spec] = d;
            return d;
        }

        // On a shelf: the size at which the item still fits under the shelf above (things are
        // shrunk to at most half size; below that the item is left out: -1).
        private static float FitScale(Run run, string spec, string pose, float scale)
        {
            Area a = run.A;
            if (float.IsNaN(a.Level) || float.IsPositiveInfinity(a.Clear) || spec.StartsWith("weapon:", StringComparison.OrdinalIgnoreCase)) return scale;
            var d = ProbeDims(run, spec);
            if (d == null) return scale;
            float h = (pose == "stand" ? d[1] : d[2]) * scale, room = a.Clear - 0.03f;
            if (h <= room) return scale;
            float s = scale * room / h;
            return s < 0.5f ? -1f : s;
        }

        private static float ProbeRadius(Run run, string spec, float scale)
        {
            var d = ProbeDims(run, spec);
            return d == null ? 0f : 0.5f * Math.Min(d[0], d[1]) * scale;
        }

        private static GameEntity Make(Scene scene, string spec, MatrixFrame frame, string pose, Random rng, out float weaponBottom)
        {
            weaponBottom = 0f;
            if (spec.StartsWith("weapon:", StringComparison.OrdinalIgnoreCase))
            {
                var preset = WeaponAssembler.RandomPreset(spec.Substring(7).Trim(), rng);
                if (preset == null) { NoteMissing(spec); return null; }
                return WeaponAssembler.BuildAt(scene, preset, frame, out _, out weaponBottom);
            }
            if (Missing.Contains(spec)) return null;
            GameEntity e = null;
            try { e = GameEntity.Instantiate(scene, spec, frame, true); } catch { }
            if (e == null) NoteMissing(spec);
            return e;
        }

        private static void NoteMissing(string spec)
        {
            if (Missing.Add(spec)) MaterialSwapTool.Log.Warn($"[Decor] '{spec}' could not be created (no prefab or weapon by that name).");
        }

        // Creates one item and puts it at (u, v) of the area. zOverride: NaN = on the area's own
        // surface, -infinity = on the floor below (seats), a number = exactly at that height.
        private static bool PlaceOne(Run run, string spec, float u, float v, float yaw, string pose, float tilt, float scale,
                                     float sink, bool packed, float overlap, float zOverride, out Spot spot)
        {
            spot = null;
            run.LastE = null;
            Area a = run.A;
            float x = a.Center.x + a.Ax.x * u + a.Ay.x * v, y = a.Center.y + a.Ax.y * u + a.Ay.y * v;

            Mat3 rot = Mat3.Identity;
            rot.RotateAboutUp(yaw);
            bool weapon = spec.StartsWith("weapon:", StringComparison.OrdinalIgnoreCase);
            if (pose == "flat" && weapon) rot.RotateAboutSide((float)(Math.PI / 2.0));
            else if (pose == "stuck" && weapon) { rot.RotateAboutSide((float)Math.PI + tilt); }
            else if (pose == "stand") rot.RotateAboutSide((float)(Math.PI / 2.0));
            else if (pose == "upright" && !weapon && LayDown.Contains(spec))
            {
                // Over onto its broadest side: the thinner of its two flat sizes ends up vertical.
                var ld = ProbeDims(run, spec);
                if (ld != null && ld[0] < ld[1]) rot.RotateAboutForward((float)(Math.PI / 2.0));
                else rot.RotateAboutSide((float)(Math.PI / 2.0));
            }
            else if (pose == "lean")
            {
                if (tilt < 0f)
                {
                    // Tripod: lean toward the middle far enough for the tops to meet.
                    float radius = (float)Math.Sqrt(u * u + v * v);
                    tilt = (float)Math.Atan2(radius, 1.7f);
                }
                rot.RotateAboutSide(-tilt);     // tips the top toward the item's forward direction
            }
            if (!weapon && Math.Abs(scale - 1f) > 0.001f) rot.ApplyScaleLocal(new Vec3(scale, scale, scale));

            var frame = new MatrixFrame(rot, new Vec3(x, y, a.Center.z + 300f));   // far above, so looking for the ground under the spot cannot find the item itself
            GameEntity e = Make(run.Scene, spec, frame, pose, run.Rng, out float weaponBottom);
            if (e == null) return false;

            bool measured = PlacementEngine.Measure(new[] { e }, out Vec3 min, out Vec3 max);
            float r = measured ? 0.5f * Math.Max(max.x - min.x, max.y - min.y) * 0.85f : 0.1f;
            float minSide = measured ? 0.5f * Math.Min(max.x - min.x, max.y - min.y) : 0.1f;

            bool onFloor = float.IsNegativeInfinity(zOverride);
            if (packed)
            {
                // Must lie inside the area and clear of what is already there.
                if (Math.Abs(u) > a.Hu - minSide * 0.9f || Math.Abs(v) > a.Hv - minSide * 0.9f) { Kill(e); return false; }
                foreach (var s in run.Spots)
                {
                    float d = (float)Math.Sqrt((s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y));
                    if (d < (s.R + r) * (1f - overlap)) { Kill(e); return false; }
                }
            }
            else if (a.Surface != null && !onFloor && float.IsNaN(zOverride) && minSide > a.Hv * 1.25f) { Kill(e); return false; }   // far too big for this top

            float z;
            if (onFloor)
            {
                // The floor the piece stands on: what a ray from just under its top meets, if that
                // is near the piece's own underside; else the terrain there; else the underside.
                float under = a.Center.z - a.Height;
                bool hitOk = GroundAt(run.Scene, x, y, a.Center.z - 0.05f, out float hz);
                float tz = float.NaN;
                try { tz = run.Scene.GetTerrainHeight(new Vec2(x, y), true); } catch { }
                if (hitOk && hz <= a.Center.z && hz >= under - 2f) z = hz;
                else if (!float.IsNaN(tz) && tz <= a.Center.z && tz >= under - 2f) z = tz;
                else z = under;
                if (FloorDebug.Count < 4) FloorDebug.Add($"floor at ({x:0.00},{y:0.00}): ray {(hitOk ? hz.ToString("0.00") : "miss")} terrain {tz:0.00} underside {under:0.00} used {z:0.00}");
            }
            else if (!float.IsNaN(zOverride)) z = zOverride;
            else if (!HeightAt(run.Scene, a, x, y, out z))
            {
                if (a.Surface != null) { Kill(e); return false; }
                z = a.Center.z;
            }

            // On a cart bed the floor has to be there, and about level, under the whole item:
            // not a rail, a wheel or a shaft.
            if (a.Bed && float.IsNaN(zOverride))
            {
                float reach = Math.Max(0.08f, minSide * 0.75f);
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * 0.7854f;
                    if (!a.Surface.MeshTopBelow(x + reach * (float)Math.Cos(ang), y + reach * (float)Math.Sin(ang), a.Center.z + 0.05f, out float h)
                        || Math.Abs(h - z) > 0.16f) { Kill(e); return false; }
                }
                // And its four corners: a long thing (an axe, a scroll, a bolt of cloth) must not
                // reach through the side of a crate or over the rail of a cart.
                float hx, hy, sx = 1f, sy = 0f;
                var pd = (!weapon && pose == "upright" && !LayDown.Contains(spec)) ? ProbeDims(run, spec) : null;
                if (pd != null) { hx = pd[0] * scale * 0.5f + 0.02f; hy = pd[1] * scale * 0.5f + 0.02f; sx = (float)Math.Cos(yaw); sy = (float)Math.Sin(yaw); }
                else { hx = measured ? (max.x - min.x) * 0.5f + 0.02f : 0f; hy = measured ? (max.y - min.y) * 0.5f + 0.02f : 0f; }
                if (hx > reach || hy > reach)
                    for (int k = 0; k < 4; k++)
                    {
                        float a1 = (k & 1) == 0 ? -hx : hx, a2 = (k & 2) == 0 ? -hy : hy;
                        float cx = x + sx * a1 - sy * a2, cy = y + sy * a1 + sx * a2;
                        if (!a.Surface.MeshTopBelow(cx, cy, a.Center.z + 0.05f, out float h2) || Math.Abs(h2 - z) > 0.16f) { Kill(e); return false; }
                    }
            }

            // In a crate with straw bedding, things lie on the straw.
            if (a.Bed && float.IsNaN(zOverride) && !float.IsNaN(run.BedZ) && z < run.BedZ) z = run.BedZ;

            // On a top or a shelf the surface has to be there under most of the item, at the
            // same height: nothing half over the edge, nothing bridging a gap.
            if (measured && IsTop(a) && float.IsNaN(zOverride) && !onFloor && pose != "lean" && pose != "stuck")
            {
                float fx = (max.x - min.x) * 0.5f * 0.62f, fy = (max.y - min.y) * 0.5f * 0.62f;
                for (int k = 0; k < 4; k++)
                {
                    float px = x + ((k & 1) == 0 ? -fx : fx), py = y + ((k & 2) == 0 ? -fy : fy);
                    if (!HeightAt(run.Scene, a, px, py, out float h) || Math.Abs(h - z) > 0.05f) { Kill(e); return false; }
                }
            }

            // On a shelf it has to fit under the shelf above.
            if (measured && !float.IsPositiveInfinity(a.Clear) && !float.IsNaN(a.Level)
                && z - sink + (max.z - min.z) > a.Level + a.Clear - 0.015f) { Kill(e); return false; }

            // Move it so the middle of its box is over the spot and its underside is on the surface.
            MatrixFrame f = e.GetGlobalFrame();
            Vec3 before = f.origin;
            if (measured)
            {
                f.origin.x += x - (min.x + max.x) * 0.5f;
                f.origin.y += y - (min.y + max.y) * 0.5f;
                f.origin.z += z - min.z - sink;
            }
            else f.origin = new Vec3(x, y, z - sink);
            if (pose == "stuck" && weapon) f.origin.z -= 0.18f;
            if (pose == "lean" && weapon)
            {
                // A leaning weapon keeps its foot, not the middle of its box, on the spot.
                Vec3 axis = f.rotation.u;
                float l = axis.Length;
                if (l > 1e-5f) axis *= 1f / l;
                f.origin = new Vec3(x, y, z - sink) + axis * weaponBottom;
            }
            try { e.SetGlobalFrame(in f, true); } catch { }
            run.LastE = e; run.LastMin = min + (f.origin - before); run.LastMax = max + (f.origin - before);

            float top = measured ? (max.z - min.z) + z - sink : z;
            try
            {
                MatrixFrame keep = e.GetGlobalFrame();
                run.Holder.AddChild(e, true);
                e.SetGlobalFrame(in keep, true);
            }
            catch (Exception ex) { MaterialSwapTool.Log.Warn("[Decor] could not attach an item to its holder: " + ex.Message); }

            if (top > run.MaxTop) run.MaxTop = top;
            spot = new Spot { X = x, Y = y, R = r, Top = top };
            if (float.IsNaN(zOverride) || onFloor) run.Spots.Add(spot);
            run.Placed++;
            return true;
        }

        // The top of a selected piece, or one of its shelves: not the ground, not a cart bed.
        private static bool IsTop(Area a) => a.Surface != null && !a.Bed;

        // Floor for the "fill" layout: the bedding if there is one (inside the walls only),
        // else the surface itself.
        private static bool FloorAt(Run run, float x, float y, out float z)
        {
            z = 0f;
            if (!HeightAt(run.Scene, run.A, x, y, out float h)) return false;
            if (!float.IsNaN(run.BedZ))
            {
                if (h > run.BedZ + 0.03f) return false;      // a wall or the rim
                z = run.BedZ; return true;
            }
            z = h; return true;
        }

        // Straw in an open crate: real straw pieces laid across the inside, a set depth below
        // the rim, so the goods on top sit near the top of the crate with something under them.
        // offset = how far below the rim the straw lies (meters).
        private static void PlaceBedding(Run run, DecorGroup g)
        {
            Area a = run.A;
            if (a.Surface == null || g.Items.Count == 0) return;
            if (!HeightAt(run.Scene, a, a.Center.x, a.Center.y, out float floor)) return;
            float rim = a.Center.z;
            float z = Math.Max(floor, rim - (g.Offset > 0f ? g.Offset : 0.15f));
            if (rim - floor < 0.12f) return;                  // not a box: nothing to line
            float innerU = a.Hu * 2f - 0.11f, innerV = a.Hv * 2f - 0.11f;
            for (int k = 0; k < 2; k++)
            {
                string spec = g.Items[run.Rng.Next(g.Items.Count)];
                var d = ProbeDims(run, spec);
                if (d == null) continue;
                float longSide = Math.Max(d[0], d[1]), shortSide = Math.Min(d[0], d[1]);
                float scale = k == 0 ? Math.Min(innerU / longSide, innerV / shortSide) : Math.Min(innerV / longSide, innerU / shortSide);
                scale = Math.Max(0.35f, Math.Min(1.6f, scale));
                float yaw = YawFor(k == 0 ? "longalong" : "longacross", a.Yaw, 0f, 0f, a, run.Rng, d);
                PlaceOne(run, spec, 0f, 0f, yaw, "upright", 0f, scale, 0f, false, 1f, z - 0.004f * k, out _);
            }
            if (z > floor + 0.02f) run.BedZ = z;
        }

        // Goods heaped into a crate or onto a cart bed: each one goes to the lowest of several
        // spots and rests on the floor (or the bedding) or on the goods already under it, a
        // little nestled in. Nothing is lifted onto thin air, and nothing goes on once the
        // heap stands "stack" item heights above the rim (default 0.35).
        private static void PlaceFill(Run run, DecorGroup g, float density)
        {
            Area a = run.A;
            float lo = g.Count != null && g.Count.Length > 0 ? g.Count[0] : 1f;
            float hi = g.Count != null && g.Count.Length > 1 ? g.Count[1] : lo;
            int n = (int)Math.Round(Rand(run.Rng, lo, hi) * density);
            if (n <= 0) return;
            float rim = a.Center.z, heap = g.Stack > 0f ? g.Stack : 0.35f;
            int full = 0;
            for (int i = 0; i < n && full < 4; i++)
            {
                string spec = g.Items[run.Rng.Next(g.Items.Count)];
                if (spec.StartsWith("weapon:", StringComparison.OrdinalIgnoreCase)) continue;
                var d = ProbeDims(run, spec);
                if (d == null) { run.Skipped++; continue; }
                float scale = g.Scale != null && g.Scale.Length > 1 ? Rand(run.Rng, g.Scale[0], g.Scale[1]) : 1f;
                float dx = d[0] * scale, dy = d[1] * scale, dz = d[2] * scale;
                if (LayDown.Contains(spec)) { float thin = Math.Min(dx, dy), wide = Math.Max(dx, dy), up = dz; dz = thin; dx = wide; dy = up; }
                float r = 0.5f * Math.Max(dx, dy) * 0.85f, rs = 0.5f * Math.Min(dx, dy);
                float mu = Math.Max(0f, a.Hu - rs - 0.04f), mv = Math.Max(0f, a.Hv - rs - 0.04f);
                float bestU = 0f, bestV = 0f, bestZ = float.MaxValue;
                for (int t = 0; t < 20; t++)
                {
                    float u = Rand(run.Rng, -mu, mu), v = Rand(run.Rng, -mv, mv);
                    float x = a.Center.x + a.Ax.x * u + a.Ay.x * v, y = a.Center.y + a.Ax.y * u + a.Ay.y * v;
                    if (!FloorAt(run, x, y, out float z0)) continue;
                    bool level = true;
                    for (int k = 0; k < 4 && level; k++)
                    {
                        float ang = 0.7854f + k * 1.5708f, reach = Math.Max(0.05f, rs * 0.65f);
                        if (!FloorAt(run, x + reach * (float)Math.Cos(ang), y + reach * (float)Math.Sin(ang), out float h) || Math.Abs(h - z0) > 0.16f) level = false;
                    }
                    if (!level) continue;
                    float rest = z0;
                    foreach (var s in run.Spots)
                    {
                        float dist = (float)Math.Sqrt((s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y));
                        if (dist < (s.R + r) * 0.75f) rest = Math.Max(rest, s.Top - Math.Min(dz, s.H > 0f ? s.H : dz) * 0.3f);
                    }
                    if (rest < bestZ) { bestZ = rest; bestU = u; bestV = v; }
                }
                if (bestZ == float.MaxValue) { run.Skipped++; continue; }
                if (bestZ + dz > rim + heap * dz) { full++; continue; }
                string rule = g.Yaw ?? "random";
                float jitter = g.YawJitter >= 0f ? g.YawJitter : (rule == "random" ? 0f : 12f);
                float yaw = YawFor(rule, a.Yaw, bestU, bestV, a, run.Rng, d) + Rad(g.YawOffset) + Rad(Rand(run.Rng, -jitter, jitter));
                if (!PlaceOne(run, spec, bestU, bestV, yaw, "upright", 0f, scale, 0f, false, 1f, bestZ, out Spot spot) || spot == null) { run.Skipped++; continue; }
                spot.H = dz;
                run.Spots.Add(spot);
            }
        }

        private static void Kill(GameEntity e) { try { e.Remove(0); } catch { } }

        // ---------- checking the sets file ----------

        // Creates every prefab named in the sets once and reports its size, or that it is missing.
        public static string Audit()
        {
            EnsureLoaded(true);
            Scene scene = LiveScene.Current;
            if (scene == null) return "no scene";
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in Sets)
                foreach (var g in s.Groups)
                {
                    foreach (var i in g.Items ?? new List<string>()) names.Add(i);
                    foreach (var c in g.With ?? new List<DecorCompanion>())
                        foreach (var i in c.Items ?? new List<string>()) names.Add(i);
                }
            MatrixFrame cam = scene.LastFinalRenderCameraFrame;
            var at = new MatrixFrame(Mat3.Identity, cam.origin + new Vec3(0f, 0f, 30f));
            var lines = new List<string> { $"sets {Sets.Count} items {names.Count} error {LoadError ?? "none"}" };
            var rng = new Random(1);
            foreach (string n in names)
            {
                if (n.StartsWith("weapon:", StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add((WeaponAssembler.RandomPreset(n.Substring(7).Trim(), rng) == null ? "MISSING " : "ok ") + n);
                    continue;
                }
                GameEntity e = null;
                try { e = GameEntity.Instantiate(scene, n, at, true); } catch { }
                if (e == null) { lines.Add("MISSING " + n); continue; }
                string scripts = "";
                try { scripts = string.Join("+", e.GetScriptComponents().Select(sc => sc.GetType().Name)); } catch { }
                if (PlacementEngine.Measure(new[] { e }, out Vec3 min, out Vec3 max))
                    lines.Add($"ok {n} {max.x - min.x:0.00} {max.y - min.y:0.00} {max.z - min.z:0.00} body={(SafeHasBody(e) ? 1 : 0)} {scripts}");
                else lines.Add($"noshape {n} {scripts}");
                try { e.Remove(0); } catch { }
            }
            return string.Join("\n", lines);
        }

        private static bool SafeHasBody(GameEntity e)
        {
            try { if (e.HasBody()) return true; foreach (var c in e.GetChildren()) if (c.HasBody()) return true; } catch { }
            return false;
        }
    }
}
