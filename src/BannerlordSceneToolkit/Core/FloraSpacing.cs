using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MaterialSwapTool.Core;
using PrefabSwapperTool.Core;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using Path = System.IO.Path;
using BinaryWriter = System.IO.BinaryWriter;
using EntitySelector = MaterialSwapTool.Core.EntitySelector;

namespace BannerlordSceneToolkit
{
    // "Too-close flora": removes painted flora (trees, bushes...) that stands closer than a set
    // distance to another one, and nothing else. Three ways to say where:
    //   - Whole scene
    //   - Marked terrain nodes (click nodes on and off)
    //   - Brush (paint the area)
    // Painted flora lives in the scene's flora.bin and the engine has no call to remove single
    // plants, so the work is done on that file through SceneRoundTrip (save, edit, load again).
    // Marks are only a list of circles and node numbers kept here until Apply or Clear.
    //
    // flora.bin ('FLR2', layout found 2026-11-16): u32 payload size (file size - 8), u32 record
    // count, then per record u32 name length, kind name, 84 bytes = u32 + 4x4 float matrix (rows
    // side, forward, up, origin) + 16 more bytes. Everything not understood is copied through.
    public static class FloraSpacing
    {
        public enum AreaMode { WholeScene, Nodes, Brush }
        public enum MarkTool { Off, Brush, Nodes }

        // ---- settings (the panel writes these)
        public static float MinDistance = 2.5f;
        public static string KindFilter = "tree";       // words separated by commas; empty = every kind
        public static string KindDistances = "";        // "oak=4, pine=3"
        public static bool KeepLarger = true;           // false = random
        public static AreaMode Area = AreaMode.WholeScene;
        public static MarkTool Tool = MarkTool.Off;
        public static float BrushRadius = 12f;
        public static bool ShowPreview = true;

        public struct Circle { public float X, Y, R; }
        public static readonly List<Circle> Circles = new List<Circle>();
        public static readonly HashSet<long> Nodes = new HashSet<long>();
        public static string LastMessage = "";
        public static Func<bool> OwnerOpen;

        private const int Payload = 84;

        public class Rec { public string Name; public byte[] Body; public float X, Y, Z, Scale; }
        public class FloraFile { public List<Rec> Recs = new List<Rec>(); public byte[] Tail = new byte[0]; }

        public static FloraFile Read(string path)
        {
            byte[] d = File.ReadAllBytes(path);
            if (d.Length < 12 || d[0] != (byte)'F' || d[1] != (byte)'L' || d[2] != (byte)'R' || d[3] != (byte)'2')
                throw new InvalidDataException("flora.bin is not in the expected FLR2 format.");
            int count = BitConverter.ToInt32(d, 8);
            var f = new FloraFile();
            int off = 12;
            for (int i = 0; i < count; i++)
            {
                if (off + 4 > d.Length) throw new InvalidDataException("flora.bin ends early at record " + i + ".");
                int n = BitConverter.ToInt32(d, off);
                if (n < 0 || n > 200 || off + 4 + n + Payload > d.Length) throw new InvalidDataException("flora.bin has an unexpected record layout at record " + i + ".");
                var r = new Rec { Name = Encoding.ASCII.GetString(d, off + 4, n), Body = new byte[Payload] };
                Buffer.BlockCopy(d, off + 4 + n, r.Body, 0, Payload);
                float sx = BitConverter.ToSingle(r.Body, 4), sy = BitConverter.ToSingle(r.Body, 8), sz = BitConverter.ToSingle(r.Body, 12);
                r.Scale = (float)Math.Sqrt(sx * sx + sy * sy + sz * sz);
                r.X = BitConverter.ToSingle(r.Body, 4 + 48); r.Y = BitConverter.ToSingle(r.Body, 4 + 52); r.Z = BitConverter.ToSingle(r.Body, 4 + 56);
                f.Recs.Add(r);
                off += 4 + n + Payload;
            }
            f.Tail = new byte[d.Length - off];
            Buffer.BlockCopy(d, off, f.Tail, 0, f.Tail.Length);
            return f;
        }

        public static void Write(string path, FloraFile f, List<Rec> recs)
        {
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, Encoding.ASCII, true))
                {
                    foreach (var r in recs)
                    {
                        var nb = Encoding.ASCII.GetBytes(r.Name);
                        w.Write(nb.Length); w.Write(nb); w.Write(r.Body);
                    }
                    w.Write(f.Tail);
                }
                byte[] body = ms.ToArray();
                using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                using (var w = new BinaryWriter(fs))
                {
                    w.Write(Encoding.ASCII.GetBytes("FLR2"));
                    w.Write(body.Length + 4);
                    w.Write(recs.Count);
                    w.Write(body);
                }
            }
        }

        // ---- the spacing pass
        public class Plan
        {
            public int Records, Matched, InArea, Removed;
            public Dictionary<string, int> ByKind = new Dictionary<string, int>();
            public HashSet<int> Drop = new HashSet<int>();
            public string Summary()
            {
                string kinds = string.Join(", ", ByKind.OrderByDescending(k => k.Value).Take(6).Select(k => k.Value + " " + k.Key));
                if (ByKind.Count > 6) kinds += ", ...";
                return $"{Removed} of {InArea} plants in the area are too close and would go ({Matched} of {Records} painted plants match the kind filter)." + (Removed > 0 ? " " + kinds + "." : "");
            }
        }

        private static List<string> Words(string text) =>
            (text ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim().ToLowerInvariant()).Where(s => s.Length > 0).ToList();

        public static bool ParseKindDistances(string text, out List<KeyValuePair<string, float>> list, out string error)
        {
            list = new List<KeyValuePair<string, float>>(); error = null;
            foreach (var part in (text ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=');
                if (kv.Length != 2 || kv[0].Trim().Length == 0 || !float.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || v <= 0f)
                { error = $"'{part.Trim()}' is not in the form name=distance (for example oak=4)."; return false; }
                list.Add(new KeyValuePair<string, float>(kv[0].Trim().ToLowerInvariant(), v));
            }
            return true;
        }

        public static long NodeKey(int ix, int iy) => ((long)ix << 32) | (uint)iy;

        private static bool InArea(Rec r, AreaMode mode, List<Circle> circles, HashSet<long> nodes, float nodeSize)
        {
            if (mode == AreaMode.WholeScene) return true;
            if (mode == AreaMode.Nodes)
                return nodeSize > 0f && nodes.Contains(NodeKey((int)Math.Floor(r.X / nodeSize), (int)Math.Floor(r.Y / nodeSize)));
            foreach (var c in circles)
            {
                float dx = r.X - c.X, dy = r.Y - c.Y;
                if (dx * dx + dy * dy <= c.R * c.R) return true;
            }
            return false;
        }

        // Every matching plant gets a distance (MinDistance, or a KindDistances entry whose text
        // its kind name contains). Two matching plants clash when they are closer, measured flat,
        // than the larger of their two distances. Plants in the area are visited largest first
        // (or in random order) and one is dropped only when it clashes with a plant that stays.
        // Matching plants outside the area are never dropped but still count as neighbors.
        public static Plan MakePlan(FloraFile f, AreaMode mode, List<Circle> circles, HashSet<long> nodes, float nodeSize, out string error)
        {
            var plan = new Plan { Records = f.Recs.Count };
            if (!ParseKindDistances(KindDistances, out var kd, out error)) return null;
            var words = Words(KindFilter);
            float baseDist = Math.Max(0.05f, MinDistance);
            var cand = new List<int>();
            var rad = new Dictionary<int, float>();
            for (int i = 0; i < f.Recs.Count; i++)
            {
                string n = f.Recs[i].Name.ToLowerInvariant();
                if (words.Count > 0 && !words.Any(w => n.Contains(w))) continue;
                float d = baseDist;
                foreach (var k in kd) if (n.Contains(k.Key)) { d = k.Value; break; }
                cand.Add(i); rad[i] = d;
            }
            plan.Matched = cand.Count;
            float cell = Math.Max(0.05f, rad.Count > 0 ? rad.Values.Max() : baseDist);
            var grid = new Dictionary<long, List<int>>();
            Func<int, long> key = i => NodeKey((int)Math.Floor(f.Recs[i].X / cell), (int)Math.Floor(f.Recs[i].Y / cell));
            Action<int> put = i => { long k = key(i); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(i); };
            Func<int, bool> clash = i =>
            {
                int cx = (int)Math.Floor(f.Recs[i].X / cell), cy = (int)Math.Floor(f.Recs[i].Y / cell);
                for (int gx = cx - 1; gx <= cx + 1; gx++)
                    for (int gy = cy - 1; gy <= cy + 1; gy++)
                    {
                        if (!grid.TryGetValue(NodeKey(gx, gy), out var l)) continue;
                        foreach (int j in l)
                        {
                            float d = Math.Max(rad[i], rad[j]);
                            float dx = f.Recs[i].X - f.Recs[j].X, dy = f.Recs[i].Y - f.Recs[j].Y;
                            if (dx * dx + dy * dy < d * d) return true;
                        }
                    }
                return false;
            };
            var order = new List<int>();
            foreach (int i in cand)
            {
                if (InArea(f.Recs[i], mode, circles, nodes, nodeSize)) order.Add(i); else put(i);
            }
            plan.InArea = order.Count;
            var rng = new Random(1);
            for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); int t = order[i]; order[i] = order[j]; order[j] = t; }
            if (KeepLarger) order = order.OrderByDescending(i => f.Recs[i].Scale).ToList();
            foreach (int i in order)
            {
                if (clash(i))
                {
                    plan.Drop.Add(i);
                    string n = f.Recs[i].Name;
                    plan.ByKind[n] = plan.ByKind.TryGetValue(n, out int c) ? c + 1 : 1;
                }
                else put(i);
            }
            plan.Removed = plan.Drop.Count;
            return plan;
        }

        // ---- marks
        public static float NodeSize(Scene scene, out int nx, out int ny)
        {
            nx = ny = 0;
            try
            {
                scene.GetTerrainData(out Vec2i dim, out float size, out int _, out int _);
                nx = dim.X; ny = dim.Y;
                return size;
            }
            catch { return 0f; }
        }

        public static void ClearMarks() { Circles.Clear(); Nodes.Clear(); _preview = null; }

        public static string MarksText()
        {
            if (Area == AreaMode.WholeScene) return "Area: the whole scene.";
            if (Area == AreaMode.Nodes) return $"Area: {Nodes.Count} marked terrain node(s).";
            return $"Area: {Circles.Count} brush stamp(s).";
        }

        // ---- preview (from the scene's flora.bin as last saved)
        private class PreviewData { public List<Vec3> Points = new List<Vec3>(); public string Text; }
        private static PreviewData _preview;
        public static string PreviewText => _preview?.Text ?? "";

        public static string Preview()
        {
            _preview = null;
            if (!EntitySelector.HasOpenScene) return "No scene is open.";
            var scene = EntitySelector.CurrentScene;
            string dir = SceneRoundTrip.SceneDir(scene);
            if (dir == null || !File.Exists(Path.Combine(dir, "flora.bin"))) return "This scene has no saved flora file yet. Save the scene, then preview.";
            if (Area == AreaMode.Nodes && Nodes.Count == 0) return "No terrain nodes are marked. Switch Mark nodes on and click the nodes.";
            if (Area == AreaMode.Brush && Circles.Count == 0) return "Nothing is painted. Switch the brush on and hold Left Ctrl over the area.";
            try
            {
                var f = Read(Path.Combine(dir, "flora.bin"));
                float ns = NodeSize(scene, out _, out _);
                var plan = MakePlan(f, Area, Circles, Nodes, ns, out string error);
                if (plan == null) return error;
                var p = new PreviewData();
                foreach (int i in plan.Drop) p.Points.Add(new Vec3(f.Recs[i].X, f.Recs[i].Y, f.Recs[i].Z, 0f));
                p.Text = plan.Summary() + " Counted from the scene as last saved" + (plan.Removed > 0 ? "; red poles mark them." : ".");
                _preview = p;
                return p.Text;
            }
            catch (Exception ex) { return "Could not read flora.bin: " + ex.Message; }
        }

        // ---- apply
        public static bool Apply(out string message)
        {
            if (Area == AreaMode.Nodes && Nodes.Count == 0) { message = "No terrain nodes are marked. Switch Mark nodes on and click the nodes."; return false; }
            if (Area == AreaMode.Brush && Circles.Count == 0) { message = "Nothing is painted. Switch the brush on and hold Left Ctrl over the area."; return false; }
            if (!ParseKindDistances(KindDistances, out _, out message)) return false;
            if (!EntitySelector.HasOpenScene) { message = "No scene is open."; return false; }
            float ns = NodeSize(EntitySelector.CurrentScene, out _, out _);
            var mode = Area; var circles = Circles.ToList(); var nodes = new HashSet<long>(Nodes);
            Tool = MarkTool.Off;
            bool ok = SceneRoundTrip.Start("Too-close flora", new[] { "flora.bin" }, dir =>
            {
                string path = Path.Combine(dir, "flora.bin");
                if (!File.Exists(path)) throw new InvalidOperationException("the scene has no flora.bin (no painted flora).");
                var f = Read(path);
                var plan = MakePlan(f, mode, circles, nodes, ns, out string err);
                if (plan == null) throw new InvalidOperationException(err);
                if (plan.Removed == 0) return "Too-close flora: nothing to remove. " + plan.Summary();
                var kept = new List<Rec>();
                for (int i = 0; i < f.Recs.Count; i++) if (!plan.Drop.Contains(i)) kept.Add(f.Recs[i]);
                Write(path, f, kept);
                int back = Read(path).Recs.Count;
                if (back != kept.Count) throw new InvalidOperationException("the new flora file did not read back correctly.");
                string kinds = string.Join(", ", plan.ByKind.OrderByDescending(k => k.Value).Take(6).Select(k => k.Value + " " + k.Key));
                return $"Too-close flora: removed {plan.Removed} of {plan.InArea} plants in the area ({kinds}). {back} painted plants remain.";
            }, out message);
            if (ok) { message = "Working: the scene is saved, changed on disk and loaded again. This takes a moment."; _preview = null; }
            return ok;
        }

        // ---- per-frame: marking and drawing
        private static float _held;
        private static bool _blocked;
        private static Vec3 _lastStamp;
        private static bool _hasLast;
        private static float _resizeHeld, _resizeNext;

        public static void Tick(float dt, bool typing)
        {
            if (Tool != MarkTool.Off && OwnerOpen != null)
            {
                bool open = false;
                try { open = OwnerOpen(); } catch { }
                if (!open) Tool = MarkTool.Off;
            }
            if (!EntitySelector.HasOpenScene || SceneRoundTrip.Busy) return;
            bool panelOpen = false;
            try { panelOpen = OwnerOpen != null && OwnerOpen(); } catch { }
            if (!panelOpen) return;
            var scene = EntitySelector.CurrentScene;

            DrawMarks(scene);
            if (Tool == MarkTool.Off) { _held = 0f; _blocked = false; _hasLast = false; return; }

            bool have = ScatterBrush.TryCursor(scene, out var cursor);
            if (Tool == MarkTool.Brush)
            {
                if (!typing) TickResize(dt);
                bool down = !typing && Input.IsKeyDown(InputKey.LeftControl);
                bool erase = down && Input.IsKeyDown(InputKey.LeftShift);
                if (!down) { _held = 0f; _blocked = false; _hasLast = false; }
                else
                {
                    _held += dt;
                    foreach (var k in new[] { InputKey.S, InputKey.Z, InputKey.Y, InputKey.C, InputKey.V, InputKey.X, InputKey.A, InputKey.D, InputKey.LeftMouseButton, InputKey.RightMouseButton })
                        if (Input.IsKeyDown(k)) { _blocked = true; break; }
                }
                if (have) Ring(cursor, BrushRadius, erase ? 0xFFFF5050u : (down && !_blocked ? 0xFFFF9A2Eu : 0xFF4FD36Au), scene);
                if (!down || _blocked || _held < 0.15f || !have) return;
                float step = Math.Max(0.5f, BrushRadius * 0.5f);
                if (_hasLast && new Vec2(cursor.x - _lastStamp.x, cursor.y - _lastStamp.y).Length < step) return;
                _lastStamp = cursor; _hasLast = true;
                if (erase)
                    Circles.RemoveAll(c => { float dx = c.X - cursor.x, dy = c.Y - cursor.y; return dx * dx + dy * dy <= BrushRadius * BrushRadius; });
                else
                    Circles.Add(new Circle { X = cursor.x, Y = cursor.y, R = BrushRadius });
                Area = AreaMode.Brush;
                _preview = null;
            }
            else if (Tool == MarkTool.Nodes)
            {
                float ns = NodeSize(scene, out int nx, out int ny);
                if (ns <= 0f || !have) return;
                int ix = (int)Math.Floor(cursor.x / ns), iy = (int)Math.Floor(cursor.y / ns);
                if (ix < 0 || iy < 0 || ix >= nx || iy >= ny) return;
                NodeOutline(scene, ix, iy, ns, 0xFFFFFFFFu, 0.6f);
                if (!typing && Input.IsKeyDown(InputKey.LeftControl) && Input.IsKeyPressed(InputKey.LeftMouseButton))
                {
                    long k = NodeKey(ix, iy);
                    if (!Nodes.Remove(k)) Nodes.Add(k);
                    Area = AreaMode.Nodes;
                    _preview = null;
                }
            }
        }

        private static void TickResize(float dt)
        {
            bool shrink = Input.IsKeyDown(InputKey.OpenBraces), grow = Input.IsKeyDown(InputKey.CloseBraces);
            if (shrink == grow) { _resizeHeld = 0f; _resizeNext = 0f; return; }
            bool step = _resizeHeld <= 0f;
            _resizeHeld += Math.Max(dt, 0.001f);
            if (!step && _resizeHeld >= 0.35f) { _resizeNext -= dt; if (_resizeNext <= 0f) { step = true; _resizeNext = 0.06f; } }
            if (!step) return;
            BrushRadius = (float)Math.Round(Math.Max(1f, Math.Min(300f, BrushRadius * (grow ? 1.15f : 1f / 1.15f))), 1);
        }

        private static float Ground(Scene scene, float x, float y)
        {
            try { return scene.GetTerrainHeight(new Vec2(x, y), true); } catch { return 0f; }
        }

        private static void Ring(Vec3 c, float r, uint color, Scene scene)
        {
            int n = r > 40f ? 48 : 28;
            Vec3 prev = default; bool has = false;
            for (int i = 0; i <= n; i++)
            {
                double a = i * 2.0 * Math.PI / n;
                float x = c.x + (float)Math.Cos(a) * r, y = c.y + (float)Math.Sin(a) * r;
                var p = new Vec3(x, y, Ground(scene, x, y) + 0.25f, 0f);
                if (has) DebugDraw.Line(prev, p, color);
                prev = p; has = true;
            }
        }

        private static void NodeOutline(Scene scene, int ix, int iy, float ns, uint color, float lift)
        {
            float x0 = ix * ns, y0 = iy * ns;
            const int seg = 8;
            for (int side = 0; side < 4; side++)
            {
                Vec3 prev = default; bool has = false;
                for (int i = 0; i <= seg; i++)
                {
                    float t = i / (float)seg * ns, x, y;
                    switch (side) { case 0: x = x0 + t; y = y0; break; case 1: x = x0 + ns; y = y0 + t; break; case 2: x = x0 + ns - t; y = y0 + ns; break; default: x = x0; y = y0 + ns - t; break; }
                    var p = new Vec3(x, y, Ground(scene, x, y) + lift, 0f);
                    if (has) DebugDraw.Line(prev, p, color);
                    prev = p; has = true;
                }
            }
        }

        private static void DrawMarks(Scene scene)
        {
            Vec3 cam;
            try { cam = scene.LastFinalRenderCameraPosition; } catch { return; }
            if (Area == AreaMode.Brush || Tool == MarkTool.Brush)
            {
                // Nearest stamps only: a long stroke is hundreds of rings.
                int drawn = 0;
                foreach (var c in Circles.OrderBy(c => (c.X - cam.x) * (c.X - cam.x) + (c.Y - cam.y) * (c.Y - cam.y)))
                {
                    if (drawn++ >= 60) break;
                    Ring(new Vec3(c.X, c.Y, 0f, 0f), c.R, 0xFFE0B040u, scene);
                }
            }
            if (Area == AreaMode.Nodes || Tool == MarkTool.Nodes)
            {
                float ns = NodeSize(scene, out _, out _);
                if (ns > 0f)
                    foreach (long k in Nodes) NodeOutline(scene, (int)(k >> 32), (int)(uint)k, ns, 0xFFE0B040u, 0.4f);
            }
            if (ShowPreview && _preview != null)
            {
                int drawn = 0;
                foreach (var p in _preview.Points.OrderBy(p => (p.x - cam.x) * (p.x - cam.x) + (p.y - cam.y) * (p.y - cam.y)))
                {
                    if (drawn++ >= 400) break;
                    DebugDraw.Line(p, p + new Vec3(0f, 0f, 9f, 0f), 0xFFFF3030u);
                }
            }
        }

        // For the test hook: mark without a mouse.
        public static void AddCircle(float x, float y, float r) { Circles.Add(new Circle { X = x, Y = y, R = r }); Area = AreaMode.Brush; _preview = null; }
        public static void ToggleNode(int ix, int iy) { long k = NodeKey(ix, iy); if (!Nodes.Remove(k)) Nodes.Add(k); Area = AreaMode.Nodes; _preview = null; }
    }
}
