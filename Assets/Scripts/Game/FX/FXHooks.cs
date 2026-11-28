using System.Collections.Generic;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// подключает low-poly частицы к событиям игры, ничего не меняя в остальных скриптах.
    /// создаётся сам при запуске сцены (вешать никуда не нужно). выключить: FXHooks.enabledFx = false.
    ///  • штамп по посылке          - брызги чернил
    ///  • коробка из трубы          - пыль; убрали коробку - пыль
    ///  • разрезали скотч           - кусочки картона и обрывки скотча
    ///  • заклеили коробку          - звёздочки
    ///  • наклейка на коробке       - конфетти + галочка
    ///  • оплата по NFC             - кольца над терминалом + галочка
    ///  • поставили предмет         - лёгкая пыль
    ///  • звонок                    - нотки и кольца (ServiceBell)
    /// </summary>
    public class FXHooks : MonoBehaviour
    {
        public static bool enabledFx = true;

        readonly HashSet<TapedBox> boxes = new HashSet<TapedBox>();
        readonly Dictionary<PaymentTerminal, string> nfcText = new Dictionary<PaymentTerminal, string>();
        readonly HashSet<DragController> controllers = new HashSet<DragController>();
        float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (FindAnyObjectByType<FXHooks>() != null) return;
            var go = new GameObject("FX Hooks");
            DontDestroyOnLoad(go);
            go.AddComponent<FXHooks>();
        }

        void OnEnable()
        {
            StampTool.Stamped += OnStamped;
            BoxChute.BoxDropped += OnBoxDropped;
            Sticker.Applied += OnSticker;
            ServiceBell.Rang += OnBell;
        }

        void OnDisable()
        {
            StampTool.Stamped -= OnStamped;
            BoxChute.BoxDropped -= OnBoxDropped;
            Sticker.Applied -= OnSticker;
            ServiceBell.Rang -= OnBell;
            foreach (var c in controllers) if (c != null) c.Dropped -= OnDropped;
            controllers.Clear();
        }

        void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.5f;
            Scan();
        }

        /// <summary>находит новые коробки, контроллеры и терминалы (коробки появляются по ходу игры).</summary>
        void Scan()
        {
            foreach (var b in FindObjectsByType<TapedBox>(FindObjectsSortMode.None)) Watch(b);
            foreach (var c in FindObjectsByType<DragController>(FindObjectsSortMode.None))
                if (controllers.Add(c)) c.Dropped += OnDropped;
            foreach (var t in FindObjectsByType<PaymentTerminal>(FindObjectsSortMode.None))
            {
                string now = t.nfcScreen != null ? t.nfcScreen.text : null;
                if (nfcText.TryGetValue(t, out var before) && now != before && now != null && now.Contains("ОПЛАЧЕНО"))
                    OnPaid(t);
                nfcText[t] = now;
            }
            boxes.RemoveWhere(b => b == null);
        }

        void Watch(TapedBox b)
        {
            if (b == null || !boxes.Add(b)) return;
            b.onCutStarted.AddListener(() => Fx(LowPolyFX.Kind.TapeBits, Top(b.gameObject), 0.6f));
            b.onCutFinished.AddListener(() =>
            {
                Fx(LowPolyFX.Kind.CardboardChips, Top(b.gameObject));
                Fx(LowPolyFX.Kind.TapeBits, Top(b.gameObject));
            });
            b.onTapeFinished.AddListener(() => Fx(LowPolyFX.Kind.Sparkle, Top(b.gameObject)));
        }

        // ---------- события ----------

        void OnStamped(StampTool tool, Parcel parcel)
        {
            Vector3 p = tool.transform.position;
            var col = parcel != null ? parcel.GetComponentInChildren<Collider>() : null;
            if (col != null) p = col.ClosestPoint(p);
            Fx(LowPolyFX.Kind.Ink, p);
        }

        void OnBoxDropped(Parcel p)
        {
            if (p == null) return;
            Watch(p.GetComponent<TapedBox>());
            Fx(LowPolyFX.Kind.Dust, p.transform.position, 1.5f);
        }

        void OnSticker(Sticker s, Parcel p)
        {
            Vector3 pos = s != null ? s.transform.position : (p != null ? Top(p.gameObject) : Vector3.zero);
            Fx(LowPolyFX.Kind.Confetti, pos);
            Fx(LowPolyFX.Kind.Success, pos + Vector3.up * 0.08f);
        }

        void OnPaid(PaymentTerminal t)
        {
            Vector3 p = t.nfcPoint != null ? t.nfcPoint.position : t.transform.position + Vector3.up * 0.08f;
            Fx(LowPolyFX.Kind.NfcWaves, p);
            Fx(LowPolyFX.Kind.Success, p + Vector3.up * 0.15f);
            Fx(LowPolyFX.Kind.Sparkle, p + Vector3.up * 0.05f, 0.7f);
        }

        void OnDropped(Draggable d)
        {
            if (d == null) return;
            // кнопки (терминал, окно, труба), крышки, ставня - не предметы: пыли нет
            if (d.CustomDrag != null || d.Body == null || d.GetComponent<PressButton>() != null) return;
            var b = Bounds(d.gameObject);
            Fx(LowPolyFX.Kind.Dust, new Vector3(b.center.x, b.min.y, b.center.z), 0.5f);
        }

        void OnBell(ServiceBell bell)
        {
            Vector3 top = Top(bell.gameObject);
            Fx(LowPolyFX.Kind.Notes, top + Vector3.up * 0.02f);
            Fx(LowPolyFX.Kind.BellWaves, top - Vector3.up * 0.02f);
        }

        // ---------- помощники ----------

        static void Fx(LowPolyFX.Kind k, Vector3 pos, float scale = 1f)
        {
            if (!enabledFx) return;
            LowPolyFX.Play(k, pos, null, scale);
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs)
                if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
            return b;
        }

        static Vector3 Top(GameObject go)
        {
            var b = Bounds(go);
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }
    }
}
