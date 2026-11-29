using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace stoogebag.Cutscenes
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Boomer.Cutscenes", "Assembly-CSharp", null)]
    public class CutsceneAuthoring : MonoBehaviour
    {
        public string Id;
        public SceneTimeline Runner;
        public CutsceneCast Cast;
        public CutsceneCameraMetadata[] Cameras = Array.Empty<CutsceneCameraMetadata>();

        public PlayableDirector Director => Runner != null ? Runner.GetComponent<PlayableDirector>() : null;
        public TimelineAsset Timeline => Runner != null ? Runner.TimelineAsset : null;
        public IEnumerable<TimelineClip> Shots => Timeline == null
            ? Enumerable.Empty<TimelineClip>()
            : Timeline.GetOutputTracks().OfType<ShotTimelineTrack>().SelectMany(t => t.GetClips()).OrderBy(c => c.start);

        public TimelineClip ShotAt(double time)
        {
            return Shots.FirstOrDefault(c => time >= c.start && time < c.end);
        }
    }
}
