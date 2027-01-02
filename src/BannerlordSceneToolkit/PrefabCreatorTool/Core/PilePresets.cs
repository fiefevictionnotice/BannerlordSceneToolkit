using System;
using System.Collections.Generic;
using System.Linq;

namespace PrefabCreatorTool.Core
{
    // One shipped Pile Generator preset: a recipe plus where it is listed.
    public class PilePreset
    {
        public string Id;         // short, stable, lower case: what the test hook and scripts use
        public string Category;
        public string Note;       // one line shown under the name
        public PileRecipe Recipe;
    }

    // SHIPPED PRESETS for the Pile Generator (owner, 2026-12-31: "add a LOT more presets ...
    // it takes me too long to create rubble / barriers / collapsed walls and so forth").
    //
    // They live in code, not in the recipe folder: a shipped preset can never overwrite, hide
    // or be confused with a recipe the user saved, and there is no file to go missing on
    // install. Loading one fills the panel's rows exactly as loading a saved recipe does;
    // "Save Recipe" then writes a copy under the user's own recipes, and that copy is theirs.
    //
    // ONLY NATIVE PREFABS, and none that carries a script (siege machines, usable stone
    // piles, breakable barricades and the castle "broken wall" states are scripted and were
    // left out on purpose: dropped into a scene by the dozen they bring mission logic along).
    // Every name was checked against the native prefab list when this was written; the test
    // hook's "pilepreset audit=1" checks them again against the running game.
    //
    // HOW A PRESET IS WRITTEN. Rows are listed top layer first, base last, as in the panel:
    //   "prefab"            one piece at the pile's own Scale
    //   "prefab*6"          six pieces
    //   "prefab*6@0.7-1.1"  six pieces, each at a random size between the two
    //   a "!" at the end     the piece is tipped onto its side before it falls
    // Sizes were chosen from the look of the props, not measured: treat them as a starting
    // point and change the numbers in the rows after loading.
    public static class PilePresets
    {
        private static List<PilePreset> _all;

        public static IReadOnlyList<PilePreset> All
        {
            get
            {
                if (_all == null) _all = Build();
                return _all;
            }
        }

        public static List<string> Categories() => All.Select(p => p.Category).Distinct().ToList();

        // By id first, then by name (either without regard to case).
        public static PilePreset Find(string idOrName)
        {
            idOrName = (idOrName ?? "").Trim();
            if (idOrName.Length == 0) return null;
            return All.FirstOrDefault(p => p.Id.Equals(idOrName, StringComparison.OrdinalIgnoreCase))
                ?? All.FirstOrDefault(p => p.Recipe.Name.Equals(idOrName, StringComparison.OrdinalIgnoreCase))
                ?? All.FirstOrDefault(p => p.Recipe.Name.Replace(' ', '_').Equals(idOrName, StringComparison.OrdinalIgnoreCase));
        }

        // category: null or "" = all. term: every word must be in the name, the note, the id,
        // the category or one of the prefab names.
        public static List<PilePreset> Filter(string category, string term)
        {
            var words = (term ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return All.Where(p =>
            {
                if (!string.IsNullOrEmpty(category) && !p.Category.Equals(category, StringComparison.OrdinalIgnoreCase)) return false;
                foreach (var w in words)
                {
                    bool hit = p.Recipe.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0
                            || p.Id.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0
                            || p.Category.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0
                            || (p.Note ?? "").IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0
                            || p.Recipe.Entries.Any(e => e.PrefabName.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!hit) return false;
                }
                return true;
            }).ToList();
        }

        // A copy, so that loading a preset and editing the rows never changes the preset.
        public static PileRecipe CopyRecipe(PilePreset preset)
        {
            var r = preset.Recipe;
            return new PileRecipe
            {
                Name = r.Name,
                ScatterRadius = r.ScatterRadius,
                PlacementTag = r.PlacementTag,
                ScaleMin = r.ScaleMin,
                ScaleMax = r.ScaleMax,
                MaxHeight = r.MaxHeight,
                ScaleJitter = r.ScaleJitter,
                Sink = r.Sink,
                Look = new PileLook(),
                Entries = r.Entries.Select(e => new PileEntry
                {
                    PrefabName = e.PrefabName, Count = e.Count, PresetName = e.PresetName,
                    SnapToSurface = e.SnapToSurface, DeletePhysics = e.DeletePhysics, Scale = e.Scale, LayDown = e.LayDown, Sink = e.Sink,
                }).ToList(),
            };
        }

        // ------------------------------------------------------------------ building the list

        private static string _category = "";
        private static List<PilePreset> _building;

        private static void Cat(string name) { _category = name; }

        // radius: scatter radius in meters. maxHeight: 0 = no limit. scale: the pile's own
        // Scale box ("1", "0.8-1.2"). rows: see the header.
        private static void P(string id, string name, string note, float radius, float maxHeight, string scale, params string[] rows)
        {
            var recipe = new PileRecipe { Name = name, ScatterRadius = radius, MaxHeight = maxHeight };
            if (PileEntry.ParseScale(scale, out float lo, out float hi, out bool given) == null && given) { recipe.ScaleMin = lo; recipe.ScaleMax = hi; }
            foreach (var row in rows)
            {
                string text = row.Trim(), size = "";
                bool lay = text.EndsWith("!");
                if (lay) text = text.Substring(0, text.Length - 1).Trim();
                int at = text.IndexOf('@');
                if (at >= 0) { size = text.Substring(at + 1).Trim(); text = text.Substring(0, at).Trim(); }
                int count = 1;
                int star = text.LastIndexOf('*');
                if (star >= 0)
                {
                    int.TryParse(text.Substring(star + 1).Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out count);
                    text = text.Substring(0, star).Trim();
                }
                if (text.Length == 0) continue;
                recipe.Entries.Add(new PileEntry { PrefabName = text, Count = Math.Max(1, count), Scale = size, SnapToSurface = true, LayDown = lay });
            }
            _building.Add(new PilePreset { Id = id, Category = _category, Note = note, Recipe = recipe });
        }

        private static List<PilePreset> Build()
        {
            _building = new List<PilePreset>();

            // ============================================================ STONE RUBBLE
            Cat("Stone Rubble");
            P("rubble_small", "Stone Rubble - Small", "A knee-high scatter of loose stones, for the foot of a wall or a street corner.", 1.2f, 1.4f, "0.7-1.1",
                "terrain_rock_small_a*3@0.40-0.70", "terrain_rock_small_c*3@0.40-0.70", "stone_pile_a*2@0.36-0.57", "stone_pile_b*2@0.56-0.88", "stone_pile_c*2@0.64-1.00", "stone_pile_d*2@0.34-0.54");
            P("rubble_medium", "Stone Rubble - Medium", "A waist-high heap of stones and stone piles.", 2.2f, 1.6f, "0.8-1.2",
                "terrain_rock_small_b*4@0.50-0.90", "terrain_rock_small_d*4@0.50-0.90", "stone_pile_e*3", "stone_pile_f*3", "stone_pile_g*3", "stone_pile_h*2@0.48-0.72", "stone_pile_i*2", "rock_003*2@1.38-2.31");
            P("rubble_large", "Stone Rubble - Large", "A big mound: castle stone heaps at the base, piles and loose stones on top.", 3.8f, 2.4f, "0.9-1.3",
                "terrain_rock_small_a*5@0.60-1.00", "terrain_rock_small_c2*5@0.60-1.00", "stone_pile_j*4@0.86-1.25", "stone_pile_k*4", "stone_pile_e*4", "stone_pile_a*4", "ruinous_castle_stone_heap_a*2", "ruinous_castle_stone_heap_b*2@0.41-0.59");
            P("rubble_thin_scatter", "Stone Rubble - Thin Scatter", "Single stones spread wide and kept low, to litter a road or a yard.", 5f, 1.2f, "0.5-0.9",
                "terrain_rock_small_a*6@0.30-0.60", "terrain_rock_small_b*6@0.30-0.60", "terrain_rock_small_c*6@0.30-0.60", "terrain_rock_small_d*6@0.30-0.60", "stone_pile_a*4@0.50-0.80", "stone_pile_c*4@0.50-0.80");
            P("rubble_vlandia_wall", "Wall Rubble - Vlandia Castle", "The damaged-wall heaps of the Vlandian castle set, piled as one fall of masonry.", 4f, 3f, "0.9-1.1",
                "stone_pile_f*4", "stone_pile_h*4", "european_castle_wall_a_damaged_l1_heap_a@0.72-0.88", "european_castle_wall_a_damaged_l1_heap_b", "european_castle_wall_a_damaged_l1_heap_c@0.60-0.74", "european_castle_wall_a_damaged_heap_a@0.51-0.62", "european_castle_wall_a_damaged_heap_b", "european_castle_wall_a_damaged_heap_c", "european_castle_wall_a_damaged_heap_d@0.70-0.86", "european_castle_wall_a_damaged_heap_e");
            P("rubble_battania", "Wall Rubble - Battania", "Battanian ruin heaps with their rough standing stones.", 3.5f, 2.5f, "0.9-1.2",
                "stone_pile_green_a*4", "stone_pile_green_b*4", "battania_stone_a*2@0.50-0.80!", "battania_stone_b*2@0.50-0.80!", "battania_stone_c*2@0.50-0.80!", "ruinous_battania_castle_stone_heap_a*2", "ruinous_battania_castle_stone_heap_b*2@0.41-0.55");
            P("rubble_desert", "Stone Rubble - Desert", "Sand-colored stone piles and low wall remains for Aserai scenes.", 3f, 1.6f, "0.8-1.2",
                "stone_pile_desert_a*3@0.67-1.00", "stone_pile_desert_b*3@0.71-1.06", "stone_pile_desert_c*3", "stone_pile_desert_d*3@0.70-1.05", "stone_pile_desert_e*2", "stone_pile_desert_f*2", "stone_pile_desert_j*2", "arabian_stone_a*2@0.60-0.90", "arabian_stone_b*2@0.60-0.90");
            P("rubble_desert_wall", "Wall Rubble - Desert Field Wall", "A fallen dry-stone wall in desert stone.", 3.5f, 1.2f, "0.9-1.1",
                "stone_pile_desert_a*4@0.60-0.90", "stone_pile_desert_c*4@0.60-0.90", "stone_pile_wall_desert_g*2@0.44-0.54", "stone_pile_wall_desert_h*2@0.44-0.54", "stone_pile_wall_desert_j*2@0.44-0.53", "stone_pile_wall_desert_k*2@0.44-0.54");
            P("rubble_mossy", "Stone Rubble - Mossy", "Green, overgrown stones for old ruins and forest edges.", 3f, 1.5f, "0.8-1.2",
                "stone_pile_green_a*5", "stone_pile_green_b*5", "rock_new_green_a*2@0.40-0.70", "rock_new_green_c*2@0.40-0.70", "stone_pile_wall_green_a*2@0.31-0.46", "stone_pile_wall_green_b*2@0.31-0.46");
            P("rubble_sturgia", "Stone Rubble - Sturgia", "Gray northern stone with a few carved blocks.", 3f, 1.6f, "0.8-1.2",
                "nord_small_rock_01*4", "nord_small_rock_03*4@0.71-1.06", "nord_small_rock_05*4@0.76-1.14", "stone_pile_e*3", "stone_pile_i*3");
            P("rubble_field_wall", "Wall Rubble - Field Stone Wall", "Pieces of a low field-stone wall thrown down in a line's worth of rubble.", 3.5f, 3.5f, "0.9-1.1",
                "stone_pile_b*5@0.60-0.90", "stone_pile_d*5@0.60-0.90", "stonewall_2a1@0.46-0.56", "stonewall_2a2@0.46-0.56", "stonewall_2a3@0.45-0.55", "stonewall_2b1@0.60-0.74!", "stonewall_2b2@0.64-0.78!", "stonewall_2b3@0.61-0.74!", "stonewall_2b4@0.63-0.77!", "stonewall_2c@0.56-0.69!");

            // ============================================================ COLLAPSED WALLS AND RUINS
            Cat("Collapsed Walls and Ruins");
            P("wall_collapsed_section", "Collapsed Wall Section", "Two ruined wall stubs half buried in their own fallen stone.", 4f, 0f, "0.9-1.1",
                "stone_pile_g*5", "stone_pile_j*5", "ruinous_castle_stone_heap_a*2", "ruinous_castle_stone_heap_b@0.51-0.63", "ruinous_castle_small_wall_b@0.40-0.49");
            P("wall_breach_fan", "Breached Wall - Debris Fan", "The spill in front of a breach: big heaps in the middle, stones and splintered timber thrown outward.", 6.5f, 3f, "0.9-1.2",
                "wooden_platform_plank_a*3@0.88-1.17", "wooden_platform_plank_c*3@0.88-1.18", "terrain_rock_small_b*8@0.50-0.90", "stone_pile_e*5", "stone_pile_k*5", "stone_pile_h*5", "european_castle_wall_a_damaged_heap_a*2@0.48-0.63", "european_castle_wall_a_damaged_heap_c*2", "european_castle_wall_a_damaged_heap_e*2", "ruinous_castle_stone_heap_a*2");
            P("wall_breach_small", "Breached Wall - Small Gap", "A man-wide gap's worth of fallen wall.", 3f, 2f, "0.9-1.1",
                "terrain_rock_small_d*5@0.50-0.80", "stone_pile_f*4", "stone_pile_a*4", "european_castle_wall_a_damaged_l1_heap_a@0.54-0.66", "european_castle_wall_a_damaged_l1_heap_b@0.86-1.05", "european_castle_wall_a_damaged_l1_heap_c@0.45-0.55");
            P("ruin_building_corner", "Ruined Building Corner", "What is left of a stone house corner: wall stubs, broken floor and rubble inside.", 4f, 0f, "1",
                "burned_wood_b*2", "burned_wood_d*2", "stone_pile_c*5", "stone_pile_i*5", "ruinous_castle_floor_c", "ruinous_castle_stone_heap_b@0.63-0.63", "ruinous_castle_small_wall_b@0.49-0.49");
            P("ruin_empire_wall", "Ruined Wall - Empire", "Damaged imperial wall and garden wall pieces with fallen stone.", 5f, 0f, "1",
                "stone_pile_e*5", "stone_pile_g*5", "empire_garden_wall_a_damaged", "empire_garden_wall_b_damaged");
            P("ruin_battania_wall", "Ruined Wall - Battania", "A damaged Battanian wall length lying in its own stones.", 4.5f, 0f, "1",
                "stone_pile_green_a*5", "stone_pile_green_b*5", "ruinous_battania_castle_stone_heap_a", "ruinous_battania_castle_stone_heap_b@0.64-0.64");
            P("ruin_fallen_columns", "Fallen Columns", "Toppled imperial columns and plinths. Raise Max Lean on F4 and Settle to lay the columns flat.", 5f, 2f, "1",
                "empire_statue_bust_a!", "stone_pile_f*4", "stone_pile_b*4", "empire_statue_plinth_a!", "empire_statue_plinth_c@0.74-0.74!", "empire_column_a*2@0.29-0.29!", "empire_column_b*2@0.29-0.29!", "empire_column_c@0.29-0.29!", "empire_column_d@0.28-0.28!");
            P("ruin_adobe", "Ruined Adobe Wall", "Broken mud-brick fence and low wall pieces for desert villages.", 4f, 0f, "1",
                "stone_pile_desert_b*5@0.60-0.90", "stone_pile_desert_d*5@0.60-0.90", "arabian_small_wall_a@0.56-0.56", "arabian_small_wall_b!", "fence_adobe_a@0.85-0.85", "fence_adobe_b", "fence_adobe_c");
            P("ruin_floor_slabs", "Broken Floor Slabs", "Cracked stone floor pieces and paving stones, kept flat to the ground.", 4f, 0.7f, "1",
                "stone_pile_a*4@0.50-0.80", "bd_floor_stone_a*4@0.80-0.80", "floorstone_c*4@0.96-0.96", "ruinous_castle_floor_a", "ruinous_castle_floor_c", "ruinous_castle_floor_d");
            P("ruin_roof_collapse", "Collapsed Roof", "Roof sections, planks and charred beams fallen into a room.", 4f, 2f, "1",
                "burned_wood_c*3", "burned_wood_e*3", "wooden_platform_plank_b*4", "wooden_platform_plank_d*4", "module_ceiling_plank_a@0.56-0.56", "module_ceiling_plank_b@0.56-0.56", "empire_keep_a_roof_part_a", "empire_keep_a_roof_part_b", "empire_keep_a_roof_part_c@0.93-0.93");
            P("ruin_old_overgrown", "Old Ruin - Overgrown", "A long-abandoned wall: mossy stone, dead wood and brush.", 5f, 0f, "1",
                "brushwood_a*3", "brushwood_c*3", "tree_root_a_dry", "stone_pile_green_a*5", "stone_pile_wall_green_a*2@0.62-0.62", "stone_pile_wall_green_b*2@0.63-0.63", "ruinous_castle_stone_heap_a", "ruinous_castle_small_wall_b@0.50-0.50");

            // ============================================================ BURNT AND TIMBER
            Cat("Burnt Wood and Timber");
            P("burnt_timber", "Burnt Timber", "Charred beams on a bed of ash.", 2.5f, 1.2f, "0.9-1.2",
                "burned_wood_a*3", "burned_wood_b*3", "burned_wood_c*3", "burned_wood_d*3", "burned_wood_e*3", "burned_wood_f*3", "ashes_a*2", "ashes_b*2");
            P("burnt_house_remains", "Burnt House Remains", "A burned-out plot: ash, charred timber, cracked pots and hearth stones.", 4.5f, 1.5f, "1",
                "pot_break_a*2", "pot_break_b*2", "pot_break_c*2", "burned_wood_a*4", "burned_wood_c*4", "burned_wood_e*4", "burned_wood_f*4", "stone_pile_b*4", "stone_pile_d*4", "ashes_a*4", "ashes_b*4");
            P("burnt_cart", "Burnt Cart", "A broken cart among charred wood and ash.", 2.5f, 0f, "1",
                "burned_wood_b*3", "burned_wood_d*3", "bd_cart_wheel_a", "bd_cart_spoke*3@0.62-0.62", "bd_cartbroken_b@0.47-0.47", "ashes_a*2", "ashes_b*2");
            P("planks_pile", "Plank Pile", "Loose planks thrown in a heap.", 2f, 1.2f, "1",
                "wooden_platform_plank_a*4@0.57-0.57", "wooden_platform_plank_b*4@0.57-0.57", "wooden_platform_plank_c*4@0.58-0.58", "wooden_platform_plank_d*4@0.57-0.57", "wooden_platform_plank_e*4@0.43-0.43", "bd_planks_a*2@0.49-0.49");
            P("planks_scatter", "Plank Scatter", "Planks lying about singly. Good with the brush set to Lands On: Terrain Only.", 4.5f, 0.5f, "1",
                "wooden_platform_2_plank_a*3", "wooden_platform_2_plank_b*3", "wooden_platform_2_plank_c*3", "wooden_platform_2_plank_d*3", "wooden_platform_2_plank_e*3@0.89-0.89");
            P("beams_and_poles", "Beams and Poles", "Long poles, posts and squared logs.", 3.5f, 1.5f, "1",
                "bd_pole_3m*5@0.79-0.79!", "bd_pole_6m*3@0.51-0.51!", "wooden_platform_plank_f_column*3@0.73-0.73!", "sturgia_castle_log_a*2!", "sturgia_castle_log_b*2@0.61-0.61!");
            P("log_pile_pine", "Log Pile - Pine", "Cut pine logs dumped in a heap.", 3f, 2f, "1",
                "log_pine_a*2@0.54-0.54", "log_pine_b*2@0.55-0.55", "log_pine_c*2@0.54-0.54", "log_pine_d*2@0.59-0.59", "log_pine_e*2@0.55-0.55", "log_pine_f*2@0.59-0.59", "log_pine_g*2@0.55-0.55", "log_pine_h*2@0.57-0.57");
            P("log_pile_beech", "Log Pile - Beech", "Cut beech logs dumped in a heap.", 3f, 2f, "1",
                "log_beech_a*3@0.59-0.59", "log_beech_b*3@0.55-0.55", "log_beech_c*3@0.57-0.57", "log_beech_d*3", "log_beech_e*2", "log_beech_f*2");
            P("log_pile_large", "Log Pile - Large Trunks", "Big felled trunks, a few at a time.", 5f, 2.5f, "1",
                "log_tree_high_a@0.76-0.76", "log_tree_high_b@0.74-0.74", "log_tree_high_c@0.78-0.78", "log_tree_high_d", "log_tree_high_e", "log_tree_high_f", "log_pine_i*2", "log_pine_k*2");
            P("firewood", "Firewood", "Split wood, a chopping block and kindling.", 1.8f, 2.3f, "1",
                "bd_wood_stick_a*3@0.47-0.47", "bd_wood_stick_b*3@0.50-0.50", "bd_wood_c*3@0.52-0.52", "merchandise_wood*2@0.66-0.66", "bd_log_and_axe", "bd_wood_heap_a@0.86-0.86", "bd_wood_heap_b@0.46-0.46", "bd_wood_heap_d@0.45-0.45");
            P("scrap_wood", "Scrap Wood", "Splintered bits: crate lids, spokes, sticks and short planks.", 2.5f, 2.1f, "0.8-1.1",
                "bd_wood_stick_a*4@0.47-0.65", "bd_wood_stick_c*4@0.56-0.77", "bd_cart_spoke*5@0.45-0.62", "crate_a_lid*3", "crate_b_lid*3", "wooden_platform_plank_c*3@0.45-0.72", "wooden_platform_plank_e*3@0.34-0.54", "bd_planks_a@0.44-0.61");
            P("fence_wreck", "Broken Fence", "Old fence lengths knocked flat.", 4f, 2.5f, "1",
                "fence_old_a1", "fence_old_a2", "fence_old_a3", "fence_old_a4", "fence_old_a5", "fence_old_a6!", "fence_old_b1", "fence_old_b2", "fence_old_b3", "fence_old_b4", "barn_fence_a", "barn_fence_c");
            P("scaffold_collapse", "Collapsed Scaffold", "A fallen builders' scaffold with its ladders, poles and planks.", 4f, 3.7f, "1",
                "wooden_platform_plank_a*4", "wooden_platform_plank_d*4", "bd_pole_3m*4@0.91-0.91!", "bd_ladder_a@0.83-0.83!", "bd_ladder_b!", "bd_bucket_a*2", "castle_scaffold_a@0.78-0.78", "castle_scaffold_b@0.78-0.78");

            // ============================================================ CARTS AND WAGONS
            Cat("Carts and Wagons");
            P("cart_wreck", "Cart Wreck", "One smashed cart with its wheels and spokes.", 2.2f, 0f, "1",
                "bd_cart_spoke*4@0.54-0.54", "bd_cart_wheel_a", "bd_cart_wheel_b", "bd_cartbroken_a@0.46-0.46");
            P("cart_wreck_cargo", "Cart Wreck - Spilled Cargo", "A broken cart and the load it was carrying.", 3f, 0f, "1",
                "bd_sack_a*2", "bd_sack_c*2", "crate_a*2", "crate_b_empty", "bd_barrel_c*2", "bd_cart_wheel_a", "bd_cart_spoke*3@0.74-0.74", "bd_cartbroken_c@0.65-0.65");
            P("wagon_train_wreck", "Wagon Train Wreck", "Several carts wrecked together, as after an ambush on a road.", 7f, 0f, "1",
                "bd_sack_b*4", "crate_a*3", "crate_c*3", "bd_barrel_a*3", "bd_cart_wheel_a*2", "bd_cart_wheel_b*2", "bd_cart_spoke*6", "bd_cartbroken_a@0.86-0.86", "bd_cartbroken_b@0.77-0.77", "bd_cartbroken_c@0.89-0.89", "bd_cartbroken_d@0.80-0.80", "bd_cart_a", "bd_hay_cart_a@0.86-0.86");
            P("wheels_pile", "Wheel Pile", "Spare and broken cart wheels, as behind a wheelwright's.", 1.8f, 2.1f, "1",
                "bd_cart_spoke*6@0.44-0.44", "bd_cart_wheel_a*5", "bd_cart_wheel_b*5");
            P("hay_cart_spill", "Hay Cart Spill", "A tipped hay cart and its straw.", 3f, 0f, "1",
                "bd_straw_a*2@0.92-0.92", "bd_straw_b*2@0.93-0.93", "bd_straw_c*2@0.92-0.92", "bd_cart_wheel_b", "bd_hay_cart_b@0.63-0.63");

            // ============================================================ BARRICADES
            Cat("Barricades");
            P("barricade_crates", "Barricade - Crates", "Crates thrown up as a chest-high block.", 1.8f, 0f, "1",
                "crate_a_lid*2", "crate_c*4", "crate_b*5", "crate_a*5", "crate_a_empty*2", "crate_b_empty*2");
            P("barricade_barrels", "Barricade - Barrels", "Barrels rolled together across a gap.", 1.8f, 0f, "1",
                "bd_barrel_a*3", "bd_barrel_b*3", "bd_barrel_c*3@0.99-0.99", "bd_barrel_d*3", "bd_barrel_e*2", "bd_barrel_f*2");
            P("barricade_sacks", "Barricade - Sacks", "A sack wall, as for an archer's position.", 1.6f, 0f, "1",
                "bd_mill_flour_sack*4", "bd_sack_a*6", "bd_sack_b*6", "bd_sack_c*6");
            P("barricade_furniture", "Barricade - Furniture", "Tables, benches, chests and chairs dragged out of the houses.", 2.5f, 0f, "1",
                "bd_chair_a_unsittable*4", "bd_table_small_a*2", "bd_chest_a", "bd_chest_c", "bd_sturgia_bench_a_unsittable*2@0.74-0.74", "bd_shelf_a@0.97-0.97", "bd_cupboard_a@0.96-0.96", "bd_table_a@0.39-0.39", "bd_table_c@0.81-0.81", "bd_table_e");
            P("barricade_carts", "Barricade - Carts", "Carts pushed together and packed with crates and wheels.", 3.5f, 0f, "1",
                "crate_a*3", "crate_b*3", "bd_barrel_b*2", "bd_cart_wheel_a*2", "bd_cart_wheel_b", "bd_cartbroken_d@0.68-0.68", "bd_cart_a@0.86-0.86", "bd_cart_b", "bd_cart_c");
            P("barricade_stakes", "Barricade - Stakes", "Sharpened stakes and a horse barrier, for a camp edge or a gate.", 3.5f, 0f, "1",
                "battania_castle_keep_wood_stake_a*2", "battania_castle_keep_wood_stake_b*2@0.88-0.88", "battania_castle_keep_wood_stake_c*2", "battania_castle_keep_wood_stake_d*2", "battania_castle_keep_wood_stake_e*2", "horse_barrier_a*2@0.49-0.49");
            P("barricade_siege", "Barricade - Siege Pieces", "The plain (not breakable) native siege barricade pieces with horse barriers.", 3.5f, 0f, "1",
                "siege_barricade_c*2", "siege_barricade_d*2", "siege_barricade_e*2", "horse_barrier_a*2@0.49-0.49");
            P("barricade_street_mixed", "Barricade - Mixed Street", "Whatever was at hand: a cart, furniture, crates, barrels, sacks and planks.", 3f, 0f, "1",
                "wooden_platform_plank_a*3@0.86-0.86", "wooden_platform_plank_d*3@0.86-0.86", "bd_chair_a_unsittable*2", "bd_sack_a*3", "bd_sack_c*3", "bd_barrel_a*3", "bd_barrel_d*2", "crate_a*3", "crate_c*3", "bd_cart_wheel_a", "bd_table_b@0.83-0.83", "bd_table_d", "bd_cartbroken_a@0.63-0.63");
            P("barricade_logs", "Barricade - Logs", "Felled logs dragged across a road, with stakes.", 3.5f, 0f, "1",
                "battania_castle_keep_wood_stake_a*2", "battania_castle_keep_wood_stake_c*2", "log_pine_a*2@0.64-0.64", "log_pine_c*2@0.63-0.63", "log_pine_e*2@0.64-0.64", "log_beech_a*2@0.69-0.69", "log_beech_c*2@0.66-0.66");
            P("barricade_market", "Barricade - Market Stalls", "Overturned stalls, baskets and produce crates.", 3f, 0f, "1",
                "bd_basket_a*4", "market_apple_crate*2", "market_leek_crate*2", "crate_b*3", "bd_barrel_c*2", "bd_stand_a@0.50-0.50", "bd_stand_b@0.41-0.41", "bd_stand_c@0.46-0.46");
            P("barricade_stone", "Barricade - Stone and Timber", "Field stones and beams stacked as a rough breastwork.", 3f, 0f, "1",
                "bd_pole_3m*3@0.68-0.68!", "wooden_platform_plank_b*3@0.86-0.86", "stone_pile_wall_green_a*2@0.46-0.46", "stone_pile_wall_green_b*2@0.46-0.46", "stone_pile_e*3", "stone_pile_g*3", "stonewall_2a1@0.48-0.48", "stonewall_2b1@0.63-0.63!");

            // ============================================================ SIEGE
            Cat("Siege Debris");
            P("siege_ladders", "Siege - Broken Ladders", "Ladders thrown down at the foot of a wall.", 3.5f, 4.5f, "1",
                "bd_ladder_a*2@0.73-0.73!", "bd_ladder_b*2!", "civilian_ladder_4m@0.62-0.62!", "civilian_ladder_5m@0.54-0.54!", "civilian_ladder_6m@0.46-0.46!", "arabian_ladder_wood_a@0.55-0.55", "khuzait_ladder_wood_a@0.55-0.55");
            P("siege_breach_debris", "Siege - Assault Debris", "The mess under an assaulted wall: fallen masonry, ladders, planks, shields and weapons.", 6f, 2.5f, "1",
                "weapon_heap_sword_a", "weapon_heap_arrow_a*2", "heater_shield_a*2", "heater_shield_d*2", "bd_ladder_a@0.85-0.85!", "civilian_ladder_5m@0.63-0.63!", "wooden_platform_plank_a*4", "wooden_platform_plank_c*4", "stone_pile_e*5", "stone_pile_j*5", "european_castle_wall_a_damaged_heap_b", "european_castle_wall_a_damaged_heap_d@0.88-0.88", "ruinous_castle_stone_heap_b@0.64-0.64");
            P("siege_boulder_heap", "Siege - Catapult Stones", "A stock of throwing stones, roughly head to chest size.", 1.8f, 1.5f, "0.25-0.4",
                "rock_001*4@0.89-1.43", "rock_002*4@1.07-1.71", "rock_003*4@1.44-2.31", "rock_004*4@1.70-2.73", "rock_005*4@0.94-1.50", "boulder2*4@0.99-1.58");
            P("siege_impact_stones", "Siege - Impact Stones", "Spent catapult stones lying where they landed, with chipped masonry.", 6f, 1.2f, "0.3-0.5",
                "stone_pile_a*5@0.60-0.90", "stone_pile_c*5@0.60-0.90", "rock_001*2@0.86-1.43", "rock_003*2@1.38-2.31", "rock_005*2@0.90-1.50", "rock_007*2@0.90-1.50", "boulder2*3@0.95-1.58");
            P("siege_wooden_covers", "Siege - Wooden Covers", "Wooden wall covers and planking knocked off the battlements.", 4f, 2f, "1",
                "wooden_platform_plank_b*4", "wooden_platform_plank_e*4@0.87-0.87", "bd_pole_3m*3@0.91-0.91!", "european_castle_wooden_cover_a*2", "european_castle_wooden_cover_b*2");
            P("siege_camp_stores", "Siege - Engineers' Stores", "Siege workshop goods with crates, barrels and timber.", 3f, 0f, "1",
                "bd_pole_3m*3@0.68-0.68!", "bd_planks_a*2@0.73-0.73", "crate_a*3", "crate_c*3", "bd_barrel_b*3", "prop_merchantsiege_b@0.81-0.81!", "prop_merchantsiege_c", "shop_prop_merchantsiege_b@0.81-0.81!", "shop_prop_merchantsiege_c");
            P("siege_earthworks", "Siege - Earthworks", "Dug soil mounds with stakes. The soil pieces are the native siege soil details.", 5f, 0f, "1",
                "battania_castle_keep_wood_stake_b*3", "battania_castle_keep_wood_stake_d*3", "siege_soil_detail_a*2@0.70-0.70", "siege_soil_detail_b*2@0.72-0.72", "siege_soil_detail_c*2@0.58-0.58", "siege_soil_detail_d*2@0.63-0.63", "siege_soil_detail_e*2@0.57-0.57");

            // ============================================================ BATTLEFIELD
            Cat("Battlefield");
            P("battle_weapons", "Battlefield - Dropped Weapons", "Weapon heaps and single blades left on the ground.", 4f, 0.5f, "1",
                "viking_sword_a*2!", "viking_sword_h*2!", "vlandia_onehanded_sword_a*2!", "vlandia_twohanded_sword_c!", "sword_arabian_d*2!", "axe_i*2!", "javelin_a*3", "weapon_heap_sword_a", "weapon_heap_axe_a", "weapon_heap_bow_a", "weapon_heap_crossbow_a");
            P("battle_shields", "Battlefield - Shields", "Shields dropped or thrown away in a rout.", 4f, 0.5f, "1",
                "heater_shield_a*3", "heater_shield_d*3", "heater_shield_k*3", "aserai_shields_d*2", "aserai_shields_f*2", "sturgia_shield_a*3");
            P("battle_arrows", "Battlefield - Arrows and Quivers", "Arrow bundles, quivers and bows, as behind an archer line.", 3f, 0.5f, "1",
                "arrow_roman_a*8!", "quiver_roman_a*4!", "bow_roman_a*2!", "weapon_heap_arrow_a*3", "weapon_heap_bow_a");
            P("battle_javelins", "Battlefield - Javelins and Pila", "Thrown javelins and pila.", 4f, 0.5f, "1",
                "pillum_roman_a*5!", "pillum_roman_c*5!", "spiculum_roman_a*4!", "javelin_a*5");
            P("battle_aftermath", "Battlefield - Aftermath", "A fought-over spot: shields, weapons, a wrecked cart and bones.", 6f, 0f, "1",
                "desert_bones_a", "desert_bones_c", "heater_shield_a*2", "heater_shield_k*2", "sturgia_shield_a*2", "viking_sword_a*2!", "vlandia_onehanded_sword_a*2!", "javelin_a*3", "arrow_roman_a*6!", "weapon_heap_sword_a", "weapon_heap_arrow_a", "bd_cart_wheel_a", "bd_cartbroken_b@0.77-0.77");
            P("bones_pile", "Bone Pile", "Bones, vertebrae and skulls heaped together.", 1.5f, 0.9f, "1",
                "bd_skull_ram", "bd_skull_antilope_a!", "bd_skull_antilope_b!", "desert_cow_skull*2", "desert_vertebrae_a*3", "desert_vertebrae_b*3", "desert_bones_a*3", "desert_bones_b*3", "desert_bones_c*3", "desert_bones_d*3");
            P("bones_scatter", "Bone Scatter", "Old bones spread thin, for a desert track or an old battlefield.", 6f, 0.7f, "1",
                "desert_cow_skull", "desert_vertebrae_a*2", "desert_vertebrae_b*2", "desert_bones_a*2", "desert_bones_b*2", "desert_bones_c*2", "desert_bones_d*2");

            // ============================================================ CAMP AND SUPPLIES
            Cat("Camp and Supplies");
            P("camp_clutter", "Camp Clutter", "Bedrolls, a fire ring, log seats, buckets and a cauldron.", 4f, 0f, "1",
                "bd_bucket_a*2", "bd_bucket_b", "bd_cauldron_sturgia!", "bed_convolute_a*2", "bed_convolute_c*2", "log_bench_default_a_unsittable", "log_bench_default_c_unsittable", "bed_ground_a", "bed_ground_c", "bed_ground_e", "bed_ground_g", "fire_stones_steppe");
            P("supply_dump", "Supply Dump", "Crates, barrels and sacks stacked as a quartermaster would leave them.", 2.5f, 0f, "1",
                "bd_sack_a*4", "bd_sack_b*4", "bd_sack_c*3", "bd_barrel_a*3", "bd_barrel_c*3", "bd_barrel_e*2", "crate_a*4", "crate_b*4", "crate_c*3");
            P("supply_dump_large", "Supply Dump - Large", "A depot: ready-made heaps of sacks, barrels and goods with loose crates on top.", 5f, 0f, "1",
                "crate_a*4", "crate_b*4", "bd_barrel_b*4", "bd_sack_heap_a*2", "bd_sack_heap_b", "bd_barrel_heap_a*2", "bd_barrel_heap_b", "bd_heap_a", "bd_heap_b", "bd_heap_c", "bd_heap_d");
            P("camp_work_site", "Work Site", "Tools, a wheelbarrow, firewood and buckets.", 3f, 0f, "1",
                "bd_pickaxe_a!", "bd_pickaxe_b!", "bd_wooden_maul!", "bd_bucket_a*2", "bd_wood_heap_a", "bd_wood_heap_e@0.79-0.79", "bd_log_and_axe", "bd_wheelbarrow_a@0.96-0.96", "bd_trough_a@0.93-0.93");
            P("hay_and_straw", "Hay and Straw", "Straw heaps and bundles for a stable, a barn or a camp.", 3f, 3.8f, "1",
                "bd_straw_a*2@0.92-0.92", "bd_straw_a_dark*2@0.96-0.96", "bd_straw_b*2@0.93-0.93", "bd_straw_b_dark*2@0.93-0.93", "bd_straw_c*2@0.92-0.92", "bd_straw_c_dark*2@0.93-0.93", "stand_straw_a@0.40-0.40", "stand_straw_b@0.40-0.40");
            P("smithy_scrap", "Smithy Scrap", "Iron bars, ironware, an anvil and tools.", 2.2f, 0f, "1",
                "bd_pickaxe_c!", "bd_wooden_maul!", "merchandise_ironware*2", "merchandise_iron_a*3", "prop_merchantsmithing_b", "shop_prop_merchantsmithing_b", "bd_bucket_b", "bd_anvil");
            P("trade_goods", "Trade Goods", "A caravan's unloaded goods: cloth, hides, leather, wool, grain and salt.", 3f, 0f, "1",
                "merchandise_cloth_a*2", "merchandise_cloth_b*2", "merchandise_velvet", "merchandise_wool*2", "merchandise_leather_a*2@0.94-0.94", "merchandise_hides_a*2", "merchandise_hides_b", "merchandise_salt*2", "merchandise_grain*2", "merchandise_flour*2", "crate_a*2");
            P("chests_and_loot", "Chests and Loot", "Chests, gold and fine cloth, as a raider's pile.", 2f, 0f, "1",
                "merchandise_gold*2", "merchandise_velvet*2", "bd_urn_a", "bd_urn_b", "bd_chest_a@0.98-0.98", "bd_chest_b", "bd_chest_c", "bd_chest_d", "chest_empire_a");

            // ============================================================ ROCKS
            Cat("Rocks and Scree");
            P("rockfall_small", "Rock Fall - Small Stones", "Fist to head sized stones at the foot of a slope.", 2.5f, 2.4f, "0.7-1.2",
                "terrain_rock_small_a*5", "terrain_rock_small_a2*5", "terrain_rock_small_b*5", "terrain_rock_small_b2*5", "terrain_rock_small_c*5", "terrain_rock_small_d*5");
            P("rockfall_boulders", "Rock Fall - Boulders", "Boulders come down off a cliff, with smaller stones between them.", 6f, 0f, "0.6-1.1",
                "terrain_rock_small_c2*6", "terrain_rock_small_d2*6", "rock_new_a", "rock_new_b", "rock_new_c", "rock_001", "rock_002", "rock_004@1.49-2.73", "rock_006", "boulder2*2");
            P("scree_talus", "Scree / Cliff Talus", "A wide, low fan of broken rock. Generate it on the slope below a cliff.", 8f, 2f, "0.5-1.0",
                "terrain_rock_small_a*10", "terrain_rock_small_b*10", "terrain_rock_small_c*10", "terrain_rock_small_d*10", "rock_003*3@1.38-2.31", "rock_005*3@0.90-1.50", "rock_007*3@0.90-1.50");
            P("rockfall_desert", "Rock Fall - Desert", "Sandstone and desert rock.", 5f, 0f, "0.6-1.1",
                "terrain_desert_rock_small_a*8", "cave_desert_rock_small_a*4", "cave_desert_rock_small_c*4", "terrain_desert_rock_a@0.51-0.94", "terrain_desert_rock_b", "terrain_desert_rock_c", "sand_stone_a1", "sand_stone_a2");
            P("rocks_green", "Rocks - Green / Mossy", "Moss-covered rocks for meadows and woods.", 5f, 0f, "0.6-1.1",
                "rock_new_green_a*2", "rock_new_green_b*2", "rock_new_green_c*2", "rock_new_green_d*2", "rock_new_green_e*2", "terrain_green_rock_a@0.51-0.94", "terrain_green_rock_b", "terrain_green_rock_c");
            P("rocks_nord_small", "Rocks - Northern, Small", "The small northern rock set, for cold coasts and highlands.", 3f, 1.9f, "0.8-1.2",
                "nord_small_rock_01*3", "nord_small_rock_02*3", "nord_small_rock_03*3@0.71-1.06", "nord_small_rock_04*3", "nord_small_rock_05*3@0.76-1.14", "nord_small_rock_10*3", "nord_small_rock_11*3", "nord_small_rock_12*3");
            P("rocks_nord_boulders", "Rocks - Northern, Boulders", "Northern boulders with small rocks between them.", 6f, 0f, "0.6-1.0",
                "nord_small_rock_13*5", "nord_small_rock_14*5", "nord_small_rock_02*5", "nord_rock_01*2@0.26-0.43", "nord_rock_02*2@0.29-0.48", "nord_rock_03*2@0.28-0.46");
            P("rocks_nord_mossy", "Rocks - Northern, Mossy", "Mossy northern forest rocks.", 5f, 0f, "0.6-1.0",
                "nord_mossy_rock_a*2", "nord_mossy_rock_b*2", "nord_mossy_rock_c*2", "nord_mossy_rock_d*2", "nord_mossy_forest_rock_a", "nord_mossy_forest_rock_c", "nord_mossy_forest_rock_e", "nord_mossy_forest_rock_g");
            P("cave_rubble", "Cave Rubble", "Loose rock for cave floors and mine mouths.", 3f, 1.2f, "0.8-1.2",
                "cave_rock_small_a*4", "cave_rock_small_b*4", "cave_rock_small_c*4", "cave_rock_small_d*4", "cave_rock_small_e*4", "cave_rock_small_f*4");
            P("quarry_spoil", "Quarry Spoil", "Cut stone, rough blocks and waste rock.", 4f, 2f, "1",
                "merchandise_stones*4", "terrain_rock_small_b*8@0.50-0.90", "stone_pile_e*4", "stone_pile_k*4", "rock_002*2@1.03-1.71", "rock_006*2@1.12-1.88", "bd_pickaxe_a!", "bd_wheelbarrow_a");

            // ============================================================ TREES
            Cat("Tree Debris");
            P("tree_stumps", "Stumps and Roots", "Stumps and torn-up roots, as in a clearing.", 6f, 0f, "0.8-1.2",
                "tree_root_a_pine@0.70-1.05", "tree_root_b_pine@0.60-0.90", "tree_root_a_beech_b@0.70-1.05", "tree_root_b_beech_b@0.60-0.90", "tree_root_a_aspen@0.70-1.05", "tree_root_b_aspen@0.60-0.90", "tree_root_a_dry@0.70-1.05", "tree_root_b_dry@0.60-0.90", "forest_ruinous_tree_beech__cutted_a", "forest_ruinous_tree_beech__cutted_b");
            P("fallen_logs", "Fallen Logs", "Trunks lying where they fell.", 7f, 0f, "1",
                "log_tree_high_a@0.76-0.76", "log_tree_high_c@0.78-0.78", "log_tree_high_e", "log_pine_j", "log_pine_m@0.90-0.90!", "log_beech_b@0.75-0.75", "log_beech_d");
            P("broken_trees", "Broken Trees", "Snapped and dead trees, standing and fallen.", 8f, 0f, "1",
                "forest_ruinous_tree_beech__broken_a!", "forest_ruinous_tree_beech__broken_b@0.48-0.48", "forest_ruinous_tree_beech__broken_c!", "forest_ruinous_tree_beech__broken_d@0.48-0.48", "log_tree_high_b@0.74-0.74", "log_tree_high_d");
            P("brushwood", "Brushwood", "Dry branches and sticks.", 3f, 1f, "0.8-1.2",
                "bd_wood_stick_a*4@0.52-0.78", "bd_wood_stick_b*4@0.55-0.83", "brushwood_a*2@0.79-1.18", "brushwood_b*2", "brushwood_c*2", "brushwood_d*2", "brushwood_e*2@0.58-0.86", "brushwood_f*2");
            P("deadfall", "Deadfall - Mixed", "A forest-floor tangle: logs, stumps, brush and a few rocks.", 6f, 0f, "1",
                "brushwood_a*3", "brushwood_d*3", "brushwood_f*3", "terrain_rock_small_a*4", "rock_new_green_b@0.50-0.80", "tree_root_a_pine", "tree_root_b_beech_b@0.90-0.90", "log_pine_b*2@0.76-0.76", "log_pine_f*2@0.80-0.80", "log_beech_e*2", "log_tree_high_f");
            P("logging_site", "Logging Site", "Cut logs, stumps and a chopping block.", 6f, 0f, "1",
                "bd_log_and_axe", "bd_wood_heap_b", "bd_wood_heap_f", "forest_ruinous_tree_beech__cutted_a", "forest_ruinous_tree_beech__cutted_b", "tree_root_a_pine", "log_pine_a*2@0.74-0.74", "log_pine_d*2@0.80-0.80", "log_pine_g*2@0.75-0.75", "log_beech_a*2@0.80-0.80");

            // ============================================================ MARKET AND TOWN
            Cat("Market and Town");
            P("market_spill", "Market Spill", "Produce rolled off a stall: apples, cabbages, melons, pumpkins, and the baskets they came in.", 3f, 1.3f, "1",
                "apple*10", "foods_cabbage_a*6", "foods_melon_a*3", "foods_melon_b*3", "foods_pumpkin_a*3", "foods_pumpkin_b*3", "foods_watermelon_a*2", "foods_watermelon_b*2", "bd_basket_a*3", "market_apple_crate", "market_leek_crate");
            P("pottery_shards", "Broken Pottery", "Smashed pots with a few that survived.", 2f, 1.4f, "1",
                "pot_break_a*5", "pot_break_b*5", "pot_break_c*5", "pot_a*2", "pot_b*2", "pottery_a", "pottery_c");
            P("pottery_stack", "Pottery Stock", "A potter's yard: jars and vessels standing close together.", 2.2f, 0f, "1",
                "pottery_a*2", "pottery_b*2", "pottery_c*2", "pottery_d*2", "pottery_e*2", "pottery_f*2", "pottery_g*2", "pottery_h*2", "empire_street_pottery_01", "empire_street_pottery_04", "empire_street_pottery_07!");
            P("baskets", "Baskets", "Empty and full baskets.", 2f, 0f, "1",
                "bd_basket_a*4", "bd_basket_aserai_a*2", "bd_basket_aserai_b*2", "bd_basket_aserai_c*2", "bd_basket_aserai_d*2", "bd_basket_aserai_e*2", "foods_carrots_basket", "foods_orange_basket");
            P("cloth_pile", "Cloth and Bedding", "Cloth, fabric rolls and pillows, as thrown out of a looted house.", 2.2f, 2f, "1",
                "bd_pillow_a*2", "bd_pillow_c*2", "bd_pillow_e*2", "bd_cloth_1@0.57-0.57!", "bd_cloth_2@0.56-0.56!", "bd_cloth_3@0.55-0.55!", "bd_cloth_4@0.56-0.56!", "bd_fabric_a*2@0.79-0.79", "bd_fabric_b*2", "bd_fabric_c*2", "bd_empty_sack*3");
            P("tavern_wreck", "Tavern Brawl Wreck", "Overturned tables and chairs with bottles.", 3f, 0f, "1",
                "kitchen_bottle_a*3!", "kitchen_bottle_b*3!", "kitchen_bottle_c*3", "bd_chair_a_unsittable*5", "bd_table_small_b", "bd_table_small_c", "bd_table_a@0.47-0.47", "bd_table_d", "bd_barrel_f");
            P("looted_house", "Looted House Contents", "A household thrown into the street.", 3.5f, 0f, "1",
                "pot_break_a*3", "bd_pillow_b*2", "bd_cloth_2@0.90-0.90!", "bd_basket_a*2", "bd_bucket_a", "bd_chair_a_unsittable*2", "bd_chest_b", "bd_table_small_a", "bd_shelf_b", "bd_cupboard_a", "bd_table_f");

            // ============================================================ HARBOR
            Cat("Harbor");
            P("harbor_clutter", "Harbor Clutter", "Nets, rope, fish barrels and crates for a quay. No Naval DLC pieces.", 3f, 0f, "1",
                "bd_rope_a*2", "bd_rope_b*2", "fishnet_a@0.93-0.93", "fishnet_b", "fishnet_c@0.44-0.44", "merchandise_fish_c*2", "merchandise_fish_barrel_a*2", "bd_barrel_a*3", "crate_a*3", "crate_b*2");
            P("fishing_gear", "Fishing Gear", "Nets and baskets laid out to dry.", 3.5f, 2.7f, "1",
                "bd_basket_a*3", "bd_rope_a*2", "fishnet_a", "fishnet_b", "fishnet_c@0.51-0.51", "fishnet_d", "fishnet_e!", "merchandise_fish_barrel_a");
            P("harbor_cargo", "Harbor Cargo", "Unloaded ship's cargo: barrels, sacks, crates and rope.", 4f, 0f, "1",
                "bd_rope_b*3", "rope_chain_heap", "bd_sack_a*4", "bd_sack_b*4", "bd_barrel_b*4", "bd_barrel_d*4", "crate_a*4", "crate_c*4", "bd_barrel_heap_a", "bd_sack_heap_a");

            var done = _building;
            _building = null;
            return done;
        }
    }
}
