using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;

namespace MaterialSwapTool.Core
{
    // Season variants of one material family, e.g. new_tree_a2 / new_tree_a2_fall /
    // new_tree_a2_spring / new_tree_a2_winter. Base is the unsuffixed material; it stands for
    // summer when the family has no explicit summer material.
    public class SeasonFamily
    {
        [JsonProperty("family")] public string Family { get; set; }
        [JsonProperty("group")] public string Group { get; set; }
        [JsonProperty("base")] public string Base { get; set; }
        [JsonProperty("summer")] public string Summer { get; set; }
        [JsonProperty("fall")] public string Fall { get; set; }
        [JsonProperty("spring")] public string Spring { get; set; }
        [JsonProperty("winter")] public string Winter { get; set; }
    }

    // Builds material swap rules that move season-variant materials from one season to another.
    // Data comes from ReferenceData\season_materials.json, read again on every Generate so the
    // file can be edited while the editor is open.
    public static class SeasonSwap
    {
        public const string Any = "any";
        public static readonly string[] Seasons = { "summer", "fall", "spring", "winter" };

        private class SeasonFile
        {
            [JsonProperty("families")] public List<SeasonFamily> Families { get; set; }
        }

        private static string DataPath => Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "..", "..",
            "ReferenceData", "season_materials.json"));

        public static List<SeasonFamily> LoadFamilies()
        {
            var path = DataPath;
            if (!File.Exists(path)) throw new FileNotFoundException("season_materials.json is missing from ReferenceData.", path);
            var file = JsonConvert.DeserializeObject<SeasonFile>(File.ReadAllText(path));
            return file?.Families ?? new List<SeasonFamily>();
        }

        private static string Clean(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        // The material a family shows in a season. Winter has no stand-in: a family without a
        // winter material keeps its look. Summer falls back to the base material, then spring
        // (pines and olives only ship spring + winter). Fall and spring fall back to summer.
        public static string Resolve(SeasonFamily f, string season)
        {
            if (season == "winter") return Clean(f.Winter);
            var summer = Clean(f.Summer) ?? Clean(f.Base) ?? Clean(f.Spring);
            if (season == "fall") return Clean(f.Fall) ?? summer;
            if (season == "spring") return Clean(f.Spring) ?? summer;
            return summer;
        }

        private static IEnumerable<string> AllVariants(SeasonFamily f)
        {
            foreach (var v in new[] { f.Summer, f.Base, f.Spring, f.Fall, f.Winter })
            {
                var c = Clean(v);
                if (c != null) yield return c;
            }
        }

        // fromSeason may be Any: every other variant of a family then moves to the target.
        // familiesUsed / familiesSkipped let the caller say how much of the data took part.
        public static List<MaterialSwapRule> BuildRules(string fromSeason, string toSeason, ICollection<string> groups,
            out int familiesUsed, out int familiesSkipped)
        {
            familiesUsed = 0;
            familiesSkipped = 0;
            var rules = new List<MaterialSwapRule>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var f in LoadFamilies())
            {
                if (!groups.Contains((f.Group ?? "flora").ToLowerInvariant())) continue;

                var target = Resolve(f, toSeason);
                if (target == null) { familiesSkipped++; continue; }

                var sources = fromSeason == Any
                    ? AllVariants(f).ToList()
                    : new List<string> { Resolve(f, fromSeason) };

                int before = rules.Count;
                foreach (var s in sources)
                {
                    if (s == null || string.Equals(s, target, StringComparison.OrdinalIgnoreCase)) continue;
                    if (seen.Add(s)) rules.Add(new MaterialSwapRule(s, target));
                }
                if (rules.Count > before) familiesUsed++; else familiesSkipped++;
            }
            return rules;
        }
    }
}
