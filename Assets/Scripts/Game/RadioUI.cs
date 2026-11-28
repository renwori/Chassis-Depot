using System.Collections.Generic;
using PostOffice.Controls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PostOffice.Game
{
    /// <summary>
    /// Фокус радио: клик по корпусу приближает камеру (как у компьютера).
    /// После приближения работают физическая крутилка и ползунок громкости,
    /// а эквалайзер собирается из модельных Eq_Bar_1..8.
    /// </summary>
    public class RadioUI : MonoBehaviour
    {
        public Radio radio;
        public ClickZoom zoom;

        GameObject panel;
        TextMeshProUGUI trackLabel, powerLabel;
        Slider volume;
        bool hudVisible = true;
        RadioKnob knobDial;
        RadioVolumeSlider volumeSlider;
        Collider rootCollider;

        public bool PanelOpen => panel != null && panel.activeSelf;

        void Start()
        {
            if (radio == null) radio = FindAnyObjectByType<Radio>();
            SetupFocus();
            SetupPhysicalControls();
        }

        void Build()
        {
            var ui = GameUI.Instance != null ? GameUI.Instance : FindAnyObjectByType<GameUI>();
            if (ui == null) return;

            panel = GameUI.MakePanel(ui.CanvasRoot, "Радио", new Color(0.07f, 0.09f, 0.13f, 0.94f));
            GameUI.Place((RectTransform)panel.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(320, 330));
            var title = GameUI.MakeText(panel.transform, "Заголовок", 22, TextAlignmentOptions.Top, new Color(0.75f, 0.9f, 1f));
            GameUI.Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(280, 28));
            title.text = "РАДИО";

            var close = GameUI.MakeButton(panel.transform, "×", out var ct);
            ct.fontSize = 24;
            GameUI.Place((RectTransform)close.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(36, 32));
            close.onClick.AddListener(() => panel.SetActive(false));

            var power = GameUI.MakeButton(panel.transform, "Питание", out powerLabel);
            GameUI.Place((RectTransform)power.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -54), new Vector2(140, 42));
            power.onClick.AddListener(() => { if (radio != null) radio.TogglePower(); Refresh(); });

            var prev = GameUI.MakeButton(panel.transform, "<<", out _);
            GameUI.Place((RectTransform)prev.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(166, -54), new Vector2(62, 42));
            prev.onClick.AddListener(() => { if (radio != null) radio.PrevTrack(); Refresh(); });

            var next = GameUI.MakeButton(panel.transform, ">>", out _);
            GameUI.Place((RectTransform)next.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(236, -54), new Vector2(62, 42));
            next.onClick.AddListener(() => { if (radio != null) radio.NextTrack(); Refresh(); });

            trackLabel = GameUI.MakeText(panel.transform, "Трек", 18, TextAlignmentOptions.Center, Color.white);
            GameUI.Place(trackLabel.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -104), new Vector2(292, 32));

            var volLabel = GameUI.MakeText(panel.transform, "Громкость", 16, TextAlignmentOptions.Left, new Color(0.8f, 0.85f, 1f));
            GameUI.Place(volLabel.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -140), new Vector2(200, 24));

            volume = BuildSlider(panel.transform, new Vector2(16, -172), new Vector2(288, 26));
            volume.onValueChanged.AddListener(v => { if (radio != null) radio.SetVolume(v); });

            var eq = new GameObject("Эквалайзер", typeof(RectTransform));
            eq.transform.SetParent(panel.transform, false);
            GameUI.Place((RectTransform)eq.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(292, 86));
            var bars = new Transform[9];
            for (int i = 0; i < bars.Length; i++)
            {
                var bar = GameUI.MakePanel(eq.transform, "Полоса " + i, new Color(0.35f, 0.9f, 1f, 0.9f));
                var rt = (RectTransform)bar.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 0);
                rt.pivot = new Vector2(0.5f, 0);
                rt.anchoredPosition = new Vector2(12 + i * 32, 0);
                rt.sizeDelta = new Vector2(16, 40 + (i % 4) * 8);
                bar.GetComponent<Image>().raycastTarget = false;
                bars[i] = bar.transform;
            }
            if (radio != null) radio.SetEqBars(bars);
            Refresh();
        }

        /// <summary>радио должно открываться по клику на физический корпус, как компьютер.</summary>
        void SetupFocus()
        {
            if (radio == null) return;
            if (zoom == null) zoom = radio.GetComponent<ClickZoom>();
            if (zoom == null) zoom = radio.gameObject.AddComponent<ClickZoom>();
            zoom.displayName = "Радио";
            zoom.fieldOfView = 40f;
            zoom.highlightRoot = radio.transform;

            if (zoom.cameraPose == null)
            {
                var pose = new GameObject("Камера у радио").transform;
                pose.SetParent(radio.transform.parent, false);
                Vector3 target = radio.transform.position + Vector3.up * 0.07f;
                pose.position = target + radio.transform.forward * 0.38f + Vector3.up * 0.04f;
                pose.rotation = Quaternion.LookRotation(target - pose.position);
                zoom.cameraPose = pose;
            }

            if (radio.GetComponent<Collider>() == null)
            {
                var box = radio.gameObject.AddComponent<BoxCollider>();
                Bounds bounds = new Bounds(radio.transform.position, Vector3.zero);
                bool has = false;
                foreach (var r in radio.GetComponentsInChildren<Renderer>())
                {
                    if (r == null) continue;
                    if (!has) { bounds = r.bounds; has = true; }
                    else bounds.Encapsulate(r.bounds);
                }
                if (has)
                {
                    box.center = radio.transform.InverseTransformPoint(bounds.center);
                    box.size = radio.transform.InverseTransformVector(bounds.size);
                }
                else
                {
                    box.size = new Vector3(0.7f, 0.3f, 0.2f);
                }
            }

            rootCollider = radio.GetComponent<Collider>();

            zoom.onEnter.AddListener(OpenPanel);
            zoom.onExit.AddListener(ClosePanel);
        }

        void SetupPhysicalControls()
        {
            if (radio == null) return;

            // Крутилка: влево до упора - выключение, вправо - следующий трек.
            var knob = radio.transform.Find("Knob_Bottom");
            if (knob != null)
            {
                var dial = knob.GetComponent<RadioKnob>();
                if (dial == null) dial = knob.gameObject.AddComponent<RadioKnob>();
                dial.radio = radio;

                var col = knob.GetComponent<Collider>();
                if (col == null)
                {
                    var box = knob.gameObject.AddComponent<BoxCollider>();
                    FitBoxToRenderers(box, knob, 1.35f, Vector3.one * 0.0011f);
                    col = box;
                }

                var d = knob.GetComponent<Draggable>();
                if (d == null) d = knob.gameObject.AddComponent<Draggable>();
                d.canBeDragged = false;
                d.keepUpright = false;
                d.controlRotation = false;
                d.allowTeleport = false;
                d.RefreshParts();

                knobDial = dial;
                dial.SetInteractable(false);

                // В сцене остались два старых невидимых шарика «Крутилка: питание/трек»
                // с RadioKnob и SphereCollider. Они стоят перед физической крутилкой
                // и перехватывают клики, поэтому отключаем их.
                foreach (var other in FindObjectsByType<RadioKnob>(FindObjectsInactive.Include))
                {
                    if (other == null || other == dial) continue;
                    other.SetInteractable(false);
                    var otherCol = other.GetComponent<Collider>();
                    if (otherCol != null) otherCol.enabled = false;
                }

                // Визуалом крутилки управляет RadioKnob, а не Radio.
                radio.topKnob = null;
                radio.bottomKnob = null;
            }

            // Ползунок громкости: дорожка с + и -.
            var track = radio.transform.Find("Volume_Track");
            var slider = radio.transform.Find("Volume_Slider");
            if (track != null && slider != null)
            {
                var vol = track.GetComponent<RadioVolumeSlider>();
                if (vol == null) vol = track.gameObject.AddComponent<RadioVolumeSlider>();
                vol.radio = radio;
                vol.track = track;
                vol.slider = slider;

                var col = track.GetComponent<Collider>();
                if (col == null)
                {
                    var box = track.gameObject.AddComponent<BoxCollider>();
                    FitBoxToTrackArea(box, track);
                    col = box;
                }

                var d = track.GetComponent<Draggable>();
                if (d == null) d = track.gameObject.AddComponent<Draggable>();
                d.canBeDragged = false;
                d.keepUpright = false;
                d.controlRotation = false;
                d.allowTeleport = false;
                d.RefreshParts();

                volumeSlider = vol;
                vol.SetInteractable(false);
            }

            // Эквалайзер из самой модели: Eq_Bar_1..8 (ось высоты - локальная Z).
            var bars = new List<Transform>();
            for (int i = 1; i <= 8; i++)
            {
                var t = radio.transform.Find("Eq_Bar_" + i);
                if (t != null) bars.Add(t);
            }
            if (bars.Count > 0) radio.SetEqBars(bars.ToArray(), 2);

            if (zoom != null && ClickZoom.Active == zoom) SetControlsActive(true);
        }

        static void FitBoxToTrackArea(BoxCollider box, Transform track)
        {
            var r = track.GetComponent<Renderer>();
            if (r == null)
            {
                box.size = new Vector3(0.0045f, 0.0015f, 0.0015f);
                return;
            }

            Bounds b = r.bounds;
            Vector3 worldSize = b.size;
            // Только сама шкала: по ширине чуть больше дорожки, по высоте/глубине —
            // минимальный запас, чтобы не захватывать пол-радио.
            worldSize.x += 0.006f;
            worldSize.y = Mathf.Max(worldSize.y + 0.012f, 0.020f);
            worldSize.z = Mathf.Max(worldSize.z + 0.010f, 0.012f);

            Vector3 local = track.InverseTransformVector(worldSize);
            box.center = track.InverseTransformPoint(b.center);
            box.size = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
        }

        static void FitBoxToRenderers(BoxCollider box, Transform target, float padding, Vector3 fallbackSize)
        {
            Bounds bounds = new Bounds(target.position, Vector3.zero);
            bool has = false;
            foreach (var r in target.GetComponentsInChildren<Renderer>())
            {
                if (r == null) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!has)
            {
                box.size = fallbackSize;
                return;
            }

            Vector3 size = target.InverseTransformVector(bounds.size);
            box.center = target.InverseTransformPoint(bounds.center);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * padding;
        }

        void SetControlsActive(bool active)
        {
            // В приближении корневой коллайдер выключен, иначе он перехватывает
            // клики по крутилке и ползунку. Снаружи он снова нужен для зума.
            if (rootCollider != null) rootCollider.enabled = !active;
            if (knobDial != null) knobDial.SetInteractable(active);
            if (volumeSlider != null) volumeSlider.SetInteractable(active);
        }

        void OpenPanel()
        {
            SetControlsActive(true);
        }

        void ClosePanel()
        {
            SetControlsActive(false);
        }

        Slider BuildSlider(Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject("Ползунок", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            GameUI.Place((RectTransform)go.transform, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            var slider = go.GetComponent<Slider>();
            slider.minValue = 0f; slider.maxValue = 1f; slider.value = radio != null ? radio.volume : 0.6f;

            var bg = GameUI.MakePanel(go.transform, "Фон", new Color(0.22f, 0.25f, 0.3f, 1f));
            var bgr = (RectTransform)bg.transform;
            bgr.anchorMin = Vector2.zero; bgr.anchorMax = Vector2.one; bgr.offsetMin = new Vector2(0, 8); bgr.offsetMax = new Vector2(0, -8);
            bg.GetComponent<Image>().raycastTarget = false;

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            var fa = (RectTransform)fillArea.transform;
            fa.anchorMin = Vector2.zero; fa.anchorMax = Vector2.one; fa.offsetMin = new Vector2(0, 8); fa.offsetMax = new Vector2(0, -8);
            var fill = GameUI.MakePanel(fillArea.transform, "Fill", new Color(0.35f, 0.9f, 1f, 1f));
            var fr = (RectTransform)fill.transform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().raycastTarget = false;
            slider.fillRect = fr;

            var handle = GameUI.MakePanel(go.transform, "Handle", Color.white);
            var hr = (RectTransform)handle.transform;
            hr.anchorMin = new Vector2(0, 0.5f); hr.anchorMax = new Vector2(0, 0.5f);
            hr.sizeDelta = new Vector2(14, 30); hr.anchoredPosition = new Vector2(0, 0);
            slider.handleRect = hr;
            slider.targetGraphic = handle.GetComponent<Image>();
            return slider;
        }

        void Refresh()
        {
            if (radio == null) return;
            if (powerLabel != null) powerLabel.text = radio.Powered ? "Выключить" : "Включить";
            if (trackLabel != null)
                trackLabel.text = radio.tracks != null && radio.tracks.Length > 0
                    ? (radio.Powered ? "Играет: " : "Пауза: ") + $"трек {radio.TrackIndex + 1} / {radio.tracks.Length}"
                    : "Добавьте треки в Radio.tracks";
            // value ползунка не трогаем: игрок двигает его сам, иначе ползунок «отпрыгивает».
        }

        public void SetHudVisible(bool visible)
        {
            hudVisible = visible;
            if (!visible) SetControlsActive(false);
            if (!visible && panel != null) panel.SetActive(false);
        }

        void Update()
        {
            if (panel != null && panel.activeSelf)
            {
                Refresh();
                float scroll = ScrollDelta();
                if (Mathf.Abs(scroll) > 0.01f && radio != null)
                {
                    if (scroll > 0f) radio.NextTrack();
                    else radio.PrevTrack();
                    Refresh();
                }
            }
        }

        static float ScrollDelta()
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = UnityEngine.InputSystem.Mouse.current;
            return mouse != null ? mouse.scroll.ReadValue().y : 0f;
#else
            return Input.mouseScrollDelta.y;
#endif
        }
    }
}
