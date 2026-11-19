using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // IMGUI overlay for the beat battle (design §8, §10). Reads state from the controller only.
    public sealed class BeatHud
    {
        private BeatBattleController c;
        private GUIStyle big, small, center, leftInfo;

        public void Init(BeatBattleController controller) { c = controller; }

        public void Draw()
        {
            if (c == null) return;
            EnsureStyles();
            if (!c.Started) { showDex = false; dexPausedGame = false; } // R to the title closes the dex
            if (showDex) { DrawDex(); return; }
            if (!c.Started) { DrawTitle(); return; }
            DrawBattle();
            if (c.Paused) DrawPause();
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

            DrawBeatIndicator();
            DrawDexButton();

            // Capture chance, top-right.
            if (!c.FinishRun && (c.BallActive || c.CurrentPhase == BeatBattleController.Phase.Play))
                GUI.Label(new Rect(Screen.width - 170, 48, 160, 20), $"포획 확률 {c.CapturePercent:0}%", small);

            // Left column, black text: the four commands one per line (name | arrows), then the keys typed so far,
            // the current mode, the party and the run progress.
            float y = 68f;
            GUI.Label(new Rect(16, y, 420, 20), "명령  (마디 첫 박부터 4박)", leftInfo);
            string[,] commands =
            {
                { "전진", "←←↑↑" },
                { "근접 공격", "←↑→↓" },
                { "원거리 공격", "↑↑→→" },
                { "방어", "→→↓↓" },
            };
            for (int i = 0; i < commands.GetLength(0); i++)
            {
                y += 20f;
                GUI.Label(new Rect(16, y, 96, 20), commands[i, 0], leftInfo);
                GUI.Label(new Rect(112, y, 140, 20), commands[i, 1], leftInfo);
            }
            y += 26f;
            GUI.Label(new Rect(16, y, 460, 20), $"입력: {c.CommandTyped}  {(c.QueuedName.Length > 0 ? "→ " + c.QueuedName : "")}", leftInfo);
            y += 20f;
            GUI.Label(new Rect(16, y, 460, 20), $"현재: {c.ModeName}", leftInfo);

            // The party: how many are still standing; each unit shows its own HP bar above its head.
            if (c.CompanionCount > 0)
            {
                y += 20f;
                GUI.Label(new Rect(16, y, 360, 20), $"동료 {c.AliveCompanionCount}/{c.CompanionCount}", leftInfo);
            }
            DrawPartyBars();

            // Run progress: monsters captured so far, then the distance left to the finish line.
            y += 20f;
            GUI.Label(new Rect(16, y, 460, 20), c.FinishRun
                ? $"종료선까지 {c.DistanceToFinish:0} m  (전진 명령으로 걸어가세요)"
                : $"몬스터 포획 {c.MonstersCaptured}/{c.MonstersBeforeFinish}", leftInfo);

            if (c.Groggy)
            {
                GUI.Label(new Rect(0, Screen.height / 2f - 70, Screen.width, 36), "그로기 상태! 포획하세요!", big);
                GUI.Label(new Rect(0, Screen.height / 2f - 34, Screen.width, 24), "좌클릭: 포획 볼 던지기", center);
            }

            // Toast, centred near the top.
            if (c.Toast.Length > 0)
                GUI.Label(new Rect(0, 60, Screen.width, 30), c.Toast, center);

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

        // Beat cue above the player: the measure strip (the closing ring gauge was removed).
        private void DrawBeatIndicator()
        {
            if (c.CurrentPhase != BeatBattleController.Phase.Play || c.PlayerTransform == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 s = cam.WorldToScreenPoint(c.PlayerTransform.position + Vector3.up * 2.1f);
            if (s.z <= 0) return;

            double now = c.GameNow;
            double offset = c.Config.OffsetSec;
            double beatSec = c.Config.BeatSec;

            // Measure strip: 4 input beats (blue) then 4 response beats (orange); the current beat is filled.
            int beatNow = (int)System.Math.Floor((now - offset) / beatSec);
            int pos = BeatLogic.MeasureBeat(beatNow);
            const float cell = 16f, gap = 4f;
            float stripW = BeatLogic.MeasureBeats * (cell + gap) - gap;
            float sx = s.x - stripW / 2f, sy = Screen.height - s.y - 28f;
            for (int i = 0; i < BeatLogic.MeasureBeats; i++)
            {
                bool input = i < BeatLogic.CommandLength;
                Color baseColor = input ? new Color(0.3f, 0.6f, 1f) : new Color(1f, 0.6f, 0.2f);
                GUI.color = new Color(baseColor.r, baseColor.g, baseColor.b, i == pos ? 1f : 0.3f);
                GUI.DrawTexture(new Rect(sx + i * (cell + gap), sy, cell, cell), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
            GUI.Label(new Rect(s.x - 60, sy - 22, 120, 20), pos < BeatLogic.CommandLength ? "입력 차례" : "응답 차례", small);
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

        // Shared by the ESC key and the top-left button.
        public void ToggleDex()
        {
            if (showDex) CloseDex();
            else if (c.Started) OpenDex();
        }

        // Top-left in-game button; available during play and on the result screen.
        private void DrawDexButton()
        {
            if (GUI.Button(new Rect(16, 14, 90, 30), "도감")) OpenDex();
        }

        private void DrawDex()
        {
            GUI.color = new Color(0, 0, 0, 0.8f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            var defs = c.Defs;
            float w = Mathf.Min(680, Screen.width - 32), h = Mathf.Min(420, Screen.height - 32);
            float x0 = (Screen.width - w) / 2f, y0 = (Screen.height - h) / 2f;
            GUI.Label(new Rect(x0, y0, w, 30), $"도감  {CountCaptured(defs)}/{defs.Count}", big);

            // Left: entry list.
            float listW = 200;
            for (int i = 0; i < defs.Count; i++)
            {
                bool known = BeatPokedex.IsCaptured(defs[i].Id);
                string label = (known ? "" : "??? ") + (known ? defs[i].DisplayName : "미확인");
                if (GUI.Button(new Rect(x0, y0 + 44 + i * 44, listW, 36), $"{i + 1:00}  {label}")) dexSelected = i;
            }

            // Right: details of the selected entry.
            if (defs.Count == 0) return;
            dexSelected = Mathf.Clamp(dexSelected, 0, defs.Count - 1);
            var d = defs[dexSelected];
            bool seen = BeatPokedex.IsCaptured(d.Id);
            float px = x0 + listW + 16, pw = w - listW - 16;
            string body = seen
                ? $"이름  {d.DisplayName}\n\n설명\n{d.Description}\n\n서식지  {d.Habitat}\n\n특징\n{d.Traits}\n\n" +
                  $"체력 {d.MaxHp}   크기 x{d.Scale:0.0}   이동 {d.MoveSpeed:0.0}m/s\n원형 반경 {d.ReachM:0.0}m   부채꼴 사거리 {d.FanRangeM:0.0}m"
                : "이름  ???\n\n포획하면 설명, 서식지, 특징과 능력치를 볼 수 있습니다.";
            GUI.Label(new Rect(px, y0 + 44, pw, h - 100), body, wrapped);

            if (GUI.Button(new Rect(x0 + w - 120, y0 + h - 40, 120, 36), "닫기")) CloseDex();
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
                if (GUI.Button(new Rect(x, y + 142, 220, 36), "종료")) c.QuitToTitle();
            }
            else
            {
                GUI.Label(new Rect(x, y + 50, 220, 20), $"마우스 감도 {c.MouseSens:0.0}", small);
                c.MouseSens = GUI.HorizontalSlider(new Rect(x, y + 74, 220, 20), c.MouseSens, 0.2f, 3f);
                c.MouseSens = Mathf.Round(c.MouseSens * 10f) / 10f;
                if (GUI.Button(new Rect(x, y + 120, 220, 36), "뒤로")) c.InSettings = false;
            }
        }

        private void DrawTitle()
        {
            GUI.color = new Color(0, 0, 0, 0.7f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float x = Screen.width / 2f - 260, y = Screen.height / 2f - 150;
            GUI.Label(new Rect(x, y, 520, 40), "박자 근접전", big);
            GUI.Label(new Rect(x, y + 50, 520, 150),
                "한 마디 = 입력 차례 4박 + 응답 차례 4박. 입력은 마디 첫 박에서 시작\n" +
                "박에 맞춰 방향키 명령: ←←↑↑ 전진 · ←↑→↓ 근접 공격 · ↑↑→→ 원거리 공격 · →→↓↓ 방어\n" +
                "그로기 때 좌클릭 포획 볼   ESC 도감   P 일시 정지\n" +
                "Tab 시작 화면   Enter/Space 시작   마우스 좌우/상하 카메라", small);
            if (GUI.Button(new Rect(x, y + 230, 200, 40), "시작")) c.StartFight();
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
            wrapped = new GUIStyle(small) { wordWrap = true, fontSize = 14 };
        }
    }
}
