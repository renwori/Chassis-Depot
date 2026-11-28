using System;
using System.Collections.Generic;
using PostOffice.Controls;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PostOffice.Game
{
    /// <summary>
    /// Отдельная станция маркировки (не принтер).
    /// Слева сетка 3x3: страна / содержимое / вес. Справа - предпросмотр выбранной наклейки.
    /// Выбрали ячейку -> кликнули по коробке -> наклейка приклеилась и сохранилась в Parcel.
    /// </summary>
    public class MarkingStation : MonoBehaviour
    {
        public ShiftManager shift;
        [Tooltip("Спрайт кнопки «Маркировка» с готовой надписью")]
        public Sprite toggleButtonSprite;

        GameObject root;
        GameObject leftPanel, rightPanel;
        TextMeshProUGUI previewText, dayNote, toggleLabel;
        Button toggleButton;
        readonly List<Button> contentButtons = new List<Button>();
        readonly List<Button> countryButtons = new List<Button>();
        readonly List<Button> weightButtons = new List<Button>();
        DragController drag;
        int day = 1;
        bool open;
        bool hudVisible = true;
        bool deskAvailable;

        StampType selectedType = StampType.Weight;
        Country selectedCountry = Country.Nordvik;
        DetailBrand selectedBrand = DetailBrand.General;
        float selectedWeight = 1f;
        bool hasSelection;

        public bool IsOpen => open;

        public void Bind(ShiftManager manager) => shift = manager;

        /// <summary>закрыть станцию (например, перед начальным экраном).</summary>
        public void Close() => SetOpen(false);

        /// <summary>показать/спрятать кнопку «Маркировка» вместе с остальным игровым HUD.</summary>
        public void SetHudVisible(bool visible)
        {
            hudVisible = visible;
            if (!visible) SetOpen(false);
            if (toggleButton != null) toggleButton.gameObject.SetActive(visible && !open && deskAvailable);
            if (visible)
            {
                var rui = FindAnyObjectByType<RadioUI>();
                if (rui != null) rui.SetHudVisible(!open);
            }
        }

        /// <summary>
        /// Кнопка маркировки доступна только у рабочего стола.
        /// Не трогает HUD навигации и не подменяет общую видимость HUD.
        /// </summary>
        public void SetDeskAvailable(bool available)
        {
            deskAvailable = available;
            if (!available && open) SetOpen(false);
            if (toggleButton != null) toggleButton.gameObject.SetActive(hudVisible && !open && deskAvailable);
        }

        public bool DeskAvailable => deskAvailable;

        void Start()
        {
            Build();
            SetDay(shift != null ? shift.Day : 1);
            SetOpen(false);
        }

        public void SetDay(int day)
        {
            this.day = Mathf.Clamp(day, 1, 3);
            if (root == null) return;
            bool contentsOpen = this.day >= 2;
            foreach (var b in contentButtons) if (b != null) b.gameObject.SetActive(contentsOpen);
            if (dayNote != null)
            {
                // Жёлтую подсказку снизу убираем полностью.
                dayNote.gameObject.SetActive(false);
            }
        }

        void Build()
        {
            var ui = GameUI.Instance != null ? GameUI.Instance : FindAnyObjectByType<GameUI>();
            if (ui == null) return;

            root = new GameObject("Станция маркировки", typeof(RectTransform));
            root.transform.SetParent(ui.CanvasRoot, false);
            var rootRt = (RectTransform)root.transform;
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;

            leftPanel = GameUI.MakePanel(root.transform, "Сетка наклеек", new Color(0.06f, 0.09f, 0.14f, 0.92f));
            GameUI.Place((RectTransform)leftPanel.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(350, 430));
            var lt = GameUI.MakeText(leftPanel.transform, "Заголовок", 22, TextAlignmentOptions.Left, new Color(0.75f, 0.9f, 1f));
            GameUI.Place(lt.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -10), new Vector2(320, 30));
            lt.text = "МАРКИРОВКА";
            lt.fontStyle = FontStyles.Bold;

            var close = GameUI.MakeButton(leftPanel.transform, "×", out var closeText);
            closeText.fontSize = 24;
            GameUI.Place((RectTransform)close.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -8), new Vector2(38, 34));
            close.onClick.AddListener(() => SetOpen(false));

            // Страна — 3 кнопки, содержимое — 5 производителей, вес — 5 кнопок.
            for (int col = 0; col < 3; col++)
            {
                int c = col;
                var b = GameUI.MakeButton(leftPanel.transform, "", out var label);
                label.fontSize = 17;
                label.textWrappingMode = TextWrappingModes.Normal;
                GameUI.Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(14 + col * 108, -52), new Vector2(98, 72));
                b.onClick.AddListener(() => Select(0, c));
                countryButtons.Add(b);
            }

            // Вторая строка — вес.
            for (int col = 0; col < 5; col++)
            {
                int c = col;
                var b = GameUI.MakeButton(leftPanel.transform, "", out var label);
                label.fontSize = 16;
                GameUI.Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(14 + col * 66, -146), new Vector2(58, 66));
                b.onClick.AddListener(() => Select(2, c));
                weightButtons.Add(b);
            }

            // Третья строка — 3 бренда, четвёртая — ещё 2.
            for (int col = 0; col < 5; col++)
            {
                int c = col;
                var b = GameUI.MakeButton(leftPanel.transform, "", out var label);
                label.fontSize = 14;
                label.textWrappingMode = TextWrappingModes.Normal;
                int row = col < 3 ? 0 : 1;
                int inRow = col < 3 ? col : col - 3;
                float rowX = row == 0 ? 18f : 72f;
                label.fontSize = 16;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.enableAutoSizing = true;
                label.fontSizeMin = 12f;
                label.fontSizeMax = 16f;
                GameUI.Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(rowX + inRow * 108, -240 - row * 82), new Vector2(98, 72));
                b.onClick.AddListener(() => Select(1, c));
                contentButtons.Add(b);
            }

            SetCell(countryButtons, 0, "Вольт-Кремния", GameText.CountryName(Country.Nordvik));
            SetCell(countryButtons, 1, "Фокалис", GameText.CountryName(Country.Solveira));
            SetCell(countryButtons, 2, "Люминея", GameText.CountryName(Country.Tamiran));
            for (int i = 0; i < contentButtons.Count && i < GameText.AllBrands.Length; i++)
                SetCell(contentButtons, i, GameText.DetailBrandName(GameText.AllBrands[i]), "");
            for (int i = 0; i < weightButtons.Count; i++)
                SetCell(weightButtons, i, (i + 1) + " кг", (i + 1) + " кг");

            dayNote = GameUI.MakeText(leftPanel.transform, "Подсказка дня", 15, TextAlignmentOptions.TopLeft, new Color(1f, 0.82f, 0.4f));
            GameUI.Place(dayNote.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(14, 14), new Vector2(322, 52));

            rightPanel = GameUI.MakePanel(root.transform, "Предпросмотр", new Color(0.97f, 0.94f, 0.84f, 0.96f));
            GameUI.Place((RectTransform)rightPanel.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(270, 330));
            var pt = GameUI.MakeText(rightPanel.transform, "Заголовок", 20, TextAlignmentOptions.Top, new Color(0.35f, 0.2f, 0.1f));
            GameUI.Place(pt.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(240, 28));
            pt.text = "НАКЛЕЙКА";
            pt.fontStyle = FontStyles.Bold;
            previewText = GameUI.MakeText(rightPanel.transform, "Текст", 28, TextAlignmentOptions.Center, new Color(0.12f, 0.1f, 0.09f));
            GameUI.Place(previewText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236, 240));
            previewText.enableAutoSizing = true; previewText.fontSizeMin = 18; previewText.fontSizeMax = 34;

            var hint = GameUI.MakeText(root.transform, "Подсказка", 17, TextAlignmentOptions.Bottom, new Color(0.85f, 0.9f, 1f));
            GameUI.Place(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(760, 28));
            hint.text = "Выберите наклейку и кликните по коробке. Каждая категория ставится отдельно.";

            toggleButton = GameUI.MakeButton(ui.CanvasRoot, "Маркировка (M)", out toggleLabel);
            toggleLabel.fontSize = 18;
            GameUI.Place((RectTransform)toggleButton.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 82), new Vector2(230, 42));
            if (toggleButtonSprite != null)
            {
                var toggleImage = toggleButton.GetComponent<Image>();
                if (toggleImage != null) { toggleImage.sprite = toggleButtonSprite; toggleImage.color = Color.white; }
                toggleLabel.gameObject.SetActive(false);
                ((RectTransform)toggleButton.transform).sizeDelta = new Vector2(320f, 80f);
            }
            toggleButton.onClick.AddListener(() => SetOpen(!open));

            drag = FindAnyObjectByType<DragController>();
            UpdatePreview();
        }

        static void SetCell(List<Button> list, int index, string label, string preview)
        {
            if (index < 0 || index >= list.Count || list[index] == null) return;
            var t = list[index].GetComponentInChildren<TextMeshProUGUI>();
            if (t != null) t.text = label;
        }

        void Select(int row, int col)
        {
            if (row == 1 && day < 2) return;
            hasSelection = true;
            if (row == 0)
            {
                selectedType = StampType.Country;
                selectedCountry = col == 0 ? Country.Nordvik : col == 1 ? Country.Solveira : Country.Tamiran;
            }
            else if (row == 1)
            {
                selectedType = StampType.Contents;
                selectedBrand = GameText.AllBrands[Mathf.Clamp(col, 0, GameText.AllBrands.Length - 1)];
            }
            else
            {
                selectedType = StampType.Weight;
                selectedWeight = Mathf.Clamp(col + 1, 1, 5);
            }
            Highlight(row, col);
            UpdatePreview();
        }

        void Highlight(int row, int col)
        {
            HighlightList(countryButtons, row == 0 ? col : -1);
            HighlightList(contentButtons, row == 1 ? col : -1);
            HighlightList(weightButtons, row == 2 ? col : -1);
        }

        static void HighlightList(List<Button> list, int index)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                var img = list[i].GetComponent<Image>();
                if (img != null) img.color = i == index ? new Color(1f, 0.78f, 0.32f, 1f) : Color.white;
            }
        }

        void UpdatePreview()
        {
            if (previewText == null) return;
            if (!hasSelection)
            {
                previewText.text = "Выберите\nячейку";
                return;
            }
            switch (selectedType)
            {
                case StampType.Country:
                    previewText.text = "СТРАНА\n\n<b>" + GameText.CountryName(selectedCountry).ToUpperInvariant() + "</b>";
                    break;
                case StampType.Contents:
                    previewText.text = "СОДЕРЖИМОЕ\n\n<b>" + GameText.DetailBrandName(selectedBrand).ToUpperInvariant() + "</b>";
                    break;
                default:
                    previewText.text = "ВЕС\n\n<b>" + Mathf.RoundToInt(selectedWeight) + " КГ</b>";
                    break;
            }
        }

        void SetOpen(bool value)
        {
            open = value;
            if (root != null) root.SetActive(value);
            if (toggleButton != null) toggleButton.gameObject.SetActive(hudVisible && !value && deskAvailable);
            if (drag == null) drag = FindAnyObjectByType<DragController>();
            if (drag != null) drag.enabled = !value;

            // пока открыта маркировка, стрелки навигации не должны перекрывать сетку
            var nav = FindAnyObjectByType<CameraNavigator>();
            if (nav != null && nav.leftButton != null)
            {
                var navCanvas = nav.leftButton.GetComponentInParent<Canvas>();
                if (navCanvas != null) navCanvas.enabled = hudVisible && !value;
            }
            var rui = FindAnyObjectByType<RadioUI>();
            if (rui != null && hudVisible) rui.SetHudVisible(!value);
        }

        void Update()
        {
            if (!hudVisible || !deskAvailable) return;
            if (KeyDownM()) SetOpen(!open);
            if (!open || !hasSelection) return;
            if (GameUI.Instance != null && GameUI.Instance.PanelOpen) return;
            if (HudControls.Instance != null && HudControls.Instance.MenuOpen) return;
            if (!MouseInput.LeftPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (!Physics.Raycast(cam.ScreenPointToRay(MouseInput.Position), out var hit, 20f, ~0, QueryTriggerInteraction.Ignore)) return;
            var parcel = hit.collider.GetComponentInParent<Parcel>();
            if (parcel == null) return;
            Apply(parcel, hit.point);
        }

        void Apply(Parcel parcel, Vector3 point)
        {
            float weight = selectedType == StampType.Weight ? selectedWeight : 0f;
            parcel.ApplyStamp(selectedType, selectedCountry, selectedBrand, weight, point, false);
            string label = selectedType == StampType.Country
                ? "Страна: " + GameText.CountryName(selectedCountry)
                : selectedType == StampType.Contents
                    ? "Содержимое: " + GameText.DetailBrandName(selectedBrand)
                    : "Вес: " + Mathf.RoundToInt(selectedWeight) + " кг";
            GameUI.Instance?.ShowToast("Наклейка приклеена: " + label, new Color(0.7f, 1f, 0.75f), 2.5f);
        }

        static bool KeyDownM()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.mKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.M);
#endif
        }

        void OnDisable()
        {
            if (drag != null) drag.enabled = true;
        }
    }
}
