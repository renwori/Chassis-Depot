using System.Collections.Generic;
using PostOffice.Game;
using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// Стопка отдельных физических писем на рабочем столе.
    /// Каждая страница — отдельный листок; штрафы приходят такими же листками.
    /// </summary>
    public class DeskLetterArchive : MonoBehaviour
    {
        [Tooltip("Точка в углу рабочего стола")]
        public Transform anchor;
        [Tooltip("Почтовый ящик, из которого берутся префаб и масштаб")]
        public Mailbox mailbox;
        [Tooltip("Локальная позиция первого письма относительно anchor")]
        public Vector3 letterLocalPosition = new Vector3(-0.0743f, 0.0626f, 0.5983f);
        [Tooltip("Локальный поворот письма относительно anchor")]
        public Vector3 letterLocalEuler = new Vector3(-90f, -79.7f, 0f);
        [Tooltip("Смещение каждого следующего листка в стопке")]
        public Vector3 stackStep = new Vector3(0f, 0.006f, 0f);
        [Tooltip("Небольшой поворот листков в стопке, чтобы их было проще нажимать")]
        public float stackRotationStep = 4f;

        readonly List<Letter> archiveLetters = new List<Letter>();
        readonly List<LetterContent> allPages = new List<LetterContent>();
        MailboxUI ui;
        CameraNavigator nav;
        bool cameraLocked;

        public IReadOnlyList<LetterContent> Pages => allPages;
        public Letter ArchiveLetter => archiveLetters.Count > 0 ? archiveLetters[archiveLetters.Count - 1] : null;

        void Awake()
        {
            if (anchor == null) anchor = transform;
            if (mailbox == null) mailbox = FindAnyObjectByType<Mailbox>();
            // Старые сцены могли сохранить нулевой шаг стопки.
            if (stackStep.y < 0.004f)
                stackStep = new Vector3(0f, 0.006f, 0f);
            if (stackRotationStep <= 0.001f)
                stackRotationStep = 4f;
        }

        public void AddPages(IReadOnlyList<LetterContent> pages)
        {
            if (pages == null || pages.Count == 0) return;
            for (int i = 0; i < pages.Count; i++)
            {
                if (pages[i] != null) AddLetter(pages[i]);
            }
        }

        void AddLetter(LetterContent content)
        {
            if (content == null || mailbox == null || mailbox.letterPrefab == null) return;

            Letter letter = Instantiate(mailbox.letterPrefab, anchor);
            letter.name = "Письмо: " + (string.IsNullOrEmpty(content.from) ? content.title : content.from);
            letter.transform.SetParent(anchor, false);
            int index = archiveLetters.Count;
            Vector3 step = stackStep.y < 0.004f
                ? new Vector3(0f, 0.006f, 0f) : stackStep;
            letter.transform.localPosition = letterLocalPosition + step * index;
            // Чередуем лёгкий наклон: листки не лежат идеально друг на друге
            // и по ним проще попасть курсором.
            float spinStep = stackRotationStep > 0.001f ? stackRotationStep : 4f;
            float spin = spinStep * ((index % 2 == 0) ? 1f : -1f);
            letter.transform.localRotation = Quaternion.Euler(letterLocalEuler + new Vector3(0f, 0f, spin));
            letter.transform.localScale = Vector3.one * Mathf.Max(0.01f, mailbox.letterScale);

            // На физическом листке оставляем только «шапку»: полный текст
            // открывается в вертикальном окне чтения.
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

            var draggable = letter.GetComponent<Draggable>();
            if (draggable != null) draggable.canBeDragged = false;

            var collider = letter.GetComponent<Collider>();
            if (collider != null) collider.enabled = true;

            var reader = letter.GetComponent<LetterReader>();
            if (reader == null) reader = letter.gameObject.AddComponent<LetterReader>();
            reader.mailbox = null;
            reader.archive = this;
            reader.letter = letter;

            letter.SetPages(new[] { content });
            archiveLetters.Add(letter);
            allPages.Add(content);
        }

        public bool CanReadLetter(Letter letter)
        {
            return letter != null && archiveLetters.Contains(letter) && letter.PageCount > 0 &&
                   (ui == null || !ui.IsOpen);
        }

        public void ReadLetter(Letter letter)
        {
            if (!CanReadLetter(letter)) return;
            EnsureUi();
            if (ui == null) return;
            LockCamera();
            ui.ShowPages(letter.Pages, null, CloseArchiveUi);
        }

        void CloseArchiveUi()
        {
            UnlockCamera();
            if (ui != null) ui.Hide();
        }

        void LockCamera()
        {
            if (cameraLocked) return;
            if (nav == null) nav = FindAnyObjectByType<CameraNavigator>();
            if (nav == null) return;
            nav.HoldCurrentView();
            cameraLocked = true;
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
