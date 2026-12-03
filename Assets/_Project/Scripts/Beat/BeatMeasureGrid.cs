using UnityEngine;

namespace BeatCatch.Beat
{
    // The beat grid on the right-hand side of the screen while a fight is on: one measure as two rows of four cells.
    // The top row (green) is the player's input turn (beats 4-7 of the measure), the bottom row (red) the game's call
    // (beats 0-3, which the enemy's attack opens on). The beat the clock is on lights up, brightest on the beat itself.
    public sealed class BeatMeasureGrid
    {
        private static readonly Color PlayerColor = new(0.25f, 0.95f, 0.35f);
        private static readonly Color EnemyColor = new(1f, 0.25f, 0.2f);
        private const int Cells = BeatLogic.CommandLength;   // 4 per row
        private const float Gap = 6f;

        private GUIStyle label, number;

        public void Draw(BeatBattleController c)
        {
            if (!c.BeatGridVisible) return;
            EnsureStyles();
            int lit = BeatLogic.CellAt(c.BeatClockNow, c.Config.Bpm, c.Config.OffsetSec, out float pulse);

            float cell = Mathf.Clamp(Screen.height * 0.065f, 30f, 56f);
            float width = Cells * cell + (Cells - 1) * Gap;
            float rowH = 18f + cell;
            float height = 2f * rowH + 12f;
            float x = Screen.width - width - 24f;
            float y = (Screen.height - height) / 2f;

            // A dark plate behind both rows so the grid reads over any ground.
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(x - 10f, y - 8f, width + 20f, height + 16f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            DrawRow(new Rect(x, y, width, rowH), cell, "내 박자", PlayerColor, lit - BeatLogic.CommandLength, pulse);
            DrawRow(new Rect(x, y + rowH + 12f, width, rowH), cell, "적 박자", EnemyColor, lit, pulse);
        }

        // `litCell` is the lit cell of this row (0-3), or outside 0-3 when the beat is in the other row.
        private void DrawRow(Rect area, float cell, string title, Color color, int litCell, float pulse)
        {
            label.normal.textColor = color;
            GUI.Label(new Rect(area.x, area.y, area.width, 18f), title, label);
            for (int i = 0; i < Cells; i++)
            {
                var r = new Rect(area.x + i * (cell + Gap), area.y + 18f, cell, cell);
                bool on = i == litCell;
                // An unlit cell keeps a faint tint of its row's colour; the lit one glows, with a halo round it.
                if (on)
                {
                    GUI.color = new Color(color.r, color.g, color.b, 0.35f * pulse);
                    GUI.DrawTexture(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), Texture2D.whiteTexture);
                }
                GUI.color = new Color(0.08f, 0.08f, 0.1f, 0.85f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = on ? new Color(color.r, color.g, color.b, Mathf.Lerp(0.25f, 1f, pulse))
                               : new Color(color.r, color.g, color.b, 0.16f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = Color.white;
                number.normal.textColor = on ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                GUI.Label(r, (i + 1).ToString(), number);
            }
        }

        private void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            number = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }
    }
}
