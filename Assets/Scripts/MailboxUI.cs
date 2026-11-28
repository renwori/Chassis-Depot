using System;
using System.Collections;
using System.Collections.Generic;
using PostOffice.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PostOffice.Controls
{
    /// <summary>
    /// Экранное письмо: страницы, таблицы, картинки-заглушки и прокрутка.
    /// </summary>
    public class MailboxUI : MonoBehaviour
    {
        GameObject root;
        CanvasGroup group;
        TextMeshProUGUI titleText;
        TextMeshProUGUI fromText;
        TextMeshProUGUI bodyText;
        TextMeshProUGUI buttonText;
        TextMeshProUGUI indexText;
        TextMeshProUGUI hintText;
        Button button;
        Button prevButton;
        Button nextButton;
        RectTransform contentRect;
        RectTransform paperRect;
        int lastScreenWidth, lastScreenHeight;
        GameObject tableRoot;
        Action onClose;
        Action<int> onVisit;
        Coroutine fade;
        readonly List<LetterContent> pages = new List<LetterContent>();
        int pageIndex;

        public bool IsOpen => root != null && root.activeSelf;

        static int openCount;
        public static bool AnyOpen => openCount > 0;

        public static MailboxUI Create(Transform parent)
        {
            if (parent == null) return null;
            var go = new GameObject("MailboxLetterUI", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var ui = go.AddComponent<MailboxUI>();
            ui.Build();
            return ui;
        }

        void Build()
        {
            root = GameUI.MakePanel(transform, "Письмо", new Color(0f, 0f, 0f, 0.52f));
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
            group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;

            // Вертикальный лист, а не горизонтальный документ.
            var paper = GameUI.MakePanel(root.transform, "Лист письма", new Color(0.93f, 0.90f, 0.77f, 1f));
            paperRect = (RectTransform)paper.transform;
            GameUI.Place(paperRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(620f, 960f));

            titleText = GameUI.MakeText(paper.transform, "Заголовок", 32f, TextAlignmentOptions.Center,
                new Color(0.20f, 0.15f, 0.10f));
            GameUI.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -26f), new Vector2(540f, 48f));
            titleText.fontStyle = FontStyles.Bold;
            titleText.text = "Письмо";

            indexText = GameUI.MakeText(paper.transform, "Номер", 18f, TextAlignmentOptions.Right,
                new Color(0.40f, 0.33f, 0.24f));
            GameUI.Place(indexText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-36f, -26f), new Vector2(160f, 30f));
            indexText.gameObject.SetActive(false);

            fromText = GameUI.MakeText(paper.transform, "От кого", 21f, TextAlignmentOptions.Left,
                new Color(0.30f, 0.22f, 0.15f));
            GameUI.Place(fromText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(40f, -86f), new Vector2(540f, 34f));

            BuildScroll(paper.transform);

            prevButton = GameUI.MakeButton(paper.transform, "<", out _);
            prevButton.gameObject.SetActive(false);

            nextButton = GameUI.MakeButton(paper.transform, ">", out _);
            nextButton.gameObject.SetActive(false);

            button = GameUI.MakeButton(paper.transform, "Закрыть", out buttonText);
            GameUI.Place((RectTransform)button.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 28f), new Vector2(260f, 48f));
            button.onClick.AddListener(ClosePressed);

            hintText = GameUI.MakeText(paper.transform, "Подсказка", 17f, TextAlignmentOptions.Center,
                new Color(0.40f, 0.33f, 0.24f));
            GameUI.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 88f), new Vector2(560f, 28f));

            FitPaper();
            root.SetActive(false);
        }

        void Update()
        {
            if (root == null || !root.activeSelf) return;
            if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
                FitPaper();
        }

        /// <summary>
        /// Лист подстраивается под текущий размер экрана/канваса, а не висит
        /// фиксированными 620×820 пикселями.
        /// </summary>
        void FitPaper()
        {
            if (paperRect == null) return;
            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;

            float canvasW = 1280f, canvasH = 720f;
            var canvas = paperRect.GetComponentInParent<Canvas>();
            var canvasRect = canvas != null ? canvas.transform as RectTransform : null;
            if (canvasRect != null && canvasRect.rect.width > 1f && canvasRect.rect.height > 1f)
            {
                canvasW = canvasRect.rect.width;
                canvasH = canvasRect.rect.height;
            }

            float scale = Mathf.Min(canvasW * 0.94f / 620f, canvasH * 0.94f / 960f);
            scale = Mathf.Clamp(scale, 0.55f, 1.6f);
            paperRect.localScale = Vector3.one * scale;
        }

        void BuildScroll(Transform paper)
        {
            // Письмо — один вертикальный лист. Скролла и перелистывания нет.
            var content = new GameObject("Содержимое письма", typeof(RectTransform));
            content.transform.SetParent(paper, false);
            contentRect = (RectTransform)content.transform;
            contentRect.anchorMin = new Vector2(0.5f, 1f);
            contentRect.anchorMax = new Vector2(0.5f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = new Vector2(0f, -128f);
            contentRect.sizeDelta = new Vector2(540f, 720f);

            bodyText = GameUI.MakeText(content.transform, "Текст", 22f, TextAlignmentOptions.TopLeft,
                new Color(0.18f, 0.15f, 0.12f));
            var bodyRt = bodyText.rectTransform;
            bodyRt.anchorMin = new Vector2(0f, 1f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.anchoredPosition = new Vector2(0f, 0f);
            bodyRt.sizeDelta = new Vector2(0f, 40f);
            bodyRt.offsetMin = new Vector2(16f, 0f);
            bodyRt.offsetMax = new Vector2(-16f, 0f);
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.enableAutoSizing = true;
            bodyText.fontSizeMin = 14f;
            bodyText.fontSizeMax = 22f;
        }

        public void Show(Letter letter, bool hasNext, Action closeAction)
        {
            ShowPages(letter != null ? letter.Pages : null, null, closeAction);
        }

        public void ShowPages(IReadOnlyList<LetterContent> source, Action<int> pageVisited, Action closeAction)
        {
            if (root == null) Build();
            pages.Clear();
            if (source != null)
                for (int i = 0; i < source.Count; i++)
                    if (source[i] != null) pages.Add(source[i]);
            if (pages.Count == 0)
            {
                Hide();
                return;
            }

            pageIndex = 0;
            onVisit = pageVisited;
            onClose = closeAction;
            if (root != null && !root.activeSelf) { root.SetActive(true); openCount++; }
            root.transform.SetAsLastSibling();
            Canvas.ForceUpdateCanvases();
            FitPaper();
            Refresh();
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(FadeIn());
        }

        void Refresh()
        {
            if (pages.Count == 0) return;
            LetterContent content = pages[pageIndex];
            titleText.text = content != null && !string.IsNullOrEmpty(content.title) ? content.title : "Письмо";
            fromText.text = content != null && !string.IsNullOrEmpty(content.from) ? "От: " + content.from : "От:";
            bodyText.text = content != null ? content.body : "";
            bodyText.ForceMeshUpdate();
            float bodyHeight = Mathf.Max(30f, bodyText.preferredHeight);

            var bodyRt = bodyText.rectTransform;
            bodyRt.sizeDelta = new Vector2(0f, bodyHeight);
            DestroyTable();
            float tableHeight = 0f;
            if (content != null && HasTable(content.table))
            {
                tableHeight = BuildTable(content.table, bodyHeight + 14f);
            }

            float total = bodyHeight + tableHeight + 36f;
            contentRect.sizeDelta = new Vector2(540f, Mathf.Max(total, 360f));

            // Без перелистывания и прокрутки: письмо — один вертикальный лист.
            indexText.gameObject.SetActive(false);
            prevButton.gameObject.SetActive(false);
            nextButton.gameObject.SetActive(false);
            hintText.text = "";
            onVisit?.Invoke(pageIndex);
        }

        static bool HasTable(LetterTable table)
        {
            if (table == null) return false;
            if (table.columns != null && table.columns.Length > 0) return true;
            return table.rows != null && table.rows.Length > 0;
        }

        void DestroyTable()
        {
            if (tableRoot != null) Destroy(tableRoot);
            tableRoot = null;
        }

        float BuildTable(LetterTable table, float top)
        {
            if (table == null) return 0f;
            int columns = 1;
            if (table.columns != null) columns = Mathf.Max(columns, table.columns.Length);
            for (int i = 0; i < table.rows.Length; i++)
                if (table.rows[i] != null)
                    columns = Mathf.Max(columns, table.rows[i].cells.Length + 1);

            const float totalWidth = 520f;
            const float headerHeight = 38f;
            const float rowHeight = 104f;
            float firstWidth = 130f;
            float otherWidth = columns > 1 ? (totalWidth - firstWidth) / (columns - 1) : totalWidth;
            float height = (table.title != null && table.title.Length > 0 ? 28f : 0f) +
                           headerHeight + (table.rows != null ? table.rows.Length * rowHeight : 0f) + 10f;

            tableRoot = new GameObject("Таблица", typeof(RectTransform));
            tableRoot.transform.SetParent(contentRect, false);
            var rootRt = (RectTransform)tableRoot.transform;
            rootRt.anchorMin = new Vector2(0.5f, 1f);
            rootRt.anchorMax = new Vector2(0.5f, 1f);
            rootRt.pivot = new Vector2(0.5f, 1f);
            rootRt.anchoredPosition = new Vector2(0f, -top);
            rootRt.sizeDelta = new Vector2(totalWidth, height);

            if (table.title != null && table.title.Length > 0)
            {
                var title = GameUI.MakeText(tableRoot.transform, "Название таблицы", 16f,
                    TextAlignmentOptions.Left, new Color(0.30f, 0.22f, 0.15f));
                PlaceTop(title.rectTransform, 0f, 0f, totalWidth, 26f);
                title.text = table.title;
            }

            float headerTop = (table.title != null && table.title.Length > 0 ? 28f : 0f);
            if (table.columns != null)
                for (int c = 0; c < columns; c++)
                {
                    var cell = MakeCell(tableRoot.transform, c == 0 ? 0f : firstWidth + (c - 1) * otherWidth,
                        -headerTop, c == 0 ? firstWidth : otherWidth, headerHeight,
                        new Color(0.82f, 0.76f, 0.62f, 0.7f));
                    var text = MakeCellText(cell, 13f, TextAlignmentOptions.Center);
                    // Заголовок центрируется по всей высоте шапки и не выходит за её границы.
                    var tr = text.rectTransform;
                    tr.anchorMin = Vector2.zero;
                    tr.anchorMax = Vector2.one;
                    tr.offsetMin = new Vector2(4f, 4f);
                    tr.offsetMax = new Vector2(-4f, -4f);
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 8f;
                    text.fontSizeMax = 13f;
                    text.text = c < table.columns.Length ? table.columns[c] : "";
                }

            if (table.rows != null)
            {
                float rowTop = (table.title != null && table.title.Length > 0 ? 28f : 0f) + headerHeight;
                for (int r = 0; r < table.rows.Length; r++)
                {
                    var row = table.rows[r];
                    string label = row != null ? row.label : "";
                    BuildCell(tableRoot.transform, 0f, rowTop, firstWidth, rowHeight, label, null, 15f);
                    if (row != null && row.cells != null)
                    {
                        for (int c = 0; c < row.cells.Length; c++)
                        {
                            var cell = row.cells[c];
                            BuildCell(tableRoot.transform, firstWidth + c * otherWidth, rowTop,
                                otherWidth, rowHeight, cell != null ? cell.text : "",
                                cell != null ? cell.image : null, 14f);
                        }
                    }
                    rowTop += rowHeight;
                }
            }

            return height;
        }

        void BuildCell(Transform parent, float x, float y, float width, float height,
            string text, Sprite sprite, float fontSize)
        {
            var cell = MakeCell(parent, x, -y, width, height, new Color(1f, 0.98f, 0.9f, 0.45f));
            var label = MakeCellText(cell, fontSize, TextAlignmentOptions.TopLeft);
            label.text = text ?? "";
            label.margin = new Vector4(6f, 4f, 6f, 2f);
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(1f, 1f);
            // Если в ячейке есть картинка, текст занимает верхнюю часть,
            // иначе используем всю высоту ячейки.
            lrt.offsetMin = new Vector2(6f, sprite != null ? 42f : 4f);
            lrt.offsetMax = new Vector2(-6f, -4f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 9f;
            label.fontSizeMax = fontSize;

            if (sprite == null) return;

            var imageGo = new GameObject("Картинка", typeof(RectTransform), typeof(Image));
            imageGo.transform.SetParent(cell.transform, false);
            var imageRt = (RectTransform)imageGo.transform;
            imageRt.anchorMin = imageRt.anchorMax = new Vector2(0.5f, 0.5f);
            imageRt.pivot = new Vector2(0.5f, 0.5f);
            imageRt.anchoredPosition = Vector2.zero;
            imageRt.sizeDelta = new Vector2(width * 0.80f, height * 0.50f);
            var image = imageGo.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.sprite = sprite;
            image.color = Color.white;
        }

        GameObject MakeCell(Transform parent, float x, float y, float width, float height, Color color)
        {
            var go = GameUI.MakePanel(parent, "Ячейка", color);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width - 2f, height - 2f);
            return go;
        }

        TextMeshProUGUI MakeCellText(GameObject cell, float size, TextAlignmentOptions align)
        {
            var text = GameUI.MakeText(cell.transform, "Текст", size, align, new Color(0.18f, 0.15f, 0.12f));
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 30f);
            rt.offsetMin = new Vector2(6f, 0f);
            rt.offsetMax = new Vector2(-6f, -2f);
            return text;
        }

        static void PlaceTop(RectTransform rt, float x, float top, float width, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -top);
            rt.sizeDelta = new Vector2(width, height);
        }

        void PrevPressed()
        {
            if (pages.Count == 0) return;
            pageIndex = (pageIndex - 1 + pages.Count) % pages.Count;
            Refresh();
        }

        void NextPressed()
        {
            if (pages.Count == 0) return;
            pageIndex = (pageIndex + 1) % pages.Count;
            Refresh();
        }

        public void Hide()
        {
            if (root == null || !root.activeSelf) return;
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(FadeOut());
        }

        void ClosePressed()
        {
            Action callback = onClose;
            onClose = null;
            if (callback != null) callback();
            else Hide();
        }

        IEnumerator FadeIn()
        {
            group.blocksRaycasts = true;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.25f)
            {
                group.alpha = Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            group.alpha = 1f;
            fade = null;
        }

        IEnumerator FadeOut()
        {
            group.blocksRaycasts = false;
            float start = group.alpha;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.2f)
            {
                group.alpha = Mathf.Lerp(start, 0f, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            group.alpha = 0f;
            if (root != null && root.activeSelf) openCount = Mathf.Max(0, openCount - 1);
            root.SetActive(false);
            fade = null;
        }
    }
}
