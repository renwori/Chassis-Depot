using System.Collections.Generic;
using PostOffice.Controls;
using UnityEngine;
using UnityEngine.UI;

namespace PostOffice.Game
{
    /// <summary>
    /// подключает звуки (SoundFX) к событиям игры. создаётся сам при запуске сцены, как FXHooks.
    /// кнопки интерфейса и монитора, кнопки в мире, взять/поставить предмет, коробка из трубы, нож и скотч,
    /// крышки, принтер, наклейка, весы, ставня, шаги покупателей, письма, итог заказа.
    /// выключить: SoundHooks.enabledSounds = false.
    /// </summary>
    public class SoundHooks : MonoBehaviour
    {
        public static bool enabledSounds = true;

        readonly HashSet<Button> uiButtons = new HashSet<Button>();
        readonly HashSet<TapedBox> boxes = new HashSet<TapedBox>();
        readonly HashSet<DragController> controllers = new HashSet<DragController>();
        readonly HashSet<WeighingScale> scales = new HashSet<WeighingScale>();
        readonly Dictionary<WindowShutter, float> shutters = new Dictionary<WindowShutter, float>();
        float nextScan, lastBeep, nextGrain;
        float lastProgress = -1f;
        TapedBox.Work lastWork;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (FindAnyObjectByType<SoundHooks>() != null) return;
            var go = new GameObject("Sound Hooks");
            DontDestroyOnLoad(go);
            go.AddComponent<SoundHooks>();
        }

        void OnEnable()
        {
            PressButton.AnyPressed += OnButton;
            FlapHinge.Toggled += OnFlap;
            StickerPrinter.Printed += OnPrinted;
            Sticker.Applied += OnSticker;
            BoxChute.BoxDropped += OnChute;
            Customer.Stepped += OnStep;
            ComputerScreen.MailArrived += OnMail;
            PickupGame.OrderGood += OnGood;
            PickupGame.FineAdded += OnBad;
        }

        void OnDisable()
        {
            PressButton.AnyPressed -= OnButton;
            FlapHinge.Toggled -= OnFlap;
            StickerPrinter.Printed -= OnPrinted;
            Sticker.Applied -= OnSticker;
            BoxChute.BoxDropped -= OnChute;
            Customer.Stepped -= OnStep;
            ComputerScreen.MailArrived -= OnMail;
            PickupGame.OrderGood -= OnGood;
            PickupGame.FineAdded -= OnBad;
            foreach (var c in controllers) if (c != null) { c.Dropped -= OnDropped; c.PickedUp -= OnPicked; }
            controllers.Clear();
        }

        void Update()
        {
            WorkSounds();
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.5f;
            Scan();
        }

        void Scan()
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include))
                if (b != null && uiButtons.Add(b)) b.onClick.AddListener(() => Play(SoundFX.Kind.UiClick, null));
            foreach (var c in FindObjectsByType<DragController>())
                if (controllers.Add(c)) { c.Dropped += OnDropped; c.PickedUp += OnPicked; }
            foreach (var b in FindObjectsByType<TapedBox>())
                if (boxes.Add(b))
                {
                    var box = b;
                    b.onCutFinished.AddListener(() => Play(SoundFX.Kind.Rip, box.transform.position, 1f, 1.15f));
                    b.onTapeFinished.AddListener(() => Play(SoundFX.Kind.Rip, box.transform.position, 1f, 0.85f));
                }
            foreach (var s in FindObjectsByType<WeighingScale>())
                if (scales.Add(s))
                {
                    var sc = s;
                    s.onWeightChanged.AddListener(w =>
                    {
                        if (w <= 0f || Time.time - lastBeep < 0.4f) return;
                        lastBeep = Time.time;
                        Play(SoundFX.Kind.Beep, sc.transform.position);
                    });
                }
            foreach (var sh in FindObjectsByType<WindowShutter>())
                if (!shutters.ContainsKey(sh)) shutters[sh] = sh.Open01;
            boxes.RemoveWhere(b => b == null);
            uiButtons.RemoveWhere(b => b == null);
        }

        /// <summary>звуки, которые идут во время действия: нож и скотч по шву, ставня.</summary>
        void WorkSounds()
        {
            var a = TapedBox.Active;
            if (a != null)
            {
                float p = a.Progress;
                if (a.CurrentWork != lastWork) { lastWork = a.CurrentWork; lastProgress = p; }
                if (p > lastProgress + 0.004f && Time.time >= nextGrain)
                {
                    nextGrain = Time.time + 0.07f;
                    Play(a.CurrentWork == TapedBox.Work.Cut ? SoundFX.Kind.Cut : SoundFX.Kind.Rip, a.transform.position,
                         a.CurrentWork == TapedBox.Work.Cut ? 1f : 0.35f);
                }
                lastProgress = p;
            }
            else lastWork = TapedBox.Work.None;

            var keys = new List<WindowShutter>(shutters.Keys);
            foreach (var sh in keys)
            {
                if (sh == null) { shutters.Remove(sh); continue; }
                float before = shutters[sh], now = sh.Open01;
                bool wasStill = Mathf.Abs(now - before) < 1e-4f;
                shutters[sh] = now;
                if (!wasStill && !movingShutters.Contains(sh)) { movingShutters.Add(sh); Play(SoundFX.Kind.Shutter, sh.transform.position); }
                else if (wasStill) movingShutters.Remove(sh);
            }
        }

        readonly HashSet<WindowShutter> movingShutters = new HashSet<WindowShutter>();

        // ---------- события ----------

        void OnButton(PressButton b)
        {
            // клавиши терминала оплаты щёлкают сами
            if (b.GetComponentInParent<PaymentTerminal>() != null) return;
            bool big = b.cap == null || b.transform.lossyScale.magnitude > 0.05f || b.GetComponentInParent<BoxChute>() != null;
            Play(big ? SoundFX.Kind.Button : SoundFX.Kind.KeyClick, b.transform.position);
        }

        void OnFlap(FlapHinge f) => Play(SoundFX.Kind.Flap, f.transform.position);
        void OnPrinted(StickerPrinter p) => Play(p.handDrawn ? SoundFX.Kind.Paper : SoundFX.Kind.Printer, p.transform.position);
        void OnSticker(Sticker s, Parcel p) => Play(SoundFX.Kind.Paper, p != null ? p.transform.position : s.transform.position, 1.2f);
        void OnStep(Customer c) => Play(SoundFX.Kind.Step, c.transform.position);
        void OnMail(ComputerScreen.MailMessage m) => Play(SoundFX.Kind.Mail, null);
        void OnGood() => Play(SoundFX.Kind.Good, null);
        void OnBad() => Play(SoundFX.Kind.Bad, null);

        void OnChute(Parcel p)
        {
            if (p == null) return;
            Vector3 pos = p.transform.position;
            Play(SoundFX.Kind.Whoosh, pos);
            StartCoroutine(Later(0.35f, () => Play(SoundFX.Kind.Thud, pos, 1.2f)));
        }

        void OnPicked(Draggable d)
        {
            if (d == null || d.CustomDrag != null || d.Body == null) return;
            Play(SoundFX.Kind.Pick, d.transform.position, 0.6f);
        }

        void OnDropped(Draggable d)
        {
            if (d == null || d.CustomDrag != null || d.Body == null) return;
            bool box = d.GetComponent<TapedBox>() != null || d.Body.mass > 0.25f;
            Play(box ? SoundFX.Kind.Thud : SoundFX.Kind.Tok, d.transform.position, box ? 0.9f : 0.8f);
        }

        static System.Collections.IEnumerator Later(float t, System.Action a)
        {
            yield return new WaitForSeconds(t);
            a();
        }

        static void Play(SoundFX.Kind k, Vector3? pos, float vol = 1f, float pitch = 1f)
        {
            if (!enabledSounds) return;
            SoundFX.Play(k, pos, vol, pitch);
        }
    }
}
