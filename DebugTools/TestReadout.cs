using System.Collections.Generic;
using UnityEngine;

namespace stoogebag.DebugTools
{
    /// <summary>
    /// On-screen status panel for test scenes: a title, ordered key/value rows, and a last-event line.
    /// Drop one on the scene's Logger object and feed it from the scene's driver so a human watching
    /// Play can tell what is happening without reading the console.
    /// </summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Boomer.DebugTools", "Assembly-CSharp", null)]
    public class TestReadout : MonoBehaviour
    {
        [SerializeField] private string title = "Test";
        [SerializeField] private bool visible = true;
        [SerializeField] private int fontSize = 16;
        [SerializeField] private float width = 360f;
        [SerializeField] private Vector2 offset = new Vector2(12f, 12f);

        private static TestReadout _instance;

        private readonly List<string> _keys = new List<string>();
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();
        private string _event;
        private GUIStyle _titleStyle;
        private GUIStyle _rowStyle;
        private GUIStyle _eventStyle;
        private Texture2D _background;

        public static TestReadout Instance => _instance;

        private void Awake()
        {
            _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            if (_background != null)
            {
                Destroy(_background);
            }
        }

        public void SetTitle(string value)
        {
            title = value;
        }

        public void Set(string key, string value)
        {
            if (!_values.ContainsKey(key))
            {
                _keys.Add(key);
            }

            _values[key] = value;
        }

        public void SetEvent(string value)
        {
            _event = value;
        }

        public void Clear()
        {
            _keys.Clear();
            _values.Clear();
            _event = null;
        }

        private void OnGUI()
        {
            if (!visible)
            {
                return;
            }

            EnsureStyles();

            var lineHeight = fontSize + 12f;
            var height = 50f + _keys.Count * lineHeight + (_event != null ? lineHeight + 6f : 0f);
            var panel = new Rect(offset.x, offset.y, width, height);

            GUI.DrawTexture(panel, _background);

            GUILayout.BeginArea(new Rect(panel.x + 12f, panel.y + 8f, panel.width - 24f, panel.height - 16f));
            GUILayout.Label(title, _titleStyle);
            foreach (var key in _keys)
            {
                GUILayout.Label(key + ": " + _values[key], _rowStyle);
            }

            if (_event != null)
            {
                GUILayout.Label(_event, _eventStyle);
            }

            GUILayout.EndArea();
        }

        private void EnsureStyles()
        {
            if (_background == null)
            {
                _background = new Texture2D(1, 1);
                _background.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.75f));
                _background.Apply();
            }

            if (_rowStyle != null && _rowStyle.fontSize == fontSize)
            {
                return;
            }

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize + 3,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = Color.white },
            };

            _rowStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                wordWrap = false,
                normal = { textColor = new Color(0.9f, 0.9f, 0.9f) },
            };

            _eventStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = FontStyle.Italic,
                wordWrap = false,
                normal = { textColor = new Color(1f, 0.85f, 0.4f) },
            };
        }
    }
}
