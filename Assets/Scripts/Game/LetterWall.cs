using System.Collections.Generic;
using PostOffice.Game;
using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// Стена прочитанных писем: сверху штрафы, ниже — обычные письма.
    /// Письма остаются на стене между сменами.
    /// </summary>
    public class LetterWall : MonoBehaviour
    {
        [Tooltip("Почтовый ящик: отсюда берём префаб письма и масштаб")]
        public Mailbox mailbox;
        [Tooltip("Точка на стене, к которой крепятся листы")]
        public Transform anchor;
        public Vector3 letterScale = Vector3.one * 0.55f;
        public Vector3 fineStart = new Vector3(-0.30f, 0.50f, 0f);
        public Vector3 fineStep = new Vector3(0.19f, 0f, 0f);
        public Vector3 normalStart = new Vector3(-0.30f, 0.12f, 0f);
        public Vector3 normalStep = new Vector3(0.19f, 0f, 0f);
        public int columns = 4;
        public float rowStep = 0.25f;
        public Vector3 letterEuler = new Vector3(0f, 0f, 0f);

        readonly List<Letter> letters = new List<Letter>();
        MailboxUI ui;
        CameraNavigator nav;
        bool cameraLocked;
        int fineCount, normalCount;

        public IReadOnlyList<Letter> Letters => letters;

        void Awake()
        {
            if (anchor == null) anchor = transform;
            if (mailbox == null) mailbox = FindAnyObjectByType<Mailbox>();
        }

        public void AddPages(IReadOnlyList<LetterContent> pages)
        {
            if (pages == null) return;
            for (int i = 0; i < pages.Count; i++)
                if (pages[i] != null) AddPage(pages[i]);
        }

        void AddPage(LetterContent content)
        {
            if (content == null || mailbox == null || mailbox.letterPrefab == null) return;

            Letter letter = Instantiate(mailbox.letterPrefab, anchor);
            letter.name = "Письмо на стене: " + (string.IsNullOrEmpty(content.title) ? "без названия" : content.title);
            letter.transform.SetParent(anchor, false);
            bool fine = content.tag == "fine" || content.tag == "debt" || content.title == "Штраф";
            if (fine && fineCount >= 4) return;
            int index = fine ? fineCount++ : normalCount++;
            int col = index % Mathf.Max(1, columns);
            int row = index / Mathf.Max(1, columns);
            Vector3 start = fine ? fineStart : normalStart;
            Vector3 step = fine ? fineStep : normalStep;
            letter.transform.localPosition = start + step * col - new Vector3(0f, row * rowStep, 0f);
            letter.transform.localRotation = Quaternion.Euler(letterEuler);
            letter.transform.localScale = letterScale;

            if (letter.fromText != null) letter.fromText.gameObject.SetActive(false);
            if (letter.bodyText != null) letter.bodyText.gameObject.SetActive(false);

            var rb = letter.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.detectCollisions = true;
                rb.interpolation = RigidbodyInterpolation.None;
            }
            var d = letter.GetComponent<Draggable>();
            if (d != null) d.canBeDragged = false;
            var c = letter.GetComponent<Collider>();
            if (c != null) c.enabled = true;

            var reader = letter.GetComponent<LetterReader>();
            if (reader == null) reader = letter.gameObject.AddComponent<LetterReader>();
            reader.mailbox = null;
            reader.archive = null;
            reader.wall = this;
            reader.letter = letter;

            letter.SetPages(new[] { content });
            letters.Add(letter);
        }

        public bool CanReadLetter(Letter letter)
        {
            return letter != null && letters.Contains(letter) && letter.PageCount > 0 &&
                   (ui == null || !ui.IsOpen);
        }

        public void ReadLetter(Letter letter)
        {
            if (!CanReadLetter(letter)) return;
            EnsureUi();
            if (ui == null) return;
            LockCamera();
            ui.ShowPages(letter.Pages, null, CloseUi);
        }

        void CloseUi()
        {
            UnlockCamera();
            if (ui != null) ui.Hide();
        }

        void LockCamera()
        {
            if (cameraLocked) return;
            if (nav == null) nav = FindAnyObjectByType<CameraNavigator>();
            if (nav != null) { nav.HoldCurrentView(); cameraLocked = true; }
        }

        void UnlockCamera()
        {
            if (!cameraLocked) return;
            if (nav != null) nav.ReleaseCurrentView();
            cameraLocked = false;
        }

        void OnDisable() => UnlockCamera();

        void EnsureUi()
        {
            if (ui != null) return;
            var gameUi = GameUI.Instance != null ? GameUI.Instance : FindAnyObjectByType<GameUI>();
            if (gameUi != null) ui = MailboxUI.Create(gameUi.CanvasRoot);
        }
    }
}
