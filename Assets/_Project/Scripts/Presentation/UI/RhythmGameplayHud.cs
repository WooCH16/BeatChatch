using System;
using System.Collections.Generic;
using BeatCatch.Flow;
using BeatCatch.Input;
using BeatCatch.Rhythm;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BeatCatch.Presentation
{
    // Presentation only. All cue timing, grades and capture probability are read from the game session.
    public sealed class RhythmGameplayHud : MonoBehaviour
    {
        [SerializeField] private FieldBattleFlow flow;
        [SerializeField] private GameInputReader input;
        [SerializeField] private InputRebindingController rebinding;
        [SerializeField] private RhythmJudgementController judgement;
        [SerializeField] private RhythmClock clock;
        [SerializeField] private RhythmInputBridge timing;
        [NonSerialized] private Font font;
        [NonSerialized] private GUIStyle textStyle, smallStyle, centeredStyle, keyStyle, countdownStyle;
        private bool ownsFont;
        private string feedback = "";
        private Color feedbackColor = Color.white;
        private double feedbackUntil;
        private static readonly Color Panel = new Color(.025f, .045f, .085f, .97f);
        private static readonly Color Blue = new Color(.37f, .72f, 1f);
        private static readonly Color Mint = new Color(.27f, .96f, .69f);
        private static readonly Color Gold = new Color(1f, .82f, .22f);
        private const float HitY = 690f;
        private const float TopY = 270f;
        private const float NoteSpeed = 280f;
        private const float LaneCenter = 720f;
        private static float LaneX(int lane, float depth) => LaneCenter + (lane - 1) * Mathf.Lerp(68f, 155f, depth);
        private sealed class NoteFeedback
        {
            public Camera Camera;
            public Vector3 WorldPosition, WorldDrift;
            public string Text;
            public Color Color;
            public double Started;
        }
        private readonly List<NoteFeedback> noteFeedback = new List<NoteFeedback>();
        private const double NoteFeedbackDuration = .3;

        private void OnEnable()
        {
            font = DemoTypography.Load(out ownsFont);
            ClearStyles();
            if (judgement != null) judgement.Judged += OnJudged;
            if (clock != null) clock.Started += ClearFeedback;
            ClearFeedback();
        }
        private void OnDisable()
        {
            if (judgement != null) judgement.Judged -= OnJudged;
            if (clock != null) clock.Started -= ClearFeedback;
            if (ownsFont && font != null)
            {
                if (Application.isPlaying) Destroy(font);
                else DestroyImmediate(font);
            }
            font = null;
            noteFeedback.Clear();
            ClearStyles();
        }
        private void ClearStyles() { textStyle = smallStyle = centeredStyle = keyStyle = countdownStyle = null; }
        private void ClearFeedback() { feedback = ""; feedbackUntil = 0; noteFeedback.Clear(); }
        private void OnJudged(RhythmJudgementResult result)
        {
            switch (result.Kind)
            {
                case RhythmResultKind.Perfect: feedback = "정확해요!"; feedbackColor = Mint; break;
                case RhythmResultKind.Good: feedback = "좋아요!"; feedbackColor = Blue; break;
                case RhythmResultKind.Miss: feedback = "노트를 놓쳤어요"; feedbackColor = new Color(1f, .48f, .42f); break;
                case RhythmResultKind.EmptyGrace: feedback = "노트가 판정선에 닿을 때 눌러주세요"; feedbackColor = Gold; break;
                case RhythmResultKind.EmptyPenalty: feedback = "너무 자주 누르면 게이지가 줄어요"; feedbackColor = Gold; break;
                case RhythmResultKind.EmptyCooldown: return;
                default: return;
            }
            feedbackUntil = Time.unscaledTimeAsDouble + .85;
            if (result.Kind == RhythmResultKind.Perfect || result.Kind == RhythmResultKind.Good || result.Kind == RhythmResultKind.Miss)
                AddNoteFeedback(result);
        }

        private void AddNoteFeedback(RhythmJudgementResult result)
        {
            var camera = Camera.main;
            if (camera == null || judgement.Chart == null || result.CueId < 0 || result.CueId >= judgement.Chart.Cues.Length) return;
            var cue = judgement.Chart.Cues[result.CueId];
            double now = timing.ToSongTime(AudioSettings.dspTime);
            float scale = Mathf.Min(Screen.width / 1440f, Screen.height / 900f);
            float y = HitY - (float)(cue.SongTime - now) * NoteSpeed;
            float depth = Mathf.Clamp01((y - TopY) / (HitY - TopY));
            float x = LaneX(cue.Lane, depth);
            var screen = new Vector3((Screen.width - 1440f * scale) / 2f + x * scale,
                Screen.height - ((Screen.height - 900f * scale) / 2f + y * scale), camera.nearClipPlane + 1f);
            var world = camera.ScreenToWorldPoint(screen);
            noteFeedback.Add(new NoteFeedback
            {
                Camera = camera, WorldPosition = world,
                WorldDrift = camera.ScreenToWorldPoint(screen + new Vector3(-40f, 45f, 0) * scale) - world,
                Text = result.Kind.ToString(), Color = feedbackColor, Started = Time.unscaledTimeAsDouble
            });
        }
        private void Update()
        {
            double now = Time.unscaledTimeAsDouble;
            noteFeedback.RemoveAll(item => item.Camera == null || now - item.Started >= NoteFeedbackDuration);
        }
        private void DrawNoteFeedback()
        {
            if (noteFeedback.Count == 0) return;
            EnsureStyles();
            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color;
            try
            {
                GUI.matrix = Matrix4x4.identity;
                float scale = Mathf.Min(Screen.width / 1440f, Screen.height / 900f);
                foreach (var item in noteFeedback)
                {
                    if (item.Camera == null || !item.Camera.enabled) continue;
                    float t = Mathf.Clamp01((float)((Time.unscaledTimeAsDouble - item.Started) / NoteFeedbackDuration));
                    Vector3 screen = item.Camera.WorldToScreenPoint(item.WorldPosition + item.WorldDrift * t);
                    Color color = item.Color;
                    color.a *= 1f - t;
                    keyStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(27 * scale));
                    keyStyle.alignment = TextAnchor.MiddleRight;
                    Label(new Rect(screen.x - 150 * scale, Screen.height - screen.y - 38 * scale,
                        150 * scale, 34 * scale), item.Text, keyStyle, color);
                }
            }
            finally
            {
                keyStyle.alignment = TextAnchor.MiddleCenter;
                GUI.color = previousColor; GUI.matrix = previousMatrix;
            }
        }

        private void OnGUI()
        {
            DrawGameplayHud();
            // Draw after the lane, including the last judgement when battle state changes.
            DrawNoteFeedback();
        }
        private void DrawGameplayHud()
        {
            if (flow == null || judgement == null || clock == null || timing == null || input == null ||
                flow.State != FieldBattleState.Battle || flow.IsPaused || !clock.IsActive ||
                judgement.Chart == null || judgement.Session == null || judgement.Battle == null) return;
            EnsureStyles();
            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color;
            try
            {
                float scale = Mathf.Min(Screen.width / 1440f, Screen.height / 900f);
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1440f * scale) / 2f,
                    (Screen.height - 900f * scale) / 2f, 0), Quaternion.identity, new Vector3(scale, scale, 1));
                var segment = judgement.Battle.CurrentSegment;
                double now = timing.ToSongTime(AudioSettings.dspTime);
                string[] keys = {
                    Key("rhythm.beat", input.Actions.Rhythm.Beat),
                    Key("rhythm.laneJ", input.Actions.Rhythm.LaneJ),
                    Key("rhythm.capture", input.Actions.Rhythm.Capture)
                };
                bool ready = segment.Kind == RhythmPhaseKind.InitialReady || segment.Kind == RhythmPhaseKind.Ready;
                bool call = segment.Kind == RhythmPhaseKind.Call;
                Color phaseColor = ready ? Color.white : call ? Blue : Mint;
                Box(new Rect(360, 115, 720, 58), new Color(.025f, .045f, .085f, .76f));
                string phase = ready ? "준비 · 곧 시작해요" : call ? "듣기 · 몬스터의 리듬" : "따라 하기 · 노트의 키를 누르세요";
                Label(new Rect(375, 123, 690, 38), segment.Round + " 라운드 · " + phase, textStyle, phaseColor);
                if (Time.unscaledTimeAsDouble < feedbackUntil)
                    Label(new Rect(1035, 365, 360, 34), feedback, smallStyle, feedbackColor);
                // Translucent bands widen toward the player to suggest a perspective lane.
                const int slices = 28;
                for (int i = 0; i < slices; i++)
                {
                    float depth = (i + .5f) / slices;
                    float y = Mathf.Lerp(TopY, HitY, depth);
                    float width = Mathf.Lerp(65f, 148f, depth);
                    for (int lane = 0; lane < 3; lane++)
                        Box(new Rect(LaneX(lane, depth) - width / 2, y, width, (HitY - TopY) / slices + 1),
                            new Color(.035f, .08f, .14f, .32f));
                }
                foreach (var cue in judgement.Chart.Cues)
                {
                    if (cue.Round != segment.Round || cue.Pair != segment.Pair) continue;
                    if (call) DrawNote(cue, cue.SongTime - 12d * clock.SecondsPerBeat, now, true, keys);
                    else if (segment.Kind == RhythmPhaseKind.Response || segment.Kind == RhythmPhaseKind.Ready)
                        DrawNote(cue, cue.SongTime, now, false, keys);
                }
                Box(new Rect(475, HitY - 2, 490, 5), Color.white);
                for (int lane = 0; lane < 3; lane++)
                {
                    Rect keyRect = new Rect(LaneX(lane, 1f) - 70, HitY + 8, 140, 38);
                    Box(keyRect, new Color(.875f, .894f, .918f, 1f));
                    Label(keyRect, keys[lane], centeredStyle, new Color(.043f, .071f, .125f));
                }
                if (ready)
                {
                    int remaining = Math.Max(1, Math.Min(4, (int)Math.Ceiling((segment.End - now) / clock.SecondsPerBeat)));
                    Label(new Rect(315, 370, 112, 90), remaining.ToString(), countdownStyle, Color.white);
                }
                double gauge = judgement.Session.Gauge;
                double chance = Math.Max(0d, Math.Min(100d, gauge));
                Label(new Rect(365, 755, 740, 35), "마지막 [" + keys[2] + "] 포획 · 게이지 " + gauge.ToString("F1") +
                    "점 = 성공 확률 " + chance.ToString("F1") + "%", centeredStyle, Gold);
            }
            finally { GUI.color = previousColor; GUI.matrix = previousMatrix; }
        }

        private void DrawNote(RhythmCue cue, double cueTime, double now, bool call, string[] keys)
        {
            float y = HitY - (float)(cueTime - now) * NoteSpeed;
            if (y < TopY || y > HitY + 35f) return;
            var grade = call || cue.IsCapture ? RhythmGrade.Pending : judgement.Session.GetGrade(cue.Id);
            if (!call && grade != RhythmGrade.Pending) return;
            float depth = Mathf.Clamp01((y - TopY) / (HitY - TopY));
            float width = Mathf.Lerp(54f, 132f, depth);
            float height = Mathf.Lerp(22f, 44f, depth);
            float x = LaneX(cue.Lane, depth);
            Color color = call ? Blue : cue.IsCapture ? Gold : Mint;
            var box = new Rect(x - width / 2, y - height / 2, width, height);
            Box(new Rect(box.x - 2, box.y - 2, box.width + 4, box.height + 4), new Color(.9f, .97f, 1f, .8f));
            color.a = .68f;
            Box(box, color);
            keyStyle.fontSize = Mathf.RoundToInt(Mathf.Lerp(13f, 23f, depth));
            Label(box, call ? "♪ " + keys[cue.Lane] : keys[cue.Lane], keyStyle, Color.white);
            if (cue.IsCapture && !call)
                Label(new Rect(box.x - 30, box.y - 26, box.width + 60, 24), "마지막 포획", centeredStyle, Gold);
        }

        private string Key(string id, InputAction action) => rebinding != null ?
            rebinding.GetBindingDisplayString(id) : action.GetBindingDisplayString();
        private void EnsureStyles()
        {
            if (textStyle != null) return;
            textStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            textStyle.normal.textColor = Color.white;
            smallStyle = new GUIStyle(textStyle) { fontSize = 19, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft };
            centeredStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            keyStyle = new GUIStyle(centeredStyle) { fontSize = 30 };
            countdownStyle = new GUIStyle(centeredStyle) { fontSize = 64 };
        }
        private static void Box(Rect rect, Color color) { GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); }
        private static void Label(Rect rect, string value, GUIStyle style, Color color)
        { GUI.color = color; GUI.Label(rect, value, style); }
    }
}
