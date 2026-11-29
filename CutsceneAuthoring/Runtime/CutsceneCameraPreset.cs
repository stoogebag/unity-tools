using Unity.Cinemachine;
using UnityEngine;

namespace stoogebag.Cutscenes
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Boomer.Cutscenes", "Assembly-CSharp", null)]
    [CreateAssetMenu(menuName = "stoogebag/Cutscenes/Camera Preset")]
    public class CutsceneCameraPreset : ScriptableObject
    {
        public string Key;
        [TextArea] public string Usage;
        public Vector3 TargetLocalOffset = new Vector3(0, 1, -5);
        [Range(1, 179)] public float FieldOfView = 40;

        public void Apply(CinemachineCamera camera, Transform target)
        {
            camera.transform.position = target.TransformPoint(TargetLocalOffset);
            camera.transform.LookAt(target.position);
            var lens = camera.Lens;
            lens.FieldOfView = FieldOfView;
            camera.Lens = lens;
        }
    }
}
