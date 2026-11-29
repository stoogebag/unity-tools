# Cutscene authoring

Phase A uses scene objects, `SceneTimeline`, and its Timeline asset. A Shot track describes the edit; the Cinemachine track plays the cameras. Ordinary Timeline editing remains available.

## Location and dependencies

```text
Assets/stoogebag/CutsceneAuthoring/
  README.md
  Runtime/       Components, tracks, presets
  Editor/        Unity CLI commands
  Tests/         Playable test scene and driver
    Fixtures/    Timeline, presets, materials, tone, copied voice recording
```

Shared test display: `Assets/stoogebag/DebugTools/TestReadout.cs`. The module has no Boomer or game dependency. It uses Unity Timeline, Cinemachine, TMP, and existing stoogebag Timeline/playback code; editor validation and the test also use stoogebag dialogue. CLI attributes are an editor-only Unity Pipeline dependency. The fixture additionally uses the existing subtitle prefab and its TMP/Febucci resources, plus URP materials.

Runtime, editor, and test-driver assemblies are separate. The test scene is playable, not an editor-only test assembly. Namespaces are `stoogebag.Cutscenes`, `.Editor`, and `.Testing`.

## Instructions for models

- Inspect the existing cutscene first. Edit it in place; never regenerate it or write Unity YAML.
- **Make edits Undo-aware.** Record every changed scene object, director binding, Timeline track, and clip asset. Use Undo-aware creation/deletion. Group each command into one named Undo step. Do not clear the Undo stack.
- Validate before changing anything. If an operation is ambiguous, report it rather than deciding for the user.
- Respect shot locks. Unlock only when the user explicitly permits it.
- Shared-camera changes intentionally affect all shots using the camera, including locked shots. A shot lock does not freeze shared cameras.
- Independent music/ambience can overlap a locked shot. Leaving spanning audio unchanged does not block insertion.
- Document commands as they land. Inspect and validate after edits, then preview.
- No dry-run or confirmation-token protocol. Use normal Undo/Redo for unwanted edits.
- Template prefab writes need not support Undo. Asset-file creation is not automatically reversed by object Undo. Normal shot edits do not create new asset files or write prefabs.
- Raise changes to the agreed plan with the user before implementing them.

## Setup

`CutsceneAuthoring` references a `SceneTimeline`, a local `CutsceneCast`, and an explicit array of `CutsceneCameraMetadata` components. Its ID must be unique across loaded scenes. Cameras have local stable keys; presets are copied settings, not live links. The Phase A Wide and CloseUp assets demonstrate static target-relative framing.

The Timeline requires one `ShotTimelineTrack` and one `CinemachineTrack`, bound to a `CinemachineBrain`. Camera clips use director exposed references. Shots initially use straight cuts with matching camera-clip spans; transitions are deferred.

The fixture is `Assets/stoogebag/CutsceneAuthoring/Tests/TestCutsceneAuthoring.unity`. This phase does not include rig creation, a catalog, or automatic coverage generation.

## Commands

Always use this machine's project path:

```powershell
unity command cutscene_inspect --cutscene authoring-test --project-path "C:\Code\Games\Unity\GayRobots2026"
```

All commands require `--cutscene <id>`. Editing commands require Edit Mode. Omitted optional text fields are preserved. Results are structured JSON inside the Pipeline response.

| Command | Additional arguments | Effect |
|---|---|---|
| `cutscene_inspect` | None | Shots, cameras, cast, native clips, track bindings, markers, and validation results. |
| `cutscene_validate` | None | Returns `valid`, `errors`, and `warnings`. A successful command response does not mean `valid=true`. |
| `cutscene_add_shot` | Required: `--shot`, `--camera`, `--duration`. Optional: `--label`, `--description`, `--placeholder` (false). | Appends a shot at the last Shot clip's end and creates its camera clip and binding. |
| `cutscene_insert_shot` | Required: `--before`, `--shot`, `--camera`, `--duration`. Same optional fields as add. | Inserts before the named shot and shifts later clips/markers. |
| `cutscene_update_shot` | Required: `--shot`. Supply one or more of `--label`, `--description`, `--notes`. | Changes only supplied text fields. Refuses a locked shot. Timing/camera changes are not implemented in Phase A. |
| `cutscene_lock` | Exactly one of `--shot` or `--camera`. | Locks the selected item. Camera locks are independent from shot locks. |
| `cutscene_unlock` | Exactly one of `--shot` or `--camera`. | Explicitly unlocks the selected item. |
| `cutscene_preview` | Optional: `--shot`. | Enters Play Mode and calls the real `SceneTimeline.Play`; enables the storyboard display only for this preview. |
| `cutscene_preview_stop` | None | Stops the timeline and exits Play Mode. |

Durations are seconds. IDs are stable strings, not clip indices. New shots start at `Blocking`, or `Placeholder` when the card flag is set. Phase A's update command is deliberately limited to text.

Example insertion:

```powershell
unity command cutscene_insert_shot --cutscene authoring-test --before test-030 --shot test-027 --camera Wide --duration 2 --label "Missing action" --description "The prop changes hands." --placeholder true --project-path "C:\Code\Games\Unity\GayRobots2026"
unity command cutscene_validate --cutscene authoring-test --project-path "C:\Code\Games\Unity\GayRobots2026"
```

One Unity Undo removes the inserted Shot/camera clips, restores later timings and markers, and restores the director's bindings. Redo reapplies the edit. Commands mark changes dirty; save the scene and Timeline assets when keeping the edit.

## Ripple and locks

- Insertion is before an existing shot, never in its middle.
- Clips and markers starting at or after the boundary move by the inserted duration. Locked shots move intact.
- Audio already spanning the boundary stays unchanged; it is not stretched, split, restarted, or automatically extended.
- Other spanning clips cause a refusal naming the clip. Retime those explicitly first.
- A native Timeline track lock prevents changing that track. A shot lock prevents direct shot edits, not insertion before it.
- Fixed Timeline duration grows during insertion; append refuses if it would exceed a fixed duration.
- Commands refuse in Play Mode and do not save/rebuild whole Timelines.
- Shot/camera locks are respected by these commands. They are not a replacement for Unity's manual editor controls or a restriction on arbitrary `eval` code.

## Preview and test scene

Dialogue clips expose `Template > Audio Output`: **Window** is the default and uses the subtitle window's assigned AudioSource; **Speaker** uses the assigned `DialogueSpeaker.AudioSource`, including its spatial settings. Speaker mode does not require a subtitle window and never falls back to Window when its speaker/source is missing. `cutscene_validate` reports that missing configuration. Subtitle display is independent of this choice.

The storyboard uses one TMP overlay plus one full-frame placeholder card. Ordinary game playback leaves it disabled. The test driver intentionally enables it so pressing Play in the test scene demonstrates the feature.

`cutscene_preview --shot ...` seeks directly: earlier signals, activation, or animation may not have run. It is for checking the edit, not proving the full playback path. Full playback starts from the beginning through `SceneTimeline`, `PlaybackControls`, and the real subtitle presenter. The module test checks playback focus; gameplay-specific player-input locking belongs in the consuming game's integration tests.

The test scene includes the shared `TestReadout`, two cast figures, repeated Wide/CloseUp coverage, continuous audio, held and non-held dialogue, and a placeholder. The saved edit includes the two-second `test-025` insertion before locked `test-030`. The test driver writes its own `[Gameplay]` messages for shot entry, actual live camera, dialogue start/end/hold, playback focus, the music playable's time, and completion. No Boomer logger or player component is required. When `AutoAdvance` is enabled, it advances held dialogue through `PlaybackControls` after two seconds; disable it to use the input controls manually. The first dialogue clip uses `Tests/Fixtures/RecordedLine.wav`, a copy of the recorded test line.

Check insertion → Undo → Redo in Edit Mode, including clip assets and director bindings. Also check locked-shot refusal, unlock, unchanged spanning audio, and deliberately invalid bindings/overlaps. Then run from the beginning, read the gameplay log, and capture the Game/Scene views. Compilation alone is not verification.

## Phase A checks — 2026-11-20

Passed in the live editor: CLI add/insert, locked-edit rejection, explicit unlock and text edit, duplicate-ID and spanning-dialogue rejection, overlap/missing-binding validation, insertion Undo/Redo including camera bindings, and marker ripple Undo/Redo. Full playback completed through the existing runner, subtitle, input, and camera systems. Music playable time progressed across the inserted interval without resetting. From-shot preview and the placeholder/subtitle views were checked separately.

The test subtitle instance removes the unused `UIFollow` component: its shared implementation still receives Cinemachine callbacks while disabled and moves a screen-space subtitle. The shared prefab/code are unchanged. Subtitle layout overrides belong to this test instance.

Not exercised: a player build or physical keyboard/gamepad input. The test advances using the same `PlaybackControls.Advance()` entry point as input. Camera animation, transitions, and compound choreography remain outside Phase A.

Audio-level correction (2026-11-21): the initial tone reached Unity's listener at only about -44 dB peak. Raised the fixture tone and source levels; full Timeline playback measured about -18 dB peak at the listener during the inserted interval. This checks Unity's output signal, not the machine's speakers. The background track uses a 220 Hz test tone. The continuous clip ends at 12 seconds; the later cue plays at 13 seconds after advancing the held dialogue. Recorded dialogue uses the selected Window/Speaker output separately.

Audio routing checks (2026-11-23): exercised the user's recorded first line through full `SceneTimeline.Play()` runs. Window output played only on the window source; Speaker output played only on the speaker source with spatial blend set to 3D. Speaker output also played with the subtitle presenter disabled. Missing speaker and missing speaker source each logged one error and played on neither source. Window narration without a speaker played normally. The validator rejected missing Speaker configuration and accepted unnamed Window narration. Temporary test settings were restored; the user's recording and original output selection were retained. The legacy `DialoguePanel` branch compiled but was not play-tested.

## Extraction checks — 2026-11-28

Moved into this folder with original GUIDs and type-migration attributes. The scene reloads without missing scripts and has no Boomer/game asset dependencies. Insertion/append, locks, validation, marker ripple, and Undo/Redo were exercised again, including restored camera bindings. Full playback held, advanced through `PlaybackControls`, completed, and released focus. From-shot preview and the visible readout/card were checked. All six audio-routing checks above passed using the local recording copy. The shared readout was also checked in the existing Boomer `TestRagdoll` scene. The saved test retains `AutoAdvance = false` and the original Window audio selection.
