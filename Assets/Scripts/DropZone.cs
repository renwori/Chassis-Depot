using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace PostOffice.Controls
{
    [Serializable] public class DraggableEvent : UnityEvent<Draggable> { }

    /// <summary>
    /// зона, куда кладут предметы: весы, мусорка, окно выдачи, коробка при пересборке...
    /// нужен коллайдер с галочкой Is Trigger (ставится сама при добавлении компонента).
    /// «положили» = предмет отпустили, и он оказался внутри зоны.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class DropZone : MonoBehaviour
    {
        [Tooltip("принимать только предметы с этим тегом (пусто - любые)")]
        public string requiredTag = "";

        [Header("события")]
        [Tooltip("предмет положили в зону")]
        public DraggableEvent onItemPlaced = new DraggableEvent();
        [Tooltip("предмет забрали из зоны")]
        public DraggableEvent onItemRemoved = new DraggableEvent();

        public event Action<Draggable> ItemPlaced;
        public event Action<Draggable> ItemRemoved;

        /// <summary>что сейчас лежит в зоне.</summary>
        public IReadOnlyList<Draggable> PlacedItems => placed;

        // у предмета может быть несколько коллайдеров - считаем, сколько из них внутри.
        readonly Dictionary<Draggable, int> overlaps = new Dictionary<Draggable, int>();
        readonly List<Draggable> placed = new List<Draggable>();

        void Reset()
        {
            var c = GetComponent<Collider>();
            if (c != null) c.isTrigger = true;
        }

        bool Accepts(Draggable d)
        {
            return string.IsNullOrEmpty(requiredTag) || d.CompareTag(requiredTag);
        }

        static Draggable FromCollider(Collider other)
        {
            // триггеры предмета (например, зона касания ножом над скотчем) - не сам предмет.
            if (other.isTrigger) return null;
            Rigidbody body = other.attachedRigidbody;
            Draggable d = body != null ? body.GetComponent<Draggable>() : null;
            // крышка коробки и т.п. считается самой коробкой.
            while (d != null && d.partOf != null && d.partOf != d) d = d.partOf;
            return d;
        }

        void OnTriggerEnter(Collider other)
        {
            Draggable d = FromCollider(other);
            if (d == null || !Accepts(d)) return;

            overlaps.TryGetValue(d, out int n);
            overlaps[d] = n + 1;
            if (n == 0)
            {
                d.EnterZone(this);
                if (!d.IsBeingDragged) Place(d); // упал/скатился в зону сам
            }
        }

        void OnTriggerExit(Collider other)
        {
            Draggable d = FromCollider(other);
            if (d == null || !overlaps.TryGetValue(d, out int n)) return;

            n--;
            if (n <= 0)
            {
                overlaps.Remove(d);
                d.ExitZone(this);
                Remove(d);
            }
            else
            {
                overlaps[d] = n;
            }
        }

        internal void OnItemLifted(Draggable d) => Remove(d);

        internal void OnItemReleased(Draggable d)
        {
            if (overlaps.ContainsKey(d)) Place(d);
        }

        internal void ForceRemove(Draggable d)
        {
            overlaps.Remove(d);
            Remove(d);
        }

        void Place(Draggable d)
        {
            if (placed.Contains(d)) return;
            placed.Add(d);
            onItemPlaced.Invoke(d);
            ItemPlaced?.Invoke(d);
        }

        void Remove(Draggable d)
        {
            if (!placed.Remove(d)) return;
            onItemRemoved.Invoke(d);
            ItemRemoved?.Invoke(d);
        }
    }
}
