using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PostOffice.Controls
{
    /// <summary>
    /// вешается на камеру. Drag-and-Drop в стиле R.E.P.O.:
    ///  • лкм по предмету - взять, двигать мышью - предмет следует за курсором
    ///    (ложится на стол/полку под курсором или висит в воздухе на «длине руки»);
    ///  • зажать пкм и двигать мышь - вращать предмет;
    ///  • колёсико - приблизить / отдалить предмет;
    ///  • отпустить лкм - предмет падает с физикой.
    /// предмет двигается через физику, поэтому не проходит сквозь стены и стол.
    /// </summary>
    public partial class DragController : MonoBehaviour
    {
        [Tooltip("камера, из которой пускаются лучи. пусто - камера на этом же объекте или Camera.main")]
        public Camera cam;

        [Header("что можно хватать")]
        public LayerMask pickMask = ~0;
        [Min(0.1f)] public float maxPickDistance = 6f;

        [Header("над чем скользит предмет")]
        [Tooltip("слои поверхностей: стол, полки, весы, пол, другие посылки")]
        public LayerMask surfaceMask = ~0;
        [Tooltip("на сколько приподнимать предмет над поверхностью, пока держишь (м)")]
        public float liftHeight = 0.08f;

        [Header("дистанция (колёсико)")]
        [Tooltip("ближе этого к камере предмет не подтянуть (м)")]
        [Min(0.1f)] public float minHoldDistance = 0.4f;
        [Tooltip("дальше этого предмет не оттолкнуть (м)")]
        [Min(0.1f)] public float maxHoldDistance = 4f;
        [Tooltip("на сколько метров сдвигает один щелчок колёсика")]
        public float scrollDistanceStep = 0.15f;
        [Tooltip("запас «длины руки» при захвате, чтобы предмет сразу скользил по столу, а не висел в воздухе (м)")]
        public float pickupReachBonus = 0.3f;
        [Tooltip("зазор между ближней гранью предмета и ближней плоскостью камеры (м). " +
                 "не даёт подтянуть большой предмет так близко, что камера «заглядывает» внутрь него")]
        [Min(0f)] public float nearClipMargin = 0.05f;

        [Header("вращение (зажать пкм)")]
        [Tooltip("градусов поворота на пиксель движения мыши")]
        public float rotateSensitivity = 0.35f;
        [Tooltip("прятать курсор, пока крутишь предмет, и возвращать его на место после")]
        public bool lockCursorWhileRotating = true;

        [Header("движение")]
        [Tooltip("насколько резко предмет догоняет курсор")]
        public float followStrength = 18f;
        [Tooltip("макс. скорость предмета в руке (м/с)")]
        public float maxFollowSpeed = 8f;
        [Tooltip("если предмет застрял и отстал больше чем на это расстояние - телепортировать к курсору")]
        public float teleportDistance = 1.5f;
        [Tooltip("макс. скорость при отпускании - чтобы посылки не улетали в стену")]
        public float maxThrowSpeed = 2.5f;
        [Tooltip("насколько быстро предмет доворачивается до нужного поворота")]
        public float rotationSpeed = 12f;
        [Tooltip("макс. скорость предмета в руке, пока он касается подвижного тела (м/с)")]
        public float contactMaxSpeed = 0.8f;
        [Tooltip("макс. ускорение предмета в руке, пока он касается подвижного тела (м/с²). " +
                 "маленькое - предмет мягко упирается и не гонит коробку по столу")]
        public float contactMaxAcceleration = 6f;
        [Tooltip("макс. скорость доворота предмета в руке, пока он касается подвижного тела (рад/с)")]
        public float contactMaxAngularSpeed = 3f;

        [Header("курсор (необязательно)")]
        public Texture2D hoverCursor;
        public Texture2D grabCursor;
        public Vector2 cursorHotspot = new Vector2(16f, 16f);

        public Draggable Current { get; private set; }
        public Draggable Hovered { get; private set; }
        public bool IsDragging => Current != null || held != null;
        /// <summary>игрок сейчас крутит предмет (зажата пкм).</summary>
        public bool IsRotating { get; private set; }
        /// <summary>текущая «длина руки» - на каком расстоянии от камеры держится предмет.</summary>
        public float HoldDistance => holdDistance;

        public event Action<Draggable> PickedUp;
        public event Action<Draggable> Dropped;

        Rigidbody rb;
        Vector3 targetPosition;
        Quaternion targetRotation;
        float holdDistance;
        float itemRadius; // радиус предмета от центра его bounds - считается при захвате

        bool savedUseGravity;
        RigidbodyInterpolation savedInterpolation;
        CollisionDetectionMode savedCollisionMode;
        float savedMaxAngularVelocity;

        // вращение
        bool cursorLockedByUs;
        CursorLockMode savedLockMode;
        bool savedCursorVisible;
        Vector2 cursorBeforeRotate;
        int skipDeltaFrames;
        int freezeTargetFrames;

        readonly RaycastHit[] hits = new RaycastHit[32];

        enum CursorKind { Default, Hover, Grab }
        CursorKind cursorKind = CursorKind.Default;

        void Awake()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null) cam = Camera.main;
        }

        void OnDisable()
        {
            if (held != null) CancelHold();
            if (Current != null) Release();
            SetHovered(null);
            if (cursorKind != CursorKind.Default)
            {
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                cursorKind = CursorKind.Default;
            }
        }

        void Update()
        {
            if (cam == null) return;
            if (clickToHold) { UpdateHold(); UpdateCursor(); return; }

            if (IsDragging)
            {
                // отпустили лкм, предмет удалили/выключили или запретили брать - бросаем.
                if (Current == null || !Current.isActiveAndEnabled || !Current.canBeDragged || !MouseInput.LeftHeld)
                {
                    Release();
                }
                else if (Current.CustomDrag != null)
                {
                    // предмет двигается сам (крышка на петле) - только передаём луч от курсора.
                    Current.CustomDrag.UpdateCustomDrag(cam.ScreenPointToRay(MouseInput.Position));
                }
                else
                {
                    HandleRotation();
                    HandleScrollDistance();

                    // пока крутим - предмет стоит на месте (мышь занята вращением).
                    if (!IsRotating)
                    {
                        if (freezeTargetFrames > 0) freezeTargetFrames--;
                        else UpdateTarget();
                    }
                }
            }
            else
            {
                RaycastHit hit = default;
                Draggable under = PointerOverUI() ? null : RaycastDraggable(out hit);
                SetHovered(under);

                if (under != null && MouseInput.LeftPressedThisFrame)
                    BeginDrag(under, hit);
            }

            UpdateCursor();
        }

        void FixedUpdate()
        {
            if (Current == null) return;
            if (Current != null && Current.CustomDrag != null) return;
            if (rb == null || Current == null) { Release(); return; }

            Vector3 toTarget = targetPosition - rb.position;
            if (toTarget.magnitude > teleportDistance && Current.allowTeleport)
            {
                rb.position = targetPosition;
                SetVelocity(rb, Vector3.zero);
            }
            else
            {
                float maxSpeed = Current.maxDragSpeed > 0f ? Mathf.Min(Current.maxDragSpeed, maxFollowSpeed) : maxFollowSpeed;
                float maxAccel = Current.maxDragAcceleration;

                // упёрся в подвижное тело (коробку, другой предмет) - «рука» становится мягкой:
                // иначе предмет толкает с бесконечной силой и гонит коробку по столу.
                bool soft = Current.TouchingDynamicBody;
                if (soft)
                {
                    maxSpeed = Mathf.Min(maxSpeed, contactMaxSpeed);
                    maxAccel = maxAccel > 0f ? Mathf.Min(maxAccel, contactMaxAcceleration) : contactMaxAcceleration;
                }

                Vector3 desired = Vector3.ClampMagnitude(toTarget * followStrength, maxSpeed);
                if (maxAccel > 0f)
                    desired = Vector3.MoveTowards(GetVelocity(rb), desired, maxAccel * Time.fixedDeltaTime);
                SetVelocity(rb, desired);
            }

            // детали на шарнире (крышки коробки) поворачивает сам шарнир.
            if (!Current.controlRotation) return;

            // поворот - через угловую скорость, чтобы физика оставалась честной.
            Quaternion delta = targetRotation * Quaternion.Inverse(rb.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (Mathf.Abs(angle) > 0.05f && !float.IsNaN(axis.x) && !float.IsInfinity(axis.x))
            {
                Vector3 w = axis * (angle * Mathf.Deg2Rad * rotationSpeed);
                if (Current.TouchingDynamicBody) w = Vector3.ClampMagnitude(w, contactMaxAngularSpeed);
                rb.angularVelocity = w;
            }
            else
                rb.angularVelocity = Vector3.zero;
        }

        // ---------- взять / отпустить ----------

        void BeginDrag(Draggable d, RaycastHit hit)
        {
            if (d.CustomDrag != null)
            {
                Current = d;
                rb = null;
                d.CustomDrag.BeginCustomDrag(cam.ScreenPointToRay(MouseInput.Position));
                d.NotifyPickedUp();
                PickedUp?.Invoke(d);
                return;
            }

            Current = d;
            rb = d.Body;

            var contentBox = d.GetComponent<TapedBox>();
            if (contentBox != null) contentBox.BeginCarryContents();

            savedUseGravity = rb.useGravity;
            savedInterpolation = rb.interpolation;
            savedCollisionMode = rb.collisionDetectionMode;
            savedMaxAngularVelocity = rb.maxAngularVelocity;

            rb.isKinematic = false; // если предмет был закреплён - после захвата он становится обычным
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.maxAngularVelocity = Mathf.Max(savedMaxAngularVelocity, 25f);
            rb.WakeUp();

            Bounds pickBounds = d.GetWorldBounds();
            itemRadius = pickBounds.extents.magnitude;
            float toItem = Vector3.Distance(cam.transform.position, pickBounds.center);
            holdDistance = Mathf.Clamp(toItem + pickupReachBonus, MinHoldDistanceForItem, MaxHoldDistanceForItem);

            float yaw = rb.rotation.eulerAngles.y;
            targetRotation = d.keepUpright ? Quaternion.Euler(0f, yaw, 0f) : rb.rotation;
            freezeTargetFrames = 0;

            UpdateTarget();

            d.NotifyPickedUp();
            PickedUp?.Invoke(d);
        }

        /// <summary>принудительно отпустить предмет (например, когда начался диалог).</summary>
        public void Release()
        {
            if (IsRotating) StopRotating();

            Draggable d = Current;

            if (rb != null)
            {
                rb.useGravity = savedUseGravity;
                rb.interpolation = savedInterpolation;
                rb.collisionDetectionMode = savedCollisionMode;
                rb.maxAngularVelocity = savedMaxAngularVelocity;
                SetVelocity(rb, Vector3.ClampMagnitude(GetVelocity(rb), maxThrowSpeed));
            }

            Current = null;
            rb = null;

            if (d != null)
            {
                if (d.CustomDrag != null) d.CustomDrag.EndCustomDrag();
                var contentBox = d.GetComponent<TapedBox>();
                if (contentBox != null)
                {
                    contentBox.EndCarryContents(false);
                    contentBox.AlignUpright();
                }
                d.NotifyDropped();
                Dropped?.Invoke(d);
            }
        }

        // ---------- вращение на пкм ----------

        void HandleRotation()
        {
            bool rmb = MouseInput.RightHeld && Current.controlRotation;
            if (rmb && !IsRotating) StartRotating();
            else if (!rmb && IsRotating) StopRotating();

            if (!IsRotating) return;

            // первый кадр после блокировки курсора даёт «прыжок» - пропускаем.
            if (skipDeltaFrames > 0) { skipDeltaFrames--; return; }

            Vector2 d = MouseInput.Delta * rotateSensitivity;
            if (d.sqrMagnitude < 0.0001f) return;

            // крутим вокруг осей камеры: как будто взялся за ближнюю к тебе грань.
            Transform ct = cam.transform;
            targetRotation = Quaternion.AngleAxis(-d.x, ct.up)
                           * Quaternion.AngleAxis(d.y, ct.right)
                           * targetRotation;
        }

        void StartRotating()
        {
            IsRotating = true;
            cursorBeforeRotate = MouseInput.Position;
            skipDeltaFrames = 1;

            // прятать курсор имеет смысл, только если потом можем вернуть его на место.
            cursorLockedByUs = lockCursorWhileRotating && MouseInput.CanWarp;
            if (cursorLockedByUs)
            {
                savedLockMode = Cursor.lockState;
                savedCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void StopRotating()
        {
            IsRotating = false;
            if (cursorLockedByUs)
            {
                Cursor.lockState = savedLockMode;
                Cursor.visible = savedCursorVisible;
                MouseInput.WarpCursor(cursorBeforeRotate);
                cursorLockedByUs = false;
                freezeTargetFrames = 2; // пока курсор возвращается на место, предмет не дёргаем
            }
        }

        // ---------- приближение колёсиком ----------

        void HandleScrollDistance()
        {
            float s = MouseInput.ScrollSteps;
            if (s == 0f) return;

            // если предмет сейчас лежит на поверхности ближе «длины руки» - начинаем отсчёт от него,
            // чтобы первое прокручивание «к себе» сразу давало эффект.
            if (rb != null && s < 0f)
            {
                float current = Vector3.Distance(cam.transform.position, rb.position);
                holdDistance = Mathf.Min(holdDistance, current);
            }

            holdDistance = Mathf.Clamp(holdDistance + s * scrollDistanceStep, MinHoldDistanceForItem, MaxHoldDistanceForItem);
        }

        /// <summary>
        /// ближе этого центр предмета к камере не подпускаем: иначе ближняя грань большой
        /// коробки уходит за near clip plane и её видно насквозь.
        /// </summary>
        float MinHoldDistanceForItem =>
            Mathf.Max(minHoldDistance, itemRadius + (cam != null ? cam.nearClipPlane : 0f) + nearClipMargin);

        float MaxHoldDistanceForItem => Mathf.Max(maxHoldDistance, MinHoldDistanceForItem);

        // ---------- куда тянуть предмет ----------

        void UpdateTarget()
        {
            Ray ray = cam.ScreenPointToRay(clickToHold ? PointerPos : MouseInput.Position);
            Bounds b = Current.GetWorldBounds();
            Vector3 pivotOffset = rb.position - b.center;

            // по умолчанию - висит в воздухе на «длине руки».
            Vector3 center = ray.GetPoint(holdDistance);

            // Инструменты (нож/скотч) ведём в руке, а не «прилипаем» ими к столу:
            // иначе луч поверхности на краю стола/коробки переключает target между
            // воздухом и поверхностью, и инструмент дёргается по Y.
            bool isTool = Current != null && Current.GetComponent<RailTool>() != null;
            if (!isTool && RaycastSurface(ray, holdDistance + b.extents.magnitude + liftHeight, out RaycastHit hit))
            {
                Vector3 n = hit.normal;
                // не цепляемся за нижние/боковые грани стола и коробок
                if (n.y >= minSurfaceUp)
                {
                    Vector3 e = b.extents;
                    float extent = Mathf.Abs(n.x) * e.x + Mathf.Abs(n.y) * e.y + Mathf.Abs(n.z) * e.z;
                    Vector3 onSurface = hit.point + n * (extent + liftHeight);

                    // запас, чтобы target не переключался туда-сюда на границе поверхности
                    float surfaceDist = Vector3.Distance(ray.origin, onSurface);
                    if (surfaceDist < holdDistance - 0.02f && surfaceDist >= MinHoldDistanceForItem)
                        center = onSurface;
                }
            }

            targetPosition = center + pivotOffset;

            // Инструмент не должен уезжать под пол, даже если курсор увеличен
            // вниз/за край стола: держим его центр выше нижней границы рабочей зоны.
            if (isTool)
            {
                var limit = Current.GetComponent<AreaLimit>();
                if (limit != null)
                    targetPosition.y = Mathf.Max(targetPosition.y, limit.area.min.y + b.extents.y);
            }
        }

        bool RaycastSurface(Ray ray, float distance, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(ray, hits, distance, surfaceMask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.collider.attachedRigidbody == rb) continue; // сам предмет не считается поверхностью
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    best = h;
                    found = true;
                }
            }
            return found;
        }

        // ---------- наведение ----------

        Draggable RaycastDraggable(out RaycastHit hit)
        {
            hit = default;
            if (!MouseInput.IsInsideScreen && DebugPointer == null) return null;

            Ray ray = cam.ScreenPointToRay(clickToHold ? PointerPos : MouseInput.Position);
            if (!Physics.Raycast(ray, out hit, maxPickDistance, pickMask, QueryTriggerInteraction.Ignore))
                return null;

            // ищем ближайший Draggable вверх по иерархии от коллайдера: так находятся и части без своего Rigidbody (крышки).
            Draggable d = hit.collider.GetComponentInParent<Draggable>();
            if (d == null && hit.collider.attachedRigidbody != null) d = hit.collider.attachedRigidbody.GetComponent<Draggable>();
            // часть предмета, которую сейчас брать нельзя (закрытая крышка), - хватаем целый предмет.
            while (d != null && (!d.canBeDragged || !d.isActiveAndEnabled) && d.partOf != null && d.partOf != d)
                d = d.partOf;
            if (clickToHold && d != null) d = PreferItemInside(d, hit, ray);
            return (d != null && d.canBeDragged && d.isActiveAndEnabled) ? d : null;
        }

        void SetHovered(Draggable d)
        {
            if (Hovered == d) return;
            if (Hovered != null) Hovered.NotifyHoverExit();
            Hovered = d;
            if (Hovered != null) Hovered.NotifyHoverEnter();
        }

        static bool PointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        void UpdateCursor()
        {
            if (hoverCursor == null && grabCursor == null) return;

            CursorKind k = IsDragging ? CursorKind.Grab : (Hovered != null ? CursorKind.Hover : CursorKind.Default);
            if (k == cursorKind) return;
            cursorKind = k;

            Texture2D tex = null;
            if (k == CursorKind.Grab) tex = grabCursor != null ? grabCursor : hoverCursor;
            else if (k == CursorKind.Hover) tex = hoverCursor;

            Cursor.SetCursor(tex, tex != null ? cursorHotspot : Vector2.zero, CursorMode.Auto);
        }

        // ---------- совместимость Unity 2022 / Unity 6 ----------

        static Vector3 GetVelocity(Rigidbody r)
        {
#if UNITY_6000_0_OR_NEWER
            return r.linearVelocity;
#else
            return r.velocity;
#endif
        }

        static void SetVelocity(Rigidbody r, Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            r.linearVelocity = v;
#else
            r.velocity = v;
#endif
        }
    }
}
