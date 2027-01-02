using System;
using System.Collections.Generic;
using System.IO;
using MaterialSwapTool.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using Path = System.IO.Path;
using BinaryWriter = System.IO.BinaryWriter;
using EntitySelector = MaterialSwapTool.Core.EntitySelector;
using TaleWorlds.MountAndBlade;

namespace BannerlordSceneToolkit
{
    // Some scene data has no live editing calls: painted flora (flora.bin) and the terrain layer
    // list (scene.xscene). Tools that change those do it on the files, through this:
    //   save the scene -> back the files up -> edit them -> open the same scene again (which reloads it).
    // One job at a time. Tick() runs every editor frame and walks the steps.
    public static class SceneRoundTrip
    {
        public static bool Busy => _step != Step.Idle;
        public static string Status { get; private set; } = "";
        public static string LastResult { get; private set; } = "";
        public static string LastBackupDir { get; private set; }
        // Goes up by one each time a job ends, so panels can pick the result up.
        public static int Finished { get; private set; }

        private enum Step { Idle, WaitSave, WaitClosed, Edit, WaitOpen, Settle }
        private static Step _step = Step.Idle;
        private static float _t, _stable;
        private static string _name, _dir, _label;
        private static string[] _files;
        private static Func<string, string> _edit;
        private static Vec3 _cam;
        private static bool _haveCam;
        private static DateTime _xsceneBefore;
        private static long _lastLen;
        private static string _editMessage;
        private static bool _editFailed;

        public static string GameRoot()
        {
            string b = null;
            try { b = Utilities.GetBasePath(); } catch { }
            if (string.IsNullOrEmpty(b)) b = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..");
            try { b = Path.GetFullPath(b); } catch { }
            return b;
        }

        // Folder of the open scene's files, or null.
        public static string SceneDir(Scene scene)
        {
            if (scene == null) return null;
            string name; string mp = null;
            try { name = scene.GetName(); } catch { return null; }
            try { mp = scene.GetModulePath(); } catch { }
            if (string.IsNullOrEmpty(name)) return null;
            string root = GameRoot();
            var tries = new List<string>();
            if (!string.IsNullOrEmpty(mp))
            {
                string m = mp.Replace("$BASE/", root.TrimEnd('/', '\\') + "/").Replace('/', Path.DirectorySeparatorChar);
                tries.Add(Path.Combine(m, "SceneObj", name));
                tries.Add(Path.Combine(m, "SceneEditData", name));
            }
            foreach (var t in tries)
                if (File.Exists(Path.Combine(t, "scene.xscene"))) return t;
            try
            {
                foreach (var mod in Directory.GetDirectories(Path.Combine(root, "Modules")))
                {
                    string t = Path.Combine(mod, "SceneObj", name);
                    if (File.Exists(Path.Combine(t, "scene.xscene"))) return t;
                }
            }
            catch { }
            return null;
        }

        public static string BackupRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "BannerlordSceneToolkit", "FileEditBackups");

        // files: names inside the scene folder that the edit will change (they are copied to a
        // backup folder first). edit gets the scene folder and returns a message for the user;
        // throwing means "nothing was changed" and the message is shown as a failure.
        public static bool Start(string label, string[] files, Func<string, string> edit, out string error)
        {
            error = null;
            if (Busy) { error = "Another file edit is still running."; return false; }
            if (!EntitySelector.HasOpenScene) { error = "No scene is open."; return false; }
            var scene = EntitySelector.CurrentScene;
            string dir = SceneDir(scene);
            if (dir == null) { error = "Could not find this scene's folder on disk. Save the scene once, then try again."; return false; }
            _name = scene.GetName(); _dir = dir; _label = label; _files = files ?? new string[0]; _edit = edit;
            try { _cam = scene.LastFinalRenderCameraPosition; _haveCam = true; } catch { _haveCam = false; }
            string x = Path.Combine(dir, "scene.xscene");
            _xsceneBefore = File.GetLastWriteTimeUtc(x);
            _lastLen = -1; _stable = 0f; _t = 0f; _editMessage = null; _editFailed = false;
            Status = label + ": saving the scene...";
            Log.Info("[RoundTrip] " + label + " on " + dir);
            bool ok = false;
            try { ok = MBTestRun.SaveScene(); } catch (Exception ex) { error = "Saving the scene failed: " + ex.Message; return false; }
            Log.Info("[RoundTrip] SaveScene returned " + ok);
            _step = Step.WaitSave;
            return true;
        }

        public static void Tick(float dt)
        {
            if (_step == Step.Idle) return;
            _t += Math.Max(dt, 0.001f);
            try { TickInner(dt); }
            catch (Exception ex)
            {
                Log.Error("[RoundTrip] " + ex);
                End(_label + " stopped with an error: " + ex.Message + (LastBackupDir != null ? " Backup of the files: " + LastBackupDir : ""));
            }
        }

        private static void TickInner(float dt)
        {
            string x = Path.Combine(_dir, "scene.xscene");
            switch (_step)
            {
                case Step.WaitSave:
                {
                    // Saved = the scene file has a new write time and has stopped growing.
                    var fi = new FileInfo(x);
                    bool written = fi.Exists && fi.LastWriteTimeUtc > _xsceneBefore;
                    if (written)
                    {
                        if (fi.Length == _lastLen) _stable += dt; else { _stable = 0f; _lastLen = fi.Length; }
                        // The scene is not closed first: closing it drops the editor back to the main
                        // menu (tested 2026-12-31), and opening the same scene again reloads its files.
                        if (_stable >= 0.8f) { _step = Step.Edit; _t = 0f; return; }
                    }
                    else if (_t > 45f) { End(_label + ": the scene did not save within 45 seconds, so nothing was changed."); return; }
                    return;
                }
                case Step.WaitClosed:
                {
                    if (_t < 1.0f) return;
                    bool open = false;
                    try { LiveScene.Invalidate(); open = EntitySelector.HasOpenScene && EntitySelector.CurrentScene.GetName() == _name; } catch { }
                    if (open && _t < 15f) return;
                    _step = Step.Edit; _t = 0f;
                    return;
                }
                case Step.Edit:
                {
                    Status = _label + ": changing the files...";
                    string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    string bdir = Path.Combine(BackupRoot, _name + "_" + stamp);
                    Directory.CreateDirectory(bdir);
                    foreach (var f in _files)
                    {
                        string src = Path.Combine(_dir, f);
                        if (File.Exists(src)) File.Copy(src, Path.Combine(bdir, f), true);
                    }
                    LastBackupDir = bdir;
                    try { _editMessage = _edit(_dir); }
                    catch (Exception ex)
                    {
                        _editFailed = true;
                        _editMessage = ex.Message;
                        Log.Error("[RoundTrip] edit failed, restoring files: " + ex);
                        foreach (var f in _files)
                        {
                            string b = Path.Combine(bdir, f);
                            if (File.Exists(b)) File.Copy(b, Path.Combine(_dir, f), true);
                        }
                    }
                    Status = _label + ": opening the scene again...";
                    bool ok = false;
                    try { ok = MBTestRun.OpenScene(_name); } catch (Exception ex) { Log.Error("[RoundTrip] OpenScene threw: " + ex); }
                    Log.Info("[RoundTrip] OpenScene(" + _name + ") returned " + ok);
                    _step = Step.WaitOpen; _t = 0f;
                    return;
                }
                case Step.WaitOpen:
                {
                    if (_t < 3f) return;
                    bool ready = false;
                    try { LiveScene.Invalidate(); ready = EntitySelector.HasOpenScene && EntitySelector.CurrentScene.GetName() == _name && EntitySelector.CurrentScene.IsLoadingFinished(); } catch { }
                    if (!ready)
                    {
                        if (_t > 180f) End(_label + ": the files were changed but the scene did not come back by itself. Open '" + _name + "' from the scene list. " + _editMessage);
                        return;
                    }
                    _step = Step.Settle; _t = 0f;
                    return;
                }
                case Step.Settle:
                {
                    if (_t < 1.0f) return;
                    if (_haveCam)
                    {
                        try
                        {
                            var now = EntitySelector.CurrentScene.LastFinalRenderCameraPosition;
                            var d = _cam - now;
                            if (d.Length > 0.5f && d.Length < 100000f) MBEditor.ApplyDeltaToEditorCamera(d);
                        }
                        catch { }
                    }
                    End(_editFailed
                        ? _label + " failed, nothing was changed: " + _editMessage
                        : _editMessage + " Undo: the files from before are in " + LastBackupDir);
                    return;
                }
            }
        }

        private static void CloseScene()
        {
            Status = _label + ": closing the scene...";
            bool ok = false;
            try { ok = MBTestRun.CloseScene(); } catch (Exception ex) { Log.Error("[RoundTrip] CloseScene threw: " + ex); }
            Log.Info("[RoundTrip] CloseScene returned " + ok);
            _step = Step.WaitClosed; _t = 0f;
        }

        private static void End(string message)
        {
            _step = Step.Idle;
            Status = "";
            LastResult = message;
            Finished++;
            Log.Info("[RoundTrip] " + message);
            try { MBEditor.AddEditorWarning(message); } catch { }
        }

        // Puts the files of a backup folder back (same save -> close -> copy -> open route).
        public static bool RestoreLast(out string error)
        {
            error = null;
            string b = LastBackupDir;
            if (b == null || !Directory.Exists(b)) { error = "There is no file edit from this session to take back."; return false; }
            var names = new List<string>();
            foreach (var f in Directory.GetFiles(b)) names.Add(Path.GetFileName(f));
            string from = b;
            return Start("Take back last file edit", names.ToArray(), dir =>
            {
                foreach (var n in names) File.Copy(Path.Combine(from, n), Path.Combine(dir, n), true);
                return "Put back " + names.Count + " file(s) from before the last edit.";
            }, out error);
        }
    }
}
