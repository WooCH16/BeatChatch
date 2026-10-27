using BeatCatch.Flow;
using BeatCatch.Input;
using BeatCatch.Rhythm;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BeatCatch.Presentation
{
    // Field header and result/pause shell. The rhythm lane is drawn by RhythmGameplayHud.
    public sealed class FieldBattleHud : MonoBehaviour
    {
        [SerializeField] private FieldBattleFlow flow;
        [SerializeField] private GameInputReader input;
        [SerializeField] private RhythmJudgementController judgement;
        [SerializeField] private RhythmClock clock;
        [SerializeField] private RhythmInputBridge timing;
        [SerializeField] private Text heading;
        [SerializeField] private Text help;
        [SerializeField] private Text stats;
        [SerializeField] private Text resultText;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button returnButton;
        [System.NonSerialized] private Font font;
        private bool ownsFont;
        private bool overlayOpen;
        private string latest = "";
        public bool ResultVisible => resultPanel.activeSelf;
        public bool PauseVisible => pausePanel.activeSelf;
        public void SetOverlayOpen(bool value) { overlayOpen = value; RefreshPanels(); }
        private void OnEnable()
        {
            font = DemoTypography.Load(out ownsFont);
            foreach (var text in GetComponentsInChildren<Text>(true)) text.font = font;
            flow.Changed += RefreshPanels;
            judgement.Judged += OnJudged;
            clock.Started += OnClockStarted;
            resumeButton.onClick.AddListener(flow.Resume);
            returnButton.onClick.AddListener(flow.ReturnToField);
            RefreshPanels();
        }
        private void OnDisable()
        {
            if (flow != null) flow.Changed -= RefreshPanels;
            if (judgement != null) judgement.Judged -= OnJudged;
            if (clock != null) clock.Started -= OnClockStarted;
            resumeButton.onClick.RemoveListener(flow.Resume);
            returnButton.onClick.RemoveListener(flow.ReturnToField);
            if (ownsFont && font != null) Destroy(font);
            font = null;
        }
        private void OnClockStarted() { latest = ""; }
        private void OnJudged(RhythmJudgementResult value)
        {
            if (value.Kind == RhythmResultKind.Ignored) return;
            latest = value.Kind == RhythmResultKind.Miss ? "놓침" : value.Kind == RhythmResultKind.Perfect ? "정확해요!" :
                value.Kind == RhythmResultKind.Good ? "좋아요" : value.Kind == RhythmResultKind.EmptyGrace ? "입력 유예" : "불필요한 입력";
        }
        private void RefreshPanels()
        {
            pausePanel.SetActive(flow.IsPaused && !overlayOpen);
            resultPanel.SetActive(flow.State == FieldBattleState.Result && !overlayOpen);
            if (overlayOpen) return;
            if (EventSystem.current == null) return;
            if (flow.IsPaused) EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
            else if (flow.State == FieldBattleState.Result)
            {
                resultText.text = flow.LastResult.Message + $"\n게이지 {flow.LastResult.Gauge:F1}점 · 확률 {flow.LastResult.ChancePercent:F1}%" +
                    (flow.LastResult.Status == CaptureStatus.Captured && flow.CurrentMonster != null ? " · " + flow.CurrentMonster.Instance.Rank + " 랭크" : "");
                EventSystem.current.SetSelectedGameObject(returnButton.gameObject);
            }
            else EventSystem.current.SetSelectedGameObject(null);
        }
        private void Update()
        {
            heading.enabled = help.enabled = stats.enabled = !overlayOpen;
            string state = flow.State == FieldBattleState.Field ? "필드 탐험" :
                flow.State == FieldBattleState.EnteringBattle ? "몬스터와 조우했습니다" :
                flow.State == FieldBattleState.Returning ? "필드로 돌아가는 중" :
                flow.State == FieldBattleState.Reaction ? "포획 결과를 확인하는 중" :
                flow.State == FieldBattleState.LoadingField ? "필드 준비 중" : "리듬 포획";
            if (flow.State == FieldBattleState.Battle && judgement.Battle != null)
            {
                var phase = judgement.Battle.CurrentSegment;
                state = $"{phase.Round} 라운드 · " + (phase.Kind == RhythmPhaseKind.Call ? "CALL · 잘 들어보세요" :
                    phase.Kind == RhythmPhaseKind.Response ? "RESPONSE · " + input.Actions.Rhythm.Beat.GetBindingDisplayString() + "로 따라 하세요" : "READY · 준비하세요");
            }
            heading.text = flow.IsPaused ? "일시정지" : state;
            help.text = flow.State == FieldBattleState.Field ? (flow.Target != null ?
                $"[{input.Actions.Field.Interact.GetBindingDisplayString()}] {flow.Target.Definition.DisplayName} · 조우하기" :
                input.Actions.Field.Move.GetBindingDisplayString() + " 이동 · 정면 2.5m에서 조우 · Esc 메뉴") :
                flow.CurrentMonster != null ? flow.CurrentMonster.Definition.DisplayName + " · " + input.Actions.Rhythm.Beat.GetBindingDisplayString() + " 리듬 입력 · 마지막 " + input.Actions.Rhythm.Capture.GetBindingDisplayString() + " 포획 · Esc 일시정지" : "";
            var score = judgement.Session;
            stats.text = flow.State == FieldBattleState.Field ? $"포획한 몬스터 {flow.Captured.Count}마리" : score == null ? "" :
                $"포획 게이지 {score.Gauge:F1}   ·   콤보 {score.Combo}   ·   피버 {score.FeverPoints}/12   ·   {latest}";
        }
    }
}
