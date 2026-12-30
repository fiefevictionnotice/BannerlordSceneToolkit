using System;
using System.Diagnostics;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace BannerlordSceneToolkit
{
    // STALE EDITOR SCENE HANDLE (found 2026-12-25 from a crash dump).
    //
    // MBEditor._editorScene is only written when the native editor calls SetEditorScene. After a
    // test-mode round trip that tears the editor screen down and loads the scene again (seen with
    // the Editor Test Mode module on 1.5.7), the native editor has a NEW scene but that field
    // still holds the wrapper of the old, freed one. The dump showed _editorScene.Pointer =
    // 0x5cb25d80000 while every scene wrapper made after the return pointed at 0x5d92fc10000.
    // The first whole-scene call on the old handle (Scene.GetEntities from Material Swap Apply)
    // was a native access violation, which no try/catch can stop: the editor closed.
    //
    // So the toolkit never trusts that field on its own. The editor's scene VIEW is asked which
    // scene it is showing, and that answer wins whenever it differs.
    public static class LiveScene
    {
        private const long RefreshMs = 200;

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static Scene _resolved;
        private static UIntPtr _resolvedFromStored;
        private static long _resolvedAtMs = -RefreshMs;
        private static UIntPtr _lastReportedStale;

        // The scene the editor has open right now, or null when none is open.
        public static Scene Current
        {
            get
            {
                Scene stored = MBEditor._editorScene;
                if (stored == null || stored.Pointer == UIntPtr.Zero)
                {
                    _resolved = null;
                    return stored;
                }

                long now = Clock.ElapsedMilliseconds;
                if (_resolved != null && _resolvedFromStored == stored.Pointer && now - _resolvedAtMs < RefreshMs)
                    return _resolved;

                Scene live = AskEditorView();
                if (live == null || live.Pointer == UIntPtr.Zero)
                {
                    // No answer (test mission running, editor not in edit mode): keep the old
                    // behaviour and do not cache, so the next call asks again.
                    _resolved = null;
                    return stored;
                }

                if (live.Pointer != stored.Pointer && _lastReportedStale != stored.Pointer)
                {
                    _lastReportedStale = stored.Pointer;
                    try
                    {
                        MaterialSwapTool.Log.Warn(
                            $"[LiveScene] the editor's stored scene handle (0x{stored.Pointer.ToUInt64():x}) is stale; " +
                            $"using the scene the editor view shows (0x{live.Pointer.ToUInt64():x}). " +
                            "This happens after returning from test mode.");
                    }
                    catch { /* logging must never break scene access */ }
                }

                _resolved = live;
                _resolvedFromStored = stored.Pointer;
                _resolvedAtMs = now;
                return live;
            }
        }

        // Drop the cached answer. Called when the editor screen is torn down, so nothing made
        // before a scene change is handed out afterwards.
        public static void Invalidate()
        {
            _resolved = null;
            _resolvedAtMs = -RefreshMs;
        }

        private static Scene AskEditorView()
        {
            try
            {
                if (!MBEditor.IsEditModeOn || MBEditor._isEditorMissionOn) return null;
                SceneView view = MBEditor.GetEditorSceneView();
                if (view == null || view.Pointer == UIntPtr.Zero) return null;
                return view.GetScene();
            }
            catch
            {
                return null;
            }
        }
    }
}
