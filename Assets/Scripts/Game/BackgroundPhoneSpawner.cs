using System.Collections;
using TMPro;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Фоновые телефоны в ТЦ: без имён и звуков шагов.
    /// Один телефон появляется в одной из заданных точек и идёт по прямой
    /// вдоль forward этой точки, затем исчезает.
    /// </summary>
    public class BackgroundPhoneSpawner : MonoBehaviour
    {
        [Header("Модели")]
        [Tooltip("Профили клиентов/телефонов. Пусто - берутся customers у ShiftManager")]
        public CustomerProfile[] profiles;

        [Header("Где и куда идут")]
        [Tooltip("Точки появления. Позиция = место, forward (синяя ось) = направление движения")]
        public Transform[] lanes;
        [Tooltip("Точка выдачи, рядом с которой нельзя спавнить")]
        public Transform pickupPoint;
        [Tooltip("Радиус запрета спавна у выдачи, м")]
        public float pickupSafeRadius = 3.2f;

        [Header("Движение")]
        public float speed = 1.15f;
        [Tooltip("Сколько метров телефон идёт до исчезновения")]
        public float walkDistance = 18f;
        [Tooltip("Высота модели телефона, м")]
        public float phoneHeight = 1.8f;

        [Header("Спавн")]
        [Min(1f)] public float minInterval = 1f;
        [Min(1f)] public float maxInterval = 10f;
        [Tooltip("Слои препятствий. Если путь занят - телефон не появляется")]
        public LayerMask obstacleMask = ~0;
        [Tooltip("Постоянно спавнить фоновые телефоны")]
        public bool spawning = true;

        int lastLane = -1;

        void Start()
        {
            if (profiles == null || profiles.Length == 0)
            {
                var shift = FindAnyObjectByType<ShiftManager>();
                if (shift != null) profiles = shift.customers;
            }

            if (pickupPoint == null)
            {
                var window = GameObject.Find("Window_Trim");
                if (window != null) pickupPoint = window.transform;
            }

            if (spawning) StartCoroutine(SpawnLoop());
        }

        IEnumerator SpawnLoop()
        {
            // небольшая задержка, чтобы сцена успела собраться
            yield return new WaitForSeconds(0.5f);
            while (spawning)
            {
                yield return new WaitForSeconds(Random.Range(
                    Mathf.Max(1f, minInterval), Mathf.Max(1f, maxInterval)));
                TrySpawn();
            }
        }

        void TrySpawn()
        {
            if (profiles == null || profiles.Length == 0) return;

            Transform lane = PickLane();
            if (lane == null) return;

            if (pickupPoint != null &&
                Vector3.Distance(lane.position, pickupPoint.position) < pickupSafeRadius)
                return;

            Vector3 direction = lane.forward;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.right;
            direction.Normalize();

            Vector3 feet = lane.position;
            Vector3 head = feet + Vector3.up * Mathf.Max(0.4f, phoneHeight * 0.5f);
            Vector3 end = head + direction * Mathf.Max(1f, walkDistance);

            // Не спавним внутри препятствия и не пускаем телефон сквозь стену.
            if (Physics.CheckSphere(head, 0.28f, obstacleMask, QueryTriggerInteraction.Ignore)) return;
            if (Physics.Linecast(head, end, obstacleMask, QueryTriggerInteraction.Ignore)) return;

            CustomerProfile profile = profiles[Random.Range(0, profiles.Length)];
            if (profile == null || profile.modelPrefab == null) return;

            var root = new GameObject("Фоновый телефон");
            root.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(direction, Vector3.up));

            GameObject source = profile.modelPrefab;
            if (!string.IsNullOrEmpty(profile.modelVariant))
            {
                var variant = source.transform.Find(profile.modelVariant);
                if (variant != null) source = variant.gameObject;
            }

            var model = Instantiate(source, root.transform, false);
            model.name = "Модель";
            FitAndCenter(model, phoneHeight);

            // Фон не должен перехватывать клики/физику, иметь имена и звуки шагов.
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
                col.enabled = false;
            foreach (var audio in root.GetComponentsInChildren<AudioSource>(true))
                audio.enabled = false;
            foreach (var label in root.GetComponentsInChildren<TextMeshPro>(true))
                label.gameObject.SetActive(false);

            var walker = root.AddComponent<BackgroundPhoneWalker>();
            walker.Init(direction, speed, walkDistance, model.transform);
        }

        Transform PickLane()
        {
            if (lanes == null || lanes.Length == 0) return transform;
            if (lanes.Length == 1) return lanes[0];

            int index = Random.Range(0, lanes.Length);
            if (index == lastLane) index = (index + 1) % lanes.Length;
            lastLane = index;
            return lanes[index];
        }

        static void FitAndCenter(GameObject model, float targetHeight)
        {
            if (model == null) return;

            Bounds b = BoundsOf(model);
            float nativeHeight = Mathf.Max(0.1f, b.size.y);
            model.transform.localScale *= targetHeight / nativeHeight;

            Bounds local = LocalBounds(model);
            Vector3 worldCenter = model.transform.TransformPoint(local.center);
            Vector3 holderCenter = model.transform.parent.InverseTransformPoint(worldCenter);
            model.transform.localPosition -= holderCenter;
            model.transform.position += Vector3.up * (targetHeight * 0.5f);
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static Bounds LocalBounds(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            var matrix = model.transform.worldToLocalMatrix;
            bool has = false;
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                Bounds rb = r.bounds;
                Vector3 min = rb.min, max = rb.max;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = new Vector3(
                        (i & 1) == 0 ? min.x : max.x,
                        (i & 2) == 0 ? min.y : max.y,
                        (i & 4) == 0 ? min.z : max.z);
                    Vector3 lp = matrix.MultiplyPoint3x4(p);
                    if (!has) { b = new Bounds(lp, Vector3.zero); has = true; }
                    else b.Encapsulate(lp);
                }
            }
            return b;
        }
    }
}
