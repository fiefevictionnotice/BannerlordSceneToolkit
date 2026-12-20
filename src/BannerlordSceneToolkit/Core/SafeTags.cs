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
    }
}
