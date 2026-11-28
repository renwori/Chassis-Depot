using System;
using System.Collections;
using System.Collections.Generic;
using PostOffice.Game;
using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// Почтовый ящик: доставка письма, флажок, чтение и архив на столе.
    /// </summary>
    public class Mailbox : MonoBehaviour, IClickable, IHoverTarget
    {
        [Tooltip("Префаб письма (в идеале Letter)")]
        public Letter letterPrefab;
        [Tooltip("Точка появления письма внутри ящика")]
        public Transform spawnPoint;
        [Tooltip("Дверца ящика (Mailbox_Door)")]
        public Transform door;
        [Tooltip("Флажок ящика (Mailbox_Flag)")]
        public Transform flag;
        [Tooltip("Архив прочитанных писем на рабочем столе")]
        public DeskLetterArchive archive;
        [Tooltip("Стена прочитанных писем. Если задана — прочитанные письма уходят туда")]
        public LetterWall wall;
        [Tooltip("Локальная позиция письма внутри Mailbox_LetterSpawn")]
        public Vector3 letterLocalPosition = new Vector3(-0.2678f, 0f, -0.0287f);
        [Tooltip("Локальный поворот письма внутри Mailbox_LetterSpawn")]
        public Vector3 letterLocalEuler = new Vector3(0f, 78f, 90f);
        [Tooltip("Шаг стопки писем: X/Z, Y всегда 0. Подобрано по координатам из ТЗ")]
        public Vector3 letterStackStep = new Vector3(0.00682f, 0f, 0.00144f);

        // Средний шаг по координатам заказчика:
        // P1(-0.2678;0;-0.0287) ... P6(-0.2337;0;-0.0215).
        static readonly Vector3 RequiredStackStep = new Vector3(0.00682f, 0f, 0.00144f);
        [Tooltip("Масштаб письма внутри ящика")]
        public float letterScale = 0.7721549f;

        [Header("Письма на старте")]
        public List<LetterContent> startLetters = new List<LetterContent>();
        [Tooltip("Задержка перед каждым письмом из списка startLetters (сек)")]
        public float deliveryDelay = 1f;

        [Header("Камера, флажок и дверца")]
        public float animationSeconds = 0.28f;
        public Vector3 flagUpEuler = Vector3.zero;
        public Vector3 flagDownEuler = new Vector3(0f, -90f, 0f);
        public Vector3 doorOpenEuler = new Vector3(0f, 90f, 0f);
        public float cameraDistance = 0.62f;
        public float cameraHeight = 0.15f;
        public float cameraFov = 55f;

        public event Action<Letter> LetterArrived;
        public event Action<LetterContent> PageRead;
        /// <summary>Прочитаны и убраны все письма, которые лежали в ящике.</summary>
        public event Action AllRead;
        /// <summary>Игрок закрыл просмотр ящика (письма прочитаны или просто закрыл).</summary>
        public event Action ViewClosed;

        readonly List<Letter> letters = new List<Letter>();
        readonly HashSet<int> visitedPages = new HashSet<int>();
        public IReadOnlyList<Letter> Letters => letters;

        Transform viewTransform;
        ClickZoom zoom;
        MailboxUI ui;
        Collider clickCollider;
        Quaternion doorRest;
        Quaternion flagRest;
        Coroutine doorRoutine;
        Coroutine flagRoutine;
        int currentIndex;

        public bool HasLetters => letters.Count > 0;
        public bool HasNewMail
        {
            get
            {
                for (int i = 0; i < letters.Count; i++)
                    if (letters[i] != null && letters[i].PageCount > 0) return true;
                return false;
            }
        }
        public bool IsViewOpen => zoom != null && zoom.IsActive;
        /// <summary>Точка обзора, в которую встаёт камера при обычном клике по ящику.</summary>
        public CameraViewpoint Viewpoint
        {
            get
            {
                BuildView();
                SetCameraPose();
                return viewTransform != null ? viewTransform.GetComponent<CameraViewpoint>() : null;
            }
        }
        public string HoverName => "Почтовый ящик";
        public Transform HighlightRoot => door;
        public Quaternion LetterWorldRotation
        {
            get
            {
                Quaternion basis = spawnPoint != null ? spawnPoint.rotation : transform.rotation;
                return basis * Quaternion.Euler(letterLocalEuler);
            }
        }

        void Awake()
        {
            if (door == null) door = transform.Find("Mailbox_Door");
            if (flag == null) flag = transform.Find("Mailbox_Flag");
            if (archive == null) archive = FindAnyObjectByType<DeskLetterArchive>();
            if (wall == null) wall = FindAnyObjectByType<LetterWall>();
            if (door != null) clickCollider = door.GetComponent<Collider>();
            if (door != null) doorRest = door.localRotation;
            if (flag != null) flagRest = flag.localRotation;
            BuildView();
            AnimateFlag(false, true);
        }

        void OnDestroy()
        {
            if (zoom != null) zoom.onExit.RemoveListener(OnViewExit);
        }

        IEnumerator Start()
        {
            foreach (var content in startLetters)
            {
                yield return new WaitForSeconds(deliveryDelay);
                Deliver(content);
            }
        }

        void BuildView()
        {
            if (viewTransform != null) return;
            var go = new GameObject("MailboxView");
            viewTransform = go.transform;
            viewTransform.SetParent(transform, false);
            var viewpoint = viewTransform.GetComponent<CameraViewpoint>();
            if (viewpoint == null) viewpoint = viewTransform.gameObject.AddComponent<CameraViewpoint>();
            viewpoint.displayName = "Почтовый ящик";
            viewpoint.lockCamera = true;
            viewpoint.fieldOfView = cameraFov;
            zoom = go.AddComponent<ClickZoom>();
            zoom.cameraPose = viewTransform;
            zoom.clickToEnter = false;
            zoom.fieldOfView = cameraFov;
            zoom.displayName = "Почтовый ящик";
            zoom.onExit.AddListener(OnViewExit);
            SetCameraPose();
        }

        public bool CanClick(Draggable held)
        {
            return held == null && (zoom == null || !zoom.IsActive) && TapedBox.Active == null;
        }

        public void OnClicked(RaycastHit hit) => Open();

        public bool CanReadLetter(Letter letter)
        {
            return letter != null && IsViewOpen && (ui == null || !ui.IsOpen) && letters.Contains(letter);
        }

        public void ReadLetter(Letter letter)
        {
            if (!CanReadLetter(letter)) return;
            currentIndex = letters.IndexOf(letter);
            if (currentIndex >= 0) ShowCurrent();
        }

        public Letter Deliver(LetterContent content)
        {
            return DeliverPack(content != null ? new[] { content } : null);
        }

        public Letter DeliverPack(IEnumerable<LetterContent> pages)
        {
            if (letterPrefab == null) { Debug.LogWarning("[Mailbox] Не назначен префаб письма.", this); return null; }
            var list = new List<LetterContent>();
            if (pages != null)
                foreach (var page in pages)
                    if (page != null) list.Add(page);
            if (list.Count == 0) return null;

            for (int i = letters.Count - 1; i >= 0; i--)
                if (letters[i] == null) letters.RemoveAt(i);

            // Каждая страница — отдельное физическое письмо в стопке.
            Letter last = null;
            for (int i = 0; i < list.Count; i++)
                last = SpawnLetter(list[i], letters.Count);
            AnimateFlag(true);
            return last;
        }

        Letter SpawnLetter(LetterContent content, int stackIndex)
        {
            Transform at = spawnPoint != null ? spawnPoint : transform;
            Letter letter = Instantiate(letterPrefab, at.position, at.rotation);
            letter.name = "Письмо: " + (content != null && !string.IsNullOrEmpty(content.from) ? content.from : "без отправителя");
            letter.transform.SetParent(at, true);
            letter.transform.localRotation = Quaternion.Euler(letterLocalEuler);
            // Письма лежат стопкой в плоскости X/Z; Y всегда 0.
            // Если старый сцене сериализация подставила другой шаг, используем
            // точный средний шаг из ТЗ.
            Vector3 step = letterStackStep;
            if ((step - RequiredStackStep).sqrMagnitude > 0.000001f)
                step = RequiredStackStep;
            letter.transform.localPosition = letterLocalPosition + step * stackIndex;
            letter.transform.localScale = Vector3.one * Mathf.Max(0.01f, letterScale);

            var rb = letter.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.detectCollisions = true;
                rb.interpolation = RigidbodyInterpolation.None;
            }

            var collider = letter.GetComponent<Collider>();
            if (collider != null) collider.enabled = true;

            var draggable = letter.GetComponent<Draggable>();
            if (draggable != null) draggable.canBeDragged = false;

            var reader = letter.GetComponent<LetterReader>();
            if (reader == null) reader = letter.gameObject.AddComponent<LetterReader>();
            reader.mailbox = this;
            reader.archive = null;
            reader.letter = letter;

            letter.SetPages(new[] { content });
            letters.Add(letter);
            LetterArrived?.Invoke(letter);
            return letter;
        }

        public void ArchiveAllUnread()
        {
            if (zoom != null && zoom.IsActive) zoom.Exit();
            if (ui != null) ui.Hide();
            if (archive != null)
            {
                foreach (var pack in letters)
                {
                    if (pack == null) continue;
                    archive.AddPages(pack.Pages);
                    Destroy(pack.gameObject);
                }
            }
            letters.Clear();
            currentIndex = -1;
            AnimateFlag(false);
        }

        public void ClearLetters() => ArchiveAllUnread();

        void Open()
        {
            BuildView();
            SetClickCollider(false);
            SetCameraPose();
            zoom.Enter();
            AnimateDoor(true);
            currentIndex = -1;
            if (ui != null) ui.Hide();
        }

        void OnViewExit()
        {
            ArchiveVisitedPages();
            SetClickCollider(true);
            if (ui != null) ui.Hide();
            AnimateDoor(false);
            ViewClosed?.Invoke();
        }

        void SetClickCollider(bool enabled)
        {
            if (clickCollider != null) clickCollider.enabled = enabled;
        }

        void ShowCurrent()
        {
            if (currentIndex < 0 || currentIndex >= letters.Count)
            {
                if (ui != null) ui.Hide();
                return;
            }

            Letter pack = letters[currentIndex];
            if (pack == null || pack.PageCount == 0)
            {
                if (ui != null) ui.Hide();
                return;
            }

            visitedPages.Clear();
            AnimateFlag(HasNewMail);

            if (ui == null)
            {
                var gameUi = GameUI.Instance != null ? GameUI.Instance : FindAnyObjectByType<GameUI>();
                if (gameUi != null) ui = MailboxUI.Create(gameUi.CanvasRoot);
            }
            if (ui != null)
                ui.ShowPages(pack.Pages, index => visitedPages.Add(index), OnLetterClosed);
        }

        void OnLetterClosed()
        {
            ArchiveVisitedPages();
            if (ui != null) ui.Hide();
        }

        void ArchiveVisitedPages()
        {
            if (currentIndex < 0 || currentIndex >= letters.Count) return;
            bool hadLetters = letters.Count > 0;
            Letter pack = letters[currentIndex];
            if (pack == null)
            {
                currentIndex = -1;
                return;
            }

            var indices = new List<int>(visitedPages);
            indices.Sort();
            var pages = new List<LetterContent>();
            foreach (int index in indices)
                if (index >= 0 && index < pack.PageCount)
                {
                    pages.Add(pack.Pages[index]);
                    PageRead?.Invoke(pack.Pages[index]);
                }
            if (pages.Count > 0)
            {
                if (wall != null) wall.AddPages(pages);
                else if (archive != null) archive.AddPages(pages);
            }
            for (int i = indices.Count - 1; i >= 0; i--)
                pack.RemovePageAt(indices[i]);

            if (pack.PageCount == 0)
            {
                Destroy(pack.gameObject);
                letters.RemoveAt(currentIndex);
            }
            visitedPages.Clear();
            currentIndex = -1;
            AnimateFlag(HasNewMail);
            if (hadLetters && letters.Count == 0) AllRead?.Invoke();
        }

        void SetCameraPose()
        {
            if (viewTransform == null) BuildView();
            Vector3 target = door != null ? door.position : transform.position;
            Vector3 front = door != null ? door.position - transform.position : transform.forward;
            front.y = 0f;
            if (front.sqrMagnitude < 0.001f) front = Vector3.forward;
            front.Normalize();

            Vector3 pos = target + front * Mathf.Max(0.2f, cameraDistance) + Vector3.up * cameraHeight;
            viewTransform.position = pos;
            viewTransform.rotation = Quaternion.LookRotation(target - pos, Vector3.up);
            zoom.cameraPose = viewTransform;
            zoom.fieldOfView = cameraFov;
        }

        void AnimateFlag(bool up, bool instant = false)
        {
            if (flag == null) return;
            Quaternion target = flagRest * Quaternion.Euler(up ? flagUpEuler : flagDownEuler);
            if (instant)
            {
                flag.localRotation = target;
                return;
            }
            if (flagRoutine != null) StopCoroutine(flagRoutine);
            flagRoutine = StartCoroutine(RotateTo(flag, target));
        }

        void AnimateDoor(bool open)
        {
            if (door == null) return;
            Quaternion target = open ? doorRest * Quaternion.Euler(doorOpenEuler) : doorRest;
            if (doorRoutine != null) StopCoroutine(doorRoutine);
            doorRoutine = StartCoroutine(RotateTo(door, target));
        }

        IEnumerator RotateTo(Transform targetTransform, Quaternion target)
        {
            Quaternion start = targetTransform.localRotation;
            float duration = Mathf.Max(0.01f, animationSeconds);
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                targetTransform.localRotation = Quaternion.Slerp(start, target, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            targetTransform.localRotation = target;
        }
    }
}
