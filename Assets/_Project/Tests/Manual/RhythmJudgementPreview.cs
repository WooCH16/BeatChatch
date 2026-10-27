using BeatCatch.Input;
using BeatCatch.Rhythm;
using UnityEngine;

namespace BeatCatch.Validation
{
    // Temporary validation HUD. Production UI and capture resolution are separate work.
    public sealed class RhythmJudgementPreview : MonoBehaviour
    {
        [SerializeField] private RhythmJudgementController judgement;
        [SerializeField] private RhythmClock clock;
        [SerializeField] private RhythmInputBridge input;
        private string latest = "Press START / RESTART, listen to CALL, then repeat with Z.";
        [System.NonSerialized] private GUIStyle textStyle;
        [System.NonSerialized] private GUIStyle titleStyle;
        [System.NonSerialized] private GUIStyle noteStyle;
        private void OnEnable()
        {
            textStyle = titleStyle = noteStyle = null;
            judgement.Judged += OnJudged;
            judgement.CaptureResolved += OnCaptureResolved;
            clock.Started += OnStarted;
        }
        private void OnDisable()
        {
            if (judgement != null) judgement.Judged -= OnJudged;
            if (judgement != null) judgement.CaptureResolved -= OnCaptureResolved;
            if (clock != null) clock.Started -= OnStarted;
        }
        private void OnStarted() { latest = "Listen to CALL, repeat with Z. Last X: gauge 1 = capture chance 1%."; }
        private void OnCaptureResolved(CaptureResult result)
        { latest = $"{result.Message} / Chance {result.ChancePercent:F1}% / Draws {judgement.Battle.Capture.DrawCount}"; }
        private void OnJudged(RhythmJudgementResult result)
        {
            latest = result.Kind == RhythmResultKind.Miss ? "Miss / 놓쳤습니다." :
                result.Kind == RhythmResultKind.EmptyGrace ? "Empty input / grace" :
                result.Kind == RhythmResultKind.EmptyPenalty ? "Empty input / -2B, combo + fever reset" :
                $"{result.Kind} / {result.ErrorSeconds * 1000:+0.0;-0.0;0.0} ms";
        }
        private void OnGUI()
        {
            if (textStyle == null || titleStyle == null || noteStyle == null)
            {
                textStyle = new GUIStyle(GUI.skin.label) { fontSize = 18 };
                textStyle.normal = new GUIStyleState { textColor = Color.white };
                titleStyle = new GUIStyle(textStyle) { fontSize = 22, fontStyle = FontStyle.Bold };
                titleStyle.normal = new GUIStyleState { textColor = Color.white };
                noteStyle = new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleCenter };
                noteStyle.normal = new GUIStyleState { textColor = Color.black };
            }
            var oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / 1440f, Screen.height / 900f, 1));
            GUI.Box(new Rect(20, 670, 1400, 215), GUIContent.none);
            var state = judgement.Session;
            double now = input.ToSongTime(AudioSettings.dspTime);
            string phase = "STOPPED";
            if (judgement.Battle != null && judgement.Battle.IsPaused) phase = "PAUSED / RESUME RESTARTS THIS PHRASE";
            else if (judgement.Battle != null && judgement.Battle.IsFinished) phase = "RESULT / " + judgement.Battle.Capture.Result.Message;
            if (clock.IsActive && judgement.Chart != null)
            {
                phase = "READY";
                foreach (var phrase in judgement.Chart.Phrases)
                {
                    if (now >= phrase.Start - 12 * clock.SecondsPerBeat && now < phrase.Start - 4 * clock.SecondsPerBeat)
                        phase = $"R{phrase.Round} / Pair {phrase.Pair} / CALL - listen";
                    else if (now >= phrase.Start && now < phrase.End)
                        phase = $"R{phrase.Round} / Pair {phrase.Pair} / RESPONSE - Z";
                }
            }
            GUI.Label(new Rect(35, 678, 1360, 30), "JUDGEMENT CHECK / " + phase, titleStyle);
            string stats = state == null ? "Gauge 0 / Combo 0 / Fever 0 / 12" :
                $"Gauge {state.Gauge:F2} / Combo {state.Combo} / Fever {state.FeverPoints}/12 / Buff {state.FeverRemaining} left" +
                $"    Perfect {state.PerfectCount} / Good {state.GoodCount} / Miss {state.MissCount} / Empty {state.EmptyCount}";
            GUI.Label(new Rect(35, 711, 1360, 30), stats, textStyle);
            GUI.Label(new Rect(35, 741, 1360, 30), latest, textStyle);
            GUI.Label(new Rect(35, 779, 195, 65), "Z at the white line\nPerfect 70 / Good 120 ms", textStyle);
            Rect lane = new Rect(260, 783, 1130, 75);
            GUI.Box(lane, GUIContent.none);
            float hitX = lane.x + 80;
            var oldColor = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(hitX, lane.y + 4, 3, lane.height - 8), Texture2D.whiteTexture);
            if (state != null && clock.IsActive)
                foreach (var cue in judgement.Chart.Cues)
                {
                    DrawNote(cue, cue.SongTime, now, hitX, lane, state, false);
                    DrawNote(cue, cue.SongTime - 12 * clock.SecondsPerBeat, now, hitX, lane, state, true);
                }
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
        }
        private void DrawNote(RhythmCue cue, double time, double now, float hitX, Rect lane,
            RhythmJudgementSession state, bool call)
        {
            float x = hitX + (float)(time - now) * 220;
            if (x < lane.x + 8 || x > lane.xMax - 40) return;
            GUI.color = call ? new Color(.4f, .7f, 1) : cue.IsCapture ? Color.yellow : new Color(.4f, 1, .6f);
            var grade = state.GetGrade(cue.Id);
            if (!call && grade != RhythmGrade.Pending) GUI.color = grade == RhythmGrade.Miss ? Color.red : Color.gray;
            Rect tile = new Rect(x - 18, lane.y + 18, 38, 38);
            GUI.DrawTexture(tile, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(tile, call ? "♪" : cue.IsCapture ? "X" : "Z", noteStyle);
        }
    }
}
