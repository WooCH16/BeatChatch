using BeatCatch.Beat;
using NUnit.Framework;
using UnityEditor;

namespace BeatCatch.Tests.Editor
{
    // The shipped config asset: the game runs at 120 BPM, and the judge window must stay inside half a beat,
    // or a press halfway between two beats would still count and off-beat keys could never be rejected.
    public sealed class BeatGameConfigAssetTests
    {
        private const string Path = "Assets/_Project/Data/Definitions/BeatGameConfig.asset";

        private static BeatGameConfig Load()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<BeatGameConfig>(Path);
            Assert.IsNotNull(cfg, Path);
            return cfg;
        }

        [Test]
        public void Asset_RunsAt120Bpm()
        {
            Assert.AreEqual(120f, Load().Bpm);
        }

        // Fighting from range, the monster's HP bar must still show: it appears out to at least the shooting range.
        [Test]
        public void Asset_HpBarShowsAtRangedAttackDistance()
        {
            var cfg = Load();
            Assert.GreaterOrEqual(cfg.HpBarRangeM, cfg.RangedAttackRangeM);
        }

        // What a monster's blow takes depends on the attack: the fan is the light one, the wide circle the heavy one.
        [Test]
        public void Asset_MonsterDamage_DependsOnTheAttack()
        {
            var cfg = Load();
            Assert.AreEqual(10, cfg.DamageOf(BeatMonster.AttackKind.Fan));
            Assert.AreEqual(30, cfg.DamageOf(BeatMonster.AttackKind.Circle));
            Assert.AreEqual(20, cfg.DamageOf(BeatMonster.AttackKind.Charge));
        }

        [Test]
        public void Asset_JudgeWindowStaysInsideHalfABeat()
        {
            var cfg = Load();
            Assert.Less(cfg.WindowSec, cfg.BeatSec / 2f);
        }
    }
}
