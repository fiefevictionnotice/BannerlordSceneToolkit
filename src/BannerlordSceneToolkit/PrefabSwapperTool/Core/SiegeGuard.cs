using System;
using System.Collections.Generic;
using TaleWorlds.Engine;

namespace PrefabSwapperTool.Core
{
    // Siege machines and their spawners are left alone by the transform watcher.
    //
    // WHY (2026-12-03). The editor crashed inside the engine (access violation in
    // TaleWorlds.Native.dll, no managed exception) while a siege ladder was being placed and
    // resized with the toolkit loaded; the same placement without the toolkit did not crash.
    // The watcher's last log line was "duplicate detected - tracking the new copy" a few seconds
    // earlier. A spawner (SiegeLadderSpawner and the other *Spawner scripts) is not a plain prop:
    // the editor builds the machine under it and REBUILDS those children whenever the spawner is
    // edited or resized. The watcher keeps entity references between frames, reads their frames
    // every sample, and on a duplicate clears the runtime flags of the copy's whole tree - on a
    // spawner that tree is the editor's own generated machine. The exact faulting step was not
    // captured (the crash dump was cancelled), so the watcher simply does not touch these.
    //
    // WHAT COUNTS: the entity or any parent that has a script whose class (or a base class) name
    // contains "Spawner", "SiegeWeapon", "SiegeLadder", "SiegeTower", "BatteringRam" or
    // "UsableMachine", or whose entity name contains one of the words below. Erring on the side
    // of ignoring too much only costs "type a number after a drag" on those entities.
    public static class SiegeGuard
    {
        private static readonly string[] ScriptWords =
        {
            "Spawner", "SiegeWeapon", "SiegeLadder", "SiegeTower", "BatteringRam", "UsableMachine",
        };

        private static readonly string[] NameWords =
        {
            "siege", "ladder", "spawner", "batteringram", "battering_ram", "ballista", "mangonel",
            "trebuchet", "catapult",
        };

        // Keyed by native pointer; small and flushed when it grows, so a reused pointer is
        // re-checked soon enough.
        private static readonly Dictionary<UIntPtr, bool> Cache = new Dictionary<UIntPtr, bool>();
        private const int MaxCache = 256;

        public static void ClearCache() => Cache.Clear();

        public static bool IsSiegeRelated(GameEntity entity)
        {
            if (entity == null || entity.Pointer == UIntPtr.Zero) return false;
            if (Cache.TryGetValue(entity.Pointer, out bool known)) return known;

            bool result;
            try { result = Check(entity); }
            catch { result = true; } // could not look at it: leave it alone

            if (Cache.Count >= MaxCache) Cache.Clear();
            Cache[entity.Pointer] = result;
            return result;
        }

        private static bool Check(GameEntity entity)
        {
            GameEntity e = entity;
            for (int depth = 0; depth < 8 && e != null && e.Pointer != UIntPtr.Zero; depth++)
            {
                if (NameMatches(e.Name)) return true;
                if (ScriptMatches(e)) return true;
                e = e.Parent;
            }
            return false;
        }

        private static bool NameMatches(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (string w in NameWords)
                if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static bool ScriptMatches(GameEntity e)
        {
            foreach (ScriptComponentBehavior script in e.GetScriptComponents())
            {
                if (script == null) continue;
                for (Type t = script.GetType(); t != null && t != typeof(object); t = t.BaseType)
                {
                    foreach (string w in ScriptWords)
                        if (t.Name.IndexOf(w, StringComparison.Ordinal) >= 0) return true;
                }
            }
            return false;
        }
    }
}
