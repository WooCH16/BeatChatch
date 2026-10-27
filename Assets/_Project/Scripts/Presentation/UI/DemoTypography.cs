using UnityEngine;

namespace BeatCatch.Presentation
{
    // Bundled OFL font: no dependency on fonts installed on the player's PC.
    public static class DemoTypography
    {
        public static Font Load(out bool owned)
        {
            Font bundled = Resources.Load<Font>("Demo/NotoSansCJKkr-Regular");
            owned = bundled == null;
            return bundled != null ? bundled : Font.CreateDynamicFontFromOSFont("Malgun Gothic", 24);
        }
    }
}
