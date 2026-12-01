using NUnit.Framework;
using UnityEngine;

namespace BeatCatch.Tests
{
    public class TitleArtTests
    {
        // The title screen fits the image by its size and places the button on the painted plate, so the import
        // must keep the source size (no power-of-two rescaling).
        [Test]
        public void TitleScreen_KeepsItsSourceSize()
        {
            var art = Resources.Load<Texture2D>("UI/TitleScreen");

            Assert.That(art, Is.Not.Null);
            Assert.That((art.width, art.height), Is.EqualTo((1376, 768)));
        }
    }
}
