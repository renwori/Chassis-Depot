using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Радио в комнате: 3д-звук, одна физическая крутилка (влево - выключение,
    /// вправо - следующий трек), ползунок громкости и эквалайзер.
    /// Треки добавляются в массив tracks в инспекторе.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class Radio : MonoBehaviour
    {
        public AudioClip[] tracks;
        [Tooltip("какой силы удар переключает трек (импульс столкновения)")]
        public float hitImpulse = 1.2f;
        [Tooltip("не переключать чаще, чем раз в столько секунд")]
        public float minInterval = 0.4f;
        [Range(0f, 1f)] public float volume = 0.6f;
        [Tooltip("включать радио при старте смены")] public bool startPowered = false;
        public bool powered = false;

        [Header("управление")]
        public Transform topKnob;
        public Transform bottomKnob;
        public Transform[] eqBars;
        [Tooltip("ось локального масштаба полос эквалайзера: 0-X, 1-Y, 2-Z. У модельных Eq_Bar это Z.")]
        [Range(0, 2)] public int eqBarAxis = 1;

        public int TrackIndex { get; private set; }
        public bool IsPlaying => source != null && source.isPlaying;
        public bool Powered => powered;
        AudioSource source;
        float lastSwitch = -10f;
        float[] spectrum = new float[64];
        Vector3[] barBase;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 12f;
            source.volume = volume;
            powered = startPowered;
            CaptureBarBase();
        }

        /// <summary>
        /// RadioUI подключает модельные Eq_Bar_1..8 уже после Awake, поэтому
        /// базовые размеры полос нужно запоминать не только в Awake, но и при замене массива.
        /// </summary>
        public void SetEqBars(Transform[] bars)
        {
            SetEqBars(bars, eqBarAxis);
        }

        public void SetEqBars(Transform[] bars, int axis)
        {
            eqBars = bars;
            eqBarAxis = Mathf.Clamp(axis, 0, 2);
            CaptureBarBase();
        }

        void CaptureBarBase()
        {
            if (eqBars == null || eqBars.Length == 0) { barBase = null; return; }
            barBase = new Vector3[eqBars.Length];
            for (int i = 0; i < eqBars.Length; i++)
                if (eqBars[i] != null) barBase[i] = eqBars[i].localScale;
        }

        void EnsureBarBase()
        {
            if (eqBars == null) return;
            if (barBase == null || barBase.Length != eqBars.Length) CaptureBarBase();
        }

        void Start()
        {
            if (tracks != null && tracks.Length > 0) PlayTrack(0);
            ApplyPower();
        }

        void OnCollisionEnter(Collision c)
        {
            if (!powered) return;
            if (c.impulse.magnitude < hitImpulse || Time.time - lastSwitch < minInterval) return;
            NextTrack();
        }

        public void TogglePower()
        {
            powered = !powered;
            ApplyPower();
        }

        public void SetPower(bool on)
        {
            if (powered == on) return;
            powered = on;
            ApplyPower();
        }

        void ApplyPower()
        {
            if (source == null) return;
            if (!powered)
            {
                source.Pause();
            }
            else if (source.clip != null)
            {
                // После старта с выключенным радио клип уже назначен, но ещё ни разу
                // не играл: UnPause() в этом случае не запустит воспроизведение.
                if (source.isPlaying) { }
                else if (source.time > 0f) source.UnPause();
                else source.Play();
            }
            else if (tracks != null && tracks.Length > 0) PlayTrack(TrackIndex);
            if (topKnob != null) topKnob.localRotation = Quaternion.Euler(0f, 0f, powered ? -32f : 28f);
        }

        public void NextTrack() => PlayTrack(TrackIndex + 1);
        public void PrevTrack() => PlayTrack(TrackIndex - 1);

        public void PlayTrack(int i)
        {
            lastSwitch = Time.time;
            if (tracks == null || tracks.Length == 0) return;
            TrackIndex = ((i % tracks.Length) + tracks.Length) % tracks.Length;
            var clip = tracks[TrackIndex];
            if (clip == null) { source.Stop(); return; }
            source.clip = clip;
            if (powered) source.Play();
        }

        public void SetVolume(float v)
        {
            volume = Mathf.Clamp01(v);
            if (source != null) source.volume = volume;
        }

        public void SetMuted(bool muted)
        {
            if (source != null) source.mute = muted;
        }

        void Update()
        {
            if (eqBars == null || eqBars.Length == 0) return;
            EnsureBarBase();
            if (source != null && source.isPlaying)
            {
                source.GetSpectrumData(spectrum, 0, FFTWindow.Blackman);
            }
            int axis = Mathf.Clamp(eqBarAxis, 0, 2);
            float t = Time.unscaledTime;
            for (int i = 0; i < eqBars.Length; i++)
            {
                if (eqBars[i] == null || barBase == null || i >= barBase.Length) continue;
                float level;
                if (source != null && source.isPlaying)
                {
                    int bin = Mathf.Clamp(1 + i * 3, 0, spectrum.Length - 1);
                    // sqrt делает тихие высокие частоты заметными, иначе полосы
                    // стоят в минимуме почти на всей композиции.
                    level = Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, spectrum[bin]) * 320f));
                    if (level < 0.08f)
                        level = 0.08f + 0.05f * Mathf.Abs(Mathf.Sin(t * 2.2f + i));
                }
                else
                {
                    level = powered ? 0.06f + 0.04f * Mathf.Abs(Mathf.Sin(t * 2f + i)) : 0f;
                }
                var s = barBase[i];
                s[axis] = Mathf.Max(0.05f, barBase[i][axis] * (0.15f + level * 0.85f));
                eqBars[i].localScale = Vector3.Lerp(eqBars[i].localScale, s, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            }
        }
    }
}
