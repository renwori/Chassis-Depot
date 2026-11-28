using System;
using System.Collections.Generic;
using PostOffice.Controls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PostOffice.Game
{
    /// <summary>
    /// мелкие элементы интерфейса поверх игры: кнопка «Назад» (выйти из приближения)
    /// и всплывающее меню у курсора («Взаимодействовать / Взять»).
    /// </summary>
    public class HudControls : MonoBehaviour
    {
        public static HudControls Instance { get; private set; }

        GameObject backButton, menu;
        TextMeshProUGUI backLabel;
        RectTransform menuRect, canvasRect;
        readonly List<GameObject> menuItems = new List<GameObject>();
        int menuShownFrame;

        void Awake() => Instance = this;

        void Start()
        {
            var ui = GameUI.Instance != null ? GameUI.Instance : FindAnyObjectByType<GameUI>();
            if (ui == null) return;
            var root = ui.CanvasRoot;
            canvasRect = (RectTransform)root;

            var b = GameUI.MakeButton(root, "Назад", out backLabel);
            backLabel.fontSize = 20;
            GameUI.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(240, 46));
            b.onClick.AddListener(ClickZoom.ExitActive);
            backButton = b.gameObject;
            backButton.SetActive(false);

            menu = GameUI.MakePanel(root, "Меню", new Color(0.08f, 0.09f, 0.12f, 0.95f));
            menuRect = (RectTransform)menu.transform;
            menuRect.anchorMin = menuRect.anchorMax = Vector2.zero;
            menuRect.pivot = new Vector2(0f, 1f);
            var vl = menu.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(6, 6, 6, 6);
            vl.spacing = 4;
            vl.childControlWidth = true; vl.childControlHeight = true;
            vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            var fit = menu.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            menu.SetActive(false);

            // подпись у курсора (что под ним)
            tip = GameUI.MakeText(root, "Подсказка у курсора", 18, TextAlignmentOptions.BottomLeft, Color.white);
            tip.outlineWidth = 0.25f;
            tip.outlineColor = new Color32(0, 0, 0, 220);
            tip.textWrappingMode = TextWrappingModes.NoWrap;
            tipRect = tip.rectTransform;
            tipRect.anchorMin = tipRect.anchorMax = Vector2.zero;
            tipRect.pivot = new Vector2(0f, 0f);
            tipRect.sizeDelta = new Vector2(400, 30);
            tip.gameObject.SetActive(false);
            // Подписи у курсора отключены: остаётся только жёлтая подсветка объекта.
            DragController.HoverText = null;

            // задание - справа сверху
            task = GameUI.MakePanel(root, "Задание", new Color(0.1f, 0.14f, 0.2f, 0.85f));
            GameUI.Place((RectTransform)task.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -16), new Vector2(360, 56));
            taskText = GameUI.MakeText(task.transform, "Текст", 18, TextAlignmentOptions.MidlineLeft, Color.white);
            GameUI.Place(taskText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(336, 50));
            taskText.enableAutoSizing = true; taskText.fontSizeMin = 12; taskText.fontSizeMax = 18;
            task.GetComponent<Image>().raycastTarget = false; // не мешает кликам (кнопка «Выйти» на мониторе)
            task.SetActive(false);

            // затемнение экрана (конец смены)
            fade = GameUI.MakePanel(root, "Затемнение", new Color(0f, 0f, 0f, 0f));
            var fr = (RectTransform)fade.transform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            fade.GetComponent<Image>().raycastTarget = true;
            fade.SetActive(false);
            BuildCinema(root);
        }

        GameObject task, fade, barTop, barBottom;
        TextMeshProUGUI caption;
        float barsTarget, barsNow;
        Coroutine captionRoutine;

        void BuildCinema(Transform root)
        {
            barTop = MakeBar(root, "Полоса сверху", new Vector2(0.5f, 1f));
            barBottom = MakeBar(root, "Полоса снизу", new Vector2(0.5f, 0f));
            caption = GameUI.MakeText(root, "Титр", 46, TextAlignmentOptions.Center, Color.white);
            var cr = caption.rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.sizeDelta = new Vector2(1100, 120);
            cr.anchoredPosition = new Vector2(0, 40);
            caption.fontStyle = FontStyles.Bold;
            caption.outlineWidth = 0.2f;
            caption.outlineColor = new Color32(0, 0, 0, 200);
            caption.alpha = 0f;
        }

        static GameObject MakeBar(Transform root, string name, Vector2 anchor)
        {
            var g = GameUI.MakePanel(root, name, Color.black);
            var r = (RectTransform)g.transform;
            r.anchorMin = new Vector2(0f, anchor.y); r.anchorMax = new Vector2(1f, anchor.y);
            r.pivot = anchor;
            r.sizeDelta = new Vector2(0f, 0f);
            g.GetComponent<Image>().raycastTarget = false;
            return g;
        }

        /// <summary>киношные чёрные полосы сверху и снизу.</summary>
        public void SetCinematic(bool on)
        {
            barsTarget = on ? 1f : 0f;
            // стрелки навигации на время катсцены прячем
            if (navCanvas == null) { var nav = FindAnyObjectByType<CameraNavigator>(); if (nav != null && nav.leftButton != null) navCanvas = nav.leftButton.GetComponentInParent<Canvas>(); }
            if (navCanvas != null) navCanvas.enabled = !on;
        }

        Canvas navCanvas;

        /// <summary>крупный титр по центру: плавно появляется и исчезает.</summary>
        public void ShowCaption(string text, float seconds = 2.2f)
        {
            if (caption == null) return;
            if (captionRoutine != null) StopCoroutine(captionRoutine);
            captionRoutine = StartCoroutine(CaptionRoutine(text, seconds));
        }

        System.Collections.IEnumerator CaptionRoutine(string text, float seconds)
        {
            caption.text = text;
            caption.transform.SetAsLastSibling();
            var rt = caption.rectTransform;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
            {
                caption.alpha = t;
                rt.anchoredPosition = new Vector2(0, 40 - 20f * (1f - t));
                yield return null;
            }
            caption.alpha = 1f;
            yield return new WaitForSecondsRealtime(seconds);
            for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.6f) { caption.alpha = t; yield return null; }
            caption.alpha = 0f;
        }

        void LateUpdate()
        {
            if (barTop == null) return;
            barsNow = Mathf.MoveTowards(barsNow, barsTarget, Time.unscaledDeltaTime * 1.6f);
            float h = Mathf.SmoothStep(0f, 1f, barsNow) * 80f;
            ((RectTransform)barTop.transform).sizeDelta = new Vector2(0f, h);
            ((RectTransform)barBottom.transform).sizeDelta = new Vector2(0f, h);
            if (barsNow > 0f) { barTop.transform.SetAsLastSibling(); barBottom.transform.SetAsLastSibling(); }
        }
        TextMeshProUGUI taskText;

        /// <summary>задание справа сверху (null - спрятать).</summary>
        public void SetTask(string text)
        {
            if (task == null) return;
            string full = string.IsNullOrEmpty(text) ? null : "<color=#ffd166><b>Задание:</b></color> " + text;
            if (full == currentTask) return;
            currentTask = full;
            if (taskAnim != null) StopCoroutine(taskAnim);
            taskAnim = StartCoroutine(AnimateTask(full));
        }

        string currentTask;
        Coroutine taskAnim;

        /// <summary>старое задание уезжает вправо, новое въезжает с пружинкой и вспыхивает.</summary>
        System.Collections.IEnumerator AnimateTask(string full)
        {
            var rt = (RectTransform)task.transform;
            var img = task.GetComponent<Image>();
            Color baseCol = new Color(0.1f, 0.14f, 0.2f, 0.85f);
            if (task.activeSelf)
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.2f)
                {
                    rt.anchoredPosition = new Vector2(Mathf.Lerp(-16f, 400f, t * t), rt.anchoredPosition.y);
                    yield return null;
                }
            if (full == null) { task.SetActive(false); rt.anchoredPosition = new Vector2(-16f, rt.anchoredPosition.y); taskAnim = null; yield break; }
            taskText.text = full;
            task.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.4f)
            {
                float c = 1.4f, x = t - 1f;
                float k = 1f + (c + 1f) * x * x * x + c * x * x;
                rt.anchoredPosition = new Vector2(Mathf.LerpUnclamped(400f, -16f, k), rt.anchoredPosition.y);
                img.color = Color.Lerp(new Color(0.85f, 0.65f, 0.15f, 0.95f), baseCol, t);
                yield return null;
            }
            rt.anchoredPosition = new Vector2(-16f, rt.anchoredPosition.y);
            img.color = baseCol;
            taskAnim = null;
        }

        /// <summary>мгновенно закрыть экран чёрным (или снять его) без анимации.</summary>
        public void SetBlack(bool black)
        {
            if (fade == null) return;
            fade.SetActive(true);
            fade.transform.SetAsLastSibling();
            var img = fade.GetComponent<Image>();
            img.color = black ? Color.black : new Color(0f, 0f, 0f, 0f);
            if (!black) fade.SetActive(false);
        }

        /// <summary>плавно затемнить экран.</summary>
        public System.Collections.IEnumerator FadeOut(float seconds)
        {
            if (fade == null) yield break;
            fade.SetActive(true);
            fade.transform.SetAsLastSibling();
            var img = fade.GetComponent<Image>();
            float start = img.color.a;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, seconds))
            {
                img.color = new Color(0f, 0f, 0f, Mathf.Lerp(start, 1f, t));
                yield return null;
            }
            img.color = Color.black;
        }

        /// <summary>плавно вернуть экран из затемнения.</summary>
        public System.Collections.IEnumerator FadeIn(float seconds)
        {
            if (fade == null) yield break;
            fade.SetActive(true);
            fade.transform.SetAsLastSibling();
            var img = fade.GetComponent<Image>();
            img.color = Color.black;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, seconds))
            {
                img.color = new Color(0f, 0f, 0f, 1f - t);
                yield return null;
            }
            img.color = new Color(0f, 0f, 0f, 0f);
            fade.SetActive(false);
        }

        TextMeshProUGUI tip;
        RectTransform tipRect;

        void SetTip(string text)
        {
            if (tip == null) return;
            bool show = !string.IsNullOrEmpty(text) && !MenuOpen && !HudSuppressed;
            if (tip.gameObject.activeSelf != show) tip.gameObject.SetActive(show);
            if (!show) return;
            tip.text = text;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, MouseInput.Position, null, out Vector2 local);
            tipRect.anchoredPosition = local + canvasRect.rect.size * 0.5f + new Vector2(18, 14);
            tip.transform.SetAsLastSibling();
        }

        bool collapsedByZoom;
        /// <summary>не показывать игровой HUD (кнопка «Назад», подсказки) на начальном экране.</summary>
        public bool HudSuppressed { get; set; }
        /// <summary>Скрыть «Назад» на время первого чтения почты у ящика.</summary>
        public bool BackSuppressed { get; set; }

        void OnEnable() => ClickZoom.ActiveChanged += OnZoom;
        void OnDisable() => ClickZoom.ActiveChanged -= OnZoom;

        /// <summary>у стола и компьютера диалог сворачивается сам (не закрывает работу), при выходе - разворачивается.</summary>
        void OnZoom(ClickZoom z)
        {
            var ui = GameUI.Instance;
            if (ui == null) return;
            bool work = z != null && z.GetComponent<TapedBox>() == null && z.GetComponentInChildren<ComputerScreen>(true) != null || (z != null && z.displayName == "Рабочий стол");
            if (work && !ui.DialogueCollapsed) { ui.SetDialogueCollapsed(true); collapsedByZoom = true; }
            else if (z == null && collapsedByZoom) { ui.SetDialogueCollapsed(false); collapsedByZoom = false; }
        }

        void Update()
        {
            if (backButton != null)
            {
                var z = ClickZoom.Active;
                bool show = !HudSuppressed && !BackSuppressed && z != null && !z.locked && TapedBox.Active == null;
                if (backButton.activeSelf != show) backButton.SetActive(show);
                if (show) backLabel.text = "Назад  <size=75%>(ПКМ)</size>";
            }
            // клик мимо меню - закрыть. Именно новое нажатие, а не удержание ПКМ:
            // иначе меню, открытое правым кликом, закрывалось бы через пару кадров само.
            if (menu != null && menu.activeSelf && Time.frameCount > menuShownFrame + 1 &&
                (MouseInput.LeftPressedThisFrame || MouseInput.RightPressedThisFrame))
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(menuRect, MouseInput.Position, null)) HideMenu();
            }
        }

        public bool MenuOpen => menu != null && menu.activeSelf;

        CameraNavigator nav;
        bool menuCameraLocked;

        void LockCameraForMenu()
        {
            if (menuCameraLocked) return;
            if (nav == null) nav = FindAnyObjectByType<CameraNavigator>();
            if (nav == null) return;
            nav.HoldCurrentView();
            menuCameraLocked = true;
        }

        void UnlockCameraForMenu()
        {
            if (!menuCameraLocked) return;
            if (nav != null) nav.ReleaseCurrentView();
            menuCameraLocked = false;
        }

        /// <summary>показать меню у курсора.</summary>
        public void ShowMenu(IList<GameUI.Choice> items)
        {
            if (menu == null) return;
            foreach (var g in menuItems) Destroy(g);
            menuItems.Clear();
            foreach (var c in items)
            {
                var choice = c;
                var b = GameUI.MakeButton(menu.transform, choice.label, out var t);
                t.fontSize = 20;
                var le = b.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 42; le.preferredWidth = 240;
                b.onClick.AddListener(() => { HideMenu(); choice.action?.Invoke(); });
                menuItems.Add(b.gameObject);
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, MouseInput.Position, null, out Vector2 local);
            Vector2 canvasSize = canvasRect.rect.size;
            // высота меню: 42 на пункт + 4 между пунктами + 12 отступов
            float menuHeight = 46f * items.Count + 8f;
            const float menuWidth = 252f, margin = 8f;
            Vector2 pos = local + canvasSize * 0.5f + new Vector2(12, -4);
            // не даём меню уйти за край экрана, особенно если ПКМ была у нижней кромки
            pos.x = Mathf.Clamp(pos.x, margin, Mathf.Max(margin, canvasSize.x - menuWidth - margin));
            pos.y = Mathf.Clamp(pos.y, menuHeight + margin, Mathf.Max(menuHeight + margin, canvasSize.y - margin));
            menuRect.anchoredPosition = pos;
            menuRect.sizeDelta = new Vector2(menuWidth, menuHeight);
            menu.SetActive(true);
            menu.transform.SetAsLastSibling();
            menuShownFrame = Time.frameCount;
            LockCameraForMenu();
        }

        public void HideMenu()
        {
            if (menu != null) menu.SetActive(false);
            UnlockCameraForMenu();
        }
    }
}
