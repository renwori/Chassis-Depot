using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Физический ползунок громкости на радио: тянем вдоль дорожки,
    /// в сторону «минус» громкость меньше, в сторону «плюс» — больше.
    /// Работает только после приближения камеры.
    /// </summary>
    public class RadioVolumeSlider : MonoBehaviour, ICustomDrag, IHoverTarget
    {
        public Radio radio;
        public Transform track;
        public Transform slider;
        [Tooltip("у модели знак + находится со стороны меньшей мировой X, поэтому по умолчанию шкала инвертирована")]
        public bool invertPlusMinus = true;

        public bool interactable { get; private set; }

        Collider trackCollider;
        Draggable draggable;
        float minX, maxX;
        bool dragging;

        void Awake()
        {
            trackCollider = GetComponent<Collider>();
            draggable = GetComponent<Draggable>();
        }

        void Start()
        {
            if (radio == null) radio = GetComponentInParent<Radio>();
            if (track == null) track = transform;
            if (slider == null && radio != null) slider = radio.transform.Find("Volume_Slider");
            Measure();
            if (radio != null) Apply(radio.volume);
        }

        void Measure()
        {
            minX = float.MaxValue;
            maxX = float.MinValue;
            var r = track != null ? track.GetComponent<Renderer>() : null;
            if (r != null)
            {
                var b = r.bounds;
                minX = b.min.x;
                maxX = b.max.x;
            }
            if (minX == float.MaxValue || maxX - minX < 1e-4f)
            {
                // запасной вариант, если у дорожки нет рендерера
                minX = transform.position.x - 0.05f;
                maxX = transform.position.x + 0.05f;
            }

            float margin = 0.004f;
            var sr = slider != null ? slider.GetComponent<Renderer>() : null;
            if (sr != null) margin = sr.bounds.extents.x;
            minX += margin;
            maxX -= margin;
        }

        /// <summary>ползунок активен только в приближении к радио.</summary>
        public void SetInteractable(bool value)
        {
            interactable = value;
            if (trackCollider == null) trackCollider = GetComponent<Collider>();
            if (trackCollider != null) trackCollider.enabled = value;
            if (draggable == null) draggable = GetComponent<Draggable>();
            if (draggable != null) draggable.canBeDragged = value;
            if (!value) dragging = false;
        }

        public void BeginCustomDrag(Ray ray)
        {
            if (!interactable || radio == null) return;
            dragging = true;
            ApplyRay(ray);
        }

        public void UpdateCustomDrag(Ray ray)
        {
            if (!dragging || radio == null) return;
            ApplyRay(ray);
        }

        public void EndCustomDrag() => dragging = false;

        void ApplyRay(Ray ray)
        {
            var plane = new Plane(radio.transform.forward, track.position);
            if (!plane.Raycast(ray, out float enter)) return;
            Vector3 p = ray.GetPoint(enter);
            Apply(ValueAt(p.x));
        }

        float ValueAt(float worldX)
        {
            return invertPlusMinus
                ? Mathf.InverseLerp(maxX, minX, worldX)
                : Mathf.InverseLerp(minX, maxX, worldX);
        }

        float XAt(float t)
        {
            return invertPlusMinus
                ? Mathf.Lerp(maxX, minX, t)
                : Mathf.Lerp(minX, maxX, t);
        }

        void Apply(float t)
        {
            t = Mathf.Clamp01(t);
            radio.SetVolume(t);
            if (slider != null)
            {
                Vector3 p = slider.position;
                p.x = XAt(t);
                slider.position = p;
            }
        }

        public string HoverName => "Громкость: влево минус, вправо плюс";
        public Transform HighlightRoot => transform;
    }
}
