using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// рулон скотча. когда игрок несёт его в руке и касается шва разрезанной коробки с закрытыми крышками,
    /// запускается заклеивание: рулон катится по шву, за ним тянется лента.
    /// если задан spinPart (рулон внутри диспенсера) - крутится только он, а корпус едет ровно.
    /// </summary>
    public class TapeRoll : RailTool
    {
        [Tooltip("ось рулона (локально). для цилиндра Unity - Y")]
        public Vector3 axisLocal = Vector3.up;
        [Tooltip("внешний радиус рулона (м)")]
        public float radius = 0.06f;
        [Tooltip("что крутится при заклеивании (необязательно). пусто - вращается весь объект")]
        public Transform spinPart;

        [Header("визуалы")]
        public GameObject uprightVisual;
        public GameObject flatVisual;
        public Vector3 uprightVisualEuler = new Vector3(0f, -180f, 82f);
        [Tooltip("высота центра вертикального рулона над верхом коробки")]
        public float railHeight = 0.060f;
        [Tooltip("сдвиг рулона вправо от шва, если смотреть от начала заклейки (м)")]
        public float sealSideOffset = 0.015f;

        float rollDeg;
        Quaternion spinRest = Quaternion.identity;
        AreaLimit areaLimit;
        bool resting = true;

        protected override void Awake()
        {
            base.Awake();
            if (spinPart != null) spinRest = spinPart.localRotation;
            if (uprightVisual == null)
            {
                Transform t = transform.Find("PackingTape_Upright");
                if (t != null) uprightVisual = t.gameObject;
            }
            if (flatVisual == null)
            {
                Transform t = transform.Find("PackingTape_Flat");
                if (t != null) flatVisual = t.gameObject;
            }
            areaLimit = GetComponent<AreaLimit>();
            if (Draggable != null)
            {
                Draggable.onPickedUp.AddListener(OnPickedUp);
                Draggable.onDropped.AddListener(OnDropped);
            }
        }

        void Start()
        {
            ApplyVisualState(false);
        }

        void ApplyVisualState(bool upright)
        {
            if (uprightVisual != null) uprightVisual.SetActive(upright);
            if (flatVisual != null) flatVisual.SetActive(!upright);

            if (upright && uprightVisual != null)
                uprightVisual.transform.localEulerAngles = uprightVisualEuler;
        }

        void OnPickedUp()
        {
            // Шаг 2: не трогаем isKinematic. В clickToHold DragController.PickUp
            // уже сделал тело kinematic, и переключение обратно ломало удержание.
            resting = false;
            if (rb != null)
            {
                rb.detectCollisions = false;
            }
            if (areaLimit != null) areaLimit.enabled = false;
            ApplyVisualState(true);
        }

        void OnDropped()
        {
            if (rb != null) rb.detectCollisions = true;
            if (areaLimit != null) areaLimit.enabled = true;
            resting = true;
            ApplyVisualState(false);
        }

        Quaternion AxisToWorld(Vector3 axisWorld, Vector3 refWorld)
        {
            // любая перпендикулярная оси локальная опора - чтобы поворот был однозначным.
            Vector3 a = axisLocal.normalized;
            Vector3 perp = Mathf.Abs(Vector3.Dot(a, Vector3.forward)) < 0.9f ? Vector3.forward : Vector3.right;
            perp = Vector3.ProjectOnPlane(perp, a).normalized;
            return Quaternion.LookRotation(axisWorld, refWorld) * Quaternion.Inverse(Quaternion.LookRotation(a, perp));
        }

        [Tooltip("какая локальная ось диспенсера смотрит вверх, когда он едет по шву (если задан spinPart)")]
        public Vector3 uprightLocal = Vector3.up;

        /// <summary>ось рулона - вдоль axisWorld, корпус стоит ровно (uprightLocal - вверх).</summary>
        Quaternion Upright(Vector3 axisWorld, Vector3 upWorld)
        {
            return Quaternion.LookRotation(axisWorld, upWorld) * Quaternion.Inverse(Quaternion.LookRotation(axisLocal.normalized, uprightLocal));
        }

        protected override void GetRailPose(Vector3 point, Vector3 dir, Vector3 up, float progressMeters,
                                            out Vector3 position, out Quaternion rotation)
        {
            // ось рулона - поперёк шва; рулон стоит на ленте и катится вперёд.
            Vector3 side = Vector3.Cross(up, dir).normalized;
            rollDeg = progressMeters / Mathf.Max(0.005f, radius) * Mathf.Rad2Deg;
            if (spinPart != null) rotation = Upright(side, up);
            else rotation = Quaternion.AngleAxis(rollDeg, side) * AxisToWorld(side, up);
            // side = вправо, если смотреть от начала шва к концу.
            position = point + up * railHeight + side * sealSideOffset;
        }

        protected override Quaternion GetRestRotation(Vector3 dir)
        {
            // без отдельного рулона (просто цилиндр) кладём плашмя: ось вертикально. диспенсер - ставим ровно.
            Vector3 d = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (d.sqrMagnitude < 1e-4f) d = Vector3.forward;
            if (spinPart != null) return Upright(Vector3.Cross(Vector3.up, d.normalized), Vector3.up);
            return AxisToWorld(Vector3.up, d.normalized);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();

            bool upright = IsOnRail || (!resting && Draggable != null && Draggable.IsBeingDragged);
            ApplyVisualState(upright);

            if (spinPart != null && IsOnRail)
                spinPart.localRotation = spinRest * Quaternion.AngleAxis(-rollDeg, axisLocal);
        }

        /// <summary>
        /// Совместимость с текущим TapedBox: после работы кладём рулон на поверхность.
        /// В старой версии нет отдельных flat/upright визуалов.
        /// </summary>
        public void PlaceFlatOn(Vector3 surfacePoint, Quaternion rotation)
        {
            resting = true;
            ApplyVisualState(false);
            transform.SetPositionAndRotation(surfacePoint, rotation);

            // Старый PlaceFlatOn ставил корень ровно в точку поверхности.
            // У текущей плоской модели центр смещён вниз, поэтому рулон уходил
            // внутрь стола и становился невидимым/недоступным для клика.
            if (flatVisual != null)
            {
                Bounds b = new Bounds();
                bool has = false;
                foreach (var r in flatVisual.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (!has) { b = r.bounds; has = true; }
                    else b.Encapsulate(r.bounds);
                }
                if (has)
                {
                    Vector3 p = transform.position;
                    p.y += surfacePoint.y + 0.002f - b.min.y;
                    transform.position = p;
                }
            }

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.detectCollisions = true;
                rb.position = transform.position;
                rb.rotation = transform.rotation;
            }
        }
    }
}
