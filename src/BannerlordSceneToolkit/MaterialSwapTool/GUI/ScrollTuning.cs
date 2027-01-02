using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;

namespace MaterialSwapTool.GUI
{
    // Mouse-wheel speed of every scrolling list in every toolkit panel (2027-01-01, "everything
    // that scrolls scrolls too quickly"). The game's list widget has a MouseScrollSpeed; each
    // list gets it multiplied once by Factor. Called from PanelScale.HandleHotkeys, which every
    // panel already calls each tick, so no panel needs a change of its own.
    //
    // Factor comes from Documents\Mount and Blade II Bannerlord\BannerlordSceneToolkit\
    // scroll_speed.txt (one number, 1 = the game's own speed); without the file it is 0.4.
    internal static class ScrollTuning
    {
        public const float DefaultFactor = 0.4f;
        private static float _factor = -1f;
        private static readonly ConditionalWeakTable<ScrollablePanel, object> Done = new ConditionalWeakTable<ScrollablePanel, object>();
        private static readonly ConditionalWeakTable<GauntletLayer, int[]> Counters = new ConditionalWeakTable<GauntletLayer, int[]>();
        private static readonly object Marker = new object();

        public static float Factor
        {
            get
            {
                if (_factor > 0f) return _factor;
                _factor = DefaultFactor;
                try
                {
                    string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "BannerlordSceneToolkit", "scroll_speed.txt");
                    if (File.Exists(path) && float.TryParse(File.ReadAllText(path).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && v >= 0.05f && v <= 5f) _factor = v;
                }
                catch { }
                return _factor;
            }
        }

        public static void Tick(GauntletLayer layer, string panelKey)
        {
            try
            {
                if (layer == null) return;
                var counter = Counters.GetValue(layer, _ => new int[1]);
                // Lists inside folded sections and fly-outs exist from the start, but look again
                // now and then for ones made later.
                if (counter[0]++ % 90 != 0) return;
                var root = layer.UIContext?.Root;
                if (root == null) return;
                var stack = new Stack<Widget>();
                stack.Push(root);
                int guard = 0;
                while (stack.Count > 0 && guard++ < 20000)
                {
                    var w = stack.Pop();
                    if (w is ScrollablePanel sp && !Done.TryGetValue(sp, out _))
                    {
                        float before = sp.MouseScrollSpeed;
                        sp.MouseScrollSpeed = before * Factor;
                        Done.Add(sp, Marker);
                        Log.Info($"[Scroll] '{panelKey}' list '{sp.Id}': wheel speed {before:0.###} -> {sp.MouseScrollSpeed:0.###}");
                    }
                    var children = w.Children;
                    if (children == null) continue;
                    for (int i = 0; i < children.Count; i++) stack.Push(children[i]);
                }
            }
            catch (Exception ex) { Log.Warn("[Scroll] could not set the wheel speed: " + ex.Message); }
        }
    }
}
