using BeatCatch.Flow;
using BeatCatch.Rhythm;
using UnityEngine;
using UnityEngine.UI;

namespace BeatCatch.Presentation
{
    // One presentation callback starts both effects; scoring stays in the battle session.
    public sealed class RoundClearFeedback : MonoBehaviour
    {
        [SerializeField] private RhythmJudgementController judgement;
        [SerializeField] private FieldBattleFlow flow;
        [SerializeField] private FieldCameraRig cameraRig;
        private Canvas overlay;
        private Image flash;
        private double started = double.NegativeInfinity;

        private void Awake()
        {
            var canvasObject = new GameObject("RoundClearFlash", typeof(RectTransform), typeof(Canvas));
            overlay = canvasObject.GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 32760;
            var imageObject = new GameObject("WhiteFlash", typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(canvasObject.transform, false);
            flash = imageObject.GetComponent<Image>();
            flash.raycastTarget = false;
            var rect = flash.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            flash.color = Color.clear;
            overlay.enabled = false;
        }
        private void OnEnable() { judgement.RoundCleared += Play; }
        private void OnDisable()
        {
            if (judgement != null) judgement.RoundCleared -= Play;
            if (overlay != null) overlay.enabled = false;
            if (cameraRig != null) cameraRig.ClearShake();
            started = double.NegativeInfinity;
        }
        private void OnDestroy() { if (overlay != null) Destroy(overlay.gameObject); }
        private void Play(int round)
        {
            started = Time.unscaledTimeAsDouble;
            flash.color = new Color(1f, 1f, 1f, .65f);
            overlay.enabled = true;
            cameraRig.PlayClearShake();
        }
        private void Update()
        {
            float alpha = .65f * (1f - Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - started) / .3f));
            overlay.enabled = alpha > 0 && !flow.IsPaused;
            flash.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
