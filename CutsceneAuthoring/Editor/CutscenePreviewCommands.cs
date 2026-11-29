using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;

namespace stoogebag.Cutscenes.Editor
{
    [InitializeOnLoad]
    public static class CutscenePreviewCommands
    {
        private const string RequestKey = "stoogebag.CutscenePreview.Id";
        private const string ShotKey = "stoogebag.CutscenePreview.Shot";

        static CutscenePreviewCommands()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [CliCommand("cutscene_preview", "Enter Play Mode and play through SceneTimeline; optional shot seek is editorial preview only.", MainThreadRequired = true)]
        public static object Preview(
            [CliArg("cutscene", "Stable cutscene ID.", Required = true)] string cutscene,
            [CliArg("shot", "Optional shot ID to seek to.")] string shot = null)
        {
            CutsceneCommands.EditMode();
            var a = CutsceneCommands.Resolve(cutscene);
            if (!string.IsNullOrEmpty(shot)) CutsceneCommands.FindShot(a, shot);
            var report = CutsceneCommands.Report(a);
            if (!report.valid) throw new System.ArgumentException(string.Join("\n", report.errors));
            SessionState.SetString(RequestKey, cutscene);
            SessionState.SetString(ShotKey, shot ?? "");
            EditorApplication.EnterPlaymode();
            return new { cutscene, shot, mode = string.IsNullOrEmpty(shot) ? "Full playback" : "Editorial seek; prior state is not reconstructed" };
        }

        [CliCommand("cutscene_preview_stop", "Stop playback and exit Play Mode.", MainThreadRequired = true)]
        public static object Stop([CliArg("cutscene", "Stable cutscene ID.", Required = true)] string cutscene)
        {
            var a = CutsceneCommands.Resolve(cutscene);
            if (Application.isPlaying) a.Runner.Stop();
            EditorApplication.ExitPlaymode();
            return new { cutscene, stopping = true };
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseString(RequestKey);
                SessionState.EraseString(ShotKey);
                return;
            }
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            var id = SessionState.GetString(RequestKey, "");
            if (string.IsNullOrEmpty(id)) return;
            var shot = SessionState.GetString(ShotKey, "");
            SessionState.EraseString(RequestKey);
            SessionState.EraseString(ShotKey);
            var a = CutsceneCommands.Resolve(id);
            foreach (var overlay in Object.FindObjectsByType<CutsceneStoryboardOverlay>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (overlay.Authoring == a) overlay.PreviewEnabled = true;
            a.Runner.Play();
            if (!string.IsNullOrEmpty(shot))
            {
                a.Runner.SetTime(CutsceneCommands.FindShot(a, shot).start);
                a.Director.Evaluate();
            }
        }
    }
}
