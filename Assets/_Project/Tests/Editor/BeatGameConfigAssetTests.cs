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

        [Test]
        public void Asset_JudgeWindowStaysInsideHalfABeat()
        {
            var cfg = Load();
            Assert.Less(cfg.WindowSec, cfg.BeatSec / 2f);
        }
    }
}
