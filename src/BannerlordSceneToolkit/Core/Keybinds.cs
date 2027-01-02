using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using TaleWorlds.InputSystem;

namespace BannerlordSceneToolkit
{
    // One list of every toolkit keyboard shortcut (2026-12-31). Before this the keys were
    // hard-coded in three tick patches and the F9 Shortcuts panel listed only the ones that had
    // an on/off switch, so new shortcuts kept going missing from the UI. Now:
    //   - the tick patches ask Keybinds.Pressed("id") instead of reading keys themselves,
    //   - the F1 Help screen draws its keyboard and its shortcut table from this list,
    //   - a shortcut can be rebound there; only the changes from the defaults are saved, to
    //     Documents\Mount and Blade II Bannerlord\MaterialSwapTool\keybinds.json.
    //
    // Modifiers match EXACTLY: Ctrl+Shift+K does not fire on Ctrl+Shift+Alt+K, so two actions
    // can share a key. "Fixed" entries are listed and drawn but are read by their own code
    // (panel size keys, in-panel keys, aliases) and cannot be rebound here.
    public sealed class Keybind
    {
        public string Id, Tool, Title, Description;
        public InputKey Key; public bool Ctrl, Shift, Alt;
        public InputKey DefKey; public bool DefCtrl, DefShift, DefAlt;
        public bool Fixed;

        public string Combo => Keybinds.ComboText(Key, Ctrl, Shift, Alt);
        public string DefaultCombo => Keybinds.ComboText(DefKey, DefCtrl, DefShift, DefAlt);
        public bool IsDefault => Key == DefKey && Ctrl == DefCtrl && Shift == DefShift && Alt == DefAlt;
    }

    public sealed class NativeKey
    {
        public InputKey Key; public bool Ctrl, Shift, Alt; public string Text;
    }

    public static class Keybinds
    {
        // True while the Help screen waits for the new key of a rebind: nothing fires meanwhile.
        public static bool Capturing;

        private static List<Keybind> _all;
        private static List<NativeKey> _native;

        public static string SettingsPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Mount and Blade II Bannerlord", "MaterialSwapTool", "keybinds.json");

        public static IReadOnlyList<Keybind> All { get { Ensure(); return _all; } }
        public static IReadOnlyList<NativeKey> Native { get { Ensure(); return _native; } }

        public static Keybind Get(string id)
        {
            Ensure();
            foreach (var b in _all) if (b.Id == id) return b;
            return null;
        }

        public static bool Pressed(string id)
        {
            if (Capturing) return false;
            var b = Get(id);
            if (b == null || b.Fixed) return false;
            try
            {
                if (!Input.IsKeyPressed(b.Key)) return false;
                return CtrlDown == b.Ctrl && ShiftDown == b.Shift && AltDown == b.Alt;
            }
            catch { return false; }
        }

        public static bool CtrlDown => Input.IsKeyDown(InputKey.LeftControl) || Input.IsKeyDown(InputKey.RightControl);
        public static bool ShiftDown => Input.IsKeyDown(InputKey.LeftShift) || Input.IsKeyDown(InputKey.RightShift);
        public static bool AltDown => Input.IsKeyDown(InputKey.LeftAlt) || Input.IsKeyDown(InputKey.RightAlt);

        public static string ComboText(InputKey key, bool ctrl, bool shift, bool alt)
        {
            return (ctrl ? "Ctrl+" : "") + (shift ? "Shift+" : "") + (alt ? "Alt+" : "") + KeyLabel(key);
        }

        public static string KeyLabel(InputKey key)
        {
            string n = key.ToString();
            if (n.Length == 2 && n[0] == 'D' && char.IsDigit(n[1])) return n.Substring(1);
            switch (n)
            {
                case "NumpadPeriod": return "Numpad .";
                case "NumpadPlus": return "Numpad +";
                case "NumpadMinus": return "Numpad -";
                case "NumpadMultiply": return "Numpad *";
                case "NumpadSlash": return "Numpad /";
                case "NumpadEnter": return "Numpad Enter";
                case "BackSpace": return "Backspace";
                case "Equals": return "=";
                case "Minus": return "-";
                case "Tilde": return "`";
                case "OpenBraces": return "[";
                case "CloseBraces": return "]";
                case "BackSlash": return "\\";
                case "SemiColon": return ";";
                case "Apostrophe": return "'";
                case "Comma": return ",";
                case "Period": return ".";
                case "Slash": return "/";
            }
            if (n.StartsWith("Numpad", StringComparison.Ordinal) && n.Length == 7) return "Numpad " + n.Substring(6);
            return n;
        }

        // Who else uses this combination. toolkit = another rebindable or fixed toolkit entry,
        // native = an editor key from the official list.
        public static void FindUsers(InputKey key, bool ctrl, bool shift, bool alt, string exceptId,
            List<Keybind> toolkit, List<NativeKey> native)
        {
            Ensure();
            foreach (var b in _all)
                if (b.Id != exceptId && b.Key == key && b.Ctrl == ctrl && b.Shift == shift && b.Alt == alt) toolkit?.Add(b);
            foreach (var n in _native)
                if (n.Key == key && n.Ctrl == ctrl && n.Shift == shift && n.Alt == alt) native?.Add(n);
        }

        // Returns null when the new key was taken, otherwise why not.
        public static string Rebind(string id, InputKey key, bool ctrl, bool shift, bool alt, out string warning)
        {
            warning = null;
            var b = Get(id);
            if (b == null) return "Unknown shortcut.";
            if (b.Fixed) return "'" + b.Title + "' cannot be rebound here.";
            var tk = new List<Keybind>(); var nat = new List<NativeKey>();
            FindUsers(key, ctrl, shift, alt, id, tk, nat);
            if (tk.Count > 0)
                return ComboText(key, ctrl, shift, alt) + " is already '" + tk[0].Title + "' (" + tk[0].Tool + "). Rebind that one first.";
            if (nat.Count > 0) warning = "Note: the editor itself uses " + ComboText(key, ctrl, shift, alt) + " for: " + nat[0].Text + ". Both will fire.";
            b.Key = key; b.Ctrl = ctrl; b.Shift = shift; b.Alt = alt;
            Save();
            return null;
        }

        public static void Reset(string id)
        {
            var b = Get(id);
            if (b == null || b.Fixed) return;
            b.Key = b.DefKey; b.Ctrl = b.DefCtrl; b.Shift = b.DefShift; b.Alt = b.DefAlt;
            Save();
        }

        public static void ResetAll()
        {
            Ensure();
            foreach (var b in _all) { b.Key = b.DefKey; b.Ctrl = b.DefCtrl; b.Shift = b.DefShift; b.Alt = b.DefAlt; }
            Save();
        }

        // ------------------------------------------------------------------ storage

        private static void Save()
        {
            try
            {
                var changed = new Dictionary<string, string>();
                foreach (var b in _all) if (!b.Fixed && !b.IsDefault) changed[b.Id] = SaveText(b.Key, b.Ctrl, b.Shift, b.Alt);
                var dir = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(SettingsPath, JsonConvert.SerializeObject(changed, Formatting.Indented));
                MaterialSwapTool.Log.Info("[Keybinds] saved " + changed.Count + " changed shortcut(s).");
            }
            catch (Exception ex) { MaterialSwapTool.Log.Warn("[Keybinds] save failed: " + ex.Message); }
        }

        private static string SaveText(InputKey key, bool c, bool s, bool a) =>
            (c ? "Ctrl+" : "") + (s ? "Shift+" : "") + (a ? "Alt+" : "") + key;

        private static bool ParseSaved(string text, out InputKey key, out bool c, out bool s, out bool a)
        {
            key = default; c = s = a = false;
            if (string.IsNullOrEmpty(text)) return false;
            var parts = text.Split('+');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                if (parts[i] == "Ctrl") c = true; else if (parts[i] == "Shift") s = true; else if (parts[i] == "Alt") a = true; else return false;
            }
            return Enum.TryParse(parts[parts.Length - 1], out key);
        }

        private static void Ensure()
        {
            if (_all != null) return;
            _all = new List<Keybind>(); _native = new List<NativeKey>();
            BuildDefaults();
            BuildNative();
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var saved = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(SettingsPath));
                    if (saved != null)
                        foreach (var kv in saved)
                        {
                            var b = Get(kv.Key);
                            if (b == null || b.Fixed) continue;
                            if (ParseSaved(kv.Value, out var key, out bool c, out bool s, out bool a)) { b.Key = key; b.Ctrl = c; b.Shift = s; b.Alt = a; }
                        }
                }
            }
            catch (Exception ex) { MaterialSwapTool.Log.Warn("[Keybinds] could not read saved shortcuts, using defaults: " + ex.Message); }
        }

        private static void Add(string id, string tool, string title, string combo, string description, bool isFixed = false)
        {
            if (!ParseSaved(combo, out var key, out bool c, out bool s, out bool a))
            {
                MaterialSwapTool.Log.Warn("[Keybinds] bad default '" + combo + "' for " + id);
                return;
            }
            _all.Add(new Keybind
            {
                Id = id, Tool = tool, Title = title, Description = description, Fixed = isFixed,
                Key = key, Ctrl = c, Shift = s, Alt = a, DefKey = key, DefCtrl = c, DefShift = s, DefAlt = a,
            });
        }

        private static void BuildDefaults()
        {
            Add("help.open", "Help", "Help and keyboard", "F2", "This screen: keyboard diagram, shortcut list with rebinding, links to the docs.");

            Add("panel.pile", "Panels", "Pile Generator", "F3", "Open or close the Pile Generator (rows, ready-made presets, max height, brush).");
            Add("panel.placement", "Panels", "Placement", "F4", "Open or close the Placement panel (line align, drop, settle, pile, max height above ground).");
            Add("panel.prefabcreator", "Panels", "Prefab Creator", "F5", "Open or close the Prefab Creator.");
            Add("panel.swapper", "Panels", "Prefab Swapper", "F6", "Open or close the Prefab Swapper and Distribution panel.");
            Add("panel.analyzer", "Panels", "Scene Analyzer", "F7", "Open or close the Scene Analyzer.");
            Add("panel.material", "Panels", "Material Swap", "F8", "Open or close the Material Swap panel.");
            Add("panel.backups", "Panels", "Backups", "F9", "Open or close the Backups panel.");

            Add("placement.line", "Placement", "Set line", "Ctrl+F4", "Take the alignment line from the selection; with nothing selected, start the two-click pick.");
            Add("placement.align", "Placement", "Align", "Shift+F4", "Align the selection to the line.");
            Add("placement.alignsnap", "Placement", "Align and snap", "Ctrl+Shift+F4", "Align the selection to the line and snap it.");
            Add("placement.alignsnapresize", "Placement", "Align, snap, resize", "Shift+Home", "Align, snap and resize the selection.");
            Add("placement.drop", "Placement", "Drop", "Ctrl+End", "Drop the selection onto what is below it.");
            Add("placement.settle", "Placement", "Settle", "Shift+End", "Settle the selection.");
            Add("placement.pile", "Placement", "Pile", "Ctrl+Shift+End", "Pile the selection.");

            Add("isolate", "Selection", "Isolate", "Shift+O", "Hide everything but the selection; press again to restore. Has an on/off switch.");
            Add("selectroot", "Selection", "Select whole prefab", "Ctrl+Shift+P", "Select the top-level prefab(s) of the selected part(s). Has an on/off switch.");
            Add("repeat", "Selection", "Repeat last", "Shift+R", "Replay the last drag (move, rotate or copy) on the selection. Has an on/off switch.");
            Add("numeric", "Selection", "Numeric transform", "Ctrl+Shift+T", "Type a number to rotate or move; Enter applies, Esc cancels. Has an on/off switch.");
            Add("grow", "Selection", "Grow selection", "Ctrl+NumpadPlus", "Grow the selection by distance, with a live radius; Enter applies.", true);

            Add("frame", "Camera", "Frame selection", "NumpadPeriod", "Move the camera so the selection fills the view. Has an on/off switch.");
            Add("spawnvisual", "Camera", "Spawn visual preview", "Ctrl+Shift+K", "Figures on the sp_visual points, camera where the game's class-select camera is (point 0). Has an on/off switch.");
            Add("spawnvisual.clear", "Camera", "Remove spawn figures", "Ctrl+Shift+Alt+K", "Remove the spawn visual figures.");

            Add("barriers.square", "Selection", "Square sheared barriers", "Ctrl+Shift+J", "Fix barriers whose physics sits off from where they are drawn (tilted barriers on unevenly scaled pieces). Works on the selection, or the whole scene with nothing selected. Swaps do this by themselves.");

            Add("panel.windsway", "Panels", "Wind Sway", "Ctrl+Shift+W", "Open or close the Wind Sway panel: makes the selected piece rock back and forth with the game's own WaveFloater script, without the size bug.");

            Add("panel.weapons", "Panels", "Weapon Assembler", "Ctrl+Shift+G", "Open or close the Weapon Assembler: place any native multiplayer weapon, or build one from crafting pieces, already lined up, as a decoration.");

            Add("panel.floraspacing", "Panels", "Too-close Flora", "Ctrl+Shift+F", "Open or close Too-close Flora: removes painted trees and plants that stand closer together than a distance you set, over the whole scene, marked terrain nodes or an area you paint with a brush.");
            Add("panel.terrainpresets", "Panels", "Terrain Layer Presets", "Ctrl+Shift+L", "Open or close Terrain Layer Presets: put the whole terrain layer list of one of your finished maps (or single layers from it) into this scene.");
            Add("panel.decor", "Panels", "Decoration Sets", "Ctrl+Shift+D", "Open or close Decoration Sets: dress the selected tables, racks or floor with food, weapons, storage or camp arrangements in one go.");
            Add("panelsize.bigger", "Panel windows", "Panel bigger", "Ctrl+Equals", "Make the focused toolkit panel bigger.", true);
            Add("panelsize.smaller", "Panel windows", "Panel smaller", "Ctrl+Minus", "Make the focused toolkit panel smaller.", true);
            Add("panelsize.reset", "Panel windows", "Panel size reset", "Ctrl+D0", "Put the focused toolkit panel back to normal size.", true);
            Add("panels.recenter", "Panel windows", "Center all panels", "Ctrl+Shift+D0", "Bring every open toolkit panel to the middle of the screen. Ctrl+Alt+0 and Ctrl+Shift+Numpad 0 do the same.", true);
            Add("textfield.clear", "Panel windows", "Clear text field", "Ctrl+BackSpace", "Clear the focused text field. Shift+Backspace does the same. Has an on/off switch.", true);
        }

        private static void N(string combo, string text)
        {
            if (ParseSaved(combo, out var key, out bool c, out bool s, out bool a))
                _native.Add(new NativeKey { Key = key, Ctrl = c, Shift = s, Alt = a, Text = text });
        }

        // The editor's own keys: the official list (moddocs.bannerlord.com, Scene Editor ->
        // Editor Shortcuts, read 2026-12-31), the camera keys from the community wiki, and two
        // found by testing in this toolkit. Mouse-only combinations are left out. These live in
        // the engine and cannot be changed from here.
        private static void BuildNative()
        {
            N("F1", "Opens the modding documentation in your browser (found by testing)");
            N("W", "Camera forward"); N("S", "Camera back"); N("A", "Camera sideways"); N("D", "Camera sideways");
            N("E", "Camera up"); N("Q", "Camera down");
            N("H", "Show / hide helpers");
            N("Space", "Switch between the two related editor modes");
            N("F", "Focus on the selected entity");
            N("Z", "Rotate while placing / turn the entity (hold)");
            N("X", "Rotate while placing / tilt the entity (hold)");
            N("C", "Rotate while placing / tilt the entity (hold)");
            N("T", "Show the move triad; rotate while placing; lift or lower (hold)");
            N("R", "Show the rotate triad; reset rotation while placing");
            N("Y", "Show the scale triad");
            N("V", "Hide the triad on the selection");
            N("P", "Hold: move the entity, placing it on the terrain");
            N("N", "Hold: move the entity up and down");
            N("G", "Hold: move the entity on the flat plane");
            N("B", "Hold: scale the entity / resize the selected flora");
            N("M", "M + click: open the material under the mouse");
            N("I", "Place matching the ground rotation (found by testing; fires with modifiers held too)");
            N("D1", "Navmesh: select vertices"); N("D2", "Navmesh: select edges"); N("D3", "Navmesh: select faces");
            N("Delete", "Delete the selection");
            N("Ctrl+Z", "Undo"); N("Ctrl+Y", "Redo");
            N("Ctrl+A", "Select all (terrain nodes / navmesh parts)");
            N("Ctrl+Space", "Navmesh: fill the last 4 vertices");
            N("Ctrl+Shift+O", "Hides the selection (found by testing)");
            N("Alt+D1", "New scene"); N("Alt+D2", "Save scene"); N("Alt+D3", "Open scene");
            N("Alt+D4", "Start mission"); N("Alt+D5", "Start mission as"); N("Alt+D6", "Scene options");
            N("Alt+D7", "Terrain options"); N("Alt+D8", "Terrain elevation"); N("Alt+D9", "Terrain paint");
            N("Alt+L", "Triads in local coordinates"); N("Alt+W", "Triads in world coordinates");
            N("Alt+X", "Navmesh: Alt+X+click deletes the face and its vertices");
        }
    }
}
