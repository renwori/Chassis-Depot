using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// В FBX-модели офиса дверцы комода спрятаны внутри корпуса и не видны.
    /// Собираем две настоящие створки по краям корпуса: петля слева/справа,
    /// створка открывается перетаскиванием. Корпусной коллайдер при этом
    /// остаётся включённым, иначе нож/скотч проваливаются сквозь полку.
    /// </summary>
    public static class CabinetDoors
    {
        public static void Setup()
        {
            var body = GameObject.Find("Komod_Body");
            if (body == null) return;

            var bodyRenderer = body.GetComponent<Renderer>();
            if (bodyRenderer == null) bodyRenderer = body.GetComponentInChildren<Renderer>();
            if (bodyRenderer == null) return;

            Bounds bounds = bodyRenderer.bounds;
            if (bounds.size.y >= 0.05f) EnsureTopCollider(body, bounds);

            // Если в сцене уже стоят нормальные видимые створки (их можно
            // подвинуть/заменить вручную), ничего не подменяем и не прячем.
            if (HasVisibleOriginalDoors(body, bounds))
            {
                var generated = body.transform.Find("CabinetDoors");
                if (generated != null)
                {
                    if (Application.isPlaying) Object.Destroy(generated.gameObject);
                    else Object.DestroyImmediate(generated.gameObject);
                }
                return;
            }

            HideBrokenOriginals(body);

            // Если дверцы уже построены (повторный вход в Play Mode), не дублируем.
            var existing = body.transform.Find("CabinetDoors");
            if (existing != null) return;

            if (bounds.size.y < 0.05f) return;

            // В модели комод повёрнут на -90° по X, поэтому считаем всё в
            // мировых координатах и не полагаемся на локальные оси FBX.
            Vector3 normal = FrontNormal(bounds.center);
            Vector3 tangent = Vector3.Cross(Vector3.up, normal).normalized;
            if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.right;

            float frontWidth = Mathf.Abs(normal.x) > 0.5f ? bounds.size.z : bounds.size.x;
            float doorWidth = frontWidth * 0.475f;
            float doorHeight = bounds.size.y * 0.88f;
            float doorDepth = 0.02f;
            float y = bounds.center.y;

            var root = new GameObject("CabinetDoors").transform;
            root.SetParent(body.transform, false);
            root.position = Vector3.zero;
            root.rotation = Quaternion.identity;
            root.localScale = Vector3.one;

            EnsureTopCollider(body, bounds);

            Material wood = bodyRenderer.sharedMaterial;
            CreateDoor(root, "Дверца левая", -1, bounds, normal, tangent,
                doorWidth, doorHeight, doorDepth, y, wood);
            CreateDoor(root, "Дверца правая", 1, bounds, normal, tangent,
                doorWidth, doorHeight, doorDepth, y, wood);
        }

        static bool HasVisibleOriginalDoors(GameObject body, Bounds bodyBounds)
        {
            Vector3 normal = FrontNormal(bodyBounds.center);
            float halfDepth = Mathf.Abs(normal.x) > 0.5f ? bodyBounds.extents.x : bodyBounds.extents.z;
            int found = 0;

            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || !t.name.Contains("Komod_Door")) continue;
                found++;

                var r = t.GetComponentInChildren<Renderer>(true);
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) return false;

                // Створка должна стоять у передней плоскости корпуса, а не быть
                // спрятанной внутри него (как в исходном FBX).
                float offset = Vector3.Dot(r.bounds.center - bodyBounds.center, normal);
                if (offset < halfDepth * 0.55f) return false;
            }

            return found >= 2;
        }

        static void EnsureTopCollider(GameObject body, Bounds bounds)
        {
            if (body.transform.Find("CabinetTopCollider") != null) return;
            var top = new GameObject("CabinetTopCollider");
            top.transform.SetParent(body.transform, false);
            top.transform.position = new Vector3(bounds.center.x, bounds.max.y - 0.02f, bounds.center.z);
            top.transform.rotation = Quaternion.identity;
            top.transform.localScale = Vector3.one;
            var box = top.AddComponent<BoxCollider>();
            box.size = new Vector3(bounds.size.x * 0.96f, 0.04f, bounds.size.z * 0.96f);
        }

        static void CreateDoor(Transform parent, string name, int side, Bounds bounds,
            Vector3 normal, Vector3 tangent, float width, float height, float depth,
            float y, Material material)
        {
            float frontHalf = Mathf.Abs(normal.x) > 0.5f ? bounds.size.x * 0.5f : bounds.size.z * 0.5f;

            Vector3 hingePos = bounds.center;
            hingePos += normal * (frontHalf + 0.006f);
            hingePos += tangent * (side * frontWidthOf(bounds, normal) * 0.5f);
            hingePos.y = y;

            var hinge = new GameObject(name + " (петля)");
            hinge.transform.SetParent(parent, false);
            hinge.transform.position = hingePos;
            hinge.transform.rotation = Quaternion.identity;

            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = name;
            panel.transform.SetParent(hinge.transform, false);
            panel.transform.localPosition = -tangent * (side * width * 0.5f);
            panel.transform.localRotation = Quaternion.identity;

            // Куб вытягиваем вдоль фасада; толщина — по нормали.
            if (Mathf.Abs(normal.x) > 0.5f)
                panel.transform.localScale = new Vector3(depth, height, width);
            else
                panel.transform.localScale = new Vector3(width, height, depth);

            var renderer = panel.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;

            var collider = panel.GetComponent<Collider>();
            if (collider == null) collider = panel.AddComponent<BoxCollider>();
            collider.enabled = true;

            // Ручка у внутреннего края створки — как на исходной модели.
            var knob = GameObject.CreatePrimitive(PrimitiveType.Cube);
            knob.name = "Ручка";
            knob.transform.SetParent(hinge.transform, false);
            knob.transform.localPosition = -tangent * (side * (width - 0.09f))
                + normal * (depth * 0.5f + 0.018f);
            knob.transform.localRotation = Quaternion.identity;
            knob.transform.localScale = Vector3.one * 0.035f;
            var knobCollider = knob.GetComponent<Collider>();
            if (knobCollider != null) Object.Destroy(knobCollider);
            var knobRenderer = knob.GetComponent<Renderer>();
            if (knobRenderer != null)
                knobRenderer.sharedMaterial = HandleMaterial();

            // Створки статичные: шкаф не должен открываться.
        }

        static float frontWidthOf(Bounds bounds, Vector3 normal)
        {
            return Mathf.Abs(normal.x) > 0.5f ? bounds.size.z : bounds.size.x;
        }

        static Material handleMaterial;

        static Material HandleMaterial()
        {
            if (handleMaterial != null) return handleMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            handleMaterial = new Material(shader);
            var color = new Color(0.08f, 0.07f, 0.06f);
            handleMaterial.SetColor("_BaseColor", color);
            handleMaterial.SetColor("_Color", color);
            return handleMaterial;
        }

        static Vector3 FrontNormal(Vector3 center)
        {
            // Смотрим со стороны рабочего места: именно оттуда игрок видит комод.
            Transform view = null;
            var desk = GameObject.Find("Точка: Рабочий стол");
            if (desk != null) view = desk.transform;
            if (view == null)
            {
                var window = GameObject.Find("Точка: Окно выдачи");
                if (window != null) view = window.transform;
            }
            if (view == null)
            {
                var cam = Camera.main;
                if (cam == null) cam = Object.FindAnyObjectByType<Camera>();
                if (cam != null) view = cam.transform;
            }
            if (view == null) return Vector3.forward;

            Vector3 p = view.position - center;
            p.y = 0f;
            if (Mathf.Abs(p.x) > Mathf.Abs(p.z))
                return new Vector3(Mathf.Sign(p.x == 0f ? 1f : p.x), 0f, 0f);
            return new Vector3(0f, 0f, Mathf.Sign(p.z == 0f ? 1f : p.z));
        }

        static void HideBrokenOriginals(GameObject body)
        {
            // Дверцы из FBX находятся внутри корпуса (их не видно), но их
            // коллайдеры могут перехватывать луч. Оставляем объекты в сцене,
            // просто выключаем отображение/столкновения.
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                string n = t.name;
                if (!n.Contains("Komod_Door")) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (r != null) r.enabled = false;
                foreach (var c in t.GetComponentsInChildren<Collider>(true))
                    if (c != null) c.enabled = false;
            }
        }
    }
}
