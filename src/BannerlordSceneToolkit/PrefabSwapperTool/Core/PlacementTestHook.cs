using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TaleWorlds.Engine;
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

            var opt = new PlacementEngine.Options
            {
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
                        case "add": vm.ExecuteAddEntry(); break;
                        default: return "pilesection do=brush|extras|recipes|add";
                    }
                    return $"brush={vm.ShowBrush} extras={vm.ShowExtras} recipes={vm.ShowRecipes} rows={vm.EntryCount}";
                }

                case "pilepanel":
                    PrefabCreatorTool.GUI.PileGeneratorLayer.Toggle();
                    return "pile panel open=" + PrefabCreatorTool.GUI.PileGeneratorLayer.IsOpen;

                case "brush_cursor":
                    return ScatterBrush.TryCursor(scene, out var cur) ? $"cursor hit ({cur.x:0.00},{cur.y:0.00},{cur.z:0.00})" : "cursor ray hit nothing";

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
                    try { r = PrefabCreatorTool.Core.PileGenerator.SettleDown(scene, live); }
                    finally { PrefabCreatorTool.Core.PileGenerator.UseLegacySnap = false; }
                    return $"resettle moved {r.Moved}, missed {r.Missed}, skipped {r.Skipped}\n" + PlacementEngine.Clearance(scene, live.Concat(selection).ToList());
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
