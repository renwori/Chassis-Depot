#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PostOffice.Game;
using TMPro;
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
    /// Tools → Почта → Собрать сцену из моделей.
    /// собирает сцену PostOffice из моделей Assets/Pochta_Rossii/Assets/Models (FBX) по расстановке _Location.blend:
    /// делает префабы деталей, коробок, ножа, скотча, наклейки и расставляет комнату со всеми механиками.
    /// можно запускать повторно - префабы и сцена пересоздаются.
    /// </summary>
    public static class PostOfficeModelSceneBuilder
    {
        const string ModelsDir = "Assets/Pochta_Rossii/Assets/Models/";
        const string LocationPath = "Assets/Pochta_Rossii/_Location.blend";
        const string PrefabDir = "Assets/Prefabs/Pochta";
        const string ScenePath = "Assets/Scenes/PostOffice.unity";

        // ---------- детали ----------

        struct PartDef
        {
            public string model, name; public ContentsCategory cat; public Country country; public float mass;
            public PartDef(string model, string name, ContentsCategory cat, Country country, float mass)
            { this.model = model; this.name = name; this.cat = cat; this.country = country; this.mass = mass; }
        }

        static readonly PartDef[] Parts =
        {
            new PartDef("SM_Part_BackCover", "Задняя крышка", ContentsCategory.Body, Country.Solveira, 0.16f),
            new PartDef("SM_Part_Glass", "Защитное стекло", ContentsCategory.Body, Country.Nordvik, 0.12f),
            new PartDef("SM_Part_Battery", "Аккумулятор", ContentsCategory.Power, Country.Tamiran, 0.24f),
            new PartDef("SM_Part_Charger", "Зарядное устройство", ContentsCategory.Power, Country.Nordvik, 0.31f),
            new PartDef("SM_Part_ChargePort", "Разъём зарядки", ContentsCategory.Power, Country.Solveira, 0.04f),
            new PartDef("SM_Part_CPU", "Процессор", ContentsCategory.Boards, Country.Nordvik, 0.06f),
            new PartDef("SM_Part_Motherboard", "Материнская плата", ContentsCategory.Boards, Country.Solveira, 0.21f),
            new PartDef("SM_Part_Flex", "Шлейф", ContentsCategory.Boards, Country.Tamiran, 0.03f),
            new PartDef("SM_Part_MicroSD", "Карта памяти", ContentsCategory.Boards, Country.Tamiran, 0.015f),
            new PartDef("SM_Part_SIMTray", "Лоток SIM", ContentsCategory.Boards, Country.Solveira, 0.025f),
            new PartDef("SM_Part_Camera", "Модуль камеры", ContentsCategory.Modules, Country.Tamiran, 0.09f),
            new PartDef("SM_Part_Speaker", "Динамик", ContentsCategory.Modules, Country.Solveira, 0.07f),
            new PartDef("SM_Part_Vibro", "Вибромотор", ContentsCategory.Modules, Country.Nordvik, 0.045f),
            new PartDef("SM_Part_Fingerprint", "Сканер отпечатка", ContentsCategory.Modules, Country.Tamiran, 0.035f),
        };

        static Material tapeMat, screenMat, plainMat;

        [MenuItem("Tools/Почта/Собрать сцену из моделей")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PrepareImporters();
            Directory.CreateDirectory(PrefabDir + "/Parts");
            Physics.defaultContactOffset = 0.002f;
            Time.fixedDeltaTime = 1f / 60f;

            MakeMaterials();
            var parts = MakePartPrefabs();
            packs = MakePackPrefabs();
            var sticker = MakeStickerPrefab();
            var boxes = new[]
            {
                MakeBoxPrefab("SM_Box_S", "Посылка S", 0.15f, parts),
                MakeBoxPrefab("SM_Box_M", "Посылка M", 0.3f, parts),
                MakeBoxPrefab("SM_Box_L", "Посылка L", 0.45f, parts),
            };
            var knife = MakeKnifePrefab();
            var tape = MakeTapePrefab();
            var letter = MakeLetterPrefab();
            SetupCustomerLines();

            BuildScene(parts, boxes, sticker, knife, tape, letter);
            AssetDatabase.SaveAssets();
            Debug.Log("[Почта] Сцена PostOffice собрана из моделей.");
        }

        // ---------- импорт ----------

        static void PrepareImporters()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsDir.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null || imp.isReadable) continue;
                imp.isReadable = true; // для MeshCollider
                imp.SaveAndReimport();
            }
        }

        static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + name + ".fbx");

        static GameObject InstantiateModel(string name)
        {
            var src = Model(name);
            if (src == null) throw new Exception("нет модели " + name);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            return go;
        }

        static void MakeMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            tapeMat = SaveMat("Mat_Tape", lit, new Color(0.85f, 0.72f, 0.45f), false, 0.45f);
            screenMat = SaveMat("Mat_Screen", lit, new Color(0.1f, 0.25f, 0.45f), true, 0.6f);
            plainMat = SaveMat("Mat_Plain", lit, Color.white, false, 0.3f);
        }

        static Material SaveMat(string name, Shader sh, Color c, bool emissive, float smooth)
        {
            string path = PrefabDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 0.8f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material ColorMat(string name, Color c)
        {
            return SaveMat("Mat_" + name, Shader.Find("Universal Render Pipeline/Lit"), c, false, 0.35f);
        }

        // ---------- вспомогательное ----------

        /// <summary>границы всех мешей объекта в его локальных координатах.</summary>
        static Bounds LocalBounds(GameObject root, Func<MeshFilter, bool> filter = null)
        {
            bool has = false;
            Bounds b = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || (filter != null && !filter(mf))) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = root.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        static BoxCollider FitBox(GameObject go, float minThickness)
        {
            var b = LocalBounds(go);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = new Vector3(Mathf.Max(minThickness, b.size.x), Mathf.Max(minThickness, b.size.y), Mathf.Max(minThickness, b.size.z));
            return bc;
        }

        static void MeshColliders(GameObject root, Func<Transform, bool> skip = null)
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || (skip != null && skip(mf.transform))) continue;
                if (mf.GetComponent<Collider>() != null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }

        static TextMeshPro MakeTmp(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector2 size, Color color, string text)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = size;
            t.text = text;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMax = size.y * 7f;
            t.fontSizeMin = size.y * 0.8f;
            t.fontSize = t.fontSizeMax;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        static Draggable AddDraggable(GameObject go) { var d = go.GetComponent<Draggable>(); return d != null ? d : go.AddComponent<Draggable>(); }

        static Rigidbody AddBody(GameObject go, float mass, bool continuous = true)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = continuous ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            return rb;
        }

        static GameObject SavePrefab(GameObject go, string path)
        {
            var p = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return p;
        }

        // ---------- префабы ----------

        static List<GameObject> MakePartPrefabs()
        {
            var list = new List<GameObject>();
            foreach (var d in Parts)
            {
                var go = InstantiateModel(d.model);
                go.name = d.model;
                FitBox(go, 0.004f);
                AddBody(go, d.mass);
                AddDraggable(go);
                var info = go.AddComponent<ItemInfo>();
                info.displayName = d.name;
                info.category = d.cat;
                info.country = d.country;
                info.baseGrams = Mathf.RoundToInt(d.mass * 1000f);

                // этикетка «Сделано: ...» поверх плоскости Label
                var label = go.transform.Find("Label");
                if (label != null)
                {
                    var lmf = label.GetComponent<MeshFilter>();
                    Bounds lb = LocalBounds(go, mf => mf == lmf);
                    Bounds all = LocalBounds(go, mf => mf != lmf);
                    int thin = 0;
                    for (int i = 1; i < 3; i++) if (lb.size[i] < lb.size[thin]) thin = i;
                    Vector3 n = Vector3.zero;
                    n[thin] = lb.center[thin] >= all.center[thin] ? 1f : -1f;
                    Vector3 up = thin == 1 ? Vector3.forward : Vector3.up;
                    int a = thin == 0 ? 2 : 0, b2 = thin == 1 ? 2 : 1;
                    var size = new Vector2(Mathf.Max(lb.size[a], lb.size[b2]) * 0.92f, Mathf.Min(lb.size[a], lb.size[b2]) * 0.85f);
                    if (lb.size[b2] > lb.size[a] && thin != 1) up = Vector3.forward;
                    var t = MakeTmp(go.transform, "Этикетка", lb.center + n * 0.0006f, Quaternion.LookRotation(-n, up), size,
                        new Color(0.12f, 0.12f, 0.15f), "Made in\n" + GameText.CountryLatin(d.country));
                    t.fontStyle = FontStyles.Bold;
                    info.madeInLabel = t;
                    t.fontSizeMin = size.y * 0.5f;
                }
                list.Add(SavePrefab(go, $"{PrefabDir}/Parts/{d.model}.prefab"));
            }
            return list;
        }

        static List<GameObject> packs;

        /// <summary>поворот объёмного текста, чтобы он читался из комнаты (смотрящему в -Z).</summary>
        static readonly Quaternion TextFacing = Quaternion.identity;

        /// <summary>объёмная надпись из Blender (SM_Text_*) в точке мира.</summary>
        static GameObject Text3D(string model, Transform parent, Vector3 worldPos, float scale, Color color)
        {
            var go = InstantiateModel(model);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(worldPos, TextFacing);
            go.transform.localScale = Vector3.one * scale;
            var mat = ColorMat("Текст_" + model, color);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>упакованные товары для витрины (SM_Pack_*): то же название и категория, что у детали, вес - с упаковкой.</summary>
        static List<GameObject> MakePackPrefabs()
        {
            var list = new List<GameObject>();
            foreach (var d in Parts)
            {
                string model = d.model.Replace("SM_Part_", "SM_Pack_");
                if (Model(model) == null) continue;
                var go = InstantiateModel(model);
                go.name = model;
                FitBox(go, 0.006f);
                AddBody(go, d.mass + 0.015f);
                AddDraggable(go);
                var info = go.AddComponent<ItemInfo>();
                info.displayName = d.name;
                info.category = d.cat;
                info.country = d.country;
                info.baseGrams = Mathf.RoundToInt(d.mass * 1000f) + 15;
                // этикетка «Made in …» сверху упаковки
                Bounds b = LocalBounds(go);
                var size = new Vector2(Mathf.Max(b.size.x, b.size.z) * 0.6f, Mathf.Min(b.size.x, b.size.z) * 0.45f);
                Vector3 up = b.size.x >= b.size.z ? Vector3.forward : Vector3.left;
                var t = MakeTmp(go.transform, "Этикетка", new Vector3(b.center.x, b.max.y + 0.0006f, b.center.z),
                    Quaternion.LookRotation(Vector3.down, up), size, new Color(0.1f, 0.1f, 0.13f), "Made in\n" + GameText.CountryLatin(d.country));
                t.fontStyle = FontStyles.Bold;
                t.fontSizeMin = size.y * 0.4f;
                info.madeInLabel = t;
                list.Add(SavePrefab(go, $"{PrefabDir}/Parts/{model}.prefab"));
            }
            return list;
        }

        static GameObject MakeStickerPrefab()
        {
            var go = InstantiateModel("SM_Sticker");
            go.name = "Наклейка";
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.08f, 0.004f, 0.05f);
            AddBody(go, 0.02f);
            AddDraggable(go);
            var s = go.AddComponent<Sticker>();
            s.label = MakeTmp(go.transform, "Надпись", new Vector3(0f, 0.0008f, 0f), Quaternion.LookRotation(Vector3.down, Vector3.back),
                new Vector2(0.072f, 0.042f), Color.black, "НАКЛЕЙКА");
            s.label.fontStyle = FontStyles.Bold;
            return SavePrefab(go, PrefabDir + "/Наклейка.prefab");
        }

        static GameObject MakeBoxPrefab(string model, string name, float mass, List<GameObject> parts)
        {
            var go = InstantiateModel(model);
            go.name = name;
            var rootMf = go.GetComponent<MeshFilter>();
            Bounds b = rootMf.sharedMesh.bounds; // стенки
            float t = 0.006f;
            Vector3 s = b.size;
            float bottom = b.min.y, top = b.max.y;

            void Wall(string n, Vector3 c, Vector3 size)
            {
                var w = new GameObject(n);
                w.transform.SetParent(go.transform, false);
                var bc = w.AddComponent<BoxCollider>();
                bc.center = c; bc.size = size;
            }
            Wall("Дно", new Vector3(b.center.x, bottom + t * 0.5f, b.center.z), new Vector3(s.x, t, s.z));
            Wall("Стенка +X", new Vector3(b.max.x - t * 0.5f, b.center.y, b.center.z), new Vector3(t, s.y, s.z));
            Wall("Стенка -X", new Vector3(b.min.x + t * 0.5f, b.center.y, b.center.z), new Vector3(t, s.y, s.z));
            Wall("Стенка +Z", new Vector3(b.center.x, b.center.y, b.max.z - t * 0.5f), new Vector3(s.x - 2f * t, s.y, t));
            Wall("Стенка -Z", new Vector3(b.center.x, b.center.y, b.min.z + t * 0.5f), new Vector3(s.x - 2f * t, s.y, t));

            Transform lidA = go.transform.Find("_LidL"), lidB = go.transform.Find("_LidR");
            float lidTop = top;
            foreach (var lid in new[] { lidA, lidB })
            {
                if (lid == null) continue;
                var lb = lid.GetComponent<MeshFilter>().sharedMesh.bounds;
                var bc = lid.gameObject.AddComponent<BoxCollider>();
                bc.center = lb.center;
                bc.size = new Vector3(lb.size.x, Mathf.Max(0.006f, lb.size.y), lb.size.z);
                lidTop = Mathf.Max(lidTop, lid.localPosition.y + lb.max.y);
            }
            // плоскость «место под наклейку» из модели висит на крышке и при открытии летает - убираем
            foreach (var lt in go.GetComponentsInChildren<Transform>(true))
                if (lt != null && lt.name.StartsWith("Label")) UnityEngine.Object.DestroyImmediate(lt.gameObject);

            // скотч по шву между крышками (вдоль X)
            var tape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(tape.GetComponent<Collider>());
            tape.name = "Скотч";
            tape.transform.SetParent(go.transform, false);
            tape.transform.localPosition = new Vector3(b.center.x, lidTop + 0.0009f, b.center.z);
            tape.transform.localScale = new Vector3(s.x * 0.98f, 0.0016f, Mathf.Min(0.048f, s.z * 0.3f));
            tape.GetComponent<MeshRenderer>().sharedMaterial = tapeMat;

            AddBody(go, mass);
            AddDraggable(go);
            var box = go.AddComponent<TapedBox>();
            box.tape = tape.transform;
            box.flapA = lidA;
            box.flapB = lidB;
            box.possibleItems = parts.ToArray();
            box.spawnContentsOnStart = false;
            box.itemsFolder = PrefabDir + "/Parts";
            box.interiorCenter = new Vector3(b.center.x, (bottom + t + top) * 0.5f, b.center.z);
            box.interiorSize = new Vector3(s.x - 2f * t, top - bottom - t, s.z - 2f * t);
            box.touchWidth = 0.04f;
            box.touchHeight = 0.07f;
            box.cutGap = 0.002f;
            box.cameraDistance = 2.2f;
            var parcel = go.AddComponent<Parcel>();
            parcel.stickerVisual = Model("SM_Sticker");
            parcel.stickerSize = new Vector2(0.09f, 0.06f);
            return SavePrefab(go, $"{PrefabDir}/{name}.prefab");
        }

        static GameObject MakeKnifePrefab()
        {
            var go = InstantiateModel("SM_Knife");
            go.name = "Канцелярский нож";
            FitBox(go, 0.012f);
            AddBody(go, 0.1f);
            AddDraggable(go);
            var k = go.AddComponent<StationeryKnife>();
            Bounds blade = LocalBounds(go, mf => mf.name == "_Blade");
            k.tipLocal = new Vector3(blade.min.x + 0.001f, blade.center.y, blade.center.z);
            k.tipToHandleLocal = Vector3.right;
            k.bladeNormalLocal = Vector3.forward;
            k.cutTilt = 45f;
            return SavePrefab(go, PrefabDir + "/Канцелярский нож.prefab");
        }

        static GameObject MakeTapePrefab()
        {
            var model = InstantiateModel("SM_Tape");
            var roll = model.transform.Find("_Roll");
            var rollB = LocalBounds(model, mf => mf.transform == roll);
            var go = new GameObject("Скотч");
            model.transform.SetParent(go.transform, false);
            model.transform.localPosition = -rollB.center;
            FitBox(go, 0.01f);
            AddBody(go, 0.3f);
            AddDraggable(go);
            var tr = go.AddComponent<TapeRoll>();
            tr.axisLocal = Vector3.forward;
            tr.uprightLocal = Vector3.up;
            tr.radius = Mathf.Max(rollB.extents.x, rollB.extents.y);
            tr.spinPart = roll;
            return SavePrefab(go, PrefabDir + "/Скотч.prefab");
        }

        static GameObject MakeLetterPrefab()
        {
            string src = "Assets/Prefabs/Letter.prefab", dst = PrefabDir + "/Письмо A5.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null) return null;
            AssetDatabase.DeleteAsset(dst);
            AssetDatabase.CopyAsset(src, dst);
            var root = PrefabUtility.LoadPrefabContents(dst);
            root.transform.localScale = Vector3.one;
            var rb = root.GetComponent<Rigidbody>();
            if (rb != null) { rb.mass = 0.05f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; }
            foreach (var bc in root.GetComponentsInChildren<BoxCollider>())
                if (bc.transform.lossyScale.z * bc.size.z < 0.004f) bc.size = new Vector3(bc.size.x, bc.size.y, 0.004f / Mathf.Max(1e-4f, bc.transform.lossyScale.z));
            PrefabUtility.SaveAsPrefabAsset(root, dst);
            PrefabUtility.UnloadPrefabContents(root);
            return AssetDatabase.LoadAssetAtPath<GameObject>(dst);
        }

        static void SetupCustomerLines()
        {
            void Set(string asset, string[] code, string[] partial, string[] pay)
            {
                var p = AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Prefabs/Customers/" + asset + ".asset");
                if (p == null) return;
                p.codeLines = code;
                if (partial != null) p.codeLinesPartial = partial;
                p.payLines = pay;
                EditorUtility.SetDirty(p);
            }
            Set("YaFon",
                new[] { "Код: {code}. Давай быстрее.", "Записывай: {code}." },
                new[] { "Код? Не помню. Сами смотрите.", "Код не назову. Смотрите в компьютере." },
                new[] { "Картой. И побыстрее.", "Ну, считай уже." });
            Set("Samsun",
                new[] { "Код заказа - {code}.", "{code}. В отличие от некоторых, я свой код помню." }, null,
                new[] { "Картой.", "Оплачу картой, считайте." });
            Set("Pixel", new[] { "{code}." }, null, new[] { "Карта." });
            Set("Xiaomi",
                new[] { "Ни хао! Мой код - {code}, я его даже записала! Хао-хао!", "Ой, здравствуйте! Код {code}... или нет? Да-да, {code}, точно!" }, null,
                new[] { "Картой можно? Се-се, спасибо!", "Картой, пожалуйста." });
        }

        // ---------- сцена ----------

        struct Placed { public string name; public Vector3 pos; public float yaw; }

        static List<Placed> ReadLocation()
        {
            var list = new List<Placed>();
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(LocationPath);
            if (src == null) throw new Exception("нет " + LocationPath);
            var inst = (GameObject)UnityEngine.Object.Instantiate(src);
            foreach (Transform t in inst.transform)
                list.Add(new Placed { name = t.name, pos = t.position, yaw = t.rotation.eulerAngles.y });
            UnityEngine.Object.DestroyImmediate(inst);
            return list;
        }

        static Placed Find(List<Placed> loc, string name)
        {
            foreach (var p in loc) if (p.name == name) return p;
            throw new Exception("в _Location нет " + name);
        }

        static GameObject PlaceModel(List<Placed> loc, string name, Transform parent, bool colliders = true)
        {
            var p = Find(loc, name);
            var go = InstantiateModel(name.Split('.')[0]);
            go.name = name.Split('.')[0];
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(p.pos, Quaternion.Euler(0f, p.yaw, 0f));
            if (colliders) MeshColliders(go);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Color c, bool keepCollider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = ColorMat(name.Replace(' ', '_').Replace(":", ""), c);
            if (!keepCollider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static PressButton MakeClickable(GameObject go, Transform cap = null, float depth = 0.004f)
        {
            if (go.GetComponent<Collider>() == null) FitBox(go, 0.006f);
            AddDraggable(go);
            var pb = go.GetComponent<PressButton>();
            if (pb == null) pb = go.AddComponent<PressButton>();
            pb.cap = cap;
            pb.pressDepth = depth;
            return pb;
        }

        static void BindText(UnityEvent<string> ev, TMP_Text text)
        {
            MethodInfo setter = typeof(TMP_Text).GetProperty("text").GetSetMethod();
            var del = (UnityAction<string>)Delegate.CreateDelegate(typeof(UnityAction<string>), text, setter);
            UnityEventTools.AddPersistentListener(ev, del);
        }

        static CameraViewpoint Viewpoint(string name, Transform parent, Vector3 pos, Vector3 lookAt, float fov = 60f)
        {
            var go = new GameObject("Точка: " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            var v = go.AddComponent<CameraViewpoint>();
            v.displayName = name;
            v.fieldOfView = fov;
            v.swayMultiplier = 0.6f;
            return v;
        }

        static Transform Point(string name, Transform parent, Vector3 pos, Quaternion rot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(pos, rot);
            return t;
        }

        static void SetPurchaseLines()
        {
            void Set(string asset, string[] lines)
            {
                var p = AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Prefabs/Customers/" + asset + ".asset");
                if (p == null) return;
                p.purchaseLines = lines;
                if (asset == "YaFon")
                    p.codeLinesPartial = new[] { "Код? Не помню. Сами смотрите.", "Код не назову. Смотрите в компьютере." };
                EditorUtility.SetDirty(p);
            }
            Set("YaFon", new[] { "Мне нужно вот это: {product}. Из {countryFrom}. И не тормози.", "Товар: {product}, сделано в стране {country}. Давай уже." });
            Set("Samsun", new[] { "Хочу купить: {product}. Производство - {country}.", "Мне нужно: {product}, из {countryFrom}. Спасибо." });
            Set("Pixel", new[] { "{Product}. {country}." });
            Set("Xiaomi", new[] { "Ни хао! Мне бы купить: {product}, из {countryFrom}, се-се!", "Мне: {product}, {country}." });
        }

        static void BuildScene(List<GameObject> parts, GameObject[] boxes, GameObject stickerPrefab, GameObject knifePrefab,
                               GameObject tapePrefab, GameObject letterPrefab)
        {
            SetPurchaseLines();
            var loc = ReadLocation();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ghostMat = MakeGhostMaterial();

            // ---------- свет ----------
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.46f, 0.42f);
            var lightRoot = new GameObject("Свет").transform;
            var sun = new GameObject("Солнце (улица)").AddComponent<Light>();
            sun.transform.SetParent(lightRoot, false);
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, 200f, 0f);
            Vector3[] lamps = { new Vector3(0.6f, 2.6f, 1.4f), new Vector3(-1.6f, 2.6f, 0.4f), new Vector3(0.3f, 2.6f, -1.4f), new Vector3(1.7f, 2.6f, 0f) };
            for (int i = 0; i < lamps.Length; i++)
            {
                var l = new GameObject("Лампа " + (i + 1)).AddComponent<Light>();
                l.transform.SetParent(lightRoot, false);
                l.transform.position = lamps[i];
                l.type = LightType.Point;
                l.range = 5f;
                l.intensity = 1.6f;
                l.color = new Color(1f, 0.92f, 0.8f);
                l.shadows = i == 0 ? LightShadows.Soft : LightShadows.None;
            }

            // ---------- комната и мебель ----------
            var env = new GameObject("Комната").transform;
            PlaceModel(loc, "SM_Room", env);
            PlaceModel(loc, "SM_Counter", env);
            PlaceModel(loc, "SM_MainDesk", env);
            var workDesk = PlaceModel(loc, "SM_WorkDesk", env);
            // торговый центр за окном (вместо улицы) и звонок на полочке под окном
            var mall = PlaceModel(loc, "SM_MallCorridor", env);
            mall.name = "ТЦ";
            var mallLights = new GameObject("Свет ТЦ").transform;
            mallLights.SetParent(lightRoot, false);
            foreach (float mx in new[] { -6f, -2f, 2f, 6f })
            {
                var ml = new GameObject("Лампа ТЦ").AddComponent<Light>();
                ml.transform.SetParent(mallLights, false);
                ml.transform.position = new Vector3(mx, 3.9f, 5.2f);
                ml.type = LightType.Point;
                ml.range = 7f;
                ml.intensity = 1.8f;
                ml.color = new Color(1f, 0.97f, 0.9f);
            }
            var bell = PlaceModel(loc, "SM_ServiceBell", env, false);
            bell.name = "Звонок";
            var bellComp = bell.AddComponent<ServiceBell>();

            // стеллажи: номера, клик - подойти ближе, места для посылок
            var game = new GameObject("Игра").transform;
            var spawnRoot = new GameObject("Места на складе").transform;
            spawnRoot.SetParent(game, false);
            var spots = new List<Transform>();
            string[] racks = { "SM_ShelfRack", "SM_ShelfRack.001", "SM_ShelfRack.002", "SM_ShelfRack.003" };
            for (int r = 0; r < racks.Length; r++)
            {
                var rack = PlaceModel(loc, racks[r], env);
                int num = r + 1;
                rack.name = "Стеллаж " + num;
                float rx = rack.transform.position.x;
                var zoom = rack.AddComponent<ClickZoom>();
                zoom.displayName = rack.name;
                zoom.fieldOfView = 60f;
                zoom.cameraPose = Point("Камера у стеллажа", rack.transform, new Vector3(rx, 1.2f, -1.2f), Quaternion.LookRotation(new Vector3(rx, 0.88f, -2.26f) - new Vector3(rx, 1.2f, -1.2f)));
                Text3D("SM_Text_Rack" + num, rack.transform, new Vector3(rx, 1.93f, -1.985f), 1.6f, new Color(0.12f, 0.2f, 0.45f));
                int shelfNum = 0;
                foreach (float y in new[] { 0.62f, 1.12f })
                {
                    shelfNum++;
                    Text3D("SM_Text_Shelf" + shelfNum, rack.transform, new Vector3(rx, y - 0.022f, -1.962f), 2.2f, new Color(0.08f, 0.08f, 0.1f));
                    foreach (float dx in new[] { -0.24f, 0.24f })
                        spots.Add(Point($"Стеллаж {num}, полка {shelfNum}", spawnRoot, new Vector3(rx + dx, y, -2.26f), Quaternion.identity));
                }
            }

            // витрин нет; displays пустой, а не null - PickupGame перебирает его в Start
            var displays = new List<DisplayStock>();

            // ---------- рабочий стол ----------
            var work = new GameObject("Рабочий стол").transform;
            var deskArea = new Bounds(new Vector3(-2.08f, 1.0f, 0f), new Vector3(0.78f, 0.6f, 1.56f));
            var deskZoom = workDesk.AddComponent<ClickZoom>();
            deskZoom.clickToEnter = false;
            deskZoom.displayName = "Рабочий стол";
            deskZoom.fieldOfView = 62f;
            deskZoom.cameraPose = Point("Камера над столом", workDesk.transform, new Vector3(-1.5f, 1.4f, 0f), Quaternion.LookRotation(new Vector3(-2.1f, 0.76f, 0f) - new Vector3(-1.5f, 1.4f, 0f)));

            var scaleGo = PlaceModel(loc, "SM_Scale", work);
            scaleGo.name = "Весы";
            var platform = scaleGo.transform.Find("_Platform");
            var zoneGo = new GameObject("Зона весов");
            zoneGo.transform.SetParent(scaleGo.transform, false);
            zoneGo.transform.localPosition = new Vector3(platform.localPosition.x, platform.localPosition.y + 0.11f, platform.localPosition.z);
            var zc = zoneGo.AddComponent<BoxCollider>();
            zc.isTrigger = true;
            zc.size = new Vector3(0.36f, 0.2f, 0.32f);
            var scale = scaleGo.AddComponent<WeighingScale>();
            scale.zone = zoneGo.AddComponent<DropZone>();
            scale.format = "{0:0} г";
            scale.displayMultiplier = 1000f;
            scale.step = 0.001f;
            var scaleScreen = scaleGo.transform.Find("Screen");
            scaleScreen.GetComponent<MeshRenderer>().sharedMaterial = screenMat;
            Vector3 sn = new Vector3(0f, 0.917f, 0.4f).normalized;
            var scaleText = MakeTmp(scaleScreen, "Показания", sn * 0.0015f, Quaternion.LookRotation(-sn, Vector3.Cross(sn, Vector3.right)),
                new Vector2(0.11f, 0.04f), new Color(0.6f, 1f, 0.7f), "0 г");
            BindText(scale.onWeightText, scaleText);

            var knife = (GameObject)PrefabUtility.InstantiatePrefab(knifePrefab, work);
            var kp = Find(loc, "SM_Knife");
            knife.transform.SetPositionAndRotation(kp.pos + Vector3.up * 0.005f, Quaternion.Euler(0f, kp.yaw, 0f));
            knife.AddComponent<AreaLimit>().area = deskArea;
            knife.AddComponent<HoverName>().text = "Канцелярский нож";

            var tapeGo = (GameObject)PrefabUtility.InstantiatePrefab(tapePrefab, work);
            var tp = Find(loc, "SM_Tape");
            var tapeModel = tapeGo.transform.GetChild(0);
            tapeGo.transform.SetPositionAndRotation(tp.pos, Quaternion.Euler(0f, tp.yaw, 0f));
            tapeGo.transform.position = tp.pos - tapeGo.transform.TransformVector(tapeModel.localPosition) + Vector3.up * 0.005f;
            tapeGo.AddComponent<AreaLimit>().area = deskArea;
            tapeGo.AddComponent<HoverName>().text = "Скотч";

            var chute = PlaceModel(loc, "SM_BoxChute", work, false);
            chute.name = "Труба";
            MeshColliders(chute, t => t.name.StartsWith("_Button"));
            var chuteBtn = chute.transform.Find("_Button");
            var chuteComp = chute.AddComponent<BoxChute>();
            chuteComp.button = MakeClickable(chuteBtn.gameObject, chuteBtn, 0.012f);
            chuteComp.button.pressDirection = Vector3.left; // кнопка смотрит в комнату (+X) - утапливается внутрь трубы
            chuteBtn.gameObject.AddComponent<HoverName>().text = "Новая коробка";
            chuteComp.boxPrefabs = new[] { boxes[1] };
            var bs = Find(loc, "Spot_BoxSpawn");
            chuteComp.spawnPoint = Point("Откуда падает коробка", chute.transform, bs.pos, Quaternion.Euler(0f, 90f, 0f));
            chuteComp.sound = chute.AddComponent<AudioSource>();
            MakeTmp(chute.transform, "Надпись у кнопки", chute.transform.InverseTransformPoint(chuteBtn.position + new Vector3(0.04f, 0.1f, 0f)), Quaternion.Euler(0f, -90f, 0f),
                new Vector2(0.2f, 0.04f), Color.white, "Новая коробка");

            // ---------- основной стол: компьютер и принтер ----------
            var desk = new GameObject("Основной стол").transform;
            var comp = PlaceModel(loc, "SM_Computer", desk, false);
            comp.name = "Компьютер";
            MeshColliders(comp, t => t.name == "Screen");
            var screen = comp.transform.Find("Screen");
            screen.GetComponent<MeshRenderer>().sharedMaterial = screenMat;
            var sbc = screen.gameObject.AddComponent<BoxCollider>();
            sbc.size = new Vector3(0.52f, 0.3f, 0.01f);
            Vector3 toViewer = screen.TransformDirection(Vector3.forward);
            var compZoom = screen.gameObject.AddComponent<ClickZoom>();
            compZoom.displayName = "Компьютер";
            compZoom.highlightRoot = comp.transform;
            compZoom.fieldOfView = 50f;
            compZoom.cameraPose = Point("Камера у экрана", comp.transform, screen.position + toViewer * 0.38f, Quaternion.LookRotation(-toViewer));

            var printerGo = PlaceModel(loc, "SM_Printer", desk);
            printerGo.name = "Принтер наклеек";
            var printer = printerGo.AddComponent<StickerPrinter>();
            printer.stickerPrefab = stickerPrefab.GetComponent<Sticker>();
            var slot = printerGo.transform.Find("_Slot");
            printer.outlet = Point("Щель", printerGo.transform, slot.position + Vector3.up * 0.002f, printerGo.transform.rotation);
            printer.sound = printerGo.AddComponent<AudioSource>();

            var os = screen.gameObject.AddComponent<ComputerScreen>();
            os.zoom = compZoom;
            os.printer = printer;
            os.startScreenOnLoad = true;

            // ---------- прилавок ----------
            var counter = new GameObject("Окно выдачи").transform;
            var drop = Find(loc, "Spot_CounterDrop");
            var dz = new GameObject("Зона выдачи");
            dz.transform.SetParent(counter, false);
            dz.transform.position = new Vector3(drop.pos.x, 1.0f + 0.16f, 2.12f);
            var dzc = dz.AddComponent<BoxCollider>();
            dzc.isTrigger = true;
            dzc.size = new Vector3(0.5f, 0.3f, 0.5f);
            var windowZone = dz.AddComponent<DropZone>();
            MakeTmp(counter, "Надпись: выдача", new Vector3(drop.pos.x, 1.002f, 1.9f), Quaternion.LookRotation(Vector3.down, Vector3.forward),
                new Vector2(0.4f, 0.05f), new Color(0.3f, 0.25f, 0.2f, 0.8f), "ВЫДАЧА");

            var keypad = PlaceModel(loc, "SM_KeypadTerminal", counter, false);
            keypad.name = "Терминал оплаты";
            MeshColliders(keypad, t => t.name.StartsWith("_Key"));
            var keys = new List<PressButton>();
            foreach (Transform k in keypad.transform)
                if (k.name.StartsWith("_Key")) keys.Add(MakeClickable(k.gameObject, k, 0.003f));
            var kScreen = keypad.transform.Find("Screen");
            kScreen.GetComponent<MeshRenderer>().sharedMaterial = screenMat;
            Vector3 kn = new Vector3(0f, Mathf.Cos(7f * Mathf.Deg2Rad), Mathf.Sin(7f * Mathf.Deg2Rad));
            var kText = MakeTmp(kScreen, "Сумма", kn * 0.0012f, Quaternion.LookRotation(-kn, new Vector3(0f, kn.z, -kn.y)),
                new Vector2(0.08f, 0.055f), new Color(0.7f, 1f, 0.75f), "");

            var nfc = PlaceModel(loc, "SM_NFCTerminal", counter, false);
            nfc.name = "NFC-терминал";
            MeshColliders(nfc);
            var nScreen = nfc.transform.Find("Screen");
            nScreen.GetComponent<MeshRenderer>().sharedMaterial = screenMat;
            Vector3 nn = new Vector3(0f, Mathf.Cos(8f * Mathf.Deg2Rad), Mathf.Sin(8f * Mathf.Deg2Rad));
            var nText = MakeTmp(nScreen, "Надпись", nn * 0.0012f, Quaternion.LookRotation(-nn, new Vector3(0f, -nn.z, nn.y)),
                new Vector2(0.1f, 0.2f), new Color(0.75f, 0.95f, 1f), "");

            var pay = keypad.AddComponent<PaymentTerminal>();
            pay.keys = keys.ToArray();
            pay.keypadScreen = kText;
            pay.nfcScreen = nText;
            pay.nfcPoint = Point("Куда прикладывать голову", nfc.transform, nfc.transform.position + Vector3.up * 0.2f, Quaternion.identity);
            pay.sound = keypad.AddComponent<AudioSource>();

            var shutterGo = Prim(PrimitiveType.Cube, "Ставня", counter, new Vector3(0.7f, 1.4f, 2.47f), new Vector3(1.24f, 0.74f, 0.02f), new Color(0.55f, 0.6f, 0.62f));
            AddDraggable(shutterGo);
            var shutter = shutterGo.AddComponent<WindowShutter>();
            shutter.openHeight = 0.76f;
            Prim(PrimitiveType.Cube, "Кнопка «Открыть окно» (корпус)", counter, new Vector3(1.48f, 1.3f, 2.485f), new Vector3(0.09f, 0.09f, 0.03f), new Color(0.25f, 0.25f, 0.27f));
            var btn = Prim(PrimitiveType.Cylinder, "Кнопка «Открыть окно»", counter, new Vector3(1.48f, 1.3f, 2.465f), new Vector3(0.06f, 0.012f, 0.06f), new Color(0.85f, 0.15f, 0.1f));
            btn.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            UnityEngine.Object.DestroyImmediate(btn.GetComponent<Collider>());
            btn.AddComponent<BoxCollider>().size = new Vector3(1.2f, 2f, 1.2f);
            var openButton = MakeClickable(btn, null);
            btn.AddComponent<HoverName>().text = "Открыть окно";
            MakeTmp(counter, "Надпись: открыть окно", new Vector3(1.48f, 1.4f, 2.48f), Quaternion.identity,
                new Vector2(0.16f, 0.04f), Color.white, "Открыть окно");

            var cust = Find(loc, "Spot_Customer");
            var custRoot = new GameObject("Покупатели").transform;
            custRoot.SetParent(game, false);
            var entry = Point("Вход", custRoot, new Vector3(-6.5f, 0f, 3.7f), Quaternion.Euler(0f, 90f, 0f));
            var stand = Point("У окна", custRoot, cust.pos, Quaternion.identity);
            var exit = Point("Выход", custRoot, new Vector3(6.5f, 0f, 3.7f), Quaternion.Euler(0f, 90f, 0f));

            // ---------- камера и точки обзора ----------
            var views = new GameObject("Точки обзора").transform;
            var vWindow = Viewpoint("Окно выдачи", views, new Vector3(0.7f, 1.5f, 1.3f), new Vector3(0.7f, 1.25f, 3f));
            var vPay = Viewpoint("Терминал оплаты", views, new Vector3(0.45f, 1.42f, 1.62f), new Vector3(0.45f, 0.66f, 2.1f), 55f);
            var vComp = Viewpoint("Компьютер", views, new Vector3(-0.85f, 1.42f, 1.3f), new Vector3(-0.85f, 0.98f, 2.2f));
            var vWork = Viewpoint("Рабочий стол", views, new Vector3(-1.05f, 1.5f, 0.05f), new Vector3(-2.1f, 0.85f, 0.05f));
            var vShelf = Viewpoint("Склад", views, new Vector3(0f, 1.5f, 0.2f), new Vector3(0f, 1.0f, -2.26f), 62f);
            var vCaseL = Viewpoint("Витрина (левая)", views, new Vector3(1.4f, 1.35f, -0.62f), new Vector3(2.23f, 0.85f, -0.62f), 65f);
            var vCase = Viewpoint("Витрина (правая)", views, new Vector3(1.4f, 1.35f, 0.62f), new Vector3(2.23f, 0.85f, 0.62f), 65f);
            // лицом к окну (+Z) справа - +X: компьютер (x -0.85) от окна слева
            void Link(CameraViewpoint a, CameraViewpoint b) { a.left = b; b.right = a; }
            Link(vWindow, vComp); Link(vComp, vWork); Link(vWork, vShelf); Link(vShelf, vCaseL); Link(vCaseL, vCase); Link(vCase, vWindow);
            vWindow.down = vPay; vPay.up = vWindow;
            // старт игры: камера вплотную к монитору, экран на весь кадр (соседей нет - стрелок нет)
            var vStart = Viewpoint("Монитор (старт)", views, screen.position + toViewer * 0.34f, screen.position, 50f);
            vStart.lockCamera = true;
            vStart.swayMultiplier = 0f;
            vWindow.lockCamera = true; // перед покупателем камера стоит на месте
            vPay.lockCamera = true;

            var camGo = new GameObject("Игрок");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 60f;
            cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.SetPositionAndRotation(vWindow.transform.position, vWindow.transform.rotation);
            var urpData = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpData != null) camGo.AddComponent(urpData);

            var drag = camGo.AddComponent<DragController>();
            drag.cam = cam;
            drag.clickToHold = true;
            drag.ghostMaterial = ghostMat;
            drag.maxPickDistance = 4f;
            drag.handDistance = 0.45f;
            drag.nearClipMargin = 0.03f;

            var canvasGo = new GameObject("Навигация", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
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
            var nav = camGo.AddComponent<CameraNavigator>();
            nav.startViewpoint = vStart; // игра начинается вплотную к монитору (стартовый экран)
            nav.leftButton = NavButton(canvasGo.transform, "Кнопка влево", "<", new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(80f, 140f));
            nav.rightButton = NavButton(canvasGo.transform, "Кнопка вправо", ">", new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(80f, 140f));
            nav.upButton = NavButton(canvasGo.transform, "Кнопка вверх", "^", new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(140f, 70f));
            nav.downButton = NavButton(canvasGo.transform, "Кнопка вниз", "v", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(140f, 70f));
            nav.dragController = drag;

            // ---------- игра ----------
            game.gameObject.AddComponent<GameUI>();
            game.gameObject.AddComponent<HudControls>();
            var pg = game.gameObject.AddComponent<PickupGame>();
            pg.parcelPrefabs = boxes;
            pg.shelfSpots = spots.ToArray();
            pg.itemCatalog = parts.ToArray();
            pg.displays = displays.ToArray();
            pg.windowZone = windowZone;
            pg.shutter = shutter;
            pg.openButton = openButton;
            pg.customerEntry = entry;
            pg.customerStand = stand;
            pg.customerExit = exit;
            var profiles = new List<CustomerProfile>();
            foreach (var n in new[] { "YaFon", "Samsun", "Pixel", "Xiaomi" })
            {
                var p = AssetDatabase.LoadAssetAtPath<CustomerProfile>("Assets/Prefabs/Customers/" + n + ".asset");
                if (p != null) profiles.Add(p);
            }
            pg.customers = profiles.ToArray();
            pg.navigator = nav;
            pg.windowViewpoint = vWindow;
            pg.payment = pay;
            pg.paymentViewpoint = vPay;
            pg.hand = drag;
            pg.deskZoom = deskZoom;
            pg.deskArea = deskArea;
            pg.customerScale = 0.85f;
            pg.computerZoom = compZoom;
            pg.computerScreen = os;
            pg.workViewpoint = vComp;
            pg.bell = bellComp;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static Material MakeGhostMaterial()
        {
            string path = PrefabDir + "/Mat_Ghost.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Universal Render Pipeline/Unlit");
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            m.SetColor("_BaseColor", new Color(0.15f, 0.55f, 1f, 0.5f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject BuildBalance(Transform parent, Vector3 at, out GameObject weightsRoot)
        {
            Color metal = new Color(0.55f, 0.5f, 0.38f), dark = new Color(0.2f, 0.2f, 0.22f);
            var root = new GameObject("Механические весы");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(at.x - 0.05f, 0.75f, at.z), Quaternion.Euler(0f, 90f, 0f));
            Transform r = root.transform;
            Vector3 P(float x, float y, float z) => r.TransformPoint(new Vector3(x, y, z));

            var bas = Prim(PrimitiveType.Cube, "Основание", r, P(0f, 0.012f, 0f), new Vector3(0.5f, 0.024f, 0.14f), dark);
            bas.transform.rotation = r.rotation;
            var post = Prim(PrimitiveType.Cube, "Стойка", r, P(0f, 0.12f, 0f), new Vector3(0.025f, 0.2f, 0.025f), metal);
            post.transform.rotation = r.rotation;
            var beam = Prim(PrimitiveType.Cube, "Коромысло", r, P(0f, 0.225f, 0f), new Vector3(0.44f, 0.012f, 0.02f), metal, false);
            beam.transform.rotation = r.rotation;
            var pointer = Prim(PrimitiveType.Cube, "Стрелка", r, P(0f, 0.27f, 0.012f), new Vector3(0.006f, 0.08f, 0.004f), new Color(0.8f, 0.1f, 0.1f), false);
            pointer.transform.rotation = r.rotation;

            var bal = root.AddComponent<BalanceScale>();
            bal.armLength = 0.2f;
            bal.maxAngle = 10f;
            bal.fullTiltDifference = 0.3f;
            bal.balanceTolerance = 0.02f;
            bal.beam = beam.transform;
            bal.pointer = pointer.transform;
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -0.2f : 0.2f;
                var pan = Prim(PrimitiveType.Cylinder, side == 0 ? "Левая чаша" : "Правая чаша", r, P(x, 0.1f, 0f), new Vector3(0.2f, 0.004f, 0.2f), metal, false);
                pan.transform.rotation = r.rotation;
                var pc = pan.AddComponent<BoxCollider>();
                pc.size = new Vector3(0.9f, 1.5f, 0.9f);
                var rb = pan.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                Prim(PrimitiveType.Cube, "Подвес", r, P(x, 0.165f, 0f), new Vector3(0.006f, 0.12f, 0.006f), metal, false).transform.rotation = r.rotation;
                var zone = new GameObject(side == 0 ? "Зона левой чаши" : "Зона правой чаши");
                zone.transform.SetParent(r, false);
                zone.transform.localPosition = new Vector3(x, 0.19f, 0f);
                var zc = zone.AddComponent<BoxCollider>();
                zc.isTrigger = true;
                zc.size = new Vector3(0.22f, 0.18f, 0.22f);
                var dz = zone.AddComponent<DropZone>();
                if (side == 0) { bal.leftPan = rb; bal.leftZone = dz; } else { bal.rightPan = rb; bal.rightZone = dz; }
            }
            root.SetActive(false);

            // гири
            weightsRoot = new GameObject("Гири");
            weightsRoot.transform.SetParent(parent, false);
            // гири - в два ряда у переднего края стола
            float[] masses = { 2f, 1f, 1f, 0.5f, 0.2f, 0.2f, 0.1f, 0.05f };
            float z = 0.76f;
            for (int i = 0; i < masses.Length; i++)
            {
                float m = masses[i];
                float d = 0.022f + 0.03f * Mathf.Pow(m, 1f / 3f);
                float h = d * 0.9f;
                if (i == 4) z = 0.76f;
                z -= d * 0.5f;
                var w = Prim(PrimitiveType.Cylinder, "Гиря " + GameText.Kg(m), weightsRoot.transform,
                    new Vector3(i < 4 ? -1.76f : -1.85f, 0.755f + h * 0.5f, z), new Vector3(d, h * 0.5f, d), new Color(0.35f, 0.35f, 0.38f), false);
                z -= d * 0.5f + 0.012f;
                w.AddComponent<BoxCollider>().size = new Vector3(0.75f, 2f, 0.75f);
                AddBody(w, m);
                AddDraggable(w);
                var label = MakeTmp(weightsRoot.transform, "Надпись", w.transform.position + Vector3.up * (h * 0.5f + 0.0008f),
                    Quaternion.LookRotation(Vector3.down, Vector3.left), new Vector2(d * 0.9f, d * 0.35f), Color.white,
                    m >= 1f ? m.ToString("0") + " кг" : (m * 1000f).ToString("0") + " г");
                label.transform.SetParent(w.transform, true);
            }
            weightsRoot.SetActive(false);
            return root;
        }

        static Button NavButton(Transform parent, string name, string label, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var go = DefaultControls.CreateButton(new DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.6f);
            var text = go.GetComponentInChildren<Text>();
            if (text != null) { text.text = label; text.fontSize = 44; text.fontStyle = FontStyle.Bold; }
            return go.GetComponent<Button>();
        }
    }
}
#endif
