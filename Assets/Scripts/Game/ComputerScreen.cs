using System;
using System.Collections.Generic;
using PostOffice.Controls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PostOffice.Game
{
    /// <summary>
    /// экран компьютера (интерфейс прямо на мониторе). клик по монитору - камера подходит к экрану (ClickZoom),
    /// дальше всё мышью: рабочий стол и программы «Поиск посылки», «Печать наклеек», «Прайс-лист», «Почта».
    /// Интерфейс собирается из спрайтов Assets/Base и Assets/Start Menu (см. ComputerSprites).
    /// </summary>
    [ExecuteInEditMode]
    public class ComputerScreen : MonoBehaviour
    {
        /// <summary>поиск посылки по коду: текст результата или null. задаёт игра.</summary>
        public static Func<string, string> Lookup;
        /// <summary>список товаров для печати.</summary>
        public static List<string> Products = new List<string>();
        /// <summary>цена товара (руб.).</summary>
        public static Func<string, int> PriceOf;
        public const int CodeLength = 6;
        const string CodeChars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

        [Tooltip("приближение к экрану (по клику на монитор)")]
        public ClickZoom zoom;
        public StickerPrinter printer;
        [Tooltip("размер экрана (м)")]
        public Vector2 screenSize = new Vector2(0.52f, 0.30f);
        [Tooltip("сдвиг интерфейса от плоскости экрана к игроку (м)")]
        public float surfaceOffset = 0.0012f;
        [Tooltip("Автоматически выравнивать интерфейс по экрану при старте. " +
                 "Выключите, если раскладку интерфейса правите в сцене вручную: " +
                 "тогда позиция/масштаб корня сохраняются как в сцене.")]
        public bool autoAlignInterface;
        [Tooltip("стартовый экран («Выйти на смену») виден с первого кадра")]
        public bool startScreenOnLoad;
        [Tooltip("расстояние от камеры до экрана; 0.18 — интерфейс монитора занимает весь кадр")]
        public float monitorViewDistance = 0.19f;
        [Tooltip("FOV камеры у монитора")]
        public float monitorViewFov = 50f;

        // Макет всех экранов - 960x540, как в Assets/*/preview.
        const float W = 960f, H = 540f;
        const float TaskbarH = 38f;
        static readonly Color Ink = new Color(0.1f, 0.12f, 0.16f);
        static readonly Color ButtonFace = new Color(0.78f, 0.78f, 0.78f, 1f);
        static readonly Color ButtonFaceLight = new Color(0.88f, 0.88f, 0.88f, 1f);

        ComputerSprites skin;
        Canvas canvas;
        GraphicRaycaster raycaster;
        GameObject desktop, searchApp, printApp, priceApp, mailApp, picker, startScreen, exitButton, taskbar;
        Button mailIcon;
        Image mailBadge;
        TextMeshProUGUI codeText, resultText, productText, countryText, gramsText, printStatus, mailText, pickerTitle, shopHint, clockText;
        GameObject clockBg, clockCover;
        float nextClockUpdate;
        Transform pickerList;
        string code = "", grams = "", product = "";
        Country country = Country.None;
        bool shiftStarted;
        bool bound;
        static readonly HashSet<Button> wiredButtons = new HashSet<Button>();

        void Awake() { Instance = this; Mail.Clear(); }

        void OnEnable()
        {
            var existing = transform.Find("Интерфейс компьютера");
            bool created = false;
            if (Application.isPlaying)
            {
                // В Play Mode ничего не пересобираем: интерфейс уже лежит в сцене,
                // включая ручные правки. Только заново подключаем обработчики.
                if (existing != null) Bind();
                else { Build(); created = true; }
            }
            else if (existing == null)
            {
                Build();
                created = true;
            }

            // Ручную раскладку из сцены не трогаем: выравниваем только новый интерфейс
            // или если это явно включено флажком autoAlignInterface.
            if (created || autoAlignInterface) AlignInterfaceToScreen();
            else UpdateMonitorViewDistance();
        }

        /// <summary>
        /// пересчитать расстояние камеры до монитора, не меняя раскладку интерфейса.
        /// Нужно и при ручной раскладке: камера должна видеть экран целиком.
        /// </summary>
        void UpdateMonitorViewDistance()
        {
            monitorViewDistance = screenSize.y * 1.03f /
                (2f * Mathf.Tan(monitorViewFov * Mathf.Deg2Rad * 0.5f));
        }

        /// <summary>подогнать world-space интерфейс точно под активную область экрана.</summary>
        void AlignInterfaceToScreen()
        {
            var root = transform.Find("Интерфейс компьютера") as RectTransform;
            if (root == null) return;

            // Активная площадь экрана монитора (в сцене она 0.36 × 0.27,
            // а не 0.30 × 0.16875 — из-за этого сверху оставалась зелёная полоса).
            var screenCollider = zoom != null ? zoom.GetComponent<Collider>() : null;
            if (screenCollider != null)
            {
                var b = screenCollider.bounds;
                if (b.size.x > 0.05f && b.size.y > 0.05f)
                    screenSize = new Vector2(b.size.x, b.size.y);
            }

            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(W, H);
            root.localScale = new Vector3(screenSize.x / W, screenSize.y / H, screenSize.x / W);
            // Интерфейс должен лежать на самом экране, а не висеть в 3 мм от него
            // (иначе сбоку виден зазор). 1.2 мм хватает, чтобы не было z-fighting.
            root.localPosition = new Vector3(0f, 0f, Mathf.Clamp(surfaceOffset, 0.0005f, 0.0012f));

            // дистанция, при которой экран целиком влезает в кадр
            UpdateMonitorViewDistance();
        }

        [ContextMenu("Выровнять интерфейс по экрану")]
        void AlignFromMenu() => AlignInterfaceToScreen();

        public void EnterMonitorInstant()
        {
            if (zoom == null) return;
            UpdateMonitorViewDistance();
            if (zoom.cameraPose != null)
            {
                var screen = zoom.transform;
                Vector3 normal = screen.forward;
                Vector3 center = screen.position;
                var screenCollider = zoom.GetComponent<Collider>();
                if (screenCollider != null) center = screenCollider.bounds.center;
                var pose = zoom.cameraPose;
                pose.position = center + normal * monitorViewDistance;
                pose.rotation = Quaternion.LookRotation(-normal, screen.up);
                zoom.fieldOfView = monitorViewFov;
            }
            zoom.EnterInstant();
        }

        void Start()
        {
            bool created = false;
            var existing = transform.Find("Интерфейс компьютера");
            if (existing == null) { Build(); created = true; }
            else if (!Bind()) { Rebuild(); created = true; }

            // В Play Mode сохраняем раскладку, отредактированную в сцене:
            // принудительное выравнивание только для нового интерфейса/по флажку.
            if (created || autoAlignInterface) AlignInterfaceToScreen();
            else UpdateMonitorViewDistance();

            ShowDesktop();
            HideLegacyPrintApp();
            raycaster.enabled = false;
            if (startScreenOnLoad)
            {
                startScreen.SetActive(true);
                if (exitButton != null) exitButton.SetActive(false);
                raycaster.enabled = true;
            }
            ClickZoom.ActiveChanged += OnZoom;
        }

        void Rebuild()
        {
            var existing = transform.Find("Интерфейс компьютера");
            if (existing != null) DestroyImmediate(existing.gameObject);
            bound = false;
            Build();
        }

        [ContextMenu("Пересобрать интерфейс компьютера")]
        void RebuildFromMenu() => Rebuild();

        void OnDestroy() => ClickZoom.ActiveChanged -= OnZoom;

        void OnZoom(ClickZoom z)
        {
            bool on = z != null && z == zoom;
            raycaster.enabled = on;
            if (on) canvas.worldCamera = Camera.main;
        }

        // ---------- построение ----------

        Sprite Sp(string id) => skin != null ? skin.Get(id) : null;

        static void At(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        GameObject Img(Transform parent, string name, string spriteId, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = Sp(spriteId);
            img.color = img.sprite != null ? Color.white : new Color(0.55f, 0.58f, 0.62f, 1f);
            img.raycastTarget = false;
            img.type = Image.Type.Simple;
            At((RectTransform)go.transform, x, y, w, h);
            return go;
        }

        GameObject Panel(Transform parent, string name, Color color, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            At((RectTransform)go.transform, x, y, w, h);
            return go;
        }

        TextMeshProUGUI Txt(Transform parent, string name, float size, TextAlignmentOptions align, Color color,
                            float x, float y, float w, float h)
        {
            var t = GameUI.MakeText(parent, name, size, align, color);
            At(t.rectTransform, x, y, w, h);
            return t;
        }

        Button Btn(Transform parent, string name, string spriteId, float x, float y, float w, float h,
                   Action onClick, string fallbackLabel = null, float fallbackFont = 18f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            At((RectTransform)go.transform, x, y, w, h);

            var img = go.GetComponent<Image>();
            img.sprite = Sp(spriteId);
            var b = go.GetComponent<Button>();
            b.targetGraphic = img;

            if (img.sprite != null)
            {
                img.color = Color.white;
                b.transition = Selectable.Transition.SpriteSwap;
                b.spriteState = new SpriteState
                {
                    highlightedSprite = Sp(spriteId + "_hover") ?? img.sprite,
                    pressedSprite = Sp(spriteId + "_pressed") ?? img.sprite,
                    disabledSprite = Sp(spriteId + "_disabled") ?? img.sprite,
                    selectedSprite = img.sprite
                };
            }
            else
            {
                img.color = ButtonFace;
                b.transition = Selectable.Transition.ColorTint;
                if (!string.IsNullOrEmpty(fallbackLabel))
                {
                    var t = Txt(go.transform, "Текст", fallbackFont, TextAlignmentOptions.Center, Ink, 4, 2, w - 8, h - 4);
                    t.text = fallbackLabel;
                }
            }

            if (onClick != null)
            {
                b.onClick.AddListener(() => onClick());
                wiredButtons.Add(b);
            }
            return b;
        }

        TextMeshProUGUI Selector(Transform parent, string name, string spriteId, float x, float y, float w, float h,
                                 Action onClick, float font = 20f)
        {
            var b = Btn(parent, name, spriteId, x, y, w, h, onClick);
            // Спрайты селекторов содержат запечённый текст «Выберите ...». Закрываем его
            // подложкой и рисуем выбранное значение обычным текстом.
            var cover = Panel(b.transform, "Подложка", ButtonFace, 4f, 3f, w - 8f, h - 6f);
            cover.GetComponent<Image>().raycastTarget = false;
            var t = Txt(b.transform, "Текст", font, TextAlignmentOptions.Center, Ink, 0f, 0f, w, h);
            t.raycastTarget = false;
            return t;
        }

        void Build()
        {
            skin = Resources.Load<ComputerSprites>("ComputerSprites");

            var cgo = new GameObject("Интерфейс компьютера", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            cgo.transform.localPosition = new Vector3(0f, 0f, surfaceOffset);
            cgo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            var rt = (RectTransform)cgo.transform;
            rt.sizeDelta = new Vector2(W, H);
            float s = screenSize.x / W;
            rt.localScale = new Vector3(s, screenSize.y / H, s);
            raycaster = cgo.AddComponent<GraphicRaycaster>();

            desktop = new GameObject("Рабочий стол", typeof(RectTransform));
            desktop.transform.SetParent(cgo.transform, false);
            At((RectTransform)desktop.transform, 0f, 0f, W, H);
            BuildDesktop(desktop.transform);

            BuildStartScreen(cgo.transform);
            BuildTaskbar(cgo.transform);

            searchApp = AppRoot(cgo.transform, "Поиск посылки", "buyer");
            BuildSearch(searchApp.transform);

            printApp = AppRoot(cgo.transform, "Печать наклеек", "printer");
            BuildPrint(printApp.transform);

            mailApp = AppRoot(cgo.transform, "Почта", "mail");
            BuildMail(mailApp.transform);

            priceApp = AppRoot(cgo.transform, "Прайс-лист", "price_list");
            BuildPrice(priceApp.transform);

            BuildPicker(cgo.transform);

            desktop.SetActive(true);
            searchApp.SetActive(false);
            printApp.SetActive(false);
            mailApp.SetActive(false);
            priceApp.SetActive(false);
            picker.SetActive(false);
            startScreen.SetActive(false);
            HideLegacyPrintApp();
            bound = true;
        }

        /// <summary>
        /// Старое приложение «Печать наклеек» заменено станцией маркировки (MarkingStation).
        /// Прячем иконку и само окно, чтобы игрок не пользовался устаревшим принтером.
        /// </summary>
        void HideLegacyPrintApp()
        {
            if (desktop != null)
            {
                var icon = desktop.transform.Find("Печать наклеек");
                if (icon != null) icon.gameObject.SetActive(false);
            }
            if (printApp != null) printApp.SetActive(false);
        }

        /// <summary>
        /// Подключает обработчики к уже существующему интерфейсу из сцены, ничего не пересобирая.
        /// Нужно, чтобы ручные правки объектов (спрайты, позиции, размеры) не сбрасывались в Play Mode.
        /// </summary>
        bool Bind()
        {
            if (bound) return true;

            var root = transform.Find("Интерфейс компьютера");
            if (root == null) return false;

            canvas = root.GetComponent<Canvas>();
            raycaster = root.GetComponent<GraphicRaycaster>();
            if (canvas == null || raycaster == null) return false;
            canvas.worldCamera = Camera.main;

            wiredButtons.RemoveWhere(b => b == null);

            desktop = root.Find("Рабочий стол")?.gameObject;
            startScreen = root.Find("Стартовый экран")?.gameObject;
            taskbar = root.Find("Панель задач")?.gameObject;
            if (Application.isPlaying) CreateClock();
            searchApp = root.Find("Поиск посылки")?.gameObject;
            printApp = root.Find("Печать наклеек")?.gameObject;
            mailApp = root.Find("Почта")?.gameObject;
            priceApp = root.Find("Прайс-лист")?.gameObject;
            picker = root.Find("Выбор")?.gameObject;

            if (desktop == null || startScreen == null || searchApp == null || printApp == null ||
                mailApp == null || priceApp == null || picker == null)
                return false;

            codeText = TextIn(searchApp.transform, "Код/Текст");
            resultText = TextIn(searchApp.transform, "Текст результата");
            productText = TextIn(printApp.transform, "Кнопка: Товар/Текст");
            countryText = TextIn(printApp.transform, "Кнопка: Страна/Текст");
            gramsText = TextIn(printApp.transform, "Поле веса/Текст");
            printStatus = TextIn(printApp.transform, "Статус");
            mailText = TextIn(mailApp.transform, "Текст письма");
            pickerTitle = TextIn(picker.transform, "Рамка/Заголовок");
            shopHint = TextIn(startScreen.transform, "Окно/Магазин скоро откроется");
            pickerList = picker.transform.Find("Рамка/Варианты");
            mailList = mailApp.transform.Find("Список писем");
            var badge = desktop.transform.Find("Почта/Непрочитанные");
            mailBadge = badge != null ? badge.GetComponent<Image>() : null;

            if (codeText == null || resultText == null || productText == null || countryText == null ||
                gramsText == null || printStatus == null || mailText == null || pickerTitle == null ||
                pickerList == null || mailList == null)
                return false;

            Wire(desktop.transform, "Поиск посылки", () => Open(searchApp));
            Wire(desktop.transform, "Печать наклеек", () => Open(printApp));
            Wire(desktop.transform, "Почта", () => { Open(mailApp); ShowMailList(); });
            Wire(desktop.transform, "Прайс-лист", () => Open(priceApp));
            Wire(taskbar.transform, "Пуск", ShowMenu);

            var win = startScreen.transform.Find("Окно");
            if (win != null)
            {
                Wire(win, "Выйти на смену", StartShift);
                Wire(win, "Магазин", ShowShopHint);
                Wire(win, "Выйти на выходной", QuitGame);
            }

            Wire(searchApp.transform, "Кнопка: Закрыть", ShowDesktop);
            Wire(printApp.transform, "Кнопка: Закрыть", ShowDesktop);
            Wire(mailApp.transform, "Кнопка: Закрыть", ShowDesktop);
            Wire(priceApp.transform, "Кнопка: Закрыть", ShowDesktop);

            const string chars = "0123456789QWERTYUIOPASDFGHJKLZXCVBNM";
            foreach (char ch in chars)
            {
                string c = ch.ToString();
                Wire(searchApp.transform, "Кнопка: " + c, () => TypeCode(c));
            }
            Wire(searchApp.transform, "Кнопка: Стереть", EraseCode);
            Wire(searchApp.transform, "Кнопка: Найти  (Enter)", Find);

            Wire(printApp.transform, "Кнопка: Распечатать", Print);
            Wire(printApp.transform, "Кнопка: Страна", ShowPickerCountry);
            Wire(printApp.transform, "Кнопка: Товар", () =>
                ShowPicker("Товар", Products, v => { product = v; RefreshPrint(); }));
            for (int i = 0; i <= 9; i++)
            {
                string d = i.ToString();
                Wire(printApp.transform, "Кнопка: " + d, () => TypeGrams(d));
            }
            Wire(printApp.transform, "Кнопка: Стереть", () =>
            {
                if (grams.Length > 0) grams = grams.Substring(0, grams.Length - 1);
                RefreshPrint();
            });

            Wire(mailApp.transform, "Входящие", ShowMailList);

            var frame = picker.transform.Find("Рамка");
            if (frame != null) Wire(frame, "Отмена", () => picker.SetActive(false));

            RefreshMailIcon();
            RefreshPrint();
            ShowCode();
            bound = true;
            return true;
        }

        static TextMeshProUGUI TextIn(Transform parent, string path)
        {
            var t = parent != null ? parent.Find(path) : null;
            return t != null ? t.GetComponent<TextMeshProUGUI>() : null;
        }

        void Wire(Transform parent, string name, Action action)
        {
            var t = parent != null ? parent.Find(name) : null;
            var b = t != null ? t.GetComponent<Button>() : null;
            if (b == null || action == null) return;
            if (wiredButtons.Add(b)) b.onClick.AddListener(() => action());
        }

        void BuildDesktop(Transform root)
        {
            Img(root, "Обои", "Base/desktop/background", 0f, 0f, W, H);
            Img(root, "Тень монитора", "Base/desktop/wallpaper_shadow", 560f, 112f, 337f, 287f);
            Img(root, "Логотип", "Base/desktop/wallpaper_logo", 568f, 120f, 321f, 271f);

            DesktopIcon(root, "Поиск посылки", "Base/desktop/icon_buyer", "Base/desktop/label_buyer", 22f,
                         () => Open(searchApp));
            DesktopIcon(root, "Печать наклеек", "Base/desktop/icon_buyer_found", "Base/desktop/label_buyer_found", 258f,
                         () => Open(printApp));
            mailIcon = DesktopIcon(root, "Почта", "Base/desktop/icon_printer", "Base/desktop/label_printer", 494f,
                         () => { Open(mailApp); ShowMailList(); }, true);
            DesktopIcon(root, "Прайс-лист", "Base/desktop/icon_price_list", "Base/desktop/label_price_list", 700f,
                         () => Open(priceApp));
        }

        Button DesktopIcon(Transform parent, string name, string iconId, string labelId, float x, Action onClick, bool badge = false)
        {
            var b = Btn(parent, name, null, x, 40f, 148f, 106f, onClick);
            var img = b.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0f);
            b.transition = Selectable.Transition.None;

            Img(b.transform, "Иконка", iconId, 40f, 4f, 67f, 61f);
            Img(b.transform, "Подпись", labelId, 0f, 76f, 148f, 28f);
            if (badge)
            {
                mailBadge = Img(b.transform, "Непрочитанные", "Base/desktop/unread_badge", 96f, 0f, 16f, 16f)
                    .GetComponent<Image>();
                mailBadge.gameObject.SetActive(false);
            }
            return b;
        }

        void BuildTaskbar(Transform root)
        {
            taskbar = new GameObject("Панель задач", typeof(RectTransform));
            taskbar.transform.SetParent(root, false);
            At((RectTransform)taskbar.transform, 0f, H - TaskbarH, W, TaskbarH);
            Img(taskbar.transform, "Фон панели", "Base/desktop/taskbar", 0f, 0f, W, TaskbarH);
            Btn(taskbar.transform, "Пуск", "Base/desktop/start_button", 6f, 5f, 107f, 27f, ShowMenu, "Меню", 16f);
        }

        GameObject AppRoot(Transform parent, string name, string folder)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            At((RectTransform)root.transform, 0f, 0f, W, H);

            Img(root.transform, "Обои", "Base/" + folder + "/background", 0f, 0f, W, H);
            Img(root.transform, "Окно", "Base/" + folder + "/chrome", 24f, 18f, 912f, 504f);
            var close = Btn(root.transform, "Закрыть", "Base/" + folder + "/close", 792f, 32f, 128f, 36f,
                            ShowDesktop, "Закрыть", 16f);
            close.name = "Кнопка: Закрыть";
            return root;
        }

        void BuildStartScreen(Transform root)
        {
            startScreen = new GameObject("Стартовый экран", typeof(RectTransform));
            startScreen.transform.SetParent(root, false);
            At((RectTransform)startScreen.transform, 0f, 0f, W, H);

            Img(startScreen.transform, "Обои", "Start Menu/start_menu/background", 0f, 0f, W, H);
            var win = Img(startScreen.transform, "Окно", "Start Menu/start_menu/window", 57f, 86f, 544f, 369f);

            Btn(win.transform, "Выйти на смену", "Start Menu/start_menu/start_shift", 95f, 174f, 364f, 40f,
                StartShift, "Выйти на смену", 18f);
            Btn(win.transform, "Магазин", "Start Menu/start_menu/shop", 95f, 229f, 364f, 40f,
                ShowShopHint, "Магазин", 18f);
            Btn(win.transform, "Выйти на выходной", "Start Menu/start_menu/take_day_off", 95f, 279f, 364f, 40f,
                QuitGame, "Выйти на выходной", 18f);

            shopHint = Txt(win.transform, "Магазин скоро откроется", 14f, TextAlignmentOptions.Center,
                           new Color(0.55f, 0.12f, 0.12f), 95f, 321f, 364f, 20f);
            shopHint.text = "Магазин скоро откроется";
            shopHint.gameObject.SetActive(false);
        }

        void ShowShopHint()
        {
            if (shopHint != null) shopHint.gameObject.SetActive(true);
        }

        void BuildSearch(Transform w)
        {
            Img(w, "Заголовок", "Base/buyer/search_caption", 48f, 96f, 534f, 30f);

            var field = Panel(w, "Код", Color.white, 48f, 130f, 532f, 64f);
            var outline = field.AddComponent<Outline>();
            outline.effectColor = new Color(0.35f, 0.35f, 0.35f, 0.7f);
            outline.effectDistance = new Vector2(2f, -2f);
            codeText = Txt(field.transform, "Текст", 40f, TextAlignmentOptions.Center, Ink, 0f, 0f, 532f, 64f);
            codeText.characterSpacing = 20f;

            string[] rows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
            for (int r = 0; r < rows.Length; r++)
            {
                for (int i = 0; i < rows[r].Length; i++)
                {
                    string ch = rows[r][i].ToString();
                    Btn(w, "Кнопка: " + ch, "Base/buyer/key_" + ch, 48f + i * 53f, 207f + r * 48f, 48f, 43f,
                        () => TypeCode(ch), ch, 22f);
                }
            }

            Btn(w, "Кнопка: Стереть", "Base/buyer/erase", 373f, 351f, 102f, 43f, EraseCode, "Стереть", 16f);
            Btn(w, "Кнопка: Найти  (Enter)", "Base/buyer/search", 486f, 351f, 102f, 43f, Find, "Найти", 18f);

            Img(w, "Результат", "Base/buyer/result_panel", 602f, 130f, 316f, 315f);
            resultText = Txt(w, "Текст результата", 21f, TextAlignmentOptions.TopLeft, Ink, 618f, 146f, 284f, 283f);
            resultText.enableAutoSizing = true;
            resultText.fontSizeMin = 12f;
            resultText.fontSizeMax = 21f;

            ShowCode();
            resultText.text = "Наберите код заказа, который назвал покупатель, и нажмите «Найти».";
        }

        void BuildPrint(Transform w)
        {
            Img(w, "Заголовок", "Base/printer/print_caption", 48f, 96f, 511f, 38f);
            Btn(w, "Кнопка: Распечатать", "Base/printer/print", 740f, 96f, 180f, 38f, Print, "Распечатать", 20f);

            Img(w, "Панель наклейки", "Base/printer/label_panel", 48f, 146f, 512f, 282f);
            Img(w, "Подписи полей", "Base/printer/form_labels", 68f, 150f, 470f, 199f);

            countryText = Selector(w, "Кнопка: Страна", "Base/printer/select_country", 68f, 230f, 474f, 42f,
                                   () => ShowPickerCountry(), 20f);
            productText = Selector(w, "Кнопка: Товар", "Base/printer/select_contents", 68f, 320f, 474f, 42f,
                                   () => ShowPicker("Товар", Products, v => { product = v; RefreshPrint(); }), 20f);

            Img(w, "Панель веса", "Base/printer/weight_panel", 590f, 146f, 346f, 282f);
            Img(w, "Вес", "Base/printer/weight_label", 604f, 158f, 308f, 28f);
            var gf = Img(w, "Поле веса", "Base/printer/weight_field", 604f, 190f, 308f, 43f);
            gramsText = Txt(gf.transform, "Текст", 26f, TextAlignmentOptions.Center, Ink, 0f, 0f, 308f, 43f);

            for (int i = 1; i <= 9; i++)
            {
                string k = i.ToString();
                int col = (i - 1) % 3, row = (i - 1) / 3;
                Btn(w, "Кнопка: " + k, "Base/printer/weight_key_" + k, 604f + col * 105f, 248f + row * 42f,
                    100f, 36f, () => TypeGrams(k), k, 22f);
            }
            Btn(w, "Кнопка: 0", "Base/printer/weight_key_0", 604f, 374f, 100f, 36f, () => TypeGrams("0"), "0", 22f);
            Btn(w, "Кнопка: Стереть", "Base/printer/weight_erase", 709f, 374f, 204f, 36f,
                () => { if (grams.Length > 0) grams = grams.Substring(0, grams.Length - 1); RefreshPrint(); }, "Стереть", 16f);

            printStatus = Txt(w, "Статус", 18f, TextAlignmentOptions.TopLeft, Ink, 68f, 432f, 512f, 60f);
            RefreshPrint();
        }

        void BuildMail(Transform w)
        {
            Img(w, "Панель папок", "Base/mail/folders_panel", 44f, 96f, 164f, 375f);
            Btn(w, "Входящие", "Base/mail/inbox", 54f, 106f, 144f, 38f, ShowMailList, "Входящие", 16f);

            var listGo = new GameObject("Список писем", typeof(RectTransform));
            listGo.transform.SetParent(w, false);
            At((RectTransform)listGo.transform, 54f, 152f, 144f, 309f);
            var vl = listGo.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 6f;
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandHeight = false;
            vl.padding = new RectOffset(0, 0, 0, 0);
            mailList = listGo.transform;

            Img(w, "Панель письма", "Base/mail/reading_panel", 218f, 96f, 698f, 375f);
            mailText = Txt(w, "Текст письма", 15f, TextAlignmentOptions.TopLeft, Ink, 238f, 116f, 658f, 340f);
            mailText.enableAutoSizing = true;
            mailText.fontSizeMin = 10f;
            mailText.fontSizeMax = 15f;
        }

        void BuildPrice(Transform w)
        {
            Img(w, "Панель", "Base/price_list/price_panel", 44f, 78f, 872f, 376f);
            Img(w, "Заголовок", "Base/price_list/price_heading", 65f, 96f, 830f, 45f);

            for (int i = 1; i <= 14; i++)
            {
                int index = i - 1;
                bool right = index >= 7;
                int row = right ? index - 7 : index;
                float productX = right ? 478f : 65f;
                float priceX = right ? 760f : 340f;
                float y = 178f + row * 35f;
                string n = i.ToString("00");
                Img(w, "Товар " + n, "Base/price_list/product_" + n, productX, y, 302f, 33f);
                Img(w, "Цена " + n, "Base/price_list/price_" + n, priceX, y, 100f, 33f);
            }
        }

        void BuildPicker(Transform root)
        {
            picker = new GameObject("Выбор", typeof(RectTransform));
            picker.transform.SetParent(root, false);
            At((RectTransform)picker.transform, 0f, 0f, W, H);
            Img(picker.transform, "Затемнение", "Base/printer_contents/dialog_backdrop", 0f, 0f, W, H);

            var frame = Img(picker.transform, "Рамка", "Base/printer_contents/dialog_frame", 274f, 143f, 412f, 253f);

            // Заголовок кадра запечён под «Выберите содержимое». Закрываем его синей
            // полосой и рисуем нужный заголовок текстом.
            Panel(frame.transform, "Полоса заголовка", new Color(0.0f, 0.23f, 0.55f, 1f), 8f, 5f, 396f, 32f);
            pickerTitle = Txt(frame.transform, "Заголовок", 20f, TextAlignmentOptions.Left, Color.white, 18f, 8f, 300f, 26f);

            Btn(frame.transform, "Отмена", "Base/printer_contents/cancel", 300f, 7f, 100f, 30f,
                () => picker.SetActive(false), "Отмена", 14f);

            var list = new GameObject("Варианты", typeof(RectTransform));
            list.transform.SetParent(frame.transform, false);
            At((RectTransform)list.transform, 12f, 44f, 388f, 198f);
            var vl = list.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 5f;
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandHeight = false;
            pickerList = list.transform;
            picker.SetActive(false);
        }

        // ---------- навигация ----------

        void ShowMenu()
        {
            // «Пуск» всегда возвращает на рабочий стол, а не поверх открытого приложения
            ShowDesktop();
            startScreen.SetActive(true);
            if (shopHint != null) shopHint.gameObject.SetActive(false);
            raycaster.enabled = true;
            canvas.worldCamera = Camera.main;
        }

        void StartShift()
        {
            if (zoom != null) zoom.locked = false;
            startScreen.SetActive(false);
            ShowDesktop();
            if (exitButton != null) exitButton.SetActive(true);
            // рабочий стол должен быть кликабельным сразу: камера стоит у монитора
            raycaster.enabled = true;
            canvas.worldCamera = Camera.main;
            var cb = onShiftStart;
            onShiftStart = null;
            if (cb != null)
            {
                shiftStarted = true;
                cb();
            }
            else if (!shiftStarted)
            {
                // нажали раньше, чем игра успела подписаться
                shiftRequested = true;
            }
        }

        void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void CreateClock()
        {
            if (taskbar == null) return;

            // На спрайте панели задач справа запечён статичный циферблат 09:00.
            // Часы ставим на его место, но чуть выше панели, чтобы нижняя рамка
            // монитора их не перекрывала. Вложенный Canvas с overrideSorting
            // держит часы поверх окон приложений.
            var panel = taskbar.transform.Find("Фон панели") as RectTransform;
            if (panel == null) panel = taskbar.transform as RectTransform;
            var panelImage = panel != null ? panel.GetComponent<Image>() : null;

            float sx = 1f, sy = 1f;
            if (panelImage != null && panelImage.sprite != null && panelImage.sprite.texture != null)
            {
                if (panel.rect.width > 1f) sx = panel.rect.width / panelImage.sprite.texture.width;
                if (panel.rect.height > 1f) sy = panel.rect.height / panelImage.sprite.texture.height;
            }

            // Координаты запечённого циферблата в текстуре панели задач (960x38).
            // Делаем такие же цвета, как у панели: рамка 128, фон 192, чёрный текст.
            const float texX = 854f, texY = 5f, texW = 100f, texH = 27f;
            float w = texW * sx;
            float h = texH * sy;
            float x = texX * sx;
            float y = texY * sy;

            if (clockCover == null) clockCover = FindChildRecursive(taskbar.transform, "ClockCover")?.gameObject;
            if (clockCover == null)
            {
                clockCover = Panel(panel, "ClockCover", new Color32(128, 128, 128, 255), x, y, w, h);
                var coverImage = clockCover.GetComponent<Image>();
                if (coverImage != null) coverImage.raycastTarget = false;
            }
            else
            {
                clockCover.transform.SetParent(panel, false);
                At((RectTransform)clockCover.transform, x, y, w, h);
            }

            float innerX = x + 1f, innerY = y + 1f, innerW = Mathf.Max(1f, w - 2f), innerH = Mathf.Max(1f, h - 2f);
            if (clockBg == null) clockBg = FindChildRecursive(taskbar.transform, "Часы фон")?.gameObject;
            if (clockBg == null)
                clockBg = Panel(panel, "Часы фон", new Color32(192, 192, 192, 255), innerX, innerY, innerW, innerH);
            else
            {
                clockBg.transform.SetParent(panel, false);
                At((RectTransform)clockBg.transform, innerX, innerY, innerW, innerH);
            }
            var clockCanvas = clockBg.GetComponent<Canvas>();
            if (clockCanvas == null) clockCanvas = clockBg.AddComponent<Canvas>();
            clockCanvas.overrideSorting = true;
            clockCanvas.sortingOrder = 100;
            var bgImage = clockBg.GetComponent<Image>();
            if (bgImage != null) { bgImage.color = new Color32(192, 192, 192, 255); bgImage.raycastTarget = false; }

            if (clockText == null)
            {
                foreach (var t in taskbar.GetComponentsInChildren<TextMeshProUGUI>(true))
                    if (t.name == "Часы") { clockText = t; break; }
            }
            if (clockText == null)
                clockText = Txt(clockBg.transform, "Часы", 15f, TextAlignmentOptions.Center, Color.black, 0f, 0f, innerW, innerH);
            else
                clockText.transform.SetParent(clockBg.transform, false);

            var rt = clockText.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            clockText.color = Color.black;
            clockText.fontStyle = FontStyles.Normal;
            clockText.enableAutoSizing = true;
            clockText.fontSizeMin = 9f;
            clockText.fontSizeMax = 15f;
            clockText.outlineWidth = 0f;
            clockText.raycastTarget = false;
            clockText.text = DateTime.Now.ToString("HH:mm");
            nextClockUpdate = 0f;

            // Порядок: сначала заглушка статичного 09:00, затем живые часы.
            clockCover.transform.SetAsLastSibling();
            clockBg.transform.SetAsLastSibling();

            SetClockVisible(desktop == null || desktop.activeSelf);
        }

        /// <summary>
        /// Часы нужны на рабочем столе/стартовом экране. В открытых приложениях
        /// («Поиск посылки», «Почта», «Прайс-лист») время не показываем, но
        /// заглушка статичного 09:00 остаётся, чтобы из панели задач не торчал
        /// запечённый циферблат.
        /// </summary>
        void SetClockVisible(bool visible)
        {
            if (clockBg != null) clockBg.SetActive(visible);
            if (clockText != null) clockText.gameObject.SetActive(visible);
            if (clockCover != null)
            {
                var img = clockCover.GetComponent<Image>();
                if (img != null) img.color = visible
                    ? new Color32(128, 128, 128, 255)
                    : new Color32(192, 192, 192, 255);
            }
        }

        static Transform FindChildRecursive(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var found = FindChildRecursive(child, name);
                if (found != null) return found;
            }
            return null;
        }

        void ShowDesktop()
        {
            startScreen.SetActive(false);
            desktop.SetActive(true);
            searchApp.SetActive(false);
            printApp.SetActive(false);
            priceApp.SetActive(false);
            mailApp.SetActive(false);
            picker.SetActive(false);
            SetClockVisible(true);
            RefreshMailIcon();
        }

        void Open(GameObject app)
        {
            startScreen.SetActive(false);
            desktop.SetActive(false);
            searchApp.SetActive(app == searchApp);
            printApp.SetActive(app == printApp);
            priceApp.SetActive(app == priceApp);
            mailApp.SetActive(app == mailApp);
            picker.SetActive(false);
            SetClockVisible(false);
        }

        void ShowPickerCountry()
        {
            var names = new List<string>();
            foreach (var c in GameText.AllCountries) names.Add(GameText.CountryName(c) + " (" + GameText.CountryLatin(c) + ")");
            ShowPicker("Страна", names, v =>
            {
                int i = names.IndexOf(v);
                country = i >= 0 ? GameText.AllCountries[i] : Country.None;
                RefreshPrint();
            });
        }

        Sprite OptionSprite(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            if (value.StartsWith("Корпуса")) return Sp("Base/printer_contents/cases_glass");
            if (value.StartsWith("Аккумуляторы")) return Sp("Base/printer_contents/batteries_chargers");
            if (value.StartsWith("Платы")) return Sp("Base/printer_contents/boards_memory");
            if (value.StartsWith("Модули")) return Sp("Base/printer_contents/modules");
            if (value.StartsWith("Вольт-Кремния")) return Sp("Base/printer_country/nordvik");
            if (value.StartsWith("Фокалис")) return Sp("Base/printer_country/solveira");
            if (value.StartsWith("Люминея")) return Sp("Base/printer_country/tamiran");
            return null;
        }

        void ShowPicker(string title, List<string> options, Action<string> chosen)
        {
            pickerTitle.text = title;
            foreach (Transform c in pickerList) Destroy(c.gameObject);
            foreach (var o in options)
            {
                string v = o;
                var sprite = OptionSprite(v);
                Button b;
                if (sprite != null)
                {
                    var go = new GameObject("Кнопка: " + v, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                    go.transform.SetParent(pickerList, false);
                    ((RectTransform)go.transform).sizeDelta = new Vector2(388f, 37f);
                    var img = go.GetComponent<Image>();
                    img.sprite = sprite;
                    var btn = go.GetComponent<Button>();
                    btn.targetGraphic = img;
                    btn.transition = Selectable.Transition.ColorTint;
                    btn.onClick.AddListener(() => { chosen(v); picker.SetActive(false); });
                    b = btn;
                }
                else
                {
                    b = Btn(pickerList, "Кнопка: " + v, null, 0f, 0f, 388f, 37f,
                            () => { chosen(v); picker.SetActive(false); }, v, 18f);
                    ((RectTransform)b.transform).sizeDelta = new Vector2(388f, 37f);
                }
            }
            picker.SetActive(true);
            picker.transform.SetAsLastSibling();
        }

        // ---------- почта ----------

        public class MailMessage
        {
            public string from, subject, body;
            public bool read;
        }

        /// <summary>все письма (новые - в начале).</summary>
        public static readonly List<MailMessage> Mail = new List<MailMessage>();
        /// <summary>пришло письмо.</summary>
        public static event Action<MailMessage> MailArrived;
        /// <summary>письмо открыли.</summary>
        public static event Action<MailMessage> MailOpened;
        public static ComputerScreen Instance { get; private set; }

        public static MailMessage SendMail(string from, string subject, string body)
        {
            var m = new MailMessage { from = from, subject = subject, body = body };
            Mail.Insert(0, m);
            MailArrived?.Invoke(m);
            if (Instance != null) Instance.RefreshMailIcon();
            return m;
        }

        public static int Unread { get { int n = 0; foreach (var m in Mail) if (!m.read) n++; return n; } }

        Transform mailList;

        void ShowMailList()
        {
            foreach (Transform c in mailList) Destroy(c.gameObject);
            if (Mail.Count == 0) { mailText.text = "<color=#888>Писем нет.</color>"; return; }
            foreach (var m in Mail)
            {
                var msg = m;
                var b = Btn(mailList, "Письмо: " + msg.subject, null, 0f, 0f, 144f, 54f,
                            () => OpenMail(msg), null, 12f);
                ((RectTransform)b.transform).sizeDelta = new Vector2(144f, 54f);
                b.GetComponent<Image>().color = msg.read ? new Color(0.85f, 0.87f, 0.9f) : new Color(1f, 0.93f, 0.7f);
                var t = Txt(b.transform, "Текст", 12f, TextAlignmentOptions.Left, Ink, 4f, 2f, 136f, 50f);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.overflowMode = TextOverflowModes.Ellipsis;
                t.text = (msg.read ? "" : "<b>• </b>") + "<b>" + msg.subject + "</b>\n<size=85%>" + msg.from + "</size>";
            }
            OpenMail(Mail[0]);
        }

        void OpenMail(MailMessage m)
        {
            bool first = !m.read;
            m.read = true;
            mailText.text = "<b>" + m.subject + "</b>\n<size=85%><color=#666>От: " + m.from + "</color></size>\n\n" + m.body;
            if (first)
            {
                MailOpened?.Invoke(m);
                foreach (Transform c in mailList) Destroy(c.gameObject);
                foreach (var x in Mail)
                {
                    var msg = x;
                    var b = Btn(mailList, "Письмо: " + msg.subject, null, 0f, 0f, 144f, 54f,
                                () => OpenMail(msg), null, 12f);
                    ((RectTransform)b.transform).sizeDelta = new Vector2(144f, 54f);
                    b.GetComponent<Image>().color = msg.read ? new Color(0.85f, 0.87f, 0.9f) : new Color(1f, 0.93f, 0.7f);
                    var t = Txt(b.transform, "Текст", 12f, TextAlignmentOptions.Left, Ink, 4f, 2f, 136f, 50f);
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.overflowMode = TextOverflowModes.Ellipsis;
                    t.text = (msg.read ? "" : "<b>• </b>") + "<b>" + msg.subject + "</b>\n<size=85%>" + msg.from + "</size>";
                }
            }
            RefreshMailIcon();
        }

        void RefreshMailIcon()
        {
            if (mailBadge != null) mailBadge.gameObject.SetActive(Unread > 0);
        }

        // ---------- стартовый экран ----------

        Action onShiftStart;

        /// <summary>показать стартовый экран (до начала смены). onShift - нажали «Выйти на смену».</summary>
        bool shiftRequested;

        public void ShowStartScreen(Action onShift)
        {
            if (shiftRequested)
            {
                shiftRequested = false;
                shiftStarted = true;
                onShift?.Invoke();
                return;
            }
            onShiftStart = onShift;
            startScreen.SetActive(true);
            // На стартовом экране ПКМ не должна выходить из вида монитора.
            if (zoom != null) zoom.locked = true;
            if (shopHint != null) shopHint.gameObject.SetActive(false);
            desktop.SetActive(true);
            searchApp.SetActive(false);
            printApp.SetActive(false);
            priceApp.SetActive(false);
            mailApp.SetActive(false);
            picker.SetActive(false);
            if (exitButton != null) exitButton.SetActive(false);
            raycaster.enabled = true;
            canvas.worldCamera = Camera.main;
            SetClockVisible(true);
        }

        // ---------- поиск ----------

        void EraseCode()
        {
            if (code.Length > 0) code = code.Substring(0, code.Length - 1);
            ShowCode();
        }

        void TypeGrams(string k)
        {
            if (grams.Length < 4 && !(grams.Length == 0 && k == "0")) grams += k;
            RefreshPrint();
        }

        // ---------- настоящая клавиатура ----------

        /// <summary>экран сейчас в работе: камера у монитора, нет стартового экрана и выпадающего списка.</summary>
        bool Typing => zoom != null && zoom.IsActive && startScreen != null && !startScreen.activeSelf && !picker.activeSelf;

        // физические клавиши (не символы): работает при любой раскладке, в том числе русской
        static readonly System.Collections.Generic.List<(UnityEngine.InputSystem.Key key, string ch)> letterKeys = BuildKeys(true);
        static readonly System.Collections.Generic.List<(UnityEngine.InputSystem.Key key, string ch)> digitKeys = BuildKeys(false);

        static System.Collections.Generic.List<(UnityEngine.InputSystem.Key, string)> BuildKeys(bool letters)
        {
            var list = new System.Collections.Generic.List<(UnityEngine.InputSystem.Key, string)>();
            if (letters)
                for (char c = 'A'; c <= 'Z'; c++)
                    list.Add(((UnityEngine.InputSystem.Key)System.Enum.Parse(typeof(UnityEngine.InputSystem.Key), c.ToString()), c.ToString()));
            for (int d = 0; d <= 9; d++)
            {
                list.Add(((UnityEngine.InputSystem.Key)System.Enum.Parse(typeof(UnityEngine.InputSystem.Key), "Digit" + d), d.ToString()));
                list.Add(((UnityEngine.InputSystem.Key)System.Enum.Parse(typeof(UnityEngine.InputSystem.Key), "Numpad" + d), d.ToString()));
            }
            return list;
        }

        void Update()
        {
            if (clockText != null && Time.unscaledTime >= nextClockUpdate)
            {
                nextClockUpdate = Time.unscaledTime + 1f;
                clockText.text = DateTime.Now.ToString("HH:mm");
            }
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !Typing) return;
            bool back = kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame;
            bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            if (searchApp.activeSelf)
            {
                foreach (var k in letterKeys) if (kb[k.key].wasPressedThisFrame) TypeCode(k.ch);
                if (back) EraseCode();
                if (enter) Find();
            }
            else if (printApp.activeSelf)
            {
                foreach (var k in digitKeys) if (kb[k.key].wasPressedThisFrame) TypeGrams(k.ch);
                if (back && grams.Length > 0) { grams = grams.Substring(0, grams.Length - 1); RefreshPrint(); }
                if (enter) Print();
            }
#endif
        }

        void TypeCode(string ch)
        {
            if (code.Length >= CodeLength) return;
            code += ch;
            ShowCode();
        }

        void ShowCode()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < CodeLength; i++) sb.Append(i < code.Length ? code[i] : '_');
            codeText.text = sb.ToString();
        }

        void Find()
        {
            if (code.Length < CodeLength) { resultText.text = "<color=#c0392b>Код заказа - " + CodeLength + " символов.</color>"; return; }
            string r = Lookup != null ? Lookup(code) : null;
            resultText.text = r ?? "<color=#c0392b>Заказ " + code + " не найден.</color>\nПроверьте код.";
        }

        // ---------- печать ----------

        void RefreshPrint()
        {
            if (productText != null) productText.text = string.IsNullOrEmpty(product) ? "Выберите товар" : product;
            if (countryText != null) countryText.text = country == Country.None ? "Выберите страну" : GameText.CountryName(country);
            if (gramsText != null) gramsText.text = grams.Length == 0 ? "<color=#888>0</color> г" : grams + " г";
        }

        void Print()
        {
            if (string.IsNullOrEmpty(product)) { printStatus.text = "<color=#c0392b>Выберите товар.</color>"; return; }
            if (country == Country.None) { printStatus.text = "<color=#c0392b>Выберите страну.</color>"; return; }
            if (grams.Length == 0) { printStatus.text = "<color=#c0392b>Укажите вес в граммах.</color>"; return; }
            if (printer == null) { printStatus.text = "<color=#c0392b>Принтер не подключён.</color>"; return; }
            if (printer.Busy) { printStatus.text = "Подождите, принтер печатает..."; return; }
            var data = new LabelData { product = product, country = country, grams = int.Parse(grams) };
            if (!printer.Print(data)) { printStatus.text = "<color=#c0392b>Принтер не работает.</color>"; return; }
            printStatus.text = "Наклейка печатается.\n\nВыйдите из программы, возьмите наклейку из принтера и кликните ею по коробке.";
        }
    }
}
