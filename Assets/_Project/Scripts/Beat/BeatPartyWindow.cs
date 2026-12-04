using System.Collections.Generic;
using UnityEngine;

namespace BeatCatch.Beat
{
    // The party window (Tab): the five party slots on the left, every monster the player owns in the middle and the
    // selected one on the right. It is stacked from layers cut out of the art (Resources/UI/PartyWindow: panels, cards,
    // cells, badge, preview frame, icons), drawn at the art's own 1376x768 coordinates and scaled to fit the screen.
    // Monsters are moved with the mouse: drag a stored one onto a party card to register it, a card onto another card to
    // swap, a card onto the storage panel to take it out. While a fight is open the window only shows.
    public sealed class BeatPartyWindow
    {
        // ---- layout, in the 1376x768 of the art (the numbers come from the cut: Tools/ui cut_ui.py output)
        private static readonly Vector2 Design = new(1376f, 768f);
        private static readonly Rect PanelParty = new(43, 116, 346, 619);
        private static readonly Rect PanelStorage = new(391, 116, 586, 619);
        private static readonly Rect PanelDetail = new(979, 116, 371, 619);
        private static readonly Rect StarRect = new(1228, 620, 56, 56);
        private static readonly Rect PreviewRect = new(1002, 184, 326, 138);
        private static readonly float[] CellX = { 413, 505, 598, 689, 782, 874 };
        private static readonly float[] CellY = { 187, 281, 374, 468, 561 };
        private const int CellColumns = 6;
        private const float CardPitch = 106f;

        // a card's cut starts one pixel above and left of the card itself
        private static Rect CardArt(int slot) => new(65, 183 + slot * CardPitch, 303, 100);
        private static Rect Card(int slot) => new(66, 184 + slot * CardPitch, 300, 97);
        private static Rect Cell(int i) => new(CellX[i % CellColumns], CellY[i / CellColumns], 82, 84);

        private static readonly Color Cream = new(0.93f, 0.88f, 0.78f);
        private static readonly Color Gold = new(0.98f, 0.80f, 0.40f);
        private static readonly Color Slate = new(0.66f, 0.73f, 0.75f);
        private static readonly Color HpGreen = new(0.35f, 0.85f, 0.40f);

        private readonly Dictionary<string, Texture2D> textures = new();
        private GUIStyle label;
        private BeatBattleController c;
        private float scale = 1f;
        private Vector2 origin;

        private OwnedMonster selected;
        private OwnedMonster dragged;
        private int dragFromSlot = -1;
        private Vector2 dragStart;
        private bool dragging;

        public bool IsOpen { get; private set; }

        // The close button was clicked; whoever opened the window (it paused the game) closes it.
        public System.Action CloseRequested;

        // The second tab: whoever knows the dex draws it from the given screen y down.
        public System.Action<float> DrawDexPage;
        private bool showingDex;

        // The window's top bar, in the art's coordinates.
        private const float BarH = 54f;
        private static readonly Rect PartyTab = new(518, 6, 170, 40);
        private static readonly Rect DexTab = new(698, 6, 170, 40);
        private static readonly Rect CloseButton = new(1308, 4, 56, 46);

        // Tab always opens on the monsters.
        public void Open()
        {
            IsOpen = true;
            showingDex = false;
            ResetDrag();
        }

        public void Close()
        {
            IsOpen = false;
            ResetDrag();
        }

        private void ResetDrag()
        {
            dragged = null;
            dragFromSlot = -1;
            dragging = false;
        }

        // ------------------------------------------------------------------ drawing

        public void Draw(BeatBattleController controller)
        {
            c = controller;
            EnsureStyle();
            var box = c.Box;
            if (box.StoredIndex(selected) < 0) selected = box.PartyAt(0) ?? (box.Stored.Count > 0 ? box.Stored[0] : null);

            GUI.color = new Color(0, 0, 0, 0.62f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            scale = Mathf.Min(Screen.width / Design.x, Screen.height / Design.y);
            origin = new Vector2((Screen.width - Design.x * scale) / 2f, (Screen.height - Design.y * scale) / 2f);

            DrawTabBar();
            HandleBar();
            if (showingDex)
            {
                // The dex is plain text and buttons, so the field behind it is darkened further.
                float top = origin.y + BarH * scale;
                GUI.color = new Color(0, 0, 0, 0.55f);
                GUI.DrawTexture(new Rect(0, top, Screen.width, Screen.height - top), Texture2D.whiteTexture);
                GUI.color = Color.white;
                DrawDexPage?.Invoke(top);
                return;
            }
            Layer("panel_party", PanelParty);
            Layer("panel_storage", PanelStorage);
            Layer("panel_detail", PanelDetail);
            Layer("deco_star", StarRect);

            Text(new Rect(150, 138, 132, 30), "현재 파티", 22, Cream, TextAnchor.MiddleCenter, true);
            Text(new Rect(318, 140, 50, 26), $"{box.PartyCount} / {BeatMonsterBox.PartySize}", 15, Gold, TextAnchor.MiddleCenter, true);
            Text(new Rect(560, 138, 262, 30), "몬스터 보관함", 22, Cream, TextAnchor.MiddleCenter, true);
            Text(new Rect(880, 140, 76, 26), $"{box.Stored.Count} / {BeatMonsterBox.StorageSize}", 15, Gold, TextAnchor.MiddleCenter, true);
            Text(new Rect(1066, 138, 196, 30), "몬스터 정보", 22, Cream, TextAnchor.MiddleCenter, true);

            for (int slot = 0; slot < BeatMonsterBox.PartySize; slot++) DrawCard(slot, box.PartyAt(slot));
            for (int i = 0; i < BeatMonsterBox.StorageSize; i++)
                DrawCell(i, i < box.Stored.Count ? box.Stored[i] : null);
            DrawDetail(selected);
            if (selected != null)
            {
                int slot = box.SlotOf(selected), stored = box.StoredIndex(selected);
                if (slot >= 0) Outline(Card(slot), Gold, 2f);
                if (stored >= 0) Outline(Cell(stored), Gold, 2f);   // in the party and in the storage: both show it
            }

            if (box.Locked) DrawLockedBanner();
            DrawDropHints();
            HandleMouse();
            DrawGhost();
        }

        // A plain translucent strip with the two pages (the monsters, the dex) and the close button.
        private void DrawTabBar()
        {
            Fill(new Rect(0, 0, Design.x, BarH), new Color(0.05f, 0.09f, 0.11f, 0.82f), fullWidth: true);
            Fill(new Rect(0, BarH - 1f, Design.x, 1.5f), new Color(0.55f, 0.43f, 0.22f, 0.7f), fullWidth: true);
            DrawTab(PartyTab, "보유 몬스터", !showingDex);
            DrawTab(DexTab, "도감", showingDex);
            Fill(CloseButton, new Color(0.08f, 0.12f, 0.14f, 0.9f));
            Outline(CloseButton, new Color(0.6f, 0.62f, 0.62f, 0.8f), 1.5f);
            Text(CloseButton, "취소\nESC", 12, Cream, TextAnchor.MiddleCenter, true);
        }

        private void DrawTab(Rect tab, string name, bool current)
        {
            Text(tab, name, 24, current ? Gold : Slate, TextAnchor.MiddleCenter, true);
            if (current) Fill(new Rect(tab.x + 15f, 48, tab.width - 30f, 3), Gold);
        }

        private void HandleBar()
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0) return;
            Vector2 p = MouseDesign();
            if (CloseButton.Contains(p)) { e.Use(); CloseRequested?.Invoke(); return; }
            if (!PartyTab.Contains(p) && !DexTab.Contains(p)) return;
            showingDex = DexTab.Contains(p);
            ResetDrag();
            e.Use();
        }

        private void DrawCard(int slot, OwnedMonster m)
        {
            Rect art = CardArt(slot);
            float top = art.y + 1f;
            Layer(m == null ? "slot_party_empty" : "slot_party", art);
            Text(new Rect(67, top + 2, 24, 22), (slot + 1).ToString(), 15, Cream, TextAnchor.MiddleCenter, true);
            if (m == null)
            {
                Text(new Rect(76, top + 10, 72, 77), "+", 40, new Color(0.55f, 0.65f, 0.67f, 0.8f), TextAnchor.MiddleCenter, true);
                Text(new Rect(159, top + 24, 190, 24), "비어 있음", 17, Slate, TextAnchor.MiddleLeft, true);
                Text(new Rect(159, top + 50, 195, 22), "보관함에서 끌어다 놓으세요", 14, Slate, TextAnchor.MiddleLeft);
                return;
            }
            var def = DefOf(m);
            Portrait(m, new Rect(77, top + 11, 70, 75), 1f);
            Text(new Rect(159, top + 12, 190, 28), NameOf(m), 21, Cream, TextAnchor.MiddleLeft, true);
            Text(new Rect(159, top + 42, 28, 20), "HP", 14, Gold, TextAnchor.MiddleLeft, true);
            HpBar(new Rect(186, top + 47, 120, 8), m);
            Text(new Rect(306, top + 42, 54, 20), $"{m.Hp} / {m.MaxHp}", 13, Cream, TextAnchor.MiddleRight);
            string sub = m.Down ? "쓰러짐" : def == null ? "" : $"근접 {def.CompanionDamage} · 원거리 {def.CompanionRangedDamage}";
            Text(new Rect(159, top + 66, 195, 22), sub, 14, m.Down ? new Color(1f, 0.55f, 0.5f) : Slate, TextAnchor.MiddleLeft);
        }

        private void DrawCell(int i, OwnedMonster m)
        {
            Rect cell = Cell(i);
            Layer(m == null ? "cell_empty" : "cell_filled", new Rect(cell.x - 1, cell.y - 1, 84, 86));
            if (m == null) return;
            Portrait(m, new Rect(cell.x + 12, cell.y + 4, 58, 50), m.Down ? 0.45f : 1f);
            Text(new Rect(cell.x + 5, cell.y + 53, 74, 17), NameOf(m), 13, Cream, TextAnchor.MiddleLeft, true);
            HpBar(new Rect(cell.x + 5, cell.y + 72, 72, 5), m);
            int slot = c.Box.SlotOf(m);
            if (slot >= 0)
            {
                Layer("badge_party", new Rect(cell.x + 1, cell.y + 2, 18, 18));
                Text(new Rect(cell.x + 1, cell.y + 2, 18, 18), (slot + 1).ToString(), 13, new Color(0.25f, 0.15f, 0.02f), TextAnchor.MiddleCenter, true);
            }
        }

        private void DrawDetail(OwnedMonster m)
        {
            Layer("preview_frame", PreviewRect);
            if (m == null)
            {
                Text(new Rect(1004, 330, 322, 36), "몬스터를 선택하세요", 20, Slate, TextAnchor.MiddleLeft, true);
                return;
            }
            var def = DefOf(m);
            Portrait(m, new Rect(1102, 190, 126, 126), 1f);
            Text(new Rect(1004, 330, 322, 38), NameOf(m), 28, Cream, TextAnchor.MiddleLeft, true);
            int slot = c.Box.SlotOf(m);
            string where = slot >= 0 ? $"파티 {slot + 1}번 칸" : "보관 중";
            Text(new Rect(1004, 368, 322, 22), where + (m.Down ? " · 쓰러짐" : ""), 14, Slate, TextAnchor.MiddleLeft);
            Text(new Rect(1004, 396, 30, 22), "HP", 14, Gold, TextAnchor.MiddleLeft, true);
            HpBar(new Rect(1031, 403, 212, 9), m);
            Text(new Rect(1250, 396, 76, 22), $"{m.Hp} / {m.MaxHp}", 14, Cream, TextAnchor.MiddleRight, true);
            if (def == null) return;
            Text(new Rect(1004, 424, 50, 24), "공격력", 14, Slate, TextAnchor.MiddleLeft);
            Layer("icon_sword", new Rect(1053, 424, 27, 27));
            Text(new Rect(1090, 424, 56, 24), def.CompanionDamage.ToString(), 17, Cream, TextAnchor.MiddleRight, true);
            Text(new Rect(1172, 424, 62, 24), "사정거리", 14, Slate, TextAnchor.MiddleLeft);
            Layer("icon_target", new Rect(1237, 424, 27, 27));
            Text(new Rect(1250, 424, 76, 24), $"{def.CompanionRangedReachM:0.#} m", 17, Cream, TextAnchor.MiddleRight, true);
        }

        private void DrawLockedBanner()
        {
            var pill = new Rect(458, 64, 460, 40);
            Fill(pill, new Color(0.08f, 0.13f, 0.12f, 0.92f));
            Outline(pill, new Color(0.48f, 0.33f, 0.2f), 2f);
            Text(pill, "전투 중  파티와 보관함은 볼 수만 있습니다", 17, new Color(0.85f, 0.78f, 0.64f), TextAnchor.MiddleCenter, true);
        }

        // ------------------------------------------------------------------ the mouse

        private Vector2 MouseDesign()
        {
            Vector2 p = Event.current.mousePosition;
            return new Vector2((p.x - origin.x) / scale, (p.y - origin.y) / scale);
        }

        private int CardAt(Vector2 p)
        {
            for (int s = 0; s < BeatMonsterBox.PartySize; s++) if (Card(s).Contains(p)) return s;
            return -1;
        }

        private int CellAt(Vector2 p)
        {
            for (int i = 0; i < BeatMonsterBox.StorageSize; i++) if (Cell(i).Contains(p)) return i;
            return -1;
        }

        private void HandleMouse()
        {
            var e = Event.current;
            var box = c.Box;
            Vector2 p = MouseDesign();
            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0:
                    int slot = CardAt(p), cellIndex = CellAt(p);
                    OwnedMonster hit = slot >= 0 ? box.PartyAt(slot) : cellIndex >= 0 && cellIndex < box.Stored.Count ? box.Stored[cellIndex] : null;
                    if (hit == null) return;
                    selected = hit;
                    dragged = hit;
                    dragFromSlot = slot;
                    dragStart = e.mousePosition;
                    dragging = false;
                    e.Use();
                    break;
                case EventType.MouseDrag when dragged != null:
                    if ((e.mousePosition - dragStart).magnitude > 6f) dragging = !box.Locked;
                    e.Use();
                    break;
                case EventType.MouseUp when e.button == 0 && dragged != null:
                    if (dragging) Drop(p);
                    ResetDrag();
                    e.Use();
                    break;
            }
        }

        // Dropped on a card: register it there (a card dragged onto a card swaps them). A card dropped on the storage
        // panel is taken out of the party. Anywhere else nothing happens.
        private void Drop(Vector2 p)
        {
            int target = CardAt(p);
            if (target >= 0) c.Box.TryPlace(dragged, target);
            else if (dragFromSlot >= 0 && PanelStorage.Contains(p)) c.Box.TryUnregister(dragFromSlot);
        }

        private void DrawDropHints()
        {
            if (!dragging) return;
            Vector2 p = MouseDesign();
            int target = CardAt(p);
            if (target >= 0) Outline(Card(target), Gold, 3f);
            else if (dragFromSlot >= 0 && PanelStorage.Contains(p)) Outline(new Rect(PanelStorage.x + 8, PanelStorage.y + 64, PanelStorage.width - 16, PanelStorage.height - 72), Gold, 3f);
            Rect source = dragFromSlot >= 0 ? Card(dragFromSlot) : Cell(c.Box.StoredIndex(dragged));
            Outline(source, new Color(1f, 1f, 1f, 0.35f), 2f);
        }

        private void DrawGhost()
        {
            if (dragged == null) return;
            if (!dragging) return;
            Vector2 p = MouseDesign();
            Portrait(dragged, new Rect(p.x - 34, p.y - 34, 68, 68), 0.9f);
        }

        // ------------------------------------------------------------------ pieces

        private BeatMonsterDef DefOf(OwnedMonster m)
        {
            foreach (var d in c.Defs) if (d.Id == m.SpeciesId) return d;
            return null;
        }

        private string NameOf(OwnedMonster m) => DefOf(m)?.DisplayName ?? m.SpeciesId;

        private Texture2D Tex(string path)
        {
            if (!textures.TryGetValue(path, out var tex)) textures[path] = tex = Resources.Load<Texture2D>(path);
            return tex;
        }

        private Rect S(Rect r) => new(origin.x + r.x * scale, origin.y + r.y * scale, r.width * scale, r.height * scale);

        private void Layer(string name, Rect r)
        {
            var tex = Tex("UI/PartyWindow/" + name);
            if (tex != null) GUI.DrawTexture(S(r), tex, ScaleMode.StretchToFill, true);
        }

        private void Portrait(OwnedMonster m, Rect r, float alpha)
        {
            var tex = Tex("UI/Monsters/" + m.SpeciesId);
            if (tex == null) return;
            float side = Mathf.Min(r.width, r.height);
            var fit = new Rect(r.x + (r.width - side) / 2f, r.y + (r.height - side) / 2f, side, side);
            GUI.color = new Color(1, 1, 1, alpha);
            GUI.DrawTexture(S(fit), tex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
        }

        private void HpBar(Rect r, OwnedMonster m)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.55f));
            float ratio = m.MaxHp > 0 ? Mathf.Clamp01(m.Hp / (float)m.MaxHp) : 0f;
            Fill(new Rect(r.x, r.y, r.width * ratio, r.height), m.Down ? new Color(0.55f, 0.3f, 0.3f) : HpGreen);
        }

        private void Fill(Rect r, Color color, bool fullWidth = false)
        {
            Rect s = S(r);
            if (fullWidth) { s.x = 0; s.width = Screen.width; }
            GUI.color = color;
            GUI.DrawTexture(s, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void Outline(Rect r, Color color, float thickness)
        {
            Fill(new Rect(r.x, r.y, r.width, thickness), color);
            Fill(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
            Fill(new Rect(r.x, r.y, thickness, r.height), color);
            Fill(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
        }

        private void Text(Rect r, string text, int size, Color color, TextAnchor anchor, bool bold = false)
        {
            label.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * scale));
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = anchor;
            label.normal.textColor = new Color(0f, 0f, 0f, 0.55f);
            Rect s = S(r);
            GUI.Label(new Rect(s.x + 1f * scale, s.y + 1f * scale, s.width, s.height), text, label);   // a soft shadow
            label.normal.textColor = color;
            GUI.Label(s, text, label);
        }

        private void EnsureStyle()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow, richText = false };
        }
    }
}
