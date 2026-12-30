using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using TaleWorlds.Engine;
using BannerlordSceneToolkit;

namespace PrefabCreatorTool.Core
{
    public class PileMaterialSwap
    {
        // The material the pieces have now. "*" stands for every material.
        public string From { get; set; } = "";
        // The material to use instead. Blank = keep the material (a colour-only line).
        public string To { get; set; } = "";
        // "#RRGGBB" (sRGB, as typed) tint for the meshes this line matches. Blank = leave it.
        public string Color { get; set; } = "";
    }

    // The look of a WHOLE pile: a list of lines "material A becomes material B, tinted C",
    // applied to every piece whatever prefab it came from. Colour is per line, the same
    // shape as an F8 Material Swap rule (2026-12-29, owner: "the color override should be
    // per material"). A line whose From is * covers every material no other line names.
    //
    // This replaces the per-row texture sets as the way to restyle a pile (2026-12-29, owner:
    // "the legacy texture overrides were needlessly confusing"). A texture set is keyed by mesh
    // slot names of ONE prefab, has to be captured on the F5 panel from a hand-edited entity,
    // and only shows up on a row whose prefab name matches. A look is keyed by MATERIAL, which
    // is what the user actually thinks in ("all the oak becomes pine"), is typed or read off
    // the selection right here, and is saved inside the pile recipe. Rows that still name a
    // texture set keep working; the look is applied after it.
    public class PileLook
    {
        public List<PileMaterialSwap> Materials { get; set; } = new List<PileMaterialSwap>();
        public const string AnyMaterial = "*";

        [JsonIgnore]
        public bool IsEmpty => !Materials.Any(m => Usable(m));

        // A line does something when it names a From and gives a To, a colour, or both.
        public static bool Usable(PileMaterialSwap m) =>
            m != null && !string.IsNullOrWhiteSpace(m.From) && (!string.IsNullOrWhiteSpace(m.To) || !string.IsNullOrWhiteSpace(m.Color));

        public string Describe()
        {
            int swaps = Materials.Count(m => Usable(m) && !string.IsNullOrWhiteSpace(m.To));
            int tints = Materials.Count(m => Usable(m) && !string.IsNullOrWhiteSpace(m.Color));
            if (swaps == 0 && tints == 0) return "None";
            var parts = new List<string>();
            if (swaps > 0) parts.Add(swaps == 1 ? "1 material swap" : swaps + " material swaps");
            if (tints > 0) parts.Add(tints == 1 ? "1 color" : tints + " colors");
            return string.Join(" + ", parts);
        }

        // The first colour that does not read as a hex colour, or null.
        public string BadColor()
        {
            foreach (var m in Materials.Where(Usable))
                if (!string.IsNullOrWhiteSpace(m.Color) && !ColorHex.TryParse(m.Color, out _)) return m.Color.Trim();
            return null;
        }

        private static string Key(string material) =>
            (MaterialSwapTool.Core.OverrideFillEngine.StripCopySuffix(material ?? "") ?? "").Trim();

        // Applies the look to root and everything under it. Returns how many meshes changed.
        public int Apply(GameEntity root)
        {
            if (root == null || IsEmpty) return 0;
            var map = new Dictionary<string, PileMaterialSwap>(StringComparer.OrdinalIgnoreCase);
            PileMaterialSwap any = null;
            foreach (var m in Materials.Where(Usable))
            {
                if (m.From.Trim() == AnyMaterial) any = m;
                else map[Key(m.From)] = m;
            }

            int changed = 0;
            var picks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string seed = "";
            try { var o = root.GetGlobalFrame().origin; seed = $"{root.Name}|{o.x:F2}|{o.y:F2}|{o.z:F2}"; } catch { }
            foreach (var e in MaterialSwapTool.Core.EntitySelector.EnumerateSelfAndDescendants(root))
            {
                if (e == null || e.Pointer == UIntPtr.Zero) continue;
                for (int mm = 0; mm < e.MultiMeshComponentCount; mm++)
                {
                    var meta = e.GetMetaMesh(mm);
                    if (meta == null || !meta.IsValid) continue;
                    for (int i = 0; i < meta.MeshCount; i++)
                    {
                        var mesh = meta.GetMeshAtIndex(i);
                        if (mesh == null) continue;
                        bool hit = false;
                        {
                            string current = null;
                            try { current = mesh.GetMaterial()?.Name; } catch { }
                            PileMaterialSwap line = null;
                            if (!string.IsNullOrEmpty(current)) map.TryGetValue(Key(current), out line);
                            if (line == null) line = any;
                            if (line != null && current == null) current = "";
                            if (line != null)
                            {
                                var to = (line.To ?? "").Trim();
                                // Typed hex is sRGB; Mesh.Color is stored linear (see ColorHex).
                                if (!string.IsNullOrWhiteSpace(line.Color) && ColorHex.TryParse(line.Color, out var typed))
                                {
                                    mesh.Color = ColorHex.SrgbToLinear(typed);
                                    hit = true;
                                }
                                // An F8 preset can name several targets with weights
                                // ("matA:4, matB:1"). One pick per piece and From material, so
                                // every mesh and LOD of the piece agrees.
                                if (MaterialSwapTool.Core.WeightedTarget.IsWeighted(to))
                                {
                                    var pickKey = Key(current);
                                    if (!picks.TryGetValue(pickKey, out var picked))
                                    {
                                        picked = MaterialSwapTool.Core.WeightedTarget.Resolve(to, seed + "|" + pickKey);
                                        picks[pickKey] = picked;
                                    }
                                    to = picked;
                                }
                                if (!string.IsNullOrWhiteSpace(to) && !string.Equals(Key(current), to, StringComparison.OrdinalIgnoreCase))
                                {
                                    mesh.SetMaterial(to);
                                    hit = true;
                                }
                            }
                        }
                        if (hit) changed++;
                    }
                }
            }
            return changed;
        }

        // ---- shared with the F8 Material Swap presets
        //
        // A look IS a list of material swaps, which is what an F8 preset holds, so the two
        // share one store (MaterialSwapTool\Presets). Every F8 preset can be loaded as a look.
        // A look saved from the F3 panel carries the tag below, and the F8 browser leaves
        // those out unless its "Pile Looks" switch is on: they are written for piles of props,
        // and would only crowd the building presets. A line maps onto an F8 rule one to one
        // (From, To, colour).
        public const string PresetTag = "pile-look";

        public MaterialSwapTool.Core.MaterialSwapPreset ToPreset(string name)
        {
            var p = new MaterialSwapTool.Core.MaterialSwapPreset { Name = name };
            foreach (var m in Materials.Where(Usable)) p.Rules.Add(new MaterialSwapTool.Core.MaterialSwapRule(m.From.Trim(), (m.To ?? "").Trim(), (m.Color ?? "").Trim()));
            p.Tags.Add(PresetTag);
            return p;
        }

        public static PileLook FromPreset(MaterialSwapTool.Core.MaterialSwapPreset p)
        {
            var look = new PileLook();
            if (p == null) return look;
            foreach (var r in p.Rules ?? new List<MaterialSwapTool.Core.MaterialSwapRule>())
                if (!string.IsNullOrWhiteSpace(r.FromMaterial) && (!string.IsNullOrWhiteSpace(r.ToMaterial) || !string.IsNullOrWhiteSpace(r.ColorFactor)))
                    look.Materials.Add(new PileMaterialSwap { From = r.FromMaterial.Trim(), To = (r.ToMaterial ?? "").Trim(), Color = (r.ColorFactor ?? "").Trim() });
            return look;
        }

        // Every material name found on these entities and their children, most used first.
        public static List<string> MaterialsOn(IEnumerable<GameEntity> roots)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var root in roots ?? Enumerable.Empty<GameEntity>())
            {
                if (root == null || root.Pointer == UIntPtr.Zero) continue;
                foreach (var e in MaterialSwapTool.Core.EntitySelector.EnumerateSelfAndDescendants(root))
                {
                    if (e == null || e.Pointer == UIntPtr.Zero) continue;
                    for (int mm = 0; mm < e.MultiMeshComponentCount; mm++)
                    {
                        var meta = e.GetMetaMesh(mm);
                        if (meta == null || !meta.IsValid) continue;
                        for (int i = 0; i < meta.MeshCount; i++)
                        {
                            string name = null;
                            try { name = meta.GetMeshAtIndex(i)?.GetMaterial()?.Name; } catch { }
                            name = Key(name);
                            if (string.IsNullOrEmpty(name)) continue;
                            counts[name] = counts.TryGetValue(name, out var n) ? n + 1 : 1;
                        }
                    }
                }
            }
            return counts.OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.OrdinalIgnoreCase).Select(k => k.Key).ToList();
        }
    }
}
