using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using TaleWorlds.Engine;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace MaterialSwapTool.Core
{
    // Ctrl+Shift+K - preview a multiplayer spawn visual without joining a server.
    //
    // Puts a posed stand-in figure on EVERY spawn visual point (an entity tagged sp_visual_<i>,
    // sp_visual_attacker_<i> or sp_visual_defender_<i>, which is what
    // MultiplayerMissionAgentVisualSpawnComponent looks up) and moves the editor camera to where
    // the game's camera sits while the class-select screen shows your character.
    //
    // Camera numbers are from MissionScreen.UpdateCamera (1.5.8), the "agentVisualToFollow" case:
    //   bearing   = character facing + 180 deg (camera in front, looking back at the character)
    //   elevation = 0.15 rad
    //   distance  = max(1.25 + combat camera distance setting, 0.48)       (on foot)
    //   target    = feet + 1.0 m up + camera-up * 0.7 * cos(1/((distance-0.2)*30+20))^3500
    //   position  = target + camera-back * distance
    //   lens      = 65 deg vertical. The editor's own lens cannot be changed from here, so the
    //               framing is close but not identical; position and direction are the game's.
    //
    // The editor only lets code SHIFT its camera (MBEditor.ApplyDeltaToEditorCamera). Turning it
    // needs a real right-mouse drag, so this sends one itself: right button down in the middle
    // of the window, small relative moves in a measured loop until the view direction matches,
    // button up, cursor put back. It runs only after the hotkey, only while the editor window is
    // in front, and Esc stops it.
    //
    // The figure is the Hart statue figure (human_skeleton + body meshes + skinned_mesh_viewer)
    // at normal size with the unarmed idle pose the game uses for spawn visuals
    // (act_walk_idle_unarmed -> stand_non_combat). It is flagged DontSaveToScene.
    public static class SpawnVisualPreview
    {
        public const string DummyPrefab = "stk_spawn_visual_dummy";
        private const string IdleAnimation = "stand_non_combat";
        private const string TagPrefix = "sp_visual_";
        private const float ToleranceDeg = 0.3f;

        private enum Phase { Idle, WaitKeys, Press, Step, Release, Final, Report }
        private static Phase _phase = Phase.Idle;
        private static int _wait, _iter, _noResponse, _ticksInPhase;
        private static readonly List<GameEntity> _dummies = new List<GameEntity>();
        private static UIntPtr _dummyScene;
        private static int _index = -1;
        private static string _label = "";
        private static Vec3 _camPos, _camTarget;
        private static float _targetYaw, _targetPitch, _distance;
        private static float _kx = 0.32f, _ky = 0.32f, _sx = 1f, _sy = 1f;   // degrees per pixel, direction
        private static float _prevEy, _prevEp; private static int _lastDx, _lastDy;
        private static bool _rmbDown, _cursorSaved; private static POINT _savedCursor;
        private static string _turnNote = "";

        public static void Tick()
        {
            try
            {
                bool ctrl = Input.IsKeyDown(InputKey.LeftControl) || Input.IsKeyDown(InputKey.RightControl);
                bool shift = Input.IsKeyDown(InputKey.LeftShift) || Input.IsKeyDown(InputKey.RightShift);
                bool alt = Input.IsKeyDown(InputKey.LeftAlt) || Input.IsKeyDown(InputKey.RightAlt);
                if (_phase == Phase.Idle && ShortcutSettings.Current.SpawnVisualEnabled && !EditorNavigation.TextFieldHasFocus())
                {
                    if (BannerlordSceneToolkit.Keybinds.Pressed("spawnvisual.clear")) { Clear("Spawn visual preview off."); return; }
                    if (BannerlordSceneToolkit.Keybinds.Pressed("spawnvisual")) { Start(); return; }
                }
                var bound = BannerlordSceneToolkit.Keybinds.Get("spawnvisual");
                if (_phase != Phase.Idle) Advance(ctrl || shift || alt || (bound != null && Input.IsKeyDown(bound.Key)));
            }
            catch (Exception ex)
            {
                Abort();
                Log.Warn("[SpawnVisual] failed: " + ex);
                try { MBEditor.AddEditorWarning("Spawn visual preview failed: " + ex.Message); } catch { }
            }
        }

        // ---------------------------------------------------------------- start / stop

        // The game only ever puts the CAMERA on point 0: the local player always takes slot 0
        // (VisualSpawnFrameSelectionHelper sets _visualSpawnPointUsers[0] = my peer), and points
        // 1-5 are where teammates' figures stand. So every press shows the whole line-up - a
        // figure on each point - seen from point 0. A side-specific point (sp_visual_attacker_N /
        // sp_visual_defender_N) replaces the plain one for that side, exactly as in the game;
        // when a scene has those, pressing again steps through plain -> attacker -> defender.
        private static readonly string[] SetPrefixes = { "sp_visual_", "sp_visual_attacker_", "sp_visual_defender_" };
        private static readonly string[] SetNames = { "", "attacker side", "defender side" };

        private static void Start()
        {
            var scene = EntitySelector.CurrentScene;
            if (!EntitySelector.HasOpenScene) { MBEditor.AddEditorWarning("Spawn visual preview: no scene open."); return; }

            var byTag = new Dictionary<string, GameEntity>(StringComparer.OrdinalIgnoreCase);
            foreach (var pt in FindPoints(scene)) if (!byTag.ContainsKey(pt.Tag)) byTag[pt.Tag] = pt.Entity;

            // Which line-ups exist: plain always (if any point at all), a side only if it has its own points.
            var sets = new List<int>();
            for (int s = 0; s < 3; s++)
            {
                bool any = false;
                for (int i = 0; i < 6 && !any; i++) any = byTag.ContainsKey(SetPrefixes[s] + i);
                if (any || (s == 0 && byTag.Count > 0)) sets.Add(s);
            }

            var spots = new GameEntity[6];
            int count = 0;
            if (sets.Count > 0)
            {
                _index++;
                if (_index >= sets.Count) { Clear("Spawn visual preview off. Press again to show it again."); return; }
                int set = sets[_index];
                for (int i = 0; i < 6; i++)
                {
                    if (!byTag.TryGetValue(SetPrefixes[set] + i, out spots[i])) byTag.TryGetValue(SetPrefixes[0] + i, out spots[i]);
                    if (spots[i] != null) count++;
                }
                _label = (SetNames[set].Length > 0 ? SetNames[set] + ", " : "") + count + " figure(s)";
                if (sets.Count > 1) _label += ", line-up " + (_index + 1) + "/" + sets.Count;
            }
            else
            {
                if (_dummies.Count > 0) { Clear("Spawn visual preview off."); return; }
                var selection = SelectionMemory.GetSelection() ?? new List<GameEntity>();
                foreach (var s in selection)
                    if (EntitySelector.IsValidEntity(s) && !IsDummy(s)) { spots[0] = s; count = 1; _label = "on selected entity '" + s.Name + "'"; break; }
                if (count == 0)
                {
                    MBEditor.AddEditorWarning("Spawn visual preview: this scene has no sp_visual_* entity. Select any entity to preview a spawn visual standing on it.");
                    return;
                }
            }

            RemoveDummy();
            MatrixFrame frame = default; bool haveCamera = false; string cameraNote = "";
            for (int i = 0; i < 6; i++)
            {
                if (spots[i] == null) continue;
                MatrixFrame f = spots[i].GetGlobalFrame();
                f.rotation.OrthonormalizeAccordingToForwardAndKeepUpAsZAxis();   // same as the game does
                PlaceDummy(scene, f);
                if (!haveCamera) { frame = f; haveCamera = true; if (i != 0) cameraNote = " Point 0 is MISSING, so the camera uses point " + i + "; the game needs point 0."; }
            }
            _label += cameraNote;

            // Camera, as the game computes it, always from point 0.
            float added = 1f;
            try { added = BannerlordConfig.CombatCameraDistance; } catch { }
            if (float.IsNaN(added) || added < 0.7f || added > 2.4f) added = 1f;
            _distance = Math.Max(1.25f + added, 0.48f);
            float bearing = MBMath.WrapAngle(frame.rotation.f.RotationZ + (float)Math.PI);
            Mat3 rot = Mat3.Identity;
            rot.RotateAboutSide((float)Math.PI / 2f);
            rot.RotateAboutForward(bearing);
            rot.RotateAboutSide(0.15f);
            float lift = 0.7f * (float)Math.Pow(Math.Cos(1.0 / ((_distance - 0.2f) * 30f + 20f)), 3500.0);
            _camTarget = frame.origin + new Vec3(0f, 0f, 1f) + rot.f * lift;
            _camPos = _camTarget + rot.u * _distance;
            Vec3 look = -rot.u;
            _targetYaw = Deg(Math.Atan2(-look.x, look.y));
            _targetPitch = Deg(Math.Asin(Math.Max(-1f, Math.Min(1f, look.z))));

            _phase = Phase.WaitKeys; _ticksInPhase = 0; _iter = 0; _noResponse = 0; _lastDx = _lastDy = 0; _turnNote = "";
            MBEditor.AddEditorWarning("Spawn visual (" + _label + "): let go of the keys and leave the mouse alone for a moment while the view turns (Esc stops it).");
            Log.Info($"[SpawnVisual] {_label}; point 0 at ({frame.origin.x:F2}, {frame.origin.y:F2}, {frame.origin.z:F2}); camera {_distance:F2} m (setting {added:F2}), yaw {_targetYaw:F1}, pitch {_targetPitch:F1}, pos ({_camPos.x:F2}, {_camPos.y:F2}, {_camPos.z:F2}).");
        }

        private static void Clear(string message)
        {
            Abort();
            RemoveDummy();
            _index = -1;
            MBEditor.AddEditorWarning(message);
            Log.Info("[SpawnVisual] " + message);
        }

        private struct Point { public string Tag; public GameEntity Entity; }

        private static List<Point> FindPoints(Scene scene)
        {
            var result = new List<Point>();
            var top = new List<GameEntity>();
            scene.GetEntities(ref top);
            // The points are normally CHILDREN of a 'spawn_visual' prefab instance, so walk down.
            var all = new List<GameEntity>(); var seen = new HashSet<UIntPtr>();
            var stack = new Stack<GameEntity>(top); int guard = 0;
            while (stack.Count > 0 && guard++ < 400000)
            {
                var e = stack.Pop();
                if (!EntitySelector.IsValidEntity(e) || !seen.Add(e.Pointer)) continue;
                all.Add(e);
                try { for (int c = 0; c < e.ChildCount; c++) stack.Push(e.GetChild(c)); } catch { }
            }
            foreach (var e in all)
            {
                if (!EntitySelector.IsValidEntity(e) || IsDummy(e)) continue;
                string[] tags; try { tags = e.Tags; } catch { continue; }
                if (tags == null) continue;
                foreach (var t in tags)
                    if (!string.IsNullOrEmpty(t) && t.StartsWith(TagPrefix, StringComparison.OrdinalIgnoreCase))
                    { result.Add(new Point { Tag = t, Entity = e }); break; }
            }
            result.Sort((a, b) => string.CompareOrdinal(a.Tag, b.Tag));
            return result;
        }

        private static bool IsDummy(GameEntity e)
        {
            try { return e.Name == DummyPrefab; } catch { return false; }
        }

        private static void PlaceDummy(Scene scene, MatrixFrame frame)
        {
            try
            {
                if (!GameEntity.PrefabExists(DummyPrefab))
                {
                    Log.Warn("[SpawnVisual] prefab '" + DummyPrefab + "' is not loaded (restart the editor after installing the toolkit); camera only.");
                    return;
                }
                var _dummy = GameEntity.Instantiate(scene, DummyPrefab, frame, true);
                if (!EntitySelector.IsValidEntity(_dummy)) return;
                _dummyScene = scene.Pointer;
                _dummies.Add(_dummy);
                _dummy.EntityFlags = _dummy.EntityFlags | EntityFlags.DontSaveToScene;
                try
                {
                    var sk = _dummy.Skeleton;
                    if (sk != null)
                    {
                        sk.SetAnimationAtChannel(IdleAnimation, 0);
                        sk.TickAnimationsAndForceUpdate(0.001f, frame, false);
                    }
                }
                catch (Exception ex) { Log.Warn("[SpawnVisual] pose not applied: " + ex.Message); }
            }
            catch (Exception ex) { Log.Warn("[SpawnVisual] figure not placed: " + ex.Message); }
        }

        private static void RemoveDummy()
        {
            try
            {
                var scene = EntitySelector.CurrentScene;
                if (EntitySelector.HasOpenScene && scene.Pointer == _dummyScene)
                    foreach (var d in _dummies)
                        if (EntitySelector.IsValidEntity(d)) scene.RemoveEntity(d, 0);
            }
            catch (Exception ex) { Log.Warn("[SpawnVisual] figure not removed: " + ex.Message); }
            _dummies.Clear();
        }

        // ---------------------------------------------------------------- camera

        private static void Advance(bool keysHeld)
        {
            _ticksInPhase++;
            if (_wait > 0) { _wait--; return; }
            var scene = EntitySelector.CurrentScene;
            if (!EntitySelector.HasOpenScene) { Abort(); return; }

            switch (_phase)
            {
                case Phase.WaitKeys:
                    if (keysHeld && _ticksInPhase < 240) return;
                    MoveCamera(scene);
                    Go(Phase.Press, 3);
                    break;

                case Phase.Press:
                    if (!EditorWindowInFront(out RECT r))
                    {
                        _turnNote = " The view was NOT turned (the editor window is not in front).";
                        Go(Phase.Final, 0);
                        break;
                    }
                    _cursorSaved = GetCursorPos(out _savedCursor);
                    SetCursorPos((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);
                    mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, UIntPtr.Zero);
                    _rmbDown = true;
                    Go(Phase.Step, 5);
                    break;

                case Phase.Step:
                {
                    if (Input.IsKeyDown(InputKey.Escape) || !EditorWindowInFront(out _))
                    { _turnNote = " Turning was stopped early."; Go(Phase.Release, 0); break; }
                    ReadView(scene, out float yaw, out float pitch);
                    float ey = WrapDeg(_targetYaw - yaw), ep = _targetPitch - pitch;
                    Learn(ref _kx, ref _sx, _prevEy, ey, _lastDx, true);
                    Learn(ref _ky, ref _sy, _prevEp, ep, _lastDy, false);
                    bool moved = Math.Abs(WrapDeg(_prevEy - ey)) > 0.03f || Math.Abs(_prevEp - ep) > 0.03f;
                    if (_iter > 0 && !moved) _noResponse++; else _noResponse = 0;
                    if (Math.Abs(ey) < ToleranceDeg && Math.Abs(ep) < ToleranceDeg) { Go(Phase.Release, 0); break; }
                    if (_noResponse >= 8)
                    { _turnNote = " The view did not respond to the mouse, so it was NOT turned (a panel may be under the middle of the window)."; Go(Phase.Release, 0); break; }
                    if (++_iter > 80) { _turnNote = " Turning did not settle."; Go(Phase.Release, 0); break; }
                    _lastDx = Pixels(-_sx * ey / _kx, ey);
                    _lastDy = Pixels(-_sy * ep / _ky, ep);
                    _prevEy = ey; _prevEp = ep;
                    mouse_event(MOUSEEVENTF_MOVE, _lastDx, _lastDy, 0, UIntPtr.Zero);
                    _wait = 3;
                    break;
                }

                case Phase.Release:
                    ReleaseMouse();
                    Go(Phase.Final, 4);
                    break;

                case Phase.Final:
                    MoveCamera(scene);
                    Go(Phase.Report, 4);
                    break;

                case Phase.Report:
                {
                    ReadView(scene, out float yaw, out float pitch);
                    var cam = scene.LastFinalRenderCameraFrame;
                    float off = (cam.origin - _camPos).Length;
                    float ey = WrapDeg(_targetYaw - yaw), ep = _targetPitch - pitch;
                    string screen = "";
                    try
                    {
                        var view = MBEditor.GetEditorSceneView();
                        Vec2 a = view.WorldPointToScreenPoint(_camTarget);
                        Vec2 b = view.WorldPointToScreenPoint(_camTarget + new Vec3(0f, 0f, 1f));
                        screen = $" screen target ({a.x:F3}, {a.y:F3}), +1 m up ({b.x:F3}, {b.y:F3}).";
                    }
                    catch { }
                    Log.Info($"[SpawnVisual] done: position off {off:F2} m, yaw off {ey:F2}, pitch off {ep:F2} deg, {_iter} turn steps, {_kx:F3}/{_ky:F3} deg per px.{screen}{_turnNote}");
                    MBEditor.AddEditorWarning($"Spawn visual ({_label}): camera {_distance:F2} m in front of point 0" +
                        (Math.Abs(ey) < 1f && Math.Abs(ep) < 1f ? ", view matched." : $", view is off by {Math.Abs(ey):F0} deg sideways / {Math.Abs(ep):F0} deg up-down.") +
                        _turnNote + " Ctrl+Shift+K again: next line-up or off. Ctrl+Shift+Alt+K: remove the figures.");
                    _phase = Phase.Idle;
                    break;
                }
            }
        }

        private static void Go(Phase next, int wait) { _phase = next; _wait = wait; _ticksInPhase = 0; }

        private static void MoveCamera(Scene scene)
        {
            var cam = scene.LastFinalRenderCameraFrame;
            Vec3 delta = _camPos - cam.origin;
            if (float.IsNaN(delta.x) || float.IsNaN(delta.y) || float.IsNaN(delta.z) || delta.Length > 100000f) return;
            if (delta.Length > 0.005f) MBEditor.ApplyDeltaToEditorCamera(delta);
        }

        private static void ReadView(Scene scene, out float yawDeg, out float pitchDeg)
        {
            var cam = scene.LastFinalRenderCameraFrame;
            Vec3 look = -cam.rotation.u;                 // the camera looks along -u
            float l = look.Length;
            if (l > 1e-5f) look = look * (1f / l);
            yawDeg = Deg(Math.Atan2(-look.x, look.y));
            pitchDeg = Deg(Math.Asin(Math.Max(-1f, Math.Min(1f, look.z))));
        }

        // From how far the last move turned the view: which way a drag turns, and degrees per pixel.
        private static void Learn(ref float k, ref float s, float before, float after, int px, bool wrap)
        {
            if (Math.Abs(px) < 4) return;
            float got = before - after;
            if (wrap) got = WrapDeg(got);
            if (Math.Abs(got) < 0.05f) return;
            if (got * before < 0f) { s = -s; return; }   // it turned away from the target
            k = Math.Max(0.02f, Math.Min(3f, Math.Abs(got) / Math.Abs(px)));
        }

        private static int Pixels(float wanted, float error)
        {
            if (Math.Abs(error) < ToleranceDeg) return 0;
            int px = (int)Math.Round(wanted * 0.85f);
            if (px == 0) px = wanted >= 0f ? 1 : -1;
            return Math.Max(-300, Math.Min(300, px));
        }

        private static void ReleaseMouse()
        {
            if (_rmbDown) { try { mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, UIntPtr.Zero); } catch { } _rmbDown = false; }
            if (_cursorSaved) { try { SetCursorPos(_savedCursor.X, _savedCursor.Y); } catch { } _cursorSaved = false; }
        }

        private static void Abort()
        {
            ReleaseMouse();
            _phase = Phase.Idle; _wait = 0;
        }

        private static float Deg(double rad) => (float)(rad * 180.0 / Math.PI);

        private static float WrapDeg(float d)
        {
            while (d > 180f) d -= 360f;
            while (d < -180f) d += 360f;
            return d;
        }

        // ---------------------------------------------------------------- Windows

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        private const uint MOUSEEVENTF_MOVE = 0x0001, MOUSEEVENTF_RIGHTDOWN = 0x0008, MOUSEEVENTF_RIGHTUP = 0x0010;
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();

        private static bool EditorWindowInFront(out RECT rect)
        {
            rect = default;
            try
            {
                IntPtr h = GetForegroundWindow();
                if (h == IntPtr.Zero) return false;
                GetWindowThreadProcessId(h, out uint pid);
                if (pid != GetCurrentProcessId()) return false;
                return GetWindowRect(h, out rect) && rect.Right - rect.Left > 200 && rect.Bottom - rect.Top > 200;
            }
            catch { return false; }
        }
    }
}
