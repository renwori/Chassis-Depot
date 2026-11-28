using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace PostOffice.Controls
{
    /// <summary>
    /// пример использования DropZone: электронные весы.
    /// складывает массу (Rigidbody.mass) всего, что лежит в зоне, и отдаёт строку для экрана весов.
    /// в onWeightText можно перетащить любой TextMeshPro / Text и выбрать свойство text.
    /// </summary>
    public class WeighingScale : MonoBehaviour
    {
        public DropZone zone;

        [Tooltip("формат вывода. {0} - вес в кг")]
        public string format = "{0:0.00} кг";
        [Tooltip("множитель для экрана: 1000 - показывать граммы (формат \"{0:0} г\")")]
        public float displayMultiplier = 1f;

        [Tooltip("шаг округления показаний (кг). 0 - без округления")]
        [Min(0f)] public float step = 0.05f;

        public UnityEvent<string> onWeightText = new UnityEvent<string>();
        public UnityEvent<float> onWeightChanged = new UnityEvent<float>();

        /// <summary>текущий вес на весах, кг.</summary>
        public float Weight { get; private set; }

        [Tooltip("весы включены (на 3-й день свет отключают - электронные весы не работают)")]
        public bool powered = true;
        [Tooltip("сколько секунд показания должны не меняться, чтобы посылка считалась взвешенной")]
        public float settleTime = 0.5f;

        float shown = float.NaN;
        bool wasPowered = true;
        float stableSince;

        void Awake()
        {
            // Экран весов — отдельный TMP в сцене. Уменьшаем базовый размер
            // и включаем подгонку, чтобы длинные показания не вылезали за рамку.
            var texts = FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            foreach (var t in texts)
            {
                if (t == null || t.name != "Показания") continue;
                t.enableAutoSizing = true;
                t.fontSizeMin = 0.45f;
                t.fontSizeMax = 1.1f;
                t.fontSize = 1.1f;
                t.overflowMode = TextOverflowModes.Truncate;
            }
        }

        void Reset()
        {
            zone = GetComponentInChildren<DropZone>();
        }

        /// <summary>
        /// Содержимое коробки не считаем отдельным предметом на весах: его
        /// масса входит в массу коробки, пока коробка стоит на весах.
        /// Иначе после снятия коробки содержимое оставалось в PlacedItems
        /// и весы продолжали показывать старый вес.
        /// </summary>
        static bool IsContentOfBox(Draggable d)
        {
            var parent = d.transform.parent;
            return parent != null && parent.GetComponentInParent<TapedBox>() != null;
        }

        static float ContentsMass(TapedBox box)
        {
            if (box == null || !box.IsCut) return 0f;
            float sum = 0f;
            var seen = new System.Collections.Generic.HashSet<Rigidbody>();
            foreach (var go in box.CurrentContents())
            {
                if (go == null) continue;
                var rb = go.GetComponent<Rigidbody>();
                if (rb != null && seen.Add(rb)) sum += rb.mass;
            }
            return sum;
        }

        void Update()
        {
            if (zone == null) return;

            if (!powered)
            {
                if (wasPowered) { onWeightText.Invoke(""); shown = float.NaN; Weight = 0f; }
                wasPowered = false;
                return;
            }
            if (!wasPowered) shown = float.NaN; // включились - сразу обновить экран
            wasPowered = true;

            float sum = 0f;
            PostOffice.Game.Parcel parcel = null;
            int parcels = 0;
            foreach (var d in zone.PlacedItems)
            {
                if (d == null || !d.isActiveAndEnabled || d.Body == null) continue;
                if (IsContentOfBox(d)) continue;
                sum += d.Body.mass;
                var box = d.GetComponent<TapedBox>();
                if (box != null) sum += ContentsMass(box);
                var p = d.GetComponent<PostOffice.Game.Parcel>();
                if (p != null) { parcel = p; parcels++; }
            }

            if (step > 0f) sum = Mathf.Round(sum / step) * step;

            if (!Mathf.Approximately(sum, shown))
            {
                shown = sum;
                Weight = sum;
                stableSince = Time.time;
                onWeightChanged.Invoke(sum);
                onWeightText.Invoke(string.Format(format, sum * displayMultiplier));
            }

            // посылка лежит одна и показания устоялись - запоминаем результат взвешивания.
            // если рядом с ней на весах что-то ещё, запомнится и это (как в жизни).
            if (parcels == 1 && Time.time - stableSince >= settleTime) { parcel.SetMeasuredWeight(sum); PostOffice.Game.WeightLog.Record(sum); }
        }
    }
}
