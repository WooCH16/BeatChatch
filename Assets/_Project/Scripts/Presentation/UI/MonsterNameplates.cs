using BeatCatch.Flow;
using UnityEngine;

namespace BeatCatch.Presentation
{
    public sealed class MonsterNameplates : MonoBehaviour
    {
        [SerializeField] private FieldBattleFlow flow;
        private Font font;
        private bool ownsFont;
        private GUIStyle style;
        private void OnEnable() { font = DemoTypography.Load(out ownsFont); }
        private void OnDisable() { if (ownsFont && font != null) Destroy(font); style = null; }
        private void OnGUI()
        {
            if (flow == null || flow.State != FieldBattleState.Field || flow.IsPaused || flow.ModalOpen || flow.Field == null) return;
            Camera camera = Camera.main;
            if (camera == null) return;
            if (style == null) style = new GUIStyle(GUI.skin.box)
                { font = font, fontSize = 18, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(8, 8, 3, 3) };
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            try
            {
                foreach (var actor in flow.Field.Spawner.Actors)
                {
                    if (actor == null || !actor.gameObject.activeInHierarchy || actor.Instance == null) continue;
                    Vector3 point = camera.WorldToScreenPoint(actor.transform.position + Vector3.up * 2.1f);
                    if (point.z <= 0 || point.x < 0 || point.x > Screen.width || point.y < 0 || point.y > Screen.height) continue;
                    string name = actor.Definition.DisplayName;
                    float width = Mathf.Min(Screen.width - 16, Mathf.Max(100, style.CalcSize(new GUIContent(name)).x));
                    float headerBottom = Mathf.Max(100, Screen.height * .27f);
                    GUI.Box(new Rect(Mathf.Clamp(point.x - width / 2, 8, Screen.width - width - 8),
                        Mathf.Clamp(Screen.height - point.y, headerBottom, Mathf.Max(headerBottom, Screen.height - 115)), width, 32), name, style);
                }
            }
            finally { GUI.matrix = old; }
        }
    }
}
