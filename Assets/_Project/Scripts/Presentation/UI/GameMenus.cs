using System;
using BeatCatch.Flow;
using BeatCatch.Input;
using BeatCatch.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeatCatch.Presentation
{
    public enum GameMenu { None, Monsters, Settings, Help }

    // Static screens are built once; collection cards are filled from individual saved instances.
    public sealed class GameMenus : MonoBehaviour
    {
        [SerializeField] private FieldBattleFlow flow;
        [SerializeField] private FieldBattleHud hud;
        [SerializeField] private GameInputReader input;
        [SerializeField] private GameProgress progress;
        [SerializeField] private InputRebindingController rebinding;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Sprite collectionIcon, settingsIcon, rhythmIcon, captureIcon;
        public GameMenu CurrentMenu { get; private set; }
        public bool StartVisible => startPanel.activeSelf;
        public string CollectionText => cardTitles[0].text + "\n" + cardDetails[0].text + "\n" + cardTitles[1].text + "\n" + cardDetails[1].text;
        public string SettingsStatus => bindingStatus.text;
        private Font font;
        private bool ownsFont;
        private Texture2D fallbackTexture;
        private Sprite fallbackPortrait;
        private GameObject startPanel, monsterPanel, settingsPanel, helpPanel;
        private Text emptyText, pageText, volumeText, offsetText, bindingStatus, helpText, saveStatus;
        private Button startButton, monsterTop, settingsTop, monsterBack, settingsBack, helpBack, retry;
        private Button beatButton, middleButton, captureButton, previous, next;
        private Slider volume, offset;
        private readonly GameObject[] cards = new GameObject[2];
        private readonly Image[] cardImages = new Image[2];
        private readonly Text[] cardTitles = new Text[2], cardDetails = new Text[2];
        private Button[] bindingButtons;
        private int page;
        private bool resumeOnClose;

        private void Awake()
        {
            font = DemoTypography.Load(out ownsFont);
            CreateFallbackPortrait();
            Build();
        }
        private void OnEnable()
        {
            flow.Changed += Refresh;
            progress.Changed += RefreshData;
            input.CancelRequested += Cancel;
            rebinding.StatusChanged += OnBindingStatus;
            rebinding.BindingsChanged += RefreshBindings;
            Refresh();
        }
        private void OnDisable()
        {
            if (flow != null) { flow.Changed -= Refresh; flow.ModalOpen = false; }
            if (progress != null) progress.Changed -= RefreshData;
            if (input != null) input.CancelRequested -= Cancel;
            if (rebinding != null) { rebinding.StatusChanged -= OnBindingStatus; rebinding.BindingsChanged -= RefreshBindings; rebinding.Cancel(); }
        }
        private void OnDestroy()
        {
            if (ownsFont && font != null) Destroy(font);
            if (fallbackPortrait != null) Destroy(fallbackPortrait);
            if (fallbackTexture != null) Destroy(fallbackTexture);
        }
        private void CreateFallbackPortrait()
        {
            fallbackTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float px = (x - 31.5f) / 30, py = (y - 31.5f) / 30;
                float radius = px * px + py * py;
                float shade = Mathf.Clamp01(.7f + .25f * py - .15f * px);
                pixels[y * 64 + x] = new Color(shade, shade, shade, radius <= 1 ? 1 : 0);
            }
            fallbackTexture.SetPixels(pixels); fallbackTexture.Apply();
            fallbackPortrait = Sprite.Create(fallbackTexture, new Rect(0, 0, 64, 64), new Vector2(.5f, .5f));
        }
        private RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = size; rect.anchoredPosition = position;
            return rect;
        }
        private Text Label(string name, Transform parent, string text, Vector2 size, Vector2 position, int sizeText = 24)
        {
            var label = Rect(name, parent, size, position).gameObject.AddComponent<Text>();
            label.font = font; label.text = text; label.fontSize = sizeText; label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
            return label;
        }
        private Button Button(string name, Transform parent, string title, Vector2 position, Action clicked, float width = 320)
        {
            var rect = Rect(name, parent, new Vector2(width, 54), position);
            var image = rect.gameObject.AddComponent<Image>(); image.color = new Color(.12f, .32f, .48f, 1);
            var button = rect.gameObject.AddComponent<Button>();
            var colors = button.colors; colors.highlightedColor = new Color(.65f, .9f, 1); colors.selectedColor = new Color(.55f, .85f, 1); colors.pressedColor = new Color(.4f, .7f, .9f); button.colors = colors;
            button.onClick.AddListener(() => clicked());
            Label("Label", rect, title, new Vector2(width - 12, 50), Vector2.zero, 22);
            return button;
        }
        private GameObject Panel(string name, string title)
        {
            var rect = Rect(name, transform, new Vector2(1280, 800), Vector2.zero);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
            rect.gameObject.AddComponent<Image>().color = new Color(.025f, .045f, .085f, .985f);
            Label("Title", rect, title, new Vector2(1160, 70), new Vector2(0, 325), 34);
            rect.gameObject.SetActive(false);
            return rect.gameObject;
        }
        private Slider Slider(string name, Transform parent, Vector2 position, float min, float max)
        {
            var rect = Rect(name, parent, new Vector2(520, 34), position);
            rect.gameObject.AddComponent<Image>().color = new Color(.15f, .2f, .28f);
            var fill = Rect("Fill", rect, Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = new Vector2(10, 10); fill.offsetMax = new Vector2(-10, -10);
            fill.gameObject.AddComponent<Image>().color = new Color(.2f, .8f, .8f);
            var handle = Rect("Handle", rect, new Vector2(26, 42), Vector2.zero); handle.gameObject.AddComponent<Image>().color = Color.white;
            var slider = rect.gameObject.AddComponent<Slider>(); slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>(); slider.minValue = min; slider.maxValue = max;
            return slider;
        }
        private void Build()
        {
            monsterTop = Button("MonstersMenu", transform, "몬스터", new Vector2(-490, 355), () => Open(GameMenu.Monsters), 230);
            settingsTop = Button("SettingsMenu", transform, "설정", new Vector2(520, 355), () => Open(GameMenu.Settings), 180);
            beatButton = Button("BeatInput", transform, "F", new Vector2(-200, -395), () => input.RequestLaneFromUI(0), 180);
            middleButton = Button("LaneJInput", transform, "J", new Vector2(0, -395), () => input.RequestLaneFromUI(1), 180);
            captureButton = Button("CaptureInput", transform, "Space", new Vector2(200, -395), () => input.RequestLaneFromUI(2), 180);
            AddIcon(monsterTop, collectionIcon); AddIcon(settingsTop, settingsIcon);
            // Anchor to the bottom edge so Expand scaling on any aspect ratio never pushes the lane buttons off screen.
            AnchorBottom(beatButton, -200, 50); AnchorBottom(middleButton, 0, 50); AnchorBottom(captureButton, 200, 50);
            AddIcon(beatButton, rhythmIcon); AddIcon(middleButton, rhythmIcon); AddIcon(captureButton, captureIcon);
            startPanel = Panel("StartScreen", "BEATCATCH");
            Label("Subtitle", startPanel.transform, "박자를 따라 몬스터를 만나보세요", new Vector2(1100, 65), new Vector2(0, 230), 26);
            startButton = Button("Start", startPanel.transform, "탐험 시작 · Enter", new Vector2(0, 90), flow.BeginAdventure);
            Button("Monsters", startPanel.transform, "몬스터", new Vector2(0, 15), () => Open(GameMenu.Monsters));
            Button("Settings", startPanel.transform, "설정", new Vector2(0, -60), () => Open(GameMenu.Settings));
            Button("Help", startPanel.transform, "조작 안내", new Vector2(0, -135), () => Open(GameMenu.Help));
            Label("MenuKeys", startPanel.transform, "방향키로 선택 · Enter 실행 · Esc 돌아가기", new Vector2(1100, 55), new Vector2(0, -285), 21);
            monsterPanel = Panel("MonsterCollection", "포획한 몬스터");
            emptyText = Label("Empty", monsterPanel.transform, "아직 포획한 몬스터가 없습니다.\n필드에서 몬스터를 만나 마지막 포획 노트에 도전해 보세요.", new Vector2(1120, 160), Vector2.zero, 25);
            for (int i = 0; i < 2; i++)
            {
                var card = Rect("MonsterCard" + i, monsterPanel.transform, new Vector2(1080, 180), new Vector2(0, 115 - 220 * i));
                card.gameObject.AddComponent<Image>().color = new Color(.07f, .11f, .18f);
                cards[i] = card.gameObject;
                cardImages[i] = Rect("Portrait", card, new Vector2(125, 125), new Vector2(-430, 0)).gameObject.AddComponent<Image>(); cardImages[i].preserveAspect = true;
                cardTitles[i] = Label("Name", card, "", new Vector2(780, 48), new Vector2(95, 48), 28);
                cardDetails[i] = Label("Record", card, "", new Vector2(790, 105), new Vector2(95, -25), 21);
            }
            pageText = Label("Page", monsterPanel.transform, "", new Vector2(400, 40), new Vector2(0, -275), 20);
            previous = Button("Previous", monsterPanel.transform, "이전", new Vector2(-360, -345), () => { page--; RefreshCollection(); }, 190);
            next = Button("Next", monsterPanel.transform, "다음", new Vector2(360, -345), () => { page++; RefreshCollection(); }, 190);
            monsterBack = Button("Back", monsterPanel.transform, "돌아가기 · Esc", new Vector2(0, -345), Close, 280);
            settingsPanel = Panel("Settings", "설정");
            volumeText = Label("VolumeLabel", settingsPanel.transform, "", new Vector2(450, 48), new Vector2(-325, 240), 22);
            volume = Slider("Volume", settingsPanel.transform, new Vector2(220, 240), 0, 1);
            volume.onValueChanged.AddListener(value => { progress.SetVolume(value); RefreshControls(); });
            offsetText = Label("OffsetLabel", settingsPanel.transform, "", new Vector2(450, 48), new Vector2(-325, 170), 22);
            offset = Slider("InputOffset", settingsPanel.transform, new Vector2(220, 170), -200, 200); offset.wholeNumbers = true;
            offset.onValueChanged.AddListener(value => { progress.SetOffsetMs(value); RefreshControls(); });
            bindingButtons = new Button[rebinding.Targets.Count];
            for (int i = 0; i < bindingButtons.Length; i++)
            {
                string id = rebinding.Targets[i].Id;
                bindingButtons[i] = Button("Binding" + i, settingsPanel.transform, "", new Vector2(i % 2 == 0 ? -275 : 275, 65 - i / 2 * 70), () => rebinding.Begin(id), 500);
            }
            Button("ResetBindings", settingsPanel.transform, "키 기본값 복원", new Vector2(0, -215), rebinding.ResetDefaults, 500);
            bindingStatus = Label("BindingStatus", settingsPanel.transform, "", new Vector2(1170, 95), new Vector2(0, -275), 22);
            settingsBack = Button("Back", settingsPanel.transform, "돌아가기 · Esc", new Vector2(0, -345), Close);
            helpPanel = Panel("ControlsHelp", "조작 안내");
            helpText = Label("Instructions", helpPanel.transform, "", new Vector2(1130, 500), new Vector2(0, 0), 25);
            helpBack = Button("Back", helpPanel.transform, "돌아가기 · Esc", new Vector2(0, -345), Close);
            // Extend the existing pause screen with the same menus; the original Resume stays intact.
            var pauseRect = (RectTransform)pausePanel.transform; pauseRect.sizeDelta = new Vector2(650, 440);
            var title = pausePanel.transform.Find("Title"); if (title != null) ((RectTransform)title).anchoredPosition = new Vector2(0, 160);
            var resume = pausePanel.transform.Find("Resume"); if (resume != null) ((RectTransform)resume).anchoredPosition = new Vector2(0, 90);
            Button("Monsters", pausePanel.transform, "몬스터", new Vector2(0, 20), () => Open(GameMenu.Monsters));
            Button("Settings", pausePanel.transform, "설정", new Vector2(0, -50), () => Open(GameMenu.Settings));
            Button("Help", pausePanel.transform, "조작 안내", new Vector2(0, -120), () => Open(GameMenu.Help));
            saveStatus = Label("SaveStatus", transform, "", new Vector2(1050, 45), new Vector2(-80, -312), 19);
            retry = Button("RetrySave", transform, "저장 재시도", new Vector2(515, -312), progress.RetrySave, 210);
        }
        private static void AnchorBottom(Button button, float x, float y)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(x, y);
        }
        private void AddIcon(Button button, Sprite sprite)
        {
            if (sprite == null) return;
            var icon = Rect("Icon", button.transform, new Vector2(30, 30), new Vector2(-button.GetComponent<RectTransform>().sizeDelta.x / 2 + 22, 0)).gameObject.AddComponent<Image>();
            icon.sprite = sprite; icon.raycastTarget = false;
            var label = button.GetComponentInChildren<Text>();
            label.rectTransform.sizeDelta -= new Vector2(32, 0);
            label.rectTransform.anchoredPosition += new Vector2(12, 0);
        }
        private void SetSelected(Button button)
        { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button == null ? null : button.gameObject); }
        public void Open(GameMenu menu)
        {
            if (!progress.Ready || rebinding.IsRebinding || menu == GameMenu.None) return;
            resumeOnClose = !flow.IsPaused && flow.State == FieldBattleState.Field;
            if (resumeOnClose) flow.Pause();
            CurrentMenu = menu; flow.ModalOpen = true; page = 0;
            Refresh();
        }
        public void Close()
        {
            if (rebinding.IsRebinding) { rebinding.Cancel(); return; }
            CurrentMenu = GameMenu.None; flow.ModalOpen = false;
            bool resume = resumeOnClose; resumeOnClose = false;
            if (resume) flow.Resume();
            Refresh();
        }
        private void Cancel() { if (CurrentMenu != GameMenu.None) Close(); }
        private void Refresh()
        {
            bool start = flow.State == FieldBattleState.StartScreen && CurrentMenu == GameMenu.None;
            bool overlay = start || CurrentMenu != GameMenu.None;
            hud.SetOverlayOpen(overlay);
            startPanel.SetActive(start);
            monsterPanel.SetActive(CurrentMenu == GameMenu.Monsters);
            settingsPanel.SetActive(CurrentMenu == GameMenu.Settings);
            helpPanel.SetActive(CurrentMenu == GameMenu.Help);
            bool field = flow.State == FieldBattleState.Field && !flow.IsPaused && !overlay;
            monsterTop.gameObject.SetActive(field); settingsTop.gameObject.SetActive(field);
            if (start) SetSelected(startButton);
            else if (CurrentMenu == GameMenu.Monsters) { RefreshCollection(); SetSelected(monsterBack); }
            else if (CurrentMenu == GameMenu.Settings) { RefreshControls(); SetSelected(settingsBack); }
            else if (CurrentMenu == GameMenu.Help) { RefreshHelp(); SetSelected(helpBack); }
            RefreshData();
        }
        private void RefreshData()
        {
            monsterTop.GetComponentInChildren<Text>().text = "몬스터 · " + progress.Captured.Count;
            if (CurrentMenu == GameMenu.Monsters) RefreshCollection();
            if (CurrentMenu == GameMenu.Settings) RefreshControls();
            bool failed = progress.Ready && !string.IsNullOrEmpty(progress.Error);
            saveStatus.text = !failed ? "" : progress.IsReadOnly ? "저장 파일을 보존하기 위해 새 저장을 제한하고 있습니다." : "저장하지 못했습니다. 기록은 현재 세션에 유지됩니다.";
            retry.gameObject.SetActive(failed);
        }
        private void RefreshCollection()
        {
            int count = progress.Captured.Count;
            int pages = Mathf.Max(1, Mathf.CeilToInt(count / 2f)); page = Mathf.Clamp(page, 0, pages - 1);
            emptyText.gameObject.SetActive(count == 0); pageText.text = (page + 1) + " / " + pages;
            previous.interactable = page > 0; next.interactable = page + 1 < pages;
            for (int i = 0; i < 2; i++)
            {
                int index = page * 2 + i;
                bool visible = index < count; cards[i].SetActive(visible);
                cardTitles[i].text = cardDetails[i].text = "";
                if (!visible) continue;
                var instance = progress.Captured[index];
                cardImages[i].sprite = instance.Definition.Portrait != null ? instance.Definition.Portrait : fallbackPortrait;
                cardImages[i].color = instance.Definition.Portrait != null ? Color.white : instance.Definition.Color;
                cardTitles[i].text = instance.Definition.DisplayName + " · 개체 " + (index + 1) + " · " + instance.Rank + " 랭크";
                cardDetails[i].text = "포획 " + instance.CaptureTimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") +
                    $"\n게이지 {instance.CaptureGauge:F1}점 · 포획 확률 {instance.CaptureChancePercent:F1}%";
            }
        }
        private void OnBindingStatus(string message) { bindingStatus.text = message; RefreshBindings(); }
        private void RefreshBindings()
        {
            for (int i = 0; i < bindingButtons.Length; i++)
                bindingButtons[i].GetComponentInChildren<Text>().text = rebinding.Targets[i].Label + "   [" + rebinding.GetBindingDisplayString(rebinding.Targets[i].Id) + "]";
            bindingStatus.text = rebinding.Status;
            RefreshHelp();
        }
        private void RefreshControls()
        {
            volume.SetValueWithoutNotify(AudioListener.volume); offset.SetValueWithoutNotify((float)progress.OffsetMs);
            volumeText.text = "전체 음량 · " + Mathf.RoundToInt(AudioListener.volume * 100) + "%";
            offsetText.text = "입력 지연 보정 · " + progress.OffsetMs.ToString("+0;-0;0") + " ms";
            RefreshBindings();
        }
        private void RefreshHelp()
        {
            helpText.text = "이동  " + rebinding.GetBindingDisplayString("field.move.up") + " / " + rebinding.GetBindingDisplayString("field.move.left") + " / " + rebinding.GetBindingDisplayString("field.move.down") + " / " + rebinding.GetBindingDisplayString("field.move.right") +
                "\n정면의 몬스터와 조우  [" + rebinding.GetBindingDisplayString("field.interact") + "]" +
                "\n\n파란 CALL은 듣고, RESPONSE는 노트에 맞춰 [" + rebinding.GetBindingDisplayString("rhythm.beat") + "] / [" + rebinding.GetBindingDisplayString("rhythm.laneJ") + "] / [" + rebinding.GetBindingDisplayString("rhythm.capture") + "]로 따라 하세요." +
                "\n마지막 금색 노트는 [" + rebinding.GetBindingDisplayString("rhythm.capture") + "] · 게이지 1점 = 확률 1%." +
                "\n100점 이상은 100% · 마지막 노트를 놓치면 놓쳤습니다." +
                "\n\nEsc 일시정지 / 돌아가기 · 방향키 선택 · Enter 실행" +
                "\n설정에서 음량·입력 보정·키를 바꾸면 즉시 저장합니다.";
        }
        private void Update()
        {
            bool battle = flow.State == FieldBattleState.Battle && !flow.IsPaused && CurrentMenu == GameMenu.None;
            beatButton.gameObject.SetActive(battle); middleButton.gameObject.SetActive(battle); captureButton.gameObject.SetActive(battle);
            if (battle)
            {
                beatButton.GetComponentInChildren<Text>().text = rebinding.GetBindingDisplayString("rhythm.beat") + " · 리듬";
                middleButton.GetComponentInChildren<Text>().text = rebinding.GetBindingDisplayString("rhythm.laneJ") + " · 리듬";
                captureButton.GetComponentInChildren<Text>().text = rebinding.GetBindingDisplayString("rhythm.capture") + " · 포획";
            }
        }
    }
}
