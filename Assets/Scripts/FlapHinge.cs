using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// крышка коробки на петле. остаётся дочерним объектом коробки, а качание считается здесь, без физических шарниров:
    /// гравитация, инерция от движения коробки, затухание и упоры. поэтому крышка не отрывается, не телепортируется
    /// и не дрожит. своего Rigidbody у крышки нет - её коллайдеры входят в тело коробки (поэтому крышка
    /// честно упирается в предметы и не раскачивает коробку). для захвата мышкой на ней висит Draggable
    /// с partOf = коробка.
    /// создаётся и настраивается компонентом TapedBox автоматически.
    /// </summary>
    [AddComponentMenu("")]
    public class FlapHinge : MonoBehaviour, ICustomDrag
    {
        [Tooltip("угол открытия: 0 - закрыта, 180 - откинута наружу, ~260 - висит вдоль стенки")]
        public float angle;
        [Tooltip("максимальный угол открытия")]
        public float maxAngle = 255f;
        [Tooltip("затухание качания (1/с)")]
        public float damping = 4f;
        [Tooltip("отскок от упоров (0 - без отскока)")]
        [Range(0f, 0.8f)] public float bounce = 0.15f;
        [Tooltip("насколько сильно движение коробки раскачивает крышку")]
        public float inertiaScale = 1f;
        [Tooltip("как резко крышка следует за курсором, когда её держат")]
        public float dragStiffness = 12f;
        [Tooltip("макс. скорость поворота, когда крышку держат (град/с)")]
        public float maxDragSpeed = 540f;
        [Tooltip("с этого угла открытая крышка перестаёт сталкиваться с миром, чтобы не трясти коробку")]
        public float openCollisionAngle = 8f;

        // Открытая крышка остаётся кликабельной, но её коллайдеры не участвуют
        // в физических столкновениях: иначе они бьются о стол/пол и раскачивают коробку.
        const int OpenFlapLayer = 31;
        static bool openLayerConfigured;
        Collider[] flapColliders;
        int[] flapLayers;
        bool openLayerActive;

        /// <summary>крышка закреплена (коробка заклеена) - не качается и не берётся.</summary>
        public bool Locked { get; private set; } = true;
        public bool IsDragging { get; private set; }
        /// <summary>крышка почти закрыта (можно заклеивать).</summary>
        public bool IsClosed => angle < 4f;

        Transform box;
        Rigidbody boxBody;
        Draggable draggable;
        Vector3 hingeL, axisL, basePosL;   // в локальных координатах коробки
        Quaternion baseRotL;
        float omega;                        // град/с
        Vector3 prevBoxVel;
        bool hasPrevVel;
        float dragTarget;

        /// <summary>вызывает TapedBox: hingeLocal/axisLocal - в координатах коробки; положительный угол открывает крышку.</summary>
        internal void Init(Transform boxTransform, Rigidbody body, Vector3 hingeLocal, Vector3 axisLocal)
        {
            box = boxTransform;
            boxBody = body;
            hingeL = hingeLocal;
            axisL = axisLocal.normalized;
            basePosL = transform.localPosition;
            baseRotL = transform.localRotation;
            draggable = GetComponent<Draggable>();
            ConfigureOpenLayer();
            flapColliders = GetComponentsInChildren<Collider>(true);
            flapLayers = new int[flapColliders.Length];
            for (int i = 0; i < flapColliders.Length; i++)
                if (flapColliders[i] != null) flapLayers[i] = flapColliders[i].gameObject.layer;
            angle = 0f;
            omega = 0f;
            SetLocked(true);
            Apply();
        }

        internal void SetLocked(bool locked)
        {
            Locked = locked;
            if (locked) { angle = 0f; omega = 0f; autoActive = false; Apply(); }
            if (draggable != null) draggable.canBeDragged = !locked;
        }

        /// <summary>лёгкий толчок (град/с), например когда скотч разрезан.</summary>
        internal void Kick(float degPerSec) => omega += degPerSec;

        void FixedUpdate()
        {
            if (box == null) return;
            float dt = Time.fixedDeltaTime;

            Vector3 vel = BoxVelocity();
            Vector3 acc = hasPrevVel ? (vel - prevBoxVel) / dt : Vector3.zero;
            prevBoxVel = vel;
            hasPrevVel = true;

            if (Locked) return;

            if (IsDragging)
            {
                omega = moved ? Mathf.Clamp((dragTarget - angle) * dragStiffness, -maxDragSpeed, maxDragSpeed) : 0f;
            }
            else if (autoActive)
            {
                float diff = autoTarget - angle;
                omega = Mathf.Clamp(diff * 9f, -420f, 420f);
                if (Mathf.Abs(diff) < 0.5f) { angle = autoTarget; omega = 0f; autoActive = false; Apply(); return; }
            }
            else
            {
                // ускорение коробки ощущается крышкой как добавка к гравитации (с обратным знаком).
                acc = Vector3.ClampMagnitude(acc, 60f) * inertiaScale;
                Vector3 g = Physics.gravity - acc;

                // угловое ускорение = -dU/dθ / I. производную считаем численно - так не нужно гадать со знаками.
                const float eps = 0.01f; // рад
                Vector3 cPlus = CenterWorld(angle + eps * Mathf.Rad2Deg);
                Vector3 cMinus = CenterWorld(angle - eps * Mathf.Rad2Deg);
                float dWorkPerRad = Vector3.Dot(g, cPlus - cMinus) / (2f * eps); // = -dU/dθ на единицу массы
                float r2 = (CenterWorld(angle) - HingeWorld).sqrMagnitude;
                float alpha = dWorkPerRad / Mathf.Max(1e-5f, 4f / 3f * r2);      // пластина вокруг края: I = 4/3·m·r²

                omega += alpha * Mathf.Rad2Deg * dt;
                omega *= 1f / (1f + damping * dt);
            }

            angle += omega * dt;
            if (angle < 0f) { angle = 0f; if (omega < 0f) omega = -omega * bounce; }
            if (angle > maxAngle) { angle = maxAngle; if (omega > 0f) omega = -omega * bounce; }

            Apply();
        }

        Vector3 BoxVelocity()
        {
            if (boxBody == null) return Vector3.zero;
#if UNITY_6000_0_OR_NEWER
            return boxBody.linearVelocity;
#else
            return boxBody.velocity;
#endif
        }

        void Apply()
        {
            Quaternion q = Quaternion.AngleAxis(angle, axisL);
            transform.localPosition = hingeL + q * (basePosL - hingeL);
            transform.localRotation = q * baseRotL;
            SetOpenCollision(angle > openCollisionAngle);
        }

        static void ConfigureOpenLayer()
        {
            if (openLayerConfigured) return;
            // Слой 31 ни с чем не сталкивается, но остаётся видимым для raycast'а:
            // открытую крышку можно взять мышкой, и она не трясёт коробку.
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(OpenFlapLayer, i, true);
            openLayerConfigured = true;
        }

        void SetOpenCollision(bool open)
        {
            if (flapColliders == null || openLayerActive == open) return;
            openLayerActive = open;
            for (int i = 0; i < flapColliders.Length; i++)
            {
                var c = flapColliders[i];
                if (c == null) continue;
                c.gameObject.layer = open ? OpenFlapLayer : flapLayers[i];
            }
        }

        Vector3 HingeWorld => box.TransformPoint(hingeL);

        Vector3 CenterWorld(float deg)
        {
            Quaternion q = Quaternion.AngleAxis(deg, axisL);
            return box.TransformPoint(hingeL + q * (basePosL - hingeL));
        }

        // ---------- мышь: клик - открыть/закрыть, перетаскивание - вручную ----------

        float pressTime, pressAngle;
        Vector2 pressPos;
        bool moved;
        bool autoActive;
        float autoTarget;

        /// <summary>плавно открыть (true) или закрыть (false) крышку.</summary>
        /// <summary>крышку открыли или закрыли кликом (звук).</summary>
        public static event System.Action<FlapHinge> Toggled;

        public void AutoMove(bool open)
        {
            if (Locked) return;
            Toggled?.Invoke(this);
            autoTarget = open ? 180f : 0f;
            autoActive = true;
        }

        public void BeginCustomDrag(Ray ray)
        {
            IsDragging = true;
            moved = false;
            pressTime = Time.unscaledTime;
            pressAngle = angle;
            pressPos = MouseInput.Position;
            dragTarget = angle;
        }

        public void UpdateCustomDrag(Ray ray)
        {
            if (Locked) return;
            // пока мышь почти не сдвинулась - это клик, крышку не дёргаем.
            if (!moved && (MouseInput.Position - pressPos).sqrMagnitude < 64f) return;
            moved = true;
            autoActive = false;
            dragTarget = AngleFromRay(ray);
        }

        public void EndCustomDrag()
        {
            IsDragging = false;
            omega = Mathf.Clamp(omega, -180f, 180f); // отпустили - не улетает
            if (!moved && !Locked && Time.unscaledTime - pressTime < 0.5f)
                AutoMove(pressAngle < 90f); // клик: закрыта - открыть, открыта - закрыть
        }

        /// <summary>угол, при котором крышка смотрит на точку под курсором (в плоскости вращения петли).</summary>
        float AngleFromRay(Ray ray)
        {
            Vector3 axisW = box.TransformDirection(axisL).normalized;
            Vector3 hinge = HingeWorld;
            Vector3 closedDir = CenterWorld(0f) - hinge;

            Vector3 p;
            var plane = new Plane(axisW, hinge);
            if (plane.Raycast(ray, out float enter) && enter > 0f) p = ray.GetPoint(enter);
            else p = ray.GetPoint(Vector3.Distance(ray.origin, hinge)); // луч вдоль плоскости - берём точку на той же дальности

            Vector3 v = Vector3.ProjectOnPlane(p - hinge, axisW);
            if (v.sqrMagnitude < 1e-6f) return angle;

            float a = Vector3.SignedAngle(Vector3.ProjectOnPlane(closedDir, axisW), v, axisW);
            if (a < -90f) a += 360f; // за 180° - крышка свешивается вниз вдоль стенки
            return Mathf.Clamp(a, 0f, maxAngle);
        }
    }
}
