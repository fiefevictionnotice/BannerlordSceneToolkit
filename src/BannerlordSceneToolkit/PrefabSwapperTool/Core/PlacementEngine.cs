using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using BannerlordSceneToolkit;

namespace PrefabSwapperTool.Core
{
    // F4 Placement: "let it fall" (Drop / Settle / Pile) and line alignment.
    //
    // WHY THIS EXISTS NEXT TO RaycastPlacement, WHICH DID THE SAME JOB AND WAS RETIRED.
    // RaycastPlacement (Snap to Surface / Snap Into Pile) was pulled from F6 on 2026-08-18 as
    // "not good enough". Read against what a falling object does, it had four faults, and none
    // of them was a tuning problem:
    //
    //   1. ONE RAY, AT THE ORIGIN. It asked "what is under the pivot" and nothing else. A plank
    //      whose ends rest on two crates has nothing under its middle, so it went to the ground.
    //      A crate half over an edge only knew about the half its pivot was on.
    //   2. THE ORIGIN WAS PUT ON THE SURFACE, not the underside. Any prop whose pivot is not at
    //      its base ended up sunk in (pivot in the middle) or floating (pivot below the mesh).
    //   3. IT NEVER IGNORED ITSELF. TryCast took an ignoreSelf argument and did not use it. The
    //      cast started above the entity's own box and the first thing under that point is the
    //      entity's own collision, so a prop with a body "landed" on its own top.
    //   4. THE TILT CAME FROM THREE RAYS 15 cm APART around that one hit. On an edge, a step or
    //      a gap between two props that triangle straddles a height jump and the "surface
    //      normal" is noise, so pieces came out at random angles.
    //
    //   Also: rays only see collision bodies, and a lot of small clutter has none, so piles
    //   fell straight through the props they were meant to land on.
    //
    // WHAT THIS DOES INSTEAD. The piece and what is under it are both sampled on a grid across
    // the piece's whole footprint:
    //
    //   underside(x,y)  the lowest point of the piece itself at that spot (ray UP at the piece)
    //   support(x,y)    the highest thing under it at that spot (ray DOWN at everything else)
    //
    // The smallest difference is how far it can fall before something touches. That is the
    // Drop. Settle then asks whether the piece would stay put: if its middle is not above the
    // points it rests on, it tips over the nearest edge of that support until something else
    // touches, and repeats. No simulation, no time steps - at most a dozen passes.
    //
    // WHAT COUNTS AS SOLID. Measured in the editor, not assumed: GameEntity.RayHitEntity and
    // the scene raycasts both test COLLISION BODIES only, and the engine offers no way to read
    // a mesh's triangles. So:
    //   - anything with a collision body is measured exactly, by ray, against that body;
    //   - a prop with a mesh but NO body is treated as its oriented bounding box. That is exact
    //     for crates and planks, close for sacks and barrels, and generous for odd shapes -
    //     but it means a pile no longer falls straight through collision-less clutter.
    public static class PlacementEngine
    {
        public enum ShapeMode { Auto, Box }

        public class Options
        {
            // Tip the piece until it rests (Settle). Off = straight drop, rotation untouched.
            public bool Tilt = true;
            // A piece that would have to lean further than this is left flat where it landed.
            public float MaxTiltDegrees = 50f;
            // Land on props that have no collision too (their bounding boxes stand in for them).
            public bool UseMeshSupports = true;
            // How the piece's own underside is measured: Auto = its collision body where it has
            // one and its bounding box where it does not; Box = always the bounding box.
            public ShapeMode Shape = ShapeMode.Auto;
            // Move the whole selection as one rigid piece.
            public bool AsGroup = false;
            // 0 = settle until balanced. 2 or 3 = keep tipping until the piece touches in that
            // many separate places (a tool leant on a rack: its foot and the beam).
            public int MinContacts = 0;
            // With MinContacts: the contacts must be on at least two different things (the
            // terrain counts as one thing) when a second thing is within reach.
            public bool SeparateSupports = false;
            // Land on the terrain alone: every entity is ignored as a support, with or without
            // collision. For floor pieces painted side by side, which otherwise climb onto each
            // other and tip. The piece's own underside is still measured.
            public bool TerrainOnly = false;
            // Max height above ground, in metres. 0 = off. After a piece has come to rest,
            // its top may be at most this far above the ground under it; a piece that is
            // higher is pushed straight down into the pile. See LimitHeight.
            public float MaxHeight = 0f;
            // Work out how high each piece ends up above the ground even with MaxHeight off
            // (Result.HighestAboveGround). Costs one extra look under every piece.
            public bool MeasureHeight = false;
            // Sink: once a piece has come to rest (and Max Height has had its say) it is pushed
            // straight down by SinkFraction of its own height as it lies, plus SinkMeters, into
            // whatever it rests on. The pieces that follow land on where it ended up.
            public float SinkFraction = 0f, SinkMeters = 0f;
            // Per piece instead of the two above (Re-Settle of many pieces): x = fraction,
            // y = meters for that entity.
            public Func<GameEntity, Vec2> SinkOf;
        }

        // Returns how far the piece was pushed down, in meters (0 = not at all).
        private static float ApplySink(Body body, Options opt)
        {
            try
            {
                float frac = opt.SinkFraction, meters = opt.SinkMeters;
                if (opt.SinkOf != null && body.Roots.Count == 1) { var v = opt.SinkOf(body.Roots[0]); frac = v.x; meters = v.y; }
                if (frac <= 0f && meters <= 0f) return 0f;
                float height = Math.Max(0f, body.WMax.z - body.WMin.z);
                float down = Math.Max(0f, Math.Min(1f, frac)) * height + Math.Max(0f, meters);
                if (!Finite(down) || down < 0.001f) return 0f;
                down = Math.Min(down, 10f);
                body.Translate(V(0f, 0f, -down));
                return down;
            }
            catch { return 0f; }
        }

        // false = the pre-2026-12-31 way of finding what is under a point (every solid near the
        // work area is asked, one after another). Kept for A/B timing from the test hook; the
        // answers are the same.
        public static bool UseGrid = true;

        public class Result
        {
            public bool Success;
            public string Error;
            public int Moved;
            public int LeftFlat;          // settle gave up (tilt limit) - dropped, not tipped
            public int FewerContacts;     // forced-contact settle stopped short
            public string FewerWhy;
            public string RestingOn;      // one piece only: what it ended up touching
            public int NothingBelow;
            // Max height: pieces pushed down into the pile, and pieces that still stand higher
            // than the limit because they are taller than it on their own.
            public int PushedDown, TooTall, Sunk;
            public float MaxHeight;
            // Highest top above the ground under it, over all pieces (NaN = not measured).
            public float HighestAboveGround = float.NaN;
            // Timing: pieces handled, the whole operation, and the part spent reading the scene.
            public int Pieces;
            public long Millis = -1, WorldMillis;
            public List<string> Failed = new List<string>();
            public StringBuilder Diag = new StringBuilder();

            private static int CountOf(string text, string what)
            {
                int n = 0;
                for (int i = text.IndexOf(what, StringComparison.Ordinal); i >= 0; i = text.IndexOf(what, i + what.Length, StringComparison.Ordinal)) n++;
                return n;
            }

            public string Summary(string verb)
            {
                if (!Success) return Error ?? (verb + " failed.");
                var s = $"{verb}: {Moved} piece(s).";
                if (LeftFlat > 0) s += $" {LeftFlat} would have leaned past the tilt limit and were left flat.";
                if (FewerContacts > 0) s += $" {FewerContacts} could not reach the asked number of contacts ({FewerWhy}).";
                // Supports: Separate Things. Say so when a piece fell back to the ordinary settle.
                string d = Diag.ToString();
                int noSecond = CountOf(d, "could not reach a second thing"), oneOnly = CountOf(d, "only one thing under it");
                if (noSecond > 0) s += $" WARNING: {noSecond} could not be tipped onto a second thing (Max Lean reached or it kept slipping off) and rest on one thing only. Raise Max Lean or move the piece closer to the edge.";
                if (oneOnly > 0) s += $" {oneOnly} had only one thing under them, so Separate Things did nothing there.";
                if (NothingBelow > 0) s += $" {NothingBelow} had nothing below them.";
                if (MaxHeight > 0f)
                {
                    s += $" Max height {MaxHeight:0.##} m: {PushedDown} pushed down into the pile.";
                    if (TooTall > 0) s += $" {TooTall} taller than the limit on their own; they stand on the ground and stick out above it.";
                }
                if (Failed.Count > 0) s += $" {Failed.Count} failed: {Failed[0]}";
                if (RestingOn != null) s += " " + RestingOn;
                if (Millis >= 0) s += $" Took {Millis} ms for {Pieces} piece(s).";
                return s;
            }
        }

        // ------------------------------------------------------------------ small maths

        private static Vec3 V(float x, float y, float z) => new Vec3(x, y, z, 0f);
        private static readonly Vec3 Up = new Vec3(0f, 0f, 1f, 0f);
        private static readonly Vec3 Down = new Vec3(0f, 0f, -1f, 0f);

        private static float Dot(Vec3 a, Vec3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        private static Vec3 Cross(Vec3 a, Vec3 b) => V(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        private static float Len(Vec3 v) => (float)Math.Sqrt(Dot(v, v));
        private static Vec3 Norm(Vec3 v) { var l = Len(v); return l < 1e-8f ? V(0f, 0f, 0f) : V(v.x / l, v.y / l, v.z / l); }
        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        private static bool Finite(Vec3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);

        // Rodrigues: turn v about the unit axis a.
        private static Vec3 Rotate(Vec3 v, Vec3 a, float angle)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            var cr = Cross(a, v);
            float d = Dot(a, v) * (1f - c);
            return V(v.x * c + cr.x * s + a.x * d, v.y * c + cr.y * s + a.y * d, v.z * c + cr.z * s + a.z * d);
        }

        // ------------------------------------------------------------------ pieces

        // One entity that has a shape of its own: its frame, its local box, and that box in the
        // world. The world box is worked out here from the frame rather than asked of the
        // engine, so it is right in the same instant the entity was moved.
        private class Part
        {
            public GameEntity E;
            public UIntPtr Ptr;
            public Vec3 O, S, F, U;           // global frame
            public Vec3 I0, I1, I2;           // rows of the inverse of [S F U]
            public Vec3 Min, Max;             // local box
            public Vec3 WMin, WMax;           // world box
            public bool Ok;
            public bool HasBody;
            // Real triangles of an outer mesh without collision (see MeshShapes). Set only on
            // supports, never on the pieces being moved.
            public MeshShapes.Placed Shape;

            public static Part From(GameEntity e)
            {
                var p = new Part { E = e, Ptr = e.Pointer };
                try
                {
                    try { p.HasBody = e.HasBody(); } catch { p.HasBody = false; }

                    bool have = false;
                    if (SafeLocalBox(e, out var bmin, out var bmax) && Usable(bmin, bmax)) { p.Min = bmin; p.Max = bmax; have = true; }

                    // A body can be bigger than the mesh, and a physics-only entity has no mesh
                    // box at all - so the body's own box is folded in.
                    if (p.HasBody)
                    {
                        try
                        {
                            var pb = e.GetLocalPhysicsBoundingBox(false);
                            if (Usable(pb.min, pb.max))
                            {
                                if (!have) { p.Min = pb.min; p.Max = pb.max; have = true; }
                                else
                                {
                                    p.Min = V(Math.Min(p.Min.x, pb.min.x), Math.Min(p.Min.y, pb.min.y), Math.Min(p.Min.z, pb.min.z));
                                    p.Max = V(Math.Max(p.Max.x, pb.max.x), Math.Max(p.Max.y, pb.max.y), Math.Max(p.Max.z, pb.max.z));
                                }
                            }
                        }
                        catch { }
                    }
                    if (!have) return p;
                    p.Ok = p.Refresh();
                }
                catch { p.Ok = false; }
                return p;
            }

            // The engine's GetLocalBoundingBox reads through a null pointer on some entities
            // (crash 2026-12-30, Shift+End in CC_88_battle_testing: access violation at 0xf8
            // inside the native call, entity pointer valid). A native access violation only
            // reaches a catch block that carries these two attributes, so the read lives in
            // its own small method: such an entity is skipped (no shape) instead of taking
            // the editor down.
            [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
            [System.Security.SecurityCritical]
            private static bool SafeLocalBox(GameEntity e, out Vec3 min, out Vec3 max)
            {
                min = max = V(0f, 0f, 0f);
                try
                {
                    var box = e.GetLocalBoundingBox();
                    min = box.min; max = box.max;
                    return true;
                }
                catch (Exception ex)
                {
                    string name = "?";
                    try { name = e.Name; } catch { }
                    Log.Warn($"[Placement] could not read the bounding box of '{name}' ({ex.GetType().Name}); it is treated as having no shape.");
                    return false;
                }
            }

            private static bool Usable(Vec3 min, Vec3 max)
            {
                if (!Finite(min) || !Finite(max)) return false;
                float dx = max.x - min.x, dy = max.y - min.y, dz = max.z - min.z;
                if (dx < 0f || dy < 0f || dz < 0f) return false;
                float big = Math.Max(dx, Math.Max(dy, dz));
                return big >= 1e-4f && big <= 5000f;
            }

            public bool Refresh()
            {
                var f = E.GetGlobalFrame();
                O = f.origin; S = f.rotation.s; F = f.rotation.f; U = f.rotation.u;
                var fu = Cross(F, U);
                float det = Dot(S, fu);
                if (!Finite(det) || Math.Abs(det) < 1e-12f) return false;
                I0 = fu * (1f / det);
                I1 = Cross(U, S) * (1f / det);
                I2 = Cross(S, F) * (1f / det);

                WMin = V(float.MaxValue, float.MaxValue, float.MaxValue);
                WMax = V(float.MinValue, float.MinValue, float.MinValue);
                for (int i = 0; i < 8; i++)
                {
                    var w = Corner(i);
                    WMin = V(Math.Min(WMin.x, w.x), Math.Min(WMin.y, w.y), Math.Min(WMin.z, w.z));
                    WMax = V(Math.Max(WMax.x, w.x), Math.Max(WMax.y, w.y), Math.Max(WMax.z, w.z));
                }
                return Finite(WMin) && Finite(WMax);
            }

            public Vec3 Corner(int i)
            {
                float x = (i & 1) == 0 ? Min.x : Max.x;
                float y = (i & 2) == 0 ? Min.y : Max.y;
                float z = (i & 4) == 0 ? Min.z : Max.z;
                return O + S * x + F * y + U * z;
            }

            // Vertical ray against the oriented box. Returns the distance to where it enters.
            public bool RayBox(Vec3 origin, Vec3 dir, out float t)
            {
                t = 0f;
                var rel = origin - O;
                var lo = V(Dot(I0, rel), Dot(I1, rel), Dot(I2, rel));
                var ld = V(Dot(I0, dir), Dot(I1, dir), Dot(I2, dir));
                float t0 = 0f, t1 = float.MaxValue;
                if (!Slab(lo.x, ld.x, Min.x, Max.x, ref t0, ref t1)) return false;
                if (!Slab(lo.y, ld.y, Min.y, Max.y, ref t0, ref t1)) return false;
                if (!Slab(lo.z, ld.z, Min.z, Max.z, ref t0, ref t1)) return false;
                t = t0;
                return true;
            }

            private static bool Slab(float o, float d, float min, float max, ref float t0, ref float t1)
            {
                if (Math.Abs(d) < 1e-9f) return o >= min && o <= max;
                float a = (min - o) / d, b = (max - o) / d;
                if (a > b) { var tmp = a; a = b; b = tmp; }
                if (a > t0) t0 = a;
                if (b < t1) t1 = b;
                return t0 <= t1;
            }
        }

        // What gets moved as one rigid thing: one or more top-level entities plus everything
        // under them.
        private class Body
        {
            public List<GameEntity> Roots = new List<GameEntity>();
            public List<Part> Parts = new List<Part>();
            public HashSet<UIntPtr> Pointers = new HashSet<UIntPtr>();
            public Vec3 WMin, WMax;
            public string Name;

            public static Body From(IEnumerable<GameEntity> roots)
            {
                var b = new Body();
                foreach (var r in roots)
                {
                    if (!EntitySelector.IsValidEntity(r)) continue;
                    b.Roots.Add(r);
                    var all = new List<GameEntity> { r };
                    try { r.GetChildrenRecursive(ref all); } catch { }
                    foreach (var e in all)
                    {
                        if (!EntitySelector.IsValidEntity(e) || !b.Pointers.Add(e.Pointer)) continue;
                        // A parent's bounding box covers its children, so an empty parent would
                        // read as one big solid block. Only entities with a body or a mesh of
                        // their own have a shape.
                        var p = Part.From(e);
                        bool ownMesh = false;
                        try { ownMesh = e.MultiMeshComponentCount > 0; } catch { }
                        if (p.Ok && (p.HasBody || ownMesh)) b.Parts.Add(p);
                    }
                }
                b.Name = b.Roots.Count == 0 ? "(nothing)" : (b.Roots.Count == 1 ? Safe(() => b.Roots[0].Name) : b.Roots.Count + " entities");
                b.RefreshBox();
                return b;
            }

            public bool HasShape => Parts.Count > 0;

            public void Refresh()
            {
                foreach (var p in Parts) p.Refresh();
                RefreshBox();
            }

            private void RefreshBox()
            {
                WMin = V(float.MaxValue, float.MaxValue, float.MaxValue);
                WMax = V(float.MinValue, float.MinValue, float.MinValue);
                foreach (var p in Parts)
                {
                    WMin = V(Math.Min(WMin.x, p.WMin.x), Math.Min(WMin.y, p.WMin.y), Math.Min(WMin.z, p.WMin.z));
                    WMax = V(Math.Max(WMax.x, p.WMax.x), Math.Max(WMax.y, p.WMax.y), Math.Max(WMax.z, p.WMax.z));
                }
            }

            public Vec3 Center => (WMin + WMax) * 0.5f;

            public List<MatrixFrame> Frames() => Roots.Select(r => r.GetGlobalFrame()).ToList();

            public void Restore(List<MatrixFrame> frames)
            {
                for (int i = 0; i < Roots.Count && i < frames.Count; i++)
                {
                    var f = frames[i];
                    Roots[i].SetGlobalFrame(ref f, true);
                }
                Refresh();
            }

            public void Translate(Vec3 delta)
            {
                foreach (var r in Roots)
                {
                    var f = r.GetGlobalFrame();
                    f.origin = f.origin + delta;
                    r.SetGlobalFrame(ref f, true);
                }
                Refresh();
            }

            // Turn about an axis through a point. Basis vectors are rotated as they are, so their
            // lengths - this engine's encoding of scale - are untouched.
            public void RotateAbout(Vec3 pivot, Vec3 axis, float angle)
            {
                foreach (var r in Roots)
                {
                    var f = r.GetGlobalFrame();
                    var rot = new Mat3(Rotate(f.rotation.s, axis, angle), Rotate(f.rotation.f, axis, angle), Rotate(f.rotation.u, axis, angle));
                    var nf = new MatrixFrame(rot, pivot + Rotate(f.origin - pivot, axis, angle));
                    r.SetGlobalFrame(ref nf, true);
                }
                Refresh();
            }

            // Resize about a point. Scale lives in the lengths of the basis vectors. With an
            // axis, only the part of each vector that runs along it is stretched (length only).
            public void ScaleAbout(Vec3 pivot, float k, Vec3 axis, bool alongAxisOnly)
            {
                Vec3 S(Vec3 v) => alongAxisOnly ? v + axis * (Dot(v, axis) * (k - 1f)) : v * k;
                foreach (var r in Roots)
                {
                    var f = r.GetGlobalFrame();
                    var nf = new MatrixFrame(new Mat3(S(f.rotation.s), S(f.rotation.f), S(f.rotation.u)), pivot + S(f.origin - pivot));
                    r.SetGlobalFrame(ref nf, true);
                }
                Refresh();
            }

            public void SyncEditor()
            {
                foreach (var r in Roots) EditorFrameSync.Sync(r);
            }
        }

        private static string Safe(Func<string> f) { try { return f() ?? ""; } catch { return ""; } }

        // Keeps only the top-most selected entities: with a prefab and one of its children both
        // selected, moving both would move the child twice.
        public static List<GameEntity> TopLevel(List<GameEntity> selection)
        {
            var valid = selection.Where(EntitySelector.IsValidEntity).ToList();
            var set = new HashSet<UIntPtr>(valid.Select(e => e.Pointer));
            var result = new List<GameEntity>();
            var seen = new HashSet<UIntPtr>();
            foreach (var e in valid)
            {
                bool under = false;
                try
                {
                    var p = e.Parent; int guard = 0;
                    while (p != null && p.Pointer != UIntPtr.Zero && guard++ < 64)
                    {
                        if (set.Contains(p.Pointer)) { under = true; break; }
                        p = p.Parent;
                    }
                }
                catch { }
                if (!under && seen.Add(e.Pointer)) result.Add(e);
            }
            return result;
        }

        // ------------------------------------------------------------------ the world under a piece

        // Buckets of parts by where they are on the ground, so that "what is under this point"
        // only has to look at the few parts over that point instead of at every part near the
        // work area. Part of the 2026-12-31 speed-up, see World.
        private sealed class Grid
        {
            private readonly float _inv;
            private readonly Dictionary<long, List<Part>> _cells = new Dictionary<long, List<Part>>();

            public Grid(float cell) { _inv = 1f / cell; }

            public int Cell(float v) => (int)Math.Floor(v * _inv);
            private static long Key(int ix, int iy) => ((long)ix << 32) ^ (uint)iy;

            public void Add(Part p, int x0, int x1, int y0, int y1)
            {
                for (int ix = x0; ix <= x1; ix++)
                    for (int iy = y0; iy <= y1; iy++)
                    {
                        long k = Key(ix, iy);
                        if (!_cells.TryGetValue(k, out var list)) { list = new List<Part>(4); _cells[k] = list; }
                        list.Add(p);
                    }
            }

            public void Remove(Part p, int x0, int x1, int y0, int y1)
            {
                for (int ix = x0; ix <= x1; ix++)
                    for (int iy = y0; iy <= y1; iy++)
                        if (_cells.TryGetValue(Key(ix, iy), out var list)) list.Remove(p);
            }

            public List<Part> At(float x, float y)
            {
                _cells.TryGetValue(Key(Cell(x), Cell(y)), out var list);
                return list;
            }

            public void Clear() => _cells.Clear();
        }

        // Everything with a visible shape near the work area, gathered ONCE per operation. The
        // scene can hold tens of thousands of entities and walking them per ray would be the
        // whole cost of the tool.
        //
        // SPEED (2026-12-31, "settle one by one is VERY SLOW over 100 entities"). Gathering once
        // was not enough: SupportAt still walked the whole gathered list for every sample point
        // of every pass of every piece. With a few hundred pieces selected across a map the
        // list is every solid in that area, so the cost was pieces x samples x solids. The
        // parts are now also kept in two grids by their ground box (1 m cells for ordinary
        // props, 16 m cells for buildings and walls; the few things wider than that in a
        // plain list), and a sample only asks the parts whose cell it is in, tallest first, and
        // stops at the first answer nothing lower can beat. The tests on each part are
        // unchanged, so the answers are the same; only when two things are at exactly the same
        // height under a point can the one named as the support differ from before.
        //
        // What is in the grids: every part that does not move during the operation, from the
        // start; a moved piece from the moment it has come to rest (Landed). A piece that has
        // not fallen yet is not looked up at all, which is what Waiting already meant.
        private class World
        {
            public Scene Scene;
            public List<Part> Meshes = new List<Part>();
            public Dictionary<UIntPtr, Part> ByPtr = new Dictionary<UIntPtr, Part>();
            public bool UseMeshes;

            // Pieces of this operation that have not fallen yet. They are still hanging where the
            // user left them, so they must not catch anything: a pole dropped into a pile landed
            // on crates that were themselves still waiting in the air, and was left floating
            // when they fell away (measured). A piece counts as solid once it has come to rest.
            public HashSet<UIntPtr> Waiting = new HashSet<UIntPtr>();

            // Every piece of this operation, fallen or not. "The ground" for Max Height is
            // whatever is left when these are taken away.
            public HashSet<UIntPtr> Moving = new HashSet<UIntPtr>();

            // Counters for the timing line: points asked, parts looked at, rays shot.
            public long Queries, Tests, Rays;

            private const float FineCell = 1f, CoarseCell = 16f;
            private const int MaxCellsPerPart = 64;
            private const float GridLimit = 1e7f;
            private readonly Grid _fine = new Grid(FineCell), _coarse = new Grid(CoarseCell);
            private readonly List<Part> _huge = new List<Part>();

            private struct Spot { public int Level, X0, X1, Y0, Y1; }   // Level: 0 fine, 1 coarse, 2 huge
            private readonly Dictionary<Part, Spot> _spots = new Dictionary<Part, Spot>();

            private static bool Cells(Grid g, Part p, out Spot s)
            {
                s = new Spot { X0 = g.Cell(p.WMin.x), X1 = g.Cell(p.WMax.x), Y0 = g.Cell(p.WMin.y), Y1 = g.Cell(p.WMax.y) };
                long n = ((long)s.X1 - s.X0 + 1) * ((long)s.Y1 - s.Y0 + 1);
                return n >= 1 && n <= MaxCellsPerPart;
            }

            // remember: keep where the part was put, so it can be taken out again (moved pieces).
            private void Index(Part p, bool remember)
            {
                Spot s;
                bool sane = Math.Abs(p.WMin.x) < GridLimit && Math.Abs(p.WMin.y) < GridLimit && Math.Abs(p.WMax.x) < GridLimit && Math.Abs(p.WMax.y) < GridLimit;
                if (sane && Cells(_fine, p, out s)) { s.Level = 0; _fine.Add(p, s.X0, s.X1, s.Y0, s.Y1); }
                else if (sane && Cells(_coarse, p, out s)) { s.Level = 1; _coarse.Add(p, s.X0, s.X1, s.Y0, s.Y1); }
                else { s = new Spot { Level = 2 }; _huge.Add(p); }
                if (remember) _spots[p] = s;
            }

            private void Unindex(Part p)
            {
                if (!_spots.TryGetValue(p, out var s)) return;
                if (s.Level == 0) _fine.Remove(p, s.X0, s.X1, s.Y0, s.Y1);
                else if (s.Level == 1) _coarse.Remove(p, s.X0, s.X1, s.Y0, s.Y1);
                else _huge.Remove(p);
                _spots.Remove(p);
            }

            // The piece has come to rest where it is now: from here on it catches the others.
            public void Landed(Body body)
            {
                foreach (var ptr in body.Pointers) Waiting.Remove(ptr);
                foreach (var p in body.Parts)
                {
                    if (!ByPtr.TryGetValue(p.Ptr, out var mine) || !ReferenceEquals(mine, p)) continue;
                    Unindex(p);
                    Index(p, true);
                }
            }

            // One more piece of this operation, made after the world was gathered (Pile
            // Generator). It waits, like the others, until Landed is called for it.
            public void AddMoving(Body body)
            {
                foreach (var ptr in body.Pointers) { Moving.Add(ptr); Waiting.Add(ptr); }
                foreach (var p in body.Parts)
                    if ((p.HasBody || UseMeshes) && !ByPtr.ContainsKey(p.Ptr)) { Meshes.Add(p); ByPtr[p.Ptr] = p; }
            }

            // Take a piece of this operation out again (it is about to be moved by other code).
            public void Forget(Body body)
            {
                foreach (var ptr in body.Pointers) { Moving.Remove(ptr); Waiting.Remove(ptr); }
                foreach (var p in body.Parts)
                {
                    if (!ByPtr.TryGetValue(p.Ptr, out var mine) || !ReferenceEquals(mine, p)) continue;
                    Unindex(p);
                    ByPtr.Remove(p.Ptr);
                    Meshes.Remove(p);
                }
            }

            // Terrain Only: nothing but the ground is ever landed on.
            public void ClearSupports()
            {
                Meshes.Clear(); ByPtr.Clear();
                _fine.Clear(); _coarse.Clear(); _huge.Clear(); _spots.Clear();
            }

            public static World Build(Scene scene, Vec3 min, Vec3 max, bool useMeshes, IEnumerable<Body> alwaysInclude)
            {
                var w = new World { Scene = scene, UseMeshes = useMeshes };

                // The pieces being moved are added from their OWN part objects, below, because
                // those are the ones kept up to date as the pieces move. A second copy made here
                // would keep the box from before the move, and the next piece would look for
                // the last one where it used to be (measured: three crates dropped together all
                // went to the ground instead of stacking).
                var moving = w.Moving;
                foreach (var b in alwaysInclude) foreach (var ptr in b.Pointers) moving.Add(ptr);

                var all = new List<GameEntity>();
                scene.GetEntities(ref all);
                foreach (var e in all)
                {
                    if (!EntitySelector.IsValidEntity(e) || moving.Contains(e.Pointer)) continue;
                    try
                    {
                        var p = Part.From(e);
                        if (!p.Ok) continue;
                        if (p.WMax.x < min.x || p.WMin.x > max.x || p.WMax.y < min.y || p.WMin.y > max.y) continue;
                        if (p.WMin.z > max.z) continue;
                        // An outer mesh with a baked shape is solid whatever Bodyless says:
                        // its surface is known exactly, unlike a bounding box.
                        if (!p.HasBody) p.Shape = MeshShapes.For(e);
                        if (!p.HasBody && p.Shape == null && (!useMeshes || e.MultiMeshComponentCount <= 0)) continue;
                        w.Meshes.Add(p);
                        w.ByPtr[p.Ptr] = p;
                        w.Index(p, false);
                    }
                    catch { }
                }

                // The pieces being moved land on each other, wherever they started. They go
                // into the grids when they have landed (see Landed), not here: until then
                // they are either waiting or the piece being worked on, and neither is asked.
                foreach (var b in alwaysInclude)
                    foreach (var p in b.Parts)
                        if ((p.HasBody || useMeshes) && !w.ByPtr.ContainsKey(p.Ptr)) { w.Meshes.Add(p); w.ByPtr[p.Ptr] = p; }
                return w;
            }

            // Highest thing under (x,y), looking down from zStart, that is not part of `self`.
            //
            // EVERY SOLID IS ASKED INDIVIDUALLY (GameEntity.RayHitEntity) instead of using one
            // scene raycast. The scene raycast cannot be told to skip the piece being moved, and
            // stepping past a hit on it does not work: the next ray then starts inside the
            // piece's own body and the engine reports a hit at distance zero, so the piece
            // "lands" on its own top. That is fault 3 of the retired tool, reproduced and
            // measured here before this was written.
            public float SupportAt(float x, float y, float zStart, Body self, bool terrainFloor)
                => Support(x, y, zStart, self, terrainFloor, false, out _, out _);

            // owner: the name of the thing that support belongs to ("terrain" for the ground).
            // The name is only read here, for the one caller that shows it: reading it for
            // every sample of every pass was a native call and a string each time.
            public float SupportAt(float x, float y, float zStart, Body self, bool terrainFloor, out string owner)
            {
                float z = Support(x, y, zStart, self, terrainFloor, false, out var part, out int kind);
                owner = null;
                if (kind == KindTerrain) owner = "terrain";
                else if (part != null)
                {
                    string name = Safe(() => part.E.Name);
                    owner = name + (kind == KindBody ? " (its collision)" : kind == KindShape ? " (its outer mesh surface)" : " (its bounding box, it has no collision)");
                }
                return z;
            }

            // ownerPtr: which thing the support belongs to (TerrainOwner for the ground).
            // staticOnly: the pieces of this operation are left out, landed or not.
            public float SupportAt(float x, float y, float zStart, Body self, bool terrainFloor, bool staticOnly, out UIntPtr ownerPtr)
            {
                float z = Support(x, y, zStart, self, terrainFloor, staticOnly, out var part, out int kind);
                ownerPtr = kind == KindTerrain ? TerrainOwner : part != null ? part.Ptr : UIntPtr.Zero;
                return z;
            }

            private const int KindBody = 1, KindShape = 2, KindBox = 3, KindTerrain = 4;

            private float Support(float x, float y, float zStart, Body self, bool terrainFloor, bool staticOnly, out Part owner, out int kind)
            {
                owner = null; kind = 0;
                Queries++;
                float best = float.NegativeInfinity;
                var origin = V(x, y, zStart);

                if (!UseGrid)
                {
                    for (int i = 0; i < Meshes.Count; i++) Ask(Meshes[i], x, y, zStart, ref origin, self, staticOnly, ref best, ref owner, ref kind);
                }
                else
                {
                    // The parts over this point, tallest first: as soon as one answers, every
                    // part whose top is lower than that answer is skipped without a ray. Under a
                    // stack of a hundred crates that is one or two rays instead of a hundred.
                    var cand = _cand;
                    cand.Clear();
                    Gather(_fine.At(x, y), x, y, zStart, self, staticOnly, cand);
                    Gather(_coarse.At(x, y), x, y, zStart, self, staticOnly, cand);
                    Gather(_huge, x, y, zStart, self, staticOnly, cand);
                    if (cand.Count > 1) cand.Sort(TallestFirst);
                    for (int i = 0; i < cand.Count; i++)
                    {
                        if (cand[i].WMax.z <= best) break;
                        Hit(cand[i], x, y, zStart, ref origin, ref best, ref owner, ref kind);
                    }
                    cand.Clear();
                }

                if (terrainFloor)
                {
                    try
                    {
                        float t = Scene.GetTerrainHeight(new Vec2(x, y), true);
                        if (Finite(t) && t > best) { best = t; owner = null; kind = KindTerrain; }
                    }
                    catch { }
                }
                return best;
            }

            private readonly List<Part> _cand = new List<Part>(32);
            private static readonly Comparison<Part> TallestFirst = (a, b) => b.WMax.z.CompareTo(a.WMax.z);

            // Could this part be under the point at all: its box, and whether it counts now.
            private bool Counts(Part m, float x, float y, float zStart, Body self, bool staticOnly)
            {
                Tests++;
                if (x < m.WMin.x || x > m.WMax.x || y < m.WMin.y || y > m.WMax.y) return false;
                if (m.WMin.z > zStart) return false;
                if (self.Pointers.Contains(m.Ptr) || Waiting.Contains(m.Ptr)) return false;
                if (staticOnly && Moving.Contains(m.Ptr)) return false;
                return true;
            }

            private void Gather(List<Part> list, float x, float y, float zStart, Body self, bool staticOnly, List<Part> into)
            {
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                    if (Counts(list[i], x, y, zStart, self, staticOnly)) into.Add(list[i]);
            }

            // The old order: every part as it comes.
            private void Ask(Part m, float x, float y, float zStart, ref Vec3 origin, Body self, bool staticOnly, ref float best, ref Part owner, ref int kind)
            {
                if (!Counts(m, x, y, zStart, self, staticOnly) || m.WMax.z <= best) return;
                Hit(m, x, y, zStart, ref origin, ref best, ref owner, ref kind);
            }

            private void Hit(Part m, float x, float y, float zStart, ref Vec3 origin, ref float best, ref Part owner, ref int kind)
            {
                if (m.HasBody)
                {
                    float len = 0f;
                    try
                    {
                        Rays++;
                        if (m.E.RayHitEntity(origin, Down, zStart - m.WMin.z + 0.1f, ref len) && Finite(len) && len > 1e-4f)
                        {
                            float z = zStart - len;
                            if (z > best) { best = z; owner = m; kind = KindBody; }
                        }
                    }
                    catch { }
                }
                else if (m.Shape != null)
                {
                    if (m.Shape.TopBelow(x, y, zStart, out float zs) && zs > best) { best = zs; owner = m; kind = KindShape; }
                }
                else if (m.RayBox(origin, Down, out float t) && t > 1e-4f)
                {
                    // A prop without collision: the top of its oriented box.
                    float z = zStart - t;
                    if (z > best) { best = z; owner = m; kind = KindBox; }
                }
            }
        }

        // ------------------------------------------------------------------ sampling a piece

        private static readonly UIntPtr TerrainOwner = new UIntPtr(1);

        private struct Sample
        {
            public UIntPtr Owner;     // the thing Support belongs to
            public float X, Y;
            public float Bottom;      // underside of the piece here
            public float Support;     // highest thing below
            public float Gap;
        }

        // The underside of the piece on a grid of points across its footprint.
        //
        // Each part that has a collision body is measured by a ray shot UP at that body; each
        // part without one by its oriented box. A body that no ray can find from below - a pole
        // or a barrel whose collision mesh has no bottom face is the usual case - falls back to
        // its box as well, or the piece would have no underside at all (measured: bd_pole_3m).
        private static List<Sample> Undersides(Body body, List<KeyValuePair<float, float>> points, bool useBodies, out bool usedBody)
        {
            float zFrom = body.WMin.z - 0.25f;
            float maxLen = body.WMax.z - zFrom + 0.25f;
            int n = points.Count;
            var bottom = new float[n];
            for (int i = 0; i < n; i++) bottom[i] = float.MaxValue;
            usedBody = false;

            foreach (var p in body.Parts)
            {
                bool measured = false;
                if (useBodies && p.HasBody)
                {
                    var hits = new float[n];
                    int count = 0;
                    for (int i = 0; i < n; i++)
                    {
                        hits[i] = float.NaN;
                        float x = points[i].Key, y = points[i].Value;
                        if (x < p.WMin.x || x > p.WMax.x || y < p.WMin.y || y > p.WMax.y) continue;
                        // One ray up for the underside, one ray down to learn whether the
                        // body exists at this spot at all. Some bodies have no underside face
                        // (the pole): a ray from below then misses, or comes in through the
                        // open end and answers with the inside of another face. An upright
                        // pole measured that way had "undersides" only round its rim, 30 cm
                        // to 1 m up, and sank that far into the ground (measured). Wherever
                        // the body is there but shows no real underside, its box stands in.
                        try
                        {
                            float lenUp = 0f, lenDown = 0f;
                            float zTop = p.WMax.z + 1f;
                            bool up = p.E.RayHitEntity(V(x, y, zFrom), Up, maxLen, ref lenUp) && Finite(lenUp) && lenUp >= 0f;
                            bool down = p.E.RayHitEntity(V(x, y, zTop), V(0f, 0f, -1f), zTop - zFrom, ref lenDown) && Finite(lenDown) && lenDown >= 0f;
                            if (!up && !down) continue;

                            float z = up ? zFrom + lenUp : float.MaxValue;
                            bool noUnderside = !up || z > zTop - lenDown - 0.02f;
                            if (noUnderside && p.RayBox(V(x, y, zFrom), Up, out float tb) && zFrom + tb < z) z = zFrom + tb;
                            if (z < float.MaxValue) { hits[i] = z; count++; }
                        }
                        catch { }
                    }
                    if (count > 0)
                    {
                        measured = true;
                        usedBody = true;
                        for (int i = 0; i < n; i++)
                            if (!float.IsNaN(hits[i]) && hits[i] < bottom[i]) bottom[i] = hits[i];
                    }
                }

                if (!measured)
                {
                    for (int i = 0; i < n; i++)
                    {
                        float x = points[i].Key, y = points[i].Value;
                        if (x < p.WMin.x || x > p.WMax.x || y < p.WMin.y || y > p.WMax.y) continue;
                        if (p.RayBox(V(x, y, zFrom), Up, out float t) && zFrom + t < bottom[i]) bottom[i] = zFrom + t;
                    }
                }
            }

            var samples = new List<Sample>();
            for (int i = 0; i < n; i++)
                if (bottom[i] < float.MaxValue)
                    samples.Add(new Sample { X = points[i].Key, Y = points[i].Value, Bottom = bottom[i] });
            return samples;
        }

        // fine: a closer grid (8 cm, up to 49 a side) used once at the end. The working grid is
        // at most 11 a side, which on a 5 m pole is a sample every 49 cm: a leaning pole then
        // cut 10 cm into the rim of the barrel it rested on, between two samples (measured).
        // staticOnly: supports are looked for among the things that do not move in this operation
        // (terrain included), whatever the other pieces are doing. Used by Max Height.
        private static List<Sample> SampleBody(Body body, World world, ShapeMode shape, out bool usedMesh, bool fine = false, bool staticOnly = false)
        {
            float w = body.WMax.x - body.WMin.x, d = body.WMax.y - body.WMin.y;
            // Working grid 10 cm (was 20): a crate fell straight through an upright 28 cm pole
            // that sat between two samples and ended up impaled on it (measured, Pile Generator).
            float cell = fine ? 0.08f : 0.1f;
            int cap = fine ? 49 : 21;
            int nx = Math.Max(3, Math.Min(cap, (int)Math.Ceiling(w / cell) + 1));
            int ny = Math.Max(3, Math.Min(cap, (int)Math.Ceiling(d / cell) + 1));
            // Samples sit just inside the box so the outermost row still meets the shape.
            float ix = Math.Min(0.02f, w * 0.05f), iy = Math.Min(0.02f, d * 0.05f);

            var points = new List<KeyValuePair<float, float>>();
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                    points.Add(new KeyValuePair<float, float>(
                        body.WMin.x + ix + (w - 2f * ix) * i / (nx - 1),
                        body.WMin.y + iy + (d - 2f * iy) * j / (ny - 1)));

            var samples = Undersides(body, points, shape != ShapeMode.Box, out usedMesh);

            // Things overlapping the piece push it up; things above its top are a roof and are
            // not looked at.
            float zStart = body.WMax.z + 0.02f;
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                s.Support = world.SupportAt(s.X, s.Y, zStart, body, true, staticOnly, out s.Owner);
                s.Gap = float.IsNegativeInfinity(s.Support) ? float.PositiveInfinity : s.Bottom - s.Support;
                samples[i] = s;
            }
            return samples;
        }

        // ------------------------------------------------------------------ settle

        private const float ContactEps = 0.02f;
        private const int MaxPasses = 24;
        private const int MaxSlides = 5;

        // Last look with the close grid: lift out of anything the working grid missed.
        private static void FineLift(Body body, World world, Options opt)
        {
            var fineSamples = SampleBody(body, world, opt.Shape, out _, true).Where(x => !float.IsPositiveInfinity(x.Gap)).ToList();
            if (fineSamples.Count == 0) return;
            float over = fineSamples.Min(x => x.Gap);
            // Only a shallow cut is lifted out (a leaning pole in a barrel rim: 10 cm). A deep
            // one seen only by the close grid is the SIDE of a neighbour grazed by one sample
            // column; lifting by it put a barrel a whole barrel-height in the air (measured,
            // scatter brush). A grazed side is left as it is.
            if (over < -0.004f && over > -0.15f) body.Translate(V(0f, 0f, -over));
        }

        // ------------------------------------------------------------------ settle to N contacts
        //
        // The ordinary settle stops as soon as the piece is balanced, and a piece can balance
        // on one point. This one does not ask about balance: it keeps turning the piece about
        // what it already touches until it touches in `want` separate places.
        //   1 place  -> turn about that point, toward the piece's middle;
        //   2 places -> turn about the line through both, toward the piece's middle.
        // Nothing slides. Max Lean still limits how far the piece is turned from how it began;
        // at the limit the last pose that was touching is kept. Returns 0, 2, 3 or 5 (stopped
        // short).
        private static string _fewerWhy = "";

        private static List<Vec3> SeparateContacts(List<Vec3> contacts, float cx, float cy, float sep, int want)
        {
            var picks = new List<Vec3>();
            if (contacts.Count == 0) return picks;
            // First: the contact furthest from the middle (the foot of a leaning tool).
            picks.Add(contacts.OrderByDescending(c => (c.x - cx) * (c.x - cx) + (c.y - cy) * (c.y - cy)).First());
            if (want < 2) return picks;
            var second = contacts.OrderByDescending(c => Len(c - picks[0])).First();
            if (Len(second - picks[0]) < sep) return picks;
            picks.Add(second);
            if (want < 3) return picks;
            // Third: furthest from the line through the first two, so three in a row along a
            // pole do not count as three.
            var t = Norm(picks[1] - picks[0]);
            float best = 0f; Vec3 third = picks[0];
            foreach (var c in contacts)
            {
                var r = c - picks[0];
                float off = Len(r - t * Dot(r, t));
                if (off > best) { best = off; third = c; }
            }
            if (best >= sep) picks.Add(third);
            return picks;
        }

        // As SeparateContacts, but the second pick is on a different thing from the first.
        private static List<Vec3> SeparateContactsByOwner(List<Vec3> contacts, List<UIntPtr> owners, float cx, float cy, float sep, int want)
        {
            var picks = new List<Vec3>();
            if (contacts.Count == 0) return picks;
            int first = 0; float far = -1f;
            for (int i = 0; i < contacts.Count; i++)
            {
                float d = (contacts[i].x - cx) * (contacts[i].x - cx) + (contacts[i].y - cy) * (contacts[i].y - cy);
                if (d > far) { far = d; first = i; }
            }
            picks.Add(contacts[first]);
            if (want < 2) return picks;
            int second = -1; far = -1f;
            for (int i = 0; i < contacts.Count; i++)
            {
                if (owners[i] == owners[first]) continue;
                float d = Len(contacts[i] - picks[0]);
                if (d > far) { far = d; second = i; }
            }
            // Two things touched in almost the same spot still count: they are two things.
            if (second < 0) return SeparateContacts(contacts, cx, cy, sep, want);
            picks.Add(contacts[second]);
            if (want < 3) return picks;
            if (Len(picks[1] - picks[0]) < 1e-4f) return picks;
            var t = Norm(picks[1] - picks[0]);
            float best = 0f; Vec3 third = picks[0];
            foreach (var c in contacts)
            {
                var r = c - picks[0];
                float off = Len(r - t * Dot(r, t));
                if (off > best) { best = off; third = c; }
            }
            if (best >= sep) picks.Add(third);
            return picks;
        }

        // Smallest turn about a horizontal hinge through `pivot` that brings a sample on the
        // `dir` side down onto its support. MaxValue when nothing is there to land on.
        private static float TurnNeeded(List<Sample> real, float drop, Vec3 pivot, Vec3 dir)
        {
            float angle = float.MaxValue;
            foreach (var s in real)
            {
                float arm = (s.X - pivot.x) * dir.x + (s.Y - pivot.y) * dir.y;
                float gap = s.Gap - drop;
                if (arm < 0.03f || gap < ContactEps) continue;
                float a = (float)Math.Atan2(gap, arm);
                if (a < angle) angle = a;
            }
            return angle;
        }

        private static int SettleToContacts(Body body, World world, Options opt, StringBuilder diag, bool allowSeparate = true)
        {
            int want = Math.Max(2, Math.Min(3, opt.MinContacts));
            // seek: still looking for a second, different thing to rest on.
            bool separate = allowSeparate && opt.SeparateSupports, seek = separate;
            var startFrames = body.Frames();
            int bestScore = -1, foundThings = 0;
            var refUp = Norm(body.Roots[0].GetGlobalFrame().rotation.u);
            float maxTilt = Math.Max(0f, opt.MaxTiltDegrees) * (float)Math.PI / 180f;
            List<MatrixFrame> good = null;
            int found = 0, pass = 0;
            string end = "passes used up";
            const int passes = 48;

            for (; pass < passes; pass++)
            {
                var samples = SampleBody(body, world, opt.Shape, out _, true);
                var real = samples.Where(s => !float.IsPositiveInfinity(s.Gap)).ToList();
                if (real.Count == 0)
                {
                    if (good != null) { body.Restore(good); end = "lost support"; break; }
                    diag?.AppendLine($"  {body.Name}: nothing below ({samples.Count} samples).");
                    return 2;
                }

                float drop = real.Min(s => s.Gap);
                if (Math.Abs(drop) > 1e-4f) body.Translate(V(0f, 0f, -drop));

                var up = Norm(body.Roots[0].GetGlobalFrame().rotation.u);
                float tilt = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, Dot(refUp, up))));
                if (tilt > maxTilt && good != null) { body.Restore(good); end = $"Max Lean {opt.MaxTiltDegrees:0} reached"; break; }

                float cx = 0f, cy = 0f;
                var contacts = new List<Vec3>();
                var owners = new List<UIntPtr>();
                foreach (var s in samples)
                {
                    cx += s.X; cy += s.Y;
                    if (!float.IsPositiveInfinity(s.Gap) && s.Gap - drop < ContactEps) { contacts.Add(V(s.X, s.Y, s.Support)); owners.Add(s.Owner); }
                }
                cx /= samples.Count; cy /= samples.Count;

                float size = Len(body.WMax - body.WMin);
                float sep = Math.Max(0.08f, size * 0.12f);
                var touched = new HashSet<UIntPtr>(owners);
                int things = touched.Count;
                var picks = separate && things >= 2
                    ? SeparateContactsByOwner(contacts, owners, cx, cy, sep, want)
                    : SeparateContacts(contacts, cx, cy, sep, want);
                int score = (separate ? Math.Min(things, 2) * 10 : 0) + picks.Count;
                if (score >= bestScore || good == null) { good = body.Frames(); found = picks.Count; foundThings = things; bestScore = score; }
                if (picks.Count >= want && (!seek || things >= 2)) { end = "touching"; break; }

                Vec3 pivot = picks[0], dir, axis;
                float angle;
                if (seek && things < 2)
                {
                    // Everything it touches is one thing. Turn about the contact furthest from
                    // the middle, whichever way reaches a DIFFERENT thing with the smallest turn.
                    var others = real.Where(s => !touched.Contains(s.Owner)).ToList();
                    angle = float.MaxValue; dir = V(1f, 0f, 0f);
                    for (int k = 0; k < 16 && others.Count > 0; k++)
                    {
                        double a = k * Math.PI / 8.0;
                        var d = V((float)Math.Cos(a), (float)Math.Sin(a), 0f);
                        float need = TurnNeeded(others, drop, pivot, d);
                        if (need < angle) { angle = need; dir = d; }
                    }
                    if (angle == float.MaxValue)
                    {
                        // Nothing else is under it: carry on as the ordinary contact settle.
                        seek = false;
                        diag?.AppendLine($"  {body.Name}: only one thing under it, separate supports not possible here.");
                        if (picks.Count >= want) { end = "touching"; break; }
                        continue;
                    }
                    axis = Cross(Up, dir);
                }
                else if (picks.Count == 1)
                {
                    // Toward the middle of the piece; balanced on the point, whichever way
                    // needs the smallest turn.
                    var toMiddle = V(cx - pivot.x, cy - pivot.y, 0f);
                    dir = Norm(toMiddle);
                    angle = Len(toMiddle) > 0.03f ? TurnNeeded(real, drop, pivot, dir) : float.MaxValue;
                    if (angle == float.MaxValue)
                    {
                        for (int k = 0; k < 16; k++)
                        {
                            double a = k * Math.PI / 8.0;
                            var d = V((float)Math.Cos(a), (float)Math.Sin(a), 0f);
                            float need = TurnNeeded(real, drop, pivot, d);
                            if (need < angle) { angle = need; dir = d; }
                        }
                    }
                    axis = Cross(Up, dir);
                }
                else
                {
                    var along = picks[1] - picks[0];
                    var n = Norm(V(-along.y, along.x, 0f));
                    float side = (cx - pivot.x) * n.x + (cy - pivot.y) * n.y;
                    if (side < 0f) n = n * -1f;
                    dir = n;
                    angle = TurnNeeded(real, drop, pivot, dir);
                    if (angle == float.MaxValue || Math.Abs(side) < 0.03f)
                    {
                        float other = TurnNeeded(real, drop, pivot, n * -1f);
                        if (other < angle) { angle = other; dir = n * -1f; }
                    }
                    // The hinge is the line through both contacts, which need not be level.
                    axis = Norm(along);
                    if (Dot(axis, Cross(Up, dir)) < 0f) axis = axis * -1f;
                }

                if (angle == float.MaxValue) { end = "nothing else within reach to rest on"; break; }
                // Slightly short of the estimate: overshooting lifts the piece off what it
                // already touches and the count starts again.
                const float step = 12f * (float)Math.PI / 180f;
                angle = Math.Min(step, angle > 0.01f ? angle * 0.9f : angle);
                if (angle < 0.0004f) { end = "no room to turn"; break; }
                body.RotateAbout(pivot, axis, angle);
            }

            // Make sure the kept pose touches and is not cut into anything.
            {
                var samples = SampleBody(body, world, opt.Shape, out _, true).Where(s => !float.IsPositiveInfinity(s.Gap)).ToList();
                if (samples.Count > 0)
                {
                    float drop = samples.Min(s => s.Gap);
                    if (Math.Abs(drop) > 1e-4f && drop > -0.15f) body.Translate(V(0f, 0f, -drop));
                }
            }

            {
                var up = Norm(body.Roots[0].GetGlobalFrame().rotation.u);
                float tilt = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, Dot(refUp, up)))) * 180f / (float)Math.PI;
                diag?.AppendLine($"  {body.Name}: {found} of {want} contact(s){(separate ? $" on {foundThings} thing(s)" : "")}, {end} after {pass + 1} pass(es), turned {tilt:0.0} deg, bottom z {body.WMin.z:0.000}.");
            }
            // Asked for separate supports, a second thing was in reach, but the piece could not
            // be brought onto it (Max Lean, or it kept slipping off): do the ordinary contact
            // settle from where the piece started, instead of leaving it half turned.
            if (seek && foundThings < 2)
            {
                diag?.AppendLine($"  {body.Name}: could not reach a second thing ({end}); settled without separate supports.");
                body.Restore(startFrames);
                return SettleToContacts(body, world, opt, diag, false);
            }
            if (found >= want) return 0;
            _fewerWhy = end;
            return 5;
        }

        // Returns: 0 moved, 1 left flat (tilt limit), 2 nothing below, 3 no shape.
        private static int SettleBody(Body body, World world, Options opt, StringBuilder diag)
        {
            if (!body.HasShape) return 3;
            if (opt.Tilt && opt.MinContacts >= 2) return SettleToContacts(body, world, opt, diag);

            // Height the piece starts its fall from. A slide puts it back up here first: slid
            // sideways at the height it had landed at, it went straight into a taller
            // neighbour, whose top was then above it and so not counted (measured: a crate
            // 58 cm inside a sack).
            float startBottom = body.WMin.z;

            var refUp = Norm(body.Roots[0].GetGlobalFrame().rotation.u);
            List<MatrixFrame> flat = null, firstFlat = null;
            int slides = 0;
            float maxTilt = Math.Max(0f, opt.MaxTiltDegrees) * (float)Math.PI / 180f;
            bool usedMesh = false;
            int pass = 0;
            string end = "passes used up";

            for (; pass < MaxPasses; pass++)
            {
                var samples = SampleBody(body, world, opt.Shape, out usedMesh);
                var real = samples.Where(s => !float.IsPositiveInfinity(s.Gap)).ToList();
                if (real.Count == 0)
                {
                    if (flat != null) { end = "lost support"; break; }
                    diag?.AppendLine($"  {body.Name}: nothing below ({samples.Count} samples).");
                    return 2;
                }

                // Fall (or lift) until the closest point touches.
                float drop = real.Min(s => s.Gap);
                if (Math.Abs(drop) > 1e-4f) body.Translate(V(0f, 0f, -drop));
                if (flat == null) flat = body.Frames();
                if (firstFlat == null) firstFlat = flat;
                if (!opt.Tilt) { end = "drop only"; break; }

                var contacts = new List<Vec3>();
                float cx = 0f, cy = 0f;
                foreach (var s in samples)
                {
                    cx += s.X; cy += s.Y;
                    if (s.Gap - drop < ContactEps) contacts.Add(V(s.X, s.Y, s.Support));
                }
                cx /= samples.Count; cy /= samples.Count;

                float size = (float)Math.Sqrt((body.WMax.x - body.WMin.x) * (body.WMax.x - body.WMin.x) + (body.WMax.y - body.WMin.y) * (body.WMax.y - body.WMin.y));
                float tol = Math.Max(0.02f, size * 0.04f);

                // Does it stay put? Only if its middle is over what it rests on.
                var pivot = ClosestOnHull(contacts, cx, cy, out float dist);
                if (dist <= tol) { end = "resting"; break; }

                var dir = Norm(V(cx - pivot.x, cy - pivot.y, 0f));
                // Tip over the support edge toward the unsupported side until the next point
                // touches. The angle each sample needs is its gap over its lever arm.
                float angle = float.MaxValue;
                foreach (var s in real)
                {
                    float arm = (s.X - pivot.x) * dir.x + (s.Y - pivot.y) * dir.y;
                    float gap = s.Gap - drop;
                    if (arm < 0.03f || gap < ContactEps) continue;
                    float a = (float)Math.Atan2(gap, arm);
                    if (a < angle) angle = a;
                }
                const float step = 20f * (float)Math.PI / 180f;
                if (angle > step) angle = step;
                if (angle < 0.0008f) { end = "resting (no room to tip)"; break; }

                body.RotateAbout(pivot, Cross(Up, dir), angle);

                var nowUp = Norm(body.Roots[0].GetGlobalFrame().rotation.u);
                float tilt = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, Dot(refUp, nowUp))));
                if (tilt > maxTilt)
                {
                    // It would roll right over this edge. A real piece falls off: put it back
                    // flat, slide it the way it was tipping, and let it fall again from there.
                    if (slides < MaxSlides)
                    {
                        // Reach is measured on the flat pose (measured on the tipped one, a 5 m
                        // pole jumped 2.3 m), and each slide goes further than the last so a
                        // thin piece still gets clear of a wide support.
                        body.Restore(flat);
                        float reach = Math.Abs(dir.x) * (body.WMax.x - body.WMin.x) + Math.Abs(dir.y) * (body.WMax.y - body.WMin.y);
                        body.Translate(dir * (Math.Max(0.1f, reach * 0.4f) * (1f + 0.5f * slides)));
                        if (body.WMin.z < startBottom) body.Translate(V(0f, 0f, startBottom - body.WMin.z));
                        flat = null;
                        slides++;
                        continue;
                    }
                    body.Restore(firstFlat);
                    FineLift(body, world, opt);
                    diag?.AppendLine($"  {body.Name}: left flat, would lean {tilt * 180f / Math.PI:0} deg (limit {opt.MaxTiltDegrees:0}) even after sliding {slides} time(s).");
                    return 1;
                }
            }

            if (opt.Tilt && pass >= MaxPasses)
            {
                // Out of passes mid-tip: make sure it at least touches and does not sink in.
                var samples = SampleBody(body, world, opt.Shape, out usedMesh);
                var real = samples.Where(s => !float.IsPositiveInfinity(s.Gap)).ToList();
                if (real.Count > 0)
                {
                    float drop = real.Min(s => s.Gap);
                    if (Math.Abs(drop) > 1e-4f) body.Translate(V(0f, 0f, -drop));
                }
            }

            if (opt.Tilt) FineLift(body, world, opt);

            if (diag != null)
            {
                var up = Norm(body.Roots[0].GetGlobalFrame().rotation.u);
                float tilt = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, Dot(refUp, up)))) * 180f / (float)Math.PI;
                diag.AppendLine($"  {body.Name}: {end} after {pass + 1} pass(es), shape={(usedMesh ? "body" : "box")}, lean {tilt:0.0} deg, slid {slides}x, bottom z {body.WMin.z:0.000}.");
            }
            return 0;
        }

        // Closest point of the contact patch to (x,y); dist is 0 when (x,y) is inside it.
        private static Vec3 ClosestOnHull(List<Vec3> pts, float x, float y, out float dist)
        {
            dist = float.MaxValue;
            if (pts.Count == 0) return V(x, y, 0f);
            var hull = Hull(pts);
            if (hull.Count == 1)
            {
                dist = (float)Math.Sqrt((hull[0].x - x) * (hull[0].x - x) + (hull[0].y - y) * (hull[0].y - y));
                return hull[0];
            }

            if (hull.Count >= 3)
            {
                bool inside = true;
                for (int i = 0; i < hull.Count; i++)
                {
                    var a = hull[i]; var b = hull[(i + 1) % hull.Count];
                    if ((b.x - a.x) * (y - a.y) - (b.y - a.y) * (x - a.x) < 0f) { inside = false; break; }
                }
                if (inside) { dist = 0f; return V(x, y, hull[0].z); }
            }

            var best = hull[0];
            int edges = hull.Count == 2 ? 1 : hull.Count;
            for (int i = 0; i < edges; i++)
            {
                var a = hull[i]; var b = hull[(i + 1) % hull.Count];
                float ex = b.x - a.x, ey = b.y - a.y;
                float l2 = ex * ex + ey * ey;
                float t = l2 < 1e-10f ? 0f : Math.Max(0f, Math.Min(1f, ((x - a.x) * ex + (y - a.y) * ey) / l2));
                var p = V(a.x + ex * t, a.y + ey * t, a.z + (b.z - a.z) * t);
                float dd = (float)Math.Sqrt((p.x - x) * (p.x - x) + (p.y - y) * (p.y - y));
                if (dd < dist) { dist = dd; best = p; }
            }
            return best;
        }

        // Convex hull in the ground plane, counter-clockwise (monotone chain).
        private static List<Vec3> Hull(List<Vec3> pts)
        {
            var p = pts.OrderBy(v => v.x).ThenBy(v => v.y).ToList();
            if (p.Count <= 2) return p;
            var h = new List<Vec3>();
            for (int i = 0; i < p.Count; i++)
            {
                while (h.Count >= 2 && Turn(h[h.Count - 2], h[h.Count - 1], p[i]) <= 1e-9f) h.RemoveAt(h.Count - 1);
                h.Add(p[i]);
            }
            int lower = h.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--)
            {
                while (h.Count >= lower && Turn(h[h.Count - 2], h[h.Count - 1], p[i]) <= 1e-9f) h.RemoveAt(h.Count - 1);
                h.Add(p[i]);
            }
            h.RemoveAt(h.Count - 1);
            return h;
        }

        private static float Turn(Vec3 a, Vec3 b, Vec3 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        // ------------------------------------------------------------------ max height above ground
        //
        // "Define a maximum height above the terrain and force things to crush into each other
        // if that is exceeded with excessive self-stacking" (owner, 2026-12-31).
        //
        // THE RULE. Right after a piece has come to rest, and before the next piece falls:
        //   ground = the height of what is under the piece when every piece of this operation
        //            is taken away: the terrain, or whatever the pile stands on (a floor, a
        //            wall walk, a cart that was not selected). It is read on the same grid of
        //            points as the settle, and the MIDDLE value (median) is used, so a pole or
        //            a step under one corner does not decide it.
        //   top    = the top of the piece's box.
        // If top is more than MaxHeight above ground, the piece is pushed straight down by the
        // difference. Its pose is kept and it is allowed to cut into the pieces under it. It is
        // never pushed further than the point where it would touch the ground itself: a piece
        // that is taller than the limit on its own ends up standing on the ground, sticking
        // out above the limit, and is counted (TooTall).
        // Because the push is done before the next piece falls, the following pieces land on
        // the lowered pile, so one run is enough and nothing is left hanging above a gap.
        //
        // ground and room (how far the piece can go down before it touches the ground) are
        // only known when something that does not move is under the piece.
        private static bool GroundUnder(Body body, World world, ShapeMode shape, out float ground, out float room)
        {
            ground = float.NaN; room = 0f;
            var samples = SampleBody(body, world, shape, out _, false, true);
            var heights = new List<float>(samples.Count);
            room = float.MaxValue;
            foreach (var s in samples)
            {
                if (float.IsNegativeInfinity(s.Support) || !Finite(s.Support)) continue;
                heights.Add(s.Support);
                if (s.Gap < room) room = s.Gap;
            }
            if (heights.Count == 0) { room = 0f; return false; }
            heights.Sort();
            ground = heights[heights.Count / 2];
            return true;
        }

        // Returns bit 1 = pushed down, bit 2 = still above the limit afterwards (too tall on
        // its own). above: how high its top is over the ground afterwards (NaN = no ground).
        private static int LimitHeight(Body body, World world, Options opt, StringBuilder diag, out float above)
        {
            above = float.NaN;
            if (!body.HasShape || (opt.MaxHeight <= 0f && !opt.MeasureHeight)) return 0;
            if (!GroundUnder(body, world, opt.Shape, out float ground, out float room)) return 0;
            above = body.WMax.z - ground;
            if (opt.MaxHeight <= 0f) return 0;
            float excess = above - opt.MaxHeight;
            if (excess <= 0.005f) return 0;

            int flags = 0;
            float push = Math.Min(excess, Math.Max(0f, room));
            if (push > 0.005f)
            {
                body.Translate(V(0f, 0f, -push));
                above -= push;
                flags |= 1;
            }
            if (excess - push > 0.01f) flags |= 2;
            diag?.AppendLine($"  {body.Name}: top was {above + push:0.00} m above the ground (limit {opt.MaxHeight:0.##}), pushed down {push:0.00} m{((flags & 2) != 0 ? ", still above the limit: it is taller than the limit on its own" : "")}.");
            return flags;
        }

        private static void AfterLanding(Body body, World world, Options opt, Result result)
        {
            if (opt.MaxHeight > 0f || opt.MeasureHeight)
            {
                int flags = LimitHeight(body, world, opt, result.Diag, out float above);
                if ((flags & 1) != 0) result.PushedDown++;
                if ((flags & 2) != 0) result.TooTall++;
                if (Finite(above) && (float.IsNaN(result.HighestAboveGround) || above > result.HighestAboveGround)) result.HighestAboveGround = above;
            }
            if (ApplySink(body, opt) > 0f) result.Sunk++;
        }

        // How high a set of pieces stands above the ground under them, by the same measure
        // as Max Height (the other pieces of the set do not count as ground). For the test hook.
        public static bool HeightAboveGround(Scene scene, List<GameEntity> pieces, float limit, out float highest, out int over, out int measured)
        {
            highest = float.NaN; over = 0; measured = 0;
            try
            {
                var bodies = MakeBodies(pieces ?? new List<GameEntity>(), false).Where(b => b.HasShape).ToList();
                if (scene == null || bodies.Count == 0) return false;
                var world = BuildWorld(scene, bodies, new Options { Tilt = false, UseMeshSupports = true }, 0.5f);
                foreach (var body in bodies)
                {
                    if (!GroundUnder(body, world, ShapeMode.Auto, out float ground, out _)) continue;
                    float above = body.WMax.z - ground;
                    measured++;
                    if (float.IsNaN(highest) || above > highest) highest = above;
                    if (limit > 0f && above > limit + 0.01f) over++;
                }
                return measured > 0;
            }
            catch (Exception ex) { Log.Error("PlacementEngine.HeightAboveGround failed: " + ex); return false; }
        }

        // ------------------------------------------------------------------ operations

        private static List<Body> MakeBodies(List<GameEntity> selection, bool asGroup)
        {
            var roots = TopLevel(selection);
            var bodies = new List<Body>();
            if (asGroup) { if (roots.Count > 0) bodies.Add(Body.From(roots)); }
            else foreach (var r in roots) bodies.Add(Body.From(new[] { r }));
            return bodies;
        }

        private static World BuildWorld(Scene scene, List<Body> bodies, Options opt, float margin)
        {
            var min = V(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = V(float.MinValue, float.MinValue, float.MinValue);
            foreach (var b in bodies.Where(x => x.HasShape))
            {
                min = V(Math.Min(min.x, b.WMin.x), Math.Min(min.y, b.WMin.y), Math.Min(min.z, b.WMin.z));
                max = V(Math.Max(max.x, b.WMax.x), Math.Max(max.y, b.WMax.y), Math.Max(max.z, b.WMax.z));
            }
            // A piece that slides off an edge can travel: five slides of 0.4 x its reach, each
            // half as long again as the first. Everything it could meet on the way has to be
            // known, or it falls straight through a neighbour (measured: two crates in one
            // place after a generated pile).
            if (opt.Tilt)
            {
                float reachMax = 0f;
                foreach (var b in bodies.Where(x => x.HasShape))
                    reachMax = Math.Max(reachMax, (b.WMax.x - b.WMin.x) + (b.WMax.y - b.WMin.y));
                margin += 10f * Math.Max(0.1f, reachMax * 0.4f);
            }
            min = V(min.x - margin, min.y - margin, min.z);
            max = V(max.x + margin, max.y + margin, max.z + margin + 1000f);
            var world = World.Build(scene, min, max, opt.UseMeshSupports, bodies);
            if (opt.TerrainOnly) world.ClearSupports();
            foreach (var b in bodies) foreach (var ptr in b.Pointers) world.Waiting.Add(ptr);
            return world;
        }

        private static void Tally(Result result, int code, Body body)
        {
            switch (code)
            {
                case 0: result.Moved++; break;
                case 1: result.Moved++; result.LeftFlat++; break;
                case 5: result.Moved++; result.FewerContacts++; result.FewerWhy = _fewerWhy; break;
                case 2: result.NothingBelow++; break;
                default: result.Failed.Add($"'{body.Name}' has no mesh or bounding box to measure."); break;
            }
        }

        // What a piece that has come to rest is touching, and how it was measured, for the
        // status line: "hovering" is nearly always an invisible collision shape or a bounding
        // box standing in for a prop, and the user cannot see either.
        private static string RestingOn(Body body, World world, Options opt)
        {
            try
            {
                var samples = SampleBody(body, world, opt.Shape, out bool usedBody, true).Where(s => !float.IsPositiveInfinity(s.Gap)).ToList();
                if (samples.Count == 0) return null;
                float low = samples.Min(s => s.Gap);
                var names = new List<string>();
                foreach (var s in samples.Where(s => s.Gap - low < ContactEps))
                {
                    world.SupportAt(s.X, s.Y, body.WMax.z + 0.02f, body, true, out var owner);
                    if (owner != null && !names.Contains(owner)) names.Add(owner);
                }
                if (names.Count == 0) return null;
                return $"Resting on {string.Join(" and ", names.Take(3))}. Its own shape was read from its {(usedBody ? "collision" : "bounding box (it has no collision)")}.";
            }
            catch { return null; }
        }

        // Drop / Settle: each piece falls from where it is. Lowest first, so a piece above
        // another selected piece lands on where that one ended up.
        // "To Ground %": after a Drop, Settle or Pile, this share of the pieces (picked at
        // random) is pushed straight down, through whatever it was resting on, until its
        // lowest point reaches the terrain plus `sink`. The pose is kept. A heap of debris
        // otherwise only touches itself and reads as floating above the ground it sits on.
        // Returns how many pieces actually moved.
        public static int ForceToGround(Scene scene, List<GameEntity> selection, bool asGroup, float percent, float sink, Random rng, StringBuilder diag = null)
        {
            int moved = 0;
            if (scene == null || selection == null || selection.Count == 0 || percent <= 0f) return 0;
            try
            {
                var bodies = MakeBodies(selection, asGroup).Where(b => b.HasShape).ToList();
                if (bodies.Count == 0) return 0;
                var opt = new Options { Tilt = false, TerrainOnly = true };
                var world = BuildWorld(scene, bodies, opt, 0.1f);
                // Everything a piece can rest on, to tell "lying on a rack" from "lying on the ground".
                var all = asGroup ? null : BuildWorld(scene, bodies, new Options { Tilt = false }, 0.5f);
                int picked = 0;
                foreach (var body in bodies)
                {
                    if (rng.NextDouble() * 100.0 >= percent) continue;
                    picked++;
                    try
                    {
                        var samples = SampleBody(body, world, ShapeMode.Auto, out _);
                        float gap = float.PositiveInfinity;
                        foreach (var s in samples)
                            if (Finite(s.Gap) && s.Gap < gap) gap = s.Gap;
                        if (!Finite(gap)) continue;
                        float down = gap + sink;
                        if (down <= 0.002f || down > 100f) continue;   // already in the ground
                        // Resting on an entity (a rack, a crate): keep that contact and swing the
                        // far end down to the terrain, so it ends up leaning - one point on the
                        // thing, one on the ground. Pushing it straight down would take it off
                        // the thing altogether.
                        if (all != null && LeanToGround(body, all, world, diag)) { body.SyncEditor(); moved++; continue; }
                        body.Translate(V(0f, 0f, -down));
                        body.SyncEditor();
                        moved++;
                    }
                    catch (Exception ex) { diag?.AppendLine($"  to ground: '{body.Name}' failed: {ex.Message}"); }
                }
                diag?.AppendLine($"to ground: {percent:0.#}% asked, {picked} of {bodies.Count} picked, {moved} pushed down.");
            }
            catch (Exception ex) { Log.Error("PlacementEngine.ForceToGround failed: " + ex); }
            return moved;
        }

        // Swing a piece that rests on an entity about its contact there until its far end meets
        // the terrain. False (pose untouched) when it is not resting on an entity, or no turn
        // of up to 85 degrees gets it to the ground.
        private static bool LeanToGround(Body body, World all, World terrain, StringBuilder diag)
        {
            var before = body.Frames();
            try
            {
                var onAll = SampleBody(body, all, ShapeMode.Auto, out _, true).Where(x => Finite(x.Gap)).ToList();
                if (onAll.Count == 0) return false;
                float rest = onAll.Min(x => x.Gap);
                if (Math.Abs(rest) > 0.05f) return false;                       // not resting on anything
                var onTerrain = SampleBody(body, terrain, ShapeMode.Auto, out _, true).Where(x => Finite(x.Gap)).ToList();
                if (onTerrain.Count == 0) return false;
                // The contact: the touching sample that sits highest above the terrain.
                Sample hold = default(Sample); float lift = 0.05f; bool have = false;
                foreach (var c in onAll.Where(x => x.Gap - rest < ContactEps))
                {
                    float ground = float.NegativeInfinity, bestD = float.MaxValue;
                    foreach (var t in onTerrain)
                    {
                        float d = (t.X - c.X) * (t.X - c.X) + (t.Y - c.Y) * (t.Y - c.Y);
                        if (d < bestD) { bestD = d; ground = t.Support; }
                    }
                    if (c.Support - ground > lift) { lift = c.Support - ground; hold = c; have = true; }
                }
                if (!have) return false;                                         // it rests on the terrain itself
                var pivot = V(hold.X, hold.Y, hold.Support);
                // The far end: the sample furthest from the contact.
                var far = onTerrain.OrderByDescending(t => (t.X - pivot.x) * (t.X - pivot.x) + (t.Y - pivot.y) * (t.Y - pivot.y)).First();
                var flat = V(far.X - pivot.x, far.Y - pivot.y, 0f);
                if (Len(flat) < 0.1f) return false;
                var dir = Norm(flat);
                var axis = Cross(Up, dir);
                float turned = 0f;
                const float limit = 85f * (float)Math.PI / 180f, step = 10f * (float)Math.PI / 180f;
                for (int pass = 0; pass < 60; pass++)
                {
                    var now = SampleBody(body, terrain, ShapeMode.Auto, out _, true).Where(x => Finite(x.Gap)).ToList();
                    if (now.Count == 0) break;
                    bool touching = now.Any(x => x.Gap < ContactEps && ((x.X - pivot.x) * dir.x + (x.Y - pivot.y) * dir.y) > 0.03f);
                    if (touching)
                    {
                        diag?.AppendLine($"  to ground: '{body.Name}' leaned {turned * 180f / (float)Math.PI:0.0} deg about its contact {lift:0.00} m up, far end on the terrain.");
                        return true;
                    }
                    float need = TurnNeeded(now, 0f, pivot, dir);
                    if (need == float.MaxValue) break;
                    float a = Math.Min(step, need > 0.01f ? need * 0.9f : need);
                    if (a < 0.0004f) a = 0.0004f;
                    if (turned + a > limit) break;
                    body.RotateAbout(pivot, axis, a);
                    turned += a;
                }
                body.Restore(before);
                diag?.AppendLine($"  to ground: '{body.Name}' could not lean down to the terrain from its contact; pushed straight down instead.");
                return false;
            }
            catch (Exception ex)
            {
                try { body.Restore(before); } catch { }
                diag?.AppendLine($"  to ground: lean of '{body.Name}' failed: {ex.Message}");
                return false;
            }
        }

        // World box and the eight corners of every part of a set of entities (children included).
        // For tools that only need to know how big something is and where its top is.
        public static bool Measure(IEnumerable<GameEntity> roots, out Vec3 min, out Vec3 max, List<Vec3> corners = null)
        {
            min = max = default(Vec3);
            try
            {
                var body = Body.From(roots);
                if (!body.HasShape) return false;
                min = body.WMin; max = body.WMax;
                if (corners != null)
                    foreach (var p in body.Parts)
                        for (int i = 0; i < 8; i++) corners.Add(p.Corner(i));
                return Finite(min.x) && Finite(max.x);
            }
            catch { return false; }
        }

        // The timing line of Drop and Pile: how long, and how much looking-up it took.
        private static void Timing(Result result, World world, System.Diagnostics.Stopwatch watch, string what)
        {
            result.Millis = watch.ElapsedMilliseconds;
            string line = $"{what} timing: {result.Pieces} piece(s) in {result.Millis} ms (reading the scene {result.WorldMillis} ms), {world.Queries} point(s) asked, {world.Tests} part test(s), {world.Rays} ray(s), grid={(UseGrid ? "on" : "off")}.";
            result.Diag.AppendLine(line);
        }

        public static Result Drop(Scene scene, List<GameEntity> selection, Options opt)
        {
            var result = new Result();
            if (scene == null || selection == null || selection.Count == 0) { result.Error = "Nothing selected."; return result; }
            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var bodies = MakeBodies(selection, opt.AsGroup).OrderBy(b => b.HasShape ? b.WMin.z : float.MaxValue).ToList();
                if (bodies.Count == 0) { result.Error = "Nothing selected."; return result; }
                var world = BuildWorld(scene, bodies, opt, 0.5f);
                result.WorldMillis = watch.ElapsedMilliseconds;
                result.Pieces = bodies.Count;
                result.MaxHeight = Math.Max(0f, opt.MaxHeight);
                result.Diag.AppendLine($"drop: {bodies.Count} piece(s), {world.Meshes.Count} mesh candidate(s), tilt={opt.Tilt}.");

                foreach (var body in bodies)
                {
                    try
                    {
                        int code = SettleBody(body, world, opt, result.Diag);
                        Tally(result, code, body);
                        if (code != 2 && code != 3) AfterLanding(body, world, opt, result);
                        body.SyncEditor();
                        if (bodies.Count == 1) result.RestingOn = RestingOn(body, world, opt);
                    }
                    catch (Exception ex) { result.Failed.Add($"'{body.Name}': {ex.Message}"); }
                    world.Landed(body);
                }
                if (result.RestingOn != null) result.Diag.AppendLine("  " + result.RestingOn);
                Timing(result, world, watch, "drop");
                result.Success = result.Moved > 0;
                if (!result.Success) result.Error = result.Failed.Count > 0 ? result.Failed[0] : "Nothing below the selection to land on.";
            }
            catch (Exception ex) { result.Error = ex.Message; Log.Error("PlacementEngine.Drop failed: " + ex); }
            return result;
        }

        // The top surface of a set of entities, for Scatter Area: "is one of THESE entities
        // under this spot, and how high is it there". Collision is asked where a part has it
        // (so holes, L shapes and rotated floors are followed); a part without collision
        // answers with the top of its oriented box.
        public class Surface
        {
            private Body _body;
            private float[] _cumArea;
            private float _zStart;
            public Vec3 Min, Max;
            public int PartCount, WithCollision;

            public static Surface From(IEnumerable<GameEntity> roots)
            {
                try
                {
                    var body = Body.From(roots);
                    if (!body.HasShape) return null;
                    var s = new Surface { _body = body, Min = body.WMin, Max = body.WMax, PartCount = body.Parts.Count, _zStart = body.WMax.z + 1f };
                    s._cumArea = new float[body.Parts.Count];
                    float sum = 0f;
                    for (int i = 0; i < body.Parts.Count; i++)
                    {
                        var p = body.Parts[i];
                        if (p.HasBody) s.WithCollision++;
                        else p.Shape = MeshShapes.For(p.E);
                        sum += Math.Max(1e-4f, (p.WMax.x - p.WMin.x) * (p.WMax.y - p.WMin.y));
                        s._cumArea[i] = sum;
                    }
                    return s;
                }
                catch (Exception ex) { Log.Error("PlacementEngine.Surface.From failed: " + ex); return null; }
            }

            // A random spot inside the flat box of one part, parts picked by their area. It is
            // only a candidate: TopAt says whether the surface is really there.
            public void RandomSpot(Random rng, out float x, out float y)
            {
                float pick = (float)rng.NextDouble() * _cumArea[_cumArea.Length - 1];
                int i = 0;
                while (i < _cumArea.Length - 1 && _cumArea[i] < pick) i++;
                var p = _body.Parts[i];
                x = p.WMin.x + (float)rng.NextDouble() * (p.WMax.x - p.WMin.x);
                y = p.WMin.y + (float)rng.NextDouble() * (p.WMax.y - p.WMin.y);
            }

            private MeshShapes.Placed[] _mesh;
            private bool[] _meshTried;

            // Highest point of the visible mesh under (x, y) that is not above zFrom. Unlike TopAt
            // this can look inside a thing: the shelves of a cabinet, the bed of a cart.
            public bool MeshTopBelow(float x, float y, float zFrom, out float z)
            {
                z = float.NegativeInfinity;
                int n = _body.Parts.Count;
                if (_mesh == null) { _mesh = new MeshShapes.Placed[n]; _meshTried = new bool[n]; }
                for (int i = 0; i < n; i++)
                {
                    var p = _body.Parts[i];
                    if (x < p.WMin.x || x > p.WMax.x || y < p.WMin.y || y > p.WMax.y || p.WMin.z > zFrom) continue;
                    if (!_meshTried[i])
                    {
                        _meshTried[i] = true;
                        try { _mesh[i] = p.Shape ?? MeshShapes.For(p.E); } catch { }
                    }
                    // The visible mesh when its shape is known (collision is often a plain box
                    // that closes off the bed of a cart), else a collision ray from inside.
                    if (_mesh[i] != null) { if (_mesh[i].TopBelow(x, y, zFrom, out float zs) && zs > z) z = zs; }
                    else if (p.HasBody)
                    {
                        float len = 0f;
                        try
                        {
                            if (p.E.RayHitEntity(V(x, y, zFrom), Down, zFrom - p.WMin.z + 0.1f, ref len) && Finite(len) && len > 1e-4f && zFrom - len > z)
                                z = zFrom - len;
                        }
                        catch { }
                    }
                    else if (p.WMax.z <= zFrom && p.WMax.z > z) z = p.WMax.z;      // no shape known: the top of its box
                }
                return z > float.NegativeInfinity;
            }

            public bool TopAt(float x, float y, out float z)
            {
                z = float.NegativeInfinity;
                var origin = V(x, y, _zStart);
                foreach (var p in _body.Parts)
                {
                    if (x < p.WMin.x || x > p.WMax.x || y < p.WMin.y || y > p.WMax.y) continue;
                    if (p.HasBody)
                    {
                        float len = 0f;
                        try
                        {
                            if (p.E.RayHitEntity(origin, Down, _zStart - p.WMin.z + 0.1f, ref len) && Finite(len) && len > 1e-4f)
                                z = Math.Max(z, _zStart - len);
                        }
                        catch { }
                    }
                    else if (p.Shape != null)
                    {
                        if (p.Shape.TopBelow(x, y, _zStart, out float zs)) z = Math.Max(z, zs);
                    }
                    else if (p.RayBox(origin, Down, out float t) && t > 1e-4f)
                        z = Math.Max(z, _zStart - t);
                }
                return z > float.NegativeInfinity;
            }
        }

        // One freshly made piece, for the Pile Generator: lift it until its underside is at
        // startBottom (never lowered), then settle it onto whatever is below. Returns the same
        // codes as SettleBody (0 landed, 1 left flat, 2 nothing below, 3 no shape, 4 error);
        // topZ is the top of the piece afterwards.
        public static int LandOne(Scene scene, GameEntity piece, float startBottom, Options opt, out float topZ, StringBuilder diag = null)
        {
            topZ = float.MinValue;
            try
            {
                if (scene == null || piece == null || piece.Pointer == UIntPtr.Zero) return 4;
                var body = Body.From(new[] { piece });
                if (!body.HasShape) return 3;
                if (body.WMin.z < startBottom) body.Translate(V(0f, 0f, startBottom - body.WMin.z));

                var bodies = new List<Body> { body };
                var world = BuildWorld(scene, bodies, opt, 0.5f);
                int code = SettleBody(body, world, opt, diag);
                if (code != 2 && code != 3) { LimitHeight(body, world, opt, diag, out _); ApplySink(body, opt); }
                body.SyncEditor();
                topZ = body.WMax.z;
                return code;
            }
            catch (Exception ex) { Log.Error("PlacementEngine.LandOne failed: " + ex); return 4; }
        }

        // MANY freshly made pieces, one after another, in ONE call of the caller (a generated
        // pile). LandOne above reads the whole scene again for every piece, which for a pile of
        // 100 pieces in a scene of 30,000 entities is three million entities read. A session
        // reads the scene once and adds each new piece to what it already knows.
        //
        // It must not be kept across frames: it holds entities as they were when it was made,
        // and anything the user deletes or moves afterwards is not noticed.
        //
        // The area it knows grows when a piece needs more room than the ones before it (a long
        // piece can slide further); the scene is then read again, once.
        public sealed class LandSession
        {
            internal Scene Scene;
            // The gathered scene and the pieces landed so far. Typed as object because the
            // types behind them are private to the engine; see WorldOf / BodiesOf.
            internal object WorldRef;
            internal object BodiesRef;
            internal bool UseMeshes;
            internal float MinX, MinY, MaxX, MaxY;               // the area World covers
            internal float HintMinX, HintMinY, HintMaxX, HintMaxY;
            internal float Margin;
            // For the result line.
            public int Pieces, SceneReads, PushedDown, TooTall, Sunk;
            public long SceneReadMillis;
            public float HighestAboveGround = float.NaN;
        }

        private static World WorldOf(LandSession s) => (World)s.WorldRef;
        private static List<Body> BodiesOf(LandSession s)
        {
            if (s.BodiesRef == null) s.BodiesRef = new List<Body>();
            return (List<Body>)s.BodiesRef;
        }

        // min / max: the area the pieces will be dropped in (height is not used).
        public static LandSession BeginLanding(Scene scene, Vec3 min, Vec3 max)
        {
            return new LandSession
            {
                Scene = scene,
                HintMinX = Math.Min(min.x, max.x), HintMinY = Math.Min(min.y, max.y),
                HintMaxX = Math.Max(min.x, max.x), HintMaxY = Math.Max(min.y, max.y),
            };
        }

        // A piece the caller put somewhere by other means (the single-ray fallback): from now
        // on it is there for the pieces that follow, as it was when every piece read the scene
        // again.
        public static void AddPlaced(LandSession session, GameEntity piece)
        {
            try
            {
                if (session == null || WorldOf(session) == null || piece == null || piece.Pointer == UIntPtr.Zero) return;
                var body = Body.From(new[] { piece });
                if (!body.HasShape) return;
                WorldOf(session).AddMoving(body);
                WorldOf(session).Landed(body);
                BodiesOf(session).Add(body);
            }
            catch (Exception ex) { Log.Error("PlacementEngine.AddPlaced failed: " + ex); }
        }

        // As LandOne, inside a session. Terrain Only, or no session, falls back to LandOne.
        public static int LandOne(LandSession session, GameEntity piece, float startBottom, Options opt, out float topZ, StringBuilder diag = null)
        {
            topZ = float.MinValue;
            if (session == null || session.Scene == null) return 4;
            if (opt.TerrainOnly) return LandOne(session.Scene, piece, startBottom, opt, out topZ, diag);
            Body body = null;
            bool added = false;
            try
            {
                if (piece == null || piece.Pointer == UIntPtr.Zero) return 4;
                body = Body.From(new[] { piece });
                if (!body.HasShape) return 3;
                if (body.WMin.z < startBottom) body.Translate(V(0f, 0f, startBottom - body.WMin.z));

                // The same room round the piece as BuildWorld gives it.
                float margin = 0.5f;
                if (opt.Tilt) margin += 10f * Math.Max(0.1f, ((body.WMax.x - body.WMin.x) + (body.WMax.y - body.WMin.y)) * 0.4f);
                float nx0 = body.WMin.x - margin, ny0 = body.WMin.y - margin, nx1 = body.WMax.x + margin, ny1 = body.WMax.y + margin;

                bool covered = WorldOf(session) != null && session.UseMeshes == opt.UseMeshSupports
                    && nx0 >= session.MinX && ny0 >= session.MinY && nx1 <= session.MaxX && ny1 <= session.MaxY;
                if (!covered)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    session.Margin = Math.Max(session.Margin, margin);
                    float x0 = Math.Min(nx0, session.HintMinX - session.Margin), y0 = Math.Min(ny0, session.HintMinY - session.Margin);
                    float x1 = Math.Max(nx1, session.HintMaxX + session.Margin), y1 = Math.Max(ny1, session.HintMaxY + session.Margin);
                    if (WorldOf(session) != null)
                    {
                        x0 = Math.Min(x0, session.MinX); y0 = Math.Min(y0, session.MinY);
                        x1 = Math.Max(x1, session.MaxX); y1 = Math.Max(y1, session.MaxY);
                    }
                    var all = new List<Body>(BodiesOf(session)) { body };
                    var world = World.Build(session.Scene, V(x0, y0, 0f), V(x1, y1, float.MaxValue), opt.UseMeshSupports, all);
                    // The earlier pieces have landed already; the new one waits.
                    foreach (var b in BodiesOf(session)) world.Landed(b);
                    foreach (var ptr in body.Pointers) world.Waiting.Add(ptr);
                    session.WorldRef = world;
                    session.UseMeshes = opt.UseMeshSupports;
                    session.MinX = x0; session.MinY = y0; session.MaxX = x1; session.MaxY = y1;
                    session.SceneReads++;
                    session.SceneReadMillis += watch.ElapsedMilliseconds;
                }
                else WorldOf(session).AddMoving(body);
                added = true;

                int code = SettleBody(body, WorldOf(session), opt, diag);
                if (code != 2 && code != 3)
                {
                    int flags = LimitHeight(body, WorldOf(session), opt, diag, out float above);
                    if ((flags & 1) != 0) session.PushedDown++;
                    if ((flags & 2) != 0) session.TooTall++;
                    if (Finite(above) && (float.IsNaN(session.HighestAboveGround) || above > session.HighestAboveGround)) session.HighestAboveGround = above;
                    if (ApplySink(body, opt) > 0f) session.Sunk++;
                }
                body.SyncEditor();
                topZ = body.WMax.z;
                session.Pieces++;
                if (code == 2)
                {
                    // Nothing below: the caller puts the piece somewhere by other means, so
                    // where it is now must not be remembered.
                    WorldOf(session).Forget(body);
                    added = false;
                    return code;
                }
                WorldOf(session).Landed(body);
                BodiesOf(session).Add(body);
                added = false;
                return code;
            }
            catch (Exception ex)
            {
                Log.Error("PlacementEngine.LandOne (session) failed: " + ex);
                try { if (added && body != null) WorldOf(session).Forget(body); } catch { }
                return 4;
            }
        }

        // Pile: gather the selection over one spot and let the pieces fall one after another,
        // each landing on the ones before it.
        //
        // radius < 0 means "work it out": wide enough that the pieces would cover the ground a
        // little more than once, which gives a mound one to two pieces high.
        //
        // WHERE EACH PIECE IS THROWN. Picking one random spot per piece builds a tower: with no
        // bouncing or rolling, whatever lands in the middle stays in the middle (measured: 16
        // crates and sacks came out as a column five pieces high). A thrown object ends up in a
        // low spot, so each piece is offered several random spots and takes the one where it
        // would come to rest lowest.
        public static Result Pile(Scene scene, List<GameEntity> selection, Options opt, float radius, bool randomYaw, int seed = 0)
        {
            var result = new Result();
            if (scene == null || selection == null || selection.Count == 0) { result.Error = "Nothing selected."; return result; }
            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var rng = seed == 0 ? new Random() : new Random(seed);
                var bodies = MakeBodies(selection, false).Where(b => b.HasShape).ToList();
                if (bodies.Count == 0) { result.Error = "Nothing in the selection has a mesh to measure."; return result; }

                // Largest footprint first: big pieces make the base, small ones end up on top.
                bodies = bodies.OrderByDescending(b => (b.WMax.x - b.WMin.x) * (b.WMax.y - b.WMin.y)).ToList();

                var center = V(0f, 0f, 0f);
                float top = float.MinValue;
                foreach (var b in bodies) { center = center + b.Center; top = Math.Max(top, b.WMax.z); }
                center = center * (1f / bodies.Count);

                if (radius < 0f)
                {
                    float area = 0f;
                    foreach (var b in bodies) area += (b.WMax.x - b.WMin.x) * (b.WMax.y - b.WMin.y);
                    radius = Math.Max(0.5f, (float)Math.Sqrt(area / (Math.PI * 1.3)));
                }

                var worldWatch = System.Diagnostics.Stopwatch.StartNew();
                var world = BuildWorld(scene, bodies, opt, Math.Max(0f, radius) + 0.5f);
                result.WorldMillis = worldWatch.ElapsedMilliseconds;
                result.Pieces = bodies.Count;
                result.MaxHeight = Math.Max(0f, opt.MaxHeight);
                result.Diag.AppendLine($"pile: {bodies.Count} piece(s), radius {radius:0.##}, {world.Meshes.Count} mesh candidate(s).");

                // Every piece starts above everything that has been stacked so far.
                float ceiling = top + 0.5f;
                foreach (var body in bodies)
                {
                    try
                    {
                        if (randomYaw)
                            body.RotateAbout(body.Center, Up, (float)(rng.NextDouble() * Math.PI * 2.0));

                        var c = body.Center;
                        float tx = c.x, ty = c.y;
                        if (radius > 0f)
                        {
                            float hx = (body.WMax.x - body.WMin.x) * 0.35f, hy = (body.WMax.y - body.WMin.y) * 0.35f;
                            float lowest = float.MaxValue;
                            for (int attempt = 0; attempt < 8; attempt++)
                            {
                                double ang = rng.NextDouble() * Math.PI * 2.0;
                                double r = Math.Sqrt(rng.NextDouble()) * radius;
                                float px = center.x + (float)(Math.Cos(ang) * r);
                                float py = center.y + (float)(Math.Sin(ang) * r);

                                // How high it would end up here: the highest thing under its middle
                                // and under four points around it.
                                float h = world.SupportAt(px, py, ceiling, body, true);
                                h = Math.Max(h, world.SupportAt(px - hx, py - hy, ceiling, body, true));
                                h = Math.Max(h, world.SupportAt(px + hx, py - hy, ceiling, body, true));
                                h = Math.Max(h, world.SupportAt(px - hx, py + hy, ceiling, body, true));
                                h = Math.Max(h, world.SupportAt(px + hx, py + hy, ceiling, body, true));
                                if (h < lowest) { lowest = h; tx = px; ty = py; }
                            }
                        }
                        body.Translate(V(tx - c.x, ty - c.y, ceiling - body.WMin.z));

                        int code = SettleBody(body, world, opt, result.Diag);
                        Tally(result, code, body);
                        if (code != 2 && code != 3) AfterLanding(body, world, opt, result);
                        body.SyncEditor();
                        ceiling = Math.Max(ceiling, body.WMax.z + 0.5f);
                    }
                    catch (Exception ex) { result.Failed.Add($"'{body.Name}': {ex.Message}"); }
                    world.Landed(body);
                }
                Timing(result, world, watch, "pile");
                result.Success = result.Moved > 0;
                if (!result.Success) result.Error = result.Failed.Count > 0 ? result.Failed[0] : "Nothing landed.";
            }
            catch (Exception ex) { result.Error = ex.Message; Log.Error("PlacementEngine.Pile failed: " + ex); }
            return result;
        }

        // ------------------------------------------------------------------ line

        public static bool HasLine { get; private set; }
        public static Vec3 LineA { get; private set; }
        public static Vec3 LineB { get; private set; }
        public static float LineLength => HasLine ? Len(LineB - LineA) : 0f;

        public enum AlignAxis { Auto, X, Y, Z }

        public static void ClearLine() { HasLine = false; }

        public static bool SetLine(Vec3 a, Vec3 b, out string message)
        {
            if (!Finite(a) || !Finite(b) || Len(b - a) < 0.01f)
            {
                message = "Those two points are in the same place - a line needs two different points.";
                return false;
            }
            LineA = a; LineB = b; HasLine = true;
            message = $"Line set: {Len(b - a):0.00} m, from ({a.x:0.0}, {a.y:0.0}, {a.z:0.0}) to ({b.x:0.0}, {b.y:0.0}, {b.z:0.0}).";
            return true;
        }

        // Two or more selected: the line runs between the two origins furthest apart.
        // One selected: the line is that entity's own long axis.
        public static bool SetLineFromSelection(List<GameEntity> selection, out string message)
        {
            var roots = TopLevel(selection ?? new List<GameEntity>());
            if (roots.Count == 0) { message = "Select two entities (or one long one) to take the line from."; return false; }

            if (roots.Count == 1)
            {
                var body = Body.From(roots);
                if (!body.HasShape) { message = "That entity has no mesh to take a direction from - select two entities instead."; return false; }
                var axis = LongAxis(roots[0], body, AlignAxis.Auto, out float half, out Vec3 mid);
                return SetLine(mid - axis * half, mid + axis * half, out message);
            }

            Vec3 a = roots[0].GetGlobalFrame().origin, b = roots[1].GetGlobalFrame().origin;
            float best = -1f;
            for (int i = 0; i < roots.Count; i++)
                for (int j = i + 1; j < roots.Count; j++)
                {
                    var pi = roots[i].GetGlobalFrame().origin; var pj = roots[j].GetGlobalFrame().origin;
                    float d = Len(pj - pi);
                    if (d > best) { best = d; a = pi; b = pj; }
                }
            return SetLine(a, b, out message);
        }

        // The direction a piece "points": a named local axis, or (Auto) the longest side of the
        // box around the entity and everything under it, measured in the entity's own axes.
        private static Vec3 LongAxis(GameEntity root, Body body, AlignAxis choice, out float halfLength, out Vec3 mid)
        {
            var f = root.GetGlobalFrame();
            var axes = new[] { f.rotation.s, f.rotation.f, f.rotation.u };
            var unit = new[] { Norm(axes[0]), Norm(axes[1]), Norm(axes[2]) };
            var min = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
            var max = new[] { float.MinValue, float.MinValue, float.MinValue };
            foreach (var p in body.Parts)
                for (int i = 0; i < 8; i++)
                {
                    var rel = p.Corner(i) - f.origin;
                    for (int k = 0; k < 3; k++)
                    {
                        float v = Dot(rel, unit[k]);
                        if (v < min[k]) min[k] = v;
                        if (v > max[k]) max[k] = v;
                    }
                }

            int pick;
            if (choice == AlignAxis.X) pick = 0;
            else if (choice == AlignAxis.Y) pick = 1;
            else if (choice == AlignAxis.Z) pick = 2;
            else
            {
                pick = 0;
                if (body.HasShape)
                    for (int k = 1; k < 3; k++)
                        if (max[k] - min[k] > max[pick] - min[pick]) pick = k;
            }

            if (body.HasShape)
            {
                halfLength = (max[pick] - min[pick]) * 0.5f;
                mid = f.origin + unit[0] * ((min[0] + max[0]) * 0.5f) + unit[1] * ((min[1] + max[1]) * 0.5f) + unit[2] * ((min[2] + max[2]) * 0.5f);
            }
            else { halfLength = 0.5f; mid = f.origin; }
            return unit[pick];
        }

        public class LineOptions
        {
            public AlignAxis Axis = AlignAxis.Auto;
            // Turn and move in the ground plane only: the piece stays upright and keeps its height.
            public bool Flat = false;
            // The point of the piece that is held / put on the line: its origin, or the middle of its box.
            public bool UseOrigin = true;
        }

        private static Vec3 Handle(Body body, LineOptions o) =>
            (o.UseOrigin || !body.HasShape) ? body.Roots[0].GetGlobalFrame().origin : body.Center;

        // Turn each piece so it runs along the line. With snap, also move it onto the line.
        public static Result AlignToLine(List<GameEntity> selection, LineOptions o, bool rotate, bool snap)
        {
            var result = new Result();
            if (!HasLine) { result.Error = "No line set yet."; return result; }
            var bodies = MakeBodies(selection ?? new List<GameEntity>(), false);
            if (bodies.Count == 0) { result.Error = "Nothing selected."; return result; }

            var line = Norm(LineB - LineA);
            var lineFlat = Norm(V(line.x, line.y, 0f));
            if (o.Flat && Len(lineFlat) < 0.5f) { result.Error = "The line is vertical, so there is no ground direction to follow. Turn off Keep Upright."; return result; }

            foreach (var body in bodies)
            {
                try
                {
                    var root = body.Roots[0];
                    if (rotate)
                    {
                        var axis = LongAxis(root, body, o.Axis, out _, out _);
                        var pivot = Handle(body, o);
                        if (o.Flat)
                        {
                            var a2 = Norm(V(axis.x, axis.y, 0f));
                            if (Len(a2) > 0.5f)
                            {
                                var target = Dot(a2, lineFlat) < 0f ? lineFlat * -1f : lineFlat;
                                float ang = (float)Math.Atan2(a2.x * target.y - a2.y * target.x, a2.x * target.x + a2.y * target.y);
                                if (Math.Abs(ang) > 1e-5f) body.RotateAbout(pivot, Up, ang);
                            }
                            else result.Failed.Add($"'{body.Name}': its chosen axis points straight up, nothing to turn.");
                        }
                        else
                        {
                            var target = Dot(axis, line) < 0f ? line * -1f : line;
                            var turn = Cross(axis, target);
                            float sin = Len(turn), cos = Dot(axis, target);
                            float ang = (float)Math.Atan2(sin, cos);
                            if (ang > 1e-5f && sin > 1e-7f) body.RotateAbout(pivot, Norm(turn), ang);
                        }
                    }

                    if (snap)
                    {
                        var h = Handle(body, o);
                        Vec3 delta;
                        if (o.Flat)
                        {
                            float t = (h.x - LineA.x) * lineFlat.x + (h.y - LineA.y) * lineFlat.y;
                            delta = V(LineA.x + lineFlat.x * t - h.x, LineA.y + lineFlat.y * t - h.y, 0f);
                        }
                        else
                        {
                            float t = Dot(h - LineA, line);
                            delta = LineA + line * t - h;
                        }
                        if (Len(delta) > 1e-5f) body.Translate(delta);
                    }

                    body.SyncEditor();
                    result.Moved++;
                }
                catch (Exception ex) { result.Failed.Add($"'{body.Name}': {ex.Message}"); }
            }
            result.Success = result.Moved > 0;
            if (!result.Success) result.Error = result.Failed.Count > 0 ? result.Failed[0] : "Nothing moved.";
            return result;
        }

        // Align, then resize each piece so its box runs exactly from one end of the line to the
        // other, and put it there. keepShape: the whole piece grows or shrinks; otherwise only
        // its length along the line changes.
        public static Result FitToLine(List<GameEntity> selection, LineOptions o, bool keepShape, bool endToEnd = false)
        {
            if (endToEnd)
            {
                var roots = MakeBodies(selection ?? new List<GameEntity>(), false);
                if (roots.Count > 1) return FitEndToEnd(selection, o, keepShape);
            }
            var result = AlignToLine(selection, o, true, false);
            if (!result.Success) return result;
            result.Moved = 0;
            var bodies = MakeBodies(selection ?? new List<GameEntity>(), false);
            var span = LineB - LineA;
            if (o.Flat) span = V(span.x, span.y, 0f);
            float want = Len(span);
            if (want < 0.01f) { result.Success = false; result.Error = "The line is too short to fit anything to."; return result; }
            var middle = (LineA + LineB) * 0.5f;
            foreach (var body in bodies)
            {
                try
                {
                    if (!body.HasShape) { result.Failed.Add($"'{body.Name}': no mesh or collision to measure, not resized."); continue; }
                    var axis = LongAxis(body.Roots[0], body, o.Axis, out float half, out Vec3 mid);
                    if (half < 0.005f) { result.Failed.Add($"'{body.Name}': too thin along the line to resize."); continue; }
                    float k = want / (half * 2f);
                    if (k < 0.01f || k > 200f) { result.Failed.Add($"'{body.Name}': would need a size change of x{k:0.##}, skipped."); continue; }
                    body.ScaleAbout(mid, k, axis, !keepShape);
                    var delta = middle - mid;
                    if (o.Flat) delta = V(delta.x, delta.y, 0f);
                    if (Len(delta) > 1e-5f) body.Translate(delta);
                    body.SyncEditor();
                    result.Moved++;
                    result.Diag.AppendLine($"fit '{body.Name}': length {half * 2f:0.00} -> {want:0.00} m (x{k:0.###}, {(keepShape ? "whole size" : "length only")})");
                }
                catch (Exception ex) { result.Failed.Add($"'{body.Name}': {ex.Message}"); }
            }
            result.Success = result.Moved > 0;
            if (!result.Success) result.Error = result.Failed.Count > 0 ? result.Failed[0] : "Nothing resized.";
            return result;
        }

        // Several pieces: all get the SAME size change, so that laid one after another, box
        // end against box end, they run exactly from one end of the line to the other. Order:
        // as they already lie along the line.
        private static Result FitEndToEnd(List<GameEntity> selection, LineOptions o, bool keepShape)
        {
            var result = AlignToLine(selection, o, true, false);
            if (!result.Success) return result;
            result.Moved = 0;
            var span = LineB - LineA;
            if (o.Flat) span = V(span.x, span.y, 0f);
            float want = Len(span);
            if (want < 0.01f) { result.Success = false; result.Error = "The line is too short to fit anything to."; return result; }
            var dirN = Norm(span);

            var items = new List<Tuple<Body, Vec3, float, Vec3>>();   // body, axis, half, mid
            foreach (var body in MakeBodies(selection ?? new List<GameEntity>(), false))
            {
                if (!body.HasShape) { result.Failed.Add($"'{body.Name}': no mesh or collision to measure, left out."); continue; }
                var axis = LongAxis(body.Roots[0], body, o.Axis, out float half, out Vec3 mid);
                if (half < 0.005f) { result.Failed.Add($"'{body.Name}': too thin along the line, left out."); continue; }
                items.Add(Tuple.Create(body, axis, half, mid));
            }
            if (items.Count == 0) { result.Success = false; result.Error = result.Failed.Count > 0 ? result.Failed[0] : "Nothing to resize."; return result; }

            float total = items.Sum(i => i.Item3 * 2f);
            float k = want / total;
            if (k < 0.01f || k > 200f) { result.Success = false; result.Error = $"The pieces would need a size change of x{k:0.##}; nothing was resized."; return result; }

            items = items.OrderBy(i => Dot(i.Item4 - LineA, dirN)).ToList();
            float along = 0f;
            foreach (var it in items)
            {
                try
                {
                    var body = it.Item1;
                    float len = it.Item3 * 2f * k;
                    body.ScaleAbout(it.Item4, k, it.Item2, !keepShape);
                    var target = LineA + dirN * (along + len * 0.5f);
                    var delta = target - it.Item4;
                    if (o.Flat) delta = V(delta.x, delta.y, 0f);
                    if (Len(delta) > 1e-5f) body.Translate(delta);
                    body.SyncEditor();
                    along += len;
                    result.Moved++;
                    result.Diag.AppendLine($"fit '{body.Name}': length {it.Item3 * 2f:0.00} -> {len:0.00} m (x{k:0.###}), ends at {along:0.00} of {want:0.00} m");
                }
                catch (Exception ex) { result.Failed.Add($"'{it.Item1.Name}': {ex.Message}"); }
            }
            result.Success = result.Moved > 0;
            if (!result.Success) result.Error = result.Failed.Count > 0 ? result.Failed[0] : "Nothing resized.";
            return result;
        }

        // Spread the selection evenly from one end of the line to the other, in the order the
        // pieces already lie along it.
        public static Result DistributeOnLine(List<GameEntity> selection, LineOptions o)
        {
            var result = new Result();
            if (!HasLine) { result.Error = "No line set yet."; return result; }
            var bodies = MakeBodies(selection ?? new List<GameEntity>(), false);
            if (bodies.Count == 0) { result.Error = "Nothing selected."; return result; }

            var line = Norm(LineB - LineA);
            bodies = bodies.OrderBy(b => Dot(Handle(b, o) - LineA, line)).ToList();
            for (int i = 0; i < bodies.Count; i++)
            {
                try
                {
                    float t = bodies.Count == 1 ? 0.5f : (float)i / (bodies.Count - 1);
                    var target = LineA + (LineB - LineA) * t;
                    var h = Handle(bodies[i], o);
                    var delta = target - h;
                    if (o.Flat) delta = V(delta.x, delta.y, 0f);
                    if (Len(delta) > 1e-5f) bodies[i].Translate(delta);
                    bodies[i].SyncEditor();
                    result.Moved++;
                }
                catch (Exception ex) { result.Failed.Add($"'{bodies[i].Name}': {ex.Message}"); }
            }
            result.Success = result.Moved > 0;
            if (!result.Success) result.Error = result.Failed.Count > 0 ? result.Failed[0] : "Nothing moved.";
            return result;
        }

        // ------------------------------------------------------------------ diagnostics

        // Test check, independent of the settle code's own bookkeeping. For every selected piece
        // and every sample across it, the piece occupies a height span [bottom, top] there (one
        // ray up and one ray down on its own collision). Reports:
        //   overlap  - how deep that span cuts into another selected piece's span or the terrain
        //   floating - no sample of the piece is within 3 cm of terrain or of another piece's top
        // Pieces are treated as solid between their bottom and top, so a hollow or arched piece
        // reads as overlapping whatever sits inside it.
        private static bool SpanAt(Body body, float x, float y, float zLow, float zHigh, out float bottom, out float top)
        {
            bottom = float.MaxValue; top = float.MinValue;
            foreach (var p in body.Parts)
            {
                // every Part of a Body is already a usable one
                if (x < p.WMin.x || x > p.WMax.x || y < p.WMin.y || y > p.WMax.y) continue;
                bool up = false, down = false;
                if (p.HasBody)
                {
                    float len = 0f;
                    try { if (p.E.RayHitEntity(V(x, y, zLow), Up, zHigh - zLow, ref len) && Finite(len) && len >= 0f) { bottom = Math.Min(bottom, zLow + len); up = true; } } catch { }
                    len = 0f;
                    try { if (p.E.RayHitEntity(V(x, y, zHigh), V(0f, 0f, -1f), zHigh - zLow, ref len) && Finite(len) && len >= 0f) { top = Math.Max(top, zHigh - len); down = true; } } catch { }
                }
                if (!up && !down && !p.HasBody)
                {
                    if (p.RayBox(V(x, y, zLow), Up, out float t1)) bottom = Math.Min(bottom, zLow + t1);
                    if (p.RayBox(V(x, y, zHigh), V(0f, 0f, -1f), out float t2)) top = Math.Max(top, zHigh - t2);
                }
                else if (up != down)
                {
                    // A body with a face missing (the pole has no underside): use the box for the other end.
                    if (!up && p.RayBox(V(x, y, zLow), Up, out float t1)) bottom = Math.Min(bottom, zLow + t1);
                    if (!down && p.RayBox(V(x, y, zHigh), V(0f, 0f, -1f), out float t2)) top = Math.Max(top, zHigh - t2);
                }
            }
            return bottom < float.MaxValue && top > float.MinValue && top >= bottom;
        }

        public static string Clearance(Scene scene, List<GameEntity> selection)
        {
            var bodies = MakeBodies(selection ?? new List<GameEntity>(), false).Where(b => b.HasShape).ToList();
            if (bodies.Count == 0) return "nothing selected";
            float zLow = bodies.Min(b => b.WMin.z) - 5f, zHigh = bodies.Max(b => b.WMax.z) + 5f;

            var sb = new StringBuilder();
            int floating = 0, cutting = 0;
            float worstFloat = 0f, worstCut = 0f;
            foreach (var a in bodies)
            {
                float w = a.WMax.x - a.WMin.x, d = a.WMax.y - a.WMin.y;
                int nx = Math.Max(3, Math.Min(49, (int)Math.Ceiling(w / 0.08f) + 1));
                int ny = Math.Max(3, Math.Min(49, (int)Math.Ceiling(d / 0.08f) + 1));
                float minGap = float.MaxValue, maxCut = 0f;
                string cutWhat = "";
                int cutSamples = 0, allSamples = 0;
                float cutMinX = float.MaxValue, cutMaxX = float.MinValue, cutMinY = float.MaxValue, cutMaxY = float.MinValue;
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        float x = a.WMin.x + w * (i + 0.5f) / nx, y = a.WMin.y + d * (j + 0.5f) / ny;
                        if (!SpanAt(a, x, y, zLow, zHigh, out float aBot, out float aTop)) continue;

                        float ground = scene.GetTerrainHeight(new Vec2(x, y), true);
                        float below = ground;
                        allSamples++;
                        float here = ground - aBot;
                        if (here > maxCut) { maxCut = here; cutWhat = "terrain"; }

                        foreach (var o in bodies)
                        {
                            if (ReferenceEquals(o, a)) continue;
                            if (x < o.WMin.x || x > o.WMax.x || y < o.WMin.y || y > o.WMax.y) continue;
                            if (!SpanAt(o, x, y, zLow, zHigh, out float oBot, out float oTop)) continue;
                            float cut = Math.Min(aTop, oTop) - Math.Max(aBot, oBot);
                            if (cut > maxCut) { maxCut = cut; cutWhat = o.Name; }
                            if (cut > here) here = cut;
                            if (oTop <= aBot + 0.05f && oTop > below) below = oTop;
                        }
                        if (here > 0.03f)
                        {
                            cutSamples++;
                            cutMinX = Math.Min(cutMinX, x); cutMaxX = Math.Max(cutMaxX, x);
                            cutMinY = Math.Min(cutMinY, y); cutMaxY = Math.Max(cutMaxY, y);
                        }
                        minGap = Math.Min(minGap, aBot - below);
                    }

                if (minGap == float.MaxValue) { sb.AppendLine($"  {a.Name}: no shape found by rays"); continue; }
                if (minGap > 0.03f) { floating++; var fo = a.Roots[0].GetGlobalFrame(); sb.AppendLine($"  FLOATING {a.Name}: {minGap:0.000} m above the nearest thing, bottom z {a.WMin.z:0.00}, origin ({fo.origin.x:0.00},{fo.origin.y:0.00},{fo.origin.z:0.00}) scale {fo.rotation.u.Length:0.00}"); }
                if (maxCut > 0.03f) { cutting++; sb.AppendLine($"  OVERLAP {a.Name}: {maxCut:0.000} m into {cutWhat}, bottom z {a.WMin.z:0.00}; {cutSamples} of {allSamples} samples, patch {cutMaxX - cutMinX + w / nx:0.00} x {cutMaxY - cutMinY + d / ny:0.00} m"); }
                worstFloat = Math.Max(worstFloat, minGap);
                worstCut = Math.Max(worstCut, maxCut);
            }
            return $"{bodies.Count} piece(s): {floating} floating, {cutting} overlapping. Largest gap {worstFloat:0.000} m, deepest overlap {worstCut:0.000} m.\n" + sb;
        }

        // What the engine actually answers for the selection. Used by the test hook to settle
        // questions that cannot be read off the API: does RayHitEntity test the visible mesh,
        // does a moved entity's collision move with it in the same frame.
        public static string Diagnose(Scene scene, List<GameEntity> selection)
        {
            var sb = new StringBuilder();
            foreach (var root in TopLevel(selection ?? new List<GameEntity>()))
            {
                var body = Body.From(new[] { root });
                var f = root.GetGlobalFrame();
                sb.AppendLine($"'{body.Name}' origin=({f.origin.x:0.00},{f.origin.y:0.00},{f.origin.z:0.00}) parts={body.Parts.Count} entities={body.Pointers.Count}");
                if (!body.HasShape) { sb.AppendLine("  no shape"); continue; }
                sb.AppendLine($"  my box  min=({body.WMin.x:0.00},{body.WMin.y:0.00},{body.WMin.z:0.00}) max=({body.WMax.x:0.00},{body.WMax.y:0.00},{body.WMax.z:0.00})");
                try
                {
                    var g = root.GetGlobalBoundingBox();
                    sb.AppendLine($"  eng box min=({g.min.x:0.00},{g.min.y:0.00},{g.min.z:0.00}) max=({g.max.x:0.00},{g.max.y:0.00},{g.max.z:0.00}) meshes={root.MultiMeshComponentCount}");
                }
                catch (Exception ex) { sb.AppendLine("  eng box threw " + ex.Message); }

                var c = body.Center;
                sb.AppendLine($"  has body: {string.Join(",", body.Parts.Select(p => p.HasBody ? "y" : "n"))}");
                var centre = new List<KeyValuePair<float, float>> { new KeyValuePair<float, float>(c.x, c.y) };
                var viaBody = Undersides(body, centre, true, out bool usedBody);
                var viaBox = Undersides(body, centre, false, out _);
                sb.AppendLine($"  underside at centre: body {(usedBody && viaBody.Count > 0 ? viaBody[0].Bottom.ToString("0.000") : "miss")}, box {(viaBox.Count > 0 ? viaBox[0].Bottom.ToString("0.000") : "miss")}");

                // Down at the piece itself from above: mesh ray vs collision ray.
                float len = 0f; bool md = false;
                try { md = root.RayHitEntity(V(c.x, c.y, body.WMax.z + 1f), Down, 50f, ref len); } catch (Exception ex) { sb.AppendLine("  RayHitEntity threw " + ex.Message); }
                sb.AppendLine($"  own top by mesh ray: {(md ? (body.WMax.z + 1f - len).ToString("0.000") : "miss")}");
                bool ph = scene.RayCastForClosestEntityOrTerrain(V(c.x, c.y, body.WMax.z + 1f), V(c.x, c.y, body.WMax.z - 200f), out float dist, out Vec3 pt, out WeakGameEntity hit, 0.01f);
                sb.AppendLine($"  collision ray from above: {(ph ? (body.WMax.z + 1f - dist).ToString("0.000") : "miss")} on '{(ph && hit.IsValid ? Safe(() => hit.Name) : "terrain/none")}' self={(ph && hit.IsValid && body.Pointers.Contains(hit.Pointer))}");

                var world = World.Build(scene, body.WMin, V(body.WMax.x, body.WMax.y, body.WMax.z + 1000f), true, new[] { body });
                float sup = world.SupportAt(c.x, c.y, body.WMax.z + 0.02f, body, true);
                float terrain = float.NaN;
                try { terrain = scene.GetTerrainHeight(new Vec2(c.x, c.y), true); } catch { }
                sb.AppendLine($"  support under centre: {sup:0.000} (terrain {terrain:0.000}), mesh candidates {world.Meshes.Count}");
            }
            return sb.Length == 0 ? "nothing selected" : sb.ToString();
        }
    }
}
