#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace PostOffice.Controls.EditorTools
{
    /// <summary>
    /// Меню Tools → Почта → Собрать тестовую сцену управления.
    /// Создаёт НОВУЮ сцену с комнатой из кубиков, 4 точками обзора, кнопками, посылками, весами и мусоркой.
    /// </summary>
    public static class PostOfficeDemoSceneBuilder
    {
        static Material s_baseMaterial;

        [MenuItem("Tools/Почта/Собрать тестовую сцену управления")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Color wall = new Color(0.78f, 0.74f, 0.66f);
            Color wood = new Color(0.55f, 0.38f, 0.24f);
            Color dark = new Color(0.2f, 0.2f, 0.22f);

            // ---------- комната ----------
            Transform env = new GameObject("Окружение").transform;
            Box("Пол", env, new Vector3(0f, -0.05f, 0f), new Vector3(6f, 0.1f, 6f), new Color(0.4f, 0.34f, 0.3f));
            Box("Стена спереди", env, new Vector3(0f, 1.5f, 2.2f), new Vector3(6f, 3f, 0.1f), wall);
            Box("Стена слева", env, new Vector3(-2.6f, 1.5f, 0f), new Vector3(0.1f, 3f, 6f), wall);
            Box("Стена справа", env, new Vector3(2.6f, 1.5f, 0f), new Vector3(0.1f, 3f, 6f), wall);
            Box("Стена сзади", env, new Vector3(0f, 1.5f, -2.2f), new Vector3(6f, 3f, 0.1f), wall);
            Box("Окно выдачи", env, new Vector3(2.53f, 1.5f, 0f), new Vector3(0.05f, 1f, 1.4f), new Color(0.6f, 0.85f, 1f));

            Box("Стол", env, new Vector3(0f, 0.75f, 1.1f), new Vector3(2f, 0.08f, 0.8f), wood);
            Box("Прилавок у окна", env, new Vector3(2.2f, 0.95f, 0f), new Vector3(0.7f, 0.08f, 1.6f), wood);
            Box("Полка склада (низ)", env, new Vector3(-2.25f, 0.8f, 0f), new Vector3(0.6f, 0.05f, 2.4f), wood);
            Box("Полка склада (верх)", env, new Vector3(-2.25f, 1.5f, 0f), new Vector3(0.6f, 0.05f, 2.4f), wood);

            // ---------- весы на столе ----------
            Transform scaleRoot = new GameObject("Весы").transform;
            scaleRoot.position = new Vector3(0.7f, 0f, 1.1f);
            Box("Корпус", scaleRoot, new Vector3(0f, 0.82f, 0f), new Vector3(0.45f, 0.06f, 0.45f), dark);
            var scaleZoneGo = new GameObject("Зона весов");
            scaleZoneGo.transform.SetParent(scaleRoot, false);
            scaleZoneGo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            var scaleTrigger = scaleZoneGo.AddComponent<BoxCollider>();
            scaleTrigger.isTrigger = true;
            scaleTrigger.size = new Vector3(0.45f, 0.3f, 0.45f);
            var scaleZone = scaleZoneGo.AddComponent<DropZone>();
            var scale = scaleRoot.gameObject.AddComponent<WeighingScale>();
            scale.zone = scaleZone;

            // ---------- мусорка ----------
            Transform bin = new GameObject("Мусорка").transform;
            bin.position = new Vector3(0.7f, 0f, 0.35f);
            Color binColor = new Color(0.3f, 0.45f, 0.3f);
            Box("Дно", bin, new Vector3(0f, 0.02f, 0f), new Vector3(0.6f, 0.04f, 0.6f), binColor);
            Box("Стенка 1", bin, new Vector3(0.28f, 0.25f, 0f), new Vector3(0.04f, 0.5f, 0.6f), binColor);
            Box("Стенка 2", bin, new Vector3(-0.28f, 0.25f, 0f), new Vector3(0.04f, 0.5f, 0.6f), binColor);
            Box("Стенка 3", bin, new Vector3(0f, 0.25f, 0.28f), new Vector3(0.6f, 0.5f, 0.04f), binColor);
            Box("Стенка 4", bin, new Vector3(0f, 0.25f, -0.28f), new Vector3(0.6f, 0.5f, 0.04f), binColor);
            var binZoneGo = new GameObject("Зона мусорки");
            binZoneGo.transform.SetParent(bin, false);
            binZoneGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var binTrigger = binZoneGo.AddComponent<BoxCollider>();
            binTrigger.isTrigger = true;
            binTrigger.size = new Vector3(0.5f, 0.45f, 0.5f);
            binZoneGo.AddComponent<DropZone>();

            // ---------- предметы ----------
            Transform items = new GameObject("Предметы").transform;
            Parcel("Посылка 1 кг", items, new Vector3(-0.7f, 0.9f, 1.1f), new Vector3(0.3f, 0.2f, 0.25f), 1f, new Color(0.8f, 0.6f, 0.35f));
            Parcel("Посылка 2.5 кг", items, new Vector3(-0.25f, 0.93f, 1.1f), new Vector3(0.35f, 0.25f, 0.3f), 2.5f, new Color(0.75f, 0.55f, 0.3f));
            Parcel("Посылка 4 кг", items, new Vector3(0.2f, 0.95f, 1.1f), new Vector3(0.4f, 0.3f, 0.35f), 4f, new Color(0.7f, 0.5f, 0.28f));
            Parcel("Посылка со склада 1", items, new Vector3(-2.25f, 0.95f, -0.5f), new Vector3(0.35f, 0.25f, 0.3f), 1.5f, new Color(0.65f, 0.6f, 0.45f));
            Parcel("Посылка со склада 2", items, new Vector3(-2.25f, 0.98f, 0.5f), new Vector3(0.3f, 0.3f, 0.3f), 3f, new Color(0.6f, 0.55f, 0.5f));
            Parcel("Кружка", items, new Vector3(-2.25f, 1.65f, 0f), new Vector3(0.1f, 0.06f, 0.1f), 0.3f, new Color(0.85f, 0.2f, 0.2f), PrimitiveType.Cylinder);

            // ---------- точки обзора ----------
            Transform views = new GameObject("Точки обзора").transform;
            var vTable = Viewpoint("Стол", views, new Vector3(0f, 1.6f, 0.05f), new Vector3(0f, 0.8f, 1.1f));
            var vStore = Viewpoint("Склад", views, new Vector3(-0.6f, 1.6f, 0f), new Vector3(-2.25f, 1.15f, 0f));
            var vWindow = Viewpoint("Окно", views, new Vector3(0.8f, 1.6f, 0f), new Vector3(2.3f, 1.3f, 0f));
            var vBin = Viewpoint("Мусорка", views, new Vector3(0.3f, 1.5f, -0.2f), new Vector3(0.7f, 0.2f, 0.4f));

            vTable.left = vStore; vStore.right = vTable;
            vTable.right = vWindow; vWindow.left = vTable;
            vTable.down = vBin; vBin.up = vTable;

            // ---------- UI ----------
            var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif

            Transform ui = canvasGo.transform;
            Button bLeft = MakeButton(ui, "Кнопка влево", "<", new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(90f, 160f));
            Button bRight = MakeButton(ui, "Кнопка вправо", ">", new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(90f, 160f));
            Button bUp = MakeButton(ui, "Кнопка вверх", "^", new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(160f, 90f));
            Button bDown = MakeButton(ui, "Кнопка вниз", "v", new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(160f, 90f));

            Text weightText = MakeLabel(ui, "Вес на весах", "Весы: -", new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(600f, 60f), 36, TextAnchor.UpperLeft);
            MakeLabel(ui, "Подсказка",
                "ЛКМ - взять и тащить · зажать ПКМ - вращать · колёсико - ближе/дальше\n" +
                "Без предмета колёсико - приблизить камеру · держи предмет над стрелкой - перейти с ним",
                new Vector2(0f, 0f), new Vector2(30f, 140f), new Vector2(1200f, 80f), 24, TextAnchor.LowerLeft);

            scale.format = "Весы: {0:0.00} кг";
            MethodInfo setter = typeof(Text).GetProperty("text").GetSetMethod();
            var setText = (UnityAction<string>)Delegate.CreateDelegate(typeof(UnityAction<string>), weightText, setter);
            UnityEventTools.AddPersistentListener(scale.onWeightText, setText);

            // ---------- камера ----------
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.transform.SetPositionAndRotation(vTable.transform.position, vTable.transform.rotation);

            var drag = cam.gameObject.AddComponent<DragController>();
            drag.cam = cam;

            var nav = cam.gameObject.AddComponent<CameraNavigator>();
            nav.startViewpoint = vTable;
            nav.leftButton = bLeft;
            nav.rightButton = bRight;
            nav.upButton = bUp;
            nav.downButton = bDown;
            nav.dragController = drag;

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = cam.gameObject;
            Debug.Log("[Почта] Тестовая сцена собрана. Жми Play. Не забудь сохранить сцену (Ctrl+S).");
        }

        // ---------- помощники ----------

        static Material Mat(Color c)
        {
            if (s_baseMaterial == null)
            {
                // Берём материал по умолчанию у текущего рендер-пайплайна (Built-in или URP)
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                s_baseMaterial = tmp.GetComponent<Renderer>().sharedMaterial;
                UnityEngine.Object.DestroyImmediate(tmp);
            }
            var m = new Material(s_baseMaterial) { color = c };
            return m;
        }

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Color c,
            PrimitiveType type = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return go;
        }

        static GameObject Parcel(string name, Transform parent, Vector3 pos, Vector3 size, float mass, Color c,
            PrimitiveType type = PrimitiveType.Cube)
        {
            var go = Box(name, parent, pos, size, c, type);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            go.AddComponent<Draggable>();
            return go;
        }

        static CameraViewpoint Viewpoint(string name, Transform parent, Vector3 pos, Vector3 lookAt)
        {
            var go = new GameObject("Точка: " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            var v = go.AddComponent<CameraViewpoint>();
            v.displayName = name;
            return v;
        }

        static Button MakeButton(Transform parent, string name, string label, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var go = DefaultControls.CreateButton(new DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.7f);

            var text = go.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.text = label;
                text.fontSize = 48;
                text.fontStyle = FontStyle.Bold;
            }
            return go.GetComponent<Button>();
        }

        static Text MakeLabel(Transform parent, string name, string value, Vector2 anchor, Vector2 offset, Vector2 size,
            int fontSize, TextAnchor alignment)
        {
            var go = DefaultControls.CreateText(new DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;

            var text = go.GetComponent<Text>();
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
#endif
