using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // The base camp quest: the guide who waits at the camp, what they say (the game stops while they talk), and the
    // portal that wakes up when the player reports back (see docs/superpowers/specs/2026-12-03-base-quest-design.md).
    public sealed partial class BeatBattleController
    {
        public const string GuideName = "길잡이 리아";
        private const float GuideReachM = 3f;            // closer than this the player can talk to the guide
        private const float GuideSeeM = 12f;             // the guide turns to face a player this close
        private const float GuideTurnDegPerSec = 180f;
        private const float GuideSpotAheadM = 4f;        // the guide waits this far ahead of the start, and to the side
        private const float GuideSpotSideM = 2.5f;
        private const float OpeningCameraDistM = 12f;    // the portal-opening camera stands this far in front of the portal
        private const float PortalLightMax = 8f;

        private BeatQuest quest;
        public BeatQuest Quest => quest;

        // The long story is told on the first run of a session; after a defeat the guide only greets.
        private static bool storyTold;

        // With "Enter Play Mode" set to skip the domain reload, a static would carry over from the last Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStory() => storyTold = false;

        // ---------- the guide ----------

        private Transform guideT;
        public Vector3 GuidePosition => guideT != null ? guideT.position : playerStart;
        public bool NearGuide => BeatLogic.HasReached(playerT.position, GuidePosition, GuideReachM);
        public float DistanceToGuide => Mathf.Max(0f, BeatMonster.DistFlat(playerT.position, GuidePosition) - GuideReachM);
        public string GuideArrow => BeatCourse.Arrow(playerT.position, GuidePosition, followCam.Forward);
        // The prompt "F: report" shows while the player stands by the guide with the quest done.
        public bool CanTalkToGuide => quest.CanReport && !DialogueOpen && !opening && Started
            && CurrentPhase == Phase.Play && NearGuide;

        private void SpawnGuide()
        {
            var prefab = Resources.Load<GameObject>("Npc/Guide");
            if (prefab == null) { Debug.LogWarning("Beat: Resources/Npc/Guide is missing, so there is no guide at the camp.", this); return; }
            var go = Instantiate(prefab, transform);
            go.name = "Guide";
            guideT = go.transform;
        }

        // At the camp, a few metres ahead of the start (where the camera first looks) and to the side, facing the start.
        private void PlaceGuide(Vector3 firstMonster)
        {
            if (guideT == null) return;
            Vector3 ahead = BeatMonster.Flat(firstMonster - playerStart);
            ahead = ahead.sqrMagnitude > 0.0001f ? ahead.normalized : Vector3.forward;
            Vector3 spot = Clear(playerStart + ahead * GuideSpotAheadM + RightOf(ahead) * GuideSpotSideM, 0.4f);
            spot.y = BeatTerrain.Height(new Vector3(spot.x, playerStart.y, spot.z), groundColliders, playerStart.y);
            guideT.SetPositionAndRotation(spot, Facing(spot, playerStart));
        }

        // The guide turns to whoever is close; a player who has finished the quest can report with F.
        private void TickGuide(float dt)
        {
            if (guideT == null) return;
            Vector3 toPlayer = BeatMonster.Flat(playerT.position - guideT.position);
            if (toPlayer.sqrMagnitude > 0.01f && toPlayer.sqrMagnitude < GuideSeeM * GuideSeeM)
                guideT.rotation = Quaternion.RotateTowards(guideT.rotation, Quaternion.LookRotation(toPlayer), GuideTurnDegPerSec * dt);
            if (CanTalkToGuide && input.Interact) OpenReportDialogue();
        }

        // ---------- what the guide says ----------

        private string[] dialoguePages = Array.Empty<string>();
        private int dialoguePage;
        private string dialogueAction = "";
        private Action dialogueDone;
        public bool DialogueOpen { get; private set; }
        public string DialogueText => DialogueOpen ? dialoguePages[dialoguePage] : "";
        public int DialoguePageNumber => dialoguePage + 1;
        public int DialoguePageCount => dialoguePages.Length;
        public bool DialogueOnLastPage => dialoguePage >= dialoguePages.Length - 1;
        public string DialogueConfirmLabel => DialogueOnLastPage ? dialogueAction : "다음";

        // The game stops while the guide talks (the clock and the music wait; the cursor is free for the buttons).
        private void OpenDialogue(string[] pages, string action, Action done)
        {
            dialoguePages = pages;
            dialoguePage = 0;
            dialogueAction = action;
            dialogueDone = done;
            DialogueOpen = true;
            if (Paused) return;
            Paused = true;
            clock.Pause();
            metronome.Stop();
            SetCursor(true);
        }

        public void AdvanceDialogue()
        {
            if (!DialogueOpen) return;
            if (!DialogueOnLastPage) { dialoguePage++; return; }
            FinishDialogue();
        }

        // Straight to the end of what is being said (the "skip" button): what the last page asks for happens all the same.
        public void SkipDialogue()
        {
            if (DialogueOpen) FinishDialogue();
        }

        private void FinishDialogue()
        {
            var done = dialogueDone;
            dialogueDone = null;
            DialogueOpen = false;
            Resume();
            done?.Invoke();
        }

        private void OpenIntroDialogue()
        {
            int n = monstersBeforeFinish;
            string[] pages = storyTold
                ? new[] { $"다시 왔구나, 모험가! 잊지 않았지? 서로 다른 스피릿 {n}종을 모아 오면 내가 포털을 열어 줄게." }
                : new[]
                {
                    "눈을 떴구나, 모험가. 여기는 스피릿들이 사는 섬이야.\n오래전 이 섬을 지키던 고대 포털이 힘을 잃고 깊이 잠들어 버렸단다.",
                    $"포털은 서로 다른 스피릿 {n}종의 기운을 받아야 다시 열려.\n섬 곳곳에 흩어져 있는 스피릿들을 찾아가 보렴.",
                    $"북소리에 박자를 맞춰 싸워서 쓰러뜨리고, 그로기가 되면 포획 볼을 던져 붙잡는 거야.\n서로 다른 스피릿 {n}종을 모아 나에게 돌아오면, 내가 포털을 열어 줄게!",
                };
            storyTold = true;
            OpenDialogue(pages, "맡겨 둬! (퀘스트 수락)", () =>
            {
                quest.Accept();
                ShowToast($"퀘스트: 서로 다른 스피릿 {n}종 모으기", clock.Now);
            });
        }

        private void OpenReportDialogue()
        {
            int n = monstersBeforeFinish;
            OpenDialogue(new[]
            {
                $"정말 서로 다른 스피릿 {n}종을 모두 모았구나! 대단해, 모험가!",
                "좋아, 잘 보렴. 이제 잠들었던 포털을 깨울게...!",
            }, "포털 열기", BeginPortalOpening);
        }

        // ---------- the portal ----------

        // The ring's glow (the map's "prop_ruins_glow") is dark until the portal opens. It gets a material of its own: the
        // campfire shares the original. A test field has no island, so there the portal is only a place.
        private Material portalMat;
        private Light portalLight;
        private Color portalBase, portalEmit;
        private Vector3 portalCenter;
        private static readonly Color PortalDimBase = new(0.22f, 0.24f, 0.27f);

        private Vector3 PortalCenter => portalMat != null ? portalCenter : portal + Vector3.up * 2f;

        private void InitPortalGlow()
        {
            var island = GameObject.Find("Island");
            Transform glow = island != null ? island.transform.Find("prop_ruins_glow") : null;
            if (glow == null || !glow.TryGetComponent<Renderer>(out var r)) return;
            portalMat = r.material;
            portalBase = portalMat.GetColor("baseColorFactor");
            portalEmit = portalMat.GetColor("emissiveFactor");
            portalCenter = r.bounds.center;
            // A blue light in front of the ring, so the stones and the ground round it take the colour too.
            Vector3 front = BeatMonster.Flat(playerStart - portalCenter);
            front = front.sqrMagnitude > 0.01f ? front.normalized : Vector3.forward;
            var lightGo = new GameObject("PortalLight");
            lightGo.transform.SetParent(transform);
            lightGo.transform.position = portalCenter + front * 2.5f;
            portalLight = lightGo.AddComponent<Light>();
            portalLight.type = LightType.Point;
            portalLight.color = new Color(0.3f, 0.7f, 1f);
            portalLight.range = 16f;
            portalLight.shadows = LightShadows.None;
            SetPortalGlow(0f);
        }

        private void SetPortalGlow(float glow)
        {
            if (portalMat == null) return;
            portalMat.SetColor("baseColorFactor", Color.Lerp(PortalDimBase, portalBase, glow));
            portalMat.SetColor("emissiveFactor", Color.Lerp(Color.black, portalEmit, glow));
            portalLight.intensity = glow * PortalLightMax;
            portalLight.enabled = glow > 0.001f;
        }

        // The report is made: the camera swings to the portal, the portal lights up blue, the camera comes back. The player
        // cannot move meanwhile.
        private bool opening;
        private float openingT;
        public bool PortalOpening => opening;

        private void BeginPortalOpening()
        {
            quest.Report();
            opening = true;
            openingT = 0f;
            runner.ClearMode();
            playerBody.SetMoving(false);
            ShowToast("포털이 깨어난다...", clock.Now);
        }

        private void TickOpening(float dt)
        {
            openingT += dt;
            SetPortalGlow(BeatPortalOpening.Glow(openingT));
            if (openingT < BeatPortalOpening.TotalSec) return;
            opening = false;
            SetPortalGlow(1f);
            ShowToast("포털이 열렸다! 안으로 들어가세요", clock.Now);
        }

        // On top of the follow camera: the same pose, moved toward the view of the portal by the scene's weight.
        private void ApplyOpeningCamera()
        {
            float w = BeatPortalOpening.CameraWeight(openingT);
            if (w <= 0f) return;
            Vector3 center = PortalCenter;
            Vector3 front = BeatMonster.Flat(playerStart - center);
            front = front.sqrMagnitude > 0.01f ? front.normalized : Vector3.forward;
            Vector3 pos = center + front * OpeningCameraDistM + Vector3.up * 0.5f;
            Quaternion rot = Quaternion.LookRotation(center - pos);
            var cam = battleCamera.transform;
            cam.SetPositionAndRotation(Vector3.Lerp(cam.position, pos, w), Quaternion.Slerp(cam.rotation, rot, w));
        }

        // A new run: the quest starts over, the portal sleeps and the guide waits at the camp.
        private void ResetQuest(Vector3 firstMonster)
        {
            quest.Reset();
            opening = false;
            openingT = 0f;
            DialogueOpen = false;
            dialogueDone = null;
            SetPortalGlow(0f);
            PlaceGuide(firstMonster);
        }
    }
}
