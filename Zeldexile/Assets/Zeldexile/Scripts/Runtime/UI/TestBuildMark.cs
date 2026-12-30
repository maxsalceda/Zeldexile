using UnityEngine;

namespace Zeldexile.UI
{
    /// <summary>
    /// The line at the foot of the screen of a build made for testers: "TEST BUILD · Version 0.1.0 · December 26, 2026".
    /// The build writes the text (WindowsBuild, "-zxbeta"); any other build has none and nothing is created.
    /// </summary>
    public sealed class TestBuildMark : MonoBehaviour
    {
        public const string Resource = "TestBuild";
        private string _text;
        private GUIStyle _style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var stamp = Resources.Load<TextAsset>(Resource);
            if (stamp == null) return;
            var go = new GameObject("Rodapé de teste");
            DontDestroyOnLoad(go);
            go.AddComponent<TestBuildMark>()._text = stamp.text.Trim();
            Debug.Log("Rodapé: " + stamp.text.Trim());
        }

        private void OnGUI()
        {
            // In every event: the order of the scripts is settled before the painting one.
            GUI.depth = -200;
            if (Event.current.type != EventType.Repaint) return;
            float scale = Mathf.Max(.75f, Mathf.Min(Screen.width / 1600f, Screen.height / 900f));
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold, wordWrap = false,
                padding = new RectOffset(), normal = { textColor = Color.white } };
            _style.fontSize = Mathf.RoundToInt(14 * scale);
            var where = new Rect(0, 0, Screen.width - 14 * scale, Screen.height - 7 * scale);
            var before = GUI.color;
            GUI.color = new Color(0, 0, 0, .8f);
            GUI.Label(new Rect(where.x + scale, where.y + scale, where.width, where.height), _text, _style);
            GUI.color = new Color(1, .97f, .88f, .9f);
            GUI.Label(where, _text, _style);
            GUI.color = before;
        }
    }
}
