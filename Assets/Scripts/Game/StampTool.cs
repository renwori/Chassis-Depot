using System;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// штамп. берёшь в руку и прижимаешь к коробке - на ней остаётся отпечаток.
    /// штамп веса печатает последний результат взвешивания этой посылки (на любых весах).
    /// </summary>
    [RequireComponent(typeof(Draggable))]
    public class StampTool : MonoBehaviour
    {
        public StampType type = StampType.Weight;
        [Tooltip("для штампа страны")]
        public Country country = Country.None;
        [Tooltip("для штампа содержимого")]
        public DetailBrand brand = DetailBrand.General;
        [Tooltip("не ставить штамп чаще, чем раз в столько секунд")]
        public float cooldown = 0.6f;

        /// <summary>маркировка «от руки» (3-й день, свет отключили).</summary>
        public static bool HandDrawn;

        /// <summary>штамп поставлен.</summary>
        public static event Action<StampTool, Parcel> Stamped;

        Draggable draggable;
        float lastTime = -10f;

        void Awake() => draggable = GetComponent<Draggable>();

        void OnCollisionEnter(Collision c)
        {
            if (draggable == null || !draggable.IsBeingDragged) return;
            Rigidbody other = c.rigidbody;
            Parcel parcel = other != null ? other.GetComponent<Parcel>() : null;
            if (parcel == null || Time.time - lastTime < cooldown) return;
            lastTime = Time.time;

            float w = float.NaN;
            if (type == StampType.Weight && parcel.IsWeighed) w = Mathf.Round(parcel.MeasuredWeight * 100f) / 100f;

            parcel.ApplyStamp(type, country, brand, w, c.GetContact(0).point, HandDrawn);
            Stamped?.Invoke(this, parcel);
        }
    }
}
