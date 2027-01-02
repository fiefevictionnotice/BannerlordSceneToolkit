# Scene Toolkit User Guide (in-editor)

> Generated from `src/BannerlordSceneToolkit/MaterialSwapTool/GUI/DocumentationVM.cs` by `Tools/Export-InEditorDocs.ps1`. Do not edit by hand: change the code and re-run the export.

The text behind every **Documentation** button in the toolkit's panels, in the same order as the in-editor list.

## Topics

- [Material Swap Tool (F8) - Overview](#material-swap-tool-f8---overview)
- [Material Swap Tool - Rules (FROM/TO materials)](#material-swap-tool---rules-fromto-materials)
- [Material Swap Tool - Color factor (2 kinds)](#material-swap-tool---color-factor-2-kinds)
- [Material Swap Tool - Selection modes & Get Input Rules](#material-swap-tool---selection-modes--get-input-rules)
- [Material Swap Tool - Fill In Overrides & Fill Rules From Entity](#material-swap-tool---fill-in-overrides--fill-rules-from-entity)
- [Material Swap Tool - Check LOD Mismatches & Fix Color Mismatches](#material-swap-tool---check-lod-mismatches--fix-color-mismatches)
- [Material Swap Tool - Rename Changed / Track by UID / Tag Changed](#material-swap-tool---rename-changed--track-by-uid--tag-changed)
- [Material Swap Tool - Revert to Normal, Undo Last Batch, Simplify for Export](#material-swap-tool---revert-to-normal-undo-last-batch-simplify-for-export)
- [Material Swap Tool - Presets: save, load, browse](#material-swap-tool---presets-save-load-browse)
- [Material Swap Tool - Preset Version History](#material-swap-tool---preset-version-history)
- [Material Swap Tool - Batch History & screenshots](#material-swap-tool---batch-history--screenshots)
- [Material Swap Tool - Mesh Blend (check and tuning)](#material-swap-tool---mesh-blend-check-and-tuning)
- [Backups - how they work](#backups---how-they-work)
- [Backups (F9) - the panel, settings and no-change skip](#backups-f9---the-panel-settings-and-no-change-skip)
- [Backups - Notification settings](#backups---notification-settings)
- [Selecting in the editor (why it is delayed)](#selecting-in-the-editor-why-it-is-delayed)
- [Preview vs Dry Run, the results flyout and Go buttons](#preview-vs-dry-run-the-results-flyout-and-go-buttons)
- [Set Input Entity (A) - Infer Material / Infer Color](#set-input-entity-a---infer-material--infer-color)
- [Import / Export - where everything goes](#import--export---where-everything-goes)
- [Clearing rules and text fields (Ctrl/Shift+Backspace)](#clearing-rules-and-text-fields-ctrlshiftbackspace)
- [Keyboard shortcuts - Isolate, Repeat Last, and the F9 switches](#keyboard-shortcuts---isolate-repeat-last-and-the-f9-switches)
- [Numeric transform - drag, then type a number](#numeric-transform---drag-then-type-a-number)
- [Tooltips - hover a button to see what it does](#tooltips---hover-a-button-to-see-what-it-does)
- [Unsaved changes - Discard changes / Keep editing](#unsaved-changes---discard-changes--keep-editing)
- [Panel size and position - resize, drag, center](#panel-size-and-position---resize-drag-center)
- [Flora Swap Tool - RETIRED (F9 is now Backups)](#flora-swap-tool---retired-f9-is-now-backups)
- [Continuous Recolor - Overview & arming](#continuous-recolor---overview--arming)
- [Continuous Recolor - Palettes (multi-category presets)](#continuous-recolor---palettes-multi-category-presets)
- [Continuous Recolor - Get Input from Selection & seeded sampling](#continuous-recolor---get-input-from-selection--seeded-sampling)
- [Category Editor](#category-editor)
- [Culture Editor](#culture-editor)
- [Culture Preset Generator](#culture-preset-generator)
- [Scene Analyzer (F7) - Overview](#scene-analyzer-f7---overview)
- [Scene Analyzer - Full Scan: what each check looks for](#scene-analyzer---full-scan-what-each-check-looks-for)
- [Scene Analyzer - Battle / Skirmish / Siege mode checks](#scene-analyzer---battle--skirmish--siege-mode-checks)
- [Scene Analyzer - Fix actions (duplicates, physics, LODs, broken prefabs)](#scene-analyzer---fix-actions-duplicates-physics-lods-broken-prefabs)
- [Scene Analyzer - Scene Requirement Sets](#scene-analyzer---scene-requirement-sets)
- [Scene Analyzer - Tag / Select tools (invisible, locked, interior, unbroken)](#scene-analyzer---tag--select-tools-invisible-locked-interior-unbroken)
- [Scene Analyzer - Delete Interiors & the protected whitelist](#scene-analyzer---delete-interiors--the-protected-whitelist)
- [Scene Analyzer - Scene Diff (compare the saved scene with a backup)](#scene-analyzer---scene-diff-compare-the-saved-scene-with-a-backup)
- [Scene Analyzer - Statistics (totals, Most-Used Prefabs, Heaviest Meshes)](#scene-analyzer---statistics-totals-most-used-prefabs-heaviest-meshes)
- [Scene Analyzer - Lights (light list)](#scene-analyzer---lights-light-list)
- [Scene Analyzer - Deprecated / Legacy Checks](#scene-analyzer---deprecated--legacy-checks)
- [Prefab Swapper (F5) & Distribution (F6) - Overview](#prefab-swapper-f5--distribution-f6---overview)
- [Prefab Swapper (F6) - Per-scene history, Rotate (Specify), mirror & triad fixes](#prefab-swapper-f6---per-scene-history-rotate-specify-mirror--triad-fixes)
- [Placement (F4) - line alignment, Drop, Settle, Pile](#placement-f4---line-alignment-drop-settle-pile)
- [Prefab Creator (F5) - Overview](#prefab-creator-f5---overview)
- [Pile Generator (F3) - layers, snapping, brush, re-settle](#pile-generator-f3---layers-snapping-brush-re-settle)

## Material Swap Tool (F8) - Overview

Bulk-swaps materials (and colors) on entities in the currently open editor scene, live.

WHY IT EXISTS. Overriding materials by hand means doing it once per LOD layer, and copy-pasting an override block between layers goes wrong silently: higher LODs have fewer slots, not always in the same order, so one missing slot shifts every slot after it (a dirt decal pasted into a wall-decal slot turns transparent). A rule here writes every tier of every selected entity in one pass by material NAME, so the slot order never matters.

Open/close with F8. Basic workflow: pick a Selection mode (who gets touched), add one or more Rules (which material becomes which), then Dry Run to preview or Apply to commit.

Every Apply is backed up automatically first (see 'Backups - how they work') and logged to Batch History, so nothing here is truly one-way even without a manual undo.

## Material Swap Tool - Rules (FROM/TO materials)

A rule swaps one material for another by name.

FROM: the exact material name currently on the entity's mesh (case-insensitive).  
TO: the material name to switch it to. Must exist in the game's material list.

Only meshes whose CURRENT material matches FROM are touched - everything else on the entity is left alone. Add multiple rules to cover multiple materials in one pass.

+ Add Rule adds a blank row. Delete Blank Rules removes any row with nothing usable in it (no TO material). Invert Rules swaps every rule's FROM/TO in place, useful for building the reverse of a swap you just did without retyping everything.

WEIGHTED / MULTI-OUTPUT RULES. The TO box accepts a comma-separated list with a weight after a colon: 'stone_wall_11:3, stone_wall_14:10'. Each prefab rolls once against the weights, so variance shows up ACROSS prefabs and never inside one - half a house in each material is exactly what this avoids. Listing the same FROM material on several rows does the same thing (one row is picked per prefab), which is how imported presets with many overlapping rules end up random.

DEDUPE ROWS removes repeated FROM rows (first one wins); DEDUPE MULTI-OUTPUT trims each weighted TO list to its first material. Together they turn a noisy imported preset into a deterministic one: undo, dedupe both, apply again.

## Material Swap Tool - Color factor (2 kinds)

There are TWO separate color mechanisms - don't mix them up.

1) Per-rule color factor (right-most box on a rule row): tints ONLY the individual mesh part whose material matched that rule (Mesh.Color) - a wall rule and a roof rule on the same building each tint just their own part, independently, no conflict even though they're on the same entity.

2) Entity-wide color factor (its own highlighted row below the rule list): tints the WHOLE entity, every part, regardless of which materials matched any rule (GameEntity.SetFactorColor). Use this when the color is applied once across the entire prop rather than per-material.

A typed color that does not parse (a typo like '#ffwe193') is never silently skipped - the status line and an editor warning name it, because a skipped tint looks identical to a broken feature.

Both boxes accept hex in #RRGGBB or #RRGGBBAA form (alpha optional, defaults to FF).

TYPED COLORS NO LONGER WASH OUT. A per-rule color and a Continuous Recolor color used to come out lighter and less saturated than the hex you typed. The engine stores a mesh color in linear form, so the typed (sRGB) value is now converted before it is written, the way the editor's own color field does it. Colors applied before this fix stay washed out until you apply them again. Very dark channels can land a step or two off. The ENTITY-WIDE color factor is not converted; it is written as typed.

Clearing the ENTITY-WIDE box back to no tint: just leave it empty and Apply - blank there means 'no entity-wide tint,' same as clicking the Clear button next to it (both resolve to white, #FFFFFFFF, the neutral/no-tint value). It's a single always-visible field representing your current intent, so blank is unambiguous.

A PER-RULE color factor box works differently, on purpose: leaving one blank means 'no color for this specific rule' without affecting any other rule's color, since there can be several rule rows each with their own box. The same is true of Continuous Recolor's per-category color boxes. The entity-wide box is different because its value persists between Applies - blank must mean 'reset', or a leftover tint would keep multiplying into everything applied afterwards. (Why: Technical Docs, 'Entity-wide color'.)

To set an explicit color on either kind of box, type #RRGGBB or #RRGGBBAA (alpha optional, defaults to FF). The words #, clear, white, none, or a single space also all resolve to white if you want to type an explicit reset rather than deleting the text.

Continuous Recolor and LOD Mismatch's 'Fix Color Mismatches' use this exact same Mesh.Color mechanism, not a separate third one - see the Continuous Recolor topic.

## Material Swap Tool - Selection modes & Get Input Rules

Selection modes decide which entities the rules are checked against:  
  Manual - whatever you have selected in the editor viewport right now.  
  Filtered - every entity whose name or prefab matches the filter text box.  
  Whole Scene - every entity in the scene, no filtering.

Use Preview or Dry Run first to see how many entities/slots would be touched before committing with Apply.

Get Input Rules from Selection reads whatever's currently selected in the editor (independent of the Manual/Filtered/WholeScene mode above, which only governs Apply's target set) and adds one new blank-TO rule row per distinct material found on those entities, skipping anything that already has a rule - a fast way to start a rule set from 'here's what's actually on this building' instead of guessing material names.

Dump Slot Info is a diagnostic: logs exact per-slot data (mesh index, node name, current material, LOD tier) for whatever's selected to tool.log. Mainly useful if a swap isn't landing where you expect and you want to see exactly what slots exist on that entity.

## Material Swap Tool - Fill In Overrides & Fill Rules From Entity

Two related 'learn from an existing entity instead of typing rules by hand' tools.

FILL IN OVERRIDES (A -\> B, by matching material): for copying colors between two entities that already use the same materials. Select a reference entity (the one with the colors you want) and click Set Reference (A). Then select a DIFFERENT entity (the one that needs the colors) and click 'Fill In Overrides -\> Selected (B)'. This finds every mesh slot on B (and its children) whose CURRENT MATERIAL matches a material found somewhere on A, and sets that slot's color to match A's color for that material. Only the color changes - B's material is never touched, since a match means it was already the same material as A. A confirmation dialog shows how many slots would change before anything is applied, and a backup is taken first, same as every other Apply-style action.

FILL RULES FROM ENTITY (blank rules only): an alternate mode of Get Input Rules from Selection above, not a separate tool. It only does anything once you already have BLANK rules queued - rows with a FromMaterial but no ToMaterial, exactly what Get Input Rules from Selection produces. With those blank rules still in the list, select a prefab (or several) and click Fill Rules From Entity. It walks that selection's own hierarchy - the prefab itself plus every child, recursively - and groups entities by exact Name+Tags (duplicate copies of the same named part). If a group contains both a blank rule's FromMaterial AND exactly one other, different material, that other material fills in the rule's ToMaterial. This is for a prefab where some copies of a repeated part were already manually swapped to a new material and others weren't yet - the already-swapped copies become the answer key for the rest, instead of you having to type the new material name yourself. A group with more than one candidate 'other' material is reported as ambiguous and left blank rather than guessed at. Like the Merge preset mode, this only ever fills an empty ToMaterial - it never adds new rows and never overwrites a row that already has a target.

## Material Swap Tool - Check LOD Mismatches & Fix Color Mismatches

Check LOD Mismatches scans your selection for slots where the full-detail mesh and its LOD5 counterpart disagree - either a different MATERIAL, or a different Mesh.Color tint (a per-individual-mesh color, separate from both color factor mechanisms). This shows up in-game as a visible 'pop' when the LOD switches at distance - an edit (yours or a manual one) that touched one detail tier and not the other.

Results open in a preview list prefixed \[MATERIAL\] or \[COLOR\] per mismatch found.

TWO FIX BUTTONS. Fix Color Mismatches syncs each LOD slot's color to its LOD0 counterpart; Fix Material Mismatches does the same for the material. LOD0 is what you see up close, so it is treated as the correct value and copied outward. Both are backed up first and logged to Batch History.

THEY WORK ABOUT 90% OF THE TIME. The copy is slot-by-slot from LOD0, and higher LODs sometimes have FEWER slots or slots in a different order - a lost slot offsets every slot after it, which is the exact way manual copy-paste between LOD layers goes wrong. When a fix leaves something still broken: Revert to Normal on that entity, then re-apply your rules, which writes every tier in one pass.

## Material Swap Tool - Rename Changed / Track by UID / Tag Changed

Three independent toggles that change what Apply does alongside the material swap:

Tag Changed - adds a small tag to every entity actually touched by Apply, so you can find them later in the editor by searching that tag.

Rename Changed - appends a marker to the entity's name when touched, similar idea to Tag Changed but visible directly in the name instead of needing a tag search.

Track by UID - assigns each touched entity a stable unique ID (stored as a tag) instead of relying on name+position to identify it later. This is what lets Revert to Normal and Undo find the RIGHT entity even if it's been moved or renamed since the swap - without it, tracking falls back to name/position matching, which can misfire if multiple identical entities sit near each other. Simplify for Export (see the next topic) downgrades UID-tracked history back to position-only tracking, if you ever want to stop carrying the UID tags around.

THE TAG IS WRITTEN THE FIRST TIME AN ENTITY IS CHANGED and the history is keyed to it, so: delete the tag by hand and that entity's undo and redo are orphaned (Revert to Normal still works - it needs no history); shift-drag COPIES of a tagged entity carry the SAME UID, which is then not unique, and their undo misfires until they are changed again and re-tagged; and because the log lives on disk, history survives saving and reloading the scene.

## Material Swap Tool - Revert to Normal, Undo Last Batch, Simplify for Export

Revert to Normal clears material/color changes back to an entity's default appearance for whatever's selected - independent of Batch History, this doesn't need a prior swap to have been logged. It works on entities this session never touched, including overrides saved in earlier sessions, because it reads the toolkit's reference of native materials and colors per prefab rather than any history. That makes it the reliable reset when undo gets confused - and it does occasionally: a color factor re-applied to something just colored sometimes does nothing, and an undo now and then leaves a color factor wrong. Revert, then re-apply.

Undo Last Batch reverts the most recent Apply's changes specifically (from Batch History's log), even if you've since done other things in the editor - matches by UID when Track by UID was on for that batch, otherwise by name+position.

Simplify for Export is a whole-scene cleanup: downgrades every UID-tracked history entry to position-only tracking and strips the UID tags from the scene's entities - which ends UID-based undo for them, so treat it as 'I am done iterating'. Use it once you're done iterating and don't want tracking tags left lying around in the saved scene. It never touches the original change log - always writes a new one - so nothing is lost by running it.

## Material Swap Tool - Presets: save, load, browse

Presets save the current rule list (including color factors) under a name for reuse.

Saving: type a Name and optional comma-separated Tags, then Save Preset. Culture tags are inferred automatically from the FROM materials (see the Culture Editor topic for how) and merged with whatever you typed.

Loading: Load Preset replaces your current rules with the named preset's rules. Browse Presets opens a searchable/filterable list instead of typing the exact name - filter by name, tag, or a material either side of a rule uses.

In the Browse Presets window, Overwrite mode replaces your current rules on choose; Add mode appends the preset's rules to what you already have, skipping any rule that's an exact duplicate (same from/to/color) of one already present; Merge combines by FROM material. Invert flips FROM/TO as the preset loads (independent of Invert Rules on the main panel, which flips whatever's already loaded).

Presets are plain JSON files under Documents\\Mount and Blade II Bannerlord\\MaterialSwapTool\\Presets. Older BSA .txt template files are also readable here for compatibility, but can't be deleted from this tool - only JSON presets can. Built-in presets ship with the module and can't be deleted either, only personal ones you've saved.

## Material Swap Tool - Preset Version History

Every time you Save Preset over an existing name, the OLD version is archived first, not overwritten silently - Preset Version History lets you browse and restore any prior version of a named preset.

Restore loads an old version's rules back as the CURRENT rule set in the main panel. A toggle in the history window controls whether restoring also immediately re-saves that version as the preset's current one, or just loads it into the editor for you to review/adjust before deciding to Save yourself.

Restoring does NOT itself create a new history entry - only a genuine edit-and-save does. That's deliberate: clicking through old versions to compare them would otherwise flood the history list with near-duplicate entries every time.

## Material Swap Tool - Batch History & screenshots

Every Apply (and every other logged mutating action across the mod - LOD fixes, duplicate deletion, prefab swaps, etc.) is recorded as a batch: what changed, on which entities, when. Open it from Material Swap Tool's Batch History button.

A screenshot is captured automatically with each batch. Since the game's texture loader can't decode PNGs (only its own proprietary format), thumbnails aren't embedded in the panel - instead there's a 'View Screenshot' button per entry that opens the saved PNG in your system's default image viewer.

Only the 30 most recent batches are kept - both the log entries AND their screenshot files are pruned together automatically whenever a new batch pushes the count over 30, so disk usage doesn't grow forever.

EVERY ROW HAS UNDO AND REDO, in any order. Undoing a middle entry leaves the later ones intact and still undoable; redo puts that one batch back. Undo Last Batch on the main panel is just the newest row's Undo. Both find entities by their UID tag when Track by UID was on for that batch - delete the tag and that entity drops out of the batch's undo (see 'Rename Changed / Track by UID / Tag Changed').

## Material Swap Tool - Mesh Blend (check and tuning)

Terrain mesh blend is the effect where the ground's texture creeps a little way up the base of a rock, wall or building, so the object looks set into the terrain instead of placed on top of it. The Mesh Blend panel does two things: it tells you why the effect is not showing on the entity you selected, and it lets you tune how the blend looks.

Open it with the MESH BLEND button on F8, next to Continuous Recolor. The panel stays open when you close F8. It closes on Esc, on its own Close button, and when the scene changes.

Nothing on this panel runs by itself. Every result comes from a button press, and it always works on what is selected in the editor at that moment.

WHAT MESH BLEND NEEDS. All of these at the same time, for the part of the object you are looking at:  
  1. The material uses a standard or metallic shader - in practice pbr_shading (the standard one) or pbr_metallic. Skinned (animated) meshes never blend.  
  2. Shader quality is not Low. Low switches the effect off for the whole game.  
  3. The object is stationary. Things that move or are driven by a script (doors, siege engines) usually are not.  
  4. The terrain under it has a mesh blend layer painted there. A terrain layer has a Mesh Blend tick box in its settings. The layer must not be the FIRST layer in the list: the first (base) layer never blends. The more of that layer is painted at the spot, the stronger the blend.  
  5. The base of the object is close to the ground. By default the blend reaches from 0.1 m below the terrain to about 1 m above it.

CHECK. Select the entity (the first four selected are checked per press) and press Check. You get one line per condition: OK (the condition is met), FAIL (a reason the blend is not showing) or UNKNOWN (the toolkit cannot read this from the editor - the line says what to look at by hand). The last line names the most likely cause. Check changes nothing.  
  - Shader quality: reads the graphics option. The toolkit ASSUMES the lowest setting is the one that switches the blend off.  
  - Terrain layers: lists the layers that have Mesh Blend ticked. This is read from the LAST SAVED scene file, so tick the box, save, then check again.  
  - Paint under the entity: always UNKNOWN. How much of a layer is painted at a point cannot be read. Look at the ground under the object and make sure one of the listed layers is actually painted there.  
  - Material: how many of the entity's meshes (children and all LODs included) use a shader that can blend. Meshes that cannot are listed with the reason.  
  - Stationary: shows the entity's mobility setting. Stationary reads UNKNOWN (probably fine), because the engine's own flag cannot be read. Anything else reads as a likely FAIL.  
  - Blend values: the tuning values currently on the first tunable mesh.  
  - Height: compares the entity's bounding box with the terrain height under it. This is a box test - a long object on a slope, or one with an overhanging part, can pass here and still be too high at the place you are looking at.

If nothing fails and it still does not blend: check the UNKNOWN lines by hand, then try Recalculate, then save and reload the scene. Texture format and resolution are not checked; the panel only names the blend layers' diffuse textures.

RECALCULATE runs the editor's own recalculate_mesh_blend console command for the open scene and shows what the editor answered. The toolkit looks the command up in the editor's command list first; if the editor does not list it, nothing is run and the status line says so. What it rebuilds is up to the editor, and there is no undo for it here.

TUNING writes values to the meshes of ALL selected entities, including their children and every LOD. It only touches meshes whose material uses pbr_shading, pbr_metallic or terrain_mesh_blend_shader. Other shaders (flags, bows, ropes, lightmapped materials) use the same per-mesh values for their own effects, so those meshes are skipped. A standard material with texture scaling, animated texture coordinates or tableau blending switched on is skipped for the same reason.  
  - Blend height: how far up from the ground the terrain color reaches, in meters. Default 1, allowed 0.05 to 20.  
  - Softness: where the fade-out starts inside the blend height. 0 starts it halfway up; lower gives a longer, softer fade; higher gives a harder edge. Allowed -0.5 to 0.49.  
  - Noise amount: how much a random pattern raises the top edge. Default 0; -0.5 gives a straight edge. Allowed -0.5 to 10.  
  - Noise scale: size of that pattern. Default 0; higher is finer. Allowed -15 to 200.  
ADVANCED (a toggle) shows three more:  
  - Heightmap start: how far up the blend the material's height map starts to push the terrain color back. Allowed -0.5 to 0.49.  
  - Heightmap power: how strongly it does that. Default 0; -1 switches it off. Allowed -1 to 10.  
  - Normal bend: how far up the blend the surface shading is bent toward the terrain's. Allowed -0.19 to 0.8.  
The two heightmap values only matter on materials with a separate displacement map.

HOW THE FIELDS WORK. An EMPTY field means 'leave this value as it is on each mesh' - fill in only what you want to change. The - and + buttons change the number in the field only; nothing changes in the scene until you press Apply to Selection. A comma or a dot both work as the decimal separator. Text that is not a number, or a number outside the allowed range, is refused with a message and nothing is changed.

BUTTONS:  
  - Read from Selection fills every field from the first tunable mesh of the selection. Changes nothing in the scene.  
  - Apply to Selection writes the filled-in fields. The advanced fields are written only while Advanced is ON. No confirmation.  
  - Reset to Default writes the default values (all zeros, which is a 1 m blend height) to all seven values. No confirmation.  
  - Undo Last Change puts back what the last Apply or Reset from this panel replaced. Up to 20 steps, kept until the scene is closed, even if you close the panel. It does not undo Recalculate, and it is separate from Batch History and the editor's own undo.

SAVE THE SCENE TO KEEP THE RESULT. The values are stored per mesh in the scene file.

A typical session: select a rock, press Check, fix what it reports, press Read from Selection, press + on Blend height a few times, Apply, look, repeat, then save.

LIMITS: only four entities are checked per press (tuning has no such limit); the terrain layer list is the last save, not the live scene; tuning is not recorded in Batch History. If the status line warns that Noise scale 'did not read back as written', always type a Noise scale (0 for the default) instead of leaving the field empty, and do not rely on Undo for it. Look for '\[MeshBlend\]' lines in MaterialSwapTool\\tool.log if something looks wrong.

## Backups - how they work

Before any destructive action anywhere in this mod (Apply, Simplify for Export, Scene Analyzer's fix actions, Prefab Swapper's swaps, etc.), a full backup of the scene's saved files is taken automatically - you don't need to remember to do this yourself.

Retention is PER SCENE, not global: each scene gets its own backup folder with up to 50 backups kept, tiered by age (recent ones kept densely, older ones thinned out) rather than a flat 'delete anything past #50' rule. Working across many different scenes won't cause one scene's backups to crowd out another's.

Backups live under Documents\\Mount and Blade II Bannerlord\\MaterialSwapTool\\Backups, one subfolder per scene name. Restoring one is a plain file copy of scene.xscene (and the terrain files) back into the scene's SceneObj folder; that has been done and works.

NO WARRANTY, SO KEEP YOUR OWN. This copies SAVED files on a timer - it is a safety net, not a versioning system. Keep your own backups as well, and rotate the scene name every few hours of work (scene_A, scene_B, scene_C): each name gets its own backup folder, so a corrupted file never takes its whole history with it.

ONE SYSTEM FOR ALL TOOLS: every tool routes through this single backup system - one timer, one Backups folder (the path above), one set of F9 settings. (Older PrefabSwapperTool\\Backups and PrefabCreatorTool\\Backups folders are frozen history from before the consolidation - see Technical Docs.) A backup (and its 'avoid Save' warning) is skipped whenever the scene's files on disk are identical to the newest existing backup - including before an apply, where the newest backup already IS the pre-apply marker. Only a manual Backup Now always copies.

## Backups (F9) - the panel, settings and no-change skip

F9 opens the Backups panel.

WHAT IT SHOWS: how old the newest backup for the open scene is, colour-graded green/orange/red by age - the failure this panel exists to prevent is not noticing that backups stopped. Below that, the verified outcome of the last backup, because the copy runs asynchronously and a queued path is not proof that anything landed.

TWO SWITCHES, DELIBERATELY SEPARATE. 'Backups: ON/OFF' is the master. 'Timer: ON/OFF' is the interval timer only. They carry different risk: the timer copies files in the background whenever it fires, while a before-apply backup happens on an action you just took. If background copying is ever suspect, switch off the timer and KEEP before-apply. One combined switch could not express that.

SETTINGS: interval in minutes (1-120), how many to keep per scene (1-500), and a custom location. These persist to backup_settings.json and take effect immediately.

NO-CHANGE SKIP. An automatic backup compares size and last-write time of scene.xscene, terrain.bin and terrain_ed.bin against the newest existing backup and skips when nothing moved, so leaving the editor idle no longer burns through retention. Before-apply backups NEVER skip, and any error in the comparison falls through to backing up. Look for 'Backup skipped (auto-4min)' in tool.log.

BACKUP TOOL DATA is manual-only by design: presets, palettes, categories, cultures and the interior whitelist are things you edit deliberately, not scene state that drifts, so they are never copied on a timer.

WHAT A BACKUP CONTAINS: the SAVED files on disk. It does not save the scene for you and it does not cover navmesh or flora. Anything changed but not saved is not in it - which is exactly what the 15-minute no-save warning is for.

FOLDER SIZE. Under the backup count is what the whole Backups folder costs on disk - scene backups, the manual Tool Data copies, anything else in there - and how much room is left on that drive. Shown separately from the per-scene figure because retention ('keep per scene') only ever prunes scene backups: the scene number can sit flat while Tool Data copies keep accumulating. Refresh re-measures it.

## Backups - Notification settings

F9 -\> 'Notifications...' opens a flyout with two switches.

BACKUP WARNINGS: the on-screen messages for 'backup saving in the background', 'backup did NOT complete' and 'backup FAILED'.

SAVE REMINDERS: the 15-minute no-save warning and the post-apply 'save the scene' nudge.

They sit behind a flyout on purpose. Switching one off makes the tool quieter about things going wrong, so the cost of hitting one by accident is that a real problem stops announcing itself. Turning one OFF asks for confirmation and spells out what stops appearing, and the dialog's buttons are 'Turn off' and 'Keep them on' rather than OK/Cancel so a reflexive click lands on the safe one. Turning one back ON is never confirmed - restoring a warning is not the risky direction.

These silence the POPUP only. Every one of those messages still goes to tool.log as '\[BackupWarning\]' or '\[SaveReminder\]'. A backup that failed with no popup AND no record would leave nothing to find later, which defeats the point of having backups.

The F9 button itself reads 'Notifications (1 OFF)...' in red while anything is silenced - silencing a warning should not also hide the fact that you silenced it.

## Selecting in the editor (why it is delayed)

Several buttons put things INTO your editor selection rather than only counting them: 'Select Rule Matches in Editor' and 'Select by Material' on F8, the Select buttons on F7, and the automatic selection after Preview / Dry Run.

The selection appears a fraction of a second AFTER the click - that is deliberate, not lag: the click that pressed the button also reaches the editor underneath, so the selection is queued and applied once the editor has finished with that click. (Full story: Technical Docs on F9, 'Selection timing'.)

The previous selection is cleared first, and it is cleared from the EDITOR'S own list rather than from the entities we happened to scan - so anything selected outside the scope you searched is cleared too, and results never pile onto what was already selected.

Preview and Dry Run select their matches as well, with one deliberate exception: MANUAL mode. There your selection IS the input, so re-selecting the matched subset would feed a narrower input into the next run - press Preview twice and the scope would silently shrink each time. It says so in the status line instead of quietly doing nothing.

If a selection ever seems not to take, tool.log records what the editor actually confirmed: look for '\[SelectInEditor\] applied: N/M confirmed selected by MBEditor.'

## Preview vs Dry Run, the results flyout and Go buttons

Dry Run and Preview answer different questions - they are no longer two ways of asking the same one.

DRY RUN gives counts: how many entities, how many material slots, how many entity-wide colors would change. Nothing is written.

PREVIEW opens the results flyout and lists WHICH entities would change and WHERE they are: one line per entity (a building changing five slots is one line, not five), with its world position and the actual material changes on that line.

GO BUTTONS. Any line that prints world coordinates gets a 'Go' button. It moves the editor camera there AND selects what is there - the same pair of things that double-clicking an entry in the editor's own scene list does. Selection resolves to the NEAREST entity within 5cm of the printed position rather than the first one found, because several entities can sit inside that tolerance and the closest is the one whose coordinates got printed. If nothing is that close, the camera still moves and the footer says so instead of selecting something arbitrary.

Go buttons show up on any report containing coordinates, including the Scene Analyzer's out-of-bounds list - the flyout recognises the coordinate format itself rather than each report having to opt in. Header and summary lines carry no coordinates and get no button.

SHOW FIRST N. The flyout lists 200 entities by default; the box at the bottom changes that (1 to 5000) and re-renders in place. It does NOT re-run the scan - the already-computed result is reused, so the list can never drift from what the header claims. The ceiling exists because GauntletUI builds real widgets per row and a huge list will stall it.

## Set Input Entity (A) - Infer Material / Infer Color

'Set Input Entity (A)' and the two Infer buttons turn example prefabs into a RULE SET rather than applying colors directly. The point is to capture what you did to one prefab by hand and replay it across everything else.

SET INPUT ENTITY (A): select exactly one entity, click it. That is the reference.

INFER MATERIAL FROM A (matching prefab): pairs A against your current selection by walking both in the same order and matching on entity NAME, then writes one rule for every slot where the material differs - 'A used this, B uses that'. Built for the case where you overrode a five-entity column by hand and want that same conversion applied everywhere else. When the two sides do not line up (different entity counts, or a name mismatch at some index) it says so in the status rather than silently pairing the wrong things: the rules it produced are probably misaligned and worth reading before you Apply.

INFER COLOR FROM A (matching material): instead of pairing entities, this groups by MATERIAL. For each material on A it records the color factor A carries and emits a rule applying that color to that material wherever it appears. Use this when the thing worth reproducing is a tint per material, not a material substitution.

Both write into the normal Rules list, so you can read, edit, invert or delete individual rows before applying, and save the result as a preset. Neither touches the scene by itself.

White (0xFFFFFFFF) is skipped when inferring colors: it is this tool's identity/no-tint value, so a white slot means 'untinted' rather than 'tinted white', and emitting a rule for it would paint white over things deliberately left alone.

## Import / Export - where everything goes

Everything shareable exports to a folder you can zip and send. Import never overwrites what you already have unless you say so - a name clash keeps YOUR copy and reports it.

MATERIAL SWAP (F8) presets: MaterialSwapTool\\Exports  
CONTINUOUS RECOLOR palettes: MaterialSwapTool\\Exports\\Palettes  
MATERIAL CATEGORIES (Category Editor): MaterialSwapTool\\Exports\\Categories  
PILE RECIPES: PrefabCreatorTool\\Exports\\PileRecipes

Categories import differently from everything else: they are ONE dictionary, not a collection of named items, so a whole-file replace would throw away your local edits. Import MERGES instead - new categories are added, existing ones gain any patterns they were missing, and nothing is ever removed. Deleting patterns stays a Category Editor job.

Palettes and recipes get their own subfolders on purpose: a preset, a palette and a recipe are all 'a .json with a Name' and a folder scan could not otherwise tell them apart, so an import of one would happily swallow the others.

Pile recipes live under PrefabCreatorTool rather than joining the Material Swap exports because a recipe belongs to the Prefab Creator - otherwise 'zip my Exports folder and send it' would mean different things depending on which panel you asked.

Imports are validated rather than trusted: a file that parses but carries nothing usable (a palette with no category colours, a recipe with no prefab names) is refused and reported, because importing it would produce something that loads cleanly and then does nothing.

Each panel also has an Open Folder button, since there is no file dialog available inside the editor's UI.

## Clearing rules and text fields (Ctrl/Shift+Backspace)

CTRL+BACKSPACE or SHIFT+BACKSPACE clears the whole text field you are currently typing in - any field, in any panel of the toolkit, not just the rule rows. Both modifiers work: Ctrl+Backspace already means "delete previous word" in most text fields and muscle memory splits between the two, so neither is the wrong guess.

CAMERA LOCK WHILE TYPING: while a toolkit text field has focus, WASD and the other camera keys do not move the viewport - the panel owns the keyboard until you click outside it.

This exists instead of a pair of clear buttons on every rule row. A rule row already carries from, to, colour, invert and delete; two more per row would be four more widgets on every row of a list that can run to hundreds, and a shortcut covers every field in the toolkit rather than only the ones that got buttons.

WHOLE-LIST CLEARS, on the Material Swap panel:  
  Clear All Rules - removes the rows entirely.  
  Clear All Input (FROM) - keeps the rows, blanks the left column.  
  Clear All Output (TO) - keeps the rows, blanks the right column.

Clearing the TO side is the useful one: it leaves exactly the blank-rule state (FROM set, TO empty) that Fill Rules From Entity and Fill In Overrides consume, so a preset can be stripped back to its input list and re-pointed at a different prefab without retyping every FROM material.

All three whole-list clears confirm first, and none of them touch presets already saved to disk. There is no undo for the rules list itself - EditUndo covers scene entities, not panel state - which is why they ask.

## Keyboard shortcuts - Isolate, Repeat Last, and the F9 switches

Optional keyboard shortcuts, all switchable from F9 -\> Shortcuts. All are modifier combos rather than bare letters, because the editor owns most single keys.

CTRL/SHIFT+BACKSPACE - clears the text field you are typing in, in any panel.

SHIFT+O (Ctrl NOT held) - ISOLATE. Hides everything except the selection; press again to restore. (This exact combo avoids two native-editor key collisions - see Technical Docs.)  
The restore is the part that matters: it does NOT simply make everything visible. A scene routinely has things hidden on purpose, and blanket-unhiding would silently undo that with no way to tell what had been deliberate. Every entity's previous visibility is recorded on isolate and written back verbatim, so anything already hidden stays hidden. Selected entities keep their children (hiding a building's own meshes would isolate it into invisibility) and their parents (an entity under a hidden parent is hidden regardless of its own flag). Visibility only - nothing moves or is deleted, which is why it needs no undo step: the restore IS the undo, and it is exact.  
SURVIVES SAVES, RELOADS AND TEST MODE. Every entity Isolate hides is also tagged 'mst_isolated', and tags are saved with the scene. So if you save while isolated and reload, or go into test mode and back, the toolkit re-finds the tagged entities, announces that Isolate is still active, and Shift+O restores them exactly as before. Saving while isolated also raises a warning, because the hidden state is then IN THE FILE - restore and save again before the scene goes anywhere else. Entities that were already hidden before you isolated never get the tag and are never touched.

SHIFT+R - REPEAT LAST TRANSFORM on the current selection (with Ctrl NOT held; Ctrl+Shift+R is left alone).  
This is the sharp one. It replays an action you may have taken minutes ago onto a selection that is by definition different from the one it was recorded against; aim it at the wrong selection and it quietly transforms the wrong objects. Three things blunt it: the modifier combo, the F9 switch, and an undo step taken BEFORE it acts, so a wrong repeat is one Undo away rather than something to find by eye.

What gets recorded: rotations, moves, and shift-drag copy+moves. Repeating a copy+move clones again on purpose - the copy is the point of that gesture - and the new copies become the selection, so pressing again steps along instead of stacking copies in place. Mirror and Distribute are NOT recorded: repeating those would only ever pile up more geometry. Scale is never repeated.

KNOWN QUIRKS: a copy made by Shift+R can be odd to select or operate on until the scene is SAVED - that is the engine's click registry, not the copy (see Technical Docs, 'Live-reference swaps'); and the repeat occasionally comes out reversed on X or Y (never Z), undiagnosed - one Undo away.

CTRL+SHIFT+K - SPAWN VISUAL PREVIEW. Stands a stone stand-in figure on every multiplayer spawn visual point (entities tagged sp_visual_0..5) and puts the editor camera where the game's camera sits on the class-select screen. The game only ever looks from point 0 - you are always on point 0 and points 1-5 are your teammates - so the camera is always in front of point 0, 1.25 m plus your combat camera distance setting away, looking back at it. If the scene has side-specific points (sp_visual_attacker_N / sp_visual_defender_N), pressing again steps through plain, attacker and defender line-ups; one more press turns it off. With no points in the scene it previews on the selected entity. The view is turned with a short right-mouse drag the tool sends itself, so leave the mouse alone for a moment (Esc stops it). The figures are never saved into the scene. CTRL+SHIFT+ALT+K removes them.

CTRL+SHIFT+P - SELECT WHOLE PREFAB. Promotes the selection to its top-level prefab root(s). Composite prefabs keep their visible meshes on CHILD entities, so a viewport click often lands on a column or a wall segment when the whole building is what you meant - press this and the selection walks up to the top-level parent of every selected part, deduplicated. Works on generated piles and distributions too (the pieces' root is the group anchor), and does nothing to an entity that is already top-level. Selection only, nothing in the scene changes; the same action is on F7 as 'Select Whole Prefab' for when the hotkey is off. Like every select-in-editor feature, the new selection lands a couple of ticks after the press - that is the deliberate deferred-selection delay, not lag.

CTRL+NUMPAD+ - GROW SELECTION BY PROXIMITY. Opens a small live panel: everything whose ORIGIN sits within the radius of any originally-selected entity's origin joins the selection. THE PLUS/MINUS PAIRS AND THE ARROW PAIR ARE INTERCHANGEABLE - either +, and Up all grow; either -, and Down all shrink - so whichever keys your hand is already near do the same job. The modifier picks the step size: plain 1, Shift 5 (crossing open ground), Ctrl 0.25 (picking apart a cluttered corner). Typing a number on the number row sets an exact radius instead. Enter applies, Esc puts the original selection back. THE OPENER IS NUMPAD-ONLY on purpose: the number-row Ctrl+Equals / Ctrl+Minus / Ctrl+0 are the panel-size keys, so the numpad belongs to Grow and the number row to scaling - no key means two things. While this panel is open the panel-size keys are ignored entirely; resize it from any other panel.

THE RADIUS IS ALWAYS MEASURED FROM THE SELECTION YOU STARTED WITH, never from the last result. That is what makes shrinking exact rather than a guess: 5 -\> 10 -\> 5 lands on precisely the selection you had at 5, and radius 0 is what you began with. Growing the previous result instead would not round-trip, and 'erode' has no sane meaning in a dense scene - practically everything selected is within a few metres of something unselected, so a literal erode would clear almost the whole selection on the first press. Ctrl+Numpad- on its own therefore says there is nothing to shrink yet rather than doing something arbitrary.

ON COST, since this is the one feature here that searches the whole scene: the arithmetic is never the problem, the managed/native boundary is. Every entity's origin is read ONCE into a plain array when the panel opens, cached for ten seconds, and every radius change after that is pure float maths over that array with a bounding-box pre-filter - no engine calls at all. That is why the radius can be held down and watched live on a 10,000-entity scene. The result is capped at 2000 entities as a backstop against a typo'd radius selecting a whole map.

Switching Isolate off while a scene is isolated restores it first, rather than stranding a hidden scene with no key left to bring it back.

CTRL+ALT+0, or CTRL+SHIFT+NUMPAD 0 - CENTRE ALL OPEN PANELS. Every toolkit panel on screen jumps to the middle of the screen, stacked, and that position is saved exactly as if you had dragged it there. For the day a panel ends up off the edge with its drag handle out of reach. Panels that were closed at the time keep their positions. Works whether or not a panel has focus; not switchable. Ctrl+Shift+0 on the number row is accepted too, but Windows reserves that combo for input-language switching and swallows it on a default install - hence the two alternatives. Ctrl+0 on its own is still the panel-SIZE reset.

NOT PRESENT, DELIBERATELY: the F5-F9 panel keys. Letting you disable the key that opens a panel, from inside that panel, is a way to lock yourself out. tool_toggles.txt switches whole tools off instead, before startup.

NATIVE CURSOR (not a key, but it lives on the same flyout). Every toolkit panel is a Gauntlet layer, and by default a Gauntlet layer asks the engine for a visible mouse - which in the editor means the engine swaps its own oversized game cursor in over the normal Windows arrow the moment any panel opens. With this ON (the default) panels open without that request, so the editor keeps its Windows cursor; clicks, hover, focus and the wheel are routed exactly as before, because none of that depends on the visibility flag. Switching it applies to every open panel immediately. If the cursor ever disappears with a panel open, switch it OFF to get the old engine cursor back.

TOOLTIPS (also not a key, same flyout). 'Tooltips: ON/OFF' turns the hover tooltips on or off for every toolkit panel at once. ON is the default. See 'Tooltips'.

PANEL SIZE (Ctrl+Minus / Ctrl+Equals / Ctrl+0) has its own topic: 'Panel size and position'.

## Numeric transform - drag, then type a number

DRAG THE GIZMO, THEN TYPE A NUMBER. Move or rotate something the normal way - during the drag or within 30 seconds of releasing, type a digit and a numeric panel takes over. Enter commits, Esc puts everything back to where it was BEFORE the drag. Ctrl+Shift+T opens the same panel cold, without a drag. Switchable from F9 -\> Shortcuts.

ONE AXIS AT A TIME, MEASURED FROM WHERE THE DRAG STARTED. A typed value replaces only the component on the chosen axis; whatever the drag did on the other axes is kept (so a diagonal G-drag plus a typed X value keeps its Y offset). The reference point stays the pre-drag position, so you never see a negative number until you have gone back past where you began. Until you type, the entities hold the full drag; right-click returns to the full drag, not to zero; Esc returns to pre-drag.

WAIT FOR THE READOUT. The watcher that detects a drag runs at a low rate on purpose (it would otherwise cost frames on a busy scene), so the numeric readout appears a moment after a shift-click copy. A digit typed before it appears goes to the editor and usually deselects - wait for the readout, then type.

The editor's own Alt+W / Alt+L switch the GIZMO between world and local; the panel's Local toggle (L, or the axes button) is separate and is what gives an exact offset along a rotated entity's own axis - the one thing eyeballing the red readout cannot.

CONTROLS: R/G switch rotate/move if the detected mode is wrong; X/Z switch axis and C selects the Y axis (Z/X/C mirrors the editor's own rotate keys); L toggles World vs Local axes (Local = the first captured entity's own basis); the range button cycles the move slider between 5 and 500 units - typed values may always exceed the slider; Ctrl+V pastes the first number found in the clipboard. Rotation accepts up to +/-360.

Typing outside the takeover window leaves digits alone; left-clicking the readout dismisses it. Selections over 64 entities are skipped. Clicking a DIFFERENT entity while the panel is open commits the pending value and closes - a box-selection commits once, when the mouse is released against the finished selection.

WHY DESELECTION DOES NOT BREAK IT: the entities are captured as references when the panel opens, so the editor can drop the selection (typing usually deselects) and the transform still lands on the right things.

SHIFT-DRAG (DUPLICATE). A shift-drag copies and moves in one gesture; typing right after acts on the COPIES, from where they started. Shift+R replays COPY AND MOVE - replaying only the move would silently drop the copy, which is the point of the gesture - and the new copies become the selection so pressing again steps along. Copies are faithful (per-mesh materials and colours carried over); an entity with no prefab name behind it, or a copy whose meshes don't line up with its source, is reported rather than faked.

(How the takeover detects drags without any editor API, and the design history: Technical Docs on F9, 'Numeric transform'.)

## Tooltips - hover a button to see what it does

Rest the mouse on a toolkit button for about half a second and a small box says what the button does: what it acts on (your selection, the rules list, the whole scene, files on disk), whether it asks before acting, and whether it can be undone. Every panel has them - F5 to F9 and their fly-outs.

The tooltip goes away when you move off the button or click it. After a click it stays away until the mouse moves to another button.

Some text fields have a tooltip too: hover the dark box around the field.

Tooltips follow the panel size you set with Ctrl+Minus / Ctrl+Equals, and move to the other side of the mouse near the right and bottom screen edges.

They never take a click or a keystroke. They are drawn on their own layer that ignores all input.

TO SWITCH THEM OFF: F9 -\> Shortcuts -\> 'Tooltips: ON/OFF'. It applies to every panel at once and the setting is saved.

If no tooltip ever appears while the switch is ON, look for '\[Hints\]' lines in MaterialSwapTool\\tool.log.

## Unsaved changes - Discard changes / Keep editing

The Interior Whitelist, the Category Editor and the Culture Editor only write your edits when you press Save. If you press Close or Esc on one of them with edits that have not been saved, the toolkit asks first:

  DISCARD CHANGES - closes the panel and drops the edits.  
  KEEP EDITING - leaves the panel open so you can press Save.

There is no question when nothing changed. Panels that are closed FOR you - their parent panel closing, or a scene switch - still close at once, without asking.

There is no 'save and close' button on purpose: if the save failed, the panel would close anyway.

DELETE INTERIORS (F7) refuses to run while the Interior Whitelist panel is open with unsaved edits. It acts on the SAVED list, not on what the panel shows, so it tells you to press Save there (or close the panel and discard the edits) first. See 'Delete Interiors & the protected whitelist'.

## Panel size and position - resize, drag, center

PANEL SIZE: ONE SIZE FOR EVERY PANEL. With any toolkit panel focused (click it first):  
  Ctrl+Minus - smaller, 10% per press.  
  Ctrl+Equals (the unshifted + key) - bigger, 10% per press.  
  Ctrl+0 - back to the default, 80%.

  - Number row only. The numpad belongs to Grow Selection (Ctrl+Numpad+), so Ctrl+Numpad keys never resize a panel.  
  - Range 50% to 150%. Panels open at 80% until you change it.  
  - Applies everywhere, live: a change made in one panel resizes every panel that is already open and every panel you open later.  
  - Remembered between sessions in MaterialSwapTool\\PanelScales.json (a single number). A hand-edited value outside 50-150% is put back into range. Delete the file to return to the default.  
  - Not inside Grow Selection: while that panel is open its own keys step the radius and the size keys are ignored. Resize from any other panel.  
  - Shift must be up. Ctrl+Shift+0 is the center key below, not a size reset.

PANEL POSITION: DRAG, SAVED PER PANEL. Drag any panel by its title row. Where you drop it is saved for that panel and restored the next time it opens. The positions are kept in a PanelPositions.json per tool folder (MaterialSwapTool, PrefabSwapperTool, PrefabCreatorTool) under Documents\\Mount and Blade II Bannerlord.

A panel is never left fully off-screen: its center is kept at least 150 pixels inside the screen edge. This matters after a resize - a panel that grew could otherwise open with its title row and Close button out of reach.

CENTER ALL OPEN PANELS: Ctrl+Alt+0, or Ctrl+Shift+Numpad 0, moves every open toolkit panel to the middle of the screen and saves that as its position. Panels that are closed at the time keep their saved positions. See 'Keyboard shortcuts' for the details of that key.

## Flora Swap Tool - RETIRED (F9 is now Backups)

RETIRED - potential future feature. F9 now opens the BACKUPS panel; Flora Swap no longer has a hotkey at all. It previously lived on F9 and opened a placeholder instead of the real tool. Description below is preserved for when/if it comes back.

F9, entirely separate identity from Material Swap Tool (F8) - same underlying material-swap mechanism (rules, selection modes, dry run/apply), just branded and hotkeyed for flora props specifically, with its own panel so it reads as obviously a flora tool.

IMPORTANT - what this does NOT do: it does not edit terrain flora LAYERS (the density/species painting that determines what grass/bushes/trees the engine scatters across the ground procedurally). That data lives in the terrain system's binary layer format, and the live scripting API only exposes two read-only diagnostic counters for it - Scene.GetFloraInstanceCount() and Scene.GetFloraRendererTextureUsage() - with no method to enumerate individual flora instances, read which layer/species is painted where, or write new layer data. Confirmed by reflecting the shipped engine DLL directly: there is no GetFloraInstance/GetFloraLayer/SetFloraLayer-shaped API at all, unlike terrain height and physics-material data which DO have several read methods. This is a hard engine-side limitation, not something this mod chose not to build.

What Flora Swap Tool DOES do: swap the MATERIAL on individually-PLACED flora game_entity props (a placed tree/bush prefab instance sitting in the scene's entity list, not a terrain-layer-scattered instance) - the same live per-mesh material/color mechanism used everywhere else in this mod.

## Continuous Recolor - Overview & arming

A different workflow from Material Swap Tool's rule-based Apply: instead of swapping materials by name, Continuous Recolor tints whatever's currently selected based on which MATERIAL CATEGORY each mesh slot's material classifies into (see the Category Editor topic for how categories work), and stays armed - every new selection you make while armed gets recolored immediately, no repeated Apply clicks needed.

Toggle one or more categories ON, set a color per row, then either:  
  ARM - the continuous paintbrush: every new selection you make while armed recolors on the spot. Click Arm/Disarm again to stop.  
  APPLY COLORS - a one-shot: recolors the CURRENT selection once, armed or not. Use it when you don't want the brush following you around.

Uses Mesh.Color - a real per-INDIVIDUAL-mesh-slot tint. Because it's per-slot, a building with mixed materials (stone AND timber-frame in the same object) can have just its timber-frame slots recolored without touching the stone ones - there is no 'mixed materials, refuse to recolor' restriction.

A typed hex color is converted from sRGB to the linear form the engine stores, so what you type is what you see (see 'Color factor (2 kinds)').

Edit Categories opens the Category Editor directly from this panel.

## Continuous Recolor - Palettes (multi-category presets)

Each category row has its OWN color box - toggle several categories on, give each a different color, and one pass applies all of them together. The 'Fill Color' box at the bottom bulk-fills every currently-ON row with one color, for when a single shared color is all you need.

Palettes let you save/load a whole multi-category color scheme at once. Toggle the categories and colors you want, type a name, click Save. Saved palettes appear in the list below - clicking one LOADS it, which fully replaces the current arm configuration: every category in the saved palette is switched on with its saved color, and every category NOT in it is switched off (not a merge with whatever was already toggled).

Palettes are plain JSON files under Documents\\Mount and Blade II Bannerlord\\MaterialSwapTool\\Palettes. The shipped ones: CC74 Battle and CC76 Battle (from those maps), European (drawn from Craglow) and Italian (drawn from Terra Volus).

A color with the wrong number of hex digits is refused rather than guessed - copy the length of a working value.

## Continuous Recolor - Get Input from Selection & seeded sampling

GET INPUT FROM SELECTION on Continuous Recolor is the counterpart to the Material Swap tool's 'Get Input Rules from Selection'. This tool has no rules - its inputs are which categories are switched on and what color each carries - so the analogue is: switch on the categories present on what you selected, and preload each one's color from what is already painted there.

MULTIPLE CATEGORIES PER MATERIAL IS EXPECTED. A material can classify into several categories at once (stone_wall_a is both 'stone' and 'wall') and all of them are switched on. That widens what you can seed without changing what gets painted: at apply time the overlap is already resolved deterministically - the first armed category in category order wins for any given slot.

SEEDED RANDOMISATION. A category routinely carries several different colors across one selection (three stone materials, three tints). Always picking the most common one would make this button return the same answer forever, which is useless for exploring a palette. Each press advances a SEED and draws a different combination, so pressing it four times gives four coherent sets rather than four copies of one.

The draw is uniform over DISTINCT colors, not weighted by how many slots use each - weighting would keep returning the dominant tint and defeat re-rolling. Categories are walked in sorted order rather than dictionary order, so one seed always reproduces exactly one set.

THE SEED BOX shows the seed just used and can be typed back in to reproduce a set you liked. Leave it alone and each press moves to the next one.

White is skipped (identity/no-tint), so untinted slots never become a seeded 'color'. Materials matching NO category are counted and reported - that number is your category coverage gap, and the ones worth adding in the Category Editor.

Nothing is painted by this button. It fills in the toggles and colors; click Apply Colors when you like what you see.

## Category Editor

Material categories group related material names together (e.g. 'stone', 'timberframe', 'thatch') so Continuous Recolor and other category-aware features can act on 'everything stone-like' instead of needing an exact material name.

Include/Exclude are comma-separated SUBSTRINGS, matched case-insensitively against the material name - not exact names, not regex. A material counts as this category if its name contains any Include substring AND doesn't contain any Exclude substring. Exclude is for carving out false positives (e.g. a category matching 'wall' that needs to exclude 'drywall_interior' specifically).

Test Material at the bottom lets you type a real material name and see which of the CURRENT (unsaved) rows above would match it - check an edit does what you expect before committing with Save.

+ New Category adds a blank row; Delete removes one. Categories are stored the same editable-override way as everything else: a shipped default under the module's own ReferenceData folder, superseded once you Save (which writes to your Documents folder and always wins after that).

EXPORT ALL / IMPORT (MERGE) / OPEN FOLDER move category definitions through MaterialSwapTool\\Exports\\Categories. Export writes the SAVED categories, not unsaved rows on screen. Import merges rather than replaces - new categories added, existing ones gain missing patterns, nothing removed - and refreshes the rows, so Save any on-screen edits you care about first. See 'Import / Export - where everything goes'.

CLOSING WITH UNSAVED EDITS: Close or Esc asks 'Discard changes' or 'Keep editing' when the rows differ from what was last loaded or saved - see 'Unsaved changes'.

## Culture Editor

Two different lists per culture, used for two different purposes - don't confuse them.

Unique: strict substring PATTERNS used for CULTURE INFERENCE - if a rule's FROM material contains one of these, that rule (and any preset built from it) gets tagged with this culture automatically. Kept deliberately narrow (e.g. Vlandia's real architecture materials mostly have NO culture branding at all - stone_wall_11, planks_5 - the same generic names other cultures' buildings use - so Vlandia's Unique list leans on a handful of names that genuinely are Vlandia-specific instead).

Common: EXACT material names (not patterns) empirically seen on that culture's real architecture prefabs, including ones shared with other cultures. Not used for inference - used by the Culture Preset Generator's 'stub' button to scaffold a starter preset: 'these are the materials real buildings of this culture actually use, go fill in what they become.'

Common is shown COLLAPSED by default (a count + Edit button) rather than as a live text box - a real culture's Common list runs 60-145+ entries, too much to render live for every culture at once. Click Edit on a row to expand just that one culture's list, Done to collapse it back.

+ New Culture adds a brand new culture, not limited to the 6 built-in ones - useful for a custom-culture mod's own architecture set.

CLOSING WITH UNSAVED EDITS: Close or Esc asks 'Discard changes' or 'Keep editing' when the rows differ from what was last loaded or saved - see 'Unsaved changes'.

## Culture Preset Generator

Two separate features in one panel, opened from Material Swap Tool.

1) Bridge generator (top section): pick a FROM and a TO culture by clicking a built-in preset name from the list (alternates filling From then To on each click - the boxes stay directly typeable too), then Generate. This finds the two chosen presets' shared Empire-source materials (most built-in presets are Empire-to-CultureX swaps) and chains them into a new direct FromCulture-to-ToCulture preset, saved under Personal in Browse Presets. When the two share no Empire-source material, a second pass matches by CATEGORY ROLE instead (wall to wall, roof to roof - role categories outrank material-type ones). A material that bridges to nothing in either pass is dropped and logged, and the usual cause is a missing category: timber frame only started bridging once it was categorised as a wall as well as timber. Expect alpha-tested materials to produce the ugliest results; remove them from the culture's lists if they bother you.

2) Stub generator (culture list below): click a culture name to generate a blank starter preset from that culture's Common material list (see Culture Editor) - one blank 'material -\> ' rule per material real buildings of that culture use, ready for you to fill in the -\> targets by hand. Useful for a culture with no built-in preset yet, or a more complete starting point than the hand-authored ones cover.

Edit Cultures opens the Culture Editor directly from this panel; Edit Categories opens the Category Editor - bridge generation matches materials by CATEGORY role, so a material that bridges to nothing usually needs a category tweak (the generator logs every material it drops, with the reason, as \[CultureGen\] in tool.log).

## Scene Analyzer (F7) - Overview

F7, a separate tool from material swapping entirely - scene-wide diagnostics and fixes ported from the community BannerlordSceneAnalyzer PowerShell project (with Skirmish and Editor-Spawn checks specifically credited to Gotha's BL_AddTestScene mod, which is where that logic was originally sourced from).

Every check runs against the LIVE scene via the editor's GameEntity/Scene API, not the saved scene.xscene file on disk - so it reflects whatever you've changed in the editor even before saving, and any fix action applies instantly with no 'reload the scene' step. The one exception is references.txt sanity, which reads an auxiliary file alongside the scene by nature (it's not entity data at all).

Full Scene Scan runs every check below at once and opens the combined results in a preview list. Battle/Skirmish/Siege buttons run just that mode's own requirement checks. Fix actions are separate, confirm-gated buttons - see the Fix Actions topic.

THREE READ-ONLY FLY-OUTS open from the bottom row, next to Close: SCENE DIFF (compares the saved scene file with a backup - the one F7 feature that reads SAVED files, so unsaved changes are not in it), STATISTICS (totals, Most-Used Prefabs, Heaviest Meshes) and LIGHTS (the light list). Statistics and Lights are tabs of one panel. Each has its own topic below.

## Scene Analyzer - Full Scan: what each check looks for

What Full Scene Scan checks for (each becomes its own section in the results):

TWO LOAD-CRASH CHECKS RUN FIRST:  
Destructible Reference Tags (server load crash) - any entity with a destructible script whose Reference Entity Tag is set, but which has no DIRECT child carrying that tag. The dedicated server aborts while loading such a scene. The case that found it: merlons whose debris_holder child had been deleted. It applies to any destructible (walls, gates, barricades), not only merlons. Fix: 'Fix Destructible Refs'.  
Live merchant_stand_market Prefab (client load crash) - every entity that is still a LIVE prefab link to merchant_stand_market. Saved that way it crashes multiplayer clients on map load; the server loads it fine, so a server-only test does not catch it. A copy whose prefab link is broken loads. The four other merchant stands from the same prefab file (mix, weapon, pottery, armor) are untested and only raise a warning. Fix: 'Unparent Stands'.

THE REST:  
Bugged Physics Shapes - entities matching a curated list of known-problematic collision shapes.  
Misleading Physics - entities that visually look like they have gaps/openings but whose collision is actually solid (players get stuck expecting to walk through).  
Duplicate / Overlapping Entities - top-level entities of the same type sitting at the exact same position and rotation (see the Fix Actions topic for why this is restricted to top-level entities specifically).  
LOD Substitution Recommendations - entities matching a curated 'this LOD variant has a known-better replacement' list.  
Known Bad / Early-Popping LODs - entities on a curated list of LODs that pop to a noticeably worse state too early at normal viewing distance.  
Non-Uniform Scale on Physics Entities - an entity (or a direct child of it) with a body flag set, scaled unevenly across axes (e.g. 1.0/1.0/1.5) - physics behaviour under non-uniform scale is undefined in this engine.  
Sittable / Animation-Interact Prefabs - entities with a sit/interact-triggering script (on themselves or a child), flagged so you can verify that's intentional for the game mode you're building for.  
map_ Prefix Entities - entities named with the map_ prefix (world-map assets), usually fine but worth a look if they ended up in a non-map scene.  
Interior Entities - entities with 'interior' in the name, cross-referenced against a curated known-good/verify list.  
Walk / Barrier Volumes - reports how many walk_volume/barrier_volume entities exist (used by AI pathing in Skirmish/Siege) - zero of either isn't necessarily wrong, but worth knowing.  
Entities Outside border_soft Boundary - computes a 2D convex hull from all border_soft entity positions, expands it by a 10-unit margin, and flags anything (other than border/spawn/camera/envmap entities themselves) sitting outside it.  
General MP - spawn_visual (missing this WILL crash team-select), mp_camera_start_pos, envmap_prop reflection capture, and flee_line (flagged as a legacy check only - it's been non-functional since the War Sails 1.3 patch).  
Climbable Civilian Ladders - civilian ladder entities with a skeleton or the Ladder body flag, which crash the game if touched in Battle/Skirmish/TDM (Siege is exempt).  
Editor Playtest Spawns - entities tagged sp_play or spawnpoint_player, needed to playtest in the editor at all.  
references.txt Sanity - checks the scene folder's references.txt entry count against its own declared header count.

## Scene Analyzer - Battle / Skirmish / Siege mode checks

Battle checks: attacker/defender spawn zones (sergeant_spawn / skirmish_start_spawn / mp_spawnpoint_attacker-defender), warns if a spawn container uses a non-standard name (the actual spawn controller only recognizes 'skirmish_start_spawn' after warmup), the three sergeant capture flags, and border_soft count.

Skirmish checks (ported from Gotha's BL_AddTestScene): defender/attacker starting spawn zones and their 'starting'/'spawn_zone' tags, respawn zone counts against the documented 'up to 3 per side' guidance, the three capture flags, border_soft presence, and - importantly - flags any Siege-only destructible entity (rock piles, pot piles, arrow barrels, or anything with a StonePile/DestructibleComponent script) present in a non-Siege scene, since those crash Skirmish/other non-Siege modes on touch.

Siege checks: sp_zone_0 through sp_zone_6 tags (0 and 6 specifically required, missing either WILL crash the server), duplicate zone tags across multiple entities, all seven capture flags, mp_spawnpoint presence, WallSegment script entities and their broken_child/solid_child setup, outer_gate/inner_gate tags and CastleGate script, and spawner presence for the battering ram, siege tower/ladder, and ranged siege engines - these last three are WARNINGS not errors, since a map missing equipment is incomplete rather than broken (won't crash the server the way a missing sp_zone tag will).

## Scene Analyzer - Fix actions (duplicates, physics, LODs, broken prefabs)

Delete Duplicates / Tag Duplicates - act on the same duplicate-detection logic as the Full Scan check, but restricted to TOP-LEVEL entities only (no parent), even though the live API can technically resolve world-space position for entities at any nesting depth. That restriction is deliberate: nested children of unrelated prefab instances often share identical internal part names (e.g. every wall prefab's internal plank sub-part is named the same thing) with identical relative offsets, which produced real false-positive matches across entirely different, legitimately-placed structures when this wasn't restricted. Delete uses an exact-position match only (0 units) - Tag uses the same matching but just marks entities with BSA_LIKELY_DUPLICATE instead of removing them, safer for reviewing first.

Tag Bugged Physics - tags every entity matching the known-bugged-physics reference list with BSA_BUGGED_PHYSICS_SHAPE, so you can find them in the editor by tag search.

Apply LOD Fixes - instantly swaps every entity on the LOD Substitution list for its recommended replacement, live, preserving position/rotation.

Fix Known-Broken Prefabs - Scan then Apply Fix swaps entities matching a curated broken-prefab list (currently module_wall_plank_a/b, which ship with inverted collision) for clean-named fixed replacements. Scale does NOT carry over on any of these swap-based fixes - the live API has no way to set an instantiated entity's scale after the fact, only read it - so an entity with non-default scale will lose that scale on the replacement; check affected entities visually afterward.

Fix Destructible Refs - the fix for the 'Destructible Reference Tags' check. Gives every destructible whose reference tag has no tagged direct child an empty child named debris_holder that carries the tag, placed at the entity's own origin. Debris spawns there; move the holder if that is the wrong spot. Not undoable from inside the toolkit.

Unparent Stands - the fix for the 'Live merchant_stand_market Prefab' check. Breaks the prefab link on every live merchant_stand_market, so the next save writes its parts into the scene directly. Nothing moves and nothing is deleted. The other merchant stands are left alone. Save afterwards, then run the scan again. Not undoable from inside the toolkit.

Remove Physics Outside Border - marks every entity outside the border_soft boundary (plus the 10-unit margin) with the tag oob_nophys. When you SAVE, the collision of each marked entity and of everything under it is stripped from the saved scene file automatically, a moment after the save (a .bak of the file is kept). RELOAD the scene to see it - the open session keeps its collision until then. Meshes are not deleted, only collision. Live prefab links among the marked entities are broken first, because a linked prefab gets its collision back from the prefab on every load.

All of these are confirm-gated (a dialog before anything happens) and backed up first.

## Scene Analyzer - Scene Requirement Sets

A separate feature from the checks above: named checklists of what a specific SCENE TYPE needs, grounded in TaleWorlds' own documentation rather than inferred (the seaborne village raid checklist, for example, is sourced from moddocs.bannerlord.com's War Sails page). Click a requirement set's name in the list to run it - results show each requirement as \[OK\]/\[MISSING\]/\[i\] (informational items that can't be checked from a live entity at all, like NavMesh depth, are always shown but never marked found/missing).

Requirement sets are defined in scene_requirements.json (same editable-override convention as everything else) - add more scene types there without needing a redeploy.

## Scene Analyzer - Tag / Select tools (invisible, locked, interior, unbroken)

F7 has a group of buttons that find a category of entity and either TAG it or SELECT it. Tagging exists because the editor's own search box works on tags; selecting is usually the faster route now that it works (see 'Selecting in the editor').

TAG/SELECT INVISIBLE: entities not visible including their parents - something hidden inside a hidden parent counts, which is why it uses IsVisibleIncludeParents rather than the entity's own flag.

TAG/SELECT LOCKED: there is NO managed API for the editor's lock state - it exists only as edit_mode_data locked_for_selection="true" inside scene.xscene. So this reads the SAVED scene file and matches those entries back to live entities by position (5cm tolerance). Consequence: it reflects the last SAVED state, not unsaved lock changes.

FINDING THE TAGS: save, then search in the editor with the t: prefix (hidden is the keyword for invisible). Un-hiding or unlocking by hand leaves the tag in place; use the Untag buttons to clear it, so retagging later only marks what is hidden NOW.

TAG/SELECT INTERIOR: matches on the entity name and the prefab name, so an entity renamed away from its prefab is still found. Anything whose name or prefab contains 'interior', plus everything in the interior class list.

TAG / SELECT / BREAK UNBROKEN PREFABS: finds custom (non-native) prefabs still present as unbroken prefab instances. The PREFIX FILTER box narrows this to prefabs whose name starts with one of the prefixes you type (comma-separated); left empty it accepts every non-native prefab. Break Prefab Links is destructive and cannot be undone from inside the toolkit - a backup is taken first.

OUT-OF-BOUNDS uses the border_soft markers on the X-Y ground plane (Bannerlord is Z-UP, so height is not part of the polygon test). It refuses to report 'everything is outside' - never a real result - and logs its reasoning as '\[Boundary\]'.

SELECT WHOLE PREFAB is the odd one out in this row: it reads your CURRENT selection instead of scanning the scene, and replaces it with the top-level prefab root of every selected part - 'I clicked a column, give me the building'. Same thing as the Ctrl+Shift+P shortcut (see Keyboard Shortcuts), just as a button.

## Scene Analyzer - Delete Interiors & the protected whitelist

DELETE INTERIOR ENTITIES removes interior geometry from the scene wholesale. It is destructive, cannot be undone from inside the toolkit, and takes a backup first.

PROTECTED INTERIORS. Interiors classed KNOWN_GOOD are never deleted by that button. The count of protected entities is reported so it is clear something was skipped rather than missed.

EDIT WHITELIST opens a flyout listing every interior class the tool knows about, each toggleable between PROTECTED and deletable. Entries can match EXACTLY or as a PATTERN (substring), there is a filter box for long lists, and 'Add From Scene' seeds entries from the interiors actually present in the open scene rather than making you type names.

The list is stored as tool data - so it is covered by 'Backup Tool Data' on F9, which is manual-only, not by the scene backup timer.

READ THE CONFIRMATION. Interiors are deletable by default and the dialog lists what will go. The safe routine: Add From Scene, mark the keepers PROTECTED, click SAVE in the whitelist (an unsaved edit changes nothing), then Delete Interiors and read the list before confirming. Skipping the Save step once cost a scene's interiors - the backup taken first is what brought them back.

TWO SAFEGUARDS AGAINST THAT. Delete Interiors refuses to run while the whitelist panel is open with unsaved edits, and its status line tells you to press Save there (or close the panel and discard the edits) first. And closing the whitelist with Close or Esc while it has unsaved edits asks 'Discard changes' or 'Keep editing' instead of dropping them silently - see 'Unsaved changes'.

## Scene Analyzer - Scene Diff (compare the saved scene with a backup)

Scene Diff answers 'what changed between these two saves?' It compares two saved states of the open scene - the saved scene file against a backup, or one backup against another - and lists every entity that was added, removed, moved, rotated, scaled, renamed or otherwise changed. Read-only: no scene file or backup is changed.

Open it with F7 -\> Scene Diff (bottom row, next to Close). It closes when F7 closes and when the scene changes.

IT READS SAVED FILES, NOT THE EDITOR. Anything you have changed since your last save is in NEITHER file and will not show up. Save first if you want the current state compared. The status line says how long ago the scene was last saved.

PICKING THE TWO STATES. The list shows the SAVED FILE on top, then the backups of this scene, newest first. Each backup row shows when it was taken, why (auto-4min, before-apply, manual...), which save it is a copy of, and its size.  
  - From marks the older state (the row turns purple), To the newer one (green). Any two rows can be compared, including two backups.  
  - Default pair: To = the saved file, From = the newest backup that is NOT a copy of that same save. The newest backup is often identical to the saved file, and comparing those can only say 'no differences'. Rows marked '= identical to the saved file' are those copies.  
  - If From turns out to be the newer save, the diff still runs; it just reads backwards (Added means 'gone since'). The status line says so.  
  - At most 60 backups are listed.  
  - Refresh re-reads the saved file and the backup folders and resets From and To to the default pair.

WHERE BACKUPS ARE LOOKED FOR. The backup location set on F9, and - when that is a custom location - the default Backups folder as well, so backups written before you changed the location are still listed. Backups left in some OTHER, earlier custom folder are not found.

Press COMPARE. Both files are read in the background, so the editor stays responsive. The result opens in the results window.

READING THE RESULT. The first line is the summary, for example '+12 added, -1 removed, 40 moved, 5 rotated/scaled, 2 renamed, 1 prefab ref, 7 material, 3 color, 9 other'. Below it, one section per kind of change:  
  - Removed: in From, not in To. The position is where it used to be.  
  - Added: in To, not in From.  
  - Prefab reference changed: swapped to a different prefab in place, or a prefab link broken (baked into the scene) or restored.  
  - Renamed: same entity, different name.  
  - Moved: position changed. Shows the distance, farthest first.  
  - Rotated / scaled in place: position unchanged, rotation or scale changed.  
  - Material changed / Color changed: a mesh's material or color differs.  
  - Other changes: tags, scripts, physics, light, flags and visibility.

An entity appears once, in the first section that applies to it, with everything else that changed on it on the same line. The summary counts every kind separately, so one entity that moved and changed material counts in both numbers. Added and removed rows are top-most only: a removed prefab with 36 children is one row, not 37.

GO on a row jumps the camera to the row's position and selects the entity there if the live scene has one. For a removed row the camera goes to where it used to be. Positions come from the To file; if you compared two backups, the live scene may have moved on.

The results window shows a limited number of rows. Raise 'Show first' at the bottom of it to see more, or use WRITE REPORT on the Scene Diff panel, which saves the complete list of the last comparison as a text file in MaterialSwapTool\\Reports (the status line shows the full path).

HOW ENTITIES ARE MATCHED, AND WHERE THAT CAN BE WRONG. A scene file has no entity IDs, and duplicate names are normal (hundreds of the same rock). So entities are matched between the two files: one group of siblings at a time, by prefab or name, identical transform first, then same position, then nearest position, then 'same place but renamed', then 'same place but a different prefab'. Whatever is left over is Removed or Added. Limits worth knowing:  
  - Moved vs. deleted-and-replaced. Delete one barrel and place another of the same prefab elsewhere, and the file looks exactly like 'that barrel moved'. The distance is shown, so an implausible 300 m move is easy to spot.  
  - Which duplicate moved is a guess. Counts and positions are right; the pairing may not be the one you made.  
  - Changed name AND moved shows as one Removed plus one Added. So does dragging an entity under another parent.  
  - Rotation is compared as an orientation, not as three numbers. The editor rewrites the angles of upright objects on every save, and comparing the numbers would report rotations that never happened.  
  - Terrain, flora and nav mesh data live in other files and are not compared.

## Scene Analyzer - Statistics (totals, Most-Used Prefabs, Heaviest Meshes)

A read-only overview of what the open scene is made of: totals, the prefabs you used most, and the meshes that cost the most triangles. Nothing on this panel changes the scene.

Open it with F7 -\> Statistics (bottom row, next to Close). The same panel also holds the light list on its third tab - see 'Lights (light list)'.

IT READS THE LIVE SCENE, ON DEMAND. Unlike Scene Diff, this reads the scene as it is in the editor right now, unsaved changes included. It scans once when the panel opens and again when you press REFRESH. It does not update by itself, so press Refresh after you add, delete or swap things. The status line shows how long the scan took.

The panel stays open when you close F7, so you can use its Go and Select buttons with the viewport clear. It closes on its own Close button and when the scene changes.

TOTALS, the block at the top: entities (top-level and children); prefabs (how many different ones, on how many entities, how many of those are live prefab links and how many are baked copies matched by name, and how many entities match no prefab); mesh components and cloth simulators; lights (with how many cast shadows and how many are flagged), particle systems and decals; script components. A Triangles line appears once the Heaviest Meshes tab has been opened.

MOST-USED PREFABS. Every prefab in the scene with its instance count, most used first. A row reads '412 x rock_a', followed by '(baked)' or '(400 linked, 12 baked)' when not every instance is a live link.  
  - Select selects every instance of that prefab in the editor, live links and baked copies together.  
  - Go jumps to the first instance.

HOW AN INSTANCE IS COUNTED. A live prefab link counts under the prefab it links to. A BAKED COPY (its prefab link was broken) is matched by its entity NAME: if the engine knows a prefab by that name, it counts as one. If not, a trailing suffix such as _2, _3 or _mst is removed and the name is tried again, a few times over, until the engine knows a prefab by that name. Two limits follow from matching by name:  
  - A copy that was renamed to something unrelated is not matched.  
  - A nested part that happens to carry a prefab's name is counted as an instance of that prefab.

HEAVIEST MESHES. Every distinct mesh with 'total triangles = instances x triangles each', heaviest total first. This is the tab for 'what is eating my triangle budget': a 40,000-triangle statue used once and a 900-triangle crate used 600 times both show up near the top.  
  - Triangles are full detail (LOD0) only. What the engine draws at a distance is less.  
  - The count is per mesh, not per prefab. A building made of eight parts is eight rows.  
  - Select selects every entity that uses the mesh. Go jumps to the first.  
  - The triangle count runs the first time you open this tab after a scan, so it can take a moment.  
  - Terrain and painted flora are not entities and are not counted.

ROWS, SHOW MORE AND THE REPORT. Each table shows 60 rows at first. Show More adds 60 at a time, up to 600. The header line always gives the real total. WRITE REPORT saves the totals, prefabs and lights of the last scan to a text file in MaterialSwapTool\\Reports; the meshes are included only if the Heaviest Meshes tab was opened since that scan.

SELECT AND THE SHORT DELAY. Select uses the same delayed selection as every other select-in-editor button (see 'Selecting in the editor'): the selection lands a moment after the click. Selecting several thousand entities at once can make the editor pause briefly.

'NOT COUNTED'. One engine call crashed the editor during the first runs of this scan and is no longer used. As a safety net, the toolkit notes each of the newer scan steps in a small file before it runs. If the editor ever crashed inside one, that step is skipped on every later run: the panel still opens, the totals show a 'NOT COUNTED' line naming what is missing, and everything else works. A zero next to a skipped count means 'not counted', not 'none'. The file is Documents\\Mount and Blade II Bannerlord\\MaterialSwapTool\\native_probe_ledger.txt. Delete the file to have everything tried again; to retry one step only, delete every line that names it. The file is read once when the toolkit loads, so the change takes effect the next time the editor starts.

## Scene Analyzer - Lights (light list)

Every light in the open scene in one list, with the ones most likely to cost performance or to be mistakes at the top. Read-only: it does not edit lights.

Open it with F7 -\> Lights (bottom row, next to Close). It is the Lights tab of the Statistics panel, so the same Refresh, Show More, Write Report and Close apply. If the Statistics panel is already open, the button just switches it to this tab. Like the rest of that panel it reads the live scene and only updates on Refresh.

WHAT A ROW SHOWS: radius, SHADOW or no shadow, intensity and color as the engine reports them, then the OWNER - the entity that carries the light, and the top-level prefab it sits in when it is a child (lights usually are: the flame inside a torch). '(hidden)' is added when the owner, or a parent, is currently invisible. GO jumps to the owner's position and selects the entity there. The header gives the count: how many lights, how many cast shadows, how many are flagged.

SORTING. Shadow cost (the default): shadow-casting lights first, largest radius first, then the rest by radius. A shadow-casting light has to re-render what it can reach, and how much it reaches grows with its radius, so this order puts the expensive ones on top. Radius: largest first, shadows or not. The Sort button switches between the two and names the order it will switch TO.

WARNINGS. A flagged row starts with \[!\], is tinted, and says why:  
  - 'shadow-casting with a large radius - likely expensive': shadows on and radius 15 or more.  
  - 'very large radius': radius 40 or more, without shadows.  
  - 'zero radius' / 'zero intensity - lights nothing': the light exists but cannot light anything. Usually a leftover.  
  - 'N lights at this position': two or more lights within 5 cm of each other - almost always a duplicated torch stacked on itself.  
  - '+N more light component(s) on this entity, not listed': the entity carries several lights; only the first can be read.  
  - 'could not be read': the engine did not return the light. Listed so the count still adds up.

The thresholds are judgement calls for 'worth a look', not engine limits. A large shadow-casting light can be exactly what a scene needs; a dozen of them in one courtyard usually is not.

LIMITS:  
  - Read-only. Change radius, intensity and shadows in the editor's own inspector, then press Refresh here.  
  - Only whether shadows are ON is shown, not whether the shadow is static or dynamic.  
  - Radius is the light's own value and does not account for a scaled parent.  
  - The sun and sky lighting come from the atmosphere, not from light entities, and are not in this list.  
  - The list shows 60 rows at first; Show More adds 60 at a time.

## Scene Analyzer - Deprecated / Legacy Checks

Some curated reference-data entries get retired when the underlying problem is believed fixed by TaleWorlds, rather than deleted outright - they're moved to ReferenceData\\Deprecated_Legacy_Checks.txt (Documents\\Mount and Blade II Bannerlord\\MaterialSwapTool\\ if you've made an override copy) instead, verbatim, with a dated header explaining why and exactly which active file to paste the block back into if the issue ever resurfaces.

Currently deprecated (2026-08-17): the wooden_platform_2_\* LOD Substitution recommendations (LOD_Substitutions.txt) and the original wooden_platform_\* series' entries in the Known Bad / Early-Popping LODs check (Known_Bad_LODs.txt) - both were judged legacy/fixed. Everything else in those two files (fences, castle walls, structural details) is untouched.

## Prefab Swapper (F5) & Distribution (F6) - Overview

THE SWAP SECTION LIVES ON F5 (Prefab Creator); F6 is purely Distribution. This topic covers both.

SWAPPING (F5). The general-purpose version of Scene Analyzer's curated 'Fix Known-Broken Prefabs': swap ANY entity for ANY other prefab by name.

MODE: ADD vs SWAP - the toggle at the top of the swap section, and it governs Swap Selected, Swap All Matching, live-reference swaps AND swap-set Apply alike. SWAP (default) deletes the original and recreates it as the new prefab. ADD places the new prefab at the original's exact spot and KEEPS the original - they overlap until you delete the old ones by hand. Use ADD whenever the targets are pieces INSIDE placed prefab instances: removing those trips the editor's own 'break prefab?' dialog once per piece and half-fails. Add-mode additions are undone from Distribute's undo (entities were created, nothing was removed); Swap-mode batches from Recent Swaps as always.

Fill From Selection fills the Old (or New) Prefab Name box from your selection - the REAL prefab name via GetPrefabName, falling back to the display name only when there is no prefab behind the entity (and saying so). Display names drift (_2 duplicate suffixes, _mst renames, recolor suffixes); the prefab name is the one that swaps and matches correctly. Swap-set Apply matches the same way.

FINDING THE OLD PREFAB. A swap has to know which prefab the old entity is. It tries the entity's name, then its live prefab link, then the name with _2 / _mst style suffixes removed one at a time, and uses the first one the engine can place. If none works the swap is refused and the message lists the names it tried.

THE STATUS LINE SHOWS THE RESULT. Once the confirm dialog closes, the status line reads either the result ('Swapped N') or the reason the swap was refused. Every swap status is also written to PrefabSwapperTool\\tool.log as '\[SwapStatus\]', and each entity that failed as '\[Swap\] failed:' with its reason, so a swap that seems to do nothing can be looked up there.

POSITION/ROTATION are preserved on every swap. SCALE is a toggle: 1x (default) gives the new entity the prefab's own authored scale; Inherit keeps the old entity's scale. Two optional inputs apply to everything swapped in - regular swaps, live reference, and swap-set Apply alike: Z Rot (degrees of extra world-Z rotation) and Scale mult (uniform multiplier); 0 and 1 mean off.

CHILDREN: parts belonging to the OLD prefab's own definition are removed with it; children you added by hand are carried onto the new prefab as extras. That is what keeps a cross-culture swap from stacking both cultures' merlons on one tower.

MESH BENDER: if the old entity carries the native mesh_bender script, the script and its bend values (Bend Amount, Bend Center Ratio) are carried onto the new entity, so a bent wall stays bent after a swap. This covers Swap Selected, Swap All Matching, ADD mode, live-reference swaps and undo. In a live-reference swap the reference's own bender wins when it has one; otherwise the old entity's is used. Each carry is logged as '\[MeshBender\]' in PrefabSwapperTool\\tool.log.

Undo Last Swap reverts the most recent swap batch - restoring at the pre-swap frame, so Z-rot/scale extras are undone too, and always in replace-mode regardless of the ADD/SWAP toggle.

WHICH SWAP TO USE: if the new thing is a REAL prefab (saved with Save As, so it has a prefab name the engine can instantiate), use Swap Selected / Swap All Matching / a swap set. If it is something you assembled in the scene and never saved as a prefab - a 'broken' prefab, which is what one entity parented under another is until you save it - only Set Live Reference can copy it.

SWAP TO LIVE REFERENCE: skips saving a prefab first entirely. Select an entity currently in the scene - saved or not - and click Set Live Reference; then select whatever you want replaced and click Swap Selected -\> Live Reference. The result is an EXACT copy of the reference as it currently exists, whole tree included - and NOTHING from the old entity rides along (no children, no color overrides): making it look exactly like the reference is the point of the mode. Use name-mode swaps when you want hand-added extras carried over. Undo within the same session works normally. (The engine-level details: Technical Docs on F9, 'Live-reference swaps'.)

DISTRIBUTION (F6) opens on a MODE SELECTOR - In Grid / Along Path / Onto Surface - showing only the active mode's controls, with ONE Distribute button that runs whatever is on screen and a plain-language summary line above it reading back exactly what the next run will do.

ERRORS ARE SHORT. When you distribute by prefab name, the name is checked ONCE before anything is placed. An unknown name stops the run with one message ("'x' is not a saved prefab ... switch Source to Selection") and leaves nothing behind - no empty anchor. Other failures in distribute, mirror and rotate are grouped and counted in the status line; the full list goes to PrefabSwapperTool\\tool.log as '\[Distribute\] failed:' lines.

ONTO SURFACE is the grid, but every cell raycasts STRAIGHT DOWN and lands on whatever is beneath it - the origin supplies only the horizontal start and heading, height comes from the surface. The 'Only land on' box is a FILTER, not a destination: one or more entity names (comma-separated, or Use Selected Entities to fill from a multi-select) that count as ground - the ray passes through everything else, so clutter cannot block a cell. Blank = first thing hit.

ALONG PATH places copies along a path authored with the editor's own Path tool: type the path's name, then either a manual count or 'fill path', which derives the count from the path length and spacing. Each copy is turned to face along the path (heading only, it stays upright). Relative spacing with a NEGATIVE gap packs pieces into each other for wall-type prefabs. Most prefabs were not built with this tool in mind and come out facing the wrong way: the Z Rotation box (90 or 180) fixes that without re-origining anything. Anchor choice: exact origin point, or bottom center.

SPACING, RELATIVE vs ABSOLUTE (all modes). Relative measures from the prefab's own size - 0 means side by side, negative overlaps, positive leaves a gap. Absolute is a fixed distance in units between origins, regardless of size. Relative is the easier one for most work. A grid count must be at least 1 on each axis; 0 is refused.

TWO ROTATION BOXES, both world-Z degrees, both 0 = off, independent: Rotation (Entity) spins each placed piece in place; Rotation (Grid) pivots the whole cell lattice around the origin - a non-world-aligned grid without rotating any surface.

Extent: Fill Target Surfaces derives the grid's footprint from the SELECTED surfaces' combined bounding box instead of typed counts - select the surfaces, Distribute, done; the lattice follows the first surface's own rotation, and cells with no target beneath them miss and are skipped, so irregular surfaces self-trim. With nothing selected, exact names typed in 'Only land on' are resolved to entities and those are filled (scene-wide by name - the status says how many matched). Cell size is the prefab's own measured size plus Gap - the number of surfaces never sets the cell count, footprint divided by spacing does. Max Instances (typed, default 500) caps every distribute run.

FILL FROM SELECTION (by-name source) fills the prefab name AND switches Origin to Coordinates filled from that entity's position - one click captures the what and the where, freeing the selection to become the target surfaces.

MIRROR IS A TRUE FLIP, not a 180-degree rotation: an asymmetric feature on the left of the source ends up on the right of the copy, which no rotation can produce. To mirror across a point of your choosing, Fill From Selection on the mirror point AND switch to the Custom option - with Custom left off, the mirror runs on the world axis and the typed point is ignored. Mirroring twice occasionally leaves a copy rendering inside-out; save and reload and it displays correctly (the saved data is right).

MIRROR names its anchors wall_Mirrored, then wall_Mirroredx2, x3... Mirroring a previous run's ANCHOR mirrors its children individually (prefab pieces re-instantiate at their final frames, which renders correctly at any handedness). One residual limitation: a hand-built prefab-LESS piece mirrored an ODD number of times renders inside-out until the scene is saved and reloaded - the saved data is correct, the live winding cache is not reachable from managed code. Mirror also warns when the source already CONTAINS mirror-flipped pieces (stowaways from earlier runs) - clean the source instead of mirroring the contamination onward.

GRID SOURCE: PREFAB NAME vs SELECTION. The toggle sits above the axis controls because it changes what lands in each cell.

PREFAB NAME instantiates a fresh copy of a named prefab into every cell, including the first. FILL FROM SELECTION next to the name box reads that name off whatever you have selected - and reads the REAL prefab name, not the display name, which are not the same thing once 'Rename Changed' has appended _mst or the editor has appended .001 to a duplicate.

SELECTION copies what you already have selected into each cell instead. Three things that does which the by-name path cannot: it works on an entity with NO saved prefab (a composite you have assembled but not turned into a prefab yet is exactly what you most want to tile); the copies keep their per-instance material and colour overrides, where Instantiate would rebuild from the prefab and drop them; and a MULTI-ENTITY selection tiles as a unit, every piece keeping its offset from the others, so a wall plus its buttress and torch repeat as one arrangement.

In Selection mode the FIRST cell is deliberately left empty - your originals already occupy it - and your originals are not re-parented under the new anchor either, so nothing you did not ask about gets reorganised. The instance cap counts entities rather than cells, because a 5x5 grid of a 12-piece assembly is already 288 copies.

## Prefab Swapper (F6) - Per-scene history, Rotate (Specify), mirror & triad fixes

Details of F6 worth knowing about.

HISTORY IS PER SCENE. The swap log is a single shared file covering every scene you have ever swapped in; the history panel lists only batches belonging to the OPEN scene, and Undo/Redo refuse a batch from a different scene outright - a cross-scene undo matches by name and position, and copied scenes have same-named entities at the same coordinates, so it could silently swap the wrong thing. Refusals log as '\[SceneGuard\]'. (More: Technical Docs, 'F6 fixes'.)

ROTATE (SPECIFY) takes an angle in degrees rather than fixed increments. Negatives rotate the other way and values over 360 are allowed; 0 is rejected as a no-op.

MIRROR WITH 'EXACT ORIGIN POINT' reflects the anchor's origin across the mirror plane, so the mirrored prefab gets a correctly mirrored origin of its own.

SCALED PARENTS AND MIRROR. A tilted piece under a parent with uneven scale is skewed. A scene file can store a skewed piece or a flipped (mirrored) piece, but not one that is both - the skew is dropped on save and the piece jumps on reload. Mirror handles this by putting the flip on the anchor when it has to; if one mirror run holds skewed pieces of both kinds, the flipped copies go under a second anchor named '\<name\>_Flipped'. An anchor that carries a flip shows scale -1, 1, 1 - leave that as it is.

REPARENT, SAVE SCALE (next to Undo Last Rotation). Select one or more parents that have scale. Each becomes an unscaled empty at the same position and heading, and every child keeps its exact world position, rotation and size - the scale moves into the children. It is the same result as unparenting everything, making a new empty where the old one was and parenting everything to it. A flipped parent stays flipped. Undo with Undo Last Rotation. A parent with its own mesh or script (most prefabs) cannot lose its scale without changing shape, so it gets a new unscaled empty named '\<name\>_Reparented' and the old parent and its children all move under that, nothing moving in the world; that case has no undo step, only the backup taken first.

## Placement (F4) - line alignment, Drop, Settle, Pile

ALIGN + SNAP + RESIZE turns the piece along the line and resizes it so its box reaches from one end of the line to the other. Resize: Keep Shape scales the whole piece; Stretch Length changes only its length along the line. With several pieces selected, Several: End To End gives them all the same size change and lays them one after another, in the order they already lie along the line, so together they fill it; Several: Each Fills Line resizes every piece to the whole line.

OUTER MESHES (mountains, borders, far cliffs). These have no collision, and the engine can only test collision, so a piece used to fall straight through them. Drop, Settle, Pile and F3 Scatter Area now land on their visible surface, whatever Bodyless is set to. It works for the outer meshes that ship with a shape file (152 Native ones: names with outer, mountain, border or cliff and no collision of their own); the status line then says 'its outer mesh surface'. A piece that starts completely under the surface stays under it: lift it above first. The F3 brush and Pick 2 Points aim at them too: the mouse ray is tested against the same surfaces. On a steep slope the brush can still drop a piece through where the slope rises more than 3 m above the spot under the cursor; a smaller brush radius avoids it. More shapes: run Tools\\MeshShapes\\Bake-MeshShapes.ps1, or drop .bshape files into Documents\\Mount and Blade II Bannerlord\\BannerlordSceneToolkit\\MeshShapes.

SUPPORTS: ANY / SEPARATE THINGS (for Settle with 2 or 3 Contacts). Any: the contacts only have to be apart, so all of them can be on one object. Separate Things: the piece keeps turning until it rests on at least two different things, such as a rack and the ground (the ground is one thing). If only one thing is under it, or the second cannot be reached within Max Lean, it settles the ordinary way and the status line says so. When a piece cannot be tipped onto a second thing (Max Lean reached, or it keeps slipping off) the status line shows a WARNING and the piece rests on one thing: raise Max Lean or move it closer to the edge.

PARENTS, GROUND AND PILE SELECTION (added 2026-12-29). Parents: Move As One / Settle Children decides what happens when the selection is an empty parent, such as the Brush_ or pile anchor. Move As One treats the parent and everything under it as one rigid piece; if it has more than 10 children the status line warns that you did not select settle for children. Settle Children opens such parents and drops every child on its own. ONLY EMPTY PARENTS ARE OPENED: an entity with no mesh and no collision of its own, and only its direct children. A house, tower or any other prefab whose top entity has a mesh always moves as one piece with everything under it, whatever this is set to. To settle the parts of such a thing on their own, select the parts themselves, or put them under an empty first. To Ground % pushes that share of the moved pieces straight down after the drop until their lowest point is just inside the terrain, so a heap of debris does not float on its lower layers; they keep their angle and may cut into pieces under them. Only terrain counts as ground. 0 switches it off. Select Pile + Brush Pieces selects every piece placed by the Pile Generator (F3). Pile Button Spin: Random / Keep is read by the Pile button (and Ctrl+Shift+End) only, never by Drop or Settle.

F4 opens the Placement panel. It has two halves: lining pieces up along a line, and letting pieces fall onto whatever is under them. Every action is one undo step (Undo on the panel, shared with the other panels).

LINE  
Set Line From Selection stores a line and keeps it until you set another or close the editor. With two or more entities selected the line runs between the two origins that are furthest apart, so two empties placed where you want the ends work as markers. With one entity selected the line is that entity's own long side. The stored line is drawn in yellow in the viewport.  
Pick 2 Points sets the line with two clicks and needs no markers: press it, click where the line starts, click where it ends, on terrain or on anything with collision. The panel says which click it is waiting for, a green marker follows the cursor and a line stretches from the first click. Esc cancels and no longer closes the open panels with the same key press; right mouse still moves the view. Nothing is created in the scene, and whatever was selected before is selected again afterwards.  
Align turns each selected piece so it runs along the line, without moving it. Align + Snap also moves it sideways onto the line. Snap Only moves without turning. Distribute spreads the selection evenly from one end of the line to the other.  
Axis chooses which side of the piece follows the line: its longest side, or its local X, Y or Z. Keep Upright makes pieces turn around the vertical only and keep their height. Hold By chooses the point that stays put and that goes on the line: the origin or the middle of the bounding box.

DROP  
Drop: each selected piece falls straight down until it touches something. Rotation is not changed. A piece that is sunk into something is lifted onto it.  
Settle: the piece falls, then tips over the edge of whatever it landed on until something else touches, and repeats until its middle is above what it rests on. A plank dropped on two crates stays level; dropped on one, its free end goes to the ground. A piece that would have to lean further than Max Lean slides off that edge and falls again; after five slides it is left flat.  
The Settle: button next to Pile Radius changes when Settle is done. Balanced is the rule above, and a piece can balance on one point. 2 Contacts keeps turning the piece about the point it touches, toward its own middle, until it touches in a second place: a tool aligned to a line from the ground to a rack beam ends with its foot on the ground and its shaft on the beam. 3 Contacts then turns it about the line through those two until a third place touches, which can be a large move (a pickaxe rolls over onto its head). Nothing slides in these modes. Max Lean limits the turn; if the status line says it stopped short, the piece keeps the best pose found. Contacts are only found from above: a tool shorter than the beam, leaning against the SIDE of it, is not seen as touching.  
Pile: gathers the selection over its own middle and lets the pieces fall one after another, biggest first, each settling on the ones before. Each piece takes the lowest of several random spots inside Pile Radius, which is what makes a mound and not a tower. Radius 'auto' is sized from the pieces; 0 keeps every piece over its own spot.  
Fall: One By One lets pieces land on each other, lowest first. As One Piece moves the selection together and keeps its arrangement.

WHAT COUNTS AS SOLID  
Terrain, and anything with a collision body, measured against that body. A prop with a mesh but no collision body is treated as its bounding box (Bodyless: Solid), which is exact for crates and planks and a little generous for odd shapes; switch it to Ignore to fall through such props. Only things under the piece count: anything above its top is treated as a roof and ignored. Nothing slides sideways on its own and nothing nestles into gaps; this is not a physics simulation.

HOTKEYS (work with the panel closed)  
Shift+Home align + snap + resize. Settle starts on 3 Contacts and Bodyless on Ignore. F4 panel. Ctrl+F4 set line from selection (with nothing selected: pick 2 points). Shift+F4 align. Ctrl+Shift+F4 align + snap.  
Shift+End settle. Ctrl+End drop. Ctrl+Shift+End pile.  
They use the panel's current settings, and report in the editor's warning list.

## Prefab Creator (F5) - Overview

F5 - Prefab Creator. Builds and manages composite prefabs, prefab families and texture sets. The Help button at the top right of the panel opens this page.

THE PILE GENERATOR MOVED TO F3. It used to open from a green button on this panel. It is now its own window: press F3 anywhere in the editor. Nothing else about it changed - same rows, same saved recipes - and it gained a scatter brush and a shorter, folding layout. Its page, 'Pile Generator (F3)', is the next one down.

WHAT IS ON THIS PANEL, TOP TO BOTTOM. Naming prefix (put in front of every name this tool makes). The Prefab Swapper block (replace the selected entities with another prefab; its own page is 'Prefab Swapper (F5) & Distribution (F6)'). New Prefab (wrap a selection under an empty root at its bottom-center). The origin tools (Origin to Anchor, Auto Origin). Texture sets, pairings and families, each with its own browser window. Hold the mouse over any button for what it does. The sections below go through them.

TEXTURE SETS are saved color presets applied to a prefab's mesh slots - the same colour machinery the Material Swap tool uses, saved under PrefabCreatorTool rather than shared, because a texture set belongs to the prefab you are building.

ORIGIN TO ANCHOR moves a prefab's ORIGIN without moving the prefab: point at a spot (Fill From Selection reads it off a selected entity), then Origin to Anchor moves the root there and puts every child back where it was in world space, so only the point everything measures from changes. This matters because mirror reflects the origin, distribute spaces from it, and rotate turns about it - a bad origin makes all three look wrong when the maths was right.

AUTO ORIGIN does the same job without needing an anchor entity placed first, and does it to a whole selection at once - EACH prefab is measured on its own bounding box and gets its own origin, not a shared group point. Two cycle buttons choose the preset between them: AXIS (X/Y/Z) and SIDE (Min/Center/Max), with the label spelling out the result. The named axis is pinned to that end of the box and the other two are centred, which is where the seven useful presets come from: Z+Min = Bottom Center, Z+Max = Top Center, X+Min = -X Center, X+Max = +X Center, Y+Min = -Y Center, Y+Max = +Y Center, and any axis + Center = Middle Center (the box's true centre, the same point whichever axis is showing).

IT SKIPS ENTITIES THAT HAVE GEOMETRY OF THEIR OWN, and says which. The trick that moves an origin without moving the prefab is putting the CHILDREN back in world space after the root moves - an entity's own mesh has no such offset to compensate with, it is drawn at the entity's frame, so moving that frame moves the object. On a meshed entity this cannot do what its name promises, so it declines instead of quietly sliding real geometry around. Composite prefabs - an empty root with the meshes on children, which is what New Prefab builds - are exactly the case it is for. If you clicked a child part rather than the prefab, Ctrl+Shift+P promotes the selection to the roots first.

ONE EXCEPTION: AN EDITOR MARKER MESH DOES NOT COUNT AS GEOMETRY. Some prefabs carry a small editor-only pick handle on their root - a mesh that uses the editor_gizmo material and is never drawn in game. Auto Origin and Origin to Anchor accept such a root as an empty one, and Origin to Anchor no longer asks 'Move a non-empty entity?' for it. The marker moves with the origin. A root whose mesh uses a real material is still protected.

Both take a backup first and both are undoable.

AN ENTITY WITH NO EMPTY ABOVE IT CANNOT HAVE ITS ORIGIN CHANGED - its mesh is drawn at its own frame, so there is nothing to offset against. Parent it under an empty first (New Prefab does exactly this), then re-origin the empty.

SET PRIMARY / MATCH SECONDARY ORIGIN TO PRIMARY. Select one prefab and click Set Primary; select another and click Match Secondary Origin to Primary - the second prefab's origin is moved (without moving the prefab) to the same world point as the first's, so the two now share a pivot. The use case is furniture decorating: build the cupboard as one prefab and its bowls and bottles as a 'cupboard_details' prefab with a matched origin, and from then on copying the cupboard's transform and pasting it onto the details drops them exactly in place, rotation included. Name the details prefab after the furniture so a filter for the cupboard finds both.

See 'Pile Generator' for the scattering tool.

## Pile Generator (F3) - layers, snapping, brush, re-settle

OPENING IT. F3 opens and closes this panel; the Pile Generator button on the Prefab Creator (F5) still does too. The panel is only as tall as what it shows. The row list grows with its rows and scrolls past six. Three parts fold behind the buttons marked \[+\]: Brush; Tag, Random Rotation, Saved Physics; and Saved Recipes (with a count). Click one to open or close it; which are open is remembered. The Brush part opens by itself while the brush is on. The title bar's hover hint explains the row order.

The Pile Generator places many instances of several prefabs at once - '30 rocks and 10 sticks, slapped together into a debris pile' - instead of hand-placing each piece.

ROWS ARE LAYERS, TOP TO BOTTOM. The top row is the top of the pile and the bottom row is the base. Generation runs in REVERSE (base first), because a piece that snaps has to have something already there to land on.

PER-ROW SETTINGS: prefab name, count, Texture (a saved texture set), Physics, and Snap.  
  - SNAP ON: the piece falls onto whatever is beneath it and tips until it rests, the same way as Settle on the F4 Placement panel. Its whole underside is measured, so it lands on terrain, on collision, on props without collision (as their bounding box) and on the pieces placed before it. A piece that would lean past 50 degrees slides off and falls again. Pieces start from the top of the selected centre entity (Single Pile) or of the selected floor (Scatter Area); anything higher is ignored.  
  - SNAP OFF: flat scatter at the reference height.

PHYSICS: DELETE makes that row's pieces permanently collision-free. Three things to know:  
  - The strip runs AFTER the whole pile is built (snapping raycasts onto things that HAVE collision, so stripping a base layer early would drop everything above it through to the terrain), and covers each piece's children too.  
  - Stripped pieces are created as broken-out copies tagged pile_nophys (they save as loose meshes, not prefab instances - the only form whose physics removal survives a reload), and they stop responding to click-selection - box-select them or grab the pile anchor.  
  - Collision in a LIVE session only updates on load: after saving, the strip pass runs automatically (~2s after any save, confirmed by the 're-stripped' warning) and a RELOAD is what makes the pieces actually walk-through. Judge results after a reload, never mid-session. The 'Strip Physics From SAVED Scene' button is a MANUAL FALLBACK only - for a scene file restored from a backup or edited outside the editor, or if tool.log shows no '\[Pile\] auto re-strip' line after a save. In normal use it reports 'already stripped', which is correct. (Why it works this way: Technical Docs on F9, 'Delete Physics'.)

THE ANCHOR SHOULD BE AN EMPTY. Single Pile scatters around the selected entity's origin; a scaled-down mesh entity as anchor has produced failed generations, and an empty is the clean case: move the empty, regenerate, and the pile follows.

TEXTURE per row: 'Capture From Selection' on the Texture Overrides flyout reads the colors off a selected entity and saves them as a named texture set; pick it on a row and every piece of that row is generated already recolored.

PRESET LIST. The Pile Look fly-out lists every saved pile look and every Material Swap (F8) preset, pile looks first. Click one to load it into the lines; type in the name box to narrow the list. Nothing in the scene changes until you Generate, paint or Apply.

SIZE PER ROW. Each row has a size box after its count. Blank uses the Scale box; a number (1.5) or a range (0.8-1.2) sizes only that row's pieces, for Generate and for the brush. Saved with the recipe.

TWO MODES. Single Pile scatters around ONE selected entity within Scatter Radius. Scatter Area spreads over the selected entities THEMSELVES - built for covering a floor. A spot is only used when one of the selected entities is really under it, so the ground beside a floor, a hole in it or the gap between two selected floors gets nothing. Selected entities with collision are followed exactly; one without collision is followed by its bounding box. A piece that finds no spot after 40 tries is skipped.

BRUSH. Open the \[+\] Brush part first. It paints the rows above with the mouse. Press Brush: Off so it reads Brush: ON, then hold the paint key (Left Ctrl unless you change it) and move the mouse over the scene. A ring shows where pieces will go. Its size is the Radius box in the Brush part (the same value as Scatter Radius): type a number, or press \[ for smaller and \] for larger while the brush is on. Radius, Per Stamp and Scale apply as you type. The brush stamps once when you start and again every three quarters of a radius you move, throwing Per Stamp pieces each time, each aimed at the lowest of four random spots in the ring. A row's count is how often that prefab comes up compared with the others; its Texture, Physics and Snap settings apply to its pieces. Scale is a random size per piece between two numbers (0.8-1.2). Land: Settle tips pieces until they rest, Upright only drops them. Lands On: Terrain Only makes pieces ignore every entity, each other included, and sit on the ground - for floor pieces that would otherwise climb onto each other and tip. Collision: Remove All strips every painted piece; Per Row strips only rows set to Physics: Delete. Pieces land on terrain, collision and each other, looking no more than 3 m above the surface under the cursor, so painting a floor does not put pieces on the roof. One stroke, key down to key up, is one undo step and gets its own Brush_ anchor. Rows and numbers are read again at the start of each stroke. With Left Ctrl or Left Alt as the paint key, painting waits a moment and stops if another key or a mouse button is pressed, so Ctrl+S does not paint. Closing this panel turns the brush off.

SCALE. The Scale box in the top row sizes everything this panel places, single pile or brush: one number (1.5) for a fixed size, or two (0.8-1.2) for a random size per piece. Empty or 1 leaves pieces at their own size. Saved with the recipe.

PILE LOOK. The Pile Look button opens a second column on the right. It holds one line per material, for the whole pile whatever prefab a piece came from: From (the material the pieces have now), becomes (the replacement; leave it empty to keep the material) and color (a hex tint for the meshes using that material; leave it empty for none). A From of \* covers every material without a line of its own. Read Materials From Selection lists the materials found on the selection or the last pile, so you only fill in the right side. The look is used by Generate and the brush, is saved inside the recipe, and Apply To Selection / Last Pile puts it on things already placed (backup first; not undoable with Undo). The old per-row Texture sets still work and are applied first; the look goes on top.

LOOK PRESETS, SHARED WITH F8. Load and Save in that column use the same preset folder as Material Swap (F8), because a look line and an F8 rule are the same thing. Load offers every F8 preset plus saved pile looks: type part of a name and press Load, and press it again for the next match. Save stores the look as a pile look. Pile looks are hidden in the F8 preset browser unless its 'Pile Looks (F3)' button is switched to Shown. Save refuses to overwrite an F8 preset.

SELECT ALL PILE + BRUSH PIECES selects every piece in the scene that a pile or a brush stroke placed, ready for F4 Drop / Settle or a delete.

TAG PLACED ENTITIES (optional) writes a tag onto every piece as it is created. It is read at placement time, so set it BEFORE clicking Generate - it is not retro-fitted onto an existing pile. It is applied IN ADDITION to the internal pile_\<anchor\> tag, never instead of it; losing that one would break the tool's own 'select what I just made'.

RE-SETTLE (FORCE DOWN) runs the F4 Settle on pieces already in the scene, lowest first, so anything left floating - a layer whose support was deleted, or a pile dragged onto new ground - drops onto whatever is beneath it now. It acts on your selection if you have one, otherwise on the last pile generated. Three details make it work rather than no-op: each piece is lifted above the pile before casting so it cannot hit its own collision and refuse to move; pieces are processed lowest-first so anything that lands somewhere new is already settled before the piece above casts onto it; and selecting a pile ANCHOR settles its children individually instead of dropping the pile as a rigid block. A piece with nothing beneath it is put back exactly where it was and counted as 'missed'.

INTERACTION WORTH KNOWING: pieces with Physics: Delete have no collision afterwards, so a later Re-Settle passes straight through them. Settle first, then strip, if you want both.

RANDOMIZE ROTATION breaks up the too-uniform look of a fresh pile or a Distribute run. Type a max degrees per axis (X / Y / Z) and every targeted piece draws its OWN random angle from within that range - per piece, not one shared spin, which is the point. Z is yaw and defaults to 180 (anything within a half-turn either way); X and Y lean pieces over and default to 0 so upright things stay upright unless you ask. Targets follow the same rule as Re-Settle: your selection if you have one (a selected pile anchor expands to its children, so the pieces vary individually instead of the pile swinging as a lump), otherwise the last pile generated. Rotation only - the engine has no scale setter, and position jitter is what Scatter Radius already does. Undoable.

RECIPES save the whole row list plus scatter radius and placement tag. Export All Recipes / Import Recipes move them through PrefabCreatorTool\\Exports\\PileRecipes. Import keeps YOUR copy on a name clash rather than overwriting, and refuses a file that parses but has no entry with a prefab name - that would import as a recipe that loads fine and then generates nothing.
