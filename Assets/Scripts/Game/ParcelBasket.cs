using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Корзина у мусорки: сюда выбрасывают ненужные посылки, отсюда берут помятые коробки для пересборки.
    /// Сами помятые коробки спавнит ShiftManager в spareSpawnPoints, чтобы они были частью утреннего склада.
    /// </summary>
    public class ParcelBasket : MonoBehaviour
    {
        public ShiftManager shift;
        public DropZone zone;
        [Tooltip("точки, где лежат помятые коробки (их использует ShiftManager)")]
        public Transform[] spareSpawnPoints;

        void Start()
        {
            if (zone != null) zone.ItemPlaced += OnPlaced;
        }

        void OnDestroy()
        {
            if (zone != null) zone.ItemPlaced -= OnPlaced;
        }

        void OnPlaced(Draggable d)
        {
            if (d == null) return;
            var parcel = d.GetComponentInParent<Parcel>();
            if (parcel != null) DiscardItem(parcel);
        }

        /// <summary>утилизировать посылку (из DropZone или через ПКМ -> Переместить).</summary>
        public bool DiscardItem(Parcel parcel)
        {
            if (parcel == null || parcel.Delivered) return false;
            // Помятые коробки и коробки из трубы тоже можно выбросить,
            // но они не являются заказами и не увеличивают счётчик утилизации.
            if (!parcel.isSpare && shift != null) shift.RegisterUtilized();
            Destroy(parcel.gameObject);
            return true;
        }
    }
}
