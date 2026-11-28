using System.Collections.Generic;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Точка интереса для быстрого перемещения предметов (ПКМ -> «Переместить»).
    /// Новые точки добавляются простым созданием объекта с этим компонентом и слотами.
    /// </summary>
    public class PointOfInterest : MonoBehaviour
    {
        public static readonly List<PointOfInterest> All = new List<PointOfInterest>();

        public string displayName = "Точка";
        public Transform[] slots;
        public Transform fallback;
        [Tooltip("если задано, предметы здесь утилизируются (корзина)")]
        public ParcelBasket basket;

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        void OnDisable() => All.Remove(this);

        public Transform FindFreeSlot(Draggable item)
        {
            if (slots != null)
            {
                foreach (var s in slots)
                {
                    if (s == null) continue;
                    if (IsFree(s, item)) return s;
                }
            }
            return fallback != null && IsFree(fallback, item) ? fallback : null;
        }

        static bool IsFree(Transform slot, Draggable item)
        {
            var hits = Physics.OverlapSphere(slot.position, 0.22f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h == null) continue;
                var d = h.GetComponentInParent<Draggable>();
                if (d == null || d == item) continue;
                if (d.partOf == item || item.partOf == d) continue;
                return false;
            }
            return true;
        }

        public static bool MoveItem(Draggable item, PointOfInterest target)
        {
            if (item == null || target == null) return false;
            while (item.partOf != null && item.partOf != item) item = item.partOf;
            if (!item.canBeDragged) return false;
            if (target.basket != null)
            {
                var parcel = item.GetComponent<Parcel>();
                if (parcel != null) return target.basket.DiscardItem(parcel);
            }

            var slot = target.FindFreeSlot(item);
            if (slot == null)
            {
                GameUI.Instance?.ShowToast("Нет свободного места: " + target.displayName, new Color(1f, 0.5f, 0.4f), 2.5f);
                return false;
            }

            var rb = item.Body;
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.position = slot.position;
                rb.rotation = slot.rotation;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.WakeUp();
            }
            item.transform.SetPositionAndRotation(slot.position, slot.rotation);
            GameUI.Instance?.ShowToast("Перемещено: " + target.displayName, new Color(0.7f, 0.9f, 1f), 2f);
            return true;
        }
    }
}
