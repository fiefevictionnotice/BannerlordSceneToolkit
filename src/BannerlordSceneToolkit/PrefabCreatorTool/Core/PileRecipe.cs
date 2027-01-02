using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace PrefabCreatorTool.Core
{
    // One whitelisted prefab entry in a pile recipe - "N copies of this prefab, optionally
    // textured, optionally snapped to whatever's below". List ORDER is the layer order: entries
    // are authored top-to-bottom the way the pile should look (first entry = top layer, last =
    // base), but PileGenerator actually PLACES them in reverse (last entry first) since a snapped
    // entry needs whatever it's landing on to already exist. See PileGenerator.Generate.
    public class PileEntry
    {
        public string PrefabName { get; set; } = "";
        public int Count { get; set; } = 1;
        public string PresetName { get; set; } // optional saved ColorPreset ("texture set") name
        public bool SnapToSurface { get; set; } = true;

        // Strip collision from this entry's pieces once the whole pile is built. NOT applied at
        // placement time: layers above this one raycast DOWN onto it to settle, and a piece with no
        // physics is invisible to that raycast, so stripping early would drop everything above it
        // straight through to the terrain. See PileGenerator.StripPhysics.
        public bool DeletePhysics { get; set; } = false;
        // Tip the piece onto its side before it falls (poles, columns, ladders, spears: things
        // whose prefab stands upright but that belong lying in a heap).
        public bool LayDown { get; set; } = false;

        // Size of this row's pieces: "" = the pile's own Scale box, "1.5" = that size,
        // "0.8-1.2" = a random size between the two for each piece.
        public string Scale { get; set; } = "";

        // How far this row's pieces are pushed into what they landed on: "" = the pile's own
        // Sink box, "0" = not at all, "25" = a quarter of the piece's height, "10-40" = a
        // random share per piece, "0.3m" or "0.1-0.4m" = meters. See ParseSink.
        public string Sink { get; set; } = "";

        // The Sink text. Plain numbers are percent of the piece's own height as it lies
        // (0 to 100); with an m at the end they are meters (0 to 10). Two numbers with a dash
        // give each piece its own random value between them. null when the text is fine;
        // given is false for a blank box.
        public static string ParseSink(string text, out float lo, out float hi, out bool meters, out bool given)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var num = System.Globalization.NumberStyles.Float;
            lo = hi = 0f; meters = false; given = false;
            text = (text ?? "").Trim().ToLowerInvariant();
            if (text.Length == 0) return null;
            string shown = text;
            if (text.EndsWith("m")) { meters = true; text = text.Substring(0, text.Length - 1).Trim(); }
            text = text.Replace("%", "").Trim();
            var parts = text.Split(new[] { '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1 && float.TryParse(parts[0], num, inv, out lo)) hi = lo;
            else if (parts.Length != 2 || !float.TryParse(parts[0], num, inv, out lo) || !float.TryParse(parts[1], num, inv, out hi))
            { lo = hi = 0f; return $"Sink '{shown}' should be a percent of the piece's height (25), a random range (10-40), or meters with an m (0.3m, 0.1-0.4m)."; }
            float top = meters ? 10f : 100f;
            if (lo < 0f || hi < 0f || lo > top || hi > top) { lo = hi = 0f; return meters ? "Sink in meters must stay between 0 and 10." : "Sink in percent must stay between 0 and 100. Add an m for meters (0.3m)."; }
            if (lo > hi) { var t = lo; lo = hi; hi = t; }
            given = true;
            return null;
        }

        // This row's sink for one piece: its own box if it has one, else the pile's.
        // fraction is a share of the piece's height (0.25), meters is added on top.
        public void PickSink(Random rng, string pileSink, out float fraction, out float meters)
        {
            fraction = 0f; meters = 0f;
            if (!(ParseSink(Sink, out var lo, out var hi, out var inMeters, out var given) == null && given)
                && !(ParseSink(pileSink, out lo, out hi, out inMeters, out given) == null && given)) return;
            float v = lo + (float)rng.NextDouble() * (hi - lo);
            if (inMeters) meters = v; else fraction = v / 100f;
        }

        // null when the text is fine. given is false for a blank box (lo and hi are then 1).
        public static string ParseScale(string text, out float lo, out float hi, out bool given)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var num = System.Globalization.NumberStyles.Float;
            lo = hi = 1f; given = false;
            text = (text ?? "").Trim();
            if (text.Length == 0) return null;
            var parts = text.Split(new[] { '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1 && float.TryParse(parts[0], num, inv, out lo)) hi = lo;
            else if (parts.Length != 2 || !float.TryParse(parts[0], num, inv, out lo) || !float.TryParse(parts[1], num, inv, out hi))
            { lo = hi = 1f; return $"Scale '{text}' should be one number (1.5) or two with a dash for a random size (0.8-1.2)."; }
            if (lo < 0.05f || hi < 0.05f || lo > 20f || hi > 20f) { lo = hi = 1f; return "Scale must stay between 0.05 and 20."; }
            if (lo > hi) { var t = lo; lo = hi; hi = t; }
            given = true;
            return null;
        }

        // This row's own size if it has a usable one, else the fallback range.
        // jitterPercent: each piece is then made up to that many percent larger or smaller
        // (20 = between 0.8 and 1.2 times the size picked), on top of any range.
        public float PickScale(Random rng, float fallbackLo, float fallbackHi, float jitterPercent = 0f)
        {
            float lo = Math.Min(fallbackLo, fallbackHi), hi = Math.Max(fallbackLo, fallbackHi);
            if (ParseScale(Scale, out var rLo, out var rHi, out var given) == null && given) { lo = rLo; hi = rHi; }
            float v = lo + (float)rng.NextDouble() * (hi - lo);
            if (jitterPercent > 0f)
            {
                float j = Math.Min(90f, jitterPercent) / 100f;
                v *= 1f + ((float)rng.NextDouble() * 2f - 1f) * j;
            }
            return v > 0.01f && v < 100f ? v : 1f;
        }
    }

    public class PileRecipe
    {
        public string Name { get; set; } = "Untitled Pile";
        public float ScatterRadius { get; set; } = 1.5f;

        // Optional tag applied to every piece this recipe places, on top of the internal
        // pile_<anchor> reselect tag. Saved with the recipe so a pile that is meant to be findable
        // later stays findable without retyping it every time.
        public string PlacementTag { get; set; } = "";
        public List<PileEntry> Entries { get; set; } = new List<PileEntry>();

        // Size of each piece, picked at random between the two (1 and 1 = prefab size).
        public float ScaleMin { get; set; } = 1f;
        public float ScaleMax { get; set; } = 1f;
        // Random size, in percent either way, on top of the scale above and of the rows' own
        // sizes: 20 makes each piece between 0.8 and 1.2 times its size. 0 = off.
        public float ScaleJitter { get; set; } = 0f;
        // How far each piece is pushed into what it landed on, for rows without a Sink of
        // their own. Same text as PileEntry.Sink; "" = not at all.
        public string Sink { get; set; } = "";
        // Max height above ground in metres for the generated pile, 0 = no limit (recipes saved
        // before 2026-12-31 have no such value and read as 0). See PileGenerator.MaxHeight.
        public float MaxHeight { get; set; } = 0f;
        // Material swaps and colour for the whole pile. See PileLook.
        public PileLook Look { get; set; } = new PileLook();
    }

    public static class PileRecipeStore
    {
        private static string RecipesDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Mount and Blade II Bannerlord", "PrefabCreatorTool", "PileRecipes");

        private static string SafeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            return new string((name ?? "").Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        }

        public static List<string> ListNames()
        {
            if (!Directory.Exists(RecipesDir)) return new List<string>();
            return Directory.EnumerateFiles(RecipesDir, "*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static void Save(PileRecipe recipe)
        {
            if (recipe == null || string.IsNullOrWhiteSpace(recipe.Name)) return;
            Directory.CreateDirectory(RecipesDir);
            var path = Path.Combine(RecipesDir, SafeFileName(recipe.Name) + ".json");
            File.WriteAllText(path, JsonConvert.SerializeObject(recipe, Formatting.Indented));
            Log.Info($"Saved pile recipe '{recipe.Name}' ({recipe.Entries.Count} entry(ies)) to {path}");
        }

        public static PileRecipe Load(string name)
        {
            var path = Path.Combine(RecipesDir, SafeFileName(name) + ".json");
            if (!File.Exists(path)) throw new FileNotFoundException($"No pile recipe named '{name}' found in {RecipesDir}");
            return JsonConvert.DeserializeObject<PileRecipe>(File.ReadAllText(path))
                   ?? throw new InvalidDataException($"Recipe '{name}' failed to parse.");
        }

        // EXPORT / IMPORT.
        //
        // Same shape as RecolorPalette's, but under PrefabCreatorTool rather than MaterialSwapTool
        // - a pile recipe belongs to this tool, and pointing it at the other tool's Exports folder
        // would make "zip my Exports and send it" mean two different things depending on which
        // panel you asked. Recipes get their own subfolder for the same reason palettes do: a
        // recipe and a colour preset are both "a .json with a Name" and a folder scan cannot tell
        // them apart otherwise.
        public static string ExportDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Mount and Blade II Bannerlord", "PrefabCreatorTool", "Exports", "PileRecipes");

        public static void OpenExportFolder()
        {
            Directory.CreateDirectory(ExportDir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ExportDir) { UseShellExecute = true });
        }

        // name = null exports every saved recipe; pass one to export just that recipe.
        public static (int exported, string dir) Export(string name = null)
        {
            Directory.CreateDirectory(ExportDir);
            var wanted = string.IsNullOrWhiteSpace(name) ? ListNames() : new List<string> { name };
            int exported = 0;
            foreach (var n in wanted)
            {
                try
                {
                    var recipe = Load(n);
                    File.WriteAllText(Path.Combine(ExportDir, SafeFileName(recipe.Name) + ".json"),
                                      JsonConvert.SerializeObject(recipe, Formatting.Indented));
                    exported++;
                }
                catch (Exception ex) { Log.Warn($"Pile recipe export failed for '{n}': {ex.Message}"); }
            }
            Log.Info($"[PileRecipeIO] exported={exported} to {ExportDir}");
            return (exported, ExportDir);
        }

        // Validated rather than trusted: a file that parses but has no usable entries would import
        // as a recipe that loads fine and then generates nothing, which is worse than refusing it.
        // Existing recipes are kept by default - an import should never silently overwrite work.
        public static (int imported, int skipped, List<string> problems) Import(bool overwriteExisting)
        {
            var problems = new List<string>();
            int imported = 0, skipped = 0;

            if (!Directory.Exists(ExportDir))
                return (0, 0, new List<string> { "No Exports\\PileRecipes folder yet - export something first, or drop .json files in there." });

            Directory.CreateDirectory(RecipesDir);
            foreach (var file in Directory.GetFiles(ExportDir, "*.json"))
            {
                var fileName = Path.GetFileName(file);
                try
                {
                    var recipe = JsonConvert.DeserializeObject<PileRecipe>(File.ReadAllText(file));
                    if (recipe == null || string.IsNullOrWhiteSpace(recipe.Name))
                    { problems.Add($"{fileName}: not a pile recipe (no Name)"); skipped++; continue; }

                    var usable = recipe.Entries?.Count(e => !string.IsNullOrWhiteSpace(e.PrefabName)) ?? 0;
                    if (usable == 0)
                    { problems.Add($"{fileName}: recipe '{recipe.Name}' has no entries with a prefab name"); skipped++; continue; }

                    var target = Path.Combine(RecipesDir, SafeFileName(recipe.Name) + ".json");
                    if (File.Exists(target) && !overwriteExisting)
                    { problems.Add($"{fileName}: '{recipe.Name}' already exists (kept yours)"); skipped++; continue; }

                    Save(recipe);
                    imported++;
                }
                catch (Exception ex) { problems.Add($"{fileName}: {ex.Message}"); skipped++; }
            }

            Log.Info($"[PileRecipeIO] imported={imported} skipped={skipped}");
            return (imported, skipped, problems);
        }

        public static void Delete(string name)
        {
            var path = Path.Combine(RecipesDir, SafeFileName(name) + ".json");
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
