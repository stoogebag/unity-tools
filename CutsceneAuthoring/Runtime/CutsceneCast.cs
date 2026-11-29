using System;
using UnityEngine;

namespace stoogebag.Cutscenes
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Boomer.Cutscenes", "Assembly-CSharp", null)]
    public class CutsceneCast : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public string Key;
            public Transform Root;
            public Transform Face;
            public Transform Chest;
        }

        public Entry[] Entries = Array.Empty<Entry>();
    }
}
