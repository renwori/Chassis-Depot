using System.Collections;
using TMPro;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// клиент у окна. внешность - заглушка из примитивов: тело и голова-смартфон с экраном (потом заменить моделью).
    /// умеет подойти к окну, уйти и (Пиксель) иногда полыхать огнём.
    /// </summary>
    public class Customer : MonoBehaviour, PostOffice.Controls.IClickable, PostOffice.Controls.IHoverTarget
    {
        public CustomerProfile Profile { get; private set; }
        public bool IsWalking { get; private set; }

        Transform head, body;
        ParticleSystem fire;
        TextMeshPro nameLabel;
        float fireTimer;
        bool leaning;
        Camera cam;

        public static Customer Create(CustomerProfile profile, Vector3 position, Quaternion facing, float scale = 1f)
        {
            var go = new GameObject("Клиент: " + profile.displayName);
            go.transform.SetPositionAndRotation(position, facing);
            go.transform.localScale = Vector3.one * scale;
            var c = go.AddComponent<Customer>();
            c.Profile = profile;
            c.Build();
            return c;
        }

        static Material MakeMat(Color col)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh != null ? sh : Shader.Find("Standard"));
            m.SetColor("_BaseColor", col);
            m.SetColor("_Color", col);
            return m;
        }

        void Build()
        {
            if (Profile.modelPrefab != null)
            {
                BuildPhoneModel();
                return;
            }

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.name = "Тело";
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.75f, 0.45f);
            body.GetComponent<MeshRenderer>().sharedMaterial = MakeMat(Profile.bodyColor);
            this.body = body.transform;

            // голова - смартфон
            head = new GameObject("Голова").transform;
            head.SetParent(transform, false);
            head.localPosition = new Vector3(0f, 1.85f, 0f);
            var phone = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(phone.GetComponent<Collider>());
            phone.name = "Корпус";
            phone.transform.SetParent(head, false);
            phone.transform.localScale = new Vector3(0.36f, 0.66f, 0.06f);
            phone.GetComponent<MeshRenderer>().sharedMaterial = MakeMat(Profile.phoneColor);

            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(screen.GetComponent<Collider>());
            screen.name = "Экран";
            screen.transform.SetParent(head, false);
            // клиент смотрит вперёд (+Z) - в комнату; quad виден со стороны своей -Z, поэтому разворачиваем
            screen.transform.localPosition = new Vector3(0f, 0f, 0.031f);
            screen.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            screen.transform.localScale = new Vector3(0.31f, 0.58f, 1f);
            var sm = MakeMat(Profile.screenColor);
            sm.EnableKeyword("_EMISSION");
            sm.SetColor("_EmissionColor", Profile.screenColor * 0.6f);
            screen.GetComponent<MeshRenderer>().sharedMaterial = sm;

            // глаза на экране
            for (int i = 0; i < 2; i++)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(eye.GetComponent<Collider>());
                eye.name = "Глаз";
                eye.transform.SetParent(head, false);
                eye.transform.localPosition = new Vector3(i == 0 ? -0.07f : 0.07f, 0.08f, 0.035f);
                eye.transform.localScale = new Vector3(0.06f, 0.08f, 0.02f);
                eye.GetComponent<MeshRenderer>().sharedMaterial = MakeMat(Color.white);
            }

            // имя над головой
            var label = new GameObject("Имя");
            label.transform.SetParent(transform, false);
            label.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            nameLabel = label.AddComponent<TextMeshPro>();
            nameLabel.text = Profile.displayName;
            nameLabel.fontSize = 2.2f;
            nameLabel.alignment = TextAlignmentOptions.Center;
            nameLabel.color = Color.white;
            nameLabel.outlineWidth = 0.2f;
            nameLabel.outlineColor = new Color32(0, 0, 0, 200);
            nameLabel.rectTransform.sizeDelta = new Vector2(2f, 0.4f);
            nameLabel.gameObject.SetActive(Profile.showNameLabel);

            // коллайдер - чтобы по покупателю можно было кликнуть (начать разговор)
            var cc = gameObject.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, 1.15f, 0f);
            cc.height = 2.3f;
            cc.radius = 0.35f;

            if (Profile.catchesFire) BuildFire();
            fireTimer = Random.Range(3f, 7f);
        }

        void BuildPhoneModel()
        {
            var holder = new GameObject("Модель телефона").transform;
            holder.SetParent(transform, false);

            // В Nafin.fbx лежат три цветовых варианта сразу. Берём только выбранный,
            // иначе клиент приходит тремя моделями одновременно.
            GameObject source = Profile.modelPrefab;
            if (!string.IsNullOrEmpty(Profile.modelVariant))
            {
                var variant = source.transform.Find(Profile.modelVariant);
                if (variant != null) source = variant.gameObject;
            }

            var model = Instantiate(source, holder, false);
            model.name = "Телефон";
            model.transform.localPosition = Vector3.zero;

            // Модели телефонов в FBX лежат не в нуле, а их корневой масштаб — 100.
            Bounds pb = BoundsOf(source);
            float nativeHeight = Mathf.Max(0.1f, pb.size.y);
            float targetHeight = 1.8f;
            model.transform.localScale *= targetHeight / nativeHeight;

            // Центрируем уже после масштабирования: localPosition задаётся в
            // координатах holder, поэтому переводим туда смещение центра.
            Bounds local = LocalMeshBounds(model);
            Vector3 worldCenter = model.transform.TransformPoint(local.center);
            Vector3 holderCenter = holder.InverseTransformPoint(worldCenter);
            model.transform.localPosition -= holderCenter;

            // модель теперь центрирована по holder; поднимаем на половину роста,
            // чтобы низ телефона стоял ровно на полу.
            model.transform.position += Vector3.up * (targetHeight * 0.5f);
            head = holder;
            body = null;

            var label = new GameObject("Имя");
            label.transform.SetParent(transform, false);
            label.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            nameLabel = label.AddComponent<TextMeshPro>();
            nameLabel.text = Profile.displayName;
            nameLabel.fontSize = 2.2f;
            nameLabel.alignment = TextAlignmentOptions.Center;
            nameLabel.color = Color.white;
            nameLabel.outlineWidth = 0.2f;
            nameLabel.outlineColor = new Color32(0, 0, 0, 200);
            nameLabel.rectTransform.sizeDelta = new Vector2(2f, 0.4f);
            nameLabel.gameObject.SetActive(Profile.showNameLabel);

            var cc = gameObject.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.height = 1.8f;
            cc.radius = 0.32f;

            if (Profile.catchesFire) BuildFire();
            fireTimer = Random.Range(3f, 7f);
        }

        static Bounds BoundsOf(GameObject go)
        {
            bool has = false;
            Bounds b = new Bounds(go != null ? go.transform.position : Vector3.zero, Vector3.zero);
            if (go == null) return b;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static Bounds LocalMeshBounds(GameObject model)
        {
            bool has = false;
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            Matrix4x4 inv = model.transform.worldToLocalMatrix;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds m = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = m.center + Vector3.Scale(m.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = inv.MultiplyPoint3x4(mf.transform.TransformPoint(c));
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        void BuildFire()
        {
            var go = new GameObject("Огонь");
            go.transform.SetParent(head, false);
            go.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            fire = go.AddComponent<ParticleSystem>();
            fire.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fire.main;
            main.loop = true;
            main.startLifetime = 0.6f;
            main.startSpeed = 0.9f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.3f, 0.05f));
            main.gravityModifier = -0.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = fire.emission; em.rateOverTime = 45f;
            var shape = fire.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = 0.12f;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var col = fire.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.yellow, 0f), new GradientColorKey(new Color(1f, 0.3f, 0f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh != null) r.sharedMaterial = new Material(sh);
        }

        void Update()
        {
            // имя всегда повёрнуто к камере
            if (cam == null) cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            if (nameLabel != null && cam != null)
                nameLabel.transform.rotation = cam.transform.rotation;

            // голова чуть покачивается
            if (head != null && !leaning) head.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.7f) * 3f);

            // Пиксель время от времени полыхает
            if (fire != null)
            {
                fireTimer -= Time.deltaTime;
                if (fireTimer <= 0f)
                {
                    if (fire.isPlaying) { fire.Stop(); fireTimer = Random.Range(5f, 10f); }
                    else { fire.Play(); fireTimer = Random.Range(1.5f, 3f); }
                }
            }
        }

        // ---------- клик: начать разговор ----------

        bool waiting;

        /// <summary>покупатель ждёт, пока по нему кликнут.</summary>
        public bool WaitingForClick
        {
            get => waiting;
            set
            {
                waiting = value;
                if (nameLabel != null)
                    nameLabel.text = Profile.displayName;
            }
        }

        public event System.Action Clicked;
        /// <summary>шаг (звук шагов).</summary>
        public static event System.Action<Customer> Stepped;
        int lastStep = -1;
        public bool CanClick(PostOffice.Controls.Draggable held) => waiting;
        public void OnClicked(RaycastHit hit) { if (!waiting) return; WaitingForClick = false; Clicked?.Invoke(); }
        public string HoverName => waiting ? Profile.displayName + " - поговорить" : null;
        public Transform HighlightRoot => transform;

        public IEnumerator WalkTo(Vector3 target, float speed = 1.4f)
        {
            IsWalking = true;
            Vector3 start = transform.position;
            float dist = Vector3.Distance(start, target);
            Vector3 dir = target - start; dir.y = 0f;
            // сначала плавно разворачивается в сторону ходьбы
            if (dir.sqrMagnitude > 1e-4f) yield return TurnTo(Quaternion.LookRotation(dir), 0.3f);
            float t = 0f;
            Quaternion bodyRest = body != null ? body.localRotation : Quaternion.identity;
            while (t < 1f)
            {
                t += Time.deltaTime * speed / Mathf.Max(0.01f, dist);
                float k = Mathf.SmoothStep(0f, 1f, t);
                Vector3 p = Vector3.Lerp(start, target, k);
                float phase = t * dist * 6f;
                int step = Mathf.FloorToInt(phase / Mathf.PI);
                if (step != lastStep) { lastStep = step; Stepped?.Invoke(this); }
                p.y += Mathf.Abs(Mathf.Sin(phase)) * 0.045f;                 // шаги
                transform.position = p;
                if (body != null) body.localRotation = bodyRest * Quaternion.Euler(0f, 0f, Mathf.Sin(phase) * 5f); // переваливается
                yield return null;
            }
            transform.position = target;
            if (body != null) body.localRotation = bodyRest;
            IsWalking = false;
        }

        /// <summary>плавный поворот на месте.</summary>
        public IEnumerator TurnTo(Quaternion rot, float seconds = 0.35f)
        {
            Quaternion from = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
            {
                transform.rotation = Quaternion.Slerp(from, rot, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            transform.rotation = rot;
        }

        /// <summary>плавно повернуться лицом к точке.</summary>
        public IEnumerator TurnToFace(Vector3 point, float seconds = 0.35f)
        {
            Vector3 d = point - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) yield break;
            yield return TurnTo(Quaternion.LookRotation(d), seconds);
        }

        /// <summary>подскок (пришёл к окну, обрадовался).</summary>
        public IEnumerator Hop(float height = 0.08f, float seconds = 0.35f)
        {
            Vector3 p0 = transform.position;
            Vector3 s0 = transform.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float y = 4f * t * (1f - t) * height;
                transform.position = p0 + Vector3.up * y;
                float squash = 1f + 0.06f * Mathf.Sin(t * Mathf.PI * 2f);
                transform.localScale = new Vector3(s0.x / Mathf.Sqrt(squash), s0.y * squash, s0.z / Mathf.Sqrt(squash));
                yield return null;
            }
            transform.position = p0;
            transform.localScale = s0;
        }

        /// <summary>приложить голову к точке (оплата через NFC): голова-телефон тянется к терминалу и возвращается.</summary>
        public IEnumerator TouchHeadTo(Vector3 worldPoint, System.Action onTouch = null, float hold = 0.7f)
        {
            if (head == null) yield break;
            leaning = true;
            Vector3 startL = head.localPosition;
            Quaternion startR = head.localRotation;
            Vector3 targetL = transform.InverseTransformPoint(worldPoint);
            Quaternion targetR = Quaternion.Euler(70f, 0f, 0f); // экраном вниз, к терминалу
            // замах: голова чуть отклоняется назад
            Vector3 backL = startL + (startL - targetL).normalized * 0.06f;
            Quaternion backR = startR * Quaternion.Euler(-15f, 0f, 0f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                head.localPosition = Vector3.Lerp(startL, backL, k);
                head.localRotation = Quaternion.Slerp(startR, backR, k);
                yield return null;
            }
            // рывок к терминалу с пружинкой (EaseOutBack)
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
            {
                float c = 1.6f, x = t - 1f;
                float k = 1f + (c + 1f) * x * x * x + c * x * x;
                head.localPosition = Vector3.LerpUnclamped(backL, targetL, k);
                head.localRotation = Quaternion.SlerpUnclamped(backR, targetR, Mathf.Min(k, 1.05f));
                yield return null;
            }
            head.localPosition = targetL;
            head.localRotation = targetR;
            onTouch?.Invoke();
            // «пик» - лёгкая отдача
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.2f)
            {
                head.localPosition = targetL + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.015f);
                yield return null;
            }
            head.localPosition = targetL;
            yield return new WaitForSeconds(hold);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                head.localPosition = Vector3.Lerp(targetL, startL, k);
                head.localRotation = Quaternion.Slerp(targetR, startR, k);
                yield return null;
            }
            head.localPosition = startL;
            leaning = false;
        }

        public void Face(Vector3 point)
        {
            Vector3 d = point - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d);
        }
    }
}
