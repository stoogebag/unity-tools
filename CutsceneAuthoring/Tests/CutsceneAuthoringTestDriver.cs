using System.Collections;
using stoogebag.DebugTools;
using UniRx;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Playables;

namespace stoogebag.Cutscenes.Testing
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Boomer.Testing", "Assembly-CSharp", null)]
    public class CutsceneAuthoringTestDriver : MonoBehaviour
    {
        public CutsceneAuthoring Authoring;
        public CutsceneStoryboardOverlay Overlay;
        public CinemachineBrain Brain;
        public AudioSource Music;
        public bool AutoAdvance = true;

        private string _shot;
        private string _camera;
        private float _heldSince = -1;
        private double _lastMusicTime = -1;
        private int _lastMusicSecond = -1;
        private bool _finished;
        private bool _lastFocused;

        private IEnumerator Start()
        {
            TestReadout.Instance?.SetTitle("Cutscene authoring test");
            Authoring.Runner.OnFinished.Subscribe(_ =>
            {
                _finished = true;
                Log("completed; playback focus released");
            }).AddTo(this);
            DialogueTimelineBehaviour.DialogueTriggeredObservable.Where(b => b.director == Authoring.Director)
                .Subscribe(b => Log($"dialogue start: {b.Line.Text}; hold={b.PauseTimeline}")).AddTo(this);
            DialogueTimelineBehaviour.DialogueEndedObservable.Where(b => b.director == Authoring.Director)
                .Subscribe(b => Log($"dialogue end: {b.Line.Text}")).AddTo(this);
            Overlay.PreviewEnabled = true;
            yield return null;
            if (!Authoring.Runner.IsPlaying) Authoring.Runner.Play();
        }

        private void LateUpdate()
        {
            if (Authoring == null) return;
            var director = Authoring.Director;
            var shot = Authoring.Runner.IsPlaying ? Authoring.ShotAt(director.time)?.asset as ShotTimelineClip : null;
            if (shot != null && shot.Id != _shot)
            {
                _shot = shot.Id;
                Log($"shot {_shot}; camera={shot.CameraKey}; placeholder={shot.ShowPlaceholderCard}; locked={shot.Locked}");
            }
            var camera = Brain != null ? Brain.ActiveVirtualCamera?.Name : null;
            if (camera != _camera)
            {
                _camera = camera;
                Log($"live camera: {camera}");
            }
            var focused = ReferenceEquals(PlaybackControls.Instance?.Current, Authoring.Runner);
            if (focused != _lastFocused)
            {
                _lastFocused = focused;
                Log($"playback focus={focused}");
            }
            var held = director.playableGraph.IsValid() && Authoring.Runner.IsPlaying && director.playableGraph.GetRootPlayable(0).GetSpeed() == 0;
            if (held && _heldSince < 0)
            {
                _heldSince = Time.unscaledTime;
                Log("dialogue holding; advance uses PlaybackControls");
            }
            if (!held && _heldSince >= 0)
            {
                _heldSince = -1;
                Log("dialogue resumed");
            }
            if (held && AutoAdvance && Time.unscaledTime - _heldSince > 2)
            {
                PlaybackControls.Instance.Advance();
                _heldSince = Time.unscaledTime;
                Log("test sent Advance through PlaybackControls");
            }
            var musicTime = MusicTime(director.playableGraph);
            if (musicTime >= 0 && Authoring.Runner.IsPlaying)
            {
                if (_lastMusicTime >= 0 && musicTime + 0.01 < _lastMusicTime) Log("music playable time moved backwards");
                if ((int)musicTime != _lastMusicSecond)
                {
                    _lastMusicSecond = (int)musicTime;
                    Log($"music playable time={musicTime:0.00}s; timeline={director.time:0.00}s");
                }
                _lastMusicTime = musicTime;
            }
            TestReadout.Instance?.Set("Playback", _finished ? "Complete" : held ? AutoAdvance ? "Held — auto advance after 2s" : "Held — press Advance" : "Playing");
            TestReadout.Instance?.Set("Shot", _shot ?? "—");
            TestReadout.Instance?.Set("Camera", _camera ?? "—");
            TestReadout.Instance?.Set("Playback focus", focused ? "Held" : "Released");
            TestReadout.Instance?.Set("Music time", musicTime >= 0 ? $"{musicTime:0.00}s" : "Stopped");
        }

        private double MusicTime(PlayableGraph graph)
        {
            if (!graph.IsValid()) return -1;
            for (int i = 0; i < graph.GetOutputCount(); i++)
            {
                var output = graph.GetOutput(i);
                if (output.GetPlayableOutputType() != typeof(AudioPlayableOutput)) continue;
                if (((AudioPlayableOutput)output).GetTarget() == Music) return FindAudioTime(output.GetSourcePlayable());
            }
            return -1;
        }

        private double FindAudioTime(Playable playable)
        {
            if (!playable.IsValid()) return -1;
            if (playable.GetPlayableType() == typeof(AudioClipPlayable)) return playable.GetTime();
            for (int i = 0; i < playable.GetInputCount(); i++)
            {
                var time = FindAudioTime(playable.GetInput(i));
                if (time >= 0) return time;
            }
            return -1;
        }

        private void Log(string text)
        {
            Debug.Log($"[Gameplay] CutsceneAuthoring: {text}", this);
            TestReadout.Instance?.SetEvent(text);
        }
    }
}
