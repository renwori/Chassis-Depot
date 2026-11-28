using System;
using System.Collections;
using PostOffice.Game;
using UnityEngine;
using UnityEngine.UI;

namespace PostOffice.Controls
{
    /// <summary>
    /// вешается на камеру.
    /// 1) по кнопкам на экране плавно переводит камеру к соседней точке обзора.
    /// 2) слегка поворачивает камеру в сторону курсора (покачивание).
    /// 3) пока игрок тащит предмет - можно навести его на кнопку и подержать, чтобы перейти вместе с предметом.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraNavigator : MonoBehaviour
    {
        [Header("точки обзора")]
        [Tooltip("с какой точки начинается игра")]
        public CameraViewpoint startViewpoint;

        [Header("кнопки перехода (UI → Button). OnClick настраивать не нужно")]
        public Button leftButton;
        public Button rightButton;
        public Button upButton;
        public Button downButton;
        [Tooltip("Спрайт стрелки навигации")]
        public Sprite arrowSprite;

        [Tooltip("У окна выдачи нижняя стрелка сворачивает/разворачивает диалог вместо перехода к столу")]
        public bool dialogueArrow = true;

        [Tooltip("прятать кнопку, если в ту сторону соседа нет. если выключено - кнопка просто становится неактивной")]
        public bool hideUnavailableButtons = true;

        [Header("переход между точками")]
        [Min(0.01f)] public float transitionDuration = 0.6f;
        public AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("покачивание за мышью")]
        [Tooltip("макс. поворот влево-вправо (градусы), когда курсор у края экрана")]
        public float swayYaw = 5f;
        [Tooltip("макс. поворот вверх-вниз (градусы)")]
        public float swayPitch = 3f;
        [Tooltip("небольшой сдвиг камеры к курсору (метры) - лёгкий параллакс")]
        public float swayShift = 0.03f;
        [Tooltip("чем больше, тем быстрее камера догоняет курсор")]
        [Min(0.1f)] public float swaySmoothing = 5f;
        [Tooltip("зона в центре экрана, где камера не двигается (0..1)")]
        [Range(0f, 0.9f)] public float swayDeadZone = 0.15f;

        [Header("взгляд вверх-вниз (курсор у верхнего/нижнего края)")]
        public bool allowLookUpDown = true;
        [Tooltip("насколько можно посмотреть вверх (градусы), когда курсор у верхнего края")]
        [Range(0f, 80f)] public float lookUpAngle = 40f;
        [Tooltip("насколько можно посмотреть вниз (градусы), когда курсор у нижнего края")]
        [Range(0f, 80f)] public float lookDownAngle = 45f;
        [Tooltip("с какой высоты от центра экрана начинается наклон (0 - сразу, 0.9 - только у самого края)")]
        [Range(0f, 0.9f)] public float lookStart = 0.3f;
        [Tooltip("форма нарастания: 1 - равномерно, 2 - плавно у начала и сильно у края")]
        [Range(1f, 4f)] public float lookCurve = 2f;
        [Tooltip("скорость, с которой камера догоняет нужный наклон")]
        [Min(0.1f)] public float lookSmoothing = 4f;

        [Header("приближение колёсиком (когда в руке ничего нет)")]
        public bool allowZoom = true;
        [Tooltip("FOV при максимальном приближении = FOV точки × это число")]
        [Range(0.2f, 1f)] public float maxZoomFovFactor = 0.45f;
        [Tooltip("сколько щелчков колёсика от обычного вида до максимального приближения")]
        [Min(1)] public int zoomSteps = 4;
        [Min(0.1f)] public float zoomSmoothing = 10f;
        [Tooltip("сбрасывать приближение при переходе к другой точке")]
        public bool resetZoomOnMove = true;
        [Tooltip("в приближении курсором можно осмотреть весь исходный кадр (камера поворачивается сильнее)")]
        public bool zoomLookAround = true;

        [Header("переход с предметом в руке")]
        [Tooltip("если назначен - пока тащишь предмет, наведи его на кнопку и подожди, камера перейдёт")]
        public DragController dragController;
        [Min(0f)] public float dragHoverDelay = 0.5f;

        /// <summary>текущая точка (во время перехода - та, куда летим).</summary>
        public CameraViewpoint Current { get; private set; }
        public bool IsMoving { get; private set; }

        /// <summary>0..1 - сколько осталось держать предмет над кнопкой. можно рисовать заполнение.</summary>
        public float DragHoverProgress { get; private set; }

        /// <summary>камера начала лететь к точке.</summary>
        public event Action<CameraViewpoint> MoveStarted;
        /// <summary>камера прилетела в точку.</summary>
        public event Action<CameraViewpoint> ViewpointChanged;

        Camera cam;
        /// <summary>жёстко держать камеру в позе точки обзора (монитор/радио), без sway и осмотра мышью.</summary>
        public bool freezeView;

        int viewHoldCount;
        Vector3 holdPosition;
        Quaternion holdRotation;
        float holdFov;

        /// <summary>камера сейчас удерживается в позе на момент вызова HoldCurrentView().</summary>
        public bool ViewHeld => viewHoldCount > 0;

        /// <summary>зафиксировать камеру именно там, где она находится сейчас (меню, архив писем).</summary>
        public void HoldCurrentView()
        {
            if (viewHoldCount++ > 0) return;
            holdPosition = transform.position;
            holdRotation = transform.rotation;
            holdFov = cam != null ? cam.fieldOfView : baseFov;
        }

        /// <summary>снять фиксацию. если камера была зафиксирована другим режимом, он продолжит действовать.</summary>
        public void ReleaseCurrentView()
        {
            if (viewHoldCount > 0) viewHoldCount--;
        }

        Vector3 basePosition;
        Quaternion baseRotation;
        float baseFov;
        float swayMul = 1f;
        Vector2 sway;
        float zoom;       // 0 - обычный вид, 1 - максимальное приближение
        float zoomTarget;

        /// <summary>0..1 - насколько сейчас приближена камера.</summary>
        public float Zoom => zoom;
        Button hoveredButton;
        float hoverTimer;

        void Awake()
        {
            cam = GetComponent<Camera>();
            Hook(leftButton, ViewDirection.Left);
            Hook(rightButton, ViewDirection.Right);
            Hook(upButton, ViewDirection.Up);
            Hook(downButton, ViewDirection.Down);
            StyleArrowButton(leftButton);
            StyleArrowButton(rightButton);
            StyleArrowButton(upButton);
            StyleArrowButton(downButton);


            if (downButton != null)
            {
                var arrow = downButton.transform.Find("Стрелка");
                if (arrow != null)
                {
                    dialogueArrowLabel = arrow;
                    dialogueArrowBaseAngle = arrow.localEulerAngles.z;
                }
                else
                {
                    var label = downButton.GetComponentInChildren<Text>();
                    dialogueArrowLabel = label != null ? label.transform : downButton.transform;
                    dialogueArrowBaseAngle = dialogueArrowLabel.localEulerAngles.z;
                }
            }
        }

        void Hook(Button b, ViewDirection dir)
        {
            if (b != null) b.onClick.AddListener(() => Move(dir));
        }

        void StyleArrowButton(Button button)
        {
            if (button == null) return;
            // Убираем белую плашку кнопки: остаётся только сама стрелка.
            var background = button.GetComponent<Image>();
            if (background != null)
            {
                button.transition = Selectable.Transition.None;
                background.color = Color.clear;
                background.raycastTarget = true;
            }
            RectTransform arrow = null;
            foreach (Transform child in button.transform)
            {
                var image = child.GetComponent<Image>();
                if (image != null)
                {
                    if (arrowSprite != null) image.sprite = arrowSprite;
                    arrow = child as RectTransform;
                    break;
                }
            }
            if (arrow != null) arrow.sizeDelta = new Vector2(96f, 96f);
        }

        void Start()
        {
            if (startViewpoint != null)
            {
                SnapTo(startViewpoint);
            }
            else
            {
                Debug.LogWarning("[CameraNavigator] не задана стартовая точка (startViewpoint).", this);
                basePosition = transform.position;
                baseRotation = transform.rotation;
                baseFov = cam.fieldOfView;
                RefreshButtons();
            }
        }

        // эти методы удобно вызывать из кода / анимаций / OnClick, если нужно.
        public void MoveLeft() => Move(ViewDirection.Left);
        public void MoveRight() => Move(ViewDirection.Right);
        public void MoveUp() => Move(ViewDirection.Up);
        public void MoveDown() => Move(ViewDirection.Down);

        Canvas navCanvas;
        /// <summary>спрятать/показать экранные стрелки навигации (например, на начальном экране).</summary>
        public void SetHudVisible(bool visible)
        {
            if (navCanvas == null && leftButton != null) navCanvas = leftButton.GetComponentInParent<Canvas>();
            if (navCanvas != null) navCanvas.enabled = visible;
            if (visible) RefreshButtons();
        }

        public bool CanMove(ViewDirection dir)
        {
            return viewHoldCount == 0 && !freezeView && !IsMoving && !IsOverridden && Current != null && Current.GetNeighbor(dir) != null;
        }

        /// <summary>переход только к соседу - то, что вызывают кнопки.</summary>
        public void Move(ViewDirection dir)
        {
            // Нижняя стрелка больше никогда не двигает камеру: она только
            // сворачивает/разворачивает диалог у окна.
            if (dir == ViewDirection.Down) { TryToggleDialogue(); return; }
            if (!CanMove(dir)) return;
            StartCoroutine(MoveRoutine(Current.GetNeighbor(dir)));
        }

        Transform dialogueArrowLabel;
        float dialogueArrowAngle, dialogueArrowVelocity, dialogueArrowBaseAngle;

        /// <summary>У окна нижняя стрелка управляет диалогом, а не камерой.</summary>
        bool TryToggleDialogue()
        {
            if (!dialogueArrow) return false;
            var ui = GameUI.Instance;
            if (ui == null || !ui.DialogueAvailable) return false;
            ui.SetDialogueCollapsed(!ui.DialogueCollapsed);
            return true;
        }

        /// <summary>Плавно поворачивает стрелку: вниз — диалог открыт, вверх — свёрнут.</summary>
        void UpdateDialogueArrow()
        {
            // Нижняя стрелка убрана: диалог сворачивается крестиком,
            // а раскрывается кнопкой «Показать диалог».
            if (downButton != null && downButton.gameObject.activeSelf)
                downButton.gameObject.SetActive(false);
        }

        /// <summary>плавный переход в любую точку (для сюжета: «клиент пришёл - смотрим в окно»).</summary>
        public void GoTo(CameraViewpoint target) => GoTo(target, false);

        /// <summary>
        /// Плавный переход в точку. interrupt=true останавливает текущий
        /// переход/возврат из приближения и сразу начинает новый плавный полёт.
        /// </summary>
        public void GoTo(CameraViewpoint target, bool interrupt)
        {
            if (target == null || target == Current || viewHoldCount > 0 || freezeView || IsOverridden) return;
            if (IsMoving && !interrupt) return;
            if (interrupt) StopAllCoroutines();
            StartCoroutine(MoveRoutine(target));
        }

        // ---------- внешнее управление камерой (мини-игры: разрез скотча и т.п.) ----------

        /// <summary>камерой сейчас управляет внешний скрипт (кнопки спрятаны, покачивания и зума нет).</summary>
        public bool IsOverridden { get; private set; }
        /// <summary>камера в текущей точке зафиксирована (CameraViewpoint.lockCamera).</summary>
        bool Locked => Current != null && Current.lockCamera && !IsOverridden;
        /// <summary>сколько поз «под» текущей (0 - одна, вернётся в точку обзора).</summary>
        public int OverrideDepth => IsOverridden ? overrideStack.Count + 1 : 0;

        struct OverridePose { public Vector3 pos; public Quaternion rot; public float fov; }
        readonly System.Collections.Generic.Stack<OverridePose> overrideStack = new System.Collections.Generic.Stack<OverridePose>();
        Vector3 overridePos; Quaternion overrideRot; float overrideFov;

        /// <summary>вернуться в точку обзора, сбросив все вложенные позы.</summary>
        public void EndAllOverrides()
        {
            overrideStack.Clear();
            EndOverride();
        }

        /// <summary>плавно увести камеру в произвольную позу. вернуть обратно - EndOverride().</summary>
        public void BeginOverride(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            // уже в чужой позе (например, приблизились к столу, а теперь режем скотч) - запоминаем её, EndOverride вернёт.
            if (IsOverridden) overrideStack.Push(new OverridePose { pos = overridePos, rot = overrideRot, fov = overrideFov });
            overridePos = position; overrideRot = rotation; overrideFov = fieldOfView;
            StopAllCoroutines();
            IsOverridden = true;
            ResetHover();
            zoomTarget = 0f;
            StartCoroutine(OverrideRoutine(position, rotation, fieldOfView));
        }

        /// <summary>
        /// мгновенно поставить камеру в позу (без плавного перехода).
        /// Нужно для старта игры: монитор должен быть в кадре с первого кадра.
        /// </summary>
        public void SnapOverride(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            StopAllCoroutines();
            overridePos = position;
            overrideRot = rotation;
            overrideFov = fieldOfView;
            IsOverridden = true;
            IsMoving = false;
            freezeView = true;
            zoom = 0f;
            zoomTarget = 0f;
            sway = Vector2.zero;
            look = 0f;
            basePosition = position;
            baseRotation = rotation;
            baseFov = fieldOfView;
            transform.SetPositionAndRotation(position, rotation);
            if (cam != null) cam.fieldOfView = fieldOfView;
            ResetHover();
            RefreshButtons();
        }

        /// <summary>вернуть камеру в текущую точку обзора.</summary>
        public void EndOverride()
        {
            if (!IsOverridden) return;
            freezeView = false;
            if (overrideStack.Count > 0)
            {
                var p = overrideStack.Pop();
                overridePos = p.pos; overrideRot = p.rot; overrideFov = p.fov;
                StopAllCoroutines();
                StartCoroutine(OverrideRoutine(p.pos, p.rot, p.fov));
                return;
            }
            IsOverridden = false;
            StopAllCoroutines();
            if (Current != null) StartCoroutine(MoveRoutine(Current));
            else { IsMoving = false; RefreshButtons(); }
        }

        IEnumerator OverrideRoutine(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            IsMoving = true;
            RefreshButtons();

            Vector3 fromPos = basePosition;
            Quaternion fromRot = baseRotation;
            float fromFov = baseFov;
            float fromMul = swayMul;

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / transitionDuration;
                float k = transitionCurve.Evaluate(Mathf.Clamp01(t));
                basePosition = Vector3.LerpUnclamped(fromPos, position, k);
                baseRotation = Quaternion.SlerpUnclamped(fromRot, rotation, k);
                baseFov = Mathf.LerpUnclamped(fromFov, fieldOfView, k);
                swayMul = Mathf.Lerp(fromMul, 0f, k);
                yield return null;
            }

            basePosition = position;
            baseRotation = rotation;
            baseFov = fieldOfView;
            swayMul = 0f;
            IsMoving = false;
        }

        /// <summary>мгновенно поставить камеру в точку.</summary>
        public void SnapTo(CameraViewpoint target)
        {
            if (target == null) return;
            StopAllCoroutines();
            IsMoving = false;
            Current = target;
            basePosition = target.transform.position;
            baseRotation = target.transform.rotation;
            baseFov = target.fieldOfView;
            swayMul = target.swayMultiplier;
            if (resetZoomOnMove) { zoomTarget = 0f; zoom = 0f; }
            RefreshButtons();
            ViewpointChanged?.Invoke(Current);
        }

        IEnumerator MoveRoutine(CameraViewpoint target)
        {
            IsMoving = true;
            Current = target;
            if (resetZoomOnMove) zoomTarget = 0f;
            RefreshButtons();
            MoveStarted?.Invoke(target);

            Vector3 fromPos = basePosition;
            Quaternion fromRot = baseRotation;
            float fromFov = baseFov;
            float fromMul = swayMul;

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / transitionDuration;
                float k = transitionCurve.Evaluate(Mathf.Clamp01(t));
                basePosition = Vector3.LerpUnclamped(fromPos, target.transform.position, k);
                baseRotation = Quaternion.SlerpUnclamped(fromRot, target.transform.rotation, k);
                baseFov = Mathf.LerpUnclamped(fromFov, target.fieldOfView, k);
                swayMul = Mathf.Lerp(fromMul, target.swayMultiplier, k);
                yield return null;
            }

            basePosition = target.transform.position;
            baseRotation = target.transform.rotation;
            baseFov = target.fieldOfView;
            swayMul = target.swayMultiplier;

            IsMoving = false;
            RefreshButtons();
            ViewpointChanged?.Invoke(target);
        }

        void LateUpdate()
        {
            UpdateDialogueArrow();

            // Меню/архив держат камеру ровно в той позе, в которой её застал клик.
            // Это важнее freezeView, чтобы разные коробки не получали один общий ракурс.
            if (viewHoldCount > 0)
            {
                transform.SetPositionAndRotation(holdPosition, holdRotation);
                if (cam != null) cam.fieldOfView = holdFov;
                return;
            }

            if (freezeView)
            {
                transform.SetPositionAndRotation(basePosition, baseRotation);
                if (cam != null) cam.fieldOfView = baseFov;
                return;
            }
            UpdateZoom();
            UpdateSway();

            float fov = baseFov * Mathf.Lerp(1f, maxZoomFovFactor, zoom);

            // в приближении даём повернуть камеру сильнее, чтобы курсором можно было осмотреть весь исходный кадр.
            float extraPitch = zoomLookAround ? (baseFov - fov) * 0.5f : 0f;
            float extraYaw = extraPitch * cam.aspect;

            float mul = swayMul;
            Quaternion swayRot = Quaternion.Euler(
                -sway.y * (swayPitch * mul + extraPitch),
                sway.x * (swayYaw * mul + extraYaw),
                0f);
            Vector3 shift = baseRotation * new Vector3(sway.x, sway.y, 0f) * (swayShift * mul);

            // взгляд вверх-вниз - вокруг горизонтальной оси камеры, до покачивания.
            Quaternion lookRot = Quaternion.Euler(-look, 0f, 0f);

            transform.SetPositionAndRotation(basePosition + shift, baseRotation * lookRot * swayRot);
            cam.fieldOfView = fov;

            UpdateDragHover();
        }

        bool ItemInHand => dragController != null && dragController.IsDragging;
        bool RotatingItem => dragController != null && dragController.IsRotating;

        void UpdateZoom()
        {
            // с предметом в руке колёсико двигает предмет (это делает DragController).
            if (freezeView || Locked) zoomTarget = 0f;
            else if (allowZoom && !IsMoving && !ItemInHand && !IsOverridden)
            {
                float s = MouseInput.ScrollSteps;
                if (s != 0f) zoomTarget = Mathf.Clamp01(zoomTarget + s / zoomSteps);
            }
            if (!allowZoom) zoomTarget = 0f;

            float k = 1f - Mathf.Exp(-zoomSmoothing * Time.unscaledDeltaTime);
            zoom = Mathf.Lerp(zoom, zoomTarget, k);
        }

        /// <summary>сбросить приближение (например, когда начался диалог).</summary>
        public void ResetZoom() => zoomTarget = 0f;

        void UpdateSway()
        {
            // пока игрок крутит предмет на пкм, мышь занята - камеру не трогаем.
            if (RotatingItem) return;

            Vector2 target = Vector2.zero;
            if (!IsOverridden && !Locked && Application.isFocused && MouseInput.IsInsideScreen && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 p = MouseInput.Position;
                float nx = p.x / Screen.width * 2f - 1f;
                float ny = p.y / Screen.height * 2f - 1f;
                // в приближении мёртвая зона сжимается, чтобы можно было осматривать и центр.
                float dz = swayDeadZone * (1f - zoom);
                target = new Vector2(DeadZone(nx, dz), DeadZone(ny, dz));
            }

            float k = 1f - Mathf.Exp(-swaySmoothing * Time.unscaledDeltaTime);
            sway = Vector2.Lerp(sway, target, k);

            // взгляд вверх-вниз: чем ближе курсор к верхнему/нижнему краю, тем сильнее наклон.
            float lookTarget = 0f;
            if (allowLookUpDown && !Locked && !IsOverridden && Application.isFocused && MouseInput.IsInsideScreen && Screen.height > 0)
            {
                float ny = MouseInput.Position.y / Screen.height * 2f - 1f;
                float t = Mathf.Clamp01((Mathf.Abs(ny) - lookStart) / Mathf.Max(0.01f, 1f - lookStart));
                t = Mathf.Pow(t, lookCurve);
                lookTarget = ny > 0f ? t * lookUpAngle : -t * lookDownAngle;
            }
            float kl = 1f - Mathf.Exp(-lookSmoothing * Time.unscaledDeltaTime);
            look = Mathf.Lerp(look, lookTarget, kl);
        }

        /// <summary>текущий наклон взгляда (градусы): &gt;0 - вверх, &lt;0 - вниз.</summary>
        public float LookPitch => look;
        float look;

        static float DeadZone(float v, float dz)
        {
            float a = Mathf.Abs(v);
            if (a <= dz) return 0f;
            return Mathf.Sign(v) * Mathf.Clamp01((a - dz) / (1f - dz));
        }

        void RefreshButtons()
        {
            SetButton(leftButton, ViewDirection.Left);
            SetButton(rightButton, ViewDirection.Right);
            SetButton(upButton, ViewDirection.Up);
            // downButton не привязан к точке обзора: им управляет диалог.
        }

        void SetButton(Button b, ViewDirection dir)
        {
            if (b == null) return;
            bool exists = !IsOverridden && Current != null && Current.GetNeighbor(dir) != null;
            if (hideUnavailableButtons)
            {
                b.gameObject.SetActive(exists);
                b.interactable = !IsMoving;
            }
            else
            {
                b.interactable = exists && !IsMoving;
            }
        }

        // ---------- переход, пока держишь предмет ----------

        void UpdateDragHover()
        {
            if (!ItemInHand || RotatingItem || IsMoving || IsOverridden)
            {
                ResetHover();
                return;
            }

            Vector2 mouse = MouseInput.Position;
            Button over = null;
            ViewDirection dir = ViewDirection.Left;

            if (IsOver(leftButton, mouse)) { over = leftButton; dir = ViewDirection.Left; }
            else if (IsOver(rightButton, mouse)) { over = rightButton; dir = ViewDirection.Right; }
            else if (IsOver(upButton, mouse)) { over = upButton; dir = ViewDirection.Up; }

            if (over != hoveredButton)
            {
                hoveredButton = over;
                hoverTimer = 0f;
            }

            if (over == null)
            {
                DragHoverProgress = 0f;
                return;
            }

            hoverTimer += Time.deltaTime;
            DragHoverProgress = dragHoverDelay > 0f ? Mathf.Clamp01(hoverTimer / dragHoverDelay) : 1f;

            if (hoverTimer >= dragHoverDelay)
            {
                Move(dir);
                ResetHover();
            }
        }

        void ResetHover()
        {
            hoveredButton = null;
            hoverTimer = 0f;
            DragHoverProgress = 0f;
        }

        static bool IsOver(Button b, Vector2 screenPos)
        {
            if (b == null || !b.gameObject.activeInHierarchy || !b.interactable) return false;
            var rt = (RectTransform)b.transform;
            var canvas = b.GetComponentInParent<Canvas>();
            Camera uiCam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, uiCam);
        }
    }
}
