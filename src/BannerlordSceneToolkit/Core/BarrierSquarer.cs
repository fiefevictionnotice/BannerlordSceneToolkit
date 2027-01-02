using System;
using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;

namespace BannerlordSceneToolkit
{
    // Sheared barriers (2026-12-31).
    //
    // A tilted barrier that is a CHILD of an unevenly scaled parent (stairs scaled wide in X/Y
    // and squashed in Z) gets a sheared world frame. The editor draws the barrier with the
    // shear, but a physics body cannot shear, so the body is a squared-up box that keeps the
    // FORWARD axis and re-squares UP: the walkable face tilts a few degrees and ends up inches
    // away from where the barrier is drawn. Nudging the barrier makes the drawing jump to that
    // wrong place. A prefab saved from such a piece bakes the shear in, and a prefab swap makes
    // fresh instances from the prefab, so a fix stored on the old instances is lost.
    //
    // The repair keeps the visible face exactly where it is drawn (side and up axes stay) and
    // re-squares only the thickness axis (forward). After that the drawing and the body agree.
    // It runs on every swapped-in entity and, by hotkey, on the selection or the whole scene.
    public static class BarrierSquarer
    {
        public const float ToleranceDeg = 0.5f;

        public static bool IsBarrier(GameEntity e)
        {
            try
            {
                string n = e.Name;
                return !string.IsNullOrEmpty(n) && n.IndexOf("barrier", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        // Fixes every sheared barrier at or below the given entities. Returns how many were changed.
        public static int FixTree(IEnumerable<GameEntity> roots, out int looked)
        {
            looked = 0; int changed = 0;
            var stack = new Stack<GameEntity>(); var seen = new HashSet<UIntPtr>();
            foreach (var r in roots) if (r != null) stack.Push(r);
            int guard = 0;
            while (stack.Count > 0 && guard++ < 400000)
            {
                var e = stack.Pop();
                if (e == null || e.Pointer == UIntPtr.Zero || !seen.Add(e.Pointer)) continue;
                try
                {
                    for (int c = 0; c < e.ChildCount; c++) stack.Push(e.GetChild(c));
                    if (e.Parent == null || !IsBarrier(e)) continue;      // only children can be sheared
                    looked++;
                    if (FixOne(e)) changed++;
                }
                catch (Exception ex) { MaterialSwapTool.Log.Warn("[Barriers] skipped one entity: " + ex.Message); }
            }
            return changed;
        }

        public static int FixTree(GameEntity root)
        {
            return FixTree(new[] { root }, out _);
        }

        private static bool FixOne(GameEntity e)
        {
            MatrixFrame g = e.GetGlobalFrame();
            Vec3 s = g.rotation.s, f = g.rotation.f, u = g.rotation.u;
            float ls = s.Length, lf = f.Length, lu = u.Length;
            if (ls < 1e-5f || lf < 1e-5f || lu < 1e-5f) return false;
            float worst = Math.Max(Off(s, f, ls, lf), Math.Max(Off(s, u, ls, lu), Off(f, u, lf, lu)));
            if (worst <= ToleranceDeg) return false;

            // Left-handed (mirrored) frames are left alone: the scene file cannot store one
            // that is also sheared relative to its parent.
            if (Vec3.DotProduct(Vec3.CrossProduct(s, f), u) < 0f) return false;

            Vec3 n = Vec3.CrossProduct(u, s);                 // normal of the visible face
            float ln = n.Length;
            if (ln < 1e-6f) return false;
            n = n * (1f / ln);
            if (Vec3.DotProduct(n, f) < 0f) n = -n;
            Vec3 un = u * (1f / lu);
            Vec3 sd = Vec3.CrossProduct(n, un);               // side, squared inside the face
            float lsd = sd.Length;
            if (lsd < 1e-6f) return false;
            sd = sd * (1f / lsd);
            if (Vec3.DotProduct(sd, s) < 0f) sd = -sd;

            g.rotation.s = sd * ls;
            g.rotation.f = n * lf;
            g.rotation.u = u;
            e.SetGlobalFrame(in g, true);
            try { EditorFrameSync.Sync(e); } catch { }
            return true;
        }

        private static float Off(Vec3 a, Vec3 b, float la, float lb)
        {
            float c = Vec3.DotProduct(a, b) / (la * lb);
            c = Math.Max(-1f, Math.Min(1f, c));
            return (float)Math.Abs(90.0 - Math.Acos(c) * 180.0 / Math.PI);
        }
    }
}
