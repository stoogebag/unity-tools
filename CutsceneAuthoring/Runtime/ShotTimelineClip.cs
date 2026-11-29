using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace stoogebag.Cutscenes
{
    public enum ShotStatus { Placeholder, Blocking, Review, Final }

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Boomer.Cutscenes", "Assembly-CSharp", null)]
    public class ShotTimelineClip : PlayableAsset, ITimelineClipAsset
    {
        public string Id;
        public string Label;
        [TextArea] public string Description;
        public string CameraKey;
        public ShotStatus Status;
        public bool Locked;
        public bool ShowPlaceholderCard;
        [TextArea] public string Notes;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            return Playable.Create(graph);
        }
    }
}
