using System;

namespace BeatCatch.Beat
{
    // First-fight tutorial (docs/superpowers/specs/2026-11-25-first-fight-tutorial-design.md): one hint at a time, each
    // cleared by doing what it asks. The monster holds its attacks until the defend step. No Unity dependency, so it is
    // tested in Edit mode; the controller feeds it events and saves that it was seen.
    public sealed class BeatTutorial
    {
        public enum Step { Move, Approach, Melee, Ranged, Defend, Groggy, Capture, Done }

        public const float MoveToClearM = 1.5f;
        private const int FailsBeforeHint = 3;
        public const string HintText = "북 4번이 끝난 바로 다음 박부터, 한 박에 한 키씩";

        private float moved;
        private int fails;

        public BeatTutorial(bool active) => Current = active ? Step.Move : Step.Done;

        public Step Current { get; private set; }
        public bool Active => Current != Step.Done;
        // Steps before the defend step are for learning to move and type, so the monster waits.
        public bool MonsterMayAttack => Current >= Step.Defend;

        // Raised once when the tutorial ends, by clearing the last step or by skipping.
        public event Action Completed;

        public string Text
        {
            get
            {
                string text = Current switch
                {
                    Step.Move => "WASD로 움직이고, Shift를 누르면 달립니다",
                    Step.Approach => "가까운 몬스터에게 걸어가세요(마우스로 시점 돌리기). 사거리 안에서 좌클릭 사격으로 시작, 처음엔 약한 토끼 추천",
                    Step.Melee => "북이 4번 울리면, 이어서 같은 박자로 ← ↑ → ↓  (동료 토끼가 붙어서 근접 공격)",
                    Step.Ranged => "이번엔 ↑ ↑ → →  (동료 토끼가 곁으로 돌아와 사격)",
                    Step.Defend => "몬스터 가까이에서 바닥 게이지가 차면 → → ↓ ↓ 로 막거나 범위 밖으로 피하세요",
                    Step.Groggy => "계속 공격해서 몬스터 체력을 0으로 만들면 그로기가 됩니다",
                    Step.Capture => "그로기! E키로 포획 볼을 던지세요",
                    _ => "",
                };
                return fails >= FailsBeforeHint && IsCommandStep ? text + "\n" + HintText : text;
            }
        }

        private bool IsCommandStep => Current is Step.Melee or Step.Ranged or Step.Defend;

        public void Moved(float meters)
        {
            if (Current != Step.Move) return;
            moved += meters;
            if (moved >= MoveToClearM - 1e-4f) Advance(Step.Approach);
        }

        public void BattleStarted()
        {
            if (Current == Step.Approach) Advance(Step.Melee);
        }

        public void CommandExecuted(CommandKind kind)
        {
            if (Current == Step.Melee && kind == CommandKind.Melee) Advance(Step.Ranged);
            else if (Current == Step.Ranged && kind == CommandKind.Ranged) Advance(Step.Defend);
        }

        // A rejected key or a missed beat.
        public void CommandFailed()
        {
            if (IsCommandStep) fails++;
        }

        public void MonsterAttackEnded()
        {
            if (Current == Step.Defend) Advance(Step.Groggy);
        }

        public void BecameGroggy()
        {
            if (Active && Current < Step.Capture) Advance(Step.Capture);
        }

        public void BallThrown()
        {
            if (Current == Step.Capture) Advance(Step.Done);
        }

        public void Skip()
        {
            if (Active) Advance(Step.Done);
        }

        private void Advance(Step next)
        {
            Current = next;
            fails = 0;
            if (next == Step.Done) Completed?.Invoke();
        }
    }
}
