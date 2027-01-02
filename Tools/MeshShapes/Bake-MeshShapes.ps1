<# Bake-MeshShapes.ps1 - writes the triangles of outer meshes (mountains, borders, cliffs without
   collision) to small .bshape files, so the Placement tools can land pieces on their real
   surface. The engine can only ray-test collision bodies; these meshes have none.

   Run with Windows PowerShell 5.1. Needs the TpacTool fork (-TpacBin) and the Modding Kit
   asset packages (-Assets).  Read-only on the game files.

   Which meshes: name contains mountain / outer / border / cliff (or -Names given), no bo_<name>
   collision body in the packages, at least -MinTris triangles at LOD 0, not UI / gates / world map.

   File format (little endian): "BSH1", int32 vertexCount, int32 triangleCount,
   vertexCount * 3 float32 (x y z, mesh local), triangleCount * 3 int32 (vertex indices). #>
param(
  [string]$Assets = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\Native\EmAssetPackages',
  [Parameter(Mandatory = $true)][string]$TpacBin,   # folder with the TpacTool 0.4.2 fork's DLLs
  [string]$Out = (Join-Path $PSScriptRoot '..\..\src\BannerlordSceneToolkit\PrefabSwapperTool\MeshShapes'),
  [string]$Pattern = 'mountain|outer|border|cliff',
  [string]$Exclude = 'gate|gui_|_ui_|icon|pic_|text_box|rain|column|worldmap|main_map|map_mountain|_wm$|_test$',
  [string[]]$Names,
  [int]$MinTris = 100
)
$ErrorActionPreference = 'Stop'
# A compiled handler: a script block here can call itself without end (stack overflow) when
# PowerShell itself asks for an assembly while the block runs.
Add-Type -TypeDefinition 'using System;using System.IO;using System.Reflection;public static class TpacResolve{public static string Dir;public static void Hook(){AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{var n=new AssemblyName(e.Name).Name;var p=Path.Combine(Dir,n+".dll");return File.Exists(p)?Assembly.LoadFrom(p):null;};}}'
[TpacResolve]::Dir = $TpacBin; [TpacResolve]::Hook()
Get-ChildItem $TpacBin -Filter *.dll | ForEach-Object { try { [void][Reflection.Assembly]::LoadFrom($_.FullName) } catch {} }
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$mgr = New-Object TpacTool.Lib.AssetManager
$mgr.Load([IO.DirectoryInfo]$Assets)
$bodies = New-Object 'System.Collections.Generic.HashSet[string]'
$metas = @{}
foreach ($a in $mgr.LoadedAssets) {
  $t = $a.GetType().Name
  if ($t -eq 'PhysicsShape') { [void]$bodies.Add($a.Name.ToLowerInvariant()) }
  elseif ($t -eq 'Metamesh' -and -not $metas.ContainsKey($a.Name)) { $metas[$a.Name] = $a }
}
Write-Host "loaded $($mgr.LoadedAssets.Count) assets: $($metas.Count) metameshes, $($bodies.Count) bodies"
$done = 0; $skipped = 0; $bytes = 0
foreach ($name in ($metas.Keys | Sort-Object)) {
  if ($Names) { if ($Names -notcontains $name) { continue } }
  else {
    if ($name -notmatch $Pattern -or $name -match $Exclude) { continue }
    if ($bodies.Contains(('bo_' + $name).ToLowerInvariant())) { continue }
  }
  $mm = $metas[$name]
  $verts = New-Object 'System.Collections.Generic.List[single]'
  $idx = New-Object 'System.Collections.Generic.List[int]'
  try {
    foreach ($m in $mm.Meshes) {
      if ($m.Lod -ne 0) { continue }
      $vs = $m.VertexStream.Data
      if (-not $vs -or -not $vs.Positions -or -not $vs.Indices) { continue }
      $base = [int]($verts.Count / 3)
      foreach ($p in $vs.Positions) { $verts.Add([single]$p.X); $verts.Add([single]$p.Y); $verts.Add([single]$p.Z) }
      foreach ($i in $vs.Indices) { $idx.Add($base + [int]$i) }
    }
  } catch { Write-Host "  $name : read failed: $($_.Exception.Message)"; $skipped++; continue }
  $tris = [int]($idx.Count / 3)
  if ($tris -lt $MinTris -and -not $Names) { $skipped++; continue }
  $file = Join-Path $Out ($name.ToLowerInvariant() + '.bshape')
  $fs = [IO.File]::Create($file); $bw = New-Object IO.BinaryWriter($fs)
  try {
    $bw.Write([Text.Encoding]::ASCII.GetBytes('BSH1')); $bw.Write([int]($verts.Count / 3)); $bw.Write($tris)
    $va = $verts.ToArray(); $buf = New-Object byte[] ($va.Length * 4); [Buffer]::BlockCopy($va, 0, $buf, 0, $buf.Length); $bw.Write($buf)
    $ia = $idx.ToArray(); $buf = New-Object byte[] ($tris * 12); [Buffer]::BlockCopy($ia, 0, $buf, 0, $buf.Length); $bw.Write($buf)
  } finally { $bw.Close() }
  $bytes += (Get-Item $file).Length; $done++
  Write-Host ("  {0}: {1} verts, {2} tris" -f $name, ($verts.Count / 3), $tris)
}
Write-Host ("baked {0} shape file(s), {1:N1} MB, skipped {2} -> {3}" -f $done, ($bytes / 1MB), $skipped, $Out)
