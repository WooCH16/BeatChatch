using System;

namespace BeatCatch.Beat
{
    public enum QuestStage { NotGiven, Collecting, ReadyToReport, PortalOpen }

    // The base camp quest: the guide asks for `required` different species, the player reports back, and the portal opens.
    // No Unity dependency, so it is tested in Edit mode.
    public sealed class BeatQuest
    {
        public BeatQuest(int required) { Required = required; }

        public int Required { get; }
        public int Captured { get; private set; }
        public QuestStage Stage { get; private set; }
        public bool CanReport => Stage == QuestStage.ReadyToReport;
        public bool PortalOpen => Stage == QuestStage.PortalOpen;

        public void Accept()
        {
            if (Stage == QuestStage.NotGiven) Stage = QuestStage.Collecting;
        }

        // The number of different species caught this run. Only a quest that has been accepted moves on.
        public void SetCaptured(int count)
        {
            Captured = Math.Clamp(count, 0, Required);
            if (Stage == QuestStage.Collecting && Captured >= Required) Stage = QuestStage.ReadyToReport;
        }

        public void Report()
        {
            if (Stage == QuestStage.ReadyToReport) Stage = QuestStage.PortalOpen;
        }

        public void Reset()
        {
            Stage = QuestStage.NotGiven;
            Captured = 0;
        }

        // The checklist on screen: collect, report, go through the portal (the last is never ticked: it ends the run).
        public int ObjectiveCount => 3;

        public string ObjectiveText(int i) => i switch
        {
            0 => $"서로 다른 스피릿 {Required}종 포획 ({Captured}/{Required})",
            1 => "야영지의 길잡이에게 보고",
            _ => "열린 포털로 들어가기",
        };

        public bool ObjectiveDone(int i) => i switch
        {
            0 => Captured >= Required,
            1 => Stage == QuestStage.PortalOpen,
            _ => false,
        };
    }

    // The portal-opening scene, as a timetable (seconds from its start): the camera swings round to the portal, the portal
    // lights up blue, the camera holds, then it comes back to the player. Pure, so the timetable is tested in Edit mode.
    public static class BeatPortalOpening
    {
        public const float CameraMoveSec = 1.2f;   // going in, and coming back
        public const float GlowRiseSec = 1.8f;
        public const float HoldSec = 1.5f;          // fully lit, camera still there
        public const float TotalSec = CameraMoveSec + GlowRiseSec + HoldSec + CameraMoveSec;

        // How far the camera is toward the portal view: 0 on the player, 1 on the portal.
        public static float CameraWeight(float t)
        {
            if (t <= 0f || t >= TotalSec) return 0f;
            if (t < CameraMoveSec) return Smooth(t / CameraMoveSec);
            float back = TotalSec - CameraMoveSec;
            return t < back ? 1f : Smooth((TotalSec - t) / CameraMoveSec);
        }

        // How lit the portal is: dark until the camera has arrived, then rising, and lit for good.
        public static float Glow(float t) => Smooth((t - CameraMoveSec) / GlowRiseSec);

        private static float Smooth(float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }
    }
}
