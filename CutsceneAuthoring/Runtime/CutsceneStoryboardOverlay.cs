using TMPro;
using UnityEngine;

namespace stoogebag.Cutscenes
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Boomer.Cutscenes", "Assembly-CSharp", null)]
    public class CutsceneStoryboardOverlay : MonoBehaviour
    {
        public CutsceneAuthoring Authoring;
        public GameObject Display;
        public GameObject PlaceholderCard;
        public TMP_Text OverlayText;
        public TMP_Text CardText;
        public bool PreviewEnabled { get; set; }

        private void LateUpdate()
        {
            var visible = PreviewEnabled && Authoring != null && Authoring.Runner.IsPlaying;
            if (Display != null) Display.SetActive(visible);
            var clip = visible ? Authoring.ShotAt(Authoring.Director.time) : null;
            var shot = clip?.asset as ShotTimelineClip;
            if (PlaceholderCard != null) PlaceholderCard.SetActive(shot != null && shot.ShowPlaceholderCard);
            if (shot == null) return;
            if (OverlayText != null)
                OverlayText.text = $"{shot.Id}  |  {shot.Label}\n{shot.Status}  |  {shot.CameraKey}  |  {(shot.Locked ? "Locked" : "Editable")}\n{Authoring.Director.time:0.0}s  [{clip.start:0.0}–{clip.end:0.0}]\n{shot.Description}\n{shot.Notes}";
            if (CardText != null) CardText.text = $"{shot.Label}\n\n{shot.Description}\n\n{shot.Notes}";
        }

        private void OnDisable()
        {
            if (Display != null) Display.SetActive(false);
        }
    }
}
