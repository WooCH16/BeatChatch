using System.Text;
using UnityEngine;

namespace BeatCatch.Beat
{
    // The quest on screen: the checklist at the top right (an orange title bar, one box per goal), what the guide says, and
    // the guide's name and "?" over their head. IMGUI like the rest of the HUD.
    public sealed class BeatQuestHud
    {
        private static readonly Color Orange = new(0.96f, 0.56f, 0.12f);
        private static readonly Color Panel = new(0.08f, 0.09f, 0.13f, 0.86f);
        private static readonly Color Done = new(0.45f, 0.9f, 0.5f);
        private static readonly Color Gold = new(1f, 0.85f, 0.25f);

        private const float TrackerW = 228f;
        private const float TrackerTitleH = 22f;
        private const float DialogueTitleH = 26f;

        private GUIStyle title, row, speaker, speech, hint, nameTag, mark, prompt;

        // The checklist, from the top right corner. Returns the y it ends at, for what is drawn below it. Nothing is
        // drawn until the quest has been given.
        public float DrawTracker(BeatBattleController c)
        {
            const float top = 12f, pad = 8f, boxSize = 12f, textX = 30f, gap = 5f;
            if (c.Quest.Stage == QuestStage.NotGiven || c.CurrentPhase != BeatBattleController.Phase.Play) return top;
            EnsureStyles();
            float x = Screen.width - TrackerW - 10f;
            float textW = TrackerW - textX - pad;
            var q = c.Quest;

            // The first goal not done yet is the goal now (gold). Each goal is wrapped at word breaks to the panel width.
            int now = -1;
            for (int i = 0; i < q.ObjectiveCount; i++) if (!q.ObjectiveDone(i)) { now = i; break; }
            var texts = new string[q.ObjectiveCount];
            var heights = new float[texts.Length];
            float body = pad;
            for (int i = 0; i < texts.Length; i++)
            {
                texts[i] = Wrap(q.ObjectiveText(i) + Where(c, i, now), row, textW);
                heights[i] = Mathf.Max(boxSize + 4f, row.CalcSize(new GUIContent(texts[i])).y);
                body += heights[i] + gap;
            }
            body += pad - gap;

            Fill(new Rect(x, top, TrackerW, TrackerTitleH), Orange);
            GUI.Label(new Rect(x + 8f, top, TrackerW - 16f, TrackerTitleH), "퀘스트  ·  스피릿 수집가", title);
            Fill(new Rect(x, top + TrackerTitleH, TrackerW, body), Panel);

            float y = top + TrackerTitleH + pad;
            for (int i = 0; i < texts.Length; i++)
            {
                bool done = q.ObjectiveDone(i);
                var box = new Rect(x + 9f, y + 2f, boxSize, boxSize);
                Fill(box, new Color(1f, 1f, 1f, 0.85f));
                Fill(new Rect(box.x + 1.5f, box.y + 1.5f, boxSize - 3f, boxSize - 3f), new Color(0.1f, 0.11f, 0.15f));
                if (done) Fill(new Rect(box.x + 3f, box.y + 3f, boxSize - 6f, boxSize - 6f), Done);
                row.normal.textColor = done ? Done : i == now ? Gold : new Color(1f, 1f, 1f, 0.55f);
                GUI.Label(new Rect(x + textX, y, textW + pad, heights[i]), texts[i], row);
                y += heights[i] + gap;
            }
            return top + TrackerTitleH + body;
        }

        // Where to go, as a second line under the goal that is on now: an arrow and the metres left.
        private static string Where(BeatBattleController c, int goal, int now)
        {
            if (goal != now) return "";
            if (goal == 1) return $"\n{c.GuideArrow}  길잡이까지 {c.DistanceToGuide:0} m";
            if (goal == 2) return $"\n{c.PortalArrow}  포털까지 {c.DistanceToFinish:0} m";
            return "";
        }

        // The guide's name over their head (and a gold "?" once there is something to report), and the prompt to talk.
        public void DrawGuide(BeatBattleController c)
        {
            if (c.CurrentPhase != BeatBattleController.Phase.Play || c.DialogueOpen) return;
            EnsureStyles();
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 s = cam.WorldToScreenPoint(c.GuidePosition + Vector3.up * 2.3f);
                if (s.z > 0f && s.z < 60f)
                {
                    float sy = Screen.height - s.y;
                    GUI.Label(new Rect(s.x - 80f, sy - 14f, 160f, 22f), BeatBattleController.GuideName, nameTag);
                    if (c.Quest.CanReport)
                    {
                        float bob = Mathf.Sin(Time.unscaledTime * 4f) * 4f;
                        GUI.Label(new Rect(s.x - 20f, sy - 52f + bob, 40f, 40f), "?", mark);
                    }
                }
            }
            if (c.CanTalkToGuide)
                GUI.Label(new Rect(0, Screen.height - 120f, Screen.width, 30f), $"F  {BeatBattleController.GuideName}에게 보고하기", prompt);
        }

        // The guide's speech along the bottom: the speaker on an orange bar, the text, the page and the buttons. The box is
        // as tall as the page needs (words are wrapped at spaces, never in the middle of a word).
        public void DrawDialogue(BeatBattleController c)
        {
            if (!c.DialogueOpen) return;
            EnsureStyles();
            const float side = 20f, buttonH = 34f, gap = 10f;
            float w = Mathf.Min(780f, Screen.width - 24f);
            string text = Wrap(c.DialogueText, speech, w - side * 2f);
            float textH = speech.CalcSize(new GUIContent(text)).y;
            float h = DialogueTitleH + gap + textH + gap + buttonH + gap;
            var box = new Rect((Screen.width - w) / 2f, Mathf.Max(8f, Screen.height - h - 16f), w, h);
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.35f));
            Fill(box, new Color(0.08f, 0.09f, 0.13f, 0.94f));
            Fill(new Rect(box.x, box.y, box.width, DialogueTitleH), Orange);
            GUI.Label(new Rect(box.x + 14f, box.y, box.width - 28f, DialogueTitleH), BeatBattleController.GuideName, speaker);
            GUI.Label(new Rect(box.x + side, box.y + DialogueTitleH + gap, w - side * 2f, textH + 4f), text, speech);

            float by = box.yMax - buttonH - gap;
            float cw = c.DialogueOnLastPage ? 210f : 110f;
            GUI.Label(new Rect(box.x + side, by, Mathf.Max(60f, w - cw - 140f - side * 2f), buttonH),
                $"{c.DialoguePageNumber}/{c.DialoguePageCount}   Enter · Space · F", hint);
            if (GUI.Button(new Rect(box.xMax - cw - 16f, by, cw, buttonH), c.DialogueConfirmLabel)) c.AdvanceDialogue();
            if (!c.DialogueOnLastPage && GUI.Button(new Rect(box.xMax - cw - 16f - 106f, by, 96f, buttonH), "건너뛰기")) c.SkipDialogue();
        }

        // IMGUI wraps Korean between any two characters, which splits a word in two. This breaks lines only at spaces (and
        // keeps the line breaks already in the text); a single word wider than the line stays whole.
        private static string Wrap(string text, GUIStyle style, float width)
        {
            var sb = new StringBuilder();
            var lines = text.Split('\n');
            for (int l = 0; l < lines.Length; l++)
            {
                if (l > 0) sb.Append('\n');
                string line = "";
                foreach (string word in lines[l].Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && style.CalcSize(new GUIContent(next)).x > width)
                    {
                        sb.Append(line).Append('\n');
                        line = word;
                    }
                    else line = next;
                }
                sb.Append(line);
            }
            return sb.ToString();
        }

        private static void Fill(Rect r, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void EnsureStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } };
            row = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = false, alignment = TextAnchor.UpperLeft, normal = { textColor = Color.white } };
            speaker = new GUIStyle(title) { fontSize = 15 };
            speech = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = false, alignment = TextAnchor.UpperLeft, normal = { textColor = Color.white } };
            hint = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.75f, 0.75f, 0.8f) } };
            nameTag = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } };
            mark = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } };
            prompt = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } };
        }
    }
}
