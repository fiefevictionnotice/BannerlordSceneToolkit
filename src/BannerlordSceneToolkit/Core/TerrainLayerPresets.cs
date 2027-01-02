using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Newtonsoft.Json;
using TaleWorlds.Engine;
using Path = System.IO.Path;
using EntitySelector = MaterialSwapTool.Core.EntitySelector;

namespace BannerlordSceneToolkit
{
    // Terrain layer presets: whole terrain layer lists (textures, tiling, physics material,
    // blend settings, layer flora) taken from finished maps, put into the open scene.
    // The layer list lives in scene.xscene and the engine has no call to add or change a
    // layer, so the change is made on the file through SceneRoundTrip (save, edit, load again).
    // Painted weights are stored per layer slot (first layer = slot 0, ...) in terrain.bin and are
    // never touched: "replace" gives slot N the preset's Nth layer, so existing paint stays
    // where it is and shows the new layer; added layers come in unpainted.
    //
    // Shipped presets: ReferenceData\terrain_layer_presets.json. The user's own (Save current):
    // Documents\Mount and Blade II Bannerlord\BannerlordSceneToolkit\terrain_layer_presets_user.json
    public sealed class TerrainPresetLayer
    {
        [JsonProperty("name")] public string Name = "";
        [JsonProperty("diffuse")] public string Diffuse = "";
        [JsonProperty("physics")] public string Physics = "";
        [JsonProperty("scale")] public string Scale = "";
        [JsonProperty("meshBlend")] public bool MeshBlend;
        [JsonProperty("flora")] public List<string> Flora = new List<string>();
        [JsonProperty("xml")] public string Xml = "";
    }

    public sealed class TerrainPreset
    {
        [JsonProperty("id")] public string Id = "";
        [JsonProperty("group")] public string Group = "";
        [JsonProperty("naval")] public bool Naval;
        [JsonProperty("season")] public string Season = "summer";
        [JsonProperty("note")] public string Note = "";
        [JsonProperty("navalAssets")] public List<string> NavalAssets = new List<string>();
        [JsonProperty("layers")] public List<TerrainPresetLayer> Layers = new List<TerrainPresetLayer>();
        [JsonIgnore] public bool User;
    }

    public sealed class TerrainPresetFile
    {
        [JsonProperty("presets")] public List<TerrainPreset> Presets = new List<TerrainPreset>();
    }

    public static class TerrainLayerPresets
    {
        public const int MaxLayers = 16;
        public enum Mode { Replace, AddAll, AddOne }

        public static List<TerrainPreset> Presets { get; private set; } = new List<TerrainPreset>();
        public static string LoadError { get; private set; }
        private static bool _loaded;

        private static string ShippedPath => Path.Combine(SceneRoundTrip.GameRoot(), "Modules", "BannerlordSceneToolkit", "ReferenceData", "terrain_layer_presets.json");
        public static string UserPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "BannerlordSceneToolkit", "terrain_layer_presets_user.json");

        public static void EnsureLoaded(bool force = false)
        {
            if (_loaded && !force) return;
            _loaded = true; LoadError = null;
            var list = new List<TerrainPreset>();
            try
            {
                if (File.Exists(UserPath))
                {
                    var uf = JsonConvert.DeserializeObject<TerrainPresetFile>(File.ReadAllText(UserPath));
                    foreach (var p in uf?.Presets ?? new List<TerrainPreset>()) { p.User = true; if (string.IsNullOrEmpty(p.Group)) p.Group = "Saved by me"; list.Add(p); }
                }
            }
            catch (Exception ex) { LoadError = "your saved presets: " + ex.Message; }
            try
            {
                var f = JsonConvert.DeserializeObject<TerrainPresetFile>(File.ReadAllText(ShippedPath));
                list.AddRange(f?.Presets ?? new List<TerrainPreset>());
            }
            catch (Exception ex) { LoadError = ex.Message; }
            Presets = list.Where(p => p != null && !string.IsNullOrEmpty(p.Id) && p.Layers != null && p.Layers.Count > 0).ToList();
        }

        public static bool NavalLoaded()
        {
            try { return Directory.Exists(Path.Combine(SceneRoundTrip.GameRoot(), "Modules", "NavalDLC")); } catch { return false; }
        }

        // ---- the scene file
        private static readonly Regex LayersBlock = new Regex(@"(?<open><layers\b[^>]*>)(?<body>.*?)(?<close>[ \t]*</layers>)", RegexOptions.Singleline);
        private static readonly Regex LayerBlock = new Regex(@"[ \t]*<layer\b[^>]*>.*?</layer>[ \t]*\r?\n?", RegexOptions.Singleline);
        private static readonly Regex LayerName = new Regex(@"<layer\b[^>]*\bname=""(?<n>[^""]*)""");

        private static bool Split(string text, out Match block, out List<string> layers)
        {
            layers = new List<string>();
            int t = text.IndexOf("<terrain", StringComparison.Ordinal);
            block = t < 0 ? Match.Empty : LayersBlock.Match(text, t);
            if (!block.Success) return false;
            foreach (Match m in LayerBlock.Matches(block.Groups["body"].Value)) layers.Add(m.Value);
            return true;
        }

        public static string NameOf(string layerXml)
        {
            var m = LayerName.Match(layerXml ?? "");
            return m.Success ? m.Groups["n"].Value : "";
        }

        // The open scene's layers as last saved: name + diffuse texture of the summer block.
        public static List<string> SceneLayers(out string error)
        {
            error = null;
            var res = new List<string>();
            if (!EntitySelector.HasOpenScene) { error = "No scene is open."; return res; }
            string dir = SceneRoundTrip.SceneDir(EntitySelector.CurrentScene);
            if (dir == null) { error = "This scene has not been saved yet."; return res; }
            try
            {
                string text = File.ReadAllText(Path.Combine(dir, "scene.xscene"));
                if (!Split(text, out _, out var layers)) { error = "This scene has no terrain layer list."; return res; }
                foreach (var l in layers) res.Add(NameOf(l));
            }
            catch (Exception ex) { error = ex.Message; }
            return res;
        }

        public static string SceneSeason()
        {
            try
            {
                string dir = SceneRoundTrip.SceneDir(EntitySelector.CurrentScene);
                var m = Regex.Match(File.ReadAllText(Path.Combine(dir, "atmosphere.xml")), @"<value name=""season"" value=""([^""]*)""");
                if (m.Success) return m.Groups[1].Value;
            }
            catch { }
            return "summer";
        }

        // ---- building layer text
        private static readonly string[] Seasons = { "summer", "fall", "winter", "spring" };

        // The layer as the source map showed it (its season laid over its summer block), written
        // into all four seasons so it looks the same whatever season the target scene is.
        public static string Flatten(string layerXml, string sourceSeason, string newName)
        {
            var el = XElement.Parse(layerXml);
            var summer = el.Element("summer");
            var active = el.Element(sourceSeason) ?? summer;
            if (summer == null) summer = active;
            if (summer == null) return Rename(layerXml, newName);

            var attrs = new List<KeyValuePair<string, string>>();
            foreach (var a in summer.Attributes()) attrs.Add(new KeyValuePair<string, string>(a.Name.LocalName, a.Value));
            foreach (var a in active.Attributes())
            {
                int at = attrs.FindIndex(k => k.Key == a.Name.LocalName);
                var kv = new KeyValuePair<string, string>(a.Name.LocalName, a.Value);
                if (at >= 0) attrs[at] = kv; else attrs.Add(kv);
            }
            string name = newName ?? (string)el.Attribute("name") ?? "";
            int ni = attrs.FindIndex(k => k.Key == "name");
            if (ni >= 0) attrs[ni] = new KeyValuePair<string, string>("name", name);

            var tex = new List<KeyValuePair<string, string>>();
            foreach (var src in new[] { summer, active })
                foreach (var t in src.Element("textures")?.Elements("texture") ?? Enumerable.Empty<XElement>())
                {
                    string type = (string)t.Attribute("type") ?? "";
                    var kv = new KeyValuePair<string, string>(type, (string)t.Attribute("name") ?? "");
                    int at = tex.FindIndex(k => k.Key == type);
                    if (at >= 0) tex[at] = kv; else tex.Add(kv);
                }
            var flags = new List<KeyValuePair<string, string>>();
            foreach (var src in new[] { summer, active })
                foreach (var t in src.Element("layer_flags")?.Elements("flag") ?? Enumerable.Empty<XElement>())
                {
                    string fn = (string)t.Attribute("name") ?? "";
                    var kv = new KeyValuePair<string, string>(fn, (string)t.Attribute("value") ?? "");
                    int at = flags.FindIndex(k => k.Key == fn);
                    if (at >= 0) flags[at] = kv; else flags.Add(kv);
                }
            var meshSrc = active.Element("meshes");
            if (meshSrc == null || !meshSrc.Elements().Any()) meshSrc = summer.Element("meshes");

            var sb = new StringBuilder();
            sb.Append("\t\t\t<layer name=\"").Append(Esc(name)).Append("\">\n");
            foreach (var season in Seasons)
            {
                sb.Append("\t\t\t\t<").Append(season);
                foreach (var a in attrs) sb.Append(' ').Append(a.Key).Append("=\"").Append(Esc(a.Value)).Append('"');
                sb.Append(">\n");
                if (tex.Count > 0)
                {
                    sb.Append("\t\t\t\t\t<textures>\n");
                    foreach (var t in tex) sb.Append("\t\t\t\t\t\t<texture type=\"").Append(Esc(t.Key)).Append("\" name=\"").Append(Esc(t.Value)).Append("\"/>\n");
                    sb.Append("\t\t\t\t\t</textures>\n");
                }
                if (flags.Count > 0)
                {
                    sb.Append("\t\t\t\t\t<layer_flags>\n");
                    foreach (var t in flags) sb.Append("\t\t\t\t\t\t<flag name=\"").Append(Esc(t.Key)).Append("\" value=\"").Append(Esc(t.Value)).Append("\"/>\n");
                    sb.Append("\t\t\t\t\t</layer_flags>\n");
                }
                if (meshSrc != null && meshSrc.Elements().Any())
                {
                    sb.Append("\t\t\t\t\t<meshes>\n");
                    foreach (var m in meshSrc.Elements())
                    {
                        sb.Append("\t\t\t\t\t\t<").Append(m.Name.LocalName);
                        foreach (var a in m.Attributes()) sb.Append(' ').Append(a.Name.LocalName).Append("=\"").Append(Esc(a.Value)).Append('"');
                        sb.Append("/>\n");
                    }
                    sb.Append("\t\t\t\t\t</meshes>\n");
                }
                else sb.Append("\t\t\t\t\t<meshes/>\n");
                sb.Append("\t\t\t\t</").Append(season).Append(">\n");
            }
            sb.Append("\t\t\t</layer>\n");
            return sb.ToString();
        }

        private static string Esc(string s) => (s ?? "").Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");

        // Same layer text with another name (the layer tag and each season's name attribute).
        public static string Rename(string layerXml, string newName)
        {
            string xml = layerXml.Replace("\r\n", "\n").TrimEnd('\n', ' ', '\t') + "\n";
            if (!xml.StartsWith("\t")) xml = "\t\t\t" + xml.TrimStart();
            if (newName == null) return xml;
            string old = NameOf(xml);
            if (old == newName) return xml;
            string q = "name=\"" + Esc(newName) + "\"";
            xml = Regex.Replace(xml, @"(<layer\b[^>]*?)\bname=""[^""]*""", m => m.Groups[1].Value + q);
            xml = Regex.Replace(xml, @"(<(?:summer|fall|winter|spring)\b[^>]*?)\bname=""[^""]*""", m => m.Groups[1].Value + q);
            return xml;
        }

        private static string Unique(string name, HashSet<string> taken)
        {
            if (string.IsNullOrEmpty(name)) name = "layer";
            string n = name; int i = 2;
            while (taken.Contains(n)) n = name + "_" + i++;
            taken.Add(n);
            return n;
        }

        // What Apply would do, in words. Needs the scene's saved layer names.
        public static string Describe(TerrainPreset p, Mode mode, int layerIndex, List<string> sceneLayers)
        {
            int have = sceneLayers?.Count ?? 0;
            switch (mode)
            {
                case Mode.Replace:
                {
                    int rep = Math.Min(have, p.Layers.Count), add = Math.Max(0, p.Layers.Count - have), keep = Math.Max(0, have - p.Layers.Count);
                    string s = $"Replace: the scene's first {rep} layer(s) become the preset's first {rep}, in order, and keep their paint.";
                    if (add > 0) s += $" {add} more preset layer(s) are added unpainted.";
                    if (keep > 0) s += $" The scene's last {keep} layer(s) stay as they are.";
                    return s;
                }
                case Mode.AddAll:
                    return have + p.Layers.Count > MaxLayers
                        ? $"Add all: not possible, {have} + {p.Layers.Count} is more than the {MaxLayers} layers a terrain can have. Add single layers instead."
                        : $"Add all: the preset's {p.Layers.Count} layers are added after the scene's {have}, unpainted. Nothing existing changes.";
                default:
                    if (layerIndex < 0 || layerIndex >= p.Layers.Count) return "Add one: pick a layer in the list on the right first.";
                    return have + 1 > MaxLayers
                        ? $"Add one: not possible, the scene already has {MaxLayers} layers."
                        : $"Add one: '{p.Layers[layerIndex].Name}' is added after the scene's {have} layer(s), unpainted. Nothing existing changes.";
            }
        }

        // Returns the new scene file text. Throws with a plain message when it cannot be done.
        public static string Edit(string text, TerrainPreset p, Mode mode, int layerIndex, bool sameEverySeason, out string summary)
        {
            if (!Split(text, out Match block, out List<string> scene)) throw new InvalidOperationException("the scene file has no terrain layer list.");
            Func<TerrainPresetLayer, string, string> make = (l, name) => sameEverySeason ? Flatten(l.Xml, p.Season, name) : Rename(l.Xml, name);
            var result = new List<string>();
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (mode == Mode.Replace)
            {
                foreach (var l in p.Layers) result.Add(make(l, Unique(l.Name, taken)));
                for (int i = p.Layers.Count; i < scene.Count; i++)
                {
                    string old = NameOf(scene[i]); string n = Unique(old, taken);
                    result.Add(n == old ? scene[i] : Rename(scene[i], n));
                }
                int rep = Math.Min(scene.Count, p.Layers.Count);
                summary = $"Terrain layers: '{p.Id}' put in. {rep} layer(s) replaced in place" + (p.Layers.Count > scene.Count ? $", {p.Layers.Count - scene.Count} added unpainted" : "") + (scene.Count > p.Layers.Count ? $", the last {scene.Count - p.Layers.Count} kept" : "") + ".";
            }
            else
            {
                foreach (var l in scene) { taken.Add(NameOf(l)); result.Add(l); }
                var add = mode == Mode.AddAll ? p.Layers : new List<TerrainPresetLayer> { p.Layers[layerIndex] };
                foreach (var l in add) result.Add(make(l, Unique(l.Name, taken)));
                summary = $"Terrain layers: added {add.Count} layer(s) from '{p.Id}' (unpainted, at the end of the list).";
            }
            if (result.Count > MaxLayers) throw new InvalidOperationException($"that would make {result.Count} layers; a terrain can have {MaxLayers}.");
            bool crlf = text.Contains("\r\n");
            var sb = new StringBuilder();
            sb.Append('\n');
            foreach (var l in result)
            {
                string x = l.Replace("\r\n", "\n");
                if (!x.EndsWith("\n")) x += "\n";
                sb.Append(x);
            }
            string body = sb.ToString();
            if (crlf) body = body.Replace("\n", "\r\n");
            string replaced = block.Groups["open"].Value + body + block.Groups["close"].Value;
            string outText = text.Substring(0, block.Index) + replaced + text.Substring(block.Index + block.Length);
            // The result must still be well-formed where it was touched.
            XElement.Parse("<x>" + replaced + "</x>");
            return outText;
        }

        public static bool Apply(TerrainPreset p, Mode mode, int layerIndex, bool sameEverySeason, out string message)
        {
            if (p == null) { message = "Pick a preset first."; return false; }
            if (mode == Mode.AddOne && (layerIndex < 0 || layerIndex >= p.Layers.Count)) { message = "Pick the layer to add in the list on the right."; return false; }
            // Refuse what cannot fit before the scene is saved and loaded again for nothing.
            try
            {
                int have = SceneLayers(out _)?.Count ?? 0;
                int total = mode == Mode.AddAll ? have + p.Layers.Count : mode == Mode.AddOne ? have + 1 : Math.Max(have, p.Layers.Count);
                if (have > 0 && total > MaxLayers) { message = $"Not possible: that would make {total} layers and a terrain can have {MaxLayers}. Add single layers instead."; return false; }
            }
            catch { }
            var utf8 = new UTF8Encoding(false);
            bool ok = SceneRoundTrip.Start("Terrain layers", new[] { "scene.xscene" }, dir =>
            {
                string path = Path.Combine(dir, "scene.xscene");
                byte[] raw = File.ReadAllBytes(path);
                bool bom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
                string text = utf8.GetString(raw, bom ? 3 : 0, raw.Length - (bom ? 3 : 0));
                string outText = Edit(text, p, mode, layerIndex, sameEverySeason, out string summary);
                File.WriteAllText(path, outText, new UTF8Encoding(bom));
                return summary;
            }, out message);
            if (ok) message = "Working: the scene is saved, changed on disk and loaded again. This takes a moment.";
            return ok;
        }

        // Saves the open scene's layer list (as last saved) as one of the user's own presets.
        public static string SaveCurrent(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return "Type a name for the preset first.";
            if (!EntitySelector.HasOpenScene) return "No scene is open.";
            string dir = SceneRoundTrip.SceneDir(EntitySelector.CurrentScene);
            if (dir == null) return "Save the scene once first.";
            try
            {
                string text = File.ReadAllText(Path.Combine(dir, "scene.xscene"));
                if (!Split(text, out _, out var layers) || layers.Count == 0) return "This scene has no terrain layers.";
                string season = SceneSeason();
                var p = new TerrainPreset { Id = name, Group = "Saved by me", Season = season, Note = "Saved from " + EntitySelector.CurrentScene.GetName() + " on " + DateTime.Now.ToString("yyyy-MM-dd"), User = true };
                foreach (var l in layers)
                {
                    var pl = new TerrainPresetLayer { Name = NameOf(l), Xml = l.Replace("\r\n", "\n").TrimEnd('\n') };
                    try
                    {
                        var el = XElement.Parse(l);
                        var su = el.Element("summer"); var ac = el.Element(season) ?? su;
                        Func<string, string> tex = type => (string)(ac?.Element("textures")?.Elements("texture").FirstOrDefault(t => (string)t.Attribute("type") == type)?.Attribute("name"))
                                                           ?? (string)(su?.Element("textures")?.Elements("texture").FirstOrDefault(t => (string)t.Attribute("type") == type)?.Attribute("name")) ?? "";
                        Func<string, string> at = key => (string)ac?.Attribute(key) ?? (string)su?.Attribute(key) ?? "";
                        pl.Diffuse = tex("diffusemap"); pl.Physics = at("physics_material"); pl.Scale = at("scale"); pl.MeshBlend = at("is_mesh_blend_layer") == "true";
                        var ms = ac?.Element("meshes"); if (ms == null || !ms.Elements().Any()) ms = su?.Element("meshes");
                        pl.Flora = ms?.Elements().Select(m => (string)m.Attribute("name")).Where(s => !string.IsNullOrEmpty(s)).ToList() ?? new List<string>();
                    }
                    catch { }
                    p.Layers.Add(pl);
                }
                var file = new TerrainPresetFile();
                if (File.Exists(UserPath))
                    try { file = JsonConvert.DeserializeObject<TerrainPresetFile>(File.ReadAllText(UserPath)) ?? new TerrainPresetFile(); } catch { }
                file.Presets.RemoveAll(x => string.Equals(x.Id, name, StringComparison.OrdinalIgnoreCase));
                file.Presets.Insert(0, p);
                Directory.CreateDirectory(Path.GetDirectoryName(UserPath));
                File.WriteAllText(UserPath, JsonConvert.SerializeObject(file, Formatting.Indented));
                EnsureLoaded(true);
                return $"Saved '{name}': {p.Layers.Count} layers from the scene as last saved.";
            }
            catch (Exception ex) { return "Could not save the preset: " + ex.Message; }
        }
    }
}
