using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace PostOffice.Controls
{
    /// <summary>
    /// свой способ перетаскивания вместо физического (например, крышка коробки поворачивается вокруг петли).
    /// если компонент с этим интерфейсом висит рядом с Draggable, DragController не двигает Rigidbody,
    /// а только передаёт луч от курсора.
    /// </summary>
    public interface ICustomDrag
    {
        void BeginCustomDrag(Ray ray);
        void UpdateCustomDrag(Ray ray);
        void EndCustomDrag();
    }

    /// <summary>
    /// вешается на предмет, который можно таскать мышкой (посылка, предмет из корзины, гирька...).
    /// нужны Rigidbody и коллайдер(ы). исключение - части со своим способом перетаскивания (ICustomDrag),
    /// например крышка коробки: у неё Rigidbody нет, её коллайдеры - часть коробки.
    /// </summary>
    [DisallowMultipleComponent]
    public class Draggable : MonoBehaviour
    {
        [Tooltip("можно ли сейчас брать предмет (например, выключить, когда посылку отдали клиенту)")]
        public bool canBeDragged = true;

        [Tooltip("держать предмет ровно, пока он в руке (не кувыркается)")]
        public bool keepUpright = true;

        [Tooltip("управлять поворотом предмета в руке (доворот, вращение на пкм). " +
                 "выключите для деталей на шарнире (крышки коробки): их поворот задаёт шарнир")]
        public bool controlRotation = true;
        [Tooltip("Фиксировать мировой поворот предмета в руке (например, нож: X:0, Y:200, Z:0)")]
        public bool overrideHeldRotation;
        public Vector3 heldEuler = Vector3.zero;

        [Tooltip("разрешить телепорт к курсору, если предмет застрял и сильно отстал. " +
                 "выключите для коробок с содержимым: иначе содержимое останется на месте")]
        public bool allowTeleport = true;

        [Tooltip("макс. скорость в руке (м/с). 0 - как в DragController")]
        [Min(0f)] public float maxDragSpeed = 0f;
        [Tooltip("макс. ускорение в руке (м/с²). 0 - без ограничения. " +
                 "для коробок с содержимым - чтобы тряска не выбивала предметы сквозь стенки")]
        [Min(0f)] public float maxDragAcceleration = 0f;

        [Tooltip("это часть другого предмета (крышка коробки). для зон (весы, мусорка) считается этим предметом, " +
                 "а если саму часть сейчас брать нельзя - хватается целый предмет")]
        public Draggable partOf;

        /// <summary>свой способ перетаскивания (если есть).</summary>
        public ICustomDrag CustomDrag { get; private set; }

        [Header("подсветка при наведении")]
        [Tooltip("слегка подкрашивать предмет, когда на него наведён курсор")]
        public bool tintOnHover = true;
        public Color hoverTint = new Color(1f, 0.92f, 0.55f);
        [Tooltip("или свой объект-подсветка (обводка и т.п.) - включается при наведении")]
        public GameObject highlight;

        [Header("события")]
        public UnityEvent onHoverEnter = new UnityEvent();
        public UnityEvent onHoverExit = new UnityEvent();
        public UnityEvent onPickedUp = new UnityEvent();
        public UnityEvent onDropped = new UnityEvent();

        public Rigidbody Body { get; private set; }
        public bool IsBeingDragged { get; private set; }
        public bool IsHovered { get; private set; }

        /// <summary>предмет прямо сейчас касается другого подвижного тела (коробки, другого предмета).</summary>
        public bool TouchingDynamicBody => Time.time - lastDynamicContact < 0.1f;
        float lastDynamicContact = -1f;

        void OnCollisionEnter(Collision c) => NoteContact(c);
        void OnCollisionStay(Collision c) => NoteContact(c);

        void NoteContact(Collision c)
        {
            Rigidbody other = c.rigidbody;
            if (other == null || other == Body || other.isKinematic) return;
            // то, что лежит внутри самого предмета (содержимое коробки), - не препятствие.
            if (IsBeingDragged && GetWorldBounds().Contains(other.worldCenterOfMass)) return;
            lastDynamicContact = Time.time;
        }

        /// <summary>зоны (весы, мусорка, окно...), в которых предмет сейчас находится.</summary>
        public IReadOnlyCollection<DropZone> Zones => zones;

        readonly HashSet<DropZone> zones = new HashSet<DropZone>();
        Collider[] colliders;
        Renderer[] renderers;
        MaterialPropertyBlock mpb;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP / HDRP
        static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            CustomDrag = GetComponent<ICustomDrag>();
            RefreshParts();
            if (highlight != null) highlight.SetActive(false);
        }

        /// <summary>вызови, если поменял коллайдеры/меши у предмета во время игры.</summary>
        public void RefreshParts()
        {
            colliders = GetComponentsInChildren<Collider>();
            renderers = GetComponentsInChildren<Renderer>();
            if (CustomDrag == null) CustomDrag = GetComponent<ICustomDrag>();
        }

        /// <summary>габариты предмета в мире (только его собственные, не триггеры).</summary>
        public Bounds GetWorldBounds()
        {
            bool has = false;
            Bounds b = new Bounds(transform.position, Vector3.zero);
            foreach (var c in colliders)
            {
                if (c == null || !c.enabled || c.isTrigger || c.attachedRigidbody != Body) continue;
                if (!has) { b = c.bounds; has = true; }
                else b.Encapsulate(c.bounds);
            }
            return b;
        }

        // ---------- вызывается из DragController ----------

        internal void NotifyHoverEnter()
        {
            IsHovered = true;
            SetHighlight(true);
            onHoverEnter.Invoke();
        }

        internal void NotifyHoverExit()
        {
            IsHovered = false;
            SetHighlight(false);
            onHoverExit.Invoke();
        }

        internal void NotifyPickedUp()
        {
            IsBeingDragged = true;
            RefreshParts();
            foreach (var z in new List<DropZone>(zones)) if (z != null) z.OnItemLifted(this);
            onPickedUp.Invoke();
        }

        internal void NotifyDropped()
        {
            IsBeingDragged = false;
            foreach (var z in new List<DropZone>(zones)) if (z != null) z.OnItemReleased(this);
            onDropped.Invoke();
        }

        // ---------- вызывается из DropZone ----------

        internal void EnterZone(DropZone z) => zones.Add(z);
        internal void ExitZone(DropZone z) => zones.Remove(z);

        void OnDisable()
        {
            // OnTriggerExit не срабатывает при выключении/удалении - убираемся сами.
            foreach (var z in new List<DropZone>(zones)) if (z != null) z.ForceRemove(this);
            zones.Clear();
            if (IsHovered) NotifyHoverExit();
            IsBeingDragged = false;
        }

        void SetHighlight(bool on)
        {
            if (highlight != null) highlight.SetActive(on);
            if (!tintOnHover || renderers == null) return;

            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (!on) { r.SetPropertyBlock(null); continue; }

                var mat = r.sharedMaterial;
                Color baseColor = Color.white;
                if (mat != null)
                {
                    if (mat.HasProperty(BaseColorId)) baseColor = mat.GetColor(BaseColorId);
                    else if (mat.HasProperty(ColorId)) baseColor = mat.GetColor(ColorId);
                }
                Color tinted = Color.Lerp(baseColor, hoverTint, 0.45f);
                r.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, tinted);
                mpb.SetColor(ColorId, tinted);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
