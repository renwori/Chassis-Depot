using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// предмет не может покинуть область (инструменты рабочего стола): поставить его можно только внутри,
    /// а если он всё же выпал - возвращается на последнее место внутри области.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class AreaLimit : MonoBehaviour
    {
        [Tooltip("область в мире (центр и размер)")]
        public Bounds area = new Bounds(Vector3.zero, Vector3.one);

        Rigidbody rb;
        Vector3 lastPos;
        Quaternion lastRot;
        bool hasLast;

        public bool Contains(Vector3 worldPoint) => area.Contains(worldPoint);

        void Awake() => rb = GetComponent<Rigidbody>();

        void FixedUpdate()
        {
            if (rb == null || rb.isKinematic) return;

            // Пока предмет держат в руке, он может выйти за границу рабочей зоны:
            // не возвращаем его назад, иначе DragController тянет вперёд, AreaLimit
            // телепортирует обратно, и предмет начинает скакать между двумя точками.
            var draggable = GetComponent<Draggable>();
            if (draggable != null && draggable.IsBeingDragged)
            {
                lastPos = rb.position;
                lastRot = rb.rotation;
                hasLast = true;
                return;
            }

            if (area.Contains(rb.worldCenterOfMass))
            {
                if (rb.IsSleeping() || rb.linearVelocity.sqrMagnitude < 0.01f)
                {
                    lastPos = rb.position; lastRot = rb.rotation; hasLast = true;
                }
                return;
            }
            if (!hasLast) return;
            rb.position = lastPos;
            rb.rotation = lastRot;
            transform.SetPositionAndRotation(lastPos, lastRot);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.5f);
            Gizmos.DrawWireCube(area.center, area.size);
        }
    }
}
