using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using Path = System.IO.Path;

namespace PrefabSwapperTool.Core
{
    // Lets a script run the F4 placement operations in a live editor without the mouse or the
    // keyboard: a one-line command is dropped into a text file, the result comes back in
    // another. It is how Drop / Settle / Pile / Align were tested against the real engine.
    //
    // OFF unless the file placement_testhook.on exists in
    // Documents\Mount and Blade II Bannerlord\BannerlordSceneToolkit when the editor starts.
    // Without that file this class does nothing at all - not even a file check per tick.
    //
    // Command file:  placement_cmd.txt     e.g.  "drop tilt=1 maxtilt=50"
    // Result file:   placement_result.txt  first line "#<n> <command>", then the answer
    // All commands act on the editor's current selection.
    public static class PlacementTestHook
    {
        private static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Mount and Blade II Bannerlord", "BannerlordSceneToolkit");

        private static bool? _enabled;
        private static int _tick;
        private static int _serial;

        public static void Tick()
        {
            if (_enabled == null)
            {
                try { _enabled = File.Exists(Path.Combine(Dir, "placement_testhook.on")); }
                catch { _enabled = false; }
                if (_enabled == true) Log.Info("[PlacementTestHook] enabled (placement_testhook.on present).");
            }
            if (_enabled != true) return;
            if (++_tick % 10 != 0) return;

            var cmdPath = Path.Combine(Dir, "placement_cmd.txt");
            string line;
            try
            {
                if (!File.Exists(cmdPath)) return;
                line = File.ReadAllText(cmdPath).Trim();
                File.Delete(cmdPath);
            }
            catch { return; }
            if (line.Length == 0) return;

            string answer;
            try { answer = Run(line); }
            catch (Exception ex) { answer = "EXCEPTION " + ex; }

            try { File.WriteAllText(Path.Combine(Dir, "placement_result.txt"), $"#{++_serial} {line}\n{answer}\n"); }
            catch (Exception ex) { Log.Warn("[PlacementTestHook] could not write the result: " + ex.Message); }
        }

        private static List<GameEntity> _lastGenerated = new List<GameEntity>();

        private static string Run(string line)
        {
            var words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var verb = words[0].ToLowerInvariant();
            var args = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var w in words.Skip(1))
            {
                int eq = w.IndexOf('=');
                if (eq > 0) args[w.Substring(0, eq)] = w.Substring(eq + 1);
            }

            float F(string k, float d) => args.TryGetValue(k, out var v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : d;
            bool B(string k, bool d) => args.TryGetValue(k, out var v) ? (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase)) : d;
            string S(string k, string d) => args.TryGetValue(k, out var v) ? v : d;

            if (!EntitySelector.HasOpenScene) return "no scene open";
            var scene = EntitySelector.CurrentScene;
            var selection = EntitySelector.GetLiveManualSelection();

            // "decor audit=1" | "decor list=1" | "decor panel=1" | "decor undo=1" | "decor reroll=1"
            // "decor set=<id> density=1 [target=<prefab>]" - Decoration Sets. target= spawns that
            // prefab where the camera looks and dresses it (tests only); otherwise the selection.
            if (verb == "decor")
            {
                if (B("panel", false)) { MaterialSwapTool.GUI.DecorSetsLayer.Toggle(); return "panel open=" + MaterialSwapTool.GUI.DecorSetsLayer.IsOpen; }
                if (B("audit", false)) return BannerlordSceneToolkit.DecorSets.Audit();
                BannerlordSceneToolkit.DecorSets.EnsureLoaded(B("reload", false));
                if (B("list", false)) return string.Join("\n", BannerlordSceneToolkit.DecorSets.Sets.Select(x => x.Id + " | " + x.Category + " | " + x.Name));
                if (B("undo", false)) return BannerlordSceneToolkit.DecorSets.Undo();
                if (B("reroll", false)) return BannerlordSceneToolkit.DecorSets.Reroll(F("density", 1f)) + "\n" + BannerlordSceneToolkit.DecorSets.LastInfo();
                var set = BannerlordSceneToolkit.DecorSets.Sets.FirstOrDefault(x => x.Id.Equals(S("set", ""), StringComparison.OrdinalIgnoreCase));
                if (set == null) return "no set '" + S("set", "") + "' (" + BannerlordSceneToolkit.DecorSets.Sets.Count + " loaded, error: " + (BannerlordSceneToolkit.DecorSets.LoadError ?? "none") + ")";
                var targets = new List<GameEntity>(selection ?? new List<GameEntity>());
                string extra = "";
                if (S("target", "") != "")
                {
                    var cam = scene.LastFinalRenderCameraFrame;
                    var look = -cam.rotation.u; look.Normalize();
                    var at = cam.origin + look * F("dist", 5f);
                    if (scene.RayCastForClosestEntityOrTerrain(cam.origin + look * 0.5f, cam.origin + look * 80f, out float _, out TaleWorlds.Library.Vec3 hit, out WeakGameEntity _, 0.02f)) at = hit;
                    var rot = TaleWorlds.Library.Mat3.Identity; rot.RotateAboutUp(F("yaw", 0f) * 0.0174533f);
                    var t = GameEntity.Instantiate(scene, S("target", ""), new TaleWorlds.Library.MatrixFrame(rot, at), true);
                    if (t == null) return "target prefab not found";
                    targets = new List<GameEntity> { t };
                    extra = "\ntarget " + t.Name + " " + t.GetGlobalFrame().origin;
                }
                return BannerlordSceneToolkit.DecorSets.Place(set, F("density", 1f), targets) + extra + "\n" + BannerlordSceneToolkit.DecorSets.LastInfo();
            }

            // "flora panel=1 | clear=1 | circle=1 x= y= r= | node=1 ix= iy= | preview=1 | apply=1 | takeback=1 | state=1"
            // with dist= kinds= area=scene|nodes|brush keep=larger|random. Too-close flora.
            if (verb == "flora")
            {
                var FS = typeof(BannerlordSceneToolkit.FloraSpacing);
                if (B("panel", false)) { MaterialSwapTool.GUI.FloraSpacingLayer.Toggle(); return "panel open=" + MaterialSwapTool.GUI.FloraSpacingLayer.IsOpen; }
                if (args.ContainsKey("dist")) BannerlordSceneToolkit.FloraSpacing.MinDistance = F("dist", 2.5f);
                if (args.ContainsKey("kinds")) BannerlordSceneToolkit.FloraSpacing.KindFilter = S("kinds", "") == "*" ? "" : S("kinds", "");
                if (args.ContainsKey("keep")) BannerlordSceneToolkit.FloraSpacing.KeepLarger = S("keep", "larger") != "random";
                if (args.ContainsKey("area")) BannerlordSceneToolkit.FloraSpacing.Area = S("area", "") == "nodes" ? BannerlordSceneToolkit.FloraSpacing.AreaMode.Nodes : S("area", "") == "brush" ? BannerlordSceneToolkit.FloraSpacing.AreaMode.Brush : BannerlordSceneToolkit.FloraSpacing.AreaMode.WholeScene;
                if (B("clear", false)) BannerlordSceneToolkit.FloraSpacing.ClearMarks();
                if (B("circle", false)) BannerlordSceneToolkit.FloraSpacing.AddCircle(F("x", 0f), F("y", 0f), F("r", 10f));
                if (B("node", false)) BannerlordSceneToolkit.FloraSpacing.ToggleNode((int)F("ix", 0f), (int)F("iy", 0f));
                if (B("preview", false)) return BannerlordSceneToolkit.FloraSpacing.Preview();
                if (B("apply", false)) { BannerlordSceneToolkit.FloraSpacing.Apply(out string am); return am; }
                if (B("takeback", false)) { return BannerlordSceneToolkit.SceneRoundTrip.RestoreLast(out string te) ? "started" : te; }
                return $"busy={BannerlordSceneToolkit.SceneRoundTrip.Busy} status='{BannerlordSceneToolkit.SceneRoundTrip.Status}' finished={BannerlordSceneToolkit.SceneRoundTrip.Finished} last='{BannerlordSceneToolkit.SceneRoundTrip.LastResult}' {BannerlordSceneToolkit.FloraSpacing.MarksText()} flora_live={scene.GetFloraInstanceCount()}";
            }

            // "terrain panel=1 | list=1 | scene=1 | preset=<id> mode=replace|addall|addone layer=<n> exact=1 | save=<name> | takeback=1"
            if (verb == "terrain")
            {
                if (B("panel", false)) { MaterialSwapTool.GUI.TerrainPresetsLayer.Toggle(); return "panel open=" + MaterialSwapTool.GUI.TerrainPresetsLayer.IsOpen; }
                BannerlordSceneToolkit.TerrainLayerPresets.EnsureLoaded(B("reload", false));
                if (B("list", false)) return "error: " + (BannerlordSceneToolkit.TerrainLayerPresets.LoadError ?? "none") + "\n" + string.Join("\n", BannerlordSceneToolkit.TerrainLayerPresets.Presets.Select(x => x.Id + " | " + x.Group + " | " + x.Layers.Count + " | " + x.Season));
                if (B("scene", false)) { var sl = BannerlordSceneToolkit.TerrainLayerPresets.SceneLayers(out string se); return (se ?? "") + " season=" + BannerlordSceneToolkit.TerrainLayerPresets.SceneSeason() + " layers: " + string.Join(", ", sl); }
                if (args.ContainsKey("save")) return BannerlordSceneToolkit.TerrainLayerPresets.SaveCurrent(S("save", ""));
                if (B("takeback", false)) { return BannerlordSceneToolkit.SceneRoundTrip.RestoreLast(out string te) ? "started" : te; }
                var tp = BannerlordSceneToolkit.TerrainLayerPresets.Presets.FirstOrDefault(x => x.Id.Equals(S("preset", ""), StringComparison.OrdinalIgnoreCase));
                if (tp == null) return "no preset '" + S("preset", "") + "'";
                var tm = S("mode", "replace") == "addall" ? BannerlordSceneToolkit.TerrainLayerPresets.Mode.AddAll : S("mode", "replace") == "addone" ? BannerlordSceneToolkit.TerrainLayerPresets.Mode.AddOne : BannerlordSceneToolkit.TerrainLayerPresets.Mode.Replace;
                var names = BannerlordSceneToolkit.TerrainLayerPresets.SceneLayers(out _);
                string what = BannerlordSceneToolkit.TerrainLayerPresets.Describe(tp, tm, (int)F("layer", -1f), names);
                BannerlordSceneToolkit.TerrainLayerPresets.Apply(tp, tm, (int)F("layer", -1f), !B("exact", false), out string tmsg);
                return what + "\n" + tmsg;
            }

            // "weapon id=mp_hatchet_axe orient=0" - Weapon Assembler: place a preset where the
            // camera is looking. "weapon panel=1" opens or closes its panel.
            if (verb == "weapon")
            {
                if (B("panel", false)) { MaterialSwapTool.GUI.WeaponAssemblerLayer.Toggle(); return "panel open=" + MaterialSwapTool.GUI.WeaponAssemblerLayer.IsOpen; }
                BannerlordSceneToolkit.WeaponAssembler.EnsureLoaded();
                string id = S("id", "");
                var preset = BannerlordSceneToolkit.WeaponAssembler.Presets.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                if (preset == null) return $"no preset '{id}' ({BannerlordSceneToolkit.WeaponAssembler.Presets.Count} loaded, error: {BannerlordSceneToolkit.WeaponAssembler.LoadError ?? "none"})";
                string msg = BannerlordSceneToolkit.WeaponAssembler.Place(preset, (int)F("orient", 0f), out GameEntity made);
                if (made == null) return msg;
                var lines = new List<string> { msg, "root " + made.Name + " " + made.GetGlobalFrame().origin };
                foreach (var c in made.GetChildren()) lines.Add("child " + c.Name + " " + c.GetGlobalFrame().origin + " scale " + c.GetGlobalFrame().rotation.GetScaleVector());
                return string.Join("\n", lines);
            }

            // ---- Pile presets, Max Height and settle timing (2026-12-31) ----
            //
            // "pilepresets"                    list: id | category | name | rows | pieces | radius | max height
            // "pilepresets audit=1"            makes every prefab the presets use once, measures it, removes it
            // "pilepreset id=<id> x= y= [z=] [seed=1] [maxh=] [radius=] [keep=1]"
            //                                  builds the preset at x y (z = terrain height unless given)
            // "stack prefab=<name> n=100 x= y= [z=] [maxh=0] [contacts=3] [grid=1] [ab=0] [gap=0.05]
            //        [jitter=0.15] [lean=50] [scale=1] [seed=1] [keep=1]"
            //                                  N copies in a loose stack, settled one by one
            if (verb == "pilepresets")
            {
                var inv = CultureInfo.InvariantCulture;
                var presets = PrefabCreatorTool.Core.PilePresets.All;
                if (!B("audit", false))
                {
                    var listed = new List<string> { $"{presets.Count} preset(s) in {PrefabCreatorTool.Core.PilePresets.Categories().Count} categories" };
                    foreach (var p in presets)
                        listed.Add(string.Format(inv, "{0} | {1} | {2} | {3} row(s) | {4} piece(s) | radius {5:0.##} | max height {6:0.##}",
                            p.Id, p.Category, p.Recipe.Name, p.Recipe.Entries.Count, p.Recipe.Entries.Sum(e => e.Count), p.Recipe.ScatterRadius, p.Recipe.MaxHeight));
                    return string.Join("\n", listed);
                }

                // Every distinct prefab once, well below the terrain at the camera, removed at once.
                var cam = scene.LastFinalRenderCameraFrame;
                var at = MatrixFrame.Identity;
                at.origin = new Vec3(F("x", cam.origin.x), F("y", cam.origin.y), F("z", cam.origin.z - 500f), 0f);
                var names = presets.SelectMany(p => p.Recipe.Entries.Select(e => e.PrefabName)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
                var missing = new List<string>();
                var noShape = new List<string>();
                var noBody = new List<string>();
                var big = new List<string>();
                var sizes = new List<string>();
                foreach (var name in names)
                {
                    GameEntity made = null;
                    try
                    {
                        made = GameEntity.Instantiate(scene, name, at, true);
                        if (made == null) { missing.Add(name); continue; }
                        bool body = false;
                        try { body = made.HasBody() || made.GetChildren().Any(c => { try { return c.HasBody(); } catch { return false; } }); } catch { }
                        if (!PlacementEngine.Measure(new[] { made }, out var mn, out var mx)) { noShape.Add(name); continue; }
                        float sx = mx.x - mn.x, sy = mx.y - mn.y, sz = mx.z - mn.z;
                        sizes.Add(string.Format(inv, "{0} {1:0.00} x {2:0.00} x {3:0.00}{4}", name, sx, sy, sz, body ? "" : " (no collision)"));
                        if (!body) noBody.Add(name);
                        if (Math.Max(sx, Math.Max(sy, sz)) > 8f) big.Add(string.Format(inv, "{0} ({1:0.0} m)", name, Math.Max(sx, Math.Max(sy, sz))));
                    }
                    catch (Exception ex) { missing.Add(name + " (" + ex.Message + ")"); }
                    finally { try { if (made != null) scene.RemoveEntity(made, 0); } catch { } }
                }
                var users = new List<string>();
                foreach (var m in missing.Concat(noShape))
                {
                    string bare = m.Split(' ')[0];
                    users.Add(bare + " <- " + string.Join(", ", presets.Where(p => p.Recipe.Entries.Any(e => e.PrefabName.Equals(bare, StringComparison.OrdinalIgnoreCase))).Select(p => p.Id)));
                }
                return $"audit: {names.Count} distinct prefab(s) in {presets.Count} preset(s); missing {missing.Count}; no shape {noShape.Count}; no collision {noBody.Count}; longer than 8 m {big.Count}\n"
                     + "MISSING: " + (missing.Count == 0 ? "none" : string.Join(", ", missing)) + "\n"
                     + "NO SHAPE: " + (noShape.Count == 0 ? "none" : string.Join(", ", noShape)) + "\n"
                     + (users.Count > 0 ? "USED BY:\n" + string.Join("\n", users) + "\n" : "")
                     + "LONGER THAN 8 M: " + (big.Count == 0 ? "none" : string.Join(", ", big)) + "\n"
                     + "NO COLLISION: " + (noBody.Count == 0 ? "none" : string.Join(", ", noBody)) + "\n"
                     + (B("sizes", true) ? "SIZES (x by y by z, meters):\n" + string.Join("\n", sizes) : "");
            }

            if (verb == "pilepreset")
            {
                var preset = PrefabCreatorTool.Core.PilePresets.Find(S("id", ""));
                if (preset == null) return $"no preset '{S("id", "")}' ({PrefabCreatorTool.Core.PilePresets.All.Count} shipped; 'pilepresets' lists them)";
                if (!args.ContainsKey("x") || !args.ContainsKey("y")) return "give x= and y= (world position of the pile's center)";
                var recipe = PrefabCreatorTool.Core.PilePresets.CopyRecipe(preset);
                float px = F("x", 0f), py = F("y", 0f);
                float pz = args.ContainsKey("z") ? F("z", 0f) : scene.GetTerrainHeight(new Vec2(px, py), true);
                var frame = MatrixFrame.Identity;
                frame.origin = new Vec3(px, py, pz, 0f);
                float maxh = args.ContainsKey("maxh") ? Math.Max(0f, F("maxh", 0f)) : recipe.MaxHeight;
                float radius = F("radius", recipe.ScatterRadius);

                float oldMin = PrefabCreatorTool.Core.PileGenerator.ScaleMin, oldMax = PrefabCreatorTool.Core.PileGenerator.ScaleMax, oldH = PrefabCreatorTool.Core.PileGenerator.MaxHeight;
                var oldLook = PrefabCreatorTool.Core.PileGenerator.Look;
                PrefabCreatorTool.Core.PileGenerator.GenerateResult g;
                bool oldGrid = PlacementEngine.UseGrid;
                try
                {
                    PrefabCreatorTool.Core.PileGenerator.ScaleMin = recipe.ScaleMin > 0f ? recipe.ScaleMin : 1f;
                    PrefabCreatorTool.Core.PileGenerator.ScaleMax = recipe.ScaleMax > 0f ? recipe.ScaleMax : 1f;
                    PrefabCreatorTool.Core.PileGenerator.Look = new PrefabCreatorTool.Core.PileLook();
                    PrefabCreatorTool.Core.PileGenerator.MaxHeight = maxh;
                    PrefabCreatorTool.Core.PileGenerator.Seed = (int)F("seed", 1f);
                    PlacementEngine.UseGrid = B("grid", true);
                    ManipulationWatcher.SuppressSelfEdit(1.5f);
                    g = PrefabCreatorTool.Core.PileGenerator.Generate(scene, frame, recipe.Entries, radius, S("name", "Preset_" + preset.Id), null, float.NaN);
                }
                finally
                {
                    PrefabCreatorTool.Core.PileGenerator.ScaleMin = oldMin; PrefabCreatorTool.Core.PileGenerator.ScaleMax = oldMax;
                    PrefabCreatorTool.Core.PileGenerator.Look = oldLook;
                    PrefabCreatorTool.Core.PileGenerator.MaxHeight = oldH;
                    PrefabCreatorTool.Core.PileGenerator.Seed = 0;
                    PlacementEngine.UseGrid = oldGrid;
                }
                if (!g.Success) return "generate failed: " + g.Error;
                _lastGenerated = g.Placed.ToList();
                int wanted = recipe.Entries.Sum(e => e.Count);
                PlacementEngine.HeightAboveGround(scene, _lastGenerated, maxh, out float highest, out int over, out int measured);
                string report = string.Format(CultureInfo.InvariantCulture,
                    "preset {0} '{1}' at ({2:0.00}, {3:0.00}, {4:0.00}) seed {5}: placed {6} of {7} piece(s) in {8} ms; landed by engine {9}, by ray fallback {10}, failed {11}; scene read {12} time(s) for landing\n"
                    + "highest top above ground {13:0.00} m (checked again afterwards: {14:0.00} m over {15} piece(s)); max height {16:0.##} m: pushed down {17}, taller than the limit on their own {18}, still above the limit {19}",
                    preset.Id, recipe.Name, px, py, pz, (int)F("seed", 1f), g.Placed.Count, wanted, g.Millis, g.Landed, g.LandedByRay, g.Failed.Count, g.SceneReads,
                    g.HighestAboveGround, highest, measured, maxh, g.PushedDown, g.TooTall, over);
                if (g.Failed.Count > 0) report += "\n" + string.Join("\n", g.Failed.Take(5));
                if (B("keep", true))
                    BannerlordSceneToolkit.EditUndo.CaptureCreated($"Test preset {preset.Id} ({g.Placed.Count} piece(s))", g.Placed.Concat(new[] { g.AnchorEntity }));
                else
                {
                    foreach (var e in g.Placed.Concat(new[] { g.AnchorEntity })) { try { if (e != null) scene.RemoveEntity(e, 0); } catch { } }
                    _lastGenerated = new List<GameEntity>();
                    report += "\nremoved again (keep=0)";
                }
                return report;
            }

            if (verb == "stack")
            {
                var inv = CultureInfo.InvariantCulture;
                string prefab = S("prefab", "crate_a");
                int n = Math.Max(1, Math.Min(2000, (int)F("n", 100f)));
                if (!args.ContainsKey("x") || !args.ContainsKey("y")) return "give x= and y= (world position of the stack)";
                float px = F("x", 0f), py = F("y", 0f);
                float pz = args.ContainsKey("z") ? F("z", 0f) : scene.GetTerrainHeight(new Vec2(px, py), true);
                float gap = F("gap", 0.05f), jitter = F("jitter", 0.15f), scale = Math.Max(0.05f, F("scale", 1f));
                var rng = new Random((int)F("seed", 1f));

                var pieces = new List<GameEntity>();
                float nextBottom = pz + 0.3f;
                for (int i = 0; i < n; i++)
                {
                    var f = MatrixFrame.Identity;
                    f.rotation.RotateAboutUp((float)(rng.NextDouble() * Math.PI * 2.0));
                    if (Math.Abs(scale - 1f) > 0.0001f) f.rotation = new Mat3(f.rotation.s * scale, f.rotation.f * scale, f.rotation.u * scale);
                    f.origin = new Vec3(px + (float)(rng.NextDouble() * 2.0 - 1.0) * jitter, py + (float)(rng.NextDouble() * 2.0 - 1.0) * jitter, nextBottom, 0f);
                    GameEntity e = null;
                    try { e = GameEntity.Instantiate(scene, prefab, f, true); } catch { }
                    if (e == null) { foreach (var p in pieces) { try { scene.RemoveEntity(p, 0); } catch { } } return $"prefab '{prefab}' could not be made (unknown name?)"; }
                    pieces.Add(e);
                    // Lift it so its underside is at nextBottom, then the next one goes above its top.
                    if (PlacementEngine.Measure(new[] { e }, out var mn, out var mx))
                    {
                        f.origin.z += nextBottom - mn.z;
                        e.SetGlobalFrame(ref f, true);
                        nextBottom += (mx.z - mn.z) + gap;
                    }
                    else nextBottom += 0.5f + gap;
                    try { BannerlordSceneToolkit.EditorFrameSync.Sync(e); } catch { }
                }
                float stackTop = nextBottom - gap;
                var start = pieces.Select(p => p.GetGlobalFrame()).ToList();

                var sopt = new PlacementEngine.Options
                {
                    Tilt = B("tilt", true),
                    MaxTiltDegrees = F("lean", 50f),
                    UseMeshSupports = true,
                    AsGroup = false,
                    MinContacts = (int)F("contacts", 3f),
                    MaxHeight = Math.Max(0f, F("maxh", 0f)),
                    MeasureHeight = true,
                };
                ManipulationWatcher.SuppressSelfEdit(3f);
                bool oldGrid = PlacementEngine.UseGrid;
                var outText = new System.Text.StringBuilder();
                outText.AppendLine(string.Format(inv, "stack: {0} x '{1}' at ({2:0.00}, {3:0.00}), ground {4:0.00}, loose stack top {5:0.00} m above it, contacts {6}, max height {7:0.##}",
                    n, prefab, px, py, pz, stackTop - pz, sopt.MinContacts, sopt.MaxHeight));
                try
                {
                    string RunOnce(bool grid, out List<MatrixFrame> ended)
                    {
                        PlacementEngine.UseGrid = grid;
                        var r = PlacementEngine.Drop(scene, pieces, sopt);
                        ended = pieces.Select(p => p.GetGlobalFrame()).ToList();
                        PlacementEngine.HeightAboveGround(scene, pieces, sopt.MaxHeight, out float highest, out int over, out int measured);
                        string timing = r.Diag.ToString().Split('\n').LastOrDefault(l => l.Contains(" timing: ")) ?? "";
                        return string.Format(inv, "grid={0}: settled {1} of {2} in {3} ms; highest top above ground {4:0.00} m (checked again: {5:0.00} m over {6}); pushed down {7}; taller than the limit on their own {8}; still above the limit {9}; left flat {10}; nothing below {11}; failed {12}\n  {13}",
                            grid ? "on" : "off", r.Moved, r.Pieces, r.Millis, r.HighestAboveGround, highest, measured, r.PushedDown, r.TooTall, over, r.LeftFlat, r.NothingBelow, r.Failed.Count, timing.Trim());
                    }

                    if (B("ab", false))
                    {
                        // The same stack twice: new lookup, back to the start, old lookup. The
                        // two results should agree to float noise.
                        outText.AppendLine(RunOnce(true, out var a));
                        for (int i = 0; i < pieces.Count; i++) { var f = start[i]; pieces[i].SetGlobalFrame(ref f, true); try { BannerlordSceneToolkit.EditorFrameSync.Sync(pieces[i]); } catch { } }
                        outText.AppendLine(RunOnce(false, out var b));
                        float worst = 0f; int differ = 0;
                        for (int i = 0; i < pieces.Count; i++)
                        {
                            float d = (a[i].origin - b[i].origin).Length
                                    + (a[i].rotation.s - b[i].rotation.s).Length + (a[i].rotation.f - b[i].rotation.f).Length + (a[i].rotation.u - b[i].rotation.u).Length;
                            if (d > worst) worst = d;
                            if (d > 0.001f) differ++;
                        }
                        outText.AppendLine(string.Format(inv, "A/B: largest difference between the two results {0:0.000000} (position + axes), {1} piece(s) differ by more than 0.001", worst, differ));
                        // Leave the scene as the new lookup made it.
                        for (int i = 0; i < pieces.Count; i++) { var f = a[i]; pieces[i].SetGlobalFrame(ref f, true); try { BannerlordSceneToolkit.EditorFrameSync.Sync(pieces[i]); } catch { } }
                    }
                    else outText.AppendLine(RunOnce(B("grid", true), out _));
                }
                finally { PlacementEngine.UseGrid = oldGrid; }

                _lastGenerated = pieces.ToList();
                if (B("keep", true))
                    BannerlordSceneToolkit.EditUndo.CaptureCreated($"Test stack ({pieces.Count} x {prefab})", pieces);
                else
                {
                    foreach (var p in pieces) { try { scene.RemoveEntity(p, 0); } catch { } }
                    _lastGenerated = new List<GameEntity>();
                    outText.AppendLine("removed again (keep=0)");
                }
                return outText.ToString().TrimEnd();
            }

            // maxh=<meters> on drop / pile / act: Max Height above ground (0 = off).
            // grid=0: the old way of finding what is under a point, for timing comparisons.
            PlacementEngine.UseGrid = B("grid", true);
            var opt = new PlacementEngine.Options
            {
                MaxHeight = Math.Max(0f, F("maxh", 0f)),
                MeasureHeight = true,
                MinContacts = (int)F("contacts", 0f),
                Tilt = B("tilt", true),
                MaxTiltDegrees = F("maxtilt", 50f),
                UseMeshSupports = B("mesh", true),
                AsGroup = B("group", false),
                Shape = (PlacementEngine.ShapeMode)Enum.Parse(typeof(PlacementEngine.ShapeMode), S("shape", "Auto"), true),
            };
            var lineOpt = new PlacementEngine.LineOptions
            {
                Axis = (PlacementEngine.AlignAxis)Enum.Parse(typeof(PlacementEngine.AlignAxis), S("axis", "Auto"), true),
                Flat = B("flat", false),
                UseOrigin = B("origin", true),
            };

            switch (verb)
            {
                case "diag":
                    return $"selected {selection.Count}\n" + PlacementEngine.Diagnose(scene, selection);

                case "drop":
                {
                    var roots = PlacementEngine.TopLevel(selection);
                    BannerlordSceneToolkit.EditUndo.CaptureFrames("Drop", roots);
                    ManipulationWatcher.SuppressSelfEdit(1.5f);
                    var t0 = DateTime.UtcNow;
                    var r = PlacementEngine.Drop(scene, selection, opt);
                    return r.Summary("Drop") + $" [{(DateTime.UtcNow - t0).TotalMilliseconds:0} ms]\n" + r.Diag;
                }

                case "pile":
                {
                    var roots = PlacementEngine.TopLevel(selection);
                    BannerlordSceneToolkit.EditUndo.CaptureFrames("Pile", roots);
                    ManipulationWatcher.SuppressSelfEdit(1.5f);
                    var t0 = DateTime.UtcNow;
                    var r = PlacementEngine.Pile(scene, selection, opt, F("radius", -1f), B("yaw", true), (int)F("seed", 0f));
                    return r.Summary("Pile") + $" [{(DateTime.UtcNow - t0).TotalMilliseconds:0} ms]\n" + r.Diag;
                }

                case "line_set":
                {
                    PlacementEngine.SetLineFromSelection(selection, out var msg);
                    return msg;
                }

                case "align":
                case "snap":
                case "align_snap":
                {
                    BannerlordSceneToolkit.EditUndo.CaptureFrames("Align", PlacementEngine.TopLevel(selection));
                    ManipulationWatcher.SuppressSelfEdit(1.5f);
                    var r = PlacementEngine.AlignToLine(selection, lineOpt, verb != "snap", verb != "align");
                    return r.Summary("Align");
                }

                case "distribute":
                {
                    BannerlordSceneToolkit.EditUndo.CaptureFrames("Distribute", PlacementEngine.TopLevel(selection));
                    ManipulationWatcher.SuppressSelfEdit(1.5f);
                    var r = PlacementEngine.DistributeOnLine(selection, lineOpt);
                    return r.Summary("Distribute");
                }

                case "panel":
                    GUI.PlacementLayer.Toggle();
                    return "panel open=" + GUI.PlacementLayer.IsOpen;

                case "act":
                {
                    // Runs the same entry points the buttons and hotkeys use.
                    PlacementActions.ChildrenSeparately = B("children", false);
                    PlacementActions.GroundPercent = F("ground", 0f);
                    PlacementActions.MaxHeight = Math.Max(0f, F("maxh", 0f));
                    switch (S("do", ""))
                    {
                        case "selectpiles": return PlacementActions.SelectPilePieces();
                        case "drop": return PlacementActions.Drop();
                        case "settle": PlacementActions.SettleContacts = (int)F("contacts", 0f); PlacementActions.SeparateSupports = F("separate", 0f) > 0.5f; PlacementActions.MaxLeanDegrees = F("lean", PlacementActions.MaxLeanDegrees); return PlacementActions.Settle();
                        case "pile": return PlacementActions.Pile();
                        case "line": return PlacementActions.SetLineFromSelection();
                        case "align": return PlacementActions.Align();
                        case "alignsnap": return PlacementActions.AlignAndSnap();
                        case "fit": PlacementActions.FitKeepShape = F("shape", 1f) > 0.5f; PlacementActions.FitEndToEnd = F("endtoend", 1f) > 0.5f; return PlacementActions.AlignSnapResize();
                        case "distribute": return PlacementActions.Distribute();
                        default: return "act do=drop|settle|pile|line|align|alignsnap|distribute";
                    }
                }

                case "check":
                    return PlacementEngine.Clearance(scene, selection);

                // Scatter brush.
                //   brush_cursor                      what the mouse ray reports right now
                //   brush_set list=a:2,b radius= count= smin= smax= settle= nophys= recipe=
                //   brush_line x0= y0= x1= y1= from=  one stroke walked along a line
                // pick x= y= z= : diagnose the last generated / painted piece whose origin is nearest.
                case "pick":
                {
                    var target = new TaleWorlds.Library.Vec3(F("x", 0f), F("y", 0f), F("z", 0f), 0f);
                    GameEntity best = null; float bestD = float.MaxValue;
                    foreach (var e in _lastGenerated)
                    {
                        if (e == null || e.Pointer == UIntPtr.Zero) continue;
                        float d = (e.GetGlobalFrame().origin - target).Length;
                        if (d < bestD) { bestD = d; best = e; }
                    }
                    if (best == null) return "nothing to pick from";
                    var bf = best.GetGlobalFrame();
                    return $"picked '{best.Name}' {bestD:0.00} m away, s=({bf.rotation.s.x:0.000},{bf.rotation.s.y:0.000},{bf.rotation.s.z:0.000}) u=({bf.rotation.u.x:0.000},{bf.rotation.u.y:0.000},{bf.rotation.u.z:0.000})\n"
                         + PlacementEngine.Diagnose(scene, new List<GameEntity> { best });
                }

                // Two-click line pick without a mouse: pickline do=begin|cancel, pickline x= y= z= (one click).
                case "pickline":
                {
                    var how = S("do", "");
                    if (how == "begin") return PlacementActions.BeginPickLine() + $" | stage {PlacementActions.PickStage} | help: {PlacementActions.PickHelp}";
                    if (how == "cancel") return PlacementActions.CancelPickLine() + $" | stage {PlacementActions.PickStage}";
                    var r = PlacementActions.PickPoint(new TaleWorlds.Library.Vec3(F("x", 0f), F("y", 0f), F("z", 0f), 0f));
                    return $"{r} | stage {PlacementActions.PickStage} | help: {PlacementActions.PickHelp} | line: {PlacementActions.LineDescription()}";
                }

                // Fold / unfold a section of the Pile Generator panel, or add a row: pilesection do=brush|extras|recipes|add
                case "pilesection":
                {
                    var vm = PrefabCreatorTool.GUI.PileGeneratorLayer.DataSource;
                    if (vm == null) return "panel is closed";
                    PrefabCreatorTool.Core.EntitySelector.RefreshManualSelectionCache();   // what a real click does first
                    switch (S("do", ""))
                    {
                        case "brush": vm.ExecuteToggleBrushSection(); break;
                        case "arm": vm.ExecuteBrushArm(); break;
                        case "grow": ScatterBrush.StepRadius(true); break;
                        case "shrink": ScatterBrush.StepRadius(false); break;
                        case "radius": vm.ScatterRadiusInput = S("text", "2"); break;
                        case "look": vm.ExecuteToggleLook(); break;
                        case "lookread": vm.ExecuteReadLookMaterials(); return vm.LookStatus + " | rows: " + string.Join(", ", vm.LookRows.Select(r => r.From + ">" + r.To));
                        case "lookset": { vm.ExecuteAddLookRow(); var r = vm.LookRows[vm.LookRows.Count - 1]; r.From = S("from", ""); r.To = S("to", ""); r.Color = S("color", ""); vm.RefreshLookLive(); return vm.LookButtonLabel; }
                        case "lookload": vm.LookPresetInput = S("text", vm.LookPresetInput); vm.ExecuteLoadLookPreset(); return vm.LookStatus + " | rows: " + string.Join(", ", vm.LookRows.Select(r => r.From + ">" + r.To + (string.IsNullOrEmpty(r.Color) ? "" : " " + r.Color)));
                        case "looksave": vm.LookPresetInput = S("name", vm.LookPresetInput); vm.ExecuteSaveLookPreset(); return vm.LookStatus;
                        case "lookclear": vm.ExecuteClearLook(); return vm.LookStatus;
                        case "lookapply": vm.ExecuteApplyLook(); return vm.LookStatus;
                        case "selectpainted": vm.ExecuteSelectPainted(); return vm.GenerateStatus;
                        case "state": return $"armed={ScatterBrush.Armed} radius={ScatterBrush.Radius} box='{vm.ScatterRadiusInput}' status='{vm.GenerateStatus}'";
                        case "extras": vm.ExecuteToggleExtrasSection(); break;
                        case "recipes": vm.ExecuteToggleRecipesSection(); break;
                        case "presets": vm.ExecuteTogglePresetsSection(); break;
                        case "presetnext": vm.ExecutePresetCategoryNext(); return vm.PresetCategoryLabel + " | " + string.Join(", ", vm.PresetRows.Select(r => r.Preset.Id));
                        case "presetsearch": vm.PresetSearchTerm = S("text", "").Replace('_', ' '); return vm.PresetCategoryLabel + " | " + string.Join(", ", vm.PresetRows.Select(r => r.Preset.Id));
                        case "presetload":
                        {
                            var row = vm.PresetRows.FirstOrDefault(r => r.Preset.Id.Equals(S("id", ""), StringComparison.OrdinalIgnoreCase));
                            if (row == null) return "preset '" + S("id", "") + "' is not in the list as filtered now (" + vm.PresetRows.Count + " shown)";
                            row.ExecuteLoad();
                            return vm.GenerateStatus + " | rows: " + string.Join(", ", vm.Entries.Select(r => r.PrefabName)) + " | radius " + vm.ScatterRadiusInput + " scale " + vm.BrushScaleInput + " maxh '" + vm.MaxHeightInput + "'";
                        }
                        case "maxh": vm.MaxHeightInput = S("text", ""); return "max height box '" + vm.MaxHeightInput + "'";
                        case "generate": vm.ExecuteGenerate(); return vm.GenerateStatus;
                        case "reroll": vm.ExecuteReroll(); return vm.GenerateStatus;
                        case "sink": vm.SinkInput = S("text", ""); return "sink box '" + vm.SinkInput + "'";
                        case "jitter": vm.ScaleJitterInput = S("text", ""); return "random size box '" + vm.ScaleJitterInput + "'";
                        case "scale": vm.BrushScaleInput = S("text", "1"); return "scale box '" + vm.BrushScaleInput + "'";
                        case "sinknow": vm.ExecuteSinkNow(); return vm.GenerateStatus;
                        case "rowsink": { int i = (int)F("row", 0f); if (i < 0 || i >= vm.Entries.Count) return "no such row"; vm.Entries[i].SinkText = S("text", ""); return $"row {i} '{vm.Entries[i].PrefabName}' sink '{vm.Entries[i].SinkText}' size '{vm.Entries[i].ScaleText}' lay {vm.Entries[i].LayDown}"; }
                        case "rowlay": { int i = (int)F("row", 0f); if (i < 0 || i >= vm.Entries.Count) return "no such row"; vm.Entries[i].ExecuteToggleLay(); return $"row {i} '{vm.Entries[i].PrefabName}' {vm.Entries[i].LayLabel}"; }
                        case "save": vm.RecipeNameInput = S("name", vm.RecipeNameInput); vm.ExecuteSaveRecipe(); return vm.RecipeStatus;
                        case "recipeload": { var r = vm.RecipeRows.FirstOrDefault(x => string.Equals(x.Recipe.Name, S("name", ""), StringComparison.OrdinalIgnoreCase)); if (r == null) return "no such recipe"; r.ExecuteLoad(); return $"{vm.RecipeStatus} | scale '{vm.BrushScaleInput}' random '{vm.ScaleJitterInput}' sink '{vm.SinkInput}' maxh '{vm.MaxHeightInput}' rows: " + string.Join("; ", vm.Entries.Select(e => $"{e.PrefabName} x{e.CountText} size '{e.ScaleText}' sink '{e.SinkText}' lay {e.LayDown}")); }
                        case "recipedelete": { var r = vm.RecipeRows.FirstOrDefault(x => string.Equals(x.Recipe.Name, S("name", ""), StringComparison.OrdinalIgnoreCase)); if (r == null) return "no such recipe"; r.ExecuteDelete(); return vm.RecipeStatus; }
                        case "measure":
                        {
                            // Size and depth in the terrain of every piece selected: for checking sink and random size.
                            var sel = PrefabCreatorTool.Core.EntitySelector.GetManualSelection();
                            var lines = new List<string>();
                            foreach (var e in sel.Take(400))
                            {
                                if (!PlacementEngine.Measure(new[] { e }, out var mn, out var mx)) continue;
                                var gf = e.GetGlobalFrame();
                                float sc = (float)Math.Sqrt(gf.rotation.u.x * gf.rotation.u.x + gf.rotation.u.y * gf.rotation.u.y + gf.rotation.u.z * gf.rotation.u.z);
                                float ground = scene.GetTerrainHeight(new Vec2((mn.x + mx.x) * 0.5f, (mn.y + mx.y) * 0.5f), true);
                                lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}|{1:0.000}|{2:0.000}|{3:0.000}", e.Name, sc, mx.z - mn.z, ground - mn.z));
                            }
                            return "name|scale|height|bottom below terrain at its center\n" + string.Join("\n", lines);
                        }
                        case "resettle": vm.ExecuteResettle(); return vm.GenerateStatus;
                        case "add": vm.ExecuteAddEntry(); break;
                        default: return "pilesection do=brush|extras|recipes|add";
                    }
                    return $"brush={vm.ShowBrush} extras={vm.ShowExtras} recipes={vm.ShowRecipes} rows={vm.EntryCount}";
                }

                case "applypreset":
                    {
                        var ap = MaterialSwapTool.Core.MaterialSwapPreset.Load(S("name", "").Replace('_', ' '));
                        var sel = MaterialSwapTool.Core.EntitySelector.GetLiveManualSelection();
                        var ar = MaterialSwapTool.Core.MaterialSwapEngine.Apply(sel, ap.Rules, new MaterialSwapTool.Core.ApplyOptions());
                        return $"preset '{ap.Name}' rules={ap.Rules.Count} selected={sel.Count} touched={ar.EntitiesTouched} swapped={ar.MaterialsSwapped}";
                    }
                case "seasons":
                    {
                        if (!MaterialSwapTool.GUI.CulturePresetGeneratorLayer.IsOpen) MaterialSwapTool.GUI.CulturePresetGeneratorLayer.Open();
                        var svm = MaterialSwapTool.GUI.CulturePresetGeneratorLayer.DataSource;
                        if (svm == null) return "generator panel did not open";
                        switch (S("do", "show"))
                        {
                            case "cultures": svm.ExecuteShowCultureTab(); return "culture tab";
                            case "close": MaterialSwapTool.GUI.CulturePresetGeneratorLayer.Close(); return "closed";
                            case "flora": svm.ExecuteToggleSeasonFlora(); break;
                            case "outer": svm.ExecuteToggleSeasonOuter(); break;
                            case "mesh": svm.ExecuteToggleSeasonMesh(); break;
                            case "timber": svm.ExecuteToggleSeasonTimber(); break;
                            case "from": foreach (var i in svm.SeasonFromList) if (i.Key == S("text", "")) i.ExecuteChoose(); break;
                            case "to": foreach (var i in svm.SeasonToList) if (i.Key == S("text", "")) i.ExecuteChoose(); break;
                            case "generate": svm.SeasonNameInput = S("name", "").Replace('_', ' '); svm.ExecuteGenerateSeason(); return svm.StatusText;
                        }
                        svm.ExecuteShowSeasonTab();
                        return svm.SeasonSummary;
                    }
                case "pilepanel":
                    PrefabCreatorTool.GUI.PileGeneratorLayer.Toggle();
                    return "pile panel open=" + PrefabCreatorTool.GUI.PileGeneratorLayer.IsOpen;

                case "brush_cursor":
                    return ScatterBrush.TryCursor(scene, out var cur) ? $"cursor hit ({cur.x:0.00},{cur.y:0.00},{cur.z:0.00})" : "cursor ray hit nothing";

                case "frame":
                    return MaterialSwapTool.Core.EditorNavigation.FrameSelection(MaterialSwapTool.Core.SelectionMemory.GetSelection()) ?? "framed";
                case "brush_set":
                {
                    string msg = "kept list";
                    if (args.ContainsKey("recipe")) ScatterBrush.SetPaletteFromRecipe(S("recipe", ""), out msg);
                    else if (args.ContainsKey("list")) ScatterBrush.SetPaletteFromText(S("list", ""), out msg);
                    else if (B("selection", false)) ScatterBrush.SetPaletteFromSelection(selection, out msg);
                    ScatterBrush.Radius = F("radius", ScatterBrush.Radius);
                    ScatterBrush.PerStamp = (int)F("count", ScatterBrush.PerStamp);
                    ScatterBrush.ScaleMin = F("smin", ScatterBrush.ScaleMin);
                    ScatterBrush.ScaleMax = F("smax", ScatterBrush.ScaleMax);
                    ScatterBrush.Settle = B("settle", ScatterBrush.Settle);
                    ScatterBrush.TerrainOnly = B("terrainonly", ScatterBrush.TerrainOnly);
                    ScatterBrush.RemoveCollision = B("nophys", ScatterBrush.RemoveCollision);
                    return $"{msg} | list: {ScatterBrush.PaletteText()} | radius {ScatterBrush.Radius} per stamp {ScatterBrush.PerStamp} scale {ScatterBrush.ScaleMin}-{ScatterBrush.ScaleMax} settle {ScatterBrush.Settle} nophys {ScatterBrush.RemoveCollision}";
                }

                case "brush_line":
                {
                    float x0 = F("x0", 0f), y0 = F("y0", 0f), x1 = F("x1", x0), y1 = F("y1", y0);
                    float from = F("from", 50f);
                    float length = (float)Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
                    float step = Math.Max(0.3f, ScatterBrush.Radius * 0.75f);
                    int stamps = Math.Max(1, (int)(length / step) + 1);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    int made = 0, missed = 0;
                    for (int i = 0; i < stamps; i++)
                    {
                        float t = stamps == 1 ? 0f : (float)i / (stamps - 1);
                        if (!ScatterBrush.SurfaceBelow(scene, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, from, out var at)) { missed++; continue; }
                        if (!ScatterBrush.Painting && !ScatterBrush.BeginStroke(scene, at, out var err)) return "begin failed: " + err;
                        made += ScatterBrush.Stamp(scene, at);
                    }
                    var end = ScatterBrush.EndStroke();
                    sw.Stop();
                    _lastGenerated = ScatterBrush.LastStrokePieces.ToList();
                    return $"{stamps} stamp(s), {missed} missed, {made} piece(s) [{sw.ElapsedMilliseconds} ms]\n{end}\n"
                         + PlacementEngine.Clearance(scene, _lastGenerated.Concat(selection).ToList());
                }

                // Pile Generator (F5) through its real entry points.
                //   pilegen list=crate_a:6,bd_sack_a:4 radius=1.5 legacy=0 area=0 nophys=0
                // Single pile: one entity selected as the centre. Area: the floor selected.
                case "pilegen":
                {
                    var entries = new List<PrefabCreatorTool.Core.PileEntry>();
                    foreach (var item in S("list", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var kv = item.Split(':');
                        entries.Add(new PrefabCreatorTool.Core.PileEntry
                        {
                            PrefabName = kv[0],
                            Count = kv.Length > 1 ? int.Parse(kv[1], CultureInfo.InvariantCulture) : 1,
                            SnapToSurface = B("snap", true),
                            DeletePhysics = B("nophys", false),
                        });
                    }
                    if (selection.Count == 0) return "select the centre entity (or the floor for area=1) first";
                    PrefabCreatorTool.Core.PileGenerator.UseLegacySnap = B("legacy", false);
                    PrefabCreatorTool.Core.PileGenerator.ScaleMin = F("smin", 1f);
                    PrefabCreatorTool.Core.PileGenerator.ScaleMax = F("smax", F("smin", 1f));
                    // look=from>to;from>to  color=8a6f4d
                    var lk = new PrefabCreatorTool.Core.PileLook();
                    if (S("color", "").Length > 0) lk.Materials.Add(new PrefabCreatorTool.Core.PileMaterialSwap { From = "*", Color = S("color", "") });
                    foreach (var pair in S("look", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var ft = pair.Split('>');
                        if (ft.Length == 2) lk.Materials.Add(new PrefabCreatorTool.Core.PileMaterialSwap { From = ft[0], To = ft[1] });
                    }
                    PrefabCreatorTool.Core.PileGenerator.Look = lk;
                    PrefabCreatorTool.Core.PileGenerator.GenerateResult g;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    try
                    {
                        if (B("area", false))
                            g = PrefabCreatorTool.Core.PileGenerator.GenerateInArea(scene, selection, entries, S("name", "TestPile"));
                        else
                        {
                            float start = float.NaN;
                            try { start = selection[0].GetGlobalBoundingBox().max.z; } catch { }
                            g = PrefabCreatorTool.Core.PileGenerator.Generate(scene, selection[0].GetGlobalFrame(), entries, F("radius", 1.5f), S("name", "TestPile"), null, start);
                        }
                    }
                    finally { PrefabCreatorTool.Core.PileGenerator.UseLegacySnap = false; }
                    sw.Stop();
                    if (!g.Success) return "generate failed: " + g.Error;
                    _lastGenerated = g.Placed.ToList();
                    if (B("report", false))
                    {
                        var scales = g.Placed.Select(p => { try { return p.GetGlobalFrame().rotation.u.Length; } catch { return 0f; } }).ToList();
                        return $"placed {g.Placed.Count}; scale min {scales.Min():0.00} max {scales.Max():0.00}; materials: {string.Join(", ", PrefabCreatorTool.Core.PileLook.MaterialsOn(g.Placed))}; texture problems {g.TextureFailed.Count}; anchor '{g.AnchorEntity.Name}'";
                    }
                    var withFloor = g.Placed.Concat(selection).ToList();
                    return $"placed {g.Placed.Count}, landed by engine {g.Landed}, by ray fallback {g.LandedByRay}, failed {g.Failed.Count}, physics cleared {g.PhysicsCleared} [{sw.ElapsedMilliseconds} ms]\n"
                         + (g.Failed.Count > 0 ? string.Join("\n", g.Failed.Take(3)) + "\n" : "")
                         + PlacementEngine.Clearance(scene, withFloor);
                }

                // Re-Settle on the last generated pile (plus the selection as the floor for the check).
                case "resettle":
                {
                    var live = _lastGenerated.Where(e => e != null && e.Pointer != UIntPtr.Zero).ToList();
                    if (live.Count == 0) return "nothing generated yet";
                    PrefabCreatorTool.Core.PileGenerator.UseLegacySnap = B("legacy", false);
                    PrefabCreatorTool.Core.PileGenerator.SettleResult r;
                    float keepH = PrefabCreatorTool.Core.PileGenerator.MaxHeight;
                    if (args.ContainsKey("maxh")) PrefabCreatorTool.Core.PileGenerator.MaxHeight = Math.Max(0f, F("maxh", 0f));
                    try { r = PrefabCreatorTool.Core.PileGenerator.SettleDown(scene, live); }
                    finally { PrefabCreatorTool.Core.PileGenerator.UseLegacySnap = false; PrefabCreatorTool.Core.PileGenerator.MaxHeight = keepH; }
                    return $"resettle moved {r.Moved}, missed {r.Missed}, skipped {r.Skipped}, pushed down {r.PushedDown}, too tall {r.TooTall}, highest top above ground {r.HighestAboveGround:0.00} [{r.Millis} ms for {r.Pieces} piece(s)]\n" + PlacementEngine.Clearance(scene, live.Concat(selection).ToList());
                }

                case "isolate":
                    return MaterialSwapTool.Core.IsolationManager.Toggle();

                case "undo":
                    return BannerlordSceneToolkit.EditUndo.UndoLast().message;

                case "frames":
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (var e in PlacementEngine.TopLevel(selection))
                    {
                        var f = e.GetGlobalFrame();
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "{0} o=({1:0.000},{2:0.000},{3:0.000}) s=({4:0.000},{5:0.000},{6:0.000}) f=({7:0.000},{8:0.000},{9:0.000}) u=({10:0.000},{11:0.000},{12:0.000})",
                            e.Name, f.origin.x, f.origin.y, f.origin.z,
                            f.rotation.s.x, f.rotation.s.y, f.rotation.s.z,
                            f.rotation.f.x, f.rotation.f.y, f.rotation.f.z,
                            f.rotation.u.x, f.rotation.u.y, f.rotation.u.z));
                    }
                    return sb.Length == 0 ? "nothing selected" : sb.ToString();
                }

                default:
                    return "unknown command '" + verb + "'";
            }
        }
    }
}
