using System.Collections.Generic;
using PostOffice.Controls;
using TMPro;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// посылка: «правда» о ней (страна, содержимое, вес) берётся из того, что реально лежит внутри коробки,
    /// поэтому пересобранные коробки проверяются так же, как пришедшие.
    /// здесь же хранятся поставленные штампы и последний результат взвешивания.
    /// </summary>
    [RequireComponent(typeof(TapedBox))]
    public class Parcel : MonoBehaviour
    {
        [Tooltip("запасная помятая коробка у мусорки (для пересборки). такие не считаются утилизированными")]
        public bool isSpare;

        [Tooltip("модель бумажной наклейки (необязательно). пусто - штамп рисуется рамкой")]
        public GameObject stickerVisual;
        [Tooltip("размер наклейки (м)")]
        public Vector2 stickerSize = new Vector2(0.08f, 0.05f);

        /// <summary>последний результат взвешивания (кг). NaN - ещё не взвешивали.</summary>
        public float MeasuredWeight { get; private set; } = float.NaN;
        public bool IsWeighed => !float.IsNaN(MeasuredWeight);

        public TapedBox Box { get; private set; }
        public Rigidbody Body { get; private set; }

        /// <summary>посылку отдали клиенту.</summary>
        public bool Delivered { get; set; }

        public class StampMark
        {
            public StampType type;
            public Country country;
            public DetailBrand brand;
            public float weight;
            public GameObject visual;
        }

        readonly Dictionary<StampType, StampMark> stamps = new Dictionary<StampType, StampMark>();
        public IReadOnlyDictionary<StampType, StampMark> Stamps => stamps;

        /// <summary>Набор спрайтов штампов, назначается из ShiftManager.</summary>
        public static StampSpriteLibrary StampLibrary;

        /// <summary>все посылки на сцене.</summary>
        public static readonly List<Parcel> All = new List<Parcel>();

        void Awake()
        {
            Box = GetComponent<TapedBox>();
            Body = GetComponent<Rigidbody>();
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        // ---------- правда о посылке ----------

        /// <summary>описания всех предметов внутри (у запакованных и ещё не появившихся - тоже).</summary>
        public List<ItemInfo> Items()
        {
            var list = new List<ItemInfo>();
            foreach (var go in Box.CurrentContents())
            {
                if (go == null) continue;
                var info = go.GetComponent<ItemInfo>();
                if (info != null) list.Add(info);
            }
            return list;
        }

        /// <summary>страна по уникальным предметам. None - уникальных нет или они из разных стран.</summary>
        public Country TrueCountry
        {
            get
            {
                Country found = Country.None;
                foreach (var i in Items())
                {
                    if (i.country == Country.None) continue;
                    if (found == Country.None) found = i.country;
                    else if (found != i.country) return Country.None;
                }
                return found;
            }
        }

        /// <summary>
        /// Бренд характерной детали. Общие детали не влияют на выбор.
        /// Если характерных брендов несколько, возвращаем первый — такие
        /// коробки генератор не создаёт.
        /// </summary>
        public DetailBrand TrueDetailBrand
        {
            get
            {
                foreach (var i in Items())
                    if (i.detailBrand != DetailBrand.General) return i.detailBrand;
                return DetailBrand.General;
            }
        }

        /// <summary>категория, к которой относится большинство предметов.</summary>
        public ContentsCategory TrueCategory
        {
            get
            {
                var count = new Dictionary<ContentsCategory, int>();
                foreach (var i in Items())
                {
                    if (i.category == ContentsCategory.None) continue;
                    count.TryGetValue(i.category, out int n);
                    count[i.category] = n + 1;
                }
                ContentsCategory best = ContentsCategory.None;
                int bestN = 0;
                foreach (var kv in count) if (kv.Value > bestN) { best = kv.Key; bestN = kv.Value; }
                return best;
            }
        }

        /// <summary>настоящий вес: коробка (с запакованным) + то, что лежит внутри открытой коробки.</summary>
        public float TrueWeight
        {
            get
            {
                float w = Body != null ? Body.mass : 0f;
                foreach (var r in Box.LooseItemsInside()) w += r.mass;
                return w;
            }
        }

        public bool IsEmpty => Items().Count == 0;

        // ---------- взвешивание ----------

        public void SetMeasuredWeight(float kg)
        {
            if (kg <= 0f) return;
            MeasuredWeight = kg;
        }

        // ---------- наклейка (товар, страна, вес) ----------

        /// <summary>текущая наклейка на коробке (null - нет).</summary>
        public LabelData Label { get; private set; }
        GameObject labelVisual;

        /// <summary>наклеить наклейку в точку на коробке (старая наклейка заменяется).</summary>
        public void ApplyLabel(LabelData data, Vector3 worldPoint)
        {
            if (labelVisual != null) Destroy(labelVisual);
            Label = data != null ? data.Clone() : null;
            if (Label == null) return;
            labelVisual = CreateMarkVisual(Label.Text(), new Color(0.12f, 0.12f, 0.15f), worldPoint, false, null);
            var tmp = labelVisual.GetComponent<TextMeshPro>();
            if (tmp != null) { tmp.fontStyle = FontStyles.Normal; tmp.alignment = TextAlignmentOptions.Left; }
        }

        /// <summary>наклейка на боку, обращённом в комнату (у пришедших посылок).</summary>
        public void ApplyLabelOnFace(LabelData data)
        {
            Bounds h = BoxBoundsLocal;
            Vector3 toCenter = transform.InverseTransformDirection(Vector3.ProjectOnPlane(-transform.position, Vector3.up));
            int axis = Mathf.Abs(toCenter.x) > Mathf.Abs(toCenter.z) ? 0 : 2;
            Vector3 local = h.center;
            local[axis] += Mathf.Sign(toCenter[axis]) * h.extents[axis];
            ApplyLabel(data, transform.TransformPoint(local));
        }

        // ---------- штампы ----------

        public bool HasStamp(StampType t) => stamps.ContainsKey(t);

        /// <summary>
        /// поставить штамп. точка - где штамп коснулся коробки (в мире). штамп того же типа заменяется.
        /// handDrawn - маркировка «от руки» (3-й день, без света).
        /// </summary>
        public void ApplyStamp(StampType type, Country country, DetailBrand brand, float weight,
                               Vector3 worldPoint, bool handDrawn)
        {
            if (stamps.TryGetValue(type, out var old) && old.visual != null) Destroy(old.visual);

            var mark = new StampMark { type = type, country = country, brand = brand, weight = weight };
            Sprite stampSprite = StampLibrary != null ? StampLibrary.Get(type, country, brand, weight) : null;
            mark.visual = CreateMarkVisual(StampText(mark), GameText.StampInk(type), worldPoint, handDrawn, stampSprite);
            stamps[type] = mark;
        }

        /// <summary>поставить штамп без касания (для посылок, которые приходят уже со штампами).</summary>
        public void ApplyStampOnFace(StampType type, Country country, DetailBrand brand, float weight, int slot)
        {
            // боковая сторона, обращённая в комнату (к центру сцены); наклейки в ряд вдоль длинной стороны грани
            Bounds h = BoxBoundsLocal;
            Vector3 toCenter = transform.InverseTransformDirection(Vector3.ProjectOnPlane(-transform.position, Vector3.up));
            int axis = Mathf.Abs(toCenter.x) > Mathf.Abs(toCenter.z) ? 0 : 2;
            Vector3 local = h.center;
            local[axis] += Mathf.Sign(toCenter[axis]) * h.extents[axis];

            int other = axis == 0 ? 2 : 0; // горизонталь грани
            Vector3 sc = AbsScale;
            float faceW = h.size[other] * sc[other], faceH = h.size.y * sc.y;

            // три наклейки не должны налезать друг на друга на узкой грани
            var oldSize = stickerSize;
            stickerSize = new Vector2(Mathf.Min(stickerSize.x, faceW * 0.29f),
                                      Mathf.Min(stickerSize.y, faceH * 0.78f));
            if (faceW >= faceH && faceW >= stickerSize.x * 3.2f)
                local[other] += (slot - 1) * h.size[other] * 0.34f;
            else
                local.y += (1 - slot) * h.size.y * 0.34f;
            ApplyStamp(type, country, brand, weight, transform.TransformPoint(local), false);
            stickerSize = oldSize;
        }

        public static string StampText(StampMark m)
        {
            switch (m.type)
            {
                case StampType.Weight: return float.IsNaN(m.weight) ? "ВЕС: ?" : "ВЕС: " + GameText.Kg(m.weight).ToUpperInvariant();
                case StampType.Country: return GameText.CountryName(m.country).ToUpperInvariant();
                default: return GameText.DetailBrandName(m.brand).ToUpperInvariant();
            }
        }

        // ---------- размеры коробки ----------

        Bounds boundsCache;
        bool boundsReady;

        /// <summary>габариты коробки в её локальных координатах (по коллайдерам стенок и крышек).</summary>
        Bounds BoxBoundsLocal
        {
            get
            {
                if (boundsReady) return boundsCache;
                bool has = false;
                Bounds b = new Bounds(Vector3.zero, Vector3.one);
                foreach (var c in GetComponentsInChildren<Collider>(true))
                {
                    var bc = c as BoxCollider;
                    if (bc == null || c.isTrigger) continue;
                    if (c.attachedRigidbody != null && c.attachedRigidbody != Body) continue; // предметы внутри
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = bc.center + Vector3.Scale(bc.size * 0.5f,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        Vector3 p = transform.InverseTransformPoint(c.transform.TransformPoint(corner));
                        if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                    }
                }
                if (!has) b = new Bounds(Vector3.zero, Vector3.one);
                boundsCache = b;
                boundsReady = true;
                return b;
            }
        }

        Vector3 AbsScale
        {
            get
            {
                Vector3 s = transform.lossyScale;
                return new Vector3(Mathf.Max(1e-4f, Mathf.Abs(s.x)), Mathf.Max(1e-4f, Mathf.Abs(s.y)), Mathf.Max(1e-4f, Mathf.Abs(s.z)));
            }
        }

        GameObject CreateMarkVisual(string text, Color ink, Vector3 worldPoint, bool handDrawn, Sprite stampSprite)
        {
            Bounds box = BoxBoundsLocal;
            Vector3 sc = AbsScale;

            // какая грань: ось, по которой точка дальше всего от центра (в долях половины размера).
            Vector3 p = transform.InverseTransformPoint(worldPoint) - box.center;
            int axis = 0;
            float best = -1f;
            for (int i = 0; i < 3; i++)
            {
                float k = Mathf.Abs(p[i]) / Mathf.Max(1e-4f, box.extents[i]);
                if (k > best) { best = k; axis = i; }
            }
            float sign = p[axis] >= 0f ? 1f : -1f;
            Vector3 normalL = Vector3.zero; normalL[axis] = sign;

            // размер наклейки (м): не больше 80% грани
            int u = axis == 0 ? 2 : 0, v = axis == 1 ? 2 : 1;
            float faceA = box.size[u] * sc[u], faceB = box.size[v] * sc[v];
            float w = Mathf.Min(stickerSize.x, Mathf.Max(faceA, faceB) * 0.8f);
            float hgt = Mathf.Min(stickerSize.y, Mathf.Min(faceA, faceB) * 0.8f);

            // точка на грани (чуть снаружи), не вылезая за края
            p[axis] = sign * (box.extents[axis] + 0.0015f / sc[axis]);
            for (int i = 0; i < 3; i++)
            {
                if (i == axis) continue;
                float margin = Mathf.Max(w, hgt) * 0.5f / sc[i];
                float lim = Mathf.Max(0f, box.extents[i] - margin);
                p[i] = Mathf.Clamp(p[i], -lim, lim);
            }

            var go = new GameObject("Наклейка: " + text);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = box.center + p;

            Vector3 nW = transform.TransformDirection(normalL);
            Vector3 upHint = Mathf.Abs(Vector3.Dot(nW, Vector3.up)) > 0.9f
                ? Vector3.ProjectOnPlane(Camera.main != null ? Camera.main.transform.up : Vector3.forward, nW)
                : Vector3.up;
            if (upHint.sqrMagnitude < 1e-4f) upHint = transform.forward;
            Quaternion rot = Quaternion.LookRotation(-nW, upHint);
            if (handDrawn) rot = rot * Quaternion.Euler(0f, 0f, Random.Range(-9f, 9f));
            go.transform.rotation = rot;
            // всё внутри go - в метрах
            float s = 1f / Mathf.Max(1e-4f, transform.lossyScale.x);
            go.transform.localScale = Vector3.one * s;

            // Наклейка на верхней крышке должна ехать вместе с крышкой, иначе
            // после открытия она остаётся висеть над коробкой и мешает брать предметы.
            if (axis == 1 && sign > 0f && Box != null)
            {
                Transform flap = null;
                float bestFlap = float.MaxValue;
                foreach (var candidate in new[] { Box.flapA, Box.flapB })
                {
                    if (candidate == null) continue;
                    float d = (candidate.position - go.transform.position).sqrMagnitude;
                    if (d < bestFlap) { bestFlap = d; flap = candidate; }
                }
                if (flap != null) go.transform.SetParent(flap, true);
            }

            // Если для штампа есть готовый спрайт из Assets/Штампы,
            // ставим его. Текст и рамка нужны только как запасной вариант.
            if (stampSprite != null)
            {
                var spriteGo = new GameObject("Спрайт штампа");
                spriteGo.transform.SetParent(go.transform, false);
                // Ставим спрайт лицом наружу отдельно от текстового go,
                // иначе он показывает обратную сторону и зеркалится.
                spriteGo.transform.localPosition = new Vector3(0f, 0f, -0.001f);
                spriteGo.transform.rotation = Quaternion.LookRotation(nW, upHint);

                var renderer = spriteGo.AddComponent<SpriteRenderer>();
                renderer.sprite = stampSprite;
                renderer.sortingOrder = 20;

                Vector3 size = stampSprite.bounds.size;
                float drawW = w * 0.75f;
                float drawH = hgt * 0.75f;
                if (size.x > 1e-4f && size.y > 1e-4f)
                {
                    float aspect = size.x / size.y;
                    if (aspect > drawW / drawH) drawH = drawW / aspect;
                    else drawW = drawH * aspect;
                }
                spriteGo.transform.localScale = new Vector3(
                    drawW / Mathf.Max(1e-4f, size.x),
                    drawH / Mathf.Max(1e-4f, size.y),
                    1f);
                return go;
            }

            // бумажка
            if (stickerVisual != null)
            {
                var paper = Instantiate(stickerVisual, go.transform, false);
                paper.name = "Бумага";
                foreach (var c in paper.GetComponentsInChildren<Collider>()) Destroy(c);
                paper.transform.localPosition = new Vector3(0f, 0f, 0.0008f);
                paper.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                Bounds pb = new Bounds();
                bool hasB = false;
                foreach (var mf in paper.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null) { if (!hasB) { pb = mf.sharedMesh.bounds; hasB = true; } else pb.Encapsulate(mf.sharedMesh.bounds); }
                if (hasB && pb.size.x > 1e-4f && pb.size.z > 1e-4f)
                    paper.transform.localScale = new Vector3(w / pb.size.x, 1f, hgt / pb.size.z);
            }
            else if (!handDrawn) MakeFrame(go.transform, ink, w * 0.95f, hgt * 0.8f, Mathf.Max(0.0015f, hgt * 0.06f));

            // текст
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontStyle = handDrawn ? FontStyles.Italic : FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = handDrawn ? new Color(0.15f, 0.2f, 0.55f) : ink;
            tmp.rectTransform.sizeDelta = new Vector2(w * 0.88f, hgt * 0.8f);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = hgt * 7f;
            tmp.fontSizeMin = hgt * 1.2f;
            tmp.fontSize = tmp.fontSizeMax;
            return go;
        }

        static Material frameMat;

        static void MakeFrame(Transform parent, Color c, float w, float h, float t)
        {
            if (frameMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) sh = Shader.Find("Unlit/Color");
                if (sh == null)
                {
                    Debug.LogWarning("Parcel: шейдер рамки не найден в билде.");
                    return;
                }
                frameMat = new Material(sh);
            }
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            Vector3[] pos = { new Vector3(0, h / 2, 0), new Vector3(0, -h / 2, 0), new Vector3(-w / 2, 0, 0), new Vector3(w / 2, 0, 0) };
            Vector3[] scl = { new Vector3(w + t, t, 1), new Vector3(w + t, t, 1), new Vector3(t, h + t, 1), new Vector3(t, h + t, 1) };
            for (int i = 0; i < 4; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Рамка";
                q.transform.SetParent(parent, false);
                q.transform.localPosition = pos[i] + new Vector3(0, 0, 0.0005f);
                q.transform.localScale = scl[i];
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = frameMat;
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
