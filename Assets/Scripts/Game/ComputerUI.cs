using System;
using System.Collections.Generic;
using PostOffice.Controls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PostOffice.Game
{
    /// <summary>
    /// окно компьютера (поверх экрана). две вкладки:
    /// «Заказы» - набрать код заказа и посмотреть страну, содержимое, вес и сумму;
    /// «Наклейки» - напечатать наклейку веса, страны или содержимого.
    /// блокнот на 3-й день открывает только наклейки (рисуются от руки).
    /// </summary>
    public class ComputerUI : MonoBehaviour
    {
        public static ComputerUI Instance { get; private set; }

        /// <summary>поиск заказа по коду: текст для экрана или null, если не найден. задаёт ShiftManager.</summary>
        public static Func<string, string> Lookup;
        /// <summary>наклейки страны и содержимого доступны (со 2-го дня).</summary>
        public static bool AdvancedStickers;
        /// <summary>длина кода заказа.</summary>
        public const int CodeLength = 4;

        public bool IsOpen => root != null && root.activeSelf;

        GameObject root, ordersPage, stickersPage, tabsRow;
        TextMeshProUGUI title, codeText, resultText, weightText, status, advancedNote;
        Button ordersTab, stickersTab;
        readonly List<Button> advancedButtons = new List<Button>();
        StickerPrinter printer;
        string code = "";
        bool prevRmb;

        public static ComputerUI Ensure()
        {
            if (Instance != null) return Instance;
            var ui = GameUI.Instance != null ? GameUI.Instance : FindAnyObjectByType<GameUI>();
            if (ui == null) return null;
            var c = ui.gameObject.AddComponent<ComputerUI>();
            c.Build(ui.CanvasRoot);
            return c;
        }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        // ---------- открыть / закрыть ----------

        /// <summary>открыть окно. ordersAvailable - есть вкладка заказов (компьютер), иначе только наклейки (блокнот).</summary>
        public void Open(string windowTitle, StickerPrinter station, bool ordersAvailable)
        {
            printer = station;
            title.text = windowTitle;
            tabsRow.SetActive(ordersAvailable);
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            status.text = "";
            prevRmb = MouseInput.RightHeld;
            ShowPage(ordersAvailable);
            RefreshStickers();
        }

        public void Close()
        {
            if (root != null) root.SetActive(false);
        }

        void Update()
        {
            if (!IsOpen) return;
            bool rmb = MouseInput.RightHeld;
            if (rmb && !prevRmb) Close();
            prevRmb = rmb;
            if (stickersPage.activeSelf) RefreshStickers();
        }

        void ShowPage(bool orders)
        {
            ordersPage.SetActive(orders);
            stickersPage.SetActive(!orders);
            Highlight(ordersTab, orders);
            Highlight(stickersTab, !orders);
        }

        static void Highlight(Button b, bool on)
        {
            if (b == null) return;
            b.GetComponent<Image>().color = on ? new Color(1f, 0.86f, 0.5f) : new Color(0.75f, 0.78f, 0.85f);
        }

        // ---------- заказы ----------

        void Digit(string d)
        {
            if (code.Length >= CodeLength) code = "";
            code += d;
            ShowCode();
            if (code.Length == CodeLength) Find();
        }

        void Erase()
        {
            code = "";
            ShowCode();
            resultText.text = "Наберите код заказа, который назовёт клиент.";
        }

        void ShowCode()
        {
            var s = new System.Text.StringBuilder();
            for (int i = 0; i < CodeLength; i++) s.Append(i < code.Length ? code[i] : '_').Append(' ');
            codeText.text = s.ToString().TrimEnd();
        }

        void Find()
        {
            if (code.Length < CodeLength) { resultText.text = "Код заказа - " + CodeLength + " цифры."; return; }
            string r = Lookup != null ? Lookup(code) : null;
            resultText.text = r ?? $"<color=#ff8a80>Заказ {code} не найден.</color>\nПроверьте код.";
        }

        // ---------- наклейки ----------

        void RefreshStickers()
        {
            float w = WeightLog.Last;
            weightText.text = float.IsNaN(w) ? "Последнее взвешивание: -" : "Последнее взвешивание: " + GameText.Kg(Mathf.Round(w * 100f) / 100f);
            foreach (var b in advancedButtons) b.interactable = AdvancedStickers;
            advancedNote.gameObject.SetActive(!AdvancedStickers);
        }

        void Print(StampType t, Country c, DetailBrand brand)
        {
            float w = float.NaN;
            if (t == StampType.Weight)
            {
                if (float.IsNaN(WeightLog.Last)) { status.text = "<color=#ff8a80>Сначала взвесьте посылку.</color>"; return; }
                w = Mathf.Round(WeightLog.Last * 100f) / 100f;
            }
            if (printer == null) { status.text = "<color=#ff8a80>Принтер не подключён.</color>"; return; }
            if (printer.Busy) { status.text = "Подождите, печатается..."; return; }
            if (!printer.Print(t, c, brand, w)) { status.text = "<color=#ff8a80>Принтер не работает.</color>"; return; }
            status.text = printer.handDrawn
                ? "Наклейка готова - возьмите её с блокнота и прижмите к коробке."
                : "Наклейка печатается - возьмите её из принтера и прижмите к коробке.";
        }

        // ---------- построение ----------

        void Build(Transform canvas)
        {
            root = GameUI.MakePanel(canvas, "Компьютер", new Color(0.06f, 0.1f, 0.18f, 0.97f));
            GameUI.Place((RectTransform)root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(880, 540));

            title = GameUI.MakeText(root.transform, "Заголовок", 26, TextAlignmentOptions.Left, new Color(0.7f, 0.9f, 1f));
            GameUI.Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -14), new Vector2(600, 40));
            title.fontStyle = FontStyles.Bold;

            var close = GameUI.MakeButton(root.transform, "Закрыть", out var closeLabel);
            closeLabel.fontSize = 18;
            GameUI.Place((RectTransform)close.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -14), new Vector2(130, 38));
            close.onClick.AddListener(Close);

            tabsRow = new GameObject("Вкладки", typeof(RectTransform));
            tabsRow.transform.SetParent(root.transform, false);
            GameUI.Place((RectTransform)tabsRow.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -64), new Vector2(420, 40));
            ordersTab = GameUI.MakeButton(tabsRow.transform, "Заказы", out _);
            GameUI.Place((RectTransform)ordersTab.transform, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(200, 40));
            ordersTab.onClick.AddListener(() => ShowPage(true));
            stickersTab = GameUI.MakeButton(tabsRow.transform, "Наклейки", out _);
            GameUI.Place((RectTransform)stickersTab.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(212, 0), new Vector2(200, 40));
            stickersTab.onClick.AddListener(() => ShowPage(false));

            BuildOrders();
            BuildStickers();

            status = GameUI.MakeText(root.transform, "Статус", 19, TextAlignmentOptions.Bottom, new Color(1f, 0.88f, 0.5f));
            GameUI.Place(status.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(820, 34));

            var hint = GameUI.MakeText(root.transform, "Подсказка", 15, TextAlignmentOptions.BottomRight, new Color(0.6f, 0.7f, 0.8f));
            GameUI.Place(hint.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 50), new Vector2(300, 24));
            hint.text = "ПКМ - закрыть";

            root.SetActive(false);
        }

        void BuildOrders()
        {
            ordersPage = new GameObject("Заказы", typeof(RectTransform));
            ordersPage.transform.SetParent(root.transform, false);
            GameUI.Place((RectTransform)ordersPage.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(840, 380));

            var codeBox = GameUI.MakePanel(ordersPage.transform, "Поле кода", new Color(0.02f, 0.04f, 0.08f, 1f));
            GameUI.Place((RectTransform)codeBox.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(300, 64));
            codeText = GameUI.MakeText(codeBox.transform, "Код", 40, TextAlignmentOptions.Center, new Color(0.5f, 1f, 0.6f));
            GameUI.Place(codeText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(290, 60));

            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "Стереть", "0", "Найти" };
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                var b = GameUI.MakeButton(ordersPage.transform, k, out var l);
                l.fontSize = k.Length > 1 ? 18 : 28;
                int row = i / 3, col = i % 3;
                GameUI.Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(col * 102, -76 - row * 70), new Vector2(94, 60));
                if (k == "Стереть") b.onClick.AddListener(Erase);
                else if (k == "Найти") b.onClick.AddListener(Find);
                else b.onClick.AddListener(() => Digit(k));
            }

            var res = GameUI.MakePanel(ordersPage.transform, "Результат", new Color(0.02f, 0.04f, 0.08f, 1f));
            GameUI.Place((RectTransform)res.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(510, 356));
            resultText = GameUI.MakeText(res.transform, "Текст", 24, TextAlignmentOptions.TopLeft, new Color(0.85f, 0.95f, 1f));
            GameUI.Place(resultText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(470, 320));
            resultText.enableAutoSizing = true;
            resultText.fontSizeMin = 14;
            resultText.fontSizeMax = 24;
            Erase();
        }

        void BuildStickers()
        {
            stickersPage = new GameObject("Наклейки", typeof(RectTransform));
            stickersPage.transform.SetParent(root.transform, false);
            GameUI.Place((RectTransform)stickersPage.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(840, 380));

            // вес
            Section("Вес", 0);
            weightText = GameUI.MakeText(stickersPage.transform, "Последний вес", 22, TextAlignmentOptions.Left, Color.white);
            GameUI.Place(weightText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(170, -10), new Vector2(400, 50));
            var pw = GameUI.MakeButton(stickersPage.transform, "Печать", out _);
            GameUI.Place((RectTransform)pw.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(590, -8), new Vector2(200, 54));
            pw.onClick.AddListener(() => Print(StampType.Weight, Country.None, DetailBrand.General));

            // страна
            Section("Страна", 1);
            int i = 0;
            foreach (var c in GameText.AllCountries)
            {
                var cc = c;
                var b = GameUI.MakeButton(stickersPage.transform, GameText.CountryName(c), out var l);
                l.fontSize = 20;
                GameUI.Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(170 + i * 210, -108), new Vector2(200, 54));
                b.onClick.AddListener(() => Print(StampType.Country, cc, DetailBrand.General));
                advancedButtons.Add(b);
                i++;
            }

            // содержимое
            Section("Содержимое", 2);
            i = 0;
            foreach (var brand in GameText.AllBrands)
            {
                var bb = brand;
                var b = GameUI.MakeButton(stickersPage.transform, GameText.DetailBrandName(brand), out var l);
                l.fontSize = 16;
                l.textWrappingMode = TextWrappingModes.Normal;
                int row = i / 3, col = i % 3;
                GameUI.Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(170 + col * 210, -204 - row * 62), new Vector2(200, 54));
                b.onClick.AddListener(() => Print(StampType.Contents, Country.None, bb));
                advancedButtons.Add(b);
                i++;
            }

            advancedNote = GameUI.MakeText(stickersPage.transform, "Со 2-го дня", 17, TextAlignmentOptions.Left, new Color(0.7f, 0.75f, 0.8f));
            GameUI.Place(advancedNote.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(170, 0), new Vector2(620, 26));
            advancedNote.text = "Наклейки страны и содержимого понадобятся со 2-го дня.";
        }

        void Section(string name, int row)
        {
            var t = GameUI.MakeText(stickersPage.transform, "Раздел: " + name, 22, TextAlignmentOptions.Left, new Color(0.7f, 0.9f, 1f));
            t.text = name;
            float y = row == 0 ? -10 : (row == 1 ? -108 : -204);
            GameUI.Place(t.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, y), new Vector2(160, 54));
            t.fontStyle = FontStyles.Bold;
        }
    }
}
