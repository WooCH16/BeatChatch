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
        private const float HitX = 202f;
        private const float LaneY = 702f;
        private const float NoteSize = 60f;
        // 128 BPM / four slots per beat = 117.1875 ms; notes are 65.625 px apart.
        private const float NoteSpeed = 560f;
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
            float x = HitX + (float)(cue.SongTime - now) * NoteSpeed;
            // IMGUI notes have no Transform: snapshot their rendered position on the camera plane.
            var screen = new Vector3((Screen.width - 1440f * scale) / 2f + (x - NoteSize / 2) * scale,
                Screen.height - ((Screen.height - 900f * scale) / 2f + LaneY * scale), camera.nearClipPlane + 1f);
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
                string beatKey = Key("rhythm.beat", input.Actions.Rhythm.Beat);
                string captureKey = Key("rhythm.capture", input.Actions.Rhythm.Capture);
                bool ready = segment.Kind == RhythmPhaseKind.InitialReady || segment.Kind == RhythmPhaseKind.Ready;
                bool call = segment.Kind == RhythmPhaseKind.Call;
                Color phaseColor = ready ? Color.white : call ? Blue : Mint;

                Box(new Rect(24, 584, 1392, 236), Panel);
                Box(new Rect(24, 584, 1392, 4), phaseColor);
                string phase = ready ? "준비 · 곧 시작해요" : call ? "듣기 · 몬스터의 리듬을 기억하세요" : "따라 하기 · [" + beatKey + "]를 눌러주세요";
                Label(new Rect(46, 594, 800, 34), segment.Round + " 라운드  ·  " + phase, textStyle, phaseColor);
                if (Time.unscaledTimeAsDouble < feedbackUntil)
                    Label(new Rect(835, 594, 550, 34), feedback, smallStyle, feedbackColor);
                DrawBeatGuide(segment, now, phaseColor, ready);

                Box(new Rect(174, LaneY - 8, 1210, NoteSize + 16), new Color(.08f, .12f, .18f));
                // The white judge line remains above the moving notes.
                foreach (var cue in judgement.Chart.Cues)
                {
                    DrawNote(cue, cue.SongTime - 12d * clock.SecondsPerBeat, now, true, beatKey, captureKey);
                    DrawNote(cue, cue.SongTime, now, false, beatKey, captureKey);
                }
                Box(new Rect(HitX - 2f, LaneY - 14f, 4f, NoteSize + 28f), Color.white);
                if (ready)
                {
                    int remaining = Math.Max(1, Math.Min(4, (int)Math.Ceiling((segment.End - now) / clock.SecondsPerBeat)));
                    Label(new Rect(42, LaneY - 25, 112, 90), remaining.ToString(), countdownStyle, Color.white);
                }
                else Label(new Rect(38, LaneY + 12, 120, 40), call ? "잘 들어요" : "여기서 입력", smallStyle, Color.white);

                double gauge = judgement.Session.Gauge;
                double chance = Math.Max(0d, Math.Min(100d, gauge));
                Label(new Rect(46, 777, 1340, 32),
                    "흰 선에 맞춰 입력  ·  마지막 [" + captureKey + "] 한 번으로 포획  ·  게이지 " + gauge.ToString("F1") +
                    "점 = 성공 확률 " + chance.ToString("F1") + "%", smallStyle, Gold);
            }
            finally { GUI.color = previousColor; GUI.matrix = previousMatrix; }
        }

        private void DrawBeatGuide(RhythmSegment segment, double now, Color color, bool ready)
        {
            int beats = ready ? 4 : 8;
            double position = Math.Max(0d, (now - segment.Start) / clock.SecondsPerBeat);
            int current = Math.Min(beats - 1, (int)Math.Floor(position));
            Label(new Rect(46, 638, 132, 32), ready ? "준비 박자" : "8박자 리듬", smallStyle, Color.white);
            float cell = 1180f / beats;
            for (int i = 0; i < beats; i++)
            {
                var box = new Rect(190 + i * cell, 636, cell - 8, 32);
                Box(box, i == current ? color : new Color(.13f, .18f, .25f));
                Label(box, (i + 1).ToString(), centeredStyle, i == current ? new Color(.025f, .04f, .07f) : Color.white);
            }
        }

        private void DrawNote(RhythmCue cue, double cueTime, double now, bool call, string beatKey, string captureKey)
        {
            float x = HitX + (float)(cueTime - now) * NoteSpeed;
            if (x < HitX - NoteSize - 16 || x > 1384 - NoteSize / 2) return;
            // Capture is resolved separately; its cue intentionally has no Z-grade result.
            var grade = call || cue.IsCapture ? RhythmGrade.Pending : judgement.Session.GetGrade(cue.Id);
            Color color = call ? Blue : cue.IsCapture ? Gold : Mint;
            string symbol = call ? "♪" : cue.IsCapture ? captureKey : beatKey;
            if (grade != RhythmGrade.Pending)
            {
                color = grade == RhythmGrade.Miss ? new Color(.89f, .36f, .35f) : Gold;
                symbol = grade == RhythmGrade.Miss ? "×" : "✓";
            }
            var box = new Rect(x - NoteSize / 2, LaneY, NoteSize, NoteSize);
            Box(new Rect(box.x - 2, box.y - 2, box.width + 4, box.height + 4), cue.IsCapture && !call ? Gold : new Color(.85f, .94f, 1f, .6f));
            Box(box, color);
            keyStyle.fontSize = symbol.Length <= 3 ? 30 : symbol.Length <= 6 ? 20 : 14;
            Label(box, symbol, keyStyle, new Color(.015f, .035f, .06f));
            if (cue.IsCapture && !call)
                Label(new Rect(box.x - 42, LaneY - 28, NoteSize + 84, 26), "마지막 포획", centeredStyle, Gold);
        }

        private string Key(string id, InputAction action) => rebinding != null ?
            rebinding.GetBindingDisplayString(id) : action.GetBindingDisplayString();
        private void EnsureStyles()
        {
            if (textStyle != null) return;
            textStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            textStyle.normal.textColor = Color.white;
            smallStyle = new GUIStyle(textStyle) { fontSize = 19, fontStyle = FontStyle.Normal };
            centeredStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            keyStyle = new GUIStyle(centeredStyle) { fontSize = 30 };
            countdownStyle = new GUIStyle(centeredStyle) { fontSize = 64 };
        }
        private static void Box(Rect rect, Color color) { GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); }
        private static void Label(Rect rect, string value, GUIStyle style, Color color)
        { GUI.color = color; GUI.Label(rect, value, style); }
    }
}
