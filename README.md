# Bannerlord Scene Toolkit

New here? The [quick start](#installing) covers which release to download for your game version and the three install steps.
The [hotkeys](#hotkeys) table lists every panel key (F3 through F9) and the editing shortcuts.
In a hurry: the [quick FAQ](#quick-faq) below has the install steps and the shortcuts on one screen.
For what each button does, see the [User Guide](docs/scene-toolkit/in-editor/USER-GUIDE.md) or the [tutorial video](#tutorial-video).

## Quick FAQ

**How do I install it?**

1. Check your game version (bottom of the launcher) and download the matching zip from the
   [release table](#which-release-for-which-game-version). You need the Modding Kit DLC.
2. Copy the `BannerlordSceneToolkit` folder from the zip into `...\Mount & Blade II Bannerlord\Modules\`.
3. Tick **Bannerlord Scene Toolkit** in the launcher's mod list and start the editor.

**Nothing shows up when I press the keys.** Windows probably blocked the downloaded DLLs:
see [If the toolkit doesn't load](#steps).

**Which key opens what?**

| Key | Panel |
|-----|-------|
| F3 | Pile Generator and scatter brush |
| F4 | Placement: align to a line, drop, settle, pile |
| F5 | Prefab Creator, prefab swapper |
| F6 | Distribution, mirror, rotate |
| F7 | Scene Analyzer |
| F8 | Material Swap |
| F9 | Backups, shortcut switches, documentation |

**What are the shortcuts I will use most?**

| Key | Action |
|-----|--------|
| Shift+End | Settle the selection onto what is under it |
| Ctrl+End | Drop the selection straight down |
| Ctrl+Shift+End | Pile the selection |
| Ctrl+F4 | Set the line from the selection (nothing selected: pick 2 points; Esc cancels) |
| Shift+F4 / Ctrl+Shift+F4 | Align to the line / align and snap onto it |
| Shift+Home | Align, snap and resize to the line |
| Left Ctrl (held, brush on) | Paint with the F3 scatter brush |
| Shift+O | Isolate the selection |
| Shift+R | Repeat the last move, rotation or copy |
| Ctrl+Shift+P | Select the whole prefab |

The full list is under [Hotkeys](#hotkeys).

**Where is the manual?** Most panels have a **Documentation** button; the same text is in the
[User Guide](docs/scene-toolkit/in-editor/USER-GUIDE.md).

---

## End of Support Notice - Nov 17th, 2026.

I recently released updates to both the Bannerlord Scene Toolkit (update compatibility, new features) and the Blenderlord reference files.

Out of protest to TaleWorlds' abrupt decision to revoke the ability to release updates on the Steam workshop, further support for these tools is being ended. Existing packages remain available but no future patches or improvements will be released. I encourage any users of these tools who share my concerns to leave a negative review on Steam and encourage others to do so as well.

I previously demonstrated a Blender add-on which automates the process of managing skeletons/armatures for export, cloth sim masking, cloth sim mesh creation, and female/slim (gloved) variant creation. These tools were not released and - out of protest to TW's mismanagement of the Steam Workshop - will not be released.

I have also built a server-side fix for bots on TDM (bots showing up in the wrong team's colors, broken respawns and bot counts) and working, properly synced elevators for native multiplayer, neither of which needs a client download. These were not released and - out of protest to TW's mismanagement of the Steam Workshop - will not be released.

This is in response to TW's refusal to maintain the basic playability of the game for the multiplayer community. This is a game that some people paid money for primarily for multiplayer and TW seems to have no regard for them. TW has essentially gone out of their way to inconvenience multiplayer events by first freezing the workshop for 6 weeks, and then releasing an update to the game. No clarification on who made the decisions - TaleWorlds, Valve - has been shared, no ETA for a fix has been shared, and though they have been asked tens of times to allow specific popular multiplayer mods to have a manually reviewed, expedited approval on multiple platforms, all of these requests have been entirely ignored.

TW has failed to release basic bug fixes for years (invisible trees when using layer flora, weapon highlighting broke with War Sails alongside a dozen other unintended changes, there are still several objects in base game which have a flipped physics shape/completely incorrect collision meshes - many years after release), and has consistently, actively worsened the game for the multiplayer community with almost every release for the last 12 months. These issues with the Steam workshop have been a major concern for every major NA and EU event runner - HCA/HRBH, Calradic Campaign (NA), CI, BRE (EU) - and we have all asked for basic accommodations and interim solutions. While they share our frustrations, no actual promises are being made. I have expended an enormous effort in outreach, going so far as to offer to spend my own time and money to assist TW in developing an automated approval system, and have been either ignored or dismissed with every proposed solution.

---

Editor tooling for **Mount & Blade II: Bannerlord** scene editing, running inside the game's
own scene editor (the Modding Kit / `Win64_Shipping_wEditor` build) as a single module.

Tools:
Material swapping and recoloring with presets (replace all materials correctly across multiple
entities with a single "Apply" click instead of manually overriding the materials on all individual
layers yourself), recoloring tool (apply color factors to all layers), and built-in rule presets 
which define how materials get changed. These rule sets can support weighted randomness, so if you
override an entire scene there can be different types of overrides at the end state for the same
input material (only one final rule set applies to a single target prefab, but it can vary across 
prefabs, if you use the right syntax on the rules for weighting). 

Prefab swapping and distribution tools (distribute entities into a grid, along a path, onto a surface), true 
mirroring and rotation about a chosen point (avoids scaling negatively along an axis to mirror). 
Prefab creation tools (manipulate origin positions) and a pile generator to scatter
entities randomly along a surface or surrounding a point. Also contains a scene analyzer with
battle, skirmish and siege requirement checks and one-click fixes. 

Automatic scene-file backups with retention. And a set of editor shortcuts the editor itself lacks:
isolate (hide everything else), repeat last transform (or repeat clone+translate with Shift+R similar to Blender), 
numeric transform, select whole prefab (my favorite one - Ctrl+Shift+P), grow selection sphere. 

Built for Calradic Campaign event maps but usable on any scene. The entirety of the Calradic Campaign #88 map
was made with heavy use of this tool, it has been used successfully on a real map. However, you use this tool
at your own risk; no warranty is expressly granted or implied.

New to multiplayer mapping? [docs/misc/MAPPING-GUIDE.md](docs/misc/MAPPING-GUIDE.md) has the MP scene
checklist (spawns, borders, flags, envmap, QA passes), Native scenes worth studying, and heightmap workflows.

![The five panels: Prefab Creator (F5), Distribution (F6), Scene Analyzer (F7), Material Swap (F8), Backups (F9)](images/panels-1.jpg)

![Material Swap Tool applying an Empire-to-Aserai preset to a gatehouse](images/panels-2.jpg)

![Placement panel (F4): align to a line, drop, settle and pile](images/placement-f4.jpg)

![Pile Generator (F3) with the Pile Look fly-out and its preset list](images/pile-generator-f3.jpg)

## Tutorial video

A full walkthrough of every panel and button (2 h 31 m, chaptered):

[![Bannerlord Scene Toolkit tutorial](https://i.ytimg.com/vi/f1uzZ-qQm3c/hqdefault.jpg)](https://www.youtube.com/watch?v=f1uzZ-qQm3c)

https://www.youtube.com/watch?v=f1uzZ-qQm3c

The video shows the v0.8.0 build (2026-08-23). Everything added since is in
[docs/scene-toolkit/CHANGELOG.md](docs/scene-toolkit/CHANGELOG.md); a transcript with chapter headings is in
[docs/scene-toolkit/TUTORIAL-TRANSCRIPT.md](docs/scene-toolkit/TUTORIAL-TRANSCRIPT.md).

## Hotkeys

| Key | Panel |
|-----|-------|
| F3 | Pile Generator: layered piles around a point or over a surface, scatter brush, per-row size, pile looks (material and color per pile), saved recipes |
| F4 | Placement: align / snap / resize to a line, drop, settle (with lean and contact count), pile; lands on terrain, collision and outer meshes |
| F5 | Prefab Creator: new prefab, origin tools, prefab swapper and swap sets |
| F6 | Distribution: in grid, along path, onto surface; mirror; rotate |
| F7 | Scene Analyzer: full scan, battle / skirmish / siege checks, fixes, tagging tools, scene diff, statistics, light list |
| F8 | Material Swap: rules, presets, infer from an entity, continuous recolor, culture generator, mesh blend check |
| F9 | Backups, notifications, keyboard shortcut switches, documentation |

Optional shortcuts, all switchable from F9 > Shortcuts:

| Key | Action |
|-----|--------|
| Shift+End / Ctrl+End / Ctrl+Shift+End | Settle / drop / pile the selection (F4 settings apply) |
| Ctrl+F4 | Set the placement line from the selection; with nothing selected, pick 2 points (Esc cancels) |
| Shift+F4 / Ctrl+Shift+F4 / Shift+Home | Align to the line / align + snap / align + snap + resize |
| Shift+O | Isolate the selection (hide everything else); press again to restore. Survives save, reload and test mode |
| Shift+R | Repeat the last recorded move, rotation or shift-drag copy on the current selection |
| Ctrl+Shift+T, or type a digit right after a gizmo drag | Numeric transform: exact move or rotate, world or local axis |
| Ctrl+Shift+P | Promote the selection to its top-level prefab roots |
| Ctrl+Numpad+/- | Grow/shrink the selection by proximity, live radius |
| Ctrl/Shift+Backspace | Clear the focused text field |
| Ctrl+Minus / Ctrl+Equals / Ctrl+0 | Panel size (number row, with a panel focused) |
| Ctrl+Alt+0 | Pop every open panel back to the centre of the screen |

Most panels have a **Documentation** button. That in-editor guide is the full feature
reference and is kept in sync with the code (source: `MaterialSwapTool/GUI/DocumentationVM.cs`).

The same in-editor text is on GitHub in [docs/scene-toolkit/in-editor/](docs/scene-toolkit/in-editor/USER-GUIDE.md),
regenerated from the code on every update. To search all the documentation at once, or to
ask an AI about the toolkit, download the single file
[SCENE-TOOLKIT-DOCS-ALL-IN-ONE.md](docs/scene-toolkit/SCENE-TOOLKIT-DOCS-ALL-IN-ONE.md). The
[Scene Toolkit docs index](docs/scene-toolkit/README.md) lists everything.

## Installing

Requirements: Mount & Blade II: Bannerlord with the **Modding Kit** DLC installed (the
toolkit runs in the editor build, not the game client). Harmony is bundled; nothing else to
install.

### Which release for which game version

Pick the release that matches your Bannerlord / Modding Kit version. The Modding Kit always
has the same version number as the game.

| Toolkit release | Bannerlord / Modding Kit version | Notes |
|-----------------|----------------------------------|-------|
| [v0.11.0](https://github.com/fiefevictionnotice/BannerlordSceneToolkit/releases/tag/v0.11.0) (latest) | v1.5.8 | Adds F2 help, 99 pile presets with sink and random size, Decoration Sets, Too-close Flora, Terrain Layer Presets, Weapon Assembler, Wind Sway, spawn visual preview and the Seasons tab. Not tried on v1.5.7. |
| [v0.10.0](https://github.com/fiefevictionnotice/BannerlordSceneToolkit/releases/tag/v0.10.0) | v1.5.7 | Adds the F3 Pile Generator window with scatter brush and pile looks, and the F4 Placement panel (align, drop, settle, pile, outer meshes). Not tried on v1.4.8. |
| [v0.9.1](https://github.com/fiefevictionnotice/BannerlordSceneToolkit/releases/tag/v0.9.1) | v1.5.7 | v0.9.0 plus two editor-crash fixes (siege machines, tags of 64+ characters). Not tried on v1.4.8. |
| [v0.9.0](https://github.com/fiefevictionnotice/BannerlordSceneToolkit/releases/tag/v0.9.0) | v1.5.7 | Built and tested against v1.5.7. Use v0.9.1 instead. |
| [v0.8.1](https://github.com/fiefevictionnotice/BannerlordSceneToolkit/releases/tag/v0.8.1) | v1.4.8 | On v1.5.7, Distribute along path places every copy without rotation. Use v0.9.1 there. |

All releases: [Releases page](https://github.com/fiefevictionnotice/BannerlordSceneToolkit/releases).
To see your game version, look at the bottom of the launcher, or open
`bin\Win64_Shipping_Client\Version.xml` in the game folder.

### Steps

1. Download the release zip for your game version (table above; the newest is at [Releases](https://github.com/fiefevictionnotice/BannerlordSceneToolkit/releases/latest)) and copy the `BannerlordSceneToolkit` folder into
   `...\Mount & Blade II Bannerlord\Modules\`.
2. Copy `tool_toggles.txt` into `Documents\Mount and Blade II Bannerlord\BannerlordSceneToolkit\`
   (create the folder). Optional: the module writes a default on first run.
3. Enable **Bannerlord Scene Toolkit** in the launcher's mod list, start the editor, and press
   F3 through F9.

**If the toolkit doesn't load** (no panels, or the launcher reports an error loading
`BannerlordSceneToolkit.dll`), Windows may have blocked the DLLs because they came from a
downloaded zip. Right-click each `.dll` in `Modules\BannerlordSceneToolkit\bin\Win64_Shipping_wEditor\`,
choose **Properties**, tick **Unblock** and click OK. Or unblock the whole folder in one go
from PowerShell:

```
Get-ChildItem "...\Mount & Blade II Bannerlord\Modules\BannerlordSceneToolkit" -Recurse | Unblock-File
```

Unblocking the zip itself (Properties > Unblock) before extracting it avoids this.

`release/README.txt` is the same install guide as shipped in the zip, with the panel-size and
panel-position notes.

## Building from source

Requirements: the game installed with the editor binaries (`bin\Win64_Shipping_wEditor`),
.NET SDK (the project targets `net472`, x64, C# latest). The game path is the `BannerlordDir`
property in `src/BannerlordSceneToolkit/BannerlordSceneToolkit.csproj`; override it on the
command line if yours differs:

```
dotnet build src/BannerlordSceneToolkit/BannerlordSceneToolkit.csproj -c Release -p:SkipDeploy=true
dotnet build src/BannerlordSceneToolkit/BannerlordSceneToolkit.csproj -c Release "-p:BannerlordDir=D:\Steam\steamapps\common\Mount & Blade II Bannerlord"
```

A plain build deploys straight into the game's `Modules\BannerlordSceneToolkit` folder (DLL,
GUI prefabs, brushes, reference data, built-in presets). **Never run a deploying build while
the editor is open**: the deploy copies data files before the DLL, so a build that fails on
the locked DLL has already left an XML/DLL mismatch in the live module. Use `-p:SkipDeploy=true`
for compile checks.

`Tools/Package-SceneToolkit.ps1` assembles the release zip from the deployed module.

## Repository layout

```
src/BannerlordSceneToolkit/   The module: one csproj, Core/ plus three tool folders
  Core/                       Shared pieces (undo, backups glue, cursor, panel recentre, ...)
  MaterialSwapTool/           F7 + F8 + F9 and most shared infrastructure
  PrefabSwapperTool/          F6
  PrefabCreatorTool/          F5
  _Module/SubModule.xml       Module manifest
docs/scene-toolkit/           The toolkit's docs: in-editor guide (exported), changelog, known issues,
                              roadmap, troubleshooting, tutorial transcript, ALL-IN-ONE file
docs/misc/                    Other docs: MP mapping guide
Tools/                        Packaging, standalone scene backup, export sync
release/                      The README and tool_toggles.txt shipped in the zip
guides/                       Community 3D art and scene guides, with sources
```

## Runtime data

Each tool keeps its data under `Documents\Mount and Blade II Bannerlord\<ToolName>\`:
logs (`tool.log`, rolled at 10 MB), scene backups (`MaterialSwapTool\Backups`, one folder per
scene), presets, palettes, categories, cultures, swap sets, pile recipes. Scene backups copy
the **saved** `scene.xscene` / `terrain.bin` / `terrain_ed.bin` on a timer, on scene switch
and before destructive operations. They are a safety net, not a substitute for your own
backups.

## Known issues and roadmap

[docs/scene-toolkit/KNOWN-ISSUES.md](docs/scene-toolkit/KNOWN-ISSUES.md) lists engine limitations the toolkit works
around (scale never carries over an instantiate-based swap; copies of unsaved prefabs are not
click-selectable until the scene is saved; runtime physics changes need a reload) and the
items awaiting live verification. [docs/scene-toolkit/ROADMAP.md](docs/scene-toolkit/ROADMAP.md) is the canonical list
of planned, deferred and retired features.

## Guides

[guides/](guides/README.md) holds 16 guides compiled from six years of the #bl-3d-art and #bl-scenes channels of the Mount & Blade Modding Discord:
- 3D art: materials, meshes and LODs, rigged armour, weapons, cloth and physics, characters.
- Scenes: setup and files, terrain and flora, navmesh, sieges, entities and prefabs, lighting, multiplayer, the campaign map, and troubleshooting.

Every finding credits its author and links back to the original message.

## Related projects

- **[blenderlord-reference-materials](https://github.com/fiefevictionnotice/blenderlord-reference-materials):** Blender 4.4 reference files rebuilt from Bannerlord's own scene and prefab data (buildings, physics shapes, materials, polycount tables), plus the human skeleton and body reference meshes.
- **[docs.bannerlordmodding.lt](https://docs.bannerlordmodding.lt/):** the community modding wiki. I have no affiliation with this website, but I still want to point people to it as a useful resource.

## Credits

Scene Analyzer checks were ported from the community **BannerlordSceneAnalyzer** PowerShell
project; the Skirmish and editor-spawn checks come from **Gotha's BL_AddTestScene** mod.
Harmony by Andreas Pardeike. Everything else by Fief Eviction Notice (thanks to Claude).

## License

**CC BY-NC 4.0** with one additional permission. You may use, share and modify the toolkit
for non-commercial purposes with credit to Fief Eviction Notice. Additionally, a private
individual may use it for a submission to a **publicly announced TaleWorlds competition
that is open to public submissions**, prizes included; private or unannounced events and
organizational use do not qualify. Full text, including the exact wording of that
permission, in [LICENSE.md](LICENSE.md). TaleWorlds' Mod Tools EULA applies in addition.
