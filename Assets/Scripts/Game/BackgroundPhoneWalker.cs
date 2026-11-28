using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>Простое движение фонового телефона по прямой без звуков и коллизий.</summary>
    public class BackgroundPhoneWalker : MonoBehaviour
    {
        Vector3 direction;
        float speed;
        float maxDistance;
        float traveled;
        float baseY;
        Transform visual;
        Quaternion visualRest;

        public void Init(Vector3 direction, float speed, float maxDistance, Transform visual = null)
        {
            this.direction = direction.normalized;
            this.speed = Mathf.Max(0.05f, speed);
            this.maxDistance = Mathf.Max(0.5f, maxDistance);
            this.visual = visual;
            if (visual != null) visualRest = visual.localRotation;
            baseY = transform.position.y;
            traveled = 0f;
        }

        void Update()
        {
            if (direction.sqrMagnitude < 0.001f) return;
            float step = speed * Time.deltaTime;
            transform.position += direction * step;
            traveled += step;

            // Покачивание как у обычных покупателей: лёгкий подскок при шаге
            // и наклон корпуса/головы влево-вправо.
            Vector3 p = transform.position;
            p.y = baseY + Mathf.Abs(Mathf.Sin(traveled * 6f)) * 0.045f;
            transform.position = p;
            if (visual != null)
                visual.localRotation = visualRest *
                    Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.7f) * 3f);

            if (traveled >= maxDistance) Destroy(gameObject);
        }
    }
}
