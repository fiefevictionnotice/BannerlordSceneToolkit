using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using Path = System.IO.Path;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace BannerlordSceneToolkit
{
    // Weapon Assembler (2026-12-31): builds a crafted weapon out of its pieces (blade, guard,
    // handle, pommel) as a scene entity, for decoration, so the pieces do not have to be lined up
    // by hand.
    //
    // The piece data is read straight from the game's own XML (Native\ModuleData), because the
    // editor does not load items or crafting pieces:
    //   crafting_pieces.xml + mp_crafting_pieces.xml   every piece: mesh, lengths, offsets
    //   crafting_templates.xml                         the piece order of each weapon type
    //   mpitems.xml                                    the native multiplayer weapons (presets)
    //
    // The offsets are a port of TaleWorlds.Core.WeaponDesign.CalculatePivotDistances and the scale
    // rule is the one in CraftedDataView.BuildWeaponMesh (decompiled from 1.5.8): every piece sits
    // on the weapon's local Z axis, the handle at 0, guard and blade above it, the pommel below.
    //
    // The result is one empty parent ("weapon_<id>") with one child per piece. Each child carries
    // the piece's mesh, so the weapon is saved inside the scene file and needs no prefab.
    public sealed class WeaponPiece
    {
        public string Id, Name, Type, Mesh;
        public float Next, Prev, Offset, PrevOffset, NextOffset;
        public bool FullScale, Multiplayer;
    }

    public sealed class WeaponTemplate
    {
        public string Id;
        public readonly List<KeyValuePair<string, int>> Build = new List<KeyValuePair<string, int>>();
        public readonly HashSet<string> Usable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool Has(string type) => Build.Any(b => string.Equals(b.Key, type, StringComparison.OrdinalIgnoreCase));
    }

    public sealed class WeaponSlot
    {
        public string PieceId;
        public int Scale = 100;
    }

    public sealed class WeaponPreset
    {
        public string Id, Name, Template, Kind, Mesh, Type;      // Mesh is set for one-mesh weapons (shields, bows ...)
        public readonly Dictionary<string, WeaponSlot> Slots = new Dictionary<string, WeaponSlot>(StringComparer.OrdinalIgnoreCase);
    }

    public static class WeaponAssembler
    {
        public static readonly string[] SlotTypes = { "Blade", "Guard", "Handle", "Pommel" };
        public static readonly string[] Orientations = { "Upright", "Tip down", "Lying flat" };

        public static readonly Dictionary<string, WeaponPiece> Pieces = new Dictionary<string, WeaponPiece>(StringComparer.OrdinalIgnoreCase);
        public static readonly Dictionary<string, WeaponTemplate> Templates = new Dictionary<string, WeaponTemplate>(StringComparer.OrdinalIgnoreCase);
        public static readonly List<string> TemplateOrder = new List<string>();
        public static readonly List<WeaponPreset> Presets = new List<WeaponPreset>();
        public static string LoadError;
        private static bool _loaded;

        private static readonly Random Rng = new Random();

        // ---------- data ----------

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                string dir = Path.Combine(BasePath.Name, "Modules", "Native", "ModuleData");
                LoadPieces(Path.Combine(dir, "crafting_pieces.xml"), false);
                LoadPieces(Path.Combine(dir, "mp_crafting_pieces.xml"), true);
                LoadTemplates(Path.Combine(dir, "crafting_templates.xml"));
                LoadPresets(Path.Combine(dir, "mpitems.xml"));
                MaterialSwapTool.Log.Info($"[Weapons] loaded {Pieces.Count} pieces, {Templates.Count} templates, {Presets.Count} multiplayer presets.");
            }
            catch (Exception ex)
            {
                LoadError = ex.Message;
                MaterialSwapTool.Log.Warn("[Weapons] loading the crafting data failed: " + ex);
            }
        }

        private static XmlDocument Open(string path)
        {
            var doc = new XmlDocument();
            var settings = new XmlReaderSettings { IgnoreComments = true, DtdProcessing = DtdProcessing.Ignore };
            using (var reader = XmlReader.Create(path, settings)) doc.Load(reader);
            return doc;
        }

        private static string Attr(XmlNode n, string name) => n?.Attributes?[name]?.Value;

        private static float Num(string s, float fallback = 0f)
            => s != null && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

        // "{=GghHAbIT}Hatchet" -> "Hatchet"
        public static string CleanName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.StartsWith("{=", StringComparison.Ordinal))
            {
                int end = s.IndexOf('}');
                if (end >= 0) s = s.Substring(end + 1);
            }
            return s.Trim();
        }

        private static void LoadPieces(string path, bool multiplayer)
        {
            foreach (XmlNode n in Open(path).SelectNodes("//CraftingPiece"))
            {
                string id = Attr(n, "id"), mesh = Attr(n, "mesh"), type = Attr(n, "piece_type");
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(mesh) || string.IsNullOrEmpty(type)) continue;
                var p = new WeaponPiece { Id = id, Mesh = mesh, Name = CleanName(Attr(n, "name")), Multiplayer = multiplayer };
                p.Type = SlotTypes.FirstOrDefault(t => string.Equals(t, type, StringComparison.OrdinalIgnoreCase)) ?? type;

                // Same rule as CraftingPiece.Deserialize: "length" wins and is split in half.
                string length = Attr(n, "length");
                if (length != null) { p.Next = p.Prev = 0.01f * Num(length) / 2f; }
                else
                {
                    p.Next = 0.01f * Num(Attr(n, "distance_to_next_piece"));
                    p.Prev = 0.01f * Num(Attr(n, "distance_to_previous_piece"));
                }
                string full = Attr(n, "full_scale");
                p.FullScale = full != null ? full == "true" : (p.Type == "Guard" || p.Type == "Pommel");

                foreach (XmlNode c in n.ChildNodes)
                {
                    if (c.Name != "BuildData") continue;
                    p.Offset = 0.01f * Num(Attr(c, "piece_offset"));
                    p.PrevOffset = 0.01f * Num(Attr(c, "previous_piece_offset"));
                    p.NextOffset = 0.01f * Num(Attr(c, "next_piece_offset"));
                }
                Pieces[id] = p;
            }
        }

        private static void LoadTemplates(string path)
        {
            foreach (XmlNode n in Open(path).SelectNodes("//CraftingTemplate"))
            {
                string id = Attr(n, "id");
                if (string.IsNullOrEmpty(id)) continue;
                var t = new WeaponTemplate { Id = id };
                foreach (XmlNode d in n.SelectNodes("PieceDatas/PieceData"))
                {
                    string type = Attr(d, "piece_type");
                    int.TryParse(Attr(d, "build_order"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int order);
                    t.Build.Add(new KeyValuePair<string, int>(SlotTypes.FirstOrDefault(s => string.Equals(s, type, StringComparison.OrdinalIgnoreCase)) ?? type, order));
                }
                // The game walks the handle (0) first, then upward, then downward.
                var sorted = t.Build.OrderBy(b => b.Value == 0 ? 0 : (b.Value > 0 ? 1 : 2)).ThenBy(b => Math.Abs(b.Value)).ToList();
                t.Build.Clear(); t.Build.AddRange(sorted);
                foreach (XmlNode u in n.SelectNodes("UsablePieces/UsablePiece"))
                {
                    string pid = Attr(u, "piece_id");
                    if (!string.IsNullOrEmpty(pid)) t.Usable.Add(pid);
                }
                Templates[id] = t;
                TemplateOrder.Add(id);
            }
        }

        private static readonly HashSet<string> NotWeapons = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "BodyArmor", "HeadArmor", "LegArmor", "HandArmor", "Cape", "Horse", "HorseHarness" };

        public static string KindOf(string templateOrType)
        {
            switch ((templateOrType ?? "").ToLowerInvariant())
            {
                case "onehandedsword": case "twohandedsword": case "dagger": return "Sword";
                case "onehandedaxe": case "twohandedaxe": return "Axe";
                case "mace": case "twohandedmace": return "Mace";
                case "twohandedpolearm": case "pike": case "polearm": return "Polearm";
                case "javelin": case "throwingaxe": case "throwingknife": case "thrown": return "Thrown";
                case "shield": return "Shield";
                case "bow": case "crossbow": case "arrows": case "bolts": return "Ranged";
                default: return "Other";
            }
        }

        private static void LoadPresets(string path)
        {
            var doc = Open(path);
            foreach (XmlNode n in doc.SelectNodes("//CraftedItem"))
            {
                string id = Attr(n, "id"), template = Attr(n, "crafting_template");
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(template) || !Templates.ContainsKey(template)) continue;
                var p = new WeaponPreset { Id = id, Name = CleanName(Attr(n, "name")), Template = template, Kind = KindOf(template) };
                foreach (XmlNode pc in n.SelectNodes("Pieces/Piece"))
                {
                    string pid = Attr(pc, "id"), type = Attr(pc, "Type");
                    if (string.IsNullOrEmpty(pid) || !Pieces.TryGetValue(pid, out WeaponPiece piece)) continue;
                    int scale = 100;
                    string sf = Attr(pc, "scale_factor");
                    if (sf != null) int.TryParse(sf, NumberStyles.Integer, CultureInfo.InvariantCulture, out scale);
                    p.Slots[type ?? piece.Type] = new WeaponSlot { PieceId = pid, Scale = scale <= 0 ? 100 : scale };
                }
                if (p.Slots.Count > 0) Presets.Add(p);
            }
            foreach (XmlNode n in doc.SelectNodes("//Item"))
            {
                string id = Attr(n, "id"), mesh = Attr(n, "mesh"), type = Attr(n, "Type");
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(mesh) || string.IsNullOrEmpty(type) || NotWeapons.Contains(type)) continue;
                Presets.Add(new WeaponPreset { Id = id, Name = CleanName(Attr(n, "name")), Kind = KindOf(type), Mesh = mesh, Type = type });
            }
            Presets.Sort((a, b) => string.Compare(a.Name + a.Id, b.Name + b.Id, StringComparison.OrdinalIgnoreCase));
        }

        // ---------- the game's offset math ----------

        public sealed class Placed
        {
            public WeaponPiece Piece;
            public float Pivot, Scale;
        }

        // Port of WeaponDesign.CalculatePivotDistances. top / bottom = how far the weapon reaches
        // above and below its origin (the handle's own origin).
        public static List<Placed> Layout(WeaponTemplate template, Dictionary<string, WeaponSlot> slots, out float top, out float bottom)
        {
            var result = new List<Placed>();
            float down = 0f, up = 0f;
            foreach (var step in template.Build)
            {
                if (!slots.TryGetValue(step.Key, out WeaponSlot slot) || slot == null || string.IsNullOrEmpty(slot.PieceId)) continue;
                if (!Pieces.TryGetValue(slot.PieceId, out WeaponPiece p)) continue;
                float s = slot.Scale * 0.01f;
                float next = p.Next * s, prev = p.Prev * s, off = p.Offset * s, prevOff = p.PrevOffset * s, nextOff = p.NextOffset * s;
                int sign = Math.Sign(step.Value);
                if (sign == 0) { up += off; down -= off; }
                else if (sign < 0) { down += next; down += off; down -= nextOff; }
                else { up += prev; up += off; up -= prevOff; }

                float pivot = sign * (sign < 0 ? down : up) + (sign == 0 ? off : 0f);
                result.Add(new Placed { Piece = p, Pivot = pivot, Scale = s });

                if (sign == 0) { down += prev - prevOff; up += next - nextOff; }
                if (sign < 0) down += prev - prevOff;
                if (sign > 0) up += next - nextOff;
            }
            top = up; bottom = down;
            return result;
        }

        // ---------- building in the scene ----------

        // orientation: 0 upright (blade up, lowest point on the ground), 1 tip down (stuck in the
        // ground), 2 lying flat.
        public static string Place(WeaponPreset build, int orientation, out GameEntity root)
        {
            root = null;
            EnsureLoaded();
            Scene scene = LiveScene.Current;
            if (scene == null) return "No scene is open.";
            if (build == null) return "Nothing to place.";

            var parts = new List<Placed>();
            float top = 0f, bottom = 0f;
            if (!string.IsNullOrEmpty(build.Mesh))
                parts.Add(new Placed { Piece = new WeaponPiece { Id = build.Id, Mesh = build.Mesh }, Pivot = 0f, Scale = 1f });
            else
            {
                if (build.Template == null || !Templates.TryGetValue(build.Template, out WeaponTemplate template)) return "Pick a weapon type first.";
                parts = Layout(template, build.Slots, out top, out bottom);
            }
            if (parts.Count == 0) return "The weapon has no pieces yet.";

            Vec3 ground = AimPoint(scene);
            Mat3 rot = Mat3.Identity;
            Vec3 origin = ground;
            if (orientation == 1) { rot.RotateAboutSide((float)Math.PI); origin.z += Math.Max(0f, top - 0.2f); }
            else if (orientation == 2) { rot.RotateAboutSide((float)(Math.PI / 2.0)); origin.z += 0.03f; }
            else origin.z += bottom;
            var rootFrame = new MatrixFrame(rot, origin);

            try
            {
                root = GameEntity.CreateEmpty(scene, true, false, true);
                if (root == null) return "The editor could not create an entity.";
                root.Name = "weapon_" + (string.IsNullOrEmpty(build.Id) ? "custom" : build.Id);
                root.SetGlobalFrame(in rootFrame, true);

                int made = 0;
                var missing = new List<string>();
                foreach (var part in parts)
                {
                    MetaMesh mesh = null;
                    try { mesh = MetaMesh.GetCopy(part.Piece.Mesh, false, true); } catch { }
                    if ((object)mesh == null || !mesh.IsValid) { missing.Add(part.Piece.Mesh); continue; }

                    GameEntity child = GameEntity.CreateEmpty(scene, true, false, true);
                    if (child == null) { missing.Add(part.Piece.Mesh); continue; }
                    child.Name = part.Piece.Mesh;
                    child.AddMultiMesh(mesh, true);

                    Mat3 local = Mat3.Identity;
                    if (Math.Abs(part.Scale - 1f) > 0.0001f)
                        local.ApplyScaleLocal(part.Piece.FullScale ? new Vec3(part.Scale, part.Scale, part.Scale) : new Vec3(1f, 1f, part.Scale));
                    var localFrame = new MatrixFrame(local, new Vec3(0f, 0f, part.Pivot));
                    MatrixFrame global = rootFrame.TransformToParent(in localFrame);

                    root.AddChild(child, true);
                    child.SetGlobalFrame(in global, true);
                    made++;
                }
                if (made == 0)
                {
                    try { root.Remove(0); } catch { }
                    root = null;
                    return "None of the meshes could be loaded: " + string.Join(", ", missing);
                }

                try { EditorFrameSync.Sync(root); } catch { }
                try { MBEditor.UpdateSceneTree(true); } catch { }
                try { Utilities.SelectEntities(new List<GameEntity> { root }); } catch { }

                string label = string.IsNullOrEmpty(build.Name) ? root.Name : build.Name;
                string msg = $"Placed {label} ({made} piece{(made == 1 ? "" : "s")}, {top + bottom:0.00} m long) as '{root.Name}'. It is selected; save the scene to keep it.";
                if (missing.Count > 0) msg += " Missing meshes: " + string.Join(", ", missing) + ".";
                MaterialSwapTool.Log.Info("[Weapons] " + msg);
                return msg;
            }
            catch (Exception ex)
            {
                MaterialSwapTool.Log.Warn("[Weapons] placing failed: " + ex);
                return "Placing failed: " + ex.Message;
            }
        }

        // Where the camera is looking: the first thing with collision (or terrain) within 80 m,
        // otherwise 4 m in front of the camera.
        private static Vec3 AimPoint(Scene scene)
        {
            MatrixFrame cam = scene.LastFinalRenderCameraFrame;
            Vec3 look = -cam.rotation.u;
            float l = look.Length;
            if (l < 1e-5f || float.IsNaN(l)) return cam.origin;
            look *= 1f / l;
            try
            {
                Vec3 begin = cam.origin + look * 0.5f, end = cam.origin + look * 80f;
                if (scene.RayCastForClosestEntityOrTerrain(begin, end, out float _, out Vec3 hit, out WeakGameEntity _, 0.02f)
                    && !float.IsNaN(hit.x) && (hit - cam.origin).Length > 0.6f)
                    return hit;
            }
            catch { }
            return cam.origin + look * 4f;
        }

        // Builds a weapon at a given frame without selecting it (used by the decoration sets).
        // The root's local +Z is the weapon's length; top / bottom say how far it reaches from
        // the root origin along +Z and -Z. Returns null when nothing could be built.
        public static GameEntity BuildAt(Scene scene, WeaponPreset build, MatrixFrame rootFrame, out float top, out float bottom)
        {
            top = 0f; bottom = 0f;
            EnsureLoaded();
            if (scene == null || build == null) return null;
            var parts = new List<Placed>();
            if (!string.IsNullOrEmpty(build.Mesh))
                parts.Add(new Placed { Piece = new WeaponPiece { Id = build.Id, Mesh = build.Mesh }, Pivot = 0f, Scale = 1f });
            else
            {
                if (build.Template == null || !Templates.TryGetValue(build.Template, out WeaponTemplate template)) return null;
                parts = Layout(template, build.Slots, out top, out bottom);
            }
            if (parts.Count == 0) return null;
            GameEntity root = null;
            try
            {
                root = GameEntity.CreateEmpty(scene, true, false, true);
                if (root == null) return null;
                root.Name = "weapon_" + (string.IsNullOrEmpty(build.Id) ? "custom" : build.Id);
                root.SetGlobalFrame(in rootFrame, true);
                int made = 0;
                foreach (var part in parts)
                {
                    MetaMesh mesh = null;
                    try { mesh = MetaMesh.GetCopy(part.Piece.Mesh, false, true); } catch { }
                    if ((object)mesh == null || !mesh.IsValid) continue;
                    GameEntity child = GameEntity.CreateEmpty(scene, true, false, true);
                    if (child == null) continue;
                    child.Name = part.Piece.Mesh;
                    child.AddMultiMesh(mesh, true);
                    Mat3 local = Mat3.Identity;
                    if (Math.Abs(part.Scale - 1f) > 0.0001f)
                        local.ApplyScaleLocal(part.Piece.FullScale ? new Vec3(part.Scale, part.Scale, part.Scale) : new Vec3(1f, 1f, part.Scale));
                    var localFrame = new MatrixFrame(local, new Vec3(0f, 0f, part.Pivot));
                    MatrixFrame global = rootFrame.TransformToParent(in localFrame);
                    root.AddChild(child, true);
                    child.SetGlobalFrame(in global, true);
                    made++;
                }
                if (made == 0) { try { root.Remove(0); } catch { } return null; }
                return root;
            }
            catch (Exception ex)
            {
                MaterialSwapTool.Log.Warn("[Weapons] BuildAt failed: " + ex.Message);
                try { root?.Remove(0); } catch { }
                return null;
            }
        }

        public static WeaponPreset RandomPreset(string kind, Random rng)
        {
            EnsureLoaded();
            if (kind != null && kind.StartsWith("id=", StringComparison.OrdinalIgnoreCase))
                return Presets.FirstOrDefault(p => p.Id.Equals(kind.Substring(3), StringComparison.OrdinalIgnoreCase));
            var pool = Presets.Where(p => string.IsNullOrEmpty(kind) || kind.Equals("Any", StringComparison.OrdinalIgnoreCase)
                ? (p.Kind != "Ranged" && p.Kind != "Shield")
                : kind.Split('|').Any(k => p.Kind.Equals(k, StringComparison.OrdinalIgnoreCase) || (p.Template ?? "").Equals(k, StringComparison.OrdinalIgnoreCase) || (p.Type ?? "").Equals(k, StringComparison.OrdinalIgnoreCase))).ToList();
            return pool.Count == 0 ? null : pool[rng.Next(pool.Count)];
        }

        // ---------- helpers for the panel ----------

        public static WeaponPreset Copy(WeaponPreset p)
        {
            var c = new WeaponPreset { Id = p.Id, Name = p.Name, Template = p.Template, Kind = p.Kind, Mesh = p.Mesh, Type = p.Type };
            foreach (var kv in p.Slots) c.Slots[kv.Key] = new WeaponSlot { PieceId = kv.Value.PieceId, Scale = kv.Value.Scale };
            return c;
        }

        public static IEnumerable<WeaponPiece> PiecesFor(string template, string type, bool multiplayerOnly)
        {
            EnsureLoaded();
            Templates.TryGetValue(template ?? "", out WeaponTemplate t);
            return Pieces.Values.Where(p => p.Type == type
                                            && (!multiplayerOnly || p.Multiplayer)
                                            && (t == null || t.Usable.Count == 0 || t.Usable.Contains(p.Id)));
        }

        public static WeaponPreset RandomBuild(string template, bool multiplayerOnly)
        {
            EnsureLoaded();
            if (!Templates.TryGetValue(template ?? "", out WeaponTemplate t)) return null;
            var b = new WeaponPreset { Id = "custom_" + t.Id.ToLowerInvariant(), Name = "Random " + t.Id, Template = t.Id, Kind = KindOf(t.Id) };
            foreach (var step in t.Build)
            {
                var pool = PiecesFor(t.Id, step.Key, multiplayerOnly).ToList();
                if (pool.Count == 0) pool = PiecesFor(t.Id, step.Key, false).ToList();
                if (pool.Count == 0) continue;
                b.Slots[step.Key] = new WeaponSlot { PieceId = pool[Rng.Next(pool.Count)].Id, Scale = 100 };
            }
            return b;
        }
    }
}
