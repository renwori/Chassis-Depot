using System;
using TMPro;
using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>Ячейка таблицы в письме.</summary>
    [Serializable]
    public class LetterTableCell
    {
        [TextArea(1, 4)] public string text = "";
        public Sprite image;
    }

    /// <summary>Строка таблицы в письме.</summary>
    [Serializable]
    public class LetterTableRow
    {
        public string label = "";
        public LetterTableCell[] cells = new LetterTableCell[0];
    }

    /// <summary>Таблица, которую можно показать внутри письма.</summary>
    [Serializable]
    public class LetterTable
    {
        public string title = "";
        public string[] columns = new string[0];
        public LetterTableRow[] rows = new LetterTableRow[0];
    }

    /// <summary>что написано в письме.</summary>
    [Serializable]
    public class LetterContent
    {
        [Tooltip("заголовок страницы; если пусто — показывается «Письмо»")]
        public string title = "";
        [Tooltip("от кого")]
        public string from = "Начальник отделения";
        [Tooltip("текст письма")]
        [TextArea(4, 12)] public string body = "";
        [Tooltip("своя текстура листа (необязательно). если задана - заменяет белый лист")]
        public Texture2D paperTexture;
        [Tooltip("таблица под текстом; картинки можно назначить в инспекторе")]
        public LetterTable table;
        [Tooltip("служебная метка письма (например, debt для письма об увольнении)")]
        public string tag = "";
    }

    /// <summary>
    /// письмо: лист бумаги с текстом. берётся мышкой как обычный предмет (Draggable),
    /// колёсиком можно поднести ближе и прочитать.
    /// </summary>
    public class Letter : MonoBehaviour
    {
        public TMP_Text fromText;
        public TMP_Text bodyText;
        [Tooltip("рендерер листа - на него ставится paperTexture, если она задана")]
        public Renderer paper;

        readonly System.Collections.Generic.List<LetterContent> pages = new System.Collections.Generic.List<LetterContent>();
        public System.Collections.Generic.IReadOnlyList<LetterContent> Pages => pages;
        public int PageCount => pages.Count;
        public LetterContent Content => pages.Count > 0 ? pages[0] : null;

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap"); // URP
        static readonly int MainTexId = Shader.PropertyToID("_MainTex"); // Built-in

        public void Set(LetterContent content)
        {
            SetPages(content != null ? new[] { content } : null);
        }

        public void SetPages(System.Collections.Generic.IEnumerable<LetterContent> contents)
        {
            pages.Clear();
            if (contents != null)
                foreach (var content in contents)
                    if (content != null) pages.Add(content);
            RefreshVisual();
        }

        public void AddPage(LetterContent content)
        {
            if (content == null) return;
            pages.Add(content);
            RefreshVisual();
        }

        public void RemovePageAt(int index)
        {
            if (index < 0 || index >= pages.Count) return;
            pages.RemoveAt(index);
            RefreshVisual();
        }

        public void ClearPages()
        {
            pages.Clear();
            RefreshVisual();
        }

        void RefreshVisual()
        {
            LetterContent content = Content;
            if (fromText != null) fromText.text = content == null || string.IsNullOrEmpty(content.from) ? "" : "От: " + content.from;
            if (bodyText != null) bodyText.text = content != null ? content.body : "";

            if (paper != null && content != null && content.paperTexture != null)
            {
                var mpb = new MaterialPropertyBlock();
                paper.GetPropertyBlock(mpb);
                mpb.SetTexture(BaseMapId, content.paperTexture);
                mpb.SetTexture(MainTexId, content.paperTexture);
                paper.SetPropertyBlock(mpb);
            }
        }
    }
}
