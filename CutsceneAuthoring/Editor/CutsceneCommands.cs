using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace stoogebag.Cutscenes.Editor
{
    public static class CutsceneCommands
    {
        private const double Epsilon = 0.00001;

        public static CutsceneAuthoring Resolve(string id)
        {
            var matches = Object.FindObjectsByType<CutsceneAuthoring>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(a => a.gameObject.scene.IsValid() && a.Id == id).ToArray();
            if (string.IsNullOrWhiteSpace(id) || matches.Length != 1)
                throw new ArgumentException($"Expected one loaded cutscene '{id}', found {matches.Length}.");
            var result = matches[0];
            if (result.Timeline == null || result.Director == null)
                throw new ArgumentException($"Cutscene '{id}' needs a SceneTimeline, director, and Timeline asset.");
            return result;
        }

        public static IEnumerable<TrackAsset> Tracks(TimelineAsset timeline)
        {
            var seen = new HashSet<TrackAsset>();
            foreach (var root in timeline.GetRootTracks())
                foreach (var track in Descendants(root))
                    if (seen.Add(track)) yield return track;
            if (timeline.markerTrack != null && seen.Add(timeline.markerTrack)) yield return timeline.markerTrack;
        }

        private static IEnumerable<TrackAsset> Descendants(TrackAsset track)
        {
            yield return track;
            foreach (var child in track.GetChildTracks())
                foreach (var descendant in Descendants(child)) yield return descendant;
        }

        private static string Identity(Object obj)
        {
            if (obj == null) return null;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long fileId))
                return $"{guid}:{fileId}";
            return GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();
        }

        [CliCommand("cutscene_inspect", "Inspect one cutscene, including shots, native clips, bindings, cameras, and validation.", MainThreadRequired = true)]
        public static object Inspect([CliArg("cutscene", "Stable cutscene ID.", Required = true)] string cutscene)
        {
            var a = Resolve(cutscene);
            return new
            {
                cutscene = a.Id,
                scene = a.gameObject.scene.path,
                timeline = AssetDatabase.GetAssetPath(a.Timeline),
                duration = a.Timeline.duration,
                shots = a.Shots.Select(c => new
                {
                    shot = ((ShotTimelineClip)c.asset).Id,
                    label = ((ShotTimelineClip)c.asset).Label,
                    description = ((ShotTimelineClip)c.asset).Description,
                    camera = ((ShotTimelineClip)c.asset).CameraKey,
                    status = ((ShotTimelineClip)c.asset).Status.ToString(),
                    locked = ((ShotTimelineClip)c.asset).Locked,
                    placeholder = ((ShotTimelineClip)c.asset).ShowPlaceholderCard,
                    notes = ((ShotTimelineClip)c.asset).Notes,
                    c.start, c.duration
                }).ToArray(),
                cameras = a.Cameras.Where(c => c != null).Select(c => new
                {
                    c.Key, c.Locked, preset = c.Preset != null ? c.Preset.Key : null,
                    objectId = Identity(c.Camera), c.Notes
                }).ToArray(),
                cast = a.Cast == null ? null : a.Cast.Entries.Select(e => new
                {
                    e.Key, root = Identity(e.Root), face = Identity(e.Face), chest = Identity(e.Chest)
                }).ToArray(),
                tracks = Tracks(a.Timeline).Select(t => new
                {
                    id = Identity(t), t.name, type = t.GetType().Name,
                    t.muted, t.locked, binding = Identity(a.Director.GetGenericBinding(t)),
                    clips = t.GetClips().Select(c => new
                    {
                        id = Identity(c.asset), c.displayName, c.start, c.duration, c.clipIn, c.timeScale,
                        camera = c.asset is CinemachineShot camera ? Identity(camera.VirtualCamera.Resolve(a.Director)) : null
                    }).ToArray(),
                    markers = t.GetMarkers().Select(m => new { id = Identity(m as Object), m.time }).ToArray()
                }).ToArray(),
                validation = Report(a)
            };
        }

        public class ValidationReport
        {
            public List<string> errors = new List<string>();
            public List<string> warnings = new List<string>();
            public bool valid => errors.Count == 0;
        }

        [CliCommand("cutscene_validate", "Report errors and warnings without editing the cutscene.", MainThreadRequired = true)]
        public static object Validate([CliArg("cutscene", "Stable cutscene ID.", Required = true)] string cutscene)
        {
            return Report(Resolve(cutscene));
        }

        public static ValidationReport Report(CutsceneAuthoring a)
        {
            var report = new ValidationReport();
            var tracks = Tracks(a.Timeline).ToArray();
            if (tracks.OfType<ShotTimelineTrack>().Count() != 1) report.errors.Add("Exactly one Shot track is required.");
            if (tracks.OfType<CinemachineTrack>().Count() != 1) report.errors.Add("Exactly one Camera track is required for straight cuts.");
            if (a.Director.playableAsset != a.Timeline) report.errors.Add("Director and SceneTimeline reference different assets.");
            if (a.Cameras.Any(c => c == null || string.IsNullOrWhiteSpace(c.Key))) report.errors.Add("Missing camera or camera key.");
            if (a.Cameras.Where(c => c != null).GroupBy(c => c.Key).Any(g => g.Count() > 1)) report.errors.Add("Duplicate camera keys.");
            if (a.Cast == null) report.warnings.Add("No cast map.");
            else
            {
                foreach (var entry in a.Cast.Entries)
                {
                    if (string.IsNullOrWhiteSpace(entry.Key) || entry.Root == null) report.errors.Add($"Invalid cast role '{entry.Key}'.");
                    if (entry.Face == null) report.warnings.Add($"Cast role '{entry.Key}' has no face anchor.");
                }
                if (a.Cast.Entries.GroupBy(e => e.Key).Any(g => g.Count() > 1)) report.errors.Add("Duplicate cast keys.");
            }
            var shots = a.Shots.ToArray();
            var ids = new HashSet<string>();
            var cameraClips = tracks.OfType<CinemachineTrack>().SelectMany(t => t.GetClips()).ToArray();
            double end = 0;
            foreach (var clip in shots)
            {
                var shot = (ShotTimelineClip)clip.asset;
                if (string.IsNullOrWhiteSpace(shot.Id) || !ids.Add(shot.Id)) report.errors.Add($"Missing or duplicate shot ID '{shot.Id}'.");
                if (clip.start < end - Epsilon) report.errors.Add($"Shot '{shot.Id}' overlaps the previous shot.");
                if (clip.start > end + Epsilon) report.warnings.Add($"Picture gap before '{shot.Id}'.");
                end = Math.Max(end, clip.end);
                var camera = a.Cameras.FirstOrDefault(c => c != null && c.Key == shot.CameraKey);
                var paired = cameraClips.Where(c => Math.Abs(c.start - clip.start) < Epsilon && Math.Abs(c.duration - clip.duration) < Epsilon).ToArray();
                if (camera == null || paired.Length != 1 || !(paired[0].asset is CinemachineShot cm) || cm.VirtualCamera.Resolve(a.Director) != camera.Camera)
                    report.errors.Add($"Shot '{shot.Id}' needs one matching camera clip and binding for '{shot.CameraKey}'.");
                if (shot.Status == ShotStatus.Placeholder && string.IsNullOrWhiteSpace(shot.Description)) report.warnings.Add($"Placeholder '{shot.Id}' needs a description.");
                if (shot.Status == ShotStatus.Final && !string.IsNullOrWhiteSpace(shot.Notes)) report.warnings.Add($"Final shot '{shot.Id}' still has notes.");
            }
            foreach (var track in tracks)
            {
                if (track is CinemachineTrack && !(a.Director.GetGenericBinding(track) is CinemachineBrain)) report.errors.Add($"Camera track '{track.name}' has no CinemachineBrain binding.");
                foreach (var clip in track.GetClips())
                {
                    if (clip.end > a.Timeline.duration + Epsilon) report.errors.Add($"'{track.name}/{clip.displayName}' exceeds fixed Timeline duration.");
                    if (clip.asset is CinemachineShot cm && cm.VirtualCamera.Resolve(a.Director) == null) report.errors.Add($"Unresolved camera in '{clip.displayName}'.");
                    if (clip.asset is DialogueTimelineClip dialogue && dialogue.template.AudioOutput == DialogueAudioOutput.Speaker)
                    {
                        var speaker = dialogue.template.speaker.Resolve(a.Director);
                        if (speaker == null || speaker.AudioSource == null)
                            report.errors.Add($"Speaker audio in '{clip.displayName}' requires an assigned speaker AudioSource.");
                    }
                }
            }
            return report;
        }

        [CliCommand("cutscene_add_shot", "Append a straight-cut shot and camera clip. One Undo step.", MainThreadRequired = true)]
        public static object AddShot(
            [CliArg("cutscene", "Stable cutscene ID.", Required = true)] string cutscene,
            [CliArg("shot", "New stable shot ID.", Required = true)] string shot,
            [CliArg("camera", "Existing camera key.", Required = true)] string camera,
            [CliArg("duration", "Duration in seconds.", Required = true)] double duration,
            [CliArg("label", "Short title.")] string label = null,
            [CliArg("description", "What happens in this shot.")] string description = null,
            [CliArg("placeholder", "Show the full-frame card in preview.")] bool placeholder = false)
        {
            var a = Resolve(cutscene);
            var start = a.Shots.Select(c => c.end).DefaultIfEmpty(0).Max();
            return Add(a, shot, camera, start, duration, label, description, placeholder, false);
        }

        [CliCommand("cutscene_insert_shot", "Insert before a shot, ripple later clips and markers, and leave spanning audio continuous. One Undo step.", MainThreadRequired = true)]
        public static object InsertShot(
            [CliArg("cutscene", "Stable cutscene ID.", Required = true)] string cutscene,
            [CliArg("before", "Existing shot ID at the insertion boundary.", Required = true)] string before,
            [CliArg("shot", "New stable shot ID.", Required = true)] string shot,
            [CliArg("camera", "Existing camera key.", Required = true)] string camera,
            [CliArg("duration", "Inserted duration in seconds.", Required = true)] double duration,
            [CliArg("label", "Short title.")] string label = null,
            [CliArg("description", "What happens in this shot.")] string description = null,
            [CliArg("placeholder", "Show the full-frame card in preview.")] bool placeholder = false)
        {
            var a = Resolve(cutscene);
            var target = FindShot(a, before);
            return Add(a, shot, camera, target.start, duration, label, description, placeholder, true);
        }

        private static object Add(CutsceneAuthoring a, string id, string cameraKey, double start, double duration, string label, string description, bool placeholder, bool ripple)
        {
            EditMode();
            if (string.IsNullOrWhiteSpace(id) || a.Shots.Any(c => ((ShotTimelineClip)c.asset).Id == id)) throw new ArgumentException("Shot ID must be nonempty and unique.");
            if (double.IsNaN(duration) || double.IsInfinity(duration) || duration <= 0) throw new ArgumentException("Duration must be finite and positive.");
            var report = Report(a);
            if (!report.valid) throw new ArgumentException(string.Join("\n", report.errors));
            var camera = a.Cameras.SingleOrDefault(c => c != null && c.Key == cameraKey);
            if (camera == null) throw new ArgumentException($"Unknown camera '{cameraKey}'.");
            var tracks = Tracks(a.Timeline).ToArray();
            var shots = tracks.OfType<ShotTimelineTrack>().Single();
            var cameras = tracks.OfType<CinemachineTrack>().Single();
            if (shots.lockedInHierarchy || cameras.lockedInHierarchy) throw new ArgumentException("Shot or Camera track is locked.");
            var moved = new List<TimelineClip>();
            var markers = new List<IMarker>();
            var continuous = new List<TimelineClip>();
            if (ripple)
            {
                foreach (var track in tracks)
                {
                    foreach (var clip in track.GetClips())
                    {
                        if (clip.start >= start - Epsilon) moved.Add(clip);
                        else if (clip.end > start + Epsilon)
                        {
                            if (track is AudioTrack) continuous.Add(clip);
                            else throw new ArgumentException($"'{track.name}/{clip.displayName}' crosses the insertion boundary. Retime it explicitly first.");
                        }
                    }
                    markers.AddRange(track.GetMarkers().Where(m => m.time >= start - Epsilon));
                    if (track.lockedInHierarchy && (moved.Any(c => c.GetParentTrack() == track) || markers.Any(m => m.parent == track)))
                        throw new ArgumentException($"Track '{track.name}' is locked.");
                }
            }
            if (a.Timeline.durationMode == TimelineAsset.DurationMode.FixedLength && !ripple && start + duration > a.Timeline.fixedDuration + Epsilon)
                throw new ArgumentException("New shot exceeds fixed Timeline duration. Extend it explicitly first.");
            var changed = new List<Object> { a.Timeline, a.Director, shots, cameras };
            changed.AddRange(moved.Select(c => (Object)c.GetParentTrack()));
            changed.AddRange(markers.Select(m => m as Object));
            var changes = moved.Select(c => new { track = c.GetParentTrack().name, clip = c.displayName, from = c.start, to = c.start + duration }).ToArray();
            var markerChanges = markers.Select(m => new { marker = Identity(m as Object), from = m.time, to = m.time + duration }).ToArray();
            Mutate(a, ripple ? "Insert cutscene shot" : "Add cutscene shot", changed, () =>
            {
                foreach (var movedClip in moved) movedClip.start += duration;
                foreach (var marker in markers) marker.time += duration;
                if (ripple && a.Timeline.durationMode == TimelineAsset.DurationMode.FixedLength) a.Timeline.fixedDuration += duration;
                var clip = shots.CreateClip<ShotTimelineClip>();
                clip.start = start;
                clip.duration = duration;
                clip.displayName = label ?? id;
                var data = (ShotTimelineClip)clip.asset;
                data.Id = id;
                data.Label = label ?? id;
                data.Description = description ?? "";
                data.CameraKey = cameraKey;
                data.Status = placeholder ? ShotStatus.Placeholder : ShotStatus.Blocking;
                data.ShowPlaceholderCard = placeholder;
                var cameraClip = cameras.CreateClip<CinemachineShot>();
                cameraClip.start = start;
                cameraClip.duration = duration;
                cameraClip.displayName = id;
                var cm = (CinemachineShot)cameraClip.asset;
                cm.DisplayName = id;
                var referenceName = Guid.NewGuid().ToString("N");
                cm.VirtualCamera.exposedName = new PropertyName(referenceName);
                var serializedDirector = new SerializedObject(a.Director);
                var references = serializedDirector.FindProperty("m_ExposedReferences.m_References");
                var index = references.arraySize;
                references.InsertArrayElementAtIndex(index);
                var reference = references.GetArrayElementAtIndex(index);
                reference.FindPropertyRelative("first").stringValue = referenceName;
                reference.FindPropertyRelative("second").objectReferenceValue = camera.Camera;
                serializedDirector.ApplyModifiedProperties();
                EditorUtility.SetDirty(data);
                EditorUtility.SetDirty(cm);
            });
            return new
            {
                cutscene = a.Id, shot = id, start, duration, camera = cameraKey,
                moved = changes, markers = markerChanges,
                unchangedAudio = continuous.Select(c => c.displayName).ToArray(),
                undo = "One Unity Undo step", validation = Report(a)
            };
        }

        [CliCommand("cutscene_update_shot", "Change only supplied shot text fields. Refuses a locked shot. One Undo step.", MainThreadRequired = true)]
        public static object UpdateShot(
            [CliArg("cutscene", "Stable cutscene ID.", Required = true)] string cutscene,
            [CliArg("shot", "Shot ID.", Required = true)] string shot,
            [CliArg("label", "Replacement label.")] string label = null,
            [CliArg("description", "Replacement description.")] string description = null,
            [CliArg("notes", "Replacement notes.")] string notes = null)
        {
            EditMode();
            var a = Resolve(cutscene);
            var clip = FindShot(a, shot);
            var data = (ShotTimelineClip)clip.asset;
            if (data.Locked || clip.GetParentTrack().lockedInHierarchy) throw new ArgumentException($"Shot '{shot}' is locked. Unlock explicitly first.");
            if (label == null && description == null && notes == null) throw new ArgumentException("Supply a field to change.");
            Mutate(a, "Update cutscene shot", new Object[] { data, clip.GetParentTrack() }, () =>
            {
                if (label != null) { data.Label = label; clip.displayName = label; }
                if (description != null) data.Description = description;
                if (notes != null) data.Notes = notes;
            });
            return new { cutscene, shot, label = data.Label, description = data.Description, notes = data.Notes };
        }

        [CliCommand("cutscene_lock", "Lock a shot or camera. Shared cameras are not locked by shot locks.", MainThreadRequired = true)]
        public static object Lock(
            [CliArg("cutscene", "Stable cutscene ID.", Required = true)] string cutscene,
            [CliArg("shot", "Shot ID; supply shot OR camera.")] string shot = null,
            [CliArg("camera", "Camera key; supply shot OR camera.")] string camera = null)
        {
            return SetLock(Resolve(cutscene), shot, camera, true);
        }

        [CliCommand("cutscene_unlock", "Explicitly unlock a shot or camera. One Undo step.", MainThreadRequired = true)]
        public static object Unlock(
            [CliArg("cutscene", "Stable cutscene ID.", Required = true)] string cutscene,
            [CliArg("shot", "Shot ID; supply shot OR camera.")] string shot = null,
            [CliArg("camera", "Camera key; supply shot OR camera.")] string camera = null)
        {
            return SetLock(Resolve(cutscene), shot, camera, false);
        }

        private static object SetLock(CutsceneAuthoring a, string shot, string camera, bool locked)
        {
            EditMode();
            if (string.IsNullOrEmpty(shot) == string.IsNullOrEmpty(camera)) throw new ArgumentException("Supply either shot or camera.");
            Object target;
            if (!string.IsNullOrEmpty(shot)) target = FindShot(a, shot).asset;
            else target = a.Cameras.SingleOrDefault(c => c != null && c.Key == camera);
            if (target == null) throw new ArgumentException("Unknown camera key.");
            Mutate(a, locked ? "Lock cutscene item" : "Unlock cutscene item", new[] { target }, () =>
            {
                if (target is ShotTimelineClip data) data.Locked = locked;
                else ((CutsceneCameraMetadata)target).Locked = locked;
            });
            return new { cutscene = a.Id, shot, camera, locked };
        }

        public static TimelineClip FindShot(CutsceneAuthoring a, string id)
        {
            var matches = a.Shots.Where(c => ((ShotTimelineClip)c.asset).Id == id).ToArray();
            if (matches.Length != 1) throw new ArgumentException($"Expected one shot '{id}', found {matches.Length}.");
            return matches[0];
        }

        public static void EditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new ArgumentException("Stop Play Mode before editing.");
        }

        private static void Mutate(CutsceneAuthoring a, string name, IEnumerable<Object> targets, Action edit)
        {
            var objects = targets.Where(o => o != null).Distinct().ToArray();
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(name);
            Undo.RegisterCompleteObjectUndo(objects, name);
            try
            {
                edit();
                foreach (var obj in objects)
                {
                    EditorUtility.SetDirty(obj);
                    if (PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
                }
                EditorSceneManager.MarkSceneDirty(a.gameObject.scene);
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                TimelineEditor.Refresh(RefreshReason.ContentsModified);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }
    }
}
