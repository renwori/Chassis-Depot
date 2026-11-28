using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Параметры смены, вынесенные из ShiftManager в данные.
    /// Сцена ссылается на этот ассет, поэтому баланс можно менять без правки кода.
    /// </summary>
    [CreateAssetMenu(fileName = "ShiftConfig", menuName = "PostOffice/Shift Config")]
    public class ShiftConfig : ScriptableObject
    {
        [Header("Структура смены")]
        [Min(1)] public int days = 3;
        [Min(1)] public int parcelsPerDay = 5;
        [Min(0)] public int prestampedPerDay = 2;

        [Header("Оплата")]
        [Min(0)] public int basePrice = 150;
        [Min(0)] public int pricePerKg = 100;

        [Header("Правила и таймеры")]
        [Min(1f)] public float orderSeconds = 90f;
        [Min(0f)] public float requestWeightTolerance = 0.35f;
        [Min(0f)] public float stampWeightTolerance = 0.15f;
        [Min(0.1f)] public float maxParcelWeight = 5f;
        [Min(1)] public int finesForDebts = 5;

        [Header("Прочее")]
        [Min(0.01f)] public float customerScale = 1f;
        public bool autoStart = true;

        /// <summary>Перенести значения из ассета в менеджер смены.</summary>
        public void ApplyTo(ShiftManager manager)
        {
            if (manager == null) return;

            manager.days = days;
            manager.parcelsPerDay = parcelsPerDay;
            manager.prestampedPerDay = prestampedPerDay;
            manager.basePrice = basePrice;
            manager.pricePerKg = pricePerKg;
            manager.orderSeconds = orderSeconds;
            manager.requestWeightTolerance = requestWeightTolerance;
            manager.stampWeightTolerance = stampWeightTolerance;
            manager.maxParcelWeight = maxParcelWeight;
            manager.finesForDebts = finesForDebts;
            manager.customerScale = customerScale;
            manager.autoStart = autoStart;
        }

        /// <summary>Проверка граничных значений без изменения состояния игры.</summary>
        public bool Validate(out string message)
        {
            var issues = new System.Collections.Generic.List<string>();
            if (days < 1) issues.Add("days < 1");
            if (parcelsPerDay < 1) issues.Add("parcelsPerDay < 1");
            if (prestampedPerDay < 0) issues.Add("prestampedPerDay < 0");
            if (orderSeconds < 1f) issues.Add("orderSeconds < 1");
            if (requestWeightTolerance < 0f) issues.Add("requestWeightTolerance < 0");
            if (stampWeightTolerance < 0f) issues.Add("stampWeightTolerance < 0");
            if (maxParcelWeight <= 0f) issues.Add("maxParcelWeight <= 0");
            if (finesForDebts < 1) issues.Add("finesForDebts < 1");
            if (customerScale <= 0f) issues.Add("customerScale <= 0");
            if (basePrice < 0 || pricePerKg < 0) issues.Add("отрицательная цена");

            message = issues.Count == 0 ? null : string.Join(", ", issues);
            return issues.Count == 0;
        }
    }
}
