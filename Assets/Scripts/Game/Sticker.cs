using System;
using PostOffice.Controls;
using TMPro;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// наклейка из принтера: товар, страна, вес. взять её и кликнуть по коробке (или прижать к коробке) -
    /// она приклеивается и заменяет старую наклейку.
    /// </summary>
    [RequireComponent(typeof(Draggable))]
    public class Sticker : MonoBehaviour
    {
        public LabelData data = new LabelData();
        [Tooltip("надпись на наклейке")]
        public TextMeshPro label;

        /// <summary>наклейку приклеили к посылке.</summary>
        public static event Action<Sticker, Parcel> Applied;

        Draggable draggable;
        bool used;

        void Awake() => draggable = GetComponent<Draggable>();

        public void Setup(LabelData d)
        {
            data = d != null ? d.Clone() : new LabelData();
            name = "Наклейка";
            if (label != null)
            {
                label.text = data.Text();
                label.color = new Color(0.12f, 0.12f, 0.15f);
                label.fontStyle = FontStyles.Normal;
                label.alignment = TextAlignmentOptions.Left;
            }
        }

        /// <summary>приклеить к посылке в точке (вызывается кликом с наклейкой в руке).</summary>
        public void StickTo(Parcel parcel, Vector3 point)
        {
            if (used || parcel == null) return;
            used = true;
            parcel.ApplyLabel(data, point);
            Applied?.Invoke(this, parcel);
            Destroy(gameObject);
        }

        void OnCollisionEnter(Collision c) => TryStick(c);
        void OnCollisionStay(Collision c) => TryStick(c);

        void TryStick(Collision c)
        {
            if (used || draggable == null || !draggable.IsBeingDragged) return;
            Rigidbody other = c.rigidbody;
            Parcel parcel = other != null ? other.GetComponent<Parcel>() : null;
            if (parcel != null) StickTo(parcel, c.GetContact(0).point);
        }
    }
}
