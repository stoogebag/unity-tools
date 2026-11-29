using Unity.Cinemachine;
using UnityEngine;

namespace stoogebag.Cutscenes
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Boomer.Cutscenes", "Assembly-CSharp", null)]
    [RequireComponent(typeof(CinemachineCamera))]
    public class CutsceneCameraMetadata : MonoBehaviour
    {
        public string Key;
        public bool Locked;
        public CutsceneCameraPreset Preset;
        [TextArea] public string Notes;
        public CinemachineCamera Camera => GetComponent<CinemachineCamera>();
    }
}
