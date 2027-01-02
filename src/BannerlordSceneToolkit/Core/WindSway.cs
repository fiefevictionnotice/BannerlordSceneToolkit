using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace BannerlordSceneToolkit
{
    // Wind sway (2026-12-31): sets up the game's own WaveFloater script so a piece rocks back and
    // forth, without the two traps of adding the script by hand:
    //   1. WaveFloater rebuilds the rotation every frame and loses the entity's scale, so a scaled
    //      piece (or a piece under a scaled parent) jumps to full size. Here the script goes on an
    //      EMPTY HOLDER at scale 1, placed at the piece's origin at the top level of the scene,
    //      and the piece becomes its child with its own scale untouched.
    //   2. Its presets switch sliding ("bounce") on. Here only rotation is set.
    // The script's axis boxes are WORLD axes (its own code never applies the entity's rotation
    // to the axis), so X / Y / Z here mean the scene's X / Y / Z.
    public static class WindSway
    {
        public const string HolderName = "stk_sway_holder";

        private static readonly BindingFlags NonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

        public static string Apply(IList<GameEntity> selection, char axis, float angleDeg, float frequency)
        {
            if (selection == null || selection.Count == 0) return "Select the piece(s) that should sway first.";
            Scene scene = LiveScene.Current;
            if (scene == null) return "No scene is open.";
            int made = 0, updated = 0, failed = 0, unlinked = 0;
            foreach (var e in new List<GameEntity>(selection))
            {
                try
                {
                    if (e == null || e.Pointer == UIntPtr.Zero) continue;
                    GameEntity holder = HolderOf(e);
                    if (holder == null)
                    {
                        // A piece inside a placed prefab cannot leave it while the prefab link is
                        // live, so the link on its top-level piece is broken first (nothing moves).
                        GameEntity top = e;
                        while (top.Parent != null) top = top.Parent;
                        if (top != e)
                        {
                            string live = null;
                            try { live = top.GetPrefabName(); } catch { }
                            if (!string.IsNullOrEmpty(live)) { top.BreakPrefab(); unlinked++; }
                        }

                        MatrixFrame g = e.GetGlobalFrame();
                        holder = GameEntity.CreateEmpty(scene, true, false, true);
                        if (holder == null) { failed++; continue; }
                        holder.Name = HolderName;
                        MatrixFrame hf = MatrixFrame.Identity;
                        hf.origin = g.origin;
                        holder.SetGlobalFrame(in hf, true);
                        holder.AddChild(e, true);                       // keeps the piece where it is
                        e.SetGlobalFrame(in g, true);
                        try { EditorFrameSync.Sync(holder); EditorFrameSync.Sync(e); } catch { }
                        holder.CreateAndAddScriptComponent("WaveFloater", true);
                        made++;
                    }
                    else updated++;

                    if (!Configure(holder, axis, angleDeg, frequency)) failed++;
                }
                catch (Exception ex)
                {
                    failed++;
                    MaterialSwapTool.Log.Warn("[WindSway] failed on one piece: " + ex);
                }
            }
            string msg = $"Wind sway: {made} set up, {updated} updated" + (failed > 0 ? $", {failed} failed (see tool.log)" : "") +
                         $". Axis {char.ToUpper(axis)}, {angleDeg:0.#} deg each way, speed {frequency:0.##}." +
                         (unlinked > 0 ? $" {unlinked} prefab link(s) were broken so the piece could be moved out." : "") +
                         (made > 0 ? " Each piece now sits under an empty '" + HolderName + "'." : "");
            MaterialSwapTool.Log.Info("[WindSway] " + msg);
            return msg;
        }

        public static string Stop(IList<GameEntity> selection)
        {
            if (selection == null || selection.Count == 0) return "Select the swaying piece(s) first.";
            int stopped = 0;
            foreach (var e in new List<GameEntity>(selection))
            {
                try
                {
                    var holder = HolderOf(e);
                    if (holder != null && Configure(holder, '-', 0f, 1f)) stopped++;
                }
                catch (Exception ex) { MaterialSwapTool.Log.Warn("[WindSway] stop failed on one piece: " + ex.Message); }
            }
            string msg = stopped > 0 ? $"Wind sway stopped on {stopped} piece(s). The holders stay; Apply starts them again."
                                     : "Nothing in the selection has a wind sway holder.";
            MaterialSwapTool.Log.Info("[WindSway] " + msg);
            return msg;
        }

        // The holder for a piece: the piece itself when it is one, otherwise its direct parent when
        // that is one.
        private static GameEntity HolderOf(GameEntity e)
        {
            if (IsHolder(e)) return e;
            var p = e.Parent;
            return p != null && IsHolder(p) ? p : null;
        }

        private static bool IsHolder(GameEntity e)
        {
            try { return e != null && e.Name == HolderName && e.HasScriptOfType<WaveFloater>(); }
            catch { return false; }
        }

        private static bool Configure(GameEntity holder, char axis, float angleDeg, float frequency)
        {
            var wf = holder.GetFirstScriptOfType<WaveFloater>();
            if (wf == null)
            {
                MaterialSwapTool.Log.Warn("[WindSway] the WaveFloater script did not appear on the holder.");
                return false;
            }
            // Back to the rest pose before the rest pose is read again below.
            Invoke(wf, "ResetMatrix");
            wf.oscillateAtX = axis == 'x'; wf.oscillateAtY = axis == 'y'; wf.oscillateAtZ = axis == 'z';
            wf.maxOscillationAngle = angleDeg;
            wf.oscillationFrequency = frequency;
            wf.bounceX = false; wf.bounceY = false; wf.bounceZ = false;
            // Recomputes the axis, speed and the two end poses from the fields just set.
            return Invoke(wf, "OnEditorInit");
        }

        private static bool Invoke(WaveFloater wf, string method)
        {
            try
            {
                var m = typeof(WaveFloater).GetMethod(method, NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (m == null) { MaterialSwapTool.Log.Warn("[WindSway] WaveFloater." + method + " not found in this game version."); return false; }
                m.Invoke(wf, null);
                return true;
            }
            catch (Exception ex) { MaterialSwapTool.Log.Warn("[WindSway] WaveFloater." + method + " threw: " + ex.Message); return false; }
        }
    }
}
