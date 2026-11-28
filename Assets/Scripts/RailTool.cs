using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// инструмент, который ведут по шву коробки «по рельсам»: нож (разрезать скотч) или рулон скотча (заклеить).
    /// пока игрок держит инструмент в руке и касается шва (триггер TapeCutZone), коробка забирает управление:
    /// инструмент становится кинематическим и ставится в точку на шве, которую задаёт TapedBox.
    /// </summary>
    [RequireComponent(typeof(Draggable))]
    public abstract class RailTool : MonoBehaviour
    {
        [Tooltip("насколько быстро инструмент догоняет свою позицию на «рельсах»")]
        public float poseSmoothing = 20f;

        public Draggable Draggable { get; private set; }
        /// <summary>инструмент сейчас ведётся по шву (им управляет TapedBox).</summary>
        public bool IsOnRail { get; private set; }

        protected Rigidbody rb;
        bool savedKinematic;
        RigidbodyInterpolation savedInterpolation;
        bool savedCanBeDragged;
        Vector3 targetPos;
        Quaternion targetRot;

        protected virtual void Awake()
        {
            Draggable = GetComponent<Draggable>();
            rb = GetComponent<Rigidbody>();
        }

        void OnTriggerEnter(Collider other) => TryUse(other);
        void OnTriggerStay(Collider other) => TryUse(other);

        void TryUse(Collider other)
        {
            if (IsOnRail || Draggable == null || !Draggable.IsBeingDragged) return;
            var zone = other.GetComponent<TapeCutZone>();
            if (zone != null && zone.box != null) zone.box.TryBeginWork(this);
        }

        /// <summary>
        /// поза инструмента для точки на шве. point - точка на верхней грани шва,
        /// dir - направление движения по шву, up - нормаль к крышке, progressMeters - сколько пройдено (для вращения рулона).
        /// </summary>
        protected abstract void GetRailPose(Vector3 point, Vector3 dir, Vector3 up, float progressMeters,
                                            out Vector3 position, out Quaternion rotation);

        /// <summary>поворот, в котором инструмент кладут на стол после работы (dir - вдоль шва, горизонтально).</summary>
        protected abstract Quaternion GetRestRotation(Vector3 dir);

        // ---------- вызывается из TapedBox ----------

        internal void AttachToRail()
        {
            savedKinematic = rb.isKinematic;
            savedInterpolation = rb.interpolation;
            savedCanBeDragged = Draggable.canBeDragged;

            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.None; // позу задаём сами каждый кадр
            Draggable.canBeDragged = false;
            IsOnRail = true;
            targetPos = transform.position;
            targetRot = transform.rotation;
        }

        internal void SetRailPose(Vector3 point, Vector3 dir, Vector3 up, float progressMeters, bool snap)
        {
            GetRailPose(point, dir, up, progressMeters, out targetPos, out targetRot);
            if (snap) transform.SetPositionAndRotation(targetPos, targetRot);
        }

        internal Quaternion RestRotation(Vector3 dir) => GetRestRotation(dir);

        internal void DetachFromRail(Vector3 position, Quaternion rotation)
        {
            IsOnRail = false;
            transform.SetPositionAndRotation(position, rotation);
            rb.position = position;
            rb.rotation = rotation;
            rb.isKinematic = savedKinematic;
            rb.interpolation = savedInterpolation;
            if (!rb.isKinematic)
            {
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = Vector3.zero;
#else
                rb.velocity = Vector3.zero;
#endif
                rb.angularVelocity = Vector3.zero;
            }
            Draggable.canBeDragged = savedCanBeDragged;
        }

        protected virtual void LateUpdate()
        {
            if (!IsOnRail) return;
            float k = 1f - Mathf.Exp(-poseSmoothing * Time.deltaTime);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, targetPos, k),
                Quaternion.Slerp(transform.rotation, targetRot, k));
        }
    }
}
