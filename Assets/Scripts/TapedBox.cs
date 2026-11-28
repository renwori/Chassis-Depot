using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace PostOffice.Controls
{
    /// <summary>
    /// полая коробка, заклеенная скотчем.
    /// • нож (StationeryKnife) в руке коснулся скотча → камера встаёт над коробкой (слева, под углом), нож «на рельсах»,
    ///   игрок ведёт мышь вниз с зажатой лкм. пкм - отмена (прогресс сохраняется).
    /// • после разреза половинки скотча остаются на крышках, крышки открываются на петлях (FlapHinge) - их можно брать мышкой.
    /// • рулон скотча (TapeRoll) в руке коснулся шва при закрытых крышках → так же заклеиваем коробку обратно.
    /// • при старте внутри появляется случайный предмет из списка possibleItems.
    /// </summary>
    [RequireComponent(typeof(Draggable))]
    public class TapedBox : MonoBehaviour
    {
        public enum Work { None, Cut, Tape }

        [Header("части коробки (дочерние объекты)")]
        [Tooltip("скотч - тонкая полоска по шву между крышками")]
        public Transform tape;
        [Tooltip("крышки по обе стороны от скотча")]
        public Transform flapA;
        public Transform flapB;

        [Header("содержимое")]
        [Tooltip("из этого списка при старте выбирается случайный предмет. он появляется внутри, когда коробку вскроют, " +
                 "а до этого его вес уже входит в вес коробки")]
        public GameObject[] possibleItems;
        [Tooltip("выбрать случайное содержимое при старте")]
        public bool spawnContentsOnStart = true;
        [Tooltip("папка с префабами для кнопки «заполнить предметы из папки» (пкм по компоненту)")]
        public string itemsFolder = "Assets/Prefabs/BoxItems";
        [Tooltip("внутреннее пространство коробки в её локальных координатах (центр и размер)")]
        public Vector3 interiorCenter = Vector3.zero;
        public Vector3 interiorSize = new Vector3(0.86f, 0.84f, 0.86f);
        [Tooltip("масса предмета, если у префаба нет Rigidbody (кг)")]
        public float defaultItemMass = 0.5f;

        [Header("удержание содержимого")]
        [Tooltip("если предмет внутри коробки проскочил сквозь стенку или дно (а не вылетел через верх) - вернуть его внутрь")]
        public bool keepContentsInside = true;
        [Tooltip("макс. скорость коробки в руке (м/с)")]
        public float boxMaxDragSpeed = 5f;
        [Tooltip("макс. ускорение коробки в руке (м/с²) - тряска становится «тяжелее», предметы не выбивает")]
        public float boxMaxDragAcceleration = 45f;

        [Header("касание инструментом")]
        [Tooltip("насколько зона касания шире скотча (м)")]
        public float touchWidth = 0.15f;
        [Tooltip("высота зоны касания над швом (м). предмет в руке держится чуть над поверхностью")]
        public float touchHeight = 0.25f;
        [Tooltip("работать можно, только если шов смотрит вверх (1 - строго вверх, 0 - хоть набок)")]
        [Range(-1f, 1f)] public float minUpDot = 0.5f;

        [Header("камера (ракурс 3/4 сверху-сбоку)")]
        [Tooltip("высота камеры над горизонтом (градусы): 90 - строго сверху")]
        [Range(5f, 90f)] public float cameraElevation = 37f;
        [Tooltip("поворот камеры от бока коробки к ближнему концу шва (градусы): 0 - ровно сбоку")]
        [Range(-80f, 80f)] public float cameraYaw = 38f;
        [Tooltip("расстояние до центра коробки в длинах шва")]
        public float cameraDistance = 2f;

        [Header("разрез / заклеивание")]
        [Tooltip("максимальная скорость инструмента вдоль шва (длин шва в секунду)")]
        public float maxWorkSpeed = 1.2f;
        [Tooltip("Скорость появления полоски скотча. Меньше - лента появляется медленнее.")]
        public float tapeWorkSpeed = 1.3f;
        [Tooltip("Скорость движения модели рулона по коробке.")]
        public float tapeModelSpeed = 2.5f;
        [Tooltip("ширина прорези между половинками скотча (м)")]
        public float cutGap = 0.004f;
        [Tooltip("дополнительный зазор ленты над верхней плоскостью шва (м)")]
        public float tapeSurfaceOffset = 0.001f;
        public bool showHint = true;
        public string cutHint = "Зажмите ЛКМ и ведите нож вдоль скотча.   ПКМ - отмена";
        public string tapeHint = "Зажмите ЛКМ и ведите скотч вдоль шва.   ПКМ - отмена";

        [Header("крышки")]
        [Tooltip("толчок крышек в момент, когда скотч разрезан (град/с)")]
        public float flapKick = 120f;
        [Tooltip("затухание качания крышек")]
        public float flapDamping = 4f;
        [Tooltip("максимальный угол открытия крышек (260 - висят вдоль стенки)")]
        [Range(90f, 265f)] public float flapMaxAngle = 255f;

        [Header("события")]
        public UnityEvent onCutStarted = new UnityEvent();
        public UnityEvent onCutFinished = new UnityEvent();
        public UnityEvent onTapeFinished = new UnityEvent();

        [Tooltip("Держать коробку стоя: вращение по X/Z зафиксировано, Y (поворот вокруг вертикали) свободен.")]
        public bool keepBoxUpright = true;

        /// <summary>скотч разрезан, крышки свободны.</summary>
        public bool IsCut { get; private set; }
        /// <summary>что сейчас делают с коробкой.</summary>
        public Work CurrentWork { get; private set; }
        public bool IsWorking => CurrentWork != Work.None;
        /// <summary>0..1 - прогресс текущей работы.</summary>
        public float Progress => CurrentWork == Work.Tape ? tapeProgress : cutProgress;
        /// <summary>обе крышки закрыты.</summary>
        public bool FlapsClosed => FlapClosed(hingeA) && FlapClosed(hingeB);
        /// <summary>что запаковано в закрытую коробку (объекты спрятаны). у невскрытой коробки - пусто, см. PendingItem.</summary>
        public IReadOnlyList<GameObject> StoredItems => storedObjects;
        /// <summary>префабы, которые появятся при первом вскрытии (пусто - уже появились или не выбраны).</summary>
        public IReadOnlyList<GameObject> PendingItems => pendingPrefabs;
        /// <summary>масса содержимого, которая сейчас добавлена к коробке (кг).</summary>
        public float ContentsMass => contentsMass;
        /// <summary>масса пустой коробки (кг).</summary>
        public float EmptyMass => baseMass;

        /// <summary>коробка, с которой работают прямо сейчас (одновременно - только одна).</summary>
        public static TapedBox Active { get; private set; }

        Draggable draggable;
        Rigidbody body;
        FlapHinge hingeA, hingeB;

        // содержимое, которое едет вместе с открытой коробкой при физическом перетаскивании.
        struct PhysicsCarried
        {
            public Rigidbody rb;
            public Transform parent;
            public bool kinematic;
            public Collider[] colliders;
            public bool[] colliderStates;
        }
        readonly List<PhysicsCarried> physicsCarried = new List<PhysicsCarried>();

        // содержимое закрытой коробки.
        struct Stored { public GameObject go; public Transform parent; public float mass; public Vector3 localPos; public Quaternion localRot; }
        readonly List<Stored> stored = new List<Stored>();
        readonly List<GameObject> storedObjects = new List<GameObject>();
        readonly List<GameObject> pendingPrefabs = new List<GameObject>();
        float baseMass = -1f, contentsMass;
        // Вес пустой коробки всегда 0.5 кг; вес содержимого подгоняется
        // под целевую массу посылки (1/2/3/4/5 кг).
        public float emptyMass = 0.5f;
        float contentMassScale = 1f;

        // единый список содержимого открытой коробки; позиции заданы
        // в локальных координатах коробки, а не через физический OverlapBox.
        struct ContentSlot { public GameObject go; public Vector3 localPos; public Quaternion localRot; }
        readonly List<ContentSlot> contentSlots = new List<ContentSlot>();

        // Содержимое внутри коробки не должно физически толкать её стенки/дно.
        // Слой 30 игнорируется со всеми слоями, но остаётся видимым для raycast,
        // поэтому предмет можно взять мышкой. При извлечении исходный слой возвращается.
        const int ContentInsideLayer = 30;
        static bool contentLayerConfigured;
        readonly Dictionary<Collider, int> contentLayers = new Dictionary<Collider, int>();

        // геометрия скотча в локальных координатах коробки.
        Vector3 tapePos, tapeScale;
        Quaternion tapeRot;
        int lenAxis, widthAxis, thickAxis;
        Vector3 lenDirL, widthDirL, upL;
        float tapeLen, tapeWidth, tapeThick;

        // направление работы: от дальнего от игрока конца шва к ближнему.
        bool directionChosen;
        Vector3 startL, dirL;
        float cutProgress, tapeProgress;
        float tapeToolProgress;
        readonly Transform[] strips = new Transform[2]; // половинки скотча: [0] - сторона +width, [1] - сторона -width

        // состояние на время работы.
        RailTool tool;
        CameraNavigator navigator;
        DragController dragController;
        Camera cam;
        bool savedKinematic, savedCanBeDragged, prevRmb;

        void Awake()
        {
            draggable = GetComponent<Draggable>();
            body = GetComponent<Rigidbody>();
            EnsureBaseMass();
            ConfigureContentLayer();

            // Коробка должна стоять на дне, а не заваливаться на грань.
            // Y не трогаем: случайный поворот вокруг вертикали остаётся.
            if (keepBoxUpright && body != null)
                body.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            // Маленькие коробки имеют тонкие стенки/дно. Speculative-контакты
            // не дают им проскочить сквозь стол, а ограничение выталкивания
            // убирает резкие «подпрыгивания» при пересечении коллайдеров.
            if (body != null)
            {
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.maxDepenetrationVelocity = 1.5f;
                body.linearDamping = Mathf.Max(body.linearDamping, 0.08f);
                body.angularDamping = Mathf.Max(body.angularDamping, 0.6f);
                body.maxAngularVelocity = Mathf.Min(body.maxAngularVelocity, 8f);
            }
            draggable.allowTeleport = false; // иначе содержимое остаётся на месте, а коробка «прыгает»
            if (draggable.maxDragSpeed <= 0f) draggable.maxDragSpeed = boxMaxDragSpeed;
            if (draggable.maxDragAcceleration <= 0f) draggable.maxDragAcceleration = boxMaxDragAcceleration;

            if (tape == null)
            {
                Debug.LogWarning("[TapedBox] не задан скотч (tape).", this);
                enabled = false;
                return;
            }
            ReadTapeGeometry();
            CreateTouchZone();
            hingeA = SetupFlap(flapA);
            hingeB = SetupFlap(flapB);
            draggable.RefreshParts();

            // крышки двигаются внутри тела коробки - фиксируем центр масс и инерцию,
            // чтобы они не пересчитывались каждый шаг и коробку не «дёргало».
            body.ResetCenterOfMass();
            body.ResetInertiaTensor();
            body.centerOfMass = body.centerOfMass;
            body.inertiaTensor = body.inertiaTensor;
            body.inertiaTensorRotation = body.inertiaTensorRotation;
        }

        void Start()
        {
            EnsureBaseMass();
            // если содержимое уже задали снаружи (генератор посылок) - случайное не выбираем.
            if (spawnContentsOnStart && pendingPrefabs.Count == 0 && stored.Count == 0 && !IsCut) ChooseRandomContent();
            AlignUpright();
            UpdateMass();
        }

        /// <summary>
        /// Поставить коробку ровно: X и Z обнуляются, Y (случайный поворот) сохраняется.
        /// Вызывается после спавна и после того, как коробку отпустили.
        /// </summary>
        public void AlignUpright()
        {
            if (!keepBoxUpright || body == null) return;
            float yaw = body.rotation.eulerAngles.y;
            Quaternion upright = Quaternion.Euler(0f, yaw, 0f);
            transform.rotation = upright;
            body.rotation = upright;
            body.angularVelocity = Vector3.zero;
            body.WakeUp();
        }

        // ---------- перенос содержимого вместе с коробкой ----------

        /// <summary>взять открытую коробку физическим Drag-and-Drop: предметы едут вместе с ней.</summary>
        public void BeginCarryContents()
        {
            // Даже если коробка формально не считается вскрытой, всё активное
            // содержимое, которое реально лежит внутри, должно ехать с ней.
            SnapContentsIntoBox();
            foreach (var r in ContentsForCarry())
            {
                if (r == null) continue;

                bool already = false;
                foreach (var c in physicsCarried)
                    if (c.rb == r) { already = true; break; }
                if (already) continue;

                var colliders = r.GetComponentsInChildren<Collider>(true);
                var colliderStates = new bool[colliders.Length];
                for (int i = 0; i < colliders.Length; i++)
                {
                    colliderStates[i] = colliders[i].enabled;
                    colliders[i].enabled = false;
                }

                physicsCarried.Add(new PhysicsCarried
                {
                    rb = r,
                    parent = r.transform.parent,
                    kinematic = r.isKinematic,
                    colliders = colliders,
                    colliderStates = colliderStates
                });
                r.isKinematic = true;
                r.interpolation = RigidbodyInterpolation.None;
                r.transform.SetParent(transform, true);
            }
        }

        /// <summary>отпустить предметы. spill = true — коробку перевернули, предметы падают наружу.</summary>
        public void EndCarryContents(bool spill)
        {
            if (physicsCarried.Count == 0) return;
            var released = new List<PhysicsCarried>(physicsCarried);
            physicsCarried.Clear();
            var spilled = new List<Rigidbody>();
            foreach (var c in released)
            {
                if (c.rb == null) continue;
                c.rb.transform.SetParent(c.parent, true);
                c.rb.isKinematic = c.kinematic;
                c.rb.interpolation = c.rb.isKinematic ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
                if (c.colliders != null)
                    for (int i = 0; i < c.colliders.Length; i++)
                        if (c.colliders[i] != null) c.colliders[i].enabled = c.colliderStates[i];
                if (!c.rb.isKinematic)
                {
                    SetVelocity(c.rb, spill && body != null ? body.GetPointVelocity(c.rb.worldCenterOfMass) : Vector3.zero);
                    c.rb.angularVelocity = Vector3.zero;
                    c.rb.WakeUp();
                }
                if (spill) spilled.Add(c.rb);
            }
            if (spill) ForgetContents(spilled);
        }

        // ---------- геометрия ----------

        void ReadTapeGeometry()
        {
            tapePos = tape.localPosition;
            tapeRot = tape.localRotation;
            tapeScale = tape.localScale;

            // самая длинная ось скотча - длина, самая короткая - толщина.
            lenAxis = 0; thickAxis = 0;
            for (int i = 1; i < 3; i++)
            {
                if (tapeScale[i] > tapeScale[lenAxis]) lenAxis = i;
                if (tapeScale[i] < tapeScale[thickAxis]) thickAxis = i;
            }
            if (thickAxis == lenAxis) thickAxis = (lenAxis + 1) % 3;
            widthAxis = 3 - lenAxis - thickAxis;

            lenDirL = tapeRot * Axis(lenAxis);
            widthDirL = tapeRot * Axis(widthAxis);
            upL = tapeRot * Axis(thickAxis);
            if (Vector3.Dot(upL, tapePos) < 0f) upL = -upL; // «вверх» - наружу от центра коробки

            tapeLen = tapeScale[lenAxis];
            tapeWidth = tapeScale[widthAxis];
            tapeThick = tapeScale[thickAxis];

            AlignTapeToBoxTop();
        }

        /// <summary>
        /// Лента в префабе может лежать ниже верхней плоскости крышек и визуально
        /// утопать в коробке. Поднимаем её по локальной оси upL до самой верхней
        /// точки корпуса/крышек (плюс небольшой зазор от z-fighting).
        /// </summary>
        void AlignTapeToBoxTop()
        {
            if (body == null) return;

            // Верх коробки берём по видимым рендерерам, а не по коллайдерам:
            // у новых коробок коллайдеры крышек могут быть выше меша, из-за чего
            // полоска скотча висела над коробкой.
            float maxTop = float.MinValue;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r == null) continue;
                if (r.transform == tape || r.transform.IsChildOf(tape)) continue;
                if (r.GetComponentInParent<Rigidbody>() != body) continue;

                Bounds wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = wb.center + Vector3.Scale(wb.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f,
                                    (i & 2) == 0 ? -1f : 1f,
                                    (i & 4) == 0 ? -1f : 1f));
                    float h = Vector3.Dot(transform.InverseTransformPoint(corner), upL);
                    if (h > maxTop) maxTop = h;
                }
            }

            // запасной вариант для старых префабов без рендереров
            if (maxTop == float.MinValue)
            {
                foreach (var c in GetComponentsInChildren<Collider>())
                {
                    if (c == null || c.isTrigger || c.attachedRigidbody != body) continue;
                    if (c.transform == tape || c.transform.IsChildOf(tape)) continue;

                    Bounds wb = c.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = wb.center + Vector3.Scale(wb.extents,
                            new Vector3((i & 1) == 0 ? -1f : 1f,
                                        (i & 2) == 0 ? -1f : 1f,
                                        (i & 4) == 0 ? -1f : 1f));
                        float h = Vector3.Dot(transform.InverseTransformPoint(corner), upL);
                        if (h > maxTop) maxTop = h;
                    }
                }
            }
            if (maxTop == float.MinValue) return;

            float tapeTop = Vector3.Dot(tapePos, upL) + tapeThick * 0.5f;
            // Не поднимаем ленту на 3 мм над крышкой: она должна лежать на коробке.
            float extra = Mathf.Min(0.001f, tapeSurfaceOffset) / Mathf.Max(1e-4f, WorldPerLocal(upL));
            float lift = maxTop - tapeTop + extra;
            if (Mathf.Abs(lift) < 1e-5f) return;

            tapePos += upL * lift;
            tape.localPosition = tapePos;
        }

        void CreateTouchZone()
        {
            float h = touchHeight / WorldPerLocal(upL);

            var go = new GameObject("TapeCutZone");
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.transform.localRotation = tapeRot;
            go.transform.localPosition = tapePos + upL * (tapeThick * 0.5f + h * 0.5f);

            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            Vector3 size = Vector3.zero;
            size[lenAxis] = tapeLen;
            size[widthAxis] = tapeWidth + touchWidth / WorldPerLocal(widthDirL);
            size[thickAxis] = h;
            bc.size = size;

            go.AddComponent<TapeCutZone>().box = this;
        }

        FlapHinge SetupFlap(Transform flap)
        {
            if (flap == null) return null;

            float side = Vector3.Dot(flap.localPosition - tapePos, widthDirL) >= 0f ? 1f : -1f;

            // петля - по внешнему краю крышки (там, где она переходит в стенку коробки). всё в координатах коробки.
            var bc = flap.GetComponent<BoxCollider>();
            Vector3 c = bc != null ? bc.center : Vector3.zero;
            Vector3 size = bc != null ? bc.size : Vector3.one;
            Vector3 dFlap = Quaternion.Inverse(flap.localRotation) * widthDirL;
            Vector3 ls = flap.localScale;
            float halfWidth = 0.5f * (Mathf.Abs(dFlap.x) * size.x * Mathf.Abs(ls.x)
                                    + Mathf.Abs(dFlap.y) * size.y * Mathf.Abs(ls.y)
                                    + Mathf.Abs(dFlap.z) * size.z * Mathf.Abs(ls.z));
            Vector3 centerL = flap.localPosition + flap.localRotation * Vector3.Scale(c, ls);
            Vector3 hingeL = centerL + widthDirL * (side * halfWidth);

            // ось - так, чтобы положительный угол поднимал внутренний край крышки.
            Vector3 axis = lenDirL;
            if (Vector3.Dot(Quaternion.AngleAxis(10f, axis) * (-widthDirL * side), upL) < 0f) axis = -axis;

            // своего Rigidbody у крышки нет: её коллайдеры - часть коробки. отдельное кинематическое тело
            // внутри подвижной коробки толкает предметы с «бесконечной» силой и раскачивает коробку.
            var ownBody = flap.GetComponent<Rigidbody>();
            if (ownBody != null) Destroy(ownBody);

            var hinge = flap.GetComponent<FlapHinge>();
            if (hinge == null) hinge = flap.gameObject.AddComponent<FlapHinge>();
            hinge.damping = flapDamping;
            hinge.maxAngle = flapMaxAngle;

            var d = flap.GetComponent<Draggable>();
            if (d == null) d = flap.gameObject.AddComponent<Draggable>();
            d.keepUpright = false;
            d.controlRotation = false;
            d.partOf = draggable;
            d.RefreshParts();

            hinge.Init(transform, body, hingeL, axis);
            return hinge;
        }

        // ---------- содержимое ----------

        /// <summary>
        /// выбрать случайное содержимое из possibleItems. предмет не создаётся - он появится при вскрытии,
        /// а его вес сразу входит в вес коробки.
        /// </summary>
        public GameObject ChooseRandomContent()
        {
            if (possibleItems == null || possibleItems.Length == 0) return null;
            var candidates = new List<GameObject>();
            foreach (var p in possibleItems) if (p != null) candidates.Add(p);
            if (candidates.Count == 0) return null;

            var prefab = candidates[Random.Range(0, candidates.Count)];
            pendingPrefabs.Add(prefab);
            UpdateMass();
            return prefab;
        }

        /// <summary>
        /// задать содержимое закрытой коробки списком префабов (например, из генератора посылок).
        /// предметы появятся при вскрытии, их вес сразу входит в вес коробки.
        /// </summary>
        public void SetPendingContents(IEnumerable<GameObject> prefabs)
        {
            EnsureBaseMass();
            pendingPrefabs.Clear();
            if (prefabs != null) foreach (var p in prefabs) if (p != null) pendingPrefabs.Add(p);
            UpdateMass();
        }

        /// <summary>задать вес пустой коробки. итоговая масса = базовая + содержимое.</summary>
        public void SetBaseMass(float kg)
        {
            EnsureBaseMass();
            baseMass = Mathf.Max(0.01f, kg);
            UpdateMass();
        }

        /// <summary>сразу создать предмет из префаба внутри коробки (коробка должна быть открыта).</summary>
        public GameObject SpawnInside(GameObject prefab, int index = 0, int count = 1)
        {
            if (prefab == null) return null;
            Quaternion rot = transform.rotation * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            GameObject item = Instantiate(prefab, transform.TransformPoint(interiorCenter), rot);
            item.name = prefab.name;
            PrepareItem(item);
            var itemBody = item.GetComponent<Rigidbody>();
            if (itemBody != null) itemBody.mass = Mathf.Max(0.001f, PrefabMass(prefab));
            FitInside(item, count);

            // несколько предметов раскладываем по дну, чтобы не появлялись друг в друге.
            if (count > 1)
            {
                float a = index * Mathf.PI * 2f / count;
                Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (interiorSize.x * 0.22f);
                Vector3 w = transform.TransformVector(off);
                item.transform.position += w + transform.up * (0.02f * index);
            }
            var owned = item.GetComponent<Rigidbody>();
            if (owned != null)
            {
                owned.isKinematic = true;
                owned.useGravity = false;
                item.transform.SetParent(transform, true);
                AddContent(item, index, count);
            }
            return item;
        }

        /// <summary>
        /// всё, что сейчас относится к коробке: запакованные объекты, ещё не появившиеся префабы
        /// и предметы, которые лежат внутри открытой коробки.
        /// </summary>
        public List<GameObject> CurrentContents()
        {
            var list = new List<GameObject>();
            foreach (var s in contentSlots) if (s.go != null && !list.Contains(s.go)) list.Add(s.go);
            foreach (var g in storedObjects) if (g != null && !list.Contains(g)) list.Add(g);
            foreach (var p in pendingPrefabs) if (p != null && !list.Contains(p)) list.Add(p);
            foreach (var r in LooseItemsInside()) if (r != null && !list.Contains(r.gameObject)) list.Add(r.gameObject);
            foreach (var kv in inside) if (kv.Key != null && !list.Contains(kv.Key.gameObject)) list.Add(kv.Key.gameObject);
            return list;
        }

        /// <summary>
        /// предметы, которые нужно взять вместе с открытой коробкой в руку:
        /// физически лежащие внутри + уже отслеживаемые FixedUpdate-ом.
        /// </summary>
        public List<Rigidbody> ContentsForCarry()
        {
            var result = new List<Rigidbody>();
            // Сначала авторитетный список слотов — он не зависит от физики.
            foreach (var s in contentSlots)
            {
                var r = s.go != null ? s.go.GetComponent<Rigidbody>() : null;
                if (r != null && !result.Contains(r)) result.Add(r);
            }
            foreach (var r in LooseItemsInside())
                if (r != null && !result.Contains(r)) result.Add(r);
            foreach (var kv in inside)
            {
                var r = kv.Key;
                if (r != null && !result.Contains(r)) result.Add(r);
            }
            return result;
        }

        /// <summary>
        /// Принудительно поставить всё содержимое в локальные слоты.
        /// Вызывается перед взятием коробки: даже если предмет почему-то
        /// оказался снаружи, он вернётся внутрь, а не будет висеть за коробкой.
        /// </summary>
        public void SnapContentsIntoBox()
        {
            if (!IsCut) return;
            var items = ContentsForCarry();
            int count = items.Count;
            for (int i = 0; i < count; i++)
            {
                var r = items[i];
                if (!IsContentBody(r)) continue;
                AddContent(r.gameObject, i, count);
            }
        }

        /// <summary>предметы выпали из перевёрнутой коробки — больше не возвращаем их внутрь.</summary>
        public void ForgetContents(IEnumerable<Rigidbody> items)
        {
            if (items == null) return;
            foreach (var r in items)
            {
                if (r == null) continue;
                inside.Remove(r);
                RestoreContentPhysics(r.gameObject);
            }
        }

        bool IsContentBody(Rigidbody r)
        {
            if (r == null || r == body) return false;
            // Другая коробка/посылка, случайно попавшая в объём, не является содержимым.
            if (r.GetComponent<TapedBox>() != null) return false;
            if (r.GetComponent<PostOffice.Game.Parcel>() != null) return false;
            if (r.GetComponent<RailTool>() != null) return false;
            // Содержимое в этой игре - предметы из itemCatalog с ItemInfo.
            return r.GetComponent<PostOffice.Game.ItemInfo>() != null ||
                   r.GetComponentInChildren<PostOffice.Game.ItemInfo>() != null;
        }

        /// <summary>подвижные предметы, которые сейчас лежат внутри (центр - во внутреннем объёме).</summary>
        public List<Rigidbody> LooseItemsInside()
        {
            var result = new List<Rigidbody>();
            if (!isActiveAndEnabled) return result;
            Vector3 halfWorld = Vector3.Scale(interiorSize * 0.5f, AbsLossyScale);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(interiorCenter), halfWorld, overlapBuf,
                                               transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody r = overlapBuf[i].attachedRigidbody;
                if (!IsContentBody(r) || result.Contains(r)) continue;
                if (IsInsideLocal(transform.InverseTransformPoint(r.worldCenterOfMass), InsideTolerance)) result.Add(r);
            }
            return result;
        }

        void EnsureBaseMass()
        {
            if (baseMass < 0f) baseMass = Mathf.Max(0.01f, emptyMass);
        }

        /// <summary>Во сколько раз масштабировать вес содержимого этой посылки.</summary>
        public void SetContentMassScale(float scale)
        {
            contentMassScale = Mathf.Max(0.0001f, scale);
            UpdateMass();
        }

        float PrefabMass(GameObject prefab)
        {
            if (prefab == null) return 0f;
            var rb = prefab.GetComponent<Rigidbody>();
            return (rb != null ? rb.mass : defaultItemMass) * contentMassScale;
        }

        void UpdateMass()
        {
            EnsureBaseMass();
            contentsMass = 0f;
            foreach (var p in pendingPrefabs) contentsMass += PrefabMass(p);
            foreach (var s in stored) contentsMass += s.mass;
            if (body == null) body = GetComponent<Rigidbody>();
            if (body != null) body.mass = Mathf.Max(0.01f, baseMass + contentsMass);
        }

        /// <summary>коробку вскрыли: содержимое появляется внутри, его вес уходит из веса коробки.</summary>
        void ReleaseContents()
        {
            contentSlots.Clear();
            // запакованное раньше - на свои места (они хранились дочерними объектами коробки).
            for (int i = 0; i < stored.Count; i++)
            {
                var s = stored[i];
                if (s.go == null) continue;
                s.go.transform.SetParent(transform, true);
                s.go.SetActive(true);
                s.go.transform.localPosition = s.localPos;
                s.go.transform.localRotation = s.localRot;
                var rb = s.go.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = true;
                    rb.useGravity = false;
                    SetVelocity(rb, Vector3.zero);
                    rb.angularVelocity = Vector3.zero;
                }
                AddContent(s.go, i, stored.Count);
            }
            stored.Clear();
            storedObjects.Clear();

            // изначальное содержимое - создаём сейчас.
            for (int i = 0; i < pendingPrefabs.Count; i++) SpawnInside(pendingPrefabs[i], i, pendingPrefabs.Count);
            pendingPrefabs.Clear();
            UpdateMass();
        }

        /// <summary>коробку заклеили: всё, что внутри, запоминается и прячется, вес добавляется к коробке.</summary>
        void StoreContents()
        {
            // Авторитетные списки (contentSlots/inside) важнее физического OverlapBox:
            // при тряске коробки мелкий предмет может на кадр выпасть из overlap-объёма,
            // и раньше он терялся при заклеивании. Теперь он всё равно попадёт в stored.
            var candidates = new HashSet<Rigidbody>();
            foreach (var slot in contentSlots)
                if (slot.go != null)
                {
                    var rb = slot.go.GetComponent<Rigidbody>();
                    if (rb != null) candidates.Add(rb);
                }
            foreach (var rb in inside.Keys)
                if (rb != null) candidates.Add(rb);
            foreach (var rb in LooseItemsInside())
                if (rb != null) candidates.Add(rb);

            // Дополнительная страховка для предметов, которые физически лежат в объёме,
            // но ещё не попали в списки.
            Vector3 halfWorld = Vector3.Scale(interiorSize * 0.5f, AbsLossyScale);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(interiorCenter), halfWorld, overlapBuf,
                                               transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody r = overlapBuf[i].attachedRigidbody;
                if (IsContentBody(r)) candidates.Add(r);
            }

            var seen = new HashSet<Rigidbody>();
            foreach (var r in candidates)
            {
                if (!IsContentBody(r) || !seen.Add(r)) continue;

                bool tracked = inside.ContainsKey(r);
                if (!tracked)
                    foreach (var slot in contentSlots)
                        if (slot.go != null && slot.go.GetComponent<Rigidbody>() == r) { tracked = true; break; }
                if (!tracked && !IsInsideLocal(transform.InverseTransformPoint(r.worldCenterOfMass), InsideTolerance))
                    continue;

                // инструменты не запаковываем - иначе коробку потом нечем вскрыть. кладём сверху на крышку.
                if (r.GetComponent<RailTool>() != null)
                {
                    Bounds b = draggable.GetWorldBounds();
                    Vector3 p = b.center + Vector3.up * (b.extents.y + 0.15f);
                    r.position = p; r.transform.position = p;
                    SetVelocity(r, Vector3.zero);
                    continue;
                }

                var d = r.GetComponent<Draggable>();
                if (d != null && d.IsBeingDragged) continue;

                // Внутри закрытой коробки предметы спрятаны: возвращаем им обычный
                // слой, чтобы при следующем вскрытии они снова стали физическими.
                RestoreContentPhysics(r.gameObject);
                r.transform.SetParent(transform, true); // путешествует вместе с коробкой
                stored.Add(new Stored
                {
                    go = r.gameObject,
                    parent = transform,
                    mass = r.mass,
                    localPos = r.transform.localPosition,
                    localRot = r.transform.localRotation
                });
                storedObjects.Add(r.gameObject);
                inside.Remove(r);
                r.gameObject.SetActive(false);
            }
            contentSlots.Clear();
            UpdateMass();
        }

        void PrepareItem(GameObject item)
        {
            if (item.GetComponentInChildren<Collider>() == null)
                foreach (var mf in item.GetComponentsInChildren<MeshFilter>())
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.convex = true;
                }

            var rb = item.GetComponent<Rigidbody>();
            if (rb == null) { rb = item.AddComponent<Rigidbody>(); rb.mass = defaultItemMass; }
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // стенки тонкие - не пролетать

            if (item.GetComponent<Draggable>() == null) item.AddComponent<Draggable>();
        }

        void FitInside(GameObject item, int count = 1)
        {
            var renderers = item.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);

            // Делим дно на ячейки под количество предметов. Так три крупные
            // детали не масштабируются каждая под весь объём коробки и не
            // наезжают друг на друга.
            int slots = Mathf.Max(1, count);
            int cols = Mathf.CeilToInt(Mathf.Sqrt(slots));
            int rows = Mathf.CeilToInt((float)slots / cols);
            Vector3 inner = Vector3.Scale(interiorSize, transform.lossyScale) * 0.82f;
            inner.x /= cols;
            inner.z /= rows;
            float k = 1f;
            for (int i = 0; i < 3; i++)
                if (b.size[i] > 1e-4f) k = Mathf.Min(k, inner[i] / b.size[i]);
            if (k < 1f)
            {
                item.transform.localScale *= k;
                b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
            }

            // ставим на дно коробки.
            Vector3 up = transform.up;
            Vector3 bottom = transform.TransformPoint(interiorCenter - Vector3.up * (interiorSize.y * 0.5f));
            float extentUp = Mathf.Abs(up.x) * b.extents.x + Mathf.Abs(up.y) * b.extents.y + Mathf.Abs(up.z) * b.extents.z;
            Vector3 wanted = bottom + up * (extentUp + 0.01f);
            item.transform.position += wanted - b.center;
        }

        // ---------- удержание содержимого ----------

        // ---------- содержимое открытой коробки ----------

        /// <summary>
        /// Привязать предмет к коробке и поставить его в локальный слот на дне.
        /// Это единственное место, где задаётся визуальное положение содержимого.
        /// </summary>
        public void AddContent(GameObject item, int index = 0, int count = 1)
        {
            RegisterContent(item, true, index, count);
        }

        /// <summary>Добавить предмет в список содержимого, не переставляя его в слот.</summary>
        void RegisterContent(GameObject item, bool place, int index = 0, int count = 1)
        {
            if (item == null) return;

            item.transform.SetParent(transform, true);
            IsolateContentPhysics(item);
            var rb = item.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                // Содержимое двигается строго по иерархии коробки.
                // Интерполяция kinematic-тела иначе даёт визуальное отставание
                // и «прохождение» через стенки при вращении.
                rb.interpolation = RigidbodyInterpolation.None;
                inside[rb] = HalfExtentsLocal(rb);
            }

            if (place) PlaceContentLocal(item, index, count);

            var slot = new ContentSlot
            {
                go = item,
                localPos = item.transform.localPosition,
                localRot = item.transform.localRotation
            };

            for (int i = 0; i < contentSlots.Count; i++)
            {
                if (contentSlots[i].go == item)
                {
                    contentSlots[i] = slot;
                    return;
                }
            }
            contentSlots.Add(slot);
        }

        /// <summary>Убрать предмет из списка содержимого (при ручном извлечении).</summary>
        public void ForgetContent(GameObject item)
        {
            if (item == null) return;
            for (int i = contentSlots.Count - 1; i >= 0; i--)
                if (contentSlots[i].go == item) contentSlots.RemoveAt(i);
            var rb = item.GetComponent<Rigidbody>();
            if (rb != null) inside.Remove(rb);
            RestoreContentPhysics(item);
        }

        static void ConfigureContentLayer()
        {
            if (contentLayerConfigured) return;
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(ContentInsideLayer, i, true);
            contentLayerConfigured = true;
        }

        void IsolateContentPhysics(GameObject item)
        {
            if (item == null) return;
            foreach (var c in item.GetComponentsInChildren<Collider>(true))
            {
                if (c == null) continue;
                if (!contentLayers.ContainsKey(c)) contentLayers[c] = c.gameObject.layer;
                c.gameObject.layer = ContentInsideLayer;
            }
        }

        void RestoreContentPhysics(GameObject item)
        {
            if (item == null) return;
            foreach (var c in item.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || !contentLayers.TryGetValue(c, out int layer)) continue;
                c.gameObject.layer = layer;
                contentLayers.Remove(c);
            }
        }

        void PlaceContentLocal(GameObject item, int index, int count)
        {
            Bounds b = LocalContentBounds(item);
            Bounds boxBounds = LocalBoxBounds();
            int slots = Mathf.Max(1, count);
            int cols = Mathf.CeilToInt(Mathf.Sqrt(slots));
            int rows = Mathf.CeilToInt((float)slots / cols);
            int col = Mathf.Clamp(index % cols, 0, cols - 1);
            int row = Mathf.Clamp(index / cols, 0, rows - 1);

            // Опираемся на реальные границы визуала коробки, а не только на
            // interiorCenter: у разных prefab'ов дно может быть смещено.
            float floorY = Mathf.Min(
                interiorCenter.y - interiorSize.y * 0.5f,
                boxBounds.min.y + 0.004f);
            float centerX = Mathf.Clamp(interiorCenter.x, boxBounds.min.x, boxBounds.max.x);
            float centerZ = Mathf.Clamp(interiorCenter.z, boxBounds.min.z, boxBounds.max.z);
            float maxX = Mathf.Max(0f, Mathf.Min(interiorSize.x, boxBounds.size.x) * 0.5f - b.extents.x - 0.01f);
            float maxZ = Mathf.Max(0f, Mathf.Min(interiorSize.z, boxBounds.size.z) * 0.5f - b.extents.z - 0.01f);
            float cellX = Mathf.Min(interiorSize.x, boxBounds.size.x) / cols;
            float cellZ = Mathf.Min(interiorSize.z, boxBounds.size.z) / rows;
            float px = centerX + (col - (cols - 1) * 0.5f) * cellX;
            float pz = centerZ + (row - (rows - 1) * 0.5f) * cellZ;
            Vector3 target = new Vector3(
                Mathf.Clamp(px, centerX - maxX, centerX + maxX),
                floorY + b.extents.y + 0.008f,
                Mathf.Clamp(pz, centerZ - maxZ, centerZ + maxZ));

            item.transform.localPosition += target - b.center;
        }

        Bounds LocalBoxBounds()
        {
            bool has = false;
            Bounds result = default;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                if (r.GetComponentInParent<PostOffice.Game.ItemInfo>() != null) continue;
                Bounds wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = wb.center + Vector3.Scale(wb.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f,
                                    (i & 2) == 0 ? -1f : 1f,
                                    (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = transform.InverseTransformPoint(corner);
                    if (!has) { result = new Bounds(p, Vector3.zero); has = true; }
                    else result.Encapsulate(p);
                }
            }
            if (!has)
                result = new Bounds(interiorCenter, interiorSize);
            return result;
        }

        Bounds LocalContentBounds(GameObject item)
        {
            bool has = false;
            Bounds result = default;
            foreach (var r in item.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                Bounds wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = wb.center + Vector3.Scale(wb.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f,
                                    (i & 2) == 0 ? -1f : 1f,
                                    (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = transform.InverseTransformPoint(corner);
                    if (!has) { result = new Bounds(p, Vector3.zero); has = true; }
                    else result.Encapsulate(p);
                }
            }
            if (!has) result = new Bounds(item.transform.localPosition, Vector3.one * 0.05f);
            return result;
        }

        readonly Dictionary<Rigidbody, Vector3> inside = new Dictionary<Rigidbody, Vector3>(); // тело → полугабариты (локально)
        readonly Collider[] overlapBuf = new Collider[32];
        readonly List<Rigidbody> scratch = new List<Rigidbody>();

        void FixedUpdate()
        {
            if (!keepContentsInside) return;

            // 1. кто сейчас внутри - запоминаем.
            Vector3 halfWorld = Vector3.Scale(interiorSize * 0.5f, AbsLossyScale);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(interiorCenter), halfWorld, overlapBuf,
                                               transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody r = overlapBuf[i].attachedRigidbody;
                if (!IsContentBody(r) || inside.ContainsKey(r)) continue;
                if (IsInsideLocal(transform.InverseTransformPoint(r.worldCenterOfMass), InsideTolerance))
                    inside[r] = HalfExtentsLocal(r);
            }

            // 2. кто «вылетел» не через верх - возвращаем.
            scratch.Clear();
            foreach (var kv in inside) scratch.Add(kv.Key);
            foreach (Rigidbody r in scratch)
            {
                if (r == null) { inside.Remove(r); continue; }

                var d = r.GetComponent<Draggable>();
                if (d != null && d.IsBeingDragged)
                {
                    inside.Remove(r);
                    contentSlots.RemoveAll(s => s.go == r.gameObject);
                    continue;
                }
                if (r.isKinematic) continue; // едет вместе с коробкой, не трогаем

                Vector3 lp = transform.InverseTransformPoint(r.worldCenterOfMass);
                if (IsInsideLocal(lp, InsideTolerance)) continue;

                // проскочил сквозь стенку/дно - ставим обратно внутрь.
                Vector3 ext = inside[r];
                Vector3 c = interiorCenter, h = interiorSize * 0.5f;
                Vector3 clamped = new Vector3(
                    Mathf.Clamp(lp.x, c.x - Mathf.Max(0f, h.x - ext.x), c.x + Mathf.Max(0f, h.x - ext.x)),
                    Mathf.Clamp(lp.y, c.y - Mathf.Max(0f, h.y - ext.y), c.y + Mathf.Max(0f, h.y - ext.y)),
                    Mathf.Clamp(lp.z, c.z - Mathf.Max(0f, h.z - ext.z), c.z + Mathf.Max(0f, h.z - ext.z)));
                Vector3 world = transform.TransformPoint(clamped);
                Vector3 delta = world - r.worldCenterOfMass;
                r.position += delta;
                r.transform.position += delta;
                SetVelocity(r, body.GetPointVelocity(world));
                r.angularVelocity *= 0.5f;
            }
        }

        // плоские предметы лежат на дне чуть ниже границы внутреннего объёма - считаем их внутри
        // (допуск - в долях размера коробки: у маленьких коробок он меньше)
        float InsideTolerance => Mathf.Min(0.03f, 0.035f * Mathf.Min(interiorSize.x, Mathf.Min(interiorSize.y, interiorSize.z)));

        bool IsInsideLocal(Vector3 lp, float tolerance)
        {
            Vector3 d = lp - interiorCenter;
            Vector3 h = interiorSize * 0.5f;
            return Mathf.Abs(d.x) <= h.x + tolerance && Mathf.Abs(d.y) <= h.y + tolerance && Mathf.Abs(d.z) <= h.z + tolerance;
        }

        Vector3 HalfExtentsLocal(Rigidbody r)
        {
            bool has = false;
            Bounds b = default;
            foreach (var c in r.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || c.attachedRigidbody != r) continue;
                if (!has) { b = c.bounds; has = true; } else b.Encapsulate(c.bounds);
            }
            if (!has) return Vector3.zero;
            Vector3 s = AbsLossyScale;
            return new Vector3(b.extents.x / s.x, b.extents.y / s.y, b.extents.z / s.z);
        }

        Vector3 AbsLossyScale
        {
            get
            {
                Vector3 s = transform.lossyScale;
                return new Vector3(Mathf.Max(1e-4f, Mathf.Abs(s.x)), Mathf.Max(1e-4f, Mathf.Abs(s.y)), Mathf.Max(1e-4f, Mathf.Abs(s.z)));
            }
        }

        static void SetVelocity(Rigidbody r, Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            r.linearVelocity = v;
#else
            r.velocity = v;
#endif
        }

        /// <summary>начать работу инструментом (нож - вскрыть, скотч - заклеить). true - началась.</summary>
        public bool TryUseTool(RailTool t)
        {
            TryBeginWork(t);
            return IsWorking && tool == t;
        }

        /// <summary>
        /// положить предмет в коробку: в открытую - на дно (с физикой), в заклеенную - спрятать внутрь (как при заклеивании).
        /// </summary>
        public void PutInside(GameObject item)
        {
            if (item == null) return;
            var r = item.GetComponent<Rigidbody>();
            if (IsCut)
            {
                item.transform.SetParent(transform, true);
                item.SetActive(true);
                Quaternion rot = transform.rotation * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                item.transform.rotation = rot;
                FitInside(item, contentSlots.Count + 1);
                AddContent(item, contentSlots.Count, contentSlots.Count + 1);
                return;
            }
            // сначала кладём на дно (чтобы при вскрытии оказался внутри), потом прячем
            RestoreContentPhysics(item);
            item.transform.SetParent(transform, true);
            item.transform.rotation = transform.rotation * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            FitInside(item);
            stored.Add(new Stored
            {
                go = item,
                parent = transform,
                mass = r != null ? r.mass : defaultItemMass,
                localPos = item.transform.localPosition,
                localRot = item.transform.localRotation
            });
            storedObjects.Add(item);
            if (r != null) inside.Remove(r);
            item.SetActive(false);
            UpdateMass();
        }

        /// <summary>
        /// Положить предмет в открытую коробку в точку, где игрок его отпустил,
        /// а не в заранее рассчитанный слот. Используется для перекладывания
        /// содержимого внутри одной коробки.
        /// </summary>
        public void PutInsideAt(GameObject item, Vector3 worldPos, Quaternion worldRot)
        {
            if (item == null || !IsCut) return;

            item.transform.SetParent(transform, true);
            item.SetActive(true);
            item.transform.SetPositionAndRotation(worldPos, worldRot);

            Bounds b = LocalContentBounds(item);
            Bounds boxBounds = LocalBoxBounds();
            float floorY = Mathf.Min(
                interiorCenter.y - interiorSize.y * 0.5f,
                boxBounds.min.y + 0.004f);
            float centerX = Mathf.Clamp(interiorCenter.x, boxBounds.min.x, boxBounds.max.x);
            float centerZ = Mathf.Clamp(interiorCenter.z, boxBounds.min.z, boxBounds.max.z);
            float maxX = Mathf.Max(0f, Mathf.Min(interiorSize.x, boxBounds.size.x) * 0.5f - b.extents.x - 0.01f);
            float maxZ = Mathf.Max(0f, Mathf.Min(interiorSize.z, boxBounds.size.z) * 0.5f - b.extents.z - 0.01f);
            Vector3 lp = item.transform.localPosition;
            Vector3 target = new Vector3(
                Mathf.Clamp(lp.x, centerX - maxX, centerX + maxX),
                floorY + b.extents.y + 0.008f,
                Mathf.Clamp(lp.z, centerZ - maxZ, centerZ + maxZ));
            item.transform.localPosition += target - b.center;

            RegisterContent(item, false);
        }

        // ---------- начало работы (вызывает инструмент) ----------

        internal void TryBeginWork(RailTool t)
        {
            if (!enabled || IsWorking || Active != null || t == null) return;
            if (Vector3.Dot(UpWorld, Vector3.up) < minUpDot) return;

            Work w;
            if (t is StationeryKnife) { if (IsCut) return; w = Work.Cut; }
            else if (t is TapeRoll)
            {
                if (!IsCut || !FlapsClosed || FlapDragged(hingeA) || FlapDragged(hingeB)) return;
                w = Work.Tape;
            }
            else return;

            FindRig();
            if (navigator != null && navigator.IsMoving) return;

            Begin(t, w);
        }

        void FindRig()
        {
            if (navigator == null) navigator = FindAnyObjectByType<CameraNavigator>();
            if (dragController == null)
                dragController = navigator != null && navigator.dragController != null
                    ? navigator.dragController
                    : FindAnyObjectByType<DragController>();
            if (cam == null) cam = navigator != null ? navigator.GetComponent<Camera>() : Camera.main;
        }

        void Begin(RailTool t, Work w)
        {
            Active = this;
            CurrentWork = w;
            tool = t;

            // Перед заклеиванием направление выбираем заново по текущей камере:
            // иначе маленькая коробка может использовать направление,
            // выбранное ещё при вскрытии, и скотч уходит не по шву.
            if (w == Work.Tape) directionChosen = false;
            if (!directionChosen) ChooseDirection();

            if (w == Work.Cut)
            {
                CreateStrips();
            }
            else
            {
                // старые половинки скотча снимаем, крышки фиксируем, новая лента начинается с нуля.
                DestroyStrips();
                if (hingeA != null) hingeA.SetLocked(true);
                if (hingeB != null) hingeB.SetLocked(true);
                tapeProgress = 0f;
                tapeToolProgress = 0f;
            }
            UpdateVisuals();

            // коробку на время работы замораживаем.
            savedKinematic = body.isKinematic;
            savedCanBeDragged = draggable.canBeDragged;
            body.isKinematic = true;
            draggable.canBeDragged = false;

            // лкм теперь ведёт инструмент, а не таскает предметы. выключение контроллера отпускает инструмент.
            if (dragController != null) dragController.enabled = false;
            tool.AttachToRail();
            // Скотч ставим на шов сразу: иначе он некоторое время «доезжает»
            // из руки по воздуху и кажется, что заклеивает воздух над коробкой.
            bool snapToRail = t is TapeRoll;
            tool.SetRailPose(ToolPoint(Progress), DirWorld, UpWorld, Progress * TapeLenWorld, snapToRail);

            if (navigator != null) navigator.BeginOverride(CameraPosition(out Quaternion rot), rot, CameraFov());

            prevRmb = MouseInput.RightHeld;
            if (w == Work.Cut) onCutStarted.Invoke();
        }

        void ChooseDirection()
        {
            Vector3 endA = tapePos - lenDirL * (tapeLen * 0.5f);
            Vector3 endB = tapePos + lenDirL * (tapeLen * 0.5f);
            Vector3 viewDir = cam != null ? cam.transform.forward : Vector3.forward;

            if (CurrentWork == Work.Tape)
            {
                // Ведём рулон в сторону отрицательного X в мировых координатах.
                // При повороте коробки на 180° локальная ось меняет знак,
                // поэтому выбираем стартовый конец по мировому X.
                float ax = transform.TransformPoint(endA).x;
                float bx = transform.TransformPoint(endB).x;
                bool startAtB = bx >= ax;
                startL = startAtB ? endB : endA;
                dirL = startAtB ? -lenDirL : lenDirL;
            }
            else
            {
                // При вскрытии начало - дальний от игрока конец шва.
                bool bIsFar = Vector3.Dot(transform.TransformPoint(endB) - transform.TransformPoint(endA), viewDir) > 0f;
                startL = bIsFar ? endB : endA;
                dirL = bIsFar ? -lenDirL : lenDirL;
            }
            directionChosen = true;
        }

        float CameraFov()
        {
            if (navigator != null && navigator.Current != null) return navigator.Current.fieldOfView;
            return cam != null ? cam.fieldOfView : 60f;
        }

        Vector3 CameraPosition(out Quaternion rotation)
        {
            Vector3 up = UpWorld, dir = DirWorld;
            Vector3 side = Vector3.Cross(up, dir).normalized;
            Vector3 target = draggable.GetWorldBounds().center;

            float dist = TapeLenWorld * cameraDistance;
            if (cam != null) dist = Mathf.Max(dist, cam.nearClipPlane + 0.3f);

            float el = cameraElevation * Mathf.Deg2Rad;
            float yaw = cameraYaw * Mathf.Deg2Rad;

            // камера сбоку от шва, сдвинута к ближнему концу и поднята. сторону выбираем ту, где коробку ничего не загораживает.
            Vector3 best = Vector3.zero;
            float bestClear = -1f;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                Vector3 horiz = side * (s * Mathf.Cos(yaw)) + dir * Mathf.Sin(yaw);
                Vector3 offset = (up * Mathf.Sin(el) + horiz * Mathf.Cos(el)).normalized * dist;
                float clear = ClearDistance(target, offset);
                if (clear > bestClear + 0.01f) { bestClear = clear; best = offset; }
                if (clear >= dist) break; // первая сторона свободна - берём её
            }

            Vector3 pos = target + best;
            rotation = Quaternion.LookRotation(target - pos, up);
            return pos;
        }

        /// <summary>насколько далеко от коробки по направлению offset ничего не мешает (без самой коробки и того, что внутри).</summary>
        float ClearDistance(Vector3 from, Vector3 offset)
        {
            float dist = offset.magnitude;
            float clear = dist;
            foreach (var h in Physics.RaycastAll(from, offset / dist, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                Rigidbody hb = h.collider.attachedRigidbody;
                if (hb != null && (hb == body || !hb.isKinematic || hb.GetComponent<Draggable>() != null)) continue; // своё / переносимое
                if (h.collider.transform.IsChildOf(transform)) continue;
                clear = Mathf.Min(clear, h.distance);
            }
            return clear;
        }

        // ---------- процесс ----------

        void Update()
        {
            // Содержимое не выпадает само даже при наклоне/переносе коробки.
            // Достать его можно только вручную, когда коробка открыта.
            if (!IsWorking) return;
            if (tool == null) { End(false); return; }

            bool rmb = MouseInput.RightHeld;
            bool rmbPressed = rmb && !prevRmb;
            prevRmb = rmb;
            if (rmbPressed) { End(false); return; }

            float p = Progress;
            bool cameraReady = navigator == null || !navigator.IsMoving;
            if (cameraReady && cam != null && MouseInput.LeftHeld)
            {
                Vector2 s0 = cam.WorldToScreenPoint(TopWorld(0f));
                Vector2 s1 = cam.WorldToScreenPoint(TopWorld(1f));
                Vector2 seg = s1 - s0;
                if (seg.sqrMagnitude > 1f)
                {
                    float t = Mathf.Clamp01(Vector2.Dot(MouseInput.Position - s0, seg) / seg.sqrMagnitude);
                    // Скотч ведём быстрее ножа: иначе полный шов тянется слишком долго.
                    float workSpeed = CurrentWork == Work.Tape
                        ? Mathf.Max(0.1f, tapeWorkSpeed)
                        : maxWorkSpeed;
                    p = Mathf.Max(p, Mathf.MoveTowards(p, t, workSpeed * Time.deltaTime));
                }
            }
            SetProgress(p);

            // Лента и модель рулона имеют разную скорость:
            // полоска растёт по tapeWorkSpeed, рулон догоняет её по tapeModelSpeed.
            float toolP = p;
            if (CurrentWork == Work.Tape)
            {
                tapeToolProgress = Mathf.MoveTowards(
                    tapeToolProgress, p, Mathf.Max(0.1f, tapeModelSpeed) * Time.deltaTime);
                toolP = tapeToolProgress;
            }

            UpdateVisuals();
            // Скотч ставим на точку прогресса сразу: иначе лента на коробке
            // уезжает вперёд, а рулон из-за сглаживания отстаёт и «финиширует»
            // в середине шва.
            bool snapTool = tool is TapeRoll;
            tool.SetRailPose(ToolPoint(toolP), DirWorld, UpWorld, toolP * TapeLenWorld, snapTool);

            if (p >= 0.999f)
            {
                SetProgress(1f);
                tapeToolProgress = 1f;
                UpdateVisuals();
                tool.SetRailPose(ToolPoint(1f), DirWorld, UpWorld, TapeLenWorld, snapTool);
                End(true);
            }
        }

        void SetProgress(float p)
        {
            if (CurrentWork == Work.Tape) tapeProgress = p; else cutProgress = p;
        }

        void End(bool finished)
        {
            Work w = CurrentWork;
            CurrentWork = Work.None;
            if (Active == this) Active = null;

            if (tool != null) PutToolDown();
            tool = null;

            if (w == Work.Cut && finished) FinishCut();
            if (w == Work.Tape)
            {
                if (finished) FinishTape();
                else
                {
                    // не доклеили - лента отрывается, крышки снова свободны.
                    tapeProgress = 0f;
                    tape.gameObject.SetActive(false);
                    if (hingeA != null) hingeA.SetLocked(false);
                    if (hingeB != null) hingeB.SetLocked(false);
                }
            }

            body.isKinematic = savedKinematic;
            draggable.canBeDragged = savedCanBeDragged;

            if (dragController != null) dragController.enabled = true;
            if (navigator != null) navigator.EndOverride();

            if (finished && w == Work.Cut) onCutFinished.Invoke();
            if (finished && w == Work.Tape) onTapeFinished.Invoke();
        }

        void FinishCut()
        {
            IsCut = true;
            tape.gameObject.SetActive(false);

            // половинки скотча приклеены к своим крышкам.
            AttachStrip(flapA);
            AttachStrip(flapB);

            foreach (var h in new[] { hingeA, hingeB })
            {
                if (h == null) continue;
                h.SetLocked(false);
                h.Kick(flapKick);
            }

            ReleaseContents();
        }

        void AttachStrip(Transform flap)
        {
            if (flap == null) return;
            float side = Vector3.Dot(flap.localPosition - tapePos, widthDirL) >= 0f ? 1f : -1f;
            Transform strip = strips[side > 0f ? 0 : 1];
            if (strip != null) strip.SetParent(flap, true);
        }

        void FinishTape()
        {
            IsCut = false;
            cutProgress = 0f;
            tapeProgress = 1f;
            UpdateVisuals();
            // крышки уже зафиксированы в Begin.
            StoreContents();
        }

        void PutToolDown()
        {
            Vector3 up = Vector3.up;
            Vector3 along = Vector3.ProjectOnPlane(DirWorld, up);
            if (along.sqrMagnitude < 1e-4f) along = Vector3.ProjectOnPlane(transform.forward, up);
            along.Normalize();
            Vector3 side = Vector3.Cross(up, along);

            Quaternion rot = tool.RestRotation(along);
            Bounds b = draggable.GetWorldBounds();
            float extentSide = Mathf.Abs(side.x) * b.extents.x + Mathf.Abs(side.y) * b.extents.y + Mathf.Abs(side.z) * b.extents.z;
            Rigidbody toolBody = tool.Draggable.Body;
            TapeRoll tapeTool = tool as TapeRoll;

            // скотч после заклейки - справа, нож после разреза - слева.
            // Берём ту сторону коробки, которая ближе к правой стороне экрана;
            // у скотча знак +, у ножа -.
            Vector3 camRight = cam != null ? Vector3.ProjectOnPlane(cam.transform.right, up) : Vector3.right;
            float sideDot = Vector3.Dot(side, camRight);
            if (Mathf.Abs(sideDot) < 0.01f) sideDot = 1f;
            float primarySide = Mathf.Sign(sideDot) * (tapeTool != null ? 1f : -1f);

            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? primarySide : -primarySide;
                Vector3 from = b.center + side * s * (extentSide + 0.12f) + up * (b.extents.y + 0.3f);
                var hits = Physics.RaycastAll(from, -up, b.extents.y * 2f + 1f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                RaycastHit hit = default;
                foreach (var h in hits)
                {
                    Rigidbody hb = h.collider.attachedRigidbody;
                    if (hb == body || hb == toolBody || (hb != null && hb.GetComponent<Draggable>() != null)) continue;
                    if (h.distance < best) { best = h.distance; hit = h; }
                }
                if (best < float.MaxValue)
                {
                    // Скотч кладём плашмя по нижней точке визуала, нож - с небольшим зазором,
                    // чтобы он не оказался в столе.
                    Vector3 downPoint = hit.point + (tapeTool != null ? Vector3.zero : up * 0.008f);
                    tool.DetachFromRail(downPoint, rot);
                    if (tapeTool != null) tapeTool.PlaceFlatOn(downPoint, rot);
                    else if (toolBody != null) toolBody.isKinematic = false;
                    return;
                }
            }

            // рядом некуда положить - кладём на коробку.
            Vector3 fallback = b.center + up * (b.extents.y + 0.02f);
            tool.DetachFromRail(fallback, rot);
            if (tapeTool != null) tapeTool.PlaceFlatOn(fallback, rot);
            else if (toolBody != null) toolBody.isKinematic = false;
        }

        // ---------- скотч ----------

        void CreateStrips()
        {
            for (int i = 0; i < 2; i++)
            {
                if (strips[i] != null) continue;
                bool wasActive = tape.gameObject.activeSelf;
                tape.gameObject.SetActive(true);
                GameObject g = Instantiate(tape.gameObject, transform);
                tape.gameObject.SetActive(wasActive);
                g.name = tape.name + (i == 0 ? " (половинка A)" : " (половинка B)");
                foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
                g.SetActive(false);
                strips[i] = g.transform;
            }
        }

        void DestroyStrips()
        {
            for (int i = 0; i < 2; i++)
            {
                if (strips[i] != null) Destroy(strips[i].gameObject);
                strips[i] = null;
            }
        }

        void UpdateVisuals()
        {
            if (CurrentWork == Work.Tape || (!IsCut && CurrentWork == Work.None && tapeProgress > 0f))
            {
                // заклеивание: лента от начала шва до текущей точки.
                float len = tapeProgress * tapeLen;
                bool any = len > 1e-4f;
                tape.gameObject.SetActive(any);
                if (any)
                {
                    tape.localRotation = tapeRot;
                    tape.localPosition = startL + dirL * (len * 0.5f);
                    Vector3 sc = tapeScale; sc[lenAxis] = len;
                    tape.localScale = sc;
                }
                return;
            }

            // разрез: целый скотч - от точки разреза до конца, половинки - от начала до точки.
            float cut = cutProgress * tapeLen;
            float rest = tapeLen - cut;

            bool anyRest = rest > 1e-4f;
            tape.gameObject.SetActive(anyRest);
            if (anyRest)
            {
                tape.localRotation = tapeRot;
                tape.localPosition = startL + dirL * (cut + rest * 0.5f);
                Vector3 sc = tapeScale; sc[lenAxis] = rest;
                tape.localScale = sc;
            }

            float gap = cutGap / WorldPerLocal(widthDirL);
            float half = Mathf.Max(1e-4f, (tapeWidth - gap) * 0.5f);
            for (int i = 0; i < 2; i++)
            {
                Transform st = strips[i];
                if (st == null || st.parent != transform) continue; // уже на крышке
                bool any = cut > 1e-4f;
                st.gameObject.SetActive(any);
                if (!any) continue;

                float s = i == 0 ? 1f : -1f;
                st.localRotation = tapeRot;
                st.localPosition = startL + dirL * (cut * 0.5f) + widthDirL * (s * (gap * 0.5f + half * 0.5f));
                Vector3 sc = tapeScale; sc[lenAxis] = cut; sc[widthAxis] = half;
                st.localScale = sc;
            }
        }

        // ---------- вспомогательное ----------

        static bool FlapClosed(FlapHinge h) => h == null || h.IsClosed;
        static bool FlapDragged(FlapHinge h) => h != null && h.IsDragging;

        Vector3 UpWorld => transform.TransformDirection(upL).normalized;
        Vector3 DirWorld => transform.TransformDirection(dirL).normalized;
        float TapeLenWorld => tapeLen * WorldPerLocal(lenDirL);

        /// <summary>точка на верхней грани шва, p = 0..1 от начала к концу.</summary>
        Vector3 TopWorld(float p) =>
            transform.TransformPoint(startL + dirL * (p * tapeLen) + upL * (tapeThick * 0.5f));

        /// <summary>
        /// Точка для инструмента. Рулон скотча ведём так, чтобы его край шёл
        /// по краю шва, а не центр: иначе половина рулона свисает с коробки.
        /// Нож не сдвигаем - у него по шву идёт кончик лезвия.
        /// </summary>
        Vector3 ToolPoint(float p)
        {
            Vector3 pt = TopWorld(p);
            if (tool is TapeRoll tapeTool)
            {
                // Рулон стоит на шве, а не свисает с его начала: смещаем
                // центр рулона внутрь коробки на радиус. Смещение постоянное,
                // поэтому рулон всё время едет вперёд, а не возвращается назад.
                float half = Mathf.Max(0.005f, tapeTool.radius);
                pt += DirWorld * half;
            }
            return pt;
        }


        float WorldPerLocal(Vector3 localDir) => transform.TransformVector(localDir.normalized).magnitude;

        static Vector3 Axis(int i) => i == 0 ? Vector3.right : (i == 1 ? Vector3.up : Vector3.forward);

        void OnDisable()
        {
            if (IsWorking) End(false);
            EndCarryContents(false);
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        void OnGUI()
        {
            if (!showHint || !IsWorking) return;
            string text = CurrentWork == Work.Tape ? tapeHint : cutHint;
            if (string.IsNullOrEmpty(text)) return;
            var style = new GUIStyle(GUI.skin.box)
            {
                fontSize = Mathf.Max(14, Screen.height / 36),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            float w = Mathf.Min(Screen.width - 32f, 720f);
            float h = style.fontSize * 2.6f;
            GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height - h - 24f, w, h), text, style);
        }

        /// <summary>для отладки: разрезать скотч мгновенно (только в Play).</summary>
        [ContextMenu("разрезать скотч сразу (Play)")]
        void DebugCutNow() => OpenInstantly();

        /// <summary>сразу вскрыть коробку без ножа (для помятых коробок у мусорки, отладки и т.п.).</summary>
        public void OpenInstantly()
        {
            if (!Application.isPlaying || IsCut || IsWorking) return;
            FindRig();
            if (!directionChosen) ChooseDirection();
            CreateStrips();
            cutProgress = 1f;
            UpdateVisuals();
            FinishCut();
            onCutFinished.Invoke();
        }

#if UNITY_EDITOR
        [ContextMenu("заполнить предметы из папки")]
        void FillFromFolder()
        {
            if (!UnityEditor.AssetDatabase.IsValidFolder(itemsFolder))
            {
                Debug.LogWarning($"[TapedBox] папка «{itemsFolder}» не найдена.", this);
                return;
            }
            var list = new List<GameObject>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { itemsFolder }))
            {
                var go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (go != null) list.Add(go);
            }
            UnityEditor.Undo.RecordObject(this, "Fill box items");
            possibleItems = list.ToArray();
            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log($"[TapedBox] предметов из «{itemsFolder}»: {list.Count}", this);
        }
#endif

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(interiorCenter, interiorSize);
        }
    }
}
