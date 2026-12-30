using System;

namespace BannerlordSceneToolkit
{
    // ENGINE LIMIT (found 2026-12-07 from a crash dump): the native tag code copies each of an
    // entity's tags into a 64-byte slot (strcpy_s with size 0x40). A tag of 64 or more characters
    // does not fit, and the next RemoveTag on that entity - ANY tag, not only the long one -
    // aborts the editor with 0xC0000409. The scene loads and saves fine with such a tag, so the
    // crash shows up much later (it surfaced as "Isolate restore crashes the editor").
    //
    // The offender was a toolkit tag: "distributed_" + prefab name + "_mirrored" came to exactly
    // 64 characters. Every tag the toolkit BUILDS from a name (prefab, anchor, user text) must
    // therefore go through Clamp before it is added or searched for.
    public static class SafeTags
    {
        public const int MaxLength = 63;

        // Returns the tag unchanged when it fits. Otherwise keeps the start and replaces the
        // tail with a short stable hash, so two different long names still give two different
        // tags and the same name always gives the same tag (lookups by tag keep working).
        public static string Clamp(string tag)
        {
            if (string.IsNullOrEmpty(tag) || tag.Length <= MaxLength) return tag;

            uint hash = 2166136261;                       // FNV-1a over the whole tag
            foreach (char c in tag) { hash ^= c; hash *= 16777619; }
            var suffix = "_" + hash.ToString("x8");
            var clamped = tag.Substring(0, MaxLength - suffix.Length) + suffix;
            try { MaterialSwapTool.Log.Warn($"[SafeTags] tag was {tag.Length} characters (engine limit {MaxLength}); using '{clamped}' instead of '{tag}'."); }
            catch { /* logging must never break tagging */ }
            return clamped;
        }
        // True when the entity carries a tag the engine cannot hold (64+ characters). Removing
        // ANY tag from such an entity aborts the editor, so callers must not call RemoveTag.
        // Such tags come from scenes saved before Clamp existed (CC_88_battle has two).
        public static bool HasLongTag(TaleWorlds.Engine.GameEntity entity)
        {
            try
            {
                var tags = entity?.Tags;
                if (tags == null) return false;
                foreach (var t in tags) if (t != null && t.Length > MaxLength) return true;
                return false;
            }
            catch { return true; }   // cannot tell = do not risk the native call
        }

        // RemoveTag that refuses to run on an entity with an over-long tag. Returns false (and
        // logs once per entity name) when it was skipped; the tag then stays on the entity.
        public static bool Remove(TaleWorlds.Engine.GameEntity entity, string tag)
        {
            if (entity == null || string.IsNullOrEmpty(tag)) return false;
            if (HasLongTag(entity))
            {
                try { MaterialSwapTool.Log.Warn($"[SafeTags] did NOT remove tag '{tag}' from '{entity.Name}': it carries a tag of {MaxLength + 1}+ characters and the engine would crash. Shorten that tag in the scene file."); }
                catch { }
                return false;
            }
            entity.RemoveTag(tag);
            return true;
        }
    }
}
