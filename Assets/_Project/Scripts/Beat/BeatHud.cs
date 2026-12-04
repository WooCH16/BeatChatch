using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // IMGUI overlay for the beat battle (design §8, §10). Reads state from the controller only.
    public sealed class BeatHud
    {
        // The arrows of each command, made once (the HUD is drawn several times a frame).
        private static readonly Dictionary<CommandKind, string> CommandArrows = BuildCommandArrows();

        private static Dictionary<CommandKind, string> BuildCommandArrows()
        {
            var map = new Dictionary<CommandKind, string>();
            foreach (var cmd in BeatCommand.All) map[cmd.Kind] = BeatCommand.ToArrows(cmd.Keys);
            return map;
        }

        private BeatBattleController c;
        private GUIStyle big, small, center, leftInfo, smallCenter, titleButton;

        public void Init(BeatBattleController controller)
        {
            c = controller;
            party.CloseRequested = () => { if (party.IsOpen) TogglePartyWindow(); };
            // The window's second tab is the dex, drawn below the tab bar.
            party.DrawDexPage = top => DrawDexPage(top + 8f, Mathf.Min(420f, Screen.height - top - 16f));
        }

        // ---------- ESC and quitting ----------

        private bool quitOpen;
        private bool quitPausedGame;
        private CursorLockMode quitLockBefore;
        private bool quitCursorBefore;
        public bool QuitOpen => quitOpen;

        public void PressEscape()
        {
            switch (BeatLogic.Escape(quitOpen, party.IsOpen, showDex))
            {
                case EscapeAction.CancelQuit: CancelQuit(); break;
                case EscapeAction.CloseWindow: TogglePartyWindow(); break;
                case EscapeAction.CloseDex: CloseDex(); break;
                default: AskQuit(); break;
            }
        }

        // "Quit the game?" The battle waits for the answer (the pause menu and the guide's words hold it already).
        private void AskQuit()
        {
            quitOpen = true;
            quitLockBefore = Cursor.lockState;
            quitCursorBefore = Cursor.visible;
            if (c.Started && !c.Paused && c.CurrentPhase == BeatBattleController.Phase.Play)
            {
                c.TogglePause();
                quitPausedGame = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void CancelQuit()
        {
            quitOpen = false;
            if (quitPausedGame && c.Paused) c.Resume();
            quitPausedGame = false;
            Cursor.lockState = quitLockBefore;
            Cursor.visible = quitCursorBefore;
        }

        private void DrawQuit()
        {
            if (!c.Started)   // over the title art, whose button must not take the click
            {
                GUI.enabled = false;
                DrawTitle();
                GUI.enabled = true;
            }
            GUI.color = new Color(0, 0, 0, 0.7f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float x = Screen.width / 2f - 110, y = Screen.height / 2f - 80;
            GUI.Label(new Rect(0, y, Screen.width, 36), "게임을 종료할까요?", big);
            if (GUI.Button(new Rect(x, y + 52, 220, 36), "게임 종료")) c.QuitGame();
            if (GUI.Button(new Rect(x, y + 98, 220, 36), "계속하기")) CancelQuit();
            GUI.Label(new Rect(0, y + 142, Screen.width, 20), "ESC: 계속하기", smallCenter);
        }

        // The party window (Tab). Like the dex it freezes the game while it is open.
        private readonly BeatPartyWindow party = new();
        private readonly BeatMeasureGrid measureGrid = new();
        private readonly BeatQuestHud questHud = new();
        private bool partyPausedGame;
        public bool PartyWindowOpen => party.IsOpen;

        public void TogglePartyWindow()
        {
            if (party.IsOpen)
            {
                party.Close();
                if (partyPausedGame && c.Paused) c.Resume();
                partyPausedGame = false;
                return;
            }
            // Only while playing: not over the pause menu, the dex or a result screen.
            if (!c.Started || c.Paused || showDex || c.CurrentPhase != BeatBattleController.Phase.Play) return;
            party.Open();
            c.TogglePause();
            partyPausedGame = true;
        }

        public void Draw()
        {
            if (c == null) return;
            EnsureStyles();
            if (!c.Started) { showDex = false; dexPausedGame = false; party.Close(); partyPausedGame = false; } // back to the title closes both
            if (quitOpen) { DrawQuit(); return; }
            if (party.IsOpen) { party.Draw(c); return; }
            if (showDex) { DrawDex(); return; }
            if (!c.Started) { DrawTitle(); return; }
            DrawBattle();
            if (c.Paused && !c.DialogueOpen) DrawPause();   // the guide's words stop the game too, but have no pause menu
            questHud.DrawDialogue(c);
        }

        private void DrawBattle()
        {
            // Player HP: red = current, yellow = lagging trail. Bottom-left, 240x14 at 16px.
            float hpMax = c.Config.PlayerHp;
            DrawBar(new Rect(16, Screen.height - 30, 240, 14), c.PlayerHpLag / hpMax, c.PlayerHpShown / hpMax, true);
            GUI.Label(new Rect(16, Screen.height - 50, 240, 18), $"플레이어 {c.PlayerHp}/{c.Config.PlayerHp}", small);

            // Monster boss bar: only alive, playing, and within hpBarRangeM.
            if (c.MonsterAlive && c.CurrentPhase == BeatBattleController.Phase.Play && c.MonsterDistance <= c.Config.HpBarRangeM)
            {
                float mMax = c.MonsterMaxHp;
                float w = Mathf.Min(480, Screen.width - 40);
                DrawBar(new Rect((Screen.width - w) / 2f, 14, w, 14), c.MonsterHpLag / mMax, c.MonsterHpShown / mMax, true);
                GUI.Label(new Rect((Screen.width - w) / 2f, -2, w, 18), "몬스터", small);
            }

            DrawPartyButton();
            measureGrid.Draw(c);

            // The quest checklist at the top right, and the guide at the camp.
            float questBottom = questHud.DrawTracker(c);
            questHud.DrawGuide(c);

            // Capture chance, top-right under the checklist.
            if (!c.FinishRun && (c.BallActive || c.CurrentPhase == BeatBattleController.Phase.Play))
                GUI.Label(new Rect(Screen.width - 170, questBottom + 6f, 160, 20), $"포획 확률 {c.CapturePercent:0}%", small);

            // Left column, black text: the commands one per line (name | arrows), then the keys typed so far,
            // the current mode, the party and the run progress.
            float y = 68f;
            GUI.Label(new Rect(16, y, 420, 20), "명령  (북 4박 뒤 이어서 4박)", leftInfo);
            foreach (var cmd in BeatCommand.All)
            {
                y += 20f;
                GUI.Label(new Rect(16, y, 96, 20), cmd.Name, leftInfo);
                GUI.Label(new Rect(112, y, 140, 20), CommandArrows[cmd.Kind], leftInfo);
            }
            y += 26f;
            GUI.Label(new Rect(16, y, 460, 20), $"입력: {c.CommandTyped}  {(c.QueuedName.Length > 0 ? "→ " + c.QueuedName : "")}", leftInfo);
            y += 20f;
            GUI.Label(new Rect(16, y, 460, 20), $"현재: {c.ModeName}", leftInfo);
            // Combo / fever state (not a beat cue: it changes only when a command completes or the combo breaks).
            y += 20f;
            GUI.Label(new Rect(16, y, 460, 20), c.Fever ? $"콤보 {c.Combo}  피버! (대미지 2배)"
                : $"콤보 {c.Combo}  (피버까지 {BeatLogic.FeverCombo - c.Combo})", leftInfo);

            // The party: how many are still standing; each unit shows its own HP bar above its head.
            if (c.CompanionCount > 0)
            {
                y += 20f;
                GUI.Label(new Rect(16, y, 360, 20), $"동료 {c.AliveCompanionCount}/{c.CompanionCount}", leftInfo);
            }
            DrawPartyBars();

            // The run's progress (species caught, the guide, the portal) is the quest checklist at the top right.

            if (c.Groggy)
            {
                GUI.Label(new Rect(0, Screen.height / 2f - 70, Screen.width, 36), "그로기 상태! 포획하세요!", big);
                GUI.Label(new Rect(0, Screen.height / 2f - 34, Screen.width, 24), "E: 포획 볼 던지기", center);
            }

            // Toast, centred near the top (left of the quest checklist, which takes the top-right corner).
            if (c.Toast.Length > 0)
                GUI.Label(new Rect(0, 60, Screen.width - 250f, 30), c.Toast, center);

            // First-fight tutorial: the current step on a dark strip below the toast, with the skip key.
            if (c.TutorialActive && c.CurrentPhase == BeatBattleController.Phase.Play)
            {
                float tw = Mathf.Min(720, Screen.width - 40);
                // Below the quest checklist at the top right, so the two never overlap.
                var box = new Rect((Screen.width - tw) / 2f, Mathf.Max(96f, questBottom + 8f), tw, 74);
                GUI.color = new Color(0, 0, 0, 0.6f);
                GUI.DrawTexture(box, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(box.x, box.y + 4, box.width, 48), c.TutorialText, center);
                GUI.Label(new Rect(box.x, box.y + 52, box.width, 18), "Enter: 튜토리얼 건너뛰기", smallCenter);
            }

            if (c.CurrentPhase != BeatBattleController.Phase.Play)
            {
                GUI.color = new Color(0, 0, 0, 0.55f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(0, Screen.height / 2f - 40, Screen.width, 40), c.EndText, big);
                if (c.LastCaptured != null)
                {
                    GUI.Label(new Rect(0, Screen.height / 2f + 2, Screen.width, 24), $"도감 등록: {c.LastCaptured.DisplayName}", center);
                    if (GUI.Button(new Rect(Screen.width / 2f - 100, Screen.height / 2f + 30, 200, 36), "도감 보기")) OpenDex();
                }
                GUI.Label(new Rect(0, Screen.height / 2f + 70, Screen.width, 24), "Tab 키로 시작 화면", center);
            }
        }

        // A small HP bar over each companion (green); a fallen one shows a grey bar and its name.
        private void DrawPartyBars()
        {
            if (c.CurrentPhase != BeatBattleController.Phase.Play) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            foreach (var u in c.Party)
            {
                if (u.Body == null) continue;
                Vector3 s = cam.WorldToScreenPoint(u.Position + Vector3.up * 2.4f);
                if (s.z <= 0) continue;
                var r = new Rect(s.x - 28f, Screen.height - s.y - 4f, 56f, 6f);
                DrawBar(r, 0f, u.Down ? 0f : u.Hp / (float)u.MaxHp, false, new Color(0.35f, 0.85f, 0.4f));
                GUI.Label(new Rect(s.x - 50f, r.y - 18f, 100f, 18f), u.Down ? $"{u.Def.DisplayName} (쓰러짐)" : $"{u.Hp}/{u.MaxHp}", small);
            }
        }

        // 도감: unknown monsters show "???" until captured. Session-only registry (BeatPokedex).
        private bool showDex;
        private bool dexPausedGame;
        private int dexSelected;

        private void OpenDex()
        {
            showDex = true;
            // Freeze the battle while the dex is open; only pause if the game is actually running.
            if (c.Started && !c.Paused && c.CurrentPhase == BeatBattleController.Phase.Play)
            {
                c.TogglePause();
                dexPausedGame = true;
            }
        }

        private void CloseDex()
        {
            showDex = false;
            if (dexPausedGame && c.Paused) c.Resume();
            dexPausedGame = false;
        }

        // Top-left in-game button (the dex is a tab of the window it opens).
        private void DrawPartyButton()
        {
            if (c.CurrentPhase == BeatBattleController.Phase.Play && GUI.Button(new Rect(16, 14, 110, 30), "파티 (Tab)")) TogglePartyWindow();
        }

        private void DrawDex()
        {
            GUI.color = new Color(0, 0, 0, 0.8f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float height = Mathf.Min(420, Screen.height - 32);
            Rect page = DrawDexPage((Screen.height - height) / 2f, height);
            if (GUI.Button(new Rect(page.xMax - 120, page.yMax - 40, 120, 36), "닫기")) CloseDex();
        }

        // The dex itself, from y0 down: the list on the left, the selected entry on the right. Shared by the dex screen and
        // the Tab window. Returns the area it used.
        private Rect DrawDexPage(float y0, float h)
        {
            var defs = c.Defs;
            float w = Mathf.Min(680, Screen.width - 32);
            float x0 = (Screen.width - w) / 2f;
            var area = new Rect(x0, y0, w, h);
            GUI.Label(new Rect(x0, y0, w, 30), $"도감  {CountCaptured(defs)}/{defs.Count}", big);

            // Left: entry list.
            float listW = 200;
            float pitch = BeatLogic.DexRowPitch(defs.Count, h - 44f);   // the rows squeeze to fit when there are many
            for (int i = 0; i < defs.Count; i++)
            {
                bool known = BeatPokedex.IsCaptured(defs[i].Id);
                string label = (known ? "" : "??? ") + (known ? defs[i].DisplayName : "미확인");
                if (GUI.Button(new Rect(x0, y0 + 44 + i * pitch, listW, pitch - 8f), $"{i + 1:00}  {label}")) dexSelected = i;
            }

            // Right: details of the selected entry.
            if (defs.Count == 0) return area;
            dexSelected = Mathf.Clamp(dexSelected, 0, defs.Count - 1);
            var d = defs[dexSelected];
            bool seen = BeatPokedex.IsCaptured(d.Id);
            float px = x0 + listW + 16, pw = w - listW - 16;
            string body = seen
                ? $"이름  {d.DisplayName}\n\n설명\n{d.Description}\n\n서식지  {d.Habitat}\n\n특징\n{d.Traits}\n\n" +
                  $"체력 {d.MaxHp}   크기 x{d.Scale:0.0}\n원형 반경 {d.ReachM:0.0}m   부채꼴 사거리 {d.FanRangeM:0.0}m"
                : "이름  ???\n\n포획하면 설명, 서식지, 특징과 능력치를 볼 수 있습니다.";
            GUI.Label(new Rect(px, y0 + 44, pw, h - 100), body, wrapped);
            return area;
        }

        private static int CountCaptured(IReadOnlyList<BeatMonsterDef> defs)
        {
            int n = 0;
            foreach (var d in defs) if (BeatPokedex.IsCaptured(d.Id)) n++;
            return n;
        }

        private GUIStyle wrapped;

        private void DrawPause()
        {
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float x = Screen.width / 2f - 110, y = Screen.height / 2f - 100;
            GUI.Label(new Rect(x, y, 220, 30), "일시 정지", big);
            if (!c.InSettings)
            {
                if (GUI.Button(new Rect(x, y + 50, 220, 36), "게임 재개")) c.Resume();
                if (GUI.Button(new Rect(x, y + 96, 220, 36), "설정")) c.InSettings = true;
                if (GUI.Button(new Rect(x, y + 142, 220, 36), "시작 화면으로")) c.QuitToTitle();
                if (GUI.Button(new Rect(x, y + 188, 220, 36), "게임 종료")) AskQuit();
            }
            else
            {
                GUI.Label(new Rect(x, y + 50, 220, 20), $"마우스 감도 {c.MouseSens:0.0}", small);
                c.MouseSens = GUI.HorizontalSlider(new Rect(x, y + 74, 220, 20), c.MouseSens, 0.2f, 3f);
                c.MouseSens = Mathf.Round(c.MouseSens * 10f) / 10f;
                if (GUI.Button(new Rect(x, y + 120, 220, 36), "뒤로")) c.InSettings = false;
            }
        }

        // Title art (Resources/UI/TitleScreen.jpg, 1376x768): the logo and an empty button plate are painted in; the
        // start button is drawn on that plate. Its place in the image, as fractions of the image size.
        private static readonly Rect TitlePlate = new(533f / 1376f, 353f / 768f, 310f / 1376f, 87f / 768f);
        private Texture2D titleArt;
        private bool titleArtLoaded;

        private void DrawTitle()
        {
            if (!titleArtLoaded) { titleArt = Resources.Load<Texture2D>("UI/TitleScreen"); titleArtLoaded = true; }
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            Rect button;
            if (titleArt != null)
            {
                // Fill the screen, cropping the overflow evenly (ScaleAndCrop), and map the plate through the same fit.
                float s = Mathf.Max(screen.width / titleArt.width, screen.height / titleArt.height);
                float w = titleArt.width * s, h = titleArt.height * s;
                float ox = (screen.width - w) / 2f, oy = (screen.height - h) / 2f;
                GUI.DrawTexture(new Rect(ox, oy, w, h), titleArt);
                button = new Rect(ox + TitlePlate.x * w, oy + TitlePlate.y * h, TitlePlate.width * w, TitlePlate.height * h);
            }
            else
            {
                GUI.color = new Color(0, 0, 0, 0.7f);
                GUI.DrawTexture(screen, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(0, screen.height / 2f - 150, screen.width, 40), "BeatChatch!", big);
                button = new Rect(screen.width / 2f - 100, screen.height / 2f - 60, 200, 48);
            }

            // The painted plate is the button; only its label is drawn, and it brightens under the pointer.
            bool hover = button.Contains(Event.current.mousePosition);
            titleButton.normal.textColor = hover ? new Color(0.75f, 0.42f, 0.1f) : new Color(0.42f, 0.25f, 0.1f);
            titleButton.fontSize = Mathf.RoundToInt(button.height * 0.42f);
            if (GUI.Button(button, "게임 시작", titleButton)) c.StartFight();

            // Controls on a dark strip along the bottom, so they read over the grass.
            var strip = new Rect(0, screen.height - 104, screen.width, 104);
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(strip, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, strip.y + 4, screen.width, strip.height - 8),
                "북이 4박 울리면, 같은 박자로 방향키 4개를 이어서 입력  ·  ←↑→↓ 근접 공격 · ↑↑→→ 원거리 공격 · →→↓↓ 방어\n" +
                "WASD 이동 (보는 방향 기준)   마우스 시점   Shift 달리기   좌클릭 사격(싸움 시작)   그로기 때 E 포획 볼\n" +
                "ESC 게임 종료   P 일시 정지   Tab 보유 몬스터·도감   Enter/Space 시작", smallCenter);
        }

        private static void DrawBar(Rect r, float lagRatio, float ratio, bool showLag, Color? fill = null)
        {
            ratio = Mathf.Clamp01(ratio);
            lagRatio = Mathf.Clamp01(lagRatio);
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            if (showLag)
            {
                GUI.color = new Color(1f, 0.85f, 0.2f);
                GUI.DrawTexture(new Rect(r.x, r.y, r.width * lagRatio, r.height), Texture2D.whiteTexture);
            }
            GUI.color = fill ?? new Color(0.9f, 0.15f, 0.15f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * ratio, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void EnsureStyles()
        {
            if (big != null) return;
            big = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            small = new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = Color.white } };
            leftInfo = new GUIStyle(small) { fontStyle = FontStyle.Bold, normal = { textColor = Color.black } };
            center = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            smallCenter = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.8f, 0.8f, 0.8f) } };
            // No background of its own: on the title it sits on the button plate painted into the art.
            titleButton = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            wrapped = new GUIStyle(small) { wordWrap = true, fontSize = 14 };
        }
    }
}
