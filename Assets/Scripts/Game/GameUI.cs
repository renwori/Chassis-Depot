using System;
using System.Collections;
using System.Collections.Generic;
using PostOffice.Controls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PostOffice.Game
{
    /// <summary>
    /// весь игровой интерфейс, собирается из кода при старте:
    /// строка состояния (день, штрафы), реплики клиента с вариантами ответа, всплывающие сообщения (штрафы),
    /// таймер пересборки и окно по центру (обучение, итоги дня, концовка).
    /// окно обучения закрывается «кивком» - быстро поводить мышью вверх-вниз.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        static GameUI instance;
        public static GameUI Instance
        {
            get
            {
                if (instance == null) instance = FindAnyObjectByType<GameUI>();
                return instance;
            }
            private set { instance = value; }
        }

        [Header("кивок (закрыть обучение)")]
        [Tooltip("размах движения мыши для кивка (доля высоты экрана)")]
        public float nodAmplitude = 0.07f;
        [Tooltip("за сколько секунд нужно успеть сделать кивок")]
        public float nodWindow = 1.2f;

        public struct Choice
        {
            public string label;
            public bool enabled;
            public Action action;
            public Choice(string label, Action action, bool enabled = true) { this.label = label; this.action = action; this.enabled = enabled; }
        }

        Canvas canvas;
        TextMeshProUGUI hud, toast, timer, orderTimer;
        GameObject hudBg, timerBg, orderTimerBg;
        GameObject dialogueRoot, choicesRoot;
        Image dialogueImage, dialogueOuterImage;
        TextMeshProUGUI speaker, line, closeLabel;
        Button closeButton;
        Image closeIcon;
        TMP_FontAsset dialogueFont;
        Sprite dialoguePanelSprite, dialogueOuterSprite, dialogueChoiceSprite, dialogueChoiceRightSprite;
        Sprite dialogueChoiceHoverSprite, dialogueChoiceRightHoverSprite, dialogueCloseSprite, dialogueCloseHoverSprite;
        Sprite dialogueNumberOneSprite, dialogueNumberTwoSprite, dialogueNumberBadgeSprite;
        Color dialoguePanelTint = Color.white, dialogueOuterTint = Color.white;
        Color dialogueChoiceTint = Color.white, dialogueClosePanelTint = Color.white, dialogueCloseIconTint = Color.white;
        Color dialogueNumberTint = Color.white;
        float dialogueWidth = 820f, dialogueOffsetX, dialogueY = 98f, dialogueSpeakerY = -10f;
        float dialogueCloseSize, dialogueCloseWidth, dialogueCloseHeight, dialogueCloseGap = 8f;
        float dialogueCloseOffsetX = -8f, dialogueCloseOffsetY = -8f, dialogueCloseScale = 1f;
        bool dialogueCloseOutside;
        float dialogueChoiceHeight = 64f, dialogueOuterPadding = 12f, dialogueChoicesWidth = 700f;
        bool dialogueChoicesSpanOuter;
        Color dialogueChoiceRightTint = Color.clear;
        float dialogueScale = 1f, dialogueCloseIconScale = 0.62f;
        bool dialogueCenterGroup = true, dialogueCloseSpanRows;
        string dialogueCloseText = "";
        Color dialogueDisabledChoiceTint = Color.clear, dialogueDisabledTextColor = Color.clear;
        float dialogueChoiceFontSize = 20f;
        bool dialogueOutline;
        Color dialogueTextColor = Color.clear, dialogueChoiceTextColor = Color.clear;
        Button showDialogueButton;
        TextMeshProUGUI showDialogueLabel;
        Image showDialogueImage;
        [Tooltip("Спрайт кнопки «Показать диалог» с готовой надписью")]
        public Sprite showDialogueButtonSprite;
        TextMeshProUGUI controlsHint;
        [Header("подсказка управления")]
        public bool showControlsHint = true;
        [Tooltip("Показывать подсказку, когда открыт диалог")]
        public bool hintInDialogs = true;
        [Tooltip("Показывать подсказку, когда открыто письмо")]
        public bool hintInLetters = true;
        GameObject panelRoot;
        TextMeshProUGUI panelTitle, panelBody, panelFooter;
        Button panelButton;
        TextMeshProUGUI panelButtonLabel;
        Action panelAction;
        bool panelByNod;
        Coroutine toastRoutine, typeRoutine;

        GameObject orderRoot;
        TextMeshProUGUI orderTitle, orderBody;
        bool dialogueShown, choicesShown, collapsed, collapsedByPlayer;

        /// <summary>диалог свёрнут игроком или приближением к рабочему месту.</summary>
        public bool DialogueCollapsed => collapsed;

        /// <summary>у окна сейчас есть реплика или варианты ответа.</summary>
        public bool DialogueAvailable => (dialogueShown || choicesShown) && Near;

        /// <summary>центральное окно сейчас открыто.</summary>
        public bool PanelOpen => panelRoot != null && panelRoot.activeSelf;

        /// <summary>корень интерфейса (для окон, которые строятся в других скриптах).</summary>
        public Transform CanvasRoot => canvas != null ? canvas.transform : transform;

        void Awake()
        {
            Instance = this;
            Build();
        }

        // ---------- построение ----------

        void Build()
        {
            var cgo = new GameObject("Игровой интерфейс", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();

            hudBg = MakePanel(cgo.transform, "Фон состояния", new Color(0.04f, 0.06f, 0.09f, 0.72f));
            Place((RectTransform)hudBg.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -10), new Vector2(560, 82));
            hudBg.GetComponent<Image>().raycastTarget = false;
            hudBg.SetActive(false);

            hud = MakeText(cgo.transform, "Состояние", 22, TextAlignmentOptions.TopLeft, Color.white);
            Place(hud.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -16), new Vector2(520, 70));
            hud.outlineWidth = 0.2f;

            toast = MakeText(cgo.transform, "Сообщение", 26, TextAlignmentOptions.Top, Color.white);
            Place(toast.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(900, 120));
            toast.outlineWidth = 0.25f;
            toast.gameObject.SetActive(false);

            timerBg = MakePanel(cgo.transform, "Фон таймера", new Color(0.04f, 0.06f, 0.09f, 0.72f));
            Place((RectTransform)timerBg.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -10), new Vector2(280, 76));
            timerBg.GetComponent<Image>().raycastTarget = false;
            timerBg.SetActive(false);
            timer = MakeText(cgo.transform, "Таймер", 40, TextAlignmentOptions.Top, new Color(1f, 0.85f, 0.3f));
            Place(timer.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -16), new Vector2(260, 60));
            timer.alignment = TextAlignmentOptions.TopRight;
            timer.outlineWidth = 0.25f;
            timer.gameObject.SetActive(false);

            // таймер текущего заказа: 90 секунд на одного посетителя
            orderTimerBg = MakePanel(cgo.transform, "Фон таймера заказа", new Color(0.04f, 0.06f, 0.09f, 0.72f));
            Place((RectTransform)orderTimerBg.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(500, 70));
            orderTimerBg.GetComponent<Image>().raycastTarget = false;
            orderTimerBg.SetActive(false);
            orderTimer = MakeText(cgo.transform, "Таймер заказа", 30, TextAlignmentOptions.Top, new Color(1f, 0.92f, 0.55f));
            Place(orderTimer.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(480, 54));
            orderTimer.alignment = TextAlignmentOptions.Top;
            orderTimer.outlineWidth = 0.3f;
            orderTimer.enableAutoSizing = true;
            orderTimer.fontSizeMin = 18;
            orderTimer.fontSizeMax = 30;
            orderTimer.gameObject.SetActive(false);

            // карточка заказа - в правом верхнем углу, под таймером
            orderRoot = MakePanel(cgo.transform, "Заказ", new Color(0.97f, 0.94f, 0.85f, 0.92f));
            Place((RectTransform)orderRoot.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -78), new Vector2(320, 170));
            orderTitle = MakeText(orderRoot.transform, "Заголовок", 21, TextAlignmentOptions.TopLeft, new Color(0.45f, 0.2f, 0.1f));
            Place(orderTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -10), new Vector2(292, 28));
            orderTitle.fontStyle = FontStyles.Bold;
            orderBody = MakeText(orderRoot.transform, "Текст", 20, TextAlignmentOptions.TopLeft, new Color(0.12f, 0.12f, 0.14f));
            Place(orderBody.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -42), new Vector2(292, 124));
            orderBody.lineSpacing = -8f;
            var hideCard = MakeButton(orderRoot.transform, "»", out var hideCardLabel);
            hideCardLabel.fontSize = 22;
            Place((RectTransform)hideCard.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-6, -6), new Vector2(34, 28));
            hideCard.onClick.AddListener(() => SetOrderCollapsed(true));
            orderRoot.SetActive(false);

            orderTab = MakeButton(cgo.transform, "« Заказ", out var orderTabLabel);
            orderTabLabel.fontSize = 17;
            Place((RectTransform)orderTab.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -78), new Vector2(150, 36));
            orderTab.onClick.AddListener(() => SetOrderCollapsed(false));
            orderTab.gameObject.SetActive(false);

            // реплики клиента (компактно, можно свернуть)
            dialogueRoot = MakePanel(cgo.transform, "Диалог", new Color(0f, 0f, 0f, 0.72f));
            dialogueImage = dialogueRoot.GetComponent<Image>();
            // Варианты ответов — ниже реплики, как в макетах.
            Place((RectTransform)dialogueRoot.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 98), new Vector2(820, 120));
            var outer = MakePanel(cgo.transform, "Внешняя капсула диалога", Color.clear);
            dialogueOuterImage = outer.GetComponent<Image>();
            dialogueOuterImage.raycastTarget = false;
            Place((RectTransform)outer.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 98), new Vector2(844, 144));
            outer.transform.SetSiblingIndex(dialogueRoot.transform.GetSiblingIndex());
            outer.SetActive(false);

            speaker = MakeText(dialogueRoot.transform, "Кто говорит", 21, TextAlignmentOptions.TopLeft, new Color(1f, 0.85f, 0.4f));
            Place(speaker.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -10), new Vector2(660, 28));
            speaker.fontStyle = FontStyles.Bold;
            line = MakeText(dialogueRoot.transform, "Реплика", 21, TextAlignmentOptions.TopLeft, Color.white);
            Place(line.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -40), new Vector2(784, 76));
            line.enableAutoSizing = true;
            line.fontSizeMin = 14;
            line.fontSizeMax = 21;
            closeButton = MakeButton(dialogueRoot.transform, "×", out closeLabel);
            closeLabel.fontSize = 25;
            Place((RectTransform)closeButton.transform, new Vector2(1, 1), new Vector2(1, 1),
                new Vector2(-8, -8), new Vector2(48, 48));
            var iconGo = new GameObject("Иконка закрытия", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(closeButton.transform, false);
            var iconRt = (RectTransform)iconGo.transform;
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = Vector2.zero;
            iconRt.sizeDelta = new Vector2(34f, 34f);
            closeIcon = iconGo.GetComponent<Image>();
            closeIcon.preserveAspect = true;
            closeIcon.raycastTarget = false;
            closeButton.onClick.AddListener(() => SetDialogueCollapsed(true, true));
            dialogueRoot.SetActive(false);

            choicesRoot = new GameObject("Ответы", typeof(RectTransform));
            choicesRoot.transform.SetParent(cgo.transform, false);
            // над диалогом, прижатым к нижнему краю
            Place((RectTransform)choicesRoot.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1100, 64));
            var hl = choicesRoot.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 12; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = true; hl.childControlHeight = true;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            choicesRoot.SetActive(false);

            // вместо нижней стрелки: кнопка, которая снова раскрывает свёрнутый диалог
            showDialogueButton = MakeButton(cgo.transform, "Показать диалог", out showDialogueLabel);
            showDialogueImage = showDialogueButton.GetComponent<Image>();
            showDialogueLabel.fontSize = 20;
            showDialogueLabel.enableAutoSizing = true;
            showDialogueLabel.fontSizeMin = 14;
            showDialogueLabel.fontSizeMax = 20;
            Place((RectTransform)showDialogueButton.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 38), new Vector2(300, 48));
            showDialogueButton.onClick.AddListener(() => SetDialogueCollapsed(false));
            if (showDialogueButtonSprite != null)
            {
                showDialogueImage.sprite = showDialogueButtonSprite;
                showDialogueLabel.gameObject.SetActive(false);
                ((RectTransform)showDialogueButton.transform).sizeDelta = new Vector2(300f, 75f);
            }
            showDialogueButton.gameObject.SetActive(false);

            // окно по центру
            panelRoot = MakePanel(cgo.transform, "Окно", new Color(0.08f, 0.09f, 0.12f, 0.93f));
            Place((RectTransform)panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780, 560));
            panelTitle = MakeText(panelRoot.transform, "Заголовок", 36, TextAlignmentOptions.Top, Color.white);
            Place(panelTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(700, 52));
            panelTitle.fontStyle = FontStyles.Bold;
            panelBody = MakeText(panelRoot.transform, "Текст", 22, TextAlignmentOptions.TopLeft, new Color(0.92f, 0.92f, 0.92f));
            Place(panelBody.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -86), new Vector2(710, 340));
            panelBody.enableAutoSizing = true;
            panelBody.fontSizeMin = 14;
            panelBody.fontSizeMax = 22;
            panelFooter = MakeText(panelRoot.transform, "Подсказка", 20, TextAlignmentOptions.Bottom, new Color(1f, 0.85f, 0.4f));
            Place(panelFooter.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 86), new Vector2(690, 40));
            panelButton = MakeButton(panelRoot.transform, "Дальше", out panelButtonLabel);
            Place((RectTransform)panelButton.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(300, 52));
            panelButton.onClick.AddListener(() => ClosePanel());
            panelRoot.SetActive(false);

            controlsHint = MakeText(cgo.transform, "Подсказка управления", 18,
                TextAlignmentOptions.BottomRight, new Color(1f, 0.93f, 0.7f));
            Place(controlsHint.rectTransform, new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-16, 16), new Vector2(330, 84));
            controlsHint.enableAutoSizing = true;
            controlsHint.fontSizeMin = 13;
            controlsHint.fontSizeMax = 18;
            controlsHint.text = "Управление\nЛкм - перетащить\nПкм - взаимодействовать";
        }

        internal static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        internal static TextMeshProUGUI MakeText(Transform parent, string name, float size, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        internal static GameObject MakePanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        internal static Button MakeButton(Transform parent, string label, out TextMeshProUGUI text)
        {
            var go = new GameObject("Кнопка: " + label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.95f, 0.95f, 0.95f, 1f);
            var b = go.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1f, 0.9f, 0.6f);
            colors.pressedColor = new Color(0.9f, 0.75f, 0.4f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.8f);
            b.colors = colors;
            text = MakeText(go.transform, "Текст", 22, TextAlignmentOptions.Center, new Color(0.1f, 0.1f, 0.12f));
            var rt = text.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(14, 4); rt.offsetMax = new Vector2(-14, -4);
            text.text = label;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return b;
        }

        // ---------- строка состояния, сообщения, таймер ----------

        public void SetHud(string text)
        {
            // Верхняя строка-комментарий (день, подсказки) отключена.
            if (hud != null) hud.text = "";
            if (hudBg != null) hudBg.SetActive(false);
        }

        public void ShowToast(string text, Color color, float seconds = 4f)
        {
            // Верхние всплывающие комментарии отключены по просьбе заказчика.
            // Оставляем сообщения только в окнах (итоги, диалоги, письма).
        }

        IEnumerator ToastRoutine(string text, Color color, float seconds)
        {
            toast.text = text;
            toast.color = color;
            toast.gameObject.SetActive(true);
            yield return new WaitForSeconds(seconds);
            toast.gameObject.SetActive(false);
        }

        /// <summary>null - спрятать таймер.</summary>
        public void SetTimer(string text)
        {
            timer.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (timerBg != null) timerBg.SetActive(!string.IsNullOrEmpty(text));
            if (!string.IsNullOrEmpty(text)) timer.text = text;
        }

        /// <summary>таймер заказа (90 секунд на посетителя). null - спрятать.</summary>
        public void SetOrderTimer(string text)
        {
            if (orderTimer == null) return;
            orderTimer.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (orderTimerBg != null) orderTimerBg.SetActive(!string.IsNullOrEmpty(text));
            if (!string.IsNullOrEmpty(text)) orderTimer.text = text;
        }

        // ---------- диалог ----------

        public bool IsTyping { get; private set; }

        /// <summary>Оформление диалога конкретного клиента: шрифт и панели.</summary>
        public void SetDialogueSkin(CustomerProfile profile)
        {
            var requestedFont = profile != null ? profile.dialogueFont : null;
            // У некоторых TTF-ассетов нет кириллицы в атласе TMP.
            // Если шрифт не может добавить русские буквы — берём штатный TMP-шрифт.
            dialogueFont = CanRenderCyrillic(requestedFont) ? requestedFont : TMPro.TMP_Settings.defaultFontAsset;
            dialoguePanelSprite = profile != null ? profile.dialoguePanel : null;
            dialogueChoiceSprite = profile != null ? profile.dialogueChoice : null;
            dialogueChoiceRightSprite = profile != null && profile.dialogueChoiceRight != null
                ? profile.dialogueChoiceRight
                : dialogueChoiceSprite;
            dialogueOuterSprite = profile != null ? profile.dialogueOuterPanel : null;
            dialogueCloseSprite = profile != null ? profile.dialogueClose : null;
            dialogueCloseHoverSprite = profile != null ? profile.dialogueCloseHoverPanel : null;
            dialogueChoiceHoverSprite = profile != null ? profile.dialogueChoiceHover : null;
            dialogueChoiceRightHoverSprite = profile != null ? profile.dialogueChoiceRightHover : null;
            dialogueNumberOneSprite = profile != null ? profile.dialogueNumberOne : null;
            dialogueNumberTwoSprite = profile != null ? profile.dialogueNumberTwo : null;
            dialogueNumberBadgeSprite = profile != null ? profile.dialogueNumberBadge : null;
            dialoguePanelTint = profile != null ? profile.dialoguePanelTint : Color.white;
            dialogueOuterTint = profile != null ? profile.dialogueOuterTint : Color.white;
            dialogueChoiceTint = profile != null ? profile.dialogueChoiceTint : Color.white;
            dialogueClosePanelTint = profile != null ? profile.dialogueClosePanelTint : Color.white;
            dialogueCloseIconTint = profile != null ? profile.dialogueCloseIconTint : Color.white;
            dialogueNumberTint = profile != null ? profile.dialogueNumberTint : Color.white;
            dialogueWidth = profile != null && profile.dialogueWidth > 0f ? profile.dialogueWidth : 820f;
            dialogueOffsetX = profile != null ? profile.dialogueOffsetX : 0f;
            dialogueY = profile != null ? profile.dialogueY : 98f;
            dialogueSpeakerY = profile != null ? profile.dialogueSpeakerY : -10f;
            dialogueCloseSize = profile != null ? profile.dialogueCloseSize : 0f;
            dialogueCloseWidth = profile != null ? profile.dialogueCloseWidth : 0f;
            dialogueCloseHeight = profile != null ? profile.dialogueCloseHeight : 0f;
            dialogueCloseGap = profile != null ? profile.dialogueCloseGap : 8f;
            dialogueCloseOffsetX = profile != null ? profile.dialogueCloseOffsetX : -8f;
            dialogueCloseOffsetY = profile != null ? profile.dialogueCloseOffsetY : -8f;
            dialogueCloseScale = profile != null && profile.dialogueCloseScale > 0f ? profile.dialogueCloseScale : 1f;
            dialogueCloseOutside = profile != null && profile.dialogueCloseOutside;
            dialogueChoiceHeight = profile != null && profile.dialogueChoiceHeight > 0f ? profile.dialogueChoiceHeight : 64f;
            dialogueOuterPadding = profile != null && profile.dialogueOuterPadding > 0f ? profile.dialogueOuterPadding : 12f;
            dialogueChoicesSpanOuter = profile != null && profile.dialogueChoicesSpanOuter;
            dialogueChoiceRightTint = profile != null ? profile.dialogueChoiceRightTint : Color.clear;
            dialogueScale = profile != null && profile.dialogueScale > 0f ? profile.dialogueScale : 1f;
            dialogueCenterGroup = profile == null || profile.dialogueCenterGroup;
            dialogueCloseIconScale = profile != null && profile.dialogueCloseIconScale > 0f ? profile.dialogueCloseIconScale : 0.62f;
            dialogueCloseSpanRows = profile != null && profile.dialogueCloseSpanRows;
            dialogueCloseText = profile != null ? profile.dialogueCloseText : "";
            dialogueDisabledChoiceTint = profile != null ? profile.dialogueDisabledChoiceTint : Color.clear;
            dialogueDisabledTextColor = profile != null ? profile.dialogueDisabledTextColor : Color.clear;
            dialogueChoiceFontSize = profile != null ? profile.dialogueChoiceFontSize : 20f;
            dialogueOutline = profile != null && profile.dialogueOutline;
            dialogueTextColor = profile != null ? profile.dialogueTextColor : Color.clear;
            dialogueChoiceTextColor = profile != null ? profile.dialogueChoiceTextColor : Color.clear;

            ApplyFont(speaker);
            ApplyFont(line);
            ApplyFont(closeLabel);
            ApplyFont(showDialogueLabel);
            ApplyFont(controlsHint);
            foreach (Transform child in choicesRoot.transform)
            {
                var text = child.GetComponentInChildren<TextMeshProUGUI>();
                ApplyFont(text);
            }

            if (dialogueImage != null)
            {
                if (profile != null && profile.dialoguePanel != null)
                {
                    dialogueImage.sprite = profile.dialoguePanel;
                    dialogueImage.color = dialoguePanelTint;
                }
                else
                {
                    dialogueImage.sprite = null;
                    dialogueImage.color = new Color(0f, 0f, 0f, 0.72f);
                }
            }
            if (dialogueOuterImage != null)
            {
                dialogueOuterImage.sprite = dialogueOuterSprite;
                dialogueOuterImage.color = dialogueOuterTint;
                dialogueOuterImage.gameObject.SetActive(dialogueOuterSprite != null && dialogueRoot.activeSelf);
            }

            if (closeButton != null)
            {
                var img = closeButton.GetComponent<Image>();
                var panel = profile != null ? profile.dialogueClosePanel : null;
                if (img != null)
                {
                    img.sprite = panel;
                    img.preserveAspect = true;
                    img.color = panel != null ? dialogueClosePanelTint : new Color(0f, 0f, 0f, 0f);
                }
                var closeRt = (RectTransform)closeButton.transform;
                float closeW = dialogueCloseWidth > 0f ? dialogueCloseWidth : 48f;
                float closeH = dialogueCloseHeight > 0f ? dialogueCloseHeight : 48f;
                if (dialogueCloseSize > 0f && dialogueCloseOutside)
                {
                    closeW = closeH = dialogueCloseSize;
                }
                else if (panel != null && panel.rect.height > 0f)
                {
                    float closeAspect = panel.rect.width / panel.rect.height;
                    if (closeAspect > 1.25f)
                    {
                        closeH = 32f;
                        closeW = Mathf.Clamp(48f * closeAspect, 48f, 90f);
                    }
                }
                if (dialogueCloseOutside)
                {
                    closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 0.5f);
                    closeRt.pivot = new Vector2(0f, 0.5f);
                    closeRt.anchoredPosition = new Vector2(dialogueCloseGap, dialogueCloseOffsetY);
                }
                else
                {
                    closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
                    closeRt.pivot = new Vector2(1f, 1f);
                    closeRt.anchoredPosition = new Vector2(dialogueCloseOffsetX, dialogueCloseOffsetY);
                }
                closeRt.sizeDelta = new Vector2(closeW, closeH);
                closeRt.localScale = Vector3.one * dialogueCloseScale;
                if (closeIcon != null)
                {
                    closeIcon.sprite = dialogueCloseSprite;
                    var autoIcon = panel != null ? ContrastText(panel, Color.white) : Color.white;
                    closeIcon.color = dialogueCloseIconTint != Color.white ? dialogueCloseIconTint : autoIcon;
                    closeIcon.gameObject.SetActive(dialogueCloseSprite != null);
                    var iconRt = (RectTransform)closeIcon.transform;
                    iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                    iconRt.pivot = new Vector2(0.5f, 0.5f);
                    iconRt.anchoredPosition = Vector2.zero;
                    iconRt.localScale = Vector3.one;
                    iconRt.sizeDelta = new Vector2(
                        Mathf.Max(12f, closeW * dialogueCloseIconScale),
                        Mathf.Max(12f, closeH * dialogueCloseIconScale));
                }
                if (closeLabel != null)
                {
                    bool useText = dialogueCloseSprite == null;
                    closeLabel.gameObject.SetActive(useText);
                    closeLabel.text = useText
                        ? (string.IsNullOrEmpty(dialogueCloseText) ? "×" : dialogueCloseText)
                        : "";
                    closeLabel.color = dialogueCloseIconTint != Color.white && dialogueCloseIconTint.a > 0f
                        ? dialogueCloseIconTint
                        : (dialoguePanelSprite != null ? ContrastText(dialoguePanelSprite, Color.white) : Color.white);
                    closeLabel.alignment = TextAlignmentOptions.Center;
                    closeLabel.enableAutoSizing = true;
                    closeLabel.fontSizeMin = 10f;
                    closeLabel.fontSizeMax = 21f;
                    var labelRt = closeLabel.rectTransform;
                    labelRt.anchorMin = Vector2.zero;
                    labelRt.anchorMax = Vector2.one;
                    labelRt.offsetMin = new Vector2(2f, 2f);
                    labelRt.offsetMax = new Vector2(-2f, -2f);
                }
                if (dialogueCloseHoverSprite != null)
                {
                    closeButton.transition = Selectable.Transition.SpriteSwap;
                    var state = closeButton.spriteState;
                    state.highlightedSprite = dialogueCloseHoverSprite;
                    closeButton.spriteState = state;
                    var colors = closeButton.colors;
                    colors.highlightedColor = Color.white;
                    colors.pressedColor = Color.white;
                    colors.selectedColor = Color.white;
                    closeButton.colors = colors;
                    if (closeButton.targetGraphic != null)
                        closeButton.targetGraphic.CrossFadeColor(Color.white, 0f, true, true);
                }
                else
                {
                    closeButton.transition = Selectable.Transition.ColorTint;
                    var state = closeButton.spriteState;
                    state.highlightedSprite = null;
                    state.pressedSprite = null;
                    state.selectedSprite = null;
                    state.disabledSprite = null;
                    closeButton.spriteState = state;
                    var colors = closeButton.colors;
                    colors.highlightedColor = new Color(1f, 0.93f, 0.6f, 1f);
                    colors.pressedColor = new Color(0.95f, 0.8f, 0.45f, 1f);
                    closeButton.colors = colors;
                }
            }

            if (showDialogueImage != null)
            {
                var sprite = showDialogueButtonSprite != null
                    ? showDialogueButtonSprite
                    : (dialogueChoiceRightSprite != null ? dialogueChoiceRightSprite : dialoguePanelSprite);
                showDialogueImage.sprite = sprite;
                showDialogueImage.color = sprite != null ? Color.white : new Color(0.08f, 0.09f, 0.12f, 0.95f);
                if (showDialogueLabel != null)
                    showDialogueLabel.gameObject.SetActive(showDialogueButtonSprite == null);
                var showRt = (RectTransform)showDialogueButton.transform;
                showRt.sizeDelta = showDialogueButtonSprite != null ? new Vector2(300f, 75f) : new Vector2(280f, 46f);
            }
            ApplyDialogueLayout(profile != null ? profile.dialoguePanel : null);
            ApplyDialogueColors();
        }

        void ApplyDialogueLayout(Sprite panel)
        {
            float scale = dialogueScale > 0f ? dialogueScale : 1f;
            float width = (dialogueWidth > 0f ? dialogueWidth : 820f) * scale;
            float height = 120f * scale;
            if (panel != null && panel.rect.width > 0f && panel.rect.height > 0f)
                height = Mathf.Clamp(width * panel.rect.height / panel.rect.width, 64f, 160f);

            float choiceHeight = Mathf.Max(36f, dialogueChoiceHeight) * scale;
            float padding = dialogueOuterPadding * scale;
            float closeGap = dialogueCloseGap * scale;
            float closeSize = dialogueCloseSize * scale;
            float closeW = dialogueCloseWidth * scale;
            float closeH = dialogueCloseHeight * scale;
            if (dialogueCloseOutside)
                closeW = closeH = Mathf.Max(closeSize, Mathf.Max(closeW, closeH));

            float outside = dialogueCloseOutside ? closeW + closeGap : 0f;
            float closeOffsetY = dialogueCloseOffsetY * scale;
            if (dialogueCloseSpanRows)
            {
                // крестик закрывает по высоте и реплику, и строку ответов
                closeSize = dialogueY + height - 24f;
                closeW = closeH = closeSize;
                outside = closeSize + closeGap;
                closeOffsetY = (24f - dialogueY) * 0.5f;
            }
            float outerWidth = width + outside + padding * 2f;
            float outerHeight = height + padding * 2f;
            float offsetX = dialogueCenterGroup && outside > 0f
                ? -outside * 0.5f
                : dialogueOffsetX * scale;

            var rootRt = (RectTransform)dialogueRoot.transform;
            rootRt.sizeDelta = new Vector2(width, height);
            rootRt.anchoredPosition = new Vector2(offsetX, dialogueY);
            if (dialogueOuterImage != null)
            {
                var outerRt = (RectTransform)dialogueOuterImage.transform;
                outerRt.anchorMin = rootRt.anchorMin;
                outerRt.anchorMax = rootRt.anchorMax;
                outerRt.pivot = rootRt.pivot;
                outerRt.anchoredPosition = new Vector2(0f, dialogueY);
                outerRt.sizeDelta = new Vector2(outerWidth, outerHeight);
            }

            float speakerY = dialogueSpeakerY * scale;
            float inset = 18f * scale;
            if (speaker != null)
            {
                speaker.rectTransform.anchoredPosition = new Vector2(inset, speakerY);
                speaker.rectTransform.sizeDelta = new Vector2(Mathf.Max(200f, width - 100f * scale), 28f * scale);
                speaker.enableAutoSizing = true;
                speaker.fontSizeMin = 13f;
                speaker.fontSizeMax = 21f;
                speaker.overflowMode = TextOverflowModes.Ellipsis;
            }
            if (line != null)
            {
                float lineY = speakerY - 28f * scale;
                line.rectTransform.anchoredPosition = new Vector2(inset, lineY);
                line.rectTransform.sizeDelta = new Vector2(
                    Mathf.Max(200f, width - 100f * scale),
                    Mathf.Max(36f, height + lineY - 4f * scale));
                line.enableAutoSizing = true;
                line.fontSizeMin = 12f;
                line.fontSizeMax = 21f;
                line.overflowMode = TextOverflowModes.Truncate;
            }
            if (choicesRoot != null)
            {
                dialogueChoicesWidth = dialogueChoicesSpanOuter ? outerWidth : width;
                var choicesRt = (RectTransform)choicesRoot.transform;
                choicesRt.sizeDelta = new Vector2(dialogueChoicesWidth, choiceHeight);
                choicesRt.anchoredPosition = new Vector2(dialogueChoicesSpanOuter ? 0f : offsetX, 24f);
            }

            // геометрия крестика должна считаться после масштаба и раскладки
            if (closeButton != null)
            {
                var closeRt = (RectTransform)closeButton.transform;
                float currentW = closeW;
                float currentH = closeH;
                if (dialogueCloseOutside)
                {
                    closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 0.5f);
                    closeRt.pivot = new Vector2(0f, 0.5f);
                    closeRt.anchoredPosition = new Vector2(closeGap, closeOffsetY);
                    currentW = currentH = closeSize;
                }
                else
                {
                    closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
                    closeRt.pivot = new Vector2(1f, 1f);
                    closeRt.anchoredPosition = new Vector2(dialogueCloseOffsetX * scale, dialogueCloseOffsetY * scale);
                    if (currentW <= 0f || currentH <= 0f) currentW = currentH = closeSize;
                }
                closeRt.sizeDelta = new Vector2(currentW, currentH);
                closeRt.localScale = Vector3.one * dialogueCloseScale;
                if (closeIcon != null)
                {
                    var iconRt = (RectTransform)closeIcon.transform;
                    iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                    iconRt.pivot = new Vector2(0.5f, 0.5f);
                    iconRt.anchoredPosition = Vector2.zero;
                    iconRt.localScale = Vector3.one;
                    iconRt.sizeDelta = new Vector2(
                        Mathf.Max(12f, currentW * dialogueCloseIconScale),
                        Mathf.Max(12f, currentH * dialogueCloseIconScale));
                }
            }
        }

        void ApplyDialogueColors()
        {
            Color panelText = dialogueTextColor.a > 0f
                ? dialogueTextColor
                : ContrastText(dialoguePanelSprite, Color.white);
            if (speaker != null) speaker.color = panelText;
            if (line != null) line.color = panelText;
            ApplyOutline(dialogueImage, dialogueOutline);
            if (showDialogueLabel != null)
                showDialogueLabel.color = ContrastText(showDialogueImage != null ? showDialogueImage.sprite : null, Color.white);
        }

        static void ApplyOutline(Graphic graphic, bool enabled)
        {
            if (graphic == null) return;
            var outline = graphic.GetComponent<Outline>();
            if (!enabled)
            {
                if (outline != null) outline.enabled = false;
                return;
            }
            if (outline == null) outline = graphic.gameObject.AddComponent<Outline>();
            outline.enabled = true;
            outline.effectColor = new Color(0.08f, 0.08f, 0.1f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            outline.useGraphicAlpha = true;
        }

        static Color ContrastText(Sprite sprite, Color fallback)
        {
            if (sprite == null || sprite.texture == null) return fallback;
            try
            {
                var tex = sprite.texture;
                var pixels = tex.GetPixels32();
                if (pixels == null || pixels.Length == 0) return fallback;
                double sum = 0d;
                int count = 0;
                int step = Mathf.Max(1, pixels.Length / 4096);
                for (int i = 0; i < pixels.Length; i += step)
                {
                    var p = pixels[i];
                    if (p.a < 24) continue;
                    sum += 0.2126 * p.r + 0.7152 * p.g + 0.0722 * p.b;
                    count++;
                }
                if (count == 0) return fallback;
                double lum = sum / (count * 255d);
                return lum > 0.5 ? new Color(0.08f, 0.08f, 0.1f, 1f) : new Color(0.98f, 0.98f, 0.98f, 1f);
            }
            catch
            {
                return fallback;
            }
        }

        void ApplyFont(TextMeshProUGUI text)
        {
            if (text != null) text.font = dialogueFont != null ? dialogueFont : TMPro.TMP_Settings.defaultFontAsset;
        }

        static bool CanRenderCyrillic(TMP_FontAsset font)
        {
            if (font == null) return false;
            if (font == TMPro.TMP_Settings.defaultFontAsset) return true;
            return font.TryAddCharacters("Добрый день", out _);
        }

        public void Say(string who, string text)
        {
            dialogueShown = true;
            speaker.text = who;
            line.text = text;
            ApplyDialogueVisibility();
            if (typeRoutine != null) StopCoroutine(typeRoutine);
            typeRoutine = StartCoroutine(Typewriter());
        }

        IEnumerator Typewriter()
        {
            IsTyping = true;
            line.maxVisibleCharacters = 0;
            line.ForceMeshUpdate();
            int total = line.textInfo.characterCount;
            if (collapsed || total == 0) { line.maxVisibleCharacters = int.MaxValue; IsTyping = false; yield break; }
            for (int i = 0; i <= total; i++)
            {
                line.maxVisibleCharacters = i;
                yield return new WaitForSeconds(0.018f);
            }
            line.maxVisibleCharacters = int.MaxValue;
            IsTyping = false;
        }

        public void ShowChoices(IList<Choice> choices)
        {
            foreach (Transform c in choicesRoot.transform) Destroy(c.gameObject);
            choicesShown = choices.Count > 0;
            for (int i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                var b = MakeButton(choicesRoot.transform, c.label, out var label);
                ApplyFont(label);
                bool useRight = i % 2 == 1 && dialogueChoiceRightSprite != null;
                var sprite = useRight ? dialogueChoiceRightSprite : dialogueChoiceSprite;
                var hover = useRight ? dialogueChoiceRightHoverSprite : dialogueChoiceHoverSprite;
                var img = b.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = sprite;
                    Color choiceTint = useRight && dialogueChoiceRightTint.a > 0f
                        ? dialogueChoiceRightTint
                        : dialogueChoiceTint;
                    img.color = sprite != null ? choiceTint : new Color(0.08f, 0.09f, 0.12f, 0.95f);
                }
                if (hover != null)
                {
                    b.transition = Selectable.Transition.SpriteSwap;
                    var state = b.spriteState;
                    state.highlightedSprite = hover;
                    b.spriteState = state;
                }
                else
                {
                    b.transition = Selectable.Transition.ColorTint;
                    var state = b.spriteState;
                    state.highlightedSprite = null;
                    state.pressedSprite = null;
                    state.selectedSprite = null;
                    state.disabledSprite = null;
                    b.spriteState = state;
                }
                ApplyOutline(img, dialogueOutline);
                label.color = dialogueChoiceTextColor.a > 0f
                    ? dialogueChoiceTextColor
                    : ContrastText(sprite, new Color(0.1f, 0.1f, 0.12f));
                label.enableAutoSizing = true;
                label.fontSizeMin = 12f;
                label.fontSizeMax = Mathf.Max(14f, dialogueChoiceFontSize);
                label.margin = new Vector4(50f, 3f, 22f, 3f);
                label.overflowMode = TextOverflowModes.Ellipsis;
                AddChoiceNumber(b.transform, i);
                var le = b.gameObject.AddComponent<LayoutElement>();
                float spacing = 12f;
                float buttonWidth;
                if (choices.Count == 1)
                {
                    buttonWidth = Mathf.Clamp(c.label.Length * 11.5f + 90f, 240f, Mathf.Min(420f, dialogueChoicesWidth));
                }
                else
                {
                    buttonWidth = Mathf.Max(80f,
                        (dialogueChoicesWidth - spacing * (choices.Count - 1)) / choices.Count);
                }
                le.preferredWidth = buttonWidth;
                le.flexibleWidth = 0f;
                b.interactable = c.enabled;
                if (!c.enabled)
                {
                    b.transition = Selectable.Transition.None;
                    if (img != null && dialogueDisabledChoiceTint.a > 0f)
                        img.color = dialogueDisabledChoiceTint;
                    if (dialogueDisabledTextColor.a > 0f)
                        label.color = dialogueDisabledTextColor;
                }
                b.onClick.AddListener(() => { HideChoices(); c.action?.Invoke(); });
            }
            ApplyDialogueVisibility();
        }

        void AddChoiceNumber(Transform parent, int index)
        {
            var go = new GameObject("Номер ответа", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Place(rt, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(27f, 0f), new Vector2(28f, 28f));
            var badge = go.GetComponent<Image>();
            badge.raycastTarget = false;
            badge.preserveAspect = true;

            var sprite = index == 0 ? dialogueNumberOneSprite : dialogueNumberTwoSprite;
            TextMeshProUGUI text = null;
            if (sprite != null)
            {
                badge.sprite = sprite;
                badge.color = Color.white;
            }
            else
            {
                badge.sprite = dialogueNumberBadgeSprite;
                badge.color = dialogueNumberBadgeSprite != null ? Color.white : Color.clear;
                text = MakeText(go.transform, "Цифра", 16f, TextAlignmentOptions.Center, dialogueNumberTint);
                ApplyFont(text);
                text.text = (index + 1).ToString();
                text.enableAutoSizing = true;
                text.fontSizeMin = 11f;
                text.fontSizeMax = 17f;
                text.rectTransform.anchorMin = Vector2.zero;
                text.rectTransform.anchorMax = Vector2.one;
                text.rectTransform.offsetMin = Vector2.zero;
                text.rectTransform.offsetMax = Vector2.zero;
            }
        }

        public void HideChoices()
        {
            choicesShown = false;
            foreach (Transform c in choicesRoot.transform) Destroy(c.gameObject);
            ApplyDialogueVisibility();
        }

        public void HideDialogue()
        {
            HideChoices();
            dialogueShown = false;
            collapsedByPlayer = false;
            ApplyDialogueVisibility();
        }

        /// <summary>поднять реплику поверх декоративных картинок (концовка «Долги»).</summary>
        public void BringDialogueToFront()
        {
            if (dialogueRoot != null) dialogueRoot.transform.SetAsLastSibling();
            if (choicesRoot != null && choicesRoot.activeSelf) choicesRoot.transform.SetAsLastSibling();
        }

        /// <summary>свернуть/развернуть диалог (игрок прячет его, чтобы не мешал смотреть).</summary>
        public void SetDialogueCollapsed(bool value, bool byPlayer = false)
        {
            collapsed = value;
            if (!collapsed) collapsedByPlayer = false;
            else if (byPlayer) collapsedByPlayer = true;
            if (!collapsed) line.maxVisibleCharacters = int.MaxValue;
            ApplyDialogueVisibility();
        }

        /// <summary>игрок сейчас перед покупателем (у окна). диалог виден только тут. null - всегда.</summary>
        public static Func<bool> NearCustomer;
        bool lastNear = true;

        bool Near => NearCustomer == null || NearCustomer();

        void ApplyDialogueVisibility()
        {
            bool near = Near;
            lastNear = near;
            bool showDialogue = dialogueShown && !collapsed && near;
            dialogueRoot.SetActive(showDialogue);
            if (dialogueOuterImage != null)
                dialogueOuterImage.gameObject.SetActive(showDialogue && dialogueOuterSprite != null);
            choicesRoot.SetActive(choicesShown && !collapsed && near);
            if (showDialogueButton != null)
                showDialogueButton.gameObject.SetActive((dialogueShown || choicesShown) && collapsed && collapsedByPlayer && near);
        }

        // ---------- карточка заказа ----------

        /// <summary>показать в углу экрана, что назвал клиент. null - спрятать.</summary>
        Button orderTab;
        bool orderCollapsed, orderHas;

        /// <summary>карточку заказа можно свернуть (кнопка «»» или Tab) - останется язычок «« Заказ».</summary>
        public void SetOrderCollapsed(bool value)
        {
            bool changed = value != orderCollapsed;
            orderCollapsed = value;
            if (orderAnim != null) StopCoroutine(orderAnim);
            if (!orderHas) { orderRoot.SetActive(false); orderTab.gameObject.SetActive(false); return; }
            if (!isActiveAndEnabled || !changed) { ShowOrderInstant(); return; }
            orderAnim = StartCoroutine(AnimateOrder(value));
        }

        Coroutine orderAnim;
        const float CardX = -16f, CardHiddenX = 360f, TabHiddenX = 180f;

        void ShowOrderInstant()
        {
            orderRoot.SetActive(!orderCollapsed);
            orderTab.gameObject.SetActive(orderCollapsed);
            SetX(orderRoot.transform, CardX);
            SetX(orderTab.transform, CardX);
        }

        static void SetX(Transform t, float x)
        {
            var rt = (RectTransform)t;
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }

        /// <summary>карточка уезжает вправо за край, язычок выезжает (и наоборот).</summary>
        IEnumerator AnimateOrder(bool collapse)
        {
            Transform outT = collapse ? orderRoot.transform : orderTab.transform;
            Transform inT = collapse ? orderTab.transform : orderRoot.transform;
            float outHidden = collapse ? CardHiddenX : TabHiddenX, inHidden = collapse ? TabHiddenX : CardHiddenX;
            if (outT.gameObject.activeSelf)
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.22f)
                {
                    SetX(outT, Mathf.Lerp(CardX, outHidden, t * t));
                    yield return null;
                }
            outT.gameObject.SetActive(false);
            SetX(outT, CardX);
            inT.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.32f)
            {
                float c = 1.4f, x = t - 1f;
                float k = 1f + (c + 1f) * x * x * x + c * x * x; // с лёгкой пружинкой
                SetX(inT, Mathf.LerpUnclamped(inHidden, CardX, k));
                yield return null;
            }
            SetX(inT, CardX);
            orderAnim = null;
        }

        IEnumerator SlideIn(Transform t)
        {
            for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / 0.35f)
            {
                float c = 1.4f, x = k - 1f;
                SetX(t, Mathf.LerpUnclamped(CardHiddenX, CardX, 1f + (c + 1f) * x * x * x + c * x * x));
                yield return null;
            }
            SetX(t, CardX);
            orderAnim = null;
        }

        public void ToggleOrder() => SetOrderCollapsed(!orderCollapsed);

        public void SetOrder(string title, string body)
        {
            bool show = !string.IsNullOrEmpty(body);
            bool appeared = show && !orderHas;
            orderHas = show;
            if (orderAnim != null) { StopCoroutine(orderAnim); orderAnim = null; }
            ShowOrderInstant();
            if (!show) { orderRoot.SetActive(false); orderTab.gameObject.SetActive(false); }
            else if (appeared && isActiveAndEnabled) { SetX(orderCollapsed ? orderTab.transform : orderRoot.transform, CardHiddenX); orderAnim = StartCoroutine(SlideIn(orderCollapsed ? orderTab.transform : orderRoot.transform)); }
            if (!show) return;
            orderTitle.text = title;
            orderBody.text = body;
        }

        // ---------- окно по центру ----------

        /// <summary>
        /// показать окно. byNod - закрывается кивком мыши (обучение), иначе - кнопкой.
        /// onClose вызывается после закрытия.
        /// </summary>
        public void ShowPanel(string title, string body, string footer, string buttonLabel, bool byNod, Action onClose)
        {
            panelTitle.text = title;
            panelBody.text = body;
            panelFooter.text = footer ?? "";
            panelByNod = byNod;
            panelAction = onClose;
            panelButton.gameObject.SetActive(!byNod && !string.IsNullOrEmpty(buttonLabel));
            if (!string.IsNullOrEmpty(buttonLabel)) panelButtonLabel.text = buttonLabel;
            panelRoot.SetActive(true);
            ResetNod();
        }

        /// <summary>поднять центральное окно поверх всего (например, поверх затемнения).</summary>
        /// <summary>заменить текст открытого центрального окна (например, набегающие цифры в чеке).</summary>
        public void SetPanelBody(string body) { if (panelBody != null) panelBody.text = body; }

        public void BringPanelToFront() { if (panelRoot != null) panelRoot.transform.SetAsLastSibling(); }

        public void ClosePanel()
        {
            if (!PanelOpen) return;
            panelRoot.SetActive(false);
            var a = panelAction;
            panelAction = null;
            a?.Invoke();
        }

        // ---------- кивок ----------

        float lastExtremeY, lastFlipTime;
        int dir, flips;

        void ResetNod()
        {
            lastExtremeY = MouseInput.Position.y;
            dir = 0; flips = 0; lastFlipTime = Time.unscaledTime;
        }

        static bool TabPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.tabKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        void Update()
        {
            if (Near != lastNear) ApplyDialogueVisibility();
            if (controlsHint != null)
            {
                bool show = showControlsHint &&
                            (hintInDialogs || !DialogueAvailable) &&
                            (hintInLetters || !MailboxUI.AnyOpen);
                if (controlsHint.gameObject.activeSelf != show) controlsHint.gameObject.SetActive(show);
            }
            if (orderHas && TabPressed()) ToggleOrder();
            if (!PanelOpen || !panelByNod) return;

            float y = MouseInput.Position.y;
            float amp = nodAmplitude * Screen.height;
            int newDir = 0;
            if (y > lastExtremeY + amp) newDir = 1;
            else if (y < lastExtremeY - amp) newDir = -1;

            if (newDir != 0)
            {
                if (Time.unscaledTime - lastFlipTime > nodWindow) flips = 0; // слишком медленно - сначала
                if (newDir != dir) { flips++; lastFlipTime = Time.unscaledTime; }
                dir = newDir;
                lastExtremeY = y;
            }
            else
            {
                // продолжаем движение в ту же сторону - сдвигаем крайнюю точку
                if (dir == 1 && y > lastExtremeY) lastExtremeY = y;
                if (dir == -1 && y < lastExtremeY) lastExtremeY = y;
            }

            // вверх-вниз (или вниз-вверх) - это два «рывка» в разные стороны; просим три для надёжности
            if (flips >= 3) ClosePanel();
        }
    }
}
