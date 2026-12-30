using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using BannerlordSceneToolkit;
using Path = System.IO.Path;

namespace PrefabSwapperTool.Core
{
    // OUTER MESH SHAPES (2026-12-30).
    //
    // The engine can only ray-test collision bodies. An outer mesh (mountain, border, far
    // cliff) has none, so the Placement tools could only ignore it or treat it as its bounding
    // box - a box as tall as the whole mountain. Its real triangles are baked from the asset
    // packages into small .bshape files (Tools/MeshShapes/Bake-MeshShapes.ps1) and read here.
    // A piece then lands on the visible surface.
    //
    // Only meshes that have a file are handled; everything else behaves as before.
    // Files: <module>\MeshShapes\<metamesh name>.bshape, and the same folder name under
    // Documents\Mount and Blade II Bannerlord\BannerlordSceneToolkit for your own additions.
    public static class MeshShapes
    {
        internal class Shape
        {
            public float[] V;   // x y z per vertex, mesh local
            public int[] I;     // three per triangle
        }

        private static readonly Dictionary<string, Shape> Loaded = new Dictionary<string, Shape>(StringComparer.OrdinalIgnoreCase);
        private static HashSet<string> _available;
        private static string[] _dirs;

        private static string[] Dirs
        {
            get
            {
                if (_dirs != null) return _dirs;
                var module = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "..", ".."));
                _dirs = new[]
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "BannerlordSceneToolkit", "MeshShapes"),
                    Path.Combine(module, "MeshShapes"),
                };
                return _dirs;
            }
        }

        private static HashSet<string> Available
        {
            get
            {
                if (_available != null) return _available;
                var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var d in Dirs)
                {
                    try
                    {
                        if (!Directory.Exists(d)) continue;
                        foreach (var f in Directory.GetFiles(d, "*.bshape")) set.Add(Path.GetFileNameWithoutExtension(f));
                    }
                    catch (Exception ex) { Log.Warn("[Shapes] could not list " + d + ": " + ex.Message); }
                }
                Log.Info($"[Shapes] {set.Count} outer mesh shape file(s) available.");
                _available = set;
                return set;
            }
        }

        public static int AvailableCount => Available.Count;

        private static Shape Get(string name)
        {
            if (string.IsNullOrEmpty(name) || !Available.Contains(name)) return null;
            if (Loaded.TryGetValue(name, out var s)) return s;
            s = null;
            foreach (var d in Dirs)
            {
                var path = Path.Combine(d, name.ToLowerInvariant() + ".bshape");
                if (!File.Exists(path)) continue;
                try
                {
                    using (var br = new System.IO.BinaryReader(File.OpenRead(path)))
                    {
                        var magic = br.ReadBytes(4);
                        if (magic.Length != 4 || magic[0] != 'B' || magic[1] != 'S' || magic[2] != 'H' || magic[3] != '1') throw new InvalidDataException("not a BSH1 file");
                        int nv = br.ReadInt32(), nt = br.ReadInt32();
                        if (nv <= 0 || nt <= 0 || nv > 5000000 || nt > 5000000) throw new InvalidDataException("bad counts");
                        var v = new float[nv * 3]; var i = new int[nt * 3];
                        var buf = br.ReadBytes(nv * 12); if (buf.Length != nv * 12) throw new InvalidDataException("file cut short");
                        Buffer.BlockCopy(buf, 0, v, 0, buf.Length);
                        buf = br.ReadBytes(nt * 12); if (buf.Length != nt * 12) throw new InvalidDataException("file cut short");
                        Buffer.BlockCopy(buf, 0, i, 0, buf.Length);
                        foreach (var k in i) if (k < 0 || k >= nv) throw new InvalidDataException("bad index");
                        s = new Shape { V = v, I = i };
                    }
                    break;
                }
                catch (Exception ex) { Log.Warn($"[Shapes] could not read {path}: {ex.Message}"); }
            }
            Loaded[name] = s;
            return s;
        }

        // The triangles of one entity in the world, binned on a flat grid so a vertical ray
        // only looks at the few triangles over its spot.
        public class Placed
        {
            private float[] _t;          // 9 floats per triangle, world
            private int[][] _cells;
            private float _x0, _y0, _cell;
            private int _nx, _ny;
            public Vec3 Min, Max;
            public int Triangles;
            public string Names;

            // Highest point of the surface under (x, y) that is not above zStart.
            public bool TopBelow(float x, float y, float zStart, out float z)
            {
                z = float.NegativeInfinity;
                int cx = (int)((x - _x0) / _cell), cy = (int)((y - _y0) / _cell);
                if (cx < 0 || cy < 0 || cx >= _nx || cy >= _ny) return false;
                var list = _cells[cy * _nx + cx];
                if (list == null) return false;
                foreach (int t in list)
                {
                    int o = t * 9;
                    float ax = _t[o], ay = _t[o + 1], bx = _t[o + 3], by = _t[o + 4], cxx = _t[o + 6], cyy = _t[o + 7];
                    float d = (by - cyy) * (ax - cxx) + (cxx - bx) * (ay - cyy);
                    if (Math.Abs(d) < 1e-12f) continue;   // seen edge on
                    float u = ((by - cyy) * (x - cxx) + (cxx - bx) * (y - cyy)) / d;
                    float v = ((cyy - ay) * (x - cxx) + (ax - cxx) * (y - cyy)) / d;
                    float w = 1f - u - v;
                    const float e = -1e-4f;
                    if (u < e || v < e || w < e) continue;
                    float h = u * _t[o + 2] + v * _t[o + 5] + w * _t[o + 8];
                    if (h <= zStart && h > z) z = h;
                }
                return z > float.NegativeInfinity;
            }

            // First place a ray from a to b comes down through the surface. The surface is
            // walked as a height field: sample along the ray, and where the ray goes from above
            // the surface to below it, close in on the crossing. A ray that starts under the
            // surface (camera inside the mountain) hits nothing.
            public bool RayHit(Vec3 a, Vec3 b, out float dist, out Vec3 hit)
            {
                dist = 0f; hit = default;
                var d = b - a; float len = d.Length;
                if (!(len > 1e-3f)) return false;
                d = d * (1f / len);
                float t0 = 0f, t1 = len;
                if (!Slab(a.x, d.x, Min.x, Max.x, ref t0, ref t1)) return false;
                if (!Slab(a.y, d.y, Min.y, Max.y, ref t0, ref t1)) return false;
                if (!Slab(a.z, d.z, Min.z - 0.5f, Max.z + 0.5f, ref t0, ref t1)) return false;
                float step = Math.Max(0.25f, _cell * 0.5f);
                if ((t1 - t0) / step > 6000f) step = (t1 - t0) / 6000f;
                bool wasAbove = false; float prev = t0;
                for (float t = t0; t <= t1 + step; t += step)
                {
                    float tt = Math.Min(t, t1);
                    float x = a.x + d.x * tt, y = a.y + d.y * tt, z = a.z + d.z * tt;
                    if (!TopBelow(x, y, float.MaxValue, out float h)) { wasAbove = false; prev = tt; if (tt >= t1) break; continue; }
                    if (z > h) { wasAbove = true; prev = tt; if (tt >= t1) break; continue; }
                    if (!wasAbove) { prev = tt; if (tt >= t1) break; continue; }
                    float lo = prev, hi = tt;
                    for (int i = 0; i < 14; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        float mx = a.x + d.x * mid, my = a.y + d.y * mid, mz = a.z + d.z * mid;
                        if (TopBelow(mx, my, float.MaxValue, out float mh) && mz <= mh) hi = mid; else lo = mid;
                    }
                    dist = hi;
                    float hx = a.x + d.x * hi, hy = a.y + d.y * hi;
                    hit = new Vec3(hx, hy, TopBelow(hx, hy, float.MaxValue, out float hz) ? hz : a.z + d.z * hi);
                    return true;
                }
                return false;
            }

            private static bool Slab(float o, float d, float min, float max, ref float t0, ref float t1)
            {
                if (Math.Abs(d) < 1e-9f) return o >= min && o <= max;
                float p = (min - o) / d, q = (max - o) / d;
                if (p > q) { var tmp = p; p = q; q = tmp; }
                if (p > t0) t0 = p;
                if (q < t1) t1 = q;
                return t0 <= t1;
            }

            internal static Placed Build(List<KeyValuePair<Shape, MatrixFrame>> parts, string names)
            {
                int total = 0;
                foreach (var p in parts) total += p.Key.I.Length / 3;
                if (total == 0) return null;
                var t = new float[total * 9];
                int n = 0;
                float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
                foreach (var p in parts)
                {
                    var f = p.Value; var s = p.Key;
                    var w = new float[s.V.Length];
                    for (int i = 0; i < s.V.Length; i += 3)
                    {
                        float lx = s.V[i], ly = s.V[i + 1], lz = s.V[i + 2];
                        float x = f.origin.x + f.rotation.s.x * lx + f.rotation.f.x * ly + f.rotation.u.x * lz;
                        float y = f.origin.y + f.rotation.s.y * lx + f.rotation.f.y * ly + f.rotation.u.y * lz;
                        float z = f.origin.z + f.rotation.s.z * lx + f.rotation.f.z * ly + f.rotation.u.z * lz;
                        w[i] = x; w[i + 1] = y; w[i + 2] = z;
                        if (x < minX) minX = x; if (x > maxX) maxX = x;
                        if (y < minY) minY = y; if (y > maxY) maxY = y;
                        if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
                    }
                    for (int i = 0; i < s.I.Length; i++)
                    {
                        int k = s.I[i] * 3;
                        t[n++] = w[k]; t[n++] = w[k + 1]; t[n++] = w[k + 2];
                    }
                }
                if (!(maxX > minX) || !(maxY > minY) || float.IsNaN(minZ) || float.IsInfinity(maxX - minX)) return null;

                var placed = new Placed { _t = t, Triangles = total, Names = names, Min = new Vec3(minX, minY, minZ), Max = new Vec3(maxX, maxY, maxZ) };
                // About four triangles a cell on average, at most 512 cells a side.
                float area = (maxX - minX) * (maxY - minY);
                float cell = (float)Math.Sqrt(area / Math.Max(1f, total / 4f));
                cell = Math.Max(cell, Math.Max(maxX - minX, maxY - minY) / 512f);
                if (!(cell > 1e-4f)) cell = 1f;
                placed._cell = cell; placed._x0 = minX; placed._y0 = minY;
                placed._nx = Math.Max(1, (int)Math.Ceiling((maxX - minX) / cell));
                placed._ny = Math.Max(1, (int)Math.Ceiling((maxY - minY) / cell));
                var lists = new List<int>[placed._nx * placed._ny];
                for (int tri = 0; tri < total; tri++)
                {
                    int o = tri * 9;
                    float tx0 = Math.Min(t[o], Math.Min(t[o + 3], t[o + 6])), tx1 = Math.Max(t[o], Math.Max(t[o + 3], t[o + 6]));
                    float ty0 = Math.Min(t[o + 1], Math.Min(t[o + 4], t[o + 7])), ty1 = Math.Max(t[o + 1], Math.Max(t[o + 4], t[o + 7]));
                    int c0 = Clamp((int)((tx0 - minX) / cell), placed._nx), c1 = Clamp((int)((tx1 - minX) / cell), placed._nx);
                    int r0 = Clamp((int)((ty0 - minY) / cell), placed._ny), r1 = Clamp((int)((ty1 - minY) / cell), placed._ny);
                    for (int r = r0; r <= r1; r++)
                        for (int c = c0; c <= c1; c++)
                        {
                            var l = lists[r * placed._nx + c];
                            if (l == null) lists[r * placed._nx + c] = l = new List<int>(4);
                            l.Add(tri);
                        }
                }
                placed._cells = new int[lists.Length][];
                for (int i = 0; i < lists.Length; i++) if (lists[i] != null) placed._cells[i] = lists[i].ToArray();
                return placed;
            }

            private static int Clamp(int v, int n) => v < 0 ? 0 : (v >= n ? n - 1 : v);
        }

        // Placed shapes are kept between operations: an outer mesh does not move while pieces
        // are being settled onto it. The key includes its frame, so a moved or resized one is
        // rebuilt.
        private class Entry { public string Key; public Placed Shape; public int Age; }
        private static readonly Dictionary<UIntPtr, Entry> Cache = new Dictionary<UIntPtr, Entry>();
        private static int _clock;

        // ---- every outer mesh of the open scene, for the mouse ray of the brush and of Pick 2
        // Points. Listed again every 10 seconds while one of them is in use, so an outer mesh
        // that was added, moved or deleted is picked up without anything having to tell us.
        private static List<Placed> _sceneShapes = new List<Placed>();
        private static UIntPtr _sceneShapesFor = UIntPtr.Zero;
        private static DateTime _sceneShapesAt = DateTime.MinValue;

        private static List<Placed> SceneShapes(Scene scene)
        {
            if (scene == null || Available.Count == 0) return _sceneShapes;
            if (scene.Pointer == _sceneShapesFor && (DateTime.UtcNow - _sceneShapesAt).TotalSeconds < 10.0) return _sceneShapes;
            var list = new List<Placed>();
            try
            {
                var all = new List<GameEntity>();
                scene.GetEntities(ref all);
                foreach (var e in all)
                {
                    try
                    {
                        if (e == null || e.Pointer == UIntPtr.Zero || e.MultiMeshComponentCount <= 0 || e.HasBody()) continue;
                        var p = For(e);
                        if (p != null) list.Add(p);
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Log.Warn("[Shapes] could not list the scene's outer meshes: " + ex.Message); }
            _sceneShapes = list; _sceneShapesFor = scene.Pointer; _sceneShapesAt = DateTime.UtcNow;
            return list;
        }

        // Nearest outer mesh surface along the ray from a to b.
        public static bool RayCast(Scene scene, Vec3 a, Vec3 b, out float dist, out Vec3 hit)
        {
            dist = float.MaxValue; hit = default;
            try
            {
                foreach (var s in SceneShapes(scene))
                    if (s.RayHit(a, b, out float d, out Vec3 h) && d < dist) { dist = d; hit = h; }
            }
            catch (Exception ex) { Log.Warn("[Shapes] ray failed: " + ex.Message); }
            return dist < float.MaxValue;
        }

        // Highest outer mesh surface under (x, y), not above fromZ.
        public static bool TopBelow(Scene scene, float x, float y, float fromZ, out float z)
        {
            z = float.NegativeInfinity;
            try
            {
                foreach (var s in SceneShapes(scene))
                    if (x >= s.Min.x && x <= s.Max.x && y >= s.Min.y && y <= s.Max.y && s.TopBelow(x, y, fromZ, out float h) && h > z) z = h;
            }
            catch { }
            return z > float.NegativeInfinity;
        }

        // null when this entity has no baked shape (nearly everything).
        public static Placed For(GameEntity e)
        {
            try
            {
                if (e == null || e.Pointer == UIntPtr.Zero || Available.Count == 0) return null;
                int count = e.MultiMeshComponentCount;
                if (count <= 0) return null;

                var global = e.GetGlobalFrame();
                var parts = new List<KeyValuePair<Shape, MatrixFrame>>();
                var names = new System.Text.StringBuilder();
                var key = new System.Text.StringBuilder();
                for (int m = 0; m < count; m++)
                {
                    var meta = e.GetMetaMesh(m);
                    if (meta == null || !meta.IsValid) continue;
                    string name = null;
                    try { name = meta.GetName(); } catch { }
                    var shape = Get(name);
                    if (shape == null) continue;
                    var frame = global;
                    try { var local = meta.Frame; frame = global.TransformToParent(local); } catch { }
                    parts.Add(new KeyValuePair<Shape, MatrixFrame>(shape, frame));
                    if (names.Length > 0) names.Append(", ");
                    names.Append(name);
                    key.Append(name).Append('|');
                    key.Append(frame.origin.x.ToString("R")).Append(',').Append(frame.origin.y.ToString("R")).Append(',').Append(frame.origin.z.ToString("R")).Append(',');
                    key.Append(frame.rotation.s.x.ToString("R")).Append(',').Append(frame.rotation.s.y.ToString("R")).Append(',').Append(frame.rotation.s.z.ToString("R")).Append(',');
                    key.Append(frame.rotation.f.x.ToString("R")).Append(',').Append(frame.rotation.f.y.ToString("R")).Append(',').Append(frame.rotation.f.z.ToString("R")).Append(',');
                    key.Append(frame.rotation.u.x.ToString("R")).Append(',').Append(frame.rotation.u.y.ToString("R")).Append(',').Append(frame.rotation.u.z.ToString("R")).Append(';');
                }
                if (parts.Count == 0) return null;

                _clock++;
                string k = key.ToString();
                if (Cache.TryGetValue(e.Pointer, out var hit) && hit.Key == k) { hit.Age = _clock; return hit.Shape; }

                var placed = Placed.Build(parts, names.ToString());
                Cache[e.Pointer] = new Entry { Key = k, Shape = placed, Age = _clock };
                if (Cache.Count > 64)
                {
                    UIntPtr oldest = UIntPtr.Zero; int age = int.MaxValue;
                    foreach (var kv in Cache) if (kv.Value.Age < age) { age = kv.Value.Age; oldest = kv.Key; }
                    Cache.Remove(oldest);
                }
                if (placed != null) Log.Info($"[Shapes] '{e.Name}' uses the baked shape of {placed.Names}: {placed.Triangles} triangle(s).");
                return placed;
            }
            catch (Exception ex) { Log.Warn("[Shapes] failed on an entity: " + ex.Message); return null; }
        }
    }
}
