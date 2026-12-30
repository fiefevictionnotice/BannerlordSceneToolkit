using System;
using TaleWorlds.InputSystem;

namespace BannerlordSceneToolkit
{
    // Esc is "close this panel" for every toolkit panel. When a tool uses Esc for something
    // of its own (cancelling Pick 2 Points), it calls Swallow so that the same key press does
    // not also close the panels: each panel's Esc check asks Active first.
    public static class EscGuard
    {
        private static DateTime _until = DateTime.MinValue;
        private static bool _armed;

        public static void Swallow() { _armed = true; _until = DateTime.UtcNow.AddMilliseconds(400); }

        public static bool Active
        {
            get
            {
                if (!_armed) return false;
                // Panels close on key RELEASE: stay active while the key is held and a moment after.
                try { if (Input.IsKeyDown(InputKey.Escape)) _until = DateTime.UtcNow.AddMilliseconds(300); } catch { }
                if (DateTime.UtcNow < _until) return true;
                _armed = false;
                return false;
            }
        }
    }
}
