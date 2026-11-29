#if UNITASK
#if CINEMACHINE
using System;
using EditorTools.Recordable;
using UniRx;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

public enum DialogueAudioOutput
{
    Window = 0,
    Speaker = 1
}

[Serializable]
public class DialogueTimelineBehaviour : PlayableBehaviour
{
    public static event Action<DialogueTimelineBehaviour> DialogueTriggered;
    public static IObservable<DialogueTimelineBehaviour> DialogueTriggeredObservable => Observable.FromEvent<DialogueTimelineBehaviour>(h => DialogueTriggered += h, h => DialogueTriggered -= h);
    public static event Action<DialogueTimelineBehaviour> DialogueEnded;
    public static IObservable<DialogueTimelineBehaviour> DialogueEndedObservable => Observable.FromEvent<DialogueTimelineBehaviour>(h => DialogueEnded += h, h => DialogueEnded -= h);

    public ExposedReference<DialogueSpeaker> speaker;
    public string dialogueLine;

    public bool PauseTimeline = true;
    public DialogueAudioOutput AudioOutput = DialogueAudioOutput.Window;

    [SerializeField]
    [Recordable(maxLengthSeconds: 30, transcribeIntoField: nameof(dialogueLine))]
    public AudioClip Clip;

    [NonSerialized] public DialogueSpeaker Speaker;
    [NonSerialized] public PlayableDirector director;

    private bool clipPlayed = false;

    public DialogueLine Line => new DialogueLine
    {
        Speaker = Speaker,
        Text = dialogueLine,
        Clip = Clip,
    };

    public override void OnPlayableCreate(Playable playable)
    {
        director = (playable.GetGraph().GetResolver() as PlayableDirector);
    }

    public override void ProcessFrame(Playable playable, FrameData info, object playerData)
    {
        if (!clipPlayed && info.weight > 0f)
        {
            if (AudioOutput == DialogueAudioOutput.Speaker)
            {
                if (Speaker == null || Speaker.AudioSource == null)
                    Debug.LogError($"Dialogue '{dialogueLine}' uses Speaker audio but has no assigned speaker AudioSource.", director);
                else if (Clip != null)
                    Speaker.AudioSource.PlayOneShot(Clip);
            }
            DialogueTriggered?.Invoke(this);
            clipPlayed = true;
        }
    }

    public override void OnBehaviourPause(Playable playable, FrameData info)
    {
        if (clipPlayed)
        {
            DialogueEnded?.Invoke(this);
            clipPlayed = false;
        }
    }

    public override void OnBehaviourPlay(Playable playable, FrameData info)
    {
        base.OnBehaviourPlay(playable, info);
    }
}
#endif
#endif
