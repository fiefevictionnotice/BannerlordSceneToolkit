using System;
using System.Collections.Generic;
using System.Linq;
using PrefabCreatorTool.Backup;
using PrefabCreatorTool.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;

using Brush = PrefabSwapperTool.Core.ScatterBrush;

namespace PrefabCreatorTool.GUI
{
    // Pile Generator - whitelist a set of prefabs (with count, optional texture set, optional
    // snap-to-surface) and scatter them into one debris pile in a single Generate. Entries are
    // authored top-to-bottom the way the pile should look (first row = top layer, last row = base
    // layer); PileGenerator.Generate is what actually reverses that into placement order. Recipes
    // (the whole entry list + scatter radius) can be saved/loaded by name so a "generic rubble
    // pile" definition doesn't need retyping in every scene.
    public class PileGeneratorVM : ViewModel
    {
        private readonly Action _closeAction;
        private readonly Action _beginDragAction;

        private MBBindingList<PileEntryRowVM> _entries;
        private string _scatterRadiusInput = "1.5";
        private string _anchorNameInput = "Pile";
        private string _recipeNameInput = "";
        private string _generateStatus = "Add entries below (top row = top layer, bottom row = base layer), select ONE placed entity as the pile's center, then Generate.";
        private bool _isAreaMode;
        private string _placementModeLabel = "Mode: Single Pile (point + radius)";

        private string _recipeSearchTerm = "";
        private MBBindingList<PileRecipeRowVM> _recipeRows;
        private string _recipeStatus = "";

        // shipped presets (Core/PilePresets.cs) and the Max Height box
        private MBBindingList<PilePresetRowVM> _presetRows;
        private string _presetSearchTerm = "";
        private string _presetCategoryLabel = "Category: All";
        private string _presetsHeader = "";
        private static int _presetCategory = -1;      // -1 = all; else an index into PilePresets.Categories()
        private string _maxHeightInput = PileGenerator.MaxHeight > 0f ? PileGenerator.MaxHeight.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "";

        // scatter brush (PrefabSwapperTool.Core.ScatterBrush paints these rows)
        private string _brushCountInput = "3";
        private string _brushScaleInput = "0.9-1.1";
        private string _scaleJitterInput = "";
        private string _sinkInput = "";
        private string _brushArmLabel = "Brush: Off";
        private string _brushKeyLabel = "Paint Key: Left Ctrl";
        private string _brushLandLabel = "Land: Settle";
        private string _brushCollisionLabel = "Collision: Per Row";
        private string _brushSurfaceLabel = "Lands On: Everything";
        private string _lastBrushMessage = "";
        private int _lastRadiusKeyEdits = Brush.RadiusKeyEdits;
        private string _liveBrushText = "";
        private int _lastRecipeCount = -1;

        public PileGeneratorVM(Action closeAction, Action beginDragAction)
        {
            _closeAction = closeAction;
            _beginDragAction = beginDragAction;
            _entries = new MBBindingList<PileEntryRowVM>();
            _recipeRows = new MBBindingList<PileRecipeRowVM>();
            _presetRows = new MBBindingList<PilePresetRowVM>();
            _lookRows = new MBBindingList<PileLookRowVM>();
            _lookPresets = new MBBindingList<PileLookPresetRowVM>();
            RefreshRecipes();

            // A brush left on by an earlier panel instance is switched off: its rows are gone.
            Brush.Armed = false;
            _brushCountInput = Brush.PerStamp.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _brushScaleInput = ScaleText(Brush.ScaleMin, Brush.ScaleMax);
            _lastBrushMessage = Brush.LastMessage;
            RefreshBrushLabels();
            LoadSections();
            RefreshPresets();
            RefreshSectionHeaders();
            RefreshLookLabel();
            // Rows and settings of the panel that was closed come back (2027-01-01): closing
            // the panel used to throw the whole list away.
            try { if (_sessionRecipe != null) { ShowRecipe(_sessionRecipe, true); if (string.IsNullOrEmpty(_sessionRecipe.Name)) RecipeNameInput = ""; } }
            catch (Exception ex) { Log.Warn("Pile panel: could not restore the last rows: " + ex.Message); }
        }

        private static PileRecipe _sessionRecipe;

        // Called by the layer just before the panel goes away.
        public void RememberRows()
        {
            try
            {
                if (Entries.Count == 0) { _sessionRecipe = null; return; }
                if (!float.TryParse(ScatterRadiusInput, out var radius)) radius = 1.5f;
                var recipe = new PileRecipe { Name = RecipeNameInput?.Trim() ?? "", ScatterRadius = radius, Entries = ToEntries(), PlacementTag = PlacementTagInput?.Trim() ?? "", Look = BuildLook() };
                if (ReadScale(out var lo, out var hi) == null) { recipe.ScaleMin = Math.Min(lo, hi); recipe.ScaleMax = Math.Max(lo, hi); }
                if (ReadMaxHeight(out var maxHeight) == null) recipe.MaxHeight = maxHeight;
                if (ReadJitter(out var jitter) == null) recipe.ScaleJitter = jitter;
                if (ReadSink(out var sink) == null) recipe.Sink = sink;
                _sessionRecipe = recipe;
            }
            catch (Exception ex) { Log.Warn("Pile panel: could not remember the rows: " + ex.Message); }
        }

        // ---------------------------------------------------------------- folding sections
        //
        // The panel was 1508 tall with everything laid out at once. The less used parts now
        // fold behind header buttons and the panel is as tall as what is showing. Which
        // sections are open is kept between sessions in a small file.

        private static bool _showBrush, _showExtras, _showRecipes;
        // Presets start open: they are the quickest way in, and a new install has no recipes.
        private static bool _showPresets = true;
        private static bool _sectionsLoaded;
        private string _brushHeader = "", _extrasHeader = "", _recipesHeader = "";

        private static string SectionsFile => System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "PrefabCreatorTool", "pile_panel_sections.txt");

        private static void LoadSections()
        {
            if (_sectionsLoaded) return;
            _sectionsLoaded = true;
            try
            {
                if (!System.IO.File.Exists(SectionsFile)) return;
                var t = System.IO.File.ReadAllText(SectionsFile);
                _showBrush = t.Contains("brush"); _showExtras = t.Contains("extras"); _showRecipes = t.Contains("recipes");
                // A file written before the Presets section existed says nothing about it: open.
                _showPresets = !t.Contains("nopresets");
            }
            catch { }
        }

        private static void SaveSections()
        {
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SectionsFile));
                System.IO.File.WriteAllText(SectionsFile, (_showBrush ? "brush " : "") + (_showExtras ? "extras " : "") + (_showRecipes ? "recipes " : "") + (_showPresets ? "presets" : "nopresets"));
            }
            catch { }
        }

        private void RefreshSectionHeaders()
        {
            BrushHeader = (ShowBrush ? "[-]  Brush" : "[+]  Brush") + (Brush.Armed ? "  (ON)" : "");
            ExtrasHeader = _showExtras ? "[-]  Tag, Random Rotation, Saved Physics" : "[+]  Tag, Random Rotation, Saved Physics";
            RecipesHeader = (_showRecipes ? "[-]  Saved Recipes" : "[+]  Saved Recipes") + $"  ({_recipeRows?.Count ?? 0})";
            OnPropertyChangedWithValue(ShowBrush, nameof(ShowBrush));
            OnPropertyChangedWithValue(_showExtras, nameof(ShowExtras));
            OnPropertyChangedWithValue(_showRecipes, nameof(ShowRecipes));
            PresetsHeader = (_showPresets ? "[-]  Presets" : "[+]  Presets") + $"  ({PilePresets.All.Count} ready-made piles: rubble, collapsed walls, barricades, wrecks ...)";
            OnPropertyChangedWithValue(_showPresets, nameof(ShowPresets));
        }

        // Presets and Saved Recipes are the two long lists: opening one folds the other, or
        // the panel runs off the bottom of the screen.
        public void ExecuteTogglePresetsSection() { _showPresets = !_showPresets; if (_showPresets) _showRecipes = false; SaveSections(); RefreshSectionHeaders(); }
        [DataSourceProperty] public bool ShowPresets => _showPresets;
        [DataSourceProperty] public string PresetsHeader { get => _presetsHeader; set { if (value != _presetsHeader) { _presetsHeader = value; OnPropertyChangedWithValue(value, nameof(PresetsHeader)); } } }
        [DataSourceProperty] public string PresetCategoryLabel { get => _presetCategoryLabel; set { if (value != _presetCategoryLabel) { _presetCategoryLabel = value; OnPropertyChangedWithValue(value, nameof(PresetCategoryLabel)); } } }
        [DataSourceProperty] public string PresetSearchTerm { get => _presetSearchTerm; set { if (value != _presetSearchTerm) { _presetSearchTerm = value; OnPropertyChangedWithValue(value, nameof(PresetSearchTerm)); RefreshPresets(); } } }
        [DataSourceProperty] public MBBindingList<PilePresetRowVM> PresetRows { get => _presetRows; set { if (value != _presetRows) { _presetRows = value; OnPropertyChangedWithValue(value, nameof(PresetRows)); } } }
        [DataSourceProperty] public string ScaleJitterInput { get => _scaleJitterInput; set { if (value != _scaleJitterInput) { _scaleJitterInput = value; OnPropertyChangedWithValue(value, nameof(ScaleJitterInput)); } } }
        [DataSourceProperty] public string SinkInput { get => _sinkInput; set { if (value != _sinkInput) { _sinkInput = value; OnPropertyChangedWithValue(value, nameof(SinkInput)); } } }
        [DataSourceProperty] public string MaxHeightInput { get => _maxHeightInput; set { if (value != _maxHeightInput) { _maxHeightInput = value; OnPropertyChangedWithValue(value, nameof(MaxHeightInput)); } } }

        public void ExecutePresetCategoryNext() => StepPresetCategory(1);
        public void ExecutePresetCategoryPrev() => StepPresetCategory(-1);

        private void StepPresetCategory(int step)
        {
            int n = PilePresets.Categories().Count;       // states: -1 (all), 0 .. n-1
            _presetCategory = ((_presetCategory + 1 + step) % (n + 1) + (n + 1)) % (n + 1) - 1;
            RefreshPresets();
        }

        private void RefreshPresets()
        {
            var cats = PilePresets.Categories();
            if (_presetCategory >= cats.Count) _presetCategory = -1;
            string cat = _presetCategory < 0 ? null : cats[_presetCategory];
            var list = PilePresets.Filter(cat, PresetSearchTerm);
            PresetRows.Clear();
            foreach (var p in list) PresetRows.Add(new PilePresetRowVM(p, cat == null, RunLoadPreset));
            PresetCategoryLabel = (cat ?? "All Categories") + $"  ({list.Count})";
        }

        // A preset is loaded as a copy: editing the rows afterwards never changes the preset,
        // and Save Recipe writes the edited copy under the user's own recipes.
        private void RunLoadPreset(PilePresetRowVM row)
        {
            var recipe = PilePresets.CopyRecipe(row.Preset);
            ShowRecipe(recipe, false);
            int pieces = recipe.Entries.Sum(e => e.Count);
            GenerateStatus = $"Loaded preset '{recipe.Name}': {recipe.Entries.Count} row(s), {pieces} piece(s), radius {ScatterRadiusInput} m"
                + (recipe.MaxHeight > 0f ? $", max height {MaxHeightInput} m" : "")
                + ". Select one entity where the pile should go and press Generate. Change any row first if you like; Save Recipe keeps your version.";
        }

        // Rows and numbers of a recipe or preset into the panel. withLook: a saved recipe
        // brings its Pile Look; a preset leaves the look that is set alone.
        private void ShowRecipe(PileRecipe recipe, bool withLook)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            Entries.Clear();
            foreach (var entry in recipe.Entries) Entries.Add(MakeRow(entry));
            ScatterRadiusInput = recipe.ScatterRadius.ToString("F2");
            RecipeNameInput = recipe.Name;
            PlacementTagInput = recipe.PlacementTag ?? "";
            BrushScaleInput = ScaleText(recipe.ScaleMin > 0f ? recipe.ScaleMin : 1f, recipe.ScaleMax > 0f ? recipe.ScaleMax : 1f);
            MaxHeightInput = recipe.MaxHeight > 0f ? recipe.MaxHeight.ToString("0.##", inv) : "";
            ScaleJitterInput = recipe.ScaleJitter > 0f ? recipe.ScaleJitter.ToString("0.##", inv) : "";
            SinkInput = recipe.Sink ?? "";
            if (withLook) SetLook(recipe.Look);
        }

        // The Max Height box: empty, 0 or "off" = no limit. Returns what is wrong, or null.
        private string ReadMaxHeight(out float maxHeight)
        {
            maxHeight = 0f;
            var text = (MaxHeightInput ?? "").Trim().TrimEnd('m', 'M').Trim();
            if (text.Length == 0 || text.Equals("off", StringComparison.OrdinalIgnoreCase)) return null;
            if (!float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out maxHeight) || maxHeight < 0f || maxHeight > 500f)
            {
                maxHeight = 0f;
                return $"Max Height '{MaxHeightInput}' is not a number of meters between 0 and 500. Leave it empty or 0 for no limit.";
            }
            return null;
        }

        // The Random +/- % box: empty or 0 = every piece exactly the size asked for.
        private string ReadJitter(out float percent)
        {
            percent = 0f;
            var text = (ScaleJitterInput ?? "").Trim().TrimEnd('%').Trim();
            if (text.Length == 0) return null;
            if (!float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out percent) || percent < 0f || percent > 90f)
            {
                percent = 0f;
                return $"Random +/- % '{ScaleJitterInput}' is not a number between 0 and 90. 20 makes each piece up to 20 percent larger or smaller.";
            }
            return null;
        }

        // The Sink box and the rows' own sink boxes. Returns what is wrong, or null.
        private string ReadSink(out string sink)
        {
            sink = (SinkInput ?? "").Trim();
            var problem = PileEntry.ParseSink(sink, out _, out _, out _, out _);
            if (problem != null) return problem;
            foreach (var row in Entries)
            {
                if (string.IsNullOrWhiteSpace(row.PrefabName)) continue;
                problem = PileEntry.ParseSink(row.SinkText, out _, out _, out _, out _);
                if (problem != null) return $"Row '{row.PrefabName.Trim()}': {problem}";
            }
            return null;
        }

        // For pieces that are already in the scene: which row made this one (by prefab name),
        // and so how far it sinks. A piece no row knows uses the pile's Sink box.
        private Func<GameEntity, TaleWorlds.Library.Vec2> BuildSinkOf(string pileSink, out bool any)
        {
            var rows = new Dictionary<string, PileEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in ToEntries()) if (!rows.ContainsKey(e.PrefabName)) rows[e.PrefabName] = e;
            any = (PileEntry.ParseSink(pileSink, out _, out var pHi, out _, out var pGiven) == null && pGiven && pHi > 0f)
                  || rows.Values.Any(r => PileEntry.ParseSink(r.Sink, out _, out var hi, out _, out var given) == null && given && hi > 0f);
            var rng = new Random();
            var blank = new PileEntry();
            return entity =>
            {
                string name = null;
                try { name = entity.GetPrefabName(); } catch { }
                if (string.IsNullOrEmpty(name)) { try { name = entity.Name; } catch { } }
                var row = name != null && rows.TryGetValue(name, out var found) ? found : blank;
                row.PickSink(rng, pileSink, out float frac, out float meters);
                return new TaleWorlds.Library.Vec2(frac, meters);
            };
        }

        // SINK NOW: pushes the selection (or the last pile made here) down by the Sink box,
        // without settling anything first.
        public void ExecuteSinkNow()
        {
            try
            {
                if (!EntitySelector.HasOpenScene) { GenerateStatus = "No scene is currently open."; return; }
                var problem = ReadSink(out var sink);
                if (problem != null) { GenerateStatus = problem; return; }
                var sinkOf = BuildSinkOf(sink, out bool any);
                if (!any) { GenerateStatus = "Type how far to sink first: 25 is a quarter of each piece's height, 10-40 a random share per piece, 0.3m is meters."; return; }

                var selection = EntitySelector.GetManualSelection();
                List<GameEntity> targets;
                string source;
                if (selection.Count > 0) { targets = selection.SelectMany(ExpandForSettle).Distinct().ToList(); source = $"{selection.Count} selected"; }
                else if (_lastPlaced.Count > 0) { targets = _lastPlaced.Where(e => e != null && e.Pointer != UIntPtr.Zero).ToList(); source = "the last generated pile"; }
                else { GenerateStatus = "Select what to sink, or generate a pile first."; return; }
                if (targets.Count == 0) { GenerateStatus = "Nothing left to sink - those entities are gone."; return; }

                BackupManager.BackupNow("before-apply");
                PrefabSwapperTool.Core.ManipulationWatcher.SuppressSelfEdit();
                BannerlordSceneToolkit.EditUndo.CaptureFrames($"Sink ({targets.Count})", targets);
                int sunk = PileGenerator.SinkPieces(targets, sinkOf);
                GenerateStatus = $"Sank {sunk} of {targets.Count} piece(s) from {source} by {sink}{(sink.EndsWith("m", StringComparison.OrdinalIgnoreCase) ? "" : " percent of their own height")} (rows with their own sink use that). Pressing again sinks them further; Undo puts them back.";
            }
            catch (Exception ex)
            {
                GenerateStatus = "Sink failed: " + ex.Message;
                Log.Error("PileGeneratorVM.ExecuteSinkNow failed: " + ex);
            }
        }

        public void ExecuteToggleBrushSection() { _showBrush = !ShowBrush; if (!_showBrush) Brush.Armed = false; SaveSections(); RefreshSectionHeaders(); }
        public void ExecuteToggleExtrasSection() { _showExtras = !_showExtras; SaveSections(); RefreshSectionHeaders(); }
        public void ExecuteToggleRecipesSection() { _showRecipes = !_showRecipes; if (_showRecipes) _showPresets = false; SaveSections(); RefreshSectionHeaders(); }

        // The brush settings are always in view while the brush is on.
        [DataSourceProperty] public bool ShowBrush => _showBrush || Brush.Armed;
        [DataSourceProperty] public bool ShowExtras => _showExtras;
        [DataSourceProperty] public bool ShowRecipes => _showRecipes;
        [DataSourceProperty] public string BrushHeader { get => _brushHeader; set { if (value != _brushHeader) { _brushHeader = value; OnPropertyChangedWithValue(value, nameof(BrushHeader)); } } }
        [DataSourceProperty] public string ExtrasHeader { get => _extrasHeader; set { if (value != _extrasHeader) { _extrasHeader = value; OnPropertyChangedWithValue(value, nameof(ExtrasHeader)); } } }
        [DataSourceProperty] public string RecipesHeader { get => _recipesHeader; set { if (value != _recipesHeader) { _recipesHeader = value; OnPropertyChangedWithValue(value, nameof(RecipesHeader)); } } }

        // Rows in the entry list, for the layer to size the list box.
        public int EntryCount => _entries?.Count ?? 0;

        // ---------------------------------------------------------------- scatter brush
        //
        // The brush paints THIS panel's rows: each row's prefab, its count as how often it comes
        // up, its texture set, its Physics setting and its Snap setting. Scatter Radius is the
        // brush radius. Everything is read again at the start of every stroke, so editing a row
        // or a number takes effect on the next stroke.

        private void RefreshBrushLabels()
        {
            BrushArmLabel = Brush.Armed ? "Brush: ON" : "Brush: Off";
            switch (Brush.Key)
            {
                case Brush.PaintKey.LeftAlt: BrushKeyLabel = "Paint Key: Left Alt"; break;
                case Brush.PaintKey.B: BrushKeyLabel = "Paint Key: B"; break;
                case Brush.PaintKey.MiddleMouse: BrushKeyLabel = "Paint Key: Middle Mouse"; break;
                default: BrushKeyLabel = "Paint Key: Left Ctrl"; break;
            }
            BrushLandLabel = Brush.Settle ? "Land: Settle" : "Land: Upright";
            BrushCollisionLabel = Brush.RemoveCollision ? "Collision: Remove All" : "Collision: Per Row";
            BrushSurfaceLabel = Brush.TerrainOnly ? "Lands On: Terrain Only" : "Lands On: Everything";
        }

        // Copies rows and numbers into the brush. Returns what is wrong, or null.
        private string ReadBrush()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var num = System.Globalization.NumberStyles.Float;
            var entries = ToEntries().Where(e => e.Count >= 1).ToList();
            if (entries.Count == 0) return "No valid rows - add at least one row with a prefab name typed in.";
            if (!float.TryParse((ScatterRadiusInput ?? "").Trim(), num, inv, out var radius) || radius < 0f || radius > 100f)
                return $"Scatter Radius '{ScatterRadiusInput}' is not a number of metres between 0 and 100.";
            if (!int.TryParse((BrushCountInput ?? "").Trim(), System.Globalization.NumberStyles.Integer, inv, out var count) || count < 1 || count > 50)
                return $"Per Stamp '{BrushCountInput}' is not a whole number between 1 and 50.";

            var scaleProblem = ReadScale(out float lo, out float hi);
            if (scaleProblem != null) return scaleProblem;

            Brush.Palette = entries;
            Brush.PaletteSource = "the Pile Generator rows";
            Brush.Radius = radius;
            Brush.PerStamp = count;
            Brush.ScaleMin = Math.Min(lo, hi);
            Brush.ScaleMax = Math.Max(lo, hi);
            var jitterProblem = ReadJitter(out float jitter);
            if (jitterProblem != null) return jitterProblem;
            var sinkProblem = ReadSink(out string sink);
            if (sinkProblem != null) return sinkProblem;
            Brush.ScaleJitter = jitter;
            Brush.Sink = sink;
            PileGenerator.Look = BuildLook();
            return null;
        }

        // The Scale box: one number, or two with a dash for a random size per piece. Blank = 1.
        private string ReadScale(out float lo, out float hi)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var num = System.Globalization.NumberStyles.Float;
            lo = hi = 1f;
            var text = (BrushScaleInput ?? "").Trim();
            if (text.Length == 0) return null;
            var parts = text.Split(new[] { '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1 && float.TryParse(parts[0], num, inv, out lo)) hi = lo;
            else if (parts.Length != 2 || !float.TryParse(parts[0], num, inv, out lo) || !float.TryParse(parts[1], num, inv, out hi))
                return $"Scale '{BrushScaleInput}' should be one number (1.5) or two with a dash for a random size (0.8-1.2).";
            if (lo < 0.05f || hi < 0.05f || lo > 20f || hi > 20f) return "Scale must stay between 0.05 and 20.";
            // The rows' own Size boxes are checked here too, so Generate, the brush and Save
            // all refuse a bad one instead of quietly falling back to the pile's Scale.
            foreach (var row in Entries)
            {
                if (string.IsNullOrWhiteSpace(row.PrefabName)) continue;
                var problem = PileEntry.ParseScale(row.ScaleText, out _, out _, out _);
                if (problem != null) return $"Row '{row.PrefabName.Trim()}' size: {problem}";
            }
            return null;
        }

        private static string ScaleText(float lo, float hi)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return Math.Abs(lo - hi) < 0.0001f ? lo.ToString("0.##", inv) : lo.ToString("0.##", inv) + "-" + hi.ToString("0.##", inv);
        }

        // ---------------------------------------------------------------- pile look (fly-out)
        //
        // Material swaps and one colour for the WHOLE pile - see Core/PileLook.cs for why this
        // replaced the per-row texture sets as the way to restyle a pile.

        private MBBindingList<PileLookRowVM> _lookRows;
        private string _lookStatus = "", _lookButtonLabel = "";
        private static bool _showLook;

        [DataSourceProperty] public MBBindingList<PileLookRowVM> LookRows { get => _lookRows; set { if (value != _lookRows) { _lookRows = value; OnPropertyChangedWithValue(value, nameof(LookRows)); } } }
        [DataSourceProperty] public bool ShowLook => _showLook;
        [DataSourceProperty] public string LookStatus { get => _lookStatus; set { if (value != _lookStatus) { _lookStatus = value; OnPropertyChangedWithValue(value, nameof(LookStatus)); } } }
        [DataSourceProperty] public string LookButtonLabel { get => _lookButtonLabel; set { if (value != _lookButtonLabel) { _lookButtonLabel = value; OnPropertyChangedWithValue(value, nameof(LookButtonLabel)); } } }

        private PileLook BuildLook()
        {
            var look = new PileLook();
            foreach (var r in _lookRows)
                if (!string.IsNullOrWhiteSpace(r.From) || !string.IsNullOrWhiteSpace(r.To) || !string.IsNullOrWhiteSpace(r.Color))
                    look.Materials.Add(new PileMaterialSwap { From = (r.From ?? "").Trim(), To = (r.To ?? "").Trim(), Color = (r.Color ?? "").Trim() });
            return look;
        }

        private void SetLook(PileLook look)
        {
            _lookRows.Clear();
            foreach (var m in look?.Materials ?? new List<PileMaterialSwap>()) _lookRows.Add(new PileLookRowVM(m.From, m.To, m.Color, OnRemoveLookRow));
            RefreshLookLabel();
        }

        private void RefreshLookLabel() => LookButtonLabel = "Pile Look: " + BuildLook().Describe() + (_showLook ? "   <<" : "   >>");

        // Called every tick by the layer: rows are typed into, so the button text follows.
        public void RefreshLookLive()
        {
            if (!_showLook) return;
            RefreshLookLabel();
            // The list follows what is typed in the box. The name of the preset just loaded
            // or saved is not a search: the list stays as it was.
            var typed = (LookPresetInput ?? "").Trim();
            var term = string.Equals(typed, _lookPresetLoadedName, StringComparison.OrdinalIgnoreCase) ? _lookListTerm ?? "" : typed;
            if (_lookListTerm == null || !string.Equals(term, _lookListTerm, StringComparison.OrdinalIgnoreCase)) RefreshLookPresetList(term);
        }

        // ---- preset list in the fly-out
        private MBBindingList<PileLookPresetRowVM> _lookPresets;
        private string _lookListTerm = null, _lookListTitle = "";
        [DataSourceProperty] public MBBindingList<PileLookPresetRowVM> LookPresets { get => _lookPresets; set { if (value != _lookPresets) { _lookPresets = value; OnPropertyChangedWithValue(value, nameof(LookPresets)); } } }
        [DataSourceProperty] public string LookListTitle { get => _lookListTitle; set { if (value != _lookListTitle) { _lookListTitle = value; OnPropertyChangedWithValue(value, nameof(LookListTitle)); } } }

        private void RefreshLookPresetList(string term)
        {
            _lookListTerm = term ?? "";
            try
            {
                var all = MaterialSwapTool.Core.MaterialSwapPreset.ListPresetSummaries()
                    .Where(p => p.Rules != null && p.Rules.Count > 0 || p.Tags.Contains(PileLook.PresetTag))
                    .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
                var shown = all
                    .Where(p => _lookListTerm.Length == 0 || p.Name.IndexOf(_lookListTerm, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(p => p.Tags.Contains(PileLook.PresetTag)).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                    .Take(300).ToList();
                _lookPresets.Clear();
                foreach (var p in shown)
                    _lookPresets.Add(new PileLookPresetRowVM(p.Name, p.Tags.Contains(PileLook.PresetTag) ? "pile look" : "F8", OnLoadLookPresetRow));
                int looks = all.Count(p => p.Tags.Contains(PileLook.PresetTag));
                LookListTitle = _lookListTerm.Length == 0
                    ? $"Presets: {looks} pile look(s), {all.Count - looks} from F8. Click one to load it."
                    : $"Presets with '{_lookListTerm}' in the name: {shown.Count} of {all.Count}. Click one to load it.";
            }
            catch (Exception ex) { LookListTitle = "Could not list the presets: " + ex.Message; Log.Error("RefreshLookPresetList failed: " + ex); }
        }

        private void OnLoadLookPresetRow(PileLookPresetRowVM row)
        {
            try
            {
                var preset = MaterialSwapTool.Core.MaterialSwapPreset.Load(row.Name);
                SetLook(PileLook.FromPreset(preset));
                _lookPresetLoadedName = row.Name;
                LookPresetInput = row.Name;
                LookStatus = $"Loaded '{row.Name}' ({(row.Kind == "F8" ? "F8 preset" : "pile look")}, {_lookRows.Count} line(s)). Nothing in the scene changed yet: Generate, paint, or press Apply.";
            }
            catch (Exception ex) { LookStatus = "Load failed: " + ex.Message; Log.Error("OnLoadLookPresetRow failed: " + ex); }
        }

        private void OnRemoveLookRow(PileLookRowVM row) { _lookRows.Remove(row); RefreshLookLabel(); }

        public void ExecuteToggleLook() { _showLook = !_showLook; OnPropertyChangedWithValue(_showLook, nameof(ShowLook)); RefreshLookLabel(); }
        public void ExecuteAddLookRow() { _lookRows.Add(new PileLookRowVM("", "", "", OnRemoveLookRow)); RefreshLookLabel(); }
        public void ExecuteClearLook() { SetLook(new PileLook()); LookStatus = "Look cleared: new piles keep their own materials and colors. Nothing already in the scene changed."; }

        // ---- F8 preset bridge. The box is both the search text for Load and the name for Save.
        private string _lookPresetInput = "";
        private int _lookPresetIndex = -1;
        private string _lookPresetTerm = null;
        [DataSourceProperty] public string LookPresetInput { get => _lookPresetInput; set { if (value != _lookPresetInput) { _lookPresetInput = value; OnPropertyChangedWithValue(value, nameof(LookPresetInput)); } } }

        // Loads the next preset whose name contains the typed text (all of them when the box
        // is empty), so repeated presses walk through the matches. F8 presets and saved pile
        // looks are both offered; pile looks come first.
        public void ExecuteLoadLookPreset()
        {
            try
            {
                var term = (LookPresetInput ?? "").Trim();
                // After a load the box holds the loaded name; keep walking the earlier search.
                if (_lookPresetTerm != null && _lookPresetIndex >= 0 && string.Equals(term, _lookPresetLoadedName, StringComparison.OrdinalIgnoreCase)) term = _lookPresetTerm;
                else { _lookPresetTerm = term; _lookPresetIndex = -1; }

                var all = MaterialSwapTool.Core.MaterialSwapPreset.ListPresetSummaries()
                    .Where(p => p.Rules != null && p.Rules.Count > 0 || p.Tags.Contains(PileLook.PresetTag))
                    .Where(p => term.Length == 0 || p.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                    .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                    .OrderByDescending(p => p.Tags.Contains(PileLook.PresetTag)).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (all.Count == 0) { LookStatus = term.Length == 0 ? "No Material Swap (F8) presets or pile looks saved yet." : $"No preset name contains '{term}'. Empty the box to walk through all of them."; return; }

                _lookPresetIndex = (_lookPresetIndex + 1) % all.Count;
                var pick = all[_lookPresetIndex];
                var preset = MaterialSwapTool.Core.MaterialSwapPreset.Load(pick.Name);
                SetLook(PileLook.FromPreset(preset));
                _lookPresetLoadedName = pick.Name;
                LookPresetInput = pick.Name;
                bool own = pick.Tags.Contains(PileLook.PresetTag);
                LookStatus = $"Loaded {_lookPresetIndex + 1} of {all.Count}: '{pick.Name}' ({(own ? "pile look" : "F8 preset")}, {_lookRows.Count} line(s)). Press Load again for the next match.";
            }
            catch (Exception ex) { LookStatus = "Load failed: " + ex.Message; Log.Error("LoadLookPreset failed: " + ex); }
        }
        private string _lookPresetLoadedName = "";

        public void ExecuteSaveLookPreset()
        {
            try
            {
                var name = (LookPresetInput ?? "").Trim();
                if (name.Length == 0) { LookStatus = "Type a name for this look in the box first."; return; }
                var look = BuildLook();
                if (look.IsEmpty) { LookStatus = "Nothing to save: a line needs a From material and a To material, a color, or both."; return; }
                var existing = MaterialSwapTool.Core.MaterialSwapPreset.ListPresetSummaries().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
                if (existing != null && !existing.Tags.Contains(PileLook.PresetTag))
                {
                    LookStatus = $"'{name}' is a Material Swap (F8) preset. Saving here would turn it into a pile look and hide it on F8, so pick another name.";
                    return;
                }
                look.ToPreset(name).Save();
                _lookPresetLoadedName = name; _lookPresetTerm = null; _lookPresetIndex = -1;
                RefreshLookPresetList(_lookListTerm ?? "");
                LookStatus = $"Saved pile look '{name}'. It is in the Material Swap preset folder, and hidden on F8 unless Pile Looks is switched to Shown there.";
            }
            catch (Exception ex) { LookStatus = "Save failed: " + ex.Message; Log.Error("SaveLookPreset failed: " + ex); }
        }

        // What the look acts on when asked directly: the selection, or the last pile made here.
        private List<GameEntity> LookTargets(out string source)
        {
            var selection = EntitySelector.HasOpenScene ? EntitySelector.GetManualSelection() : new List<GameEntity>();
            if (selection.Count > 0) { source = $"{selection.Count} selected"; return selection; }
            var last = _lastPlaced.Where(e => e != null && e.Pointer != UIntPtr.Zero).ToList();
            source = "the last pile made here";
            return last;
        }

        // Lists the materials found on the selection (or the last pile) as From lines, so only
        // the To side has to be typed.
        public void ExecuteReadLookMaterials()
        {
            try
            {
                var targets = LookTargets(out var source);
                if (targets.Count == 0) { LookStatus = "Select a piece or a pile first (or generate one), then press this."; return; }
                var names = PileLook.MaterialsOn(targets);
                var have = new HashSet<string>(_lookRows.Select(r => (r.From ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
                int added = 0;
                foreach (var n in names.Take(24)) if (have.Add(n)) { _lookRows.Add(new PileLookRowVM(n, "", "", OnRemoveLookRow)); added++; }
                LookStatus = $"Found {names.Count} material(s) on {source}; added {added} line(s). On each line you want changed, type a replacement material, a color, or both; a line with neither does nothing.";
                RefreshLookLabel();
            }
            catch (Exception ex) { LookStatus = "Could not read materials: " + ex.Message; Log.Error("ReadLookMaterials failed: " + ex); }
        }

        // Puts the look on things that already exist.
        public void ExecuteApplyLook()
        {
            try
            {
                var look = BuildLook();
                if (look.IsEmpty) { LookStatus = "Nothing to apply: a line needs a From material and a To material, a color, or both."; return; }
                var badColor = look.BadColor();
                if (badColor != null) { LookStatus = $"Color '{badColor}' is not a hex color like #8a6f4d."; return; }
                var targets = LookTargets(out var source);
                if (targets.Count == 0) { LookStatus = "Select the pieces or the pile parent first (or generate a pile)."; return; }
                BackupManager.BackupNow("before-apply");
                int meshes = 0;
                foreach (var t in targets) meshes += look.Apply(t);
                LookStatus = meshes == 0
                    ? $"Applied to {source}: nothing matched. None of the From materials are on those pieces."
                    : $"Applied to {source}: {meshes} mesh(es) changed. This is not undoable with the Undo button; a backup was taken first.";
            }
            catch (Exception ex) { LookStatus = "Apply failed: " + ex.Message; Log.Error("ApplyLook failed: " + ex); }
        }

        // Selects every piece made with this panel, in the whole scene.
        public void ExecuteSelectPainted() => GenerateStatus = PrefabSwapperTool.Core.PlacementActions.SelectPilePieces().Replace("Drop, Settle and Pile now act on each piece.", "Re-Settle here, or Drop / Settle / Pile on F4, now act on each piece.");

        public void ExecuteBrushArm()
        {
            if (Brush.Armed)
            {
                Brush.Armed = false;
                GenerateStatus = "Brush off.";
                RefreshBrushLabels();
                return;
            }
            var problem = ReadBrush();
            if (problem != null) { GenerateStatus = problem; return; }
            Brush.BeforeStroke = ReadBrush;
            Brush.OwnerOpen = () => PileGeneratorLayer.IsOpen;
            Brush.Armed = true;
            RefreshBrushLabels();
            GenerateStatus = $"Brush on: hold {BrushKeyLabel.Substring("Paint Key: ".Length)} and move the mouse over the scene. It paints the {Brush.Palette.Count} row(s) above at scale {BrushScaleInput}, within {ScatterRadiusInput} m ([ smaller, ] larger, or type in Radius). Each stroke is one undo step under its own Brush_ anchor.";
        }

        public void ExecuteBrushKey() { Brush.Key = (Brush.PaintKey)(((int)Brush.Key + 1) % 4); RefreshBrushLabels(); }
        public void ExecuteBrushSurface() { Brush.TerrainOnly = !Brush.TerrainOnly; RefreshBrushLabels(); GenerateStatus = Brush.TerrainOnly ? "Brush lands on terrain only: painted pieces ignore every entity, each other included, and follow the ground." : "Brush lands on everything: terrain, collision, props and other painted pieces."; }
        public void ExecuteBrushLand() { Brush.Settle = !Brush.Settle; RefreshBrushLabels(); }
        public void ExecuteBrushCollision() { Brush.RemoveCollision = !Brush.RemoveCollision; RefreshBrushLabels(); }

        // Every tick from the layer: a finished stroke, or the brush switching itself off,
        // reports in the status line.
        public void RefreshBrushLive()
        {
            // [ and ] changed the radius: show it in the Radius boxes (they are what is read back).
            if (Brush.RadiusKeyEdits != _lastRadiusKeyEdits)
            {
                _lastRadiusKeyEdits = Brush.RadiusKeyEdits;
                ScatterRadiusInput = Brush.Radius.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                _liveBrushText = ScatterRadiusInput + "|" + BrushCountInput + "|" + BrushScaleInput + "|" + ScaleJitterInput + "|" + SinkInput;
                GenerateStatus = $"Brush radius {ScatterRadiusInput} m.  [ smaller, ] larger.";
            }
            // Typing in Radius, Per Stamp or Scale while the brush is on applies at once (the ring
            // follows). A half-typed value is ignored until it reads as a number again.
            if (Brush.Armed)
            {
                var text = ScatterRadiusInput + "|" + BrushCountInput + "|" + BrushScaleInput + "|" + ScaleJitterInput + "|" + SinkInput;
                if (text != _liveBrushText) { _liveBrushText = text; try { ReadBrush(); } catch { } }
            }
            if (Brush.LastMessage != _lastBrushMessage)
            {
                _lastBrushMessage = Brush.LastMessage;
                if (!string.IsNullOrEmpty(_lastBrushMessage)) GenerateStatus = _lastBrushMessage;
                if (Brush.LastStrokePieces.Count > 0) _lastPlaced = Brush.LastStrokePieces.ToList();
            }
            var arm = Brush.Armed ? "Brush: ON" : "Brush: Off";
            if (arm != _brushArmLabel) { BrushArmLabel = arm; RefreshSectionHeaders(); }
            int recipes = _recipeRows?.Count ?? 0;
            if (recipes != _lastRecipeCount) { _lastRecipeCount = recipes; RefreshSectionHeaders(); }
        }

        [DataSourceProperty] public string BrushCountInput { get => _brushCountInput; set { if (value != _brushCountInput) { _brushCountInput = value; OnPropertyChangedWithValue(value, nameof(BrushCountInput)); } } }
        [DataSourceProperty] public string BrushScaleInput { get => _brushScaleInput; set { if (value != _brushScaleInput) { _brushScaleInput = value; OnPropertyChangedWithValue(value, nameof(BrushScaleInput)); } } }
        [DataSourceProperty] public string BrushArmLabel { get => _brushArmLabel; set { if (value != _brushArmLabel) { _brushArmLabel = value; OnPropertyChangedWithValue(value, nameof(BrushArmLabel)); } } }
        [DataSourceProperty] public string BrushKeyLabel { get => _brushKeyLabel; set { if (value != _brushKeyLabel) { _brushKeyLabel = value; OnPropertyChangedWithValue(value, nameof(BrushKeyLabel)); } } }
        [DataSourceProperty] public string BrushLandLabel { get => _brushLandLabel; set { if (value != _brushLandLabel) { _brushLandLabel = value; OnPropertyChangedWithValue(value, nameof(BrushLandLabel)); } } }
        [DataSourceProperty] public string BrushSurfaceLabel { get => _brushSurfaceLabel; set { if (value != _brushSurfaceLabel) { _brushSurfaceLabel = value; OnPropertyChangedWithValue(value, nameof(BrushSurfaceLabel)); } } }
        [DataSourceProperty] public string BrushCollisionLabel { get => _brushCollisionLabel; set { if (value != _brushCollisionLabel) { _brushCollisionLabel = value; OnPropertyChangedWithValue(value, nameof(BrushCollisionLabel)); } } }

        public void ExecuteClose() => _closeAction?.Invoke();
        public void ExecuteDragStart() => _beginDragAction?.Invoke();

        [DataSourceProperty]
        public MBBindingList<PileEntryRowVM> Entries
        {
            get => _entries;
            set { if (value != _entries) { _entries = value; OnPropertyChangedWithValue(value, nameof(Entries)); } }
        }

        [DataSourceProperty]
        public string ScatterRadiusInput
        {
            get => _scatterRadiusInput;
            set { if (value != _scatterRadiusInput) { _scatterRadiusInput = value; OnPropertyChangedWithValue(value, nameof(ScatterRadiusInput)); } }
        }

        [DataSourceProperty]
        public string AnchorNameInput
        {
            get => _anchorNameInput;
            set { if (value != _anchorNameInput) { _anchorNameInput = value; OnPropertyChangedWithValue(value, nameof(AnchorNameInput)); } }
        }

        [DataSourceProperty]
        public string RecipeNameInput
        {
            get => _recipeNameInput;
            set { if (value != _recipeNameInput) { _recipeNameInput = value; OnPropertyChangedWithValue(value, nameof(RecipeNameInput)); } }
        }

        [DataSourceProperty]
        public string GenerateStatus
        {
            get => _generateStatus;
            set { if (value != _generateStatus) { _generateStatus = value; OnPropertyChangedWithValue(value, nameof(GenerateStatus)); } }
        }

        [DataSourceProperty]
        public string PlacementModeLabel
        {
            get => _placementModeLabel;
            set { if (value != _placementModeLabel) { _placementModeLabel = value; OnPropertyChangedWithValue(value, nameof(PlacementModeLabel)); } }
        }

        [DataSourceProperty]
        public string RecipeSearchTerm
        {
            get => _recipeSearchTerm;
            set { if (value != _recipeSearchTerm) { _recipeSearchTerm = value; OnPropertyChangedWithValue(value, nameof(RecipeSearchTerm)); RefreshRecipes(); } }
        }

        [DataSourceProperty]
        public MBBindingList<PileRecipeRowVM> RecipeRows
        {
            get => _recipeRows;
            set { if (value != _recipeRows) { _recipeRows = value; OnPropertyChangedWithValue(value, nameof(RecipeRows)); } }
        }

        [DataSourceProperty]
        public string RecipeStatus
        {
            get => _recipeStatus;
            set { if (value != _recipeStatus) { _recipeStatus = value; OnPropertyChangedWithValue(value, nameof(RecipeStatus)); } }
        }

        // Single Pile: one reference entity + radius, jittered around a point - the original mode.
        // Scatter Area: the combined top-down footprint of everything selected (built for floors -
        // select the floor tile(s), items spread across the whole thing, not just one corner).
        public void ExecuteTogglePlacementMode()
        {
            _isAreaMode = !_isAreaMode;
            PlacementModeLabel = _isAreaMode ? "Mode: Scatter Area (on the selection)" : "Mode: Single Pile (point + radius)";
            GenerateStatus = _isAreaMode
                ? "Select the floor entity/entities (one or more) to scatter onto, then Generate. Pieces only go where a selected entity is under them."
                : "Select ONE placed entity as the pile's center, then Generate.";
        }

        public void ExecuteAddEntry() => Entries.Add(MakeRow(new PileEntry { PrefabName = "", Count = 5, SnapToSurface = true }));

        private PileEntryRowVM MakeRow(PileEntry entry) =>
            new PileEntryRowVM(entry.PrefabName, entry.Count, entry.PresetName, entry.SnapToSurface, OnMoveUp, OnMoveDown, OnRemoveRow, OnCyclePreset)
            { DeletePhysics = entry.DeletePhysics, ScaleText = entry.Scale ?? "", LayDown = entry.LayDown, SinkText = entry.Sink ?? "" };

        private void OnMoveUp(PileEntryRowVM row)
        {
            var idx = Entries.IndexOf(row);
            if (idx <= 0) return;
            Entries.RemoveAt(idx);
            Entries.Insert(idx - 1, row);
        }

        private void OnMoveDown(PileEntryRowVM row)
        {
            var idx = Entries.IndexOf(row);
            if (idx < 0 || idx >= Entries.Count - 1) return;
            Entries.RemoveAt(idx);
            Entries.Insert(idx + 1, row);
        }

        private void OnRemoveRow(PileEntryRowVM row) => Entries.Remove(row);

        // The Texture cell on each row cycles saved texture sets; this opens the browser that
        // CREATES them, which was previously only reachable from the Prefab Creator panel
        // (2026-08-23, "the texture overrides menu is impossible to reach from the pile
        // generator menu").
        public void ExecuteOpenTextureBrowser() => TextureSetBrowserLayer.Open();

        // The persistence half of Delete Physics (see SavedScenePhysicsStripper for the whole
        // story): save the scene, click this, reload - the runtime strip covers the session,
        // this covers every load after.
        public void ExecuteStripSavedPhysics() => GenerateStatus = SavedScenePhysicsStripper.StripCurrentScene();

        private void OnCyclePreset(PileEntryRowVM row)
        {
            var options = ColorPresetStore.ListForBasePrefab(row.PrefabName).Select(p => p.Name).ToList();
            if (options.Count == 0) { GenerateStatus = $"No saved texture sets for '{row.PrefabName}' yet - blank means it keeps its default look."; return; }

            var currentIdx = options.FindIndex(n => string.Equals(n, row.PresetName, StringComparison.OrdinalIgnoreCase));
            // One step past the last real option cycles back to "None" - otherwise there'd be no
            // way to clear a texture set once one's been picked, short of removing and re-adding
            // the whole row.
            row.PresetName = currentIdx + 1 >= options.Count ? null : options[currentIdx + 1];
        }

        public void ExecuteSaveRecipe()
        {
            if (string.IsNullOrWhiteSpace(RecipeNameInput)) { RecipeStatus = "Type a recipe name first."; return; }
            if (Entries.Count == 0) { RecipeStatus = "Add at least one entry first."; return; }
            if (!float.TryParse(ScatterRadiusInput, out var radius)) radius = 1.5f;

            // PlacementTag rides along with the recipe - a pile that is meant to be findable by
            // tag should stay that way when the recipe is shared, not need retyping on the far end.
            var recipe = new PileRecipe
            {
                Name = RecipeNameInput.Trim(),
                ScatterRadius = radius,
                Entries = ToEntries(),
                PlacementTag = PlacementTagInput?.Trim() ?? "",
                Look = BuildLook(),
            };
            var scaleProblem = ReadScale(out var sLo, out var sHi);
            if (scaleProblem != null) { RecipeStatus = scaleProblem; return; }
            recipe.ScaleMin = Math.Min(sLo, sHi); recipe.ScaleMax = Math.Max(sLo, sHi);
            var heightProblem = ReadMaxHeight(out var maxHeight);
            if (heightProblem != null) { RecipeStatus = heightProblem; return; }
            recipe.MaxHeight = maxHeight;
            var jitterProblem = ReadJitter(out var jitter);
            if (jitterProblem != null) { RecipeStatus = jitterProblem; return; }
            recipe.ScaleJitter = jitter;
            var sinkProblem = ReadSink(out var sink);
            if (sinkProblem != null) { RecipeStatus = sinkProblem; return; }
            recipe.Sink = sink;
            PileRecipeStore.Save(recipe);
            RecipeStatus = $"Saved recipe '{recipe.Name}' ({recipe.Entries.Count} entry(ies)).";
            RefreshRecipes();
        }

        public void ExecuteRefreshRecipes() => RefreshRecipes();

        // --- Recipe import / export (PrefabCreatorTool\Exports\PileRecipes) ---
        public void ExecuteExportRecipes()
        {
            try
            {
                var (exported, dir) = PileRecipeStore.Export();
                RecipeStatus = exported == 0 ? "No saved recipes to export." : $"Exported {exported} recipe(s) to {dir}";
            }
            catch (Exception ex)
            {
                RecipeStatus = "Recipe export failed: " + ex.Message;
                Log.Error("ExportRecipes failed: " + ex);
            }
        }

        public void ExecuteImportRecipes()
        {
            try
            {
                var (imported, skipped, problems) = PileRecipeStore.Import(overwriteExisting: false);
                foreach (var p in problems) Log.Warn("[PileRecipeIO] " + p);
                var note = problems.Count == 0 ? "" : "  Issues: " + string.Join("; ", problems.Take(3))
                           + (problems.Count > 3 ? $" (+{problems.Count - 3} more, see tool.log)" : "");
                RecipeStatus = $"Imported {imported} recipe(s), skipped {skipped}." + note;
                ExecuteRefreshRecipes();
            }
            catch (Exception ex)
            {
                RecipeStatus = "Recipe import failed: " + ex.Message;
                Log.Error("ImportRecipes failed: " + ex);
            }
        }

        public void ExecuteOpenRecipeFolder()
        {
            try { PileRecipeStore.OpenExportFolder(); RecipeStatus = "Opened " + PileRecipeStore.ExportDir; }
            catch (Exception ex) { RecipeStatus = "Couldn't open the folder: " + ex.Message; }
        }



        private void RefreshRecipes()
        {
            RecipeRows.Clear();
            var term = (RecipeSearchTerm ?? "").Trim();
            foreach (var name in PileRecipeStore.ListNames())
            {
                PileRecipe recipe;
                try { recipe = PileRecipeStore.Load(name); }
                catch { continue; }
                if (term.Length > 0 && recipe.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) continue;

                RecipeRows.Add(new PileRecipeRowVM(recipe, RunLoadRecipe, RunDeleteRecipe));
            }
            RecipeStatus = RecipeRows.Count == 0 ? "No saved recipes yet." : $"{RecipeRows.Count} recipe(s).";
        }

        private void RunLoadRecipe(PileRecipeRowVM row)
        {
            ShowRecipe(row.Recipe, true);
            RecipeStatus = $"Loaded recipe '{row.Recipe.Name}' ({row.Recipe.Entries.Count} entry(ies)).";
        }

        private void RunDeleteRecipe(PileRecipeRowVM row)
        {
            PileRecipeStore.Delete(row.Recipe.Name);
            RecipeRows.Remove(row);
            RecipeStatus = $"Deleted recipe '{row.Recipe.Name}'.";
        }

        private List<PileEntry> ToEntries() => Entries.Select(r => new PileEntry
        {
            PrefabName = r.PrefabName?.Trim() ?? "",
            Count = r.ParsedCount,
            PresetName = r.PresetName,
            SnapToSurface = r.SnapToSurface,
            DeletePhysics = r.DeletePhysics,
            LayDown = r.LayDown,
            Scale = r.ScaleText?.Trim() ?? "",
            Sink = r.SinkText?.Trim() ?? "",
        }).Where(e => !string.IsNullOrWhiteSpace(e.PrefabName)).ToList();

        // Optional tag written onto every piece as it is placed. Set BEFORE generating - it is
        // applied at instantiation, not retro-fitted, so changing it afterwards does not relabel
        // an existing pile.
        [DataSourceProperty]
        public string PlacementTagInput
        {
            get => _placementTagInput;
            set { if (value != _placementTagInput) { _placementTagInput = value; OnPropertyChangedWithValue(value, nameof(PlacementTagInput)); } }
        }
        private string _placementTagInput = "";

        // The pieces from the most recent Generate, so Re-Settle has something to act on when
        // nothing is selected. Cleared implicitly by generating again.
        private List<GameEntity> _lastPlaced = new List<GameEntity>();

        // RANDOMIZE ROTATION (v0.7). Per-axis caps in degrees; each targeted entity draws its
        // own angles from [-cap, +cap] - see RandomizeRotation for the world-axis convention.
        // Z defaults to 180 (yaw is the one you nearly always want randomized), X/Y to 0 so
        // upright things stay upright unless leaning is asked for.
        [DataSourceProperty]
        public string RandomXInput
        {
            get => _randomXInput;
            set { if (value != _randomXInput) { _randomXInput = value; OnPropertyChangedWithValue(value, nameof(RandomXInput)); } }
        }
        private string _randomXInput = "0";

        [DataSourceProperty]
        public string RandomYInput
        {
            get => _randomYInput;
            set { if (value != _randomYInput) { _randomYInput = value; OnPropertyChangedWithValue(value, nameof(RandomYInput)); } }
        }
        private string _randomYInput = "0";

        [DataSourceProperty]
        public string RandomZInput
        {
            get => _randomZInput;
            set { if (value != _randomZInput) { _randomZInput = value; OnPropertyChangedWithValue(value, nameof(RandomZInput)); } }
        }
        private string _randomZInput = "180";

        // Same target resolution as Re-Settle, for the same reasons: the current selection when
        // there is one (anchors expand to their children - randomizing an anchor would spin the
        // whole pile as one lump, when the point is per-piece variation), otherwise the pieces
        // from the last Generate, so "generate, then randomize" needs no reselecting.
        public void ExecuteRandomizeRotation()
        {
            try
            {
                if (!EntitySelector.HasOpenScene) { GenerateStatus = "No scene is currently open."; return; }

                float maxX = ParseDegrees(RandomXInput), maxY = ParseDegrees(RandomYInput), maxZ = ParseDegrees(RandomZInput);
                if (maxX <= 0f && maxY <= 0f && maxZ <= 0f)
                {
                    GenerateStatus = "All three axis caps are 0 - nothing to randomize. Type max degrees per axis (e.g. Z 180).";
                    return;
                }

                var selection = EntitySelector.GetManualSelection();
                List<GameEntity> targets;
                string source;
                if (selection.Count > 0)
                {
                    targets = selection.SelectMany(ExpandForSettle).Distinct().ToList();
                    source = $"{selection.Count} selected";
                }
                else if (_lastPlaced.Count > 0)
                {
                    targets = _lastPlaced.Where(e => e != null && e.Pointer != UIntPtr.Zero).ToList();
                    source = "the last generated pile";
                }
                else
                {
                    GenerateStatus = "Select what to randomize, or generate a pile first.";
                    return;
                }

                if (targets.Count == 0) { GenerateStatus = "Nothing left to randomize - those entities are gone."; return; }

                BackupManager.BackupNow("before-apply");
                PrefabSwapperTool.Core.ManipulationWatcher.SuppressSelfEdit();

                // Rotation only, so the captured frames are a complete undo.
                BannerlordSceneToolkit.EditUndo.CaptureFrames($"Randomize rotation ({targets.Count})", targets);

                var result = Core.RandomizeRotation.Apply(targets, maxX, maxY, maxZ);

                var msg = $"Randomized rotation on {result.Rotated} piece(s) from {source} " +
                          $"(caps X {maxX:0.#} / Y {maxY:0.#} / Z {maxZ:0.#} deg). Undo is available.";
                if (result.Failed > 0) msg += $" {result.Failed} failed (see tool.log).";
                GenerateStatus = msg;
                Log.Info($"[Randomize] {result.Rotated} rotated, {result.Failed} failed, caps=({maxX},{maxY},{maxZ})");
            }
            catch (Exception ex)
            {
                GenerateStatus = "Randomize failed: " + ex.Message;
                Log.Error("PileGeneratorVM.ExecuteRandomizeRotation failed: " + ex);
            }
        }

        // Blank or unparseable reads as 0 (that axis untouched); caps clamp to [0, 360] - a cap
        // past 360 adds nothing a 360 cap doesn't already cover.
        private static float ParseDegrees(string text)
        {
            if (!float.TryParse((text ?? "").Trim(), out var v)) return 0f;
            if (v < 0f) v = -v;   // "-30" almost certainly meant "within 30 degrees either way"
            return Math.Min(v, 360f);
        }

        // RE-SETTLE / FLATTEN.
        //
        // Acts on the current editor selection when there is one, otherwise on the pieces from the
        // last Generate. Selection wins because that is the case where you have moved something
        // and want it re-seated; falling back to the last pile covers "generate, then flatten"
        // without making you reselect what the tool just made.
        // Shared with every other tool - see EditUndo. Generating and re-settling are both
        // undoable; nothing here deletes, so nothing here is unrecoverable by it.
        public void ExecuteUndo()
        {
            var (ok, message) = BannerlordSceneToolkit.EditUndo.UndoLast();
            GenerateStatus = message;
            if (!ok) Log.Info("[EditUndo] " + message);
        }

        public void ExecuteResettle()
        {
            try
            {
                if (!EntitySelector.HasOpenScene) { GenerateStatus = "No scene is currently open."; return; }

                var selection = EntitySelector.GetManualSelection();
                List<GameEntity> targets;
                string source;

                if (selection.Count > 0)
                {
                    // Settling an anchor would move the whole pile as one lump; its children are
                    // what should each find their own ground.
                    targets = selection.SelectMany(ExpandForSettle).Distinct().ToList();
                    source = $"{selection.Count} selected";
                }
                else if (_lastPlaced.Count > 0)
                {
                    targets = _lastPlaced.Where(e => e != null && e.Pointer != UIntPtr.Zero).ToList();
                    source = "the last generated pile";
                }
                else
                {
                    GenerateStatus = "Select what to settle, or generate a pile first.";
                    return;
                }

                if (targets.Count == 0) { GenerateStatus = "Nothing left to settle - those entities are gone."; return; }

                var heightProblem = ReadMaxHeight(out var maxHeight);
                if (heightProblem != null) { GenerateStatus = heightProblem; return; }
                PileGenerator.MaxHeight = maxHeight;
                // Settling lifts a sunk piece back out, so the Sink box is applied again after it.
                var sinkProblem = ReadSink(out var sink);
                if (sinkProblem != null) { GenerateStatus = sinkProblem; return; }
                var sinkOf = BuildSinkOf(sink, out bool anySink);

                BackupManager.BackupNow("before-apply");
                PrefabSwapperTool.Core.ManipulationWatcher.SuppressSelfEdit();

                // Frame-only, so the captured frames are a complete undo.
                BannerlordSceneToolkit.EditUndo.CaptureFrames($"Re-settle ({targets.Count})", targets);

                var result = PileGenerator.SettleDown(EntitySelector.CurrentScene, targets, anySink ? sinkOf : null);

                var msg = $"Re-settled {result.Moved} piece(s) from {source}.";
                if (result.Missed > 0) msg += $" {result.Missed} had nothing beneath them and were left where they were.";
                if (result.Skipped > 0) msg += $" {result.Skipped} skipped.";
                if (result.MaxHeight > 0f)
                {
                    msg += $" Max height {result.MaxHeight:0.##} m: {result.PushedDown} pushed down into the pile.";
                    if (result.TooTall > 0) msg += $" {result.TooTall} taller than the limit on their own; they stand on the ground and stick out above it.";
                }
                if (result.Sunk > 0) msg += $" Sink: {result.Sunk} pushed into what they rest on.";
                if (result.Millis >= 0) msg += $" Took {result.Millis} ms for {result.Pieces} piece(s).";
                GenerateStatus = msg;
            }
            catch (Exception ex)
            {
                GenerateStatus = "Re-settle failed: " + ex.Message;
                Log.Error("PileGeneratorVM.ExecuteResettle failed: " + ex);
            }
        }

        // The pieces and the anchor of the last Generate, children first. Its undo step stays
        // on the stack and finds them already gone.
        private int RemoveLastPile()
        {
            int removed = 0;
            PrefabSwapperTool.Core.ManipulationWatcher.SuppressSelfEdit(1.5f);
            try { MaterialSwapTool.Core.LiveSceneChecks.SetEditorSelection(new List<GameEntity>()); } catch { }
            foreach (var e in _lastGenerated)
            {
                try { if (e != null && e.Pointer != UIntPtr.Zero) { e.Remove(0); removed++; } } catch { }
            }
            try { if (_lastAnchor != null && _lastAnchor.Pointer != UIntPtr.Zero) _lastAnchor.Remove(0); } catch { }
            _lastPlaced = new List<GameEntity>();
            _lastGenerated = new List<GameEntity>();
            _lastAnchor = null;
            return removed;
        }

        // A selected pile anchor holds no geometry of its own - settle its children instead, or
        // the whole pile drops as a rigid block and keeps its internal gaps.
        private static IEnumerable<GameEntity> ExpandForSettle(GameEntity entity)
        {
            if (entity == null || entity.Pointer == UIntPtr.Zero) yield break;
            List<GameEntity> children = null;
            try { children = entity.GetChildren().ToList(); } catch { }
            if (children != null && children.Count > 0)
            {
                foreach (var child in children) yield return child;
                yield break;
            }
            yield return entity;
        }

        // Where the last Generate put its pile, for Reroll. Static, so closing the panel to
        // look at the pile and opening it again does not lose it; tied to the scene it was
        // made in, so nothing from a closed scene is ever touched.
        private static bool _lastWasArea;
        private static bool _hasLastPlaceRaw;
        private static UIntPtr _lastScene;
        private static MatrixFrame _lastReference;
        private static float _lastStartHeight = float.NaN;
        private static List<GameEntity> _lastAreaSelection = new List<GameEntity>();
        private static GameEntity _lastAnchor;
        // Not _lastPlaced: a brush stroke replaces that, and Reroll must never remove a stroke.
        private static List<GameEntity> _lastGenerated = new List<GameEntity>();

        private static UIntPtr ScenePointer()
        {
            try { var s = EntitySelector.CurrentScene; return s == null ? UIntPtr.Zero : s.Pointer; } catch { return UIntPtr.Zero; }
        }

        private static bool _hasLastPlace
        {
            get
            {
                if (_hasLastPlaceRaw && _lastScene != ScenePointer())
                {
                    _hasLastPlaceRaw = false; _lastAnchor = null;
                    _lastGenerated = new List<GameEntity>(); _lastAreaSelection = new List<GameEntity>();
                }
                return _hasLastPlaceRaw;
            }
            set { _hasLastPlaceRaw = value; if (value) _lastScene = ScenePointer(); }
        }

        public void ExecuteGenerate() => RunGenerate(false);

        // REROLL: removes the pile the last Generate made and makes a new one in the same
        // place from the rows and numbers as they are now. Generate leaves the new pieces
        // selected, so without this the reference entity had to be found and selected again
        // for every try.
        public void ExecuteReroll() => RunGenerate(true);

        private void RunGenerate(bool reroll)
        {
            try
            {
                if (reroll && !_hasLastPlace) { GenerateStatus = "Nothing to reroll yet: Generate a pile first. Reroll then replaces it with a new one in the same place."; return; }
                if (!EntitySelector.HasOpenScene) { GenerateStatus = "No scene is currently open."; return; }
                var selection = EntitySelector.GetManualSelection();

                var entries = ToEntries();
                if (entries.Count == 0) { GenerateStatus = "No valid entries - add at least one row with a prefab name typed in."; return; }

                var anchorName = string.IsNullOrWhiteSpace(AnchorNameInput) ? "Pile" : AnchorNameInput.Trim();
                var totalRequested = entries.Sum(e => e.Count);

                var scaleProblem = ReadScale(out var sLo, out var sHi);
                if (scaleProblem != null) { GenerateStatus = scaleProblem; return; }
                PileGenerator.ScaleMin = Math.Min(sLo, sHi);
                PileGenerator.ScaleMax = Math.Max(sLo, sHi);
                var heightProblem = ReadMaxHeight(out var maxHeight);
                if (heightProblem != null) { GenerateStatus = heightProblem; return; }
                PileGenerator.MaxHeight = maxHeight;
                var jitterProblem = ReadJitter(out var jitter);
                if (jitterProblem != null) { GenerateStatus = jitterProblem; return; }
                PileGenerator.ScaleJitter = jitter;
                var sinkProblem = ReadSink(out var sink);
                if (sinkProblem != null) { GenerateStatus = sinkProblem; return; }
                PileGenerator.Sink = sink;
                var look = BuildLook();
                var badLookColor = look.BadColor();
                if (badLookColor != null) { GenerateStatus = $"Pile Look color '{badLookColor}' is not a hex color like #8a6f4d."; return; }
                PileGenerator.Look = look;

                PileGenerator.GenerateResult result;
                bool area = reroll ? _lastWasArea : _isAreaMode;
                int removedOld = 0;
                if (area)
                {
                    var floor = reroll ? _lastAreaSelection.Where(e => e != null && e.Pointer != UIntPtr.Zero).ToList() : selection;
                    if (floor.Count == 0) { GenerateStatus = reroll ? "The floor the last pile was scattered on is gone. Select it again and press Generate." : "Select the floor entity/entities to scatter onto first."; return; }
                    BackupManager.BackupNow("before-apply");
                    if (reroll) removedOld = RemoveLastPile();
                    result = PileGenerator.GenerateInArea(EntitySelector.CurrentScene, floor, entries, anchorName, PlacementTagInput);
                    if (result.Success) { _lastWasArea = true; _lastAreaSelection = floor.ToList(); _hasLastPlace = true; }
                }
                else
                {
                    if (!reroll && selection.Count != 1) { GenerateStatus = $"Select exactly ONE placed entity as the pile's center (selected: {selection.Count})."; return; }
                    if (!float.TryParse(ScatterRadiusInput, out var radius) || radius <= 0f) { GenerateStatus = "Scatter Radius must be a positive number."; return; }

                    BackupManager.BackupNow("before-apply");
                    MatrixFrame referenceFrame;
                    float startHeight = float.NaN;
                    if (reroll) { referenceFrame = _lastReference; startHeight = _lastStartHeight; removedOld = RemoveLastPile(); }
                    else
                    {
                        referenceFrame = selection[0].GetGlobalFrame();
                        // Pieces fall from the top of the reference entity (its origin if it is an empty).
                        try { startHeight = selection[0].GetGlobalBoundingBox().max.z; } catch { }
                    }
                    result = PileGenerator.Generate(EntitySelector.CurrentScene, referenceFrame, entries, radius, anchorName, PlacementTagInput, startHeight);
                    if (result.Success) { _lastWasArea = false; _lastReference = referenceFrame; _lastStartHeight = startHeight; _hasLastPlace = true; }
                }

                if (!result.Success) { GenerateStatus = "Failed: " + result.Error; return; }
                _lastAnchor = result.AnchorEntity;

                var msg = (reroll ? $"Rerolled: removed the last pile ({removedOld} piece(s)). " : "") + $"Created '{result.AnchorEntity.Name}', placed {result.Placed.Count} of {totalRequested} requested piece(s).";
                if (result.TextureFailed.Count > 0) msg += $" {result.TextureFailed.Count} placed but their texture set failed to apply.";
                if (result.Failed.Count > 0) msg += $" {result.Failed.Count} failed: {string.Join("; ", result.Failed.Take(3))}{(result.Failed.Count > 3 ? "; ..." : "")}";
                if (result.Tagged > 0) msg += $" Tagged {result.Tagged} with '{PlacementTagInput.Trim()}'.";
                if (result.PhysicsCleared > 0) msg += $" Cleared physics on {result.PhysicsCleared} body/bodies.";
                if (Math.Abs(sLo - 1f) > 0.0001f || Math.Abs(sHi - 1f) > 0.0001f) msg += $" Scale {ScaleText(Math.Min(sLo, sHi), Math.Max(sLo, sHi))}.";
                if (jitter > 0f) msg += $" Random size +/- {jitter:0.#} percent.";
                if (result.Sunk > 0) msg += $" Sink: {result.Sunk} piece(s) pushed into what they landed on.";
                if (!look.IsEmpty) msg += $" Look: {look.Describe()}.";
                if (maxHeight > 0f)
                {
                    msg += $" Max height {maxHeight:0.##} m: {result.PushedDown} pushed down into the pile.";
                    if (result.TooTall > 0) msg += $" {result.TooTall} taller than the limit on their own.";
                }
                msg += $" Took {result.Millis} ms.";

                _lastPlaced = result.Placed.ToList();
                _lastGenerated = result.Placed.ToList();

                // Anchor included: undo has to remove it too, or an empty anchor is left behind
                // looking like a real object (see EditUndo).
                BannerlordSceneToolkit.EditUndo.CaptureCreated($"Generate pile ({result.Placed.Count} piece(s))",
                    result.Placed.Concat(new[] { result.AnchorEntity }));

                // Same reasoning as the swapper: the pieces you just made become the selection,
                // so Re-Settle or a numeric nudge can follow immediately.
                MaterialSwapTool.Core.LiveSceneChecks.SetEditorSelection(result.Placed);
                GenerateStatus = msg;
            }
            catch (Exception ex)
            {
                GenerateStatus = "Generate failed: " + ex.Message;
                Log.Error("PileGeneratorVM.ExecuteGenerate failed: " + ex);
            }
        }
    }
}
