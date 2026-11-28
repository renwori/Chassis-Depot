using System.Collections.Generic;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// звуки игры, сгенерированные кодом (файлов нет): щелчки, стук коробок, скотч, нож, принтер, ставня, шаги...
    /// SoundFX.Play(SoundFX.Kind.Thud, позиция) - 3D-звук в точке; позиция null - звук «в голове» (интерфейс).
    /// </summary>
    public static class SoundFX
    {
        public enum Kind
        {
            UiClick,     // кнопки интерфейса и монитора
            Button,      // крупная кнопка в мире (окно, труба)
            KeyClick,    // клавиша
            Thud,        // коробка поставлена / упала
            Tok,         // мелкий предмет поставлен
            Pick,        // взяли предмет
            Whoosh,      // коробка летит из трубы
            Cut,         // нож режет скотч (короткий кусочек)
            Rip,         // скотч тянется / отрывается
            Flap,        // хлопок крышки коробки
            Printer,     // принтер печатает
            Paper,       // наклейку приклеили
            Beep,        // весы
            Shutter,     // ставня окна едет
            Step,        // шаг покупателя
            Mail,        // пришло письмо
            Good,        // заказ выдан верно
            Bad,         // штраф
        }

        public static float volume = 0.8f;
        const int Rate = 44100;
        static readonly Dictionary<Kind, AudioClip[]> cache = new Dictionary<Kind, AudioClip[]>();
        static AudioSource ui;
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static int poolNext;

        public static void Play(Kind kind, Vector3? position = null, float vol = 1f, float pitch = 1f)
        {
            var clips = Clips(kind);
            var clip = clips[Random.Range(0, clips.Length)];
            float v = volume * vol * BaseVolume(kind);
            if (position == null)
            {
                if (ui == null)
                {
                    var go = new GameObject("Звуки интерфейса");
                    Object.DontDestroyOnLoad(go);
                    ui = go.AddComponent<AudioSource>();
                    ui.playOnAwake = false;
                    ui.spatialBlend = 0f;
                }
                ui.pitch = pitch * Random.Range(0.97f, 1.03f);
                ui.PlayOneShot(clip, v);
                return;
            }
            var src = Source();
            src.transform.position = position.Value;
            src.pitch = pitch * Random.Range(0.94f, 1.06f);
            src.PlayOneShot(clip, v);
        }

        static AudioSource Source()
        {
            pool.RemoveAll(s => s == null);
            if (pool.Count < 12)
            {
                var go = new GameObject("3D-звук");
                Object.DontDestroyOnLoad(go);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.minDistance = 0.6f;
                s.maxDistance = 14f;
                s.rolloffMode = AudioRolloffMode.Linear;
                pool.Add(s);
                return s;
            }
            poolNext = (poolNext + 1) % pool.Count;
            return pool[poolNext];
        }

        static float BaseVolume(Kind k)
        {
            switch (k)
            {
                case Kind.Step: return 0.25f;
                case Kind.UiClick: return 0.35f;
                case Kind.KeyClick: return 0.4f;
                case Kind.Cut: return 0.45f;
                case Kind.Beep: return 0.35f;
                default: return 0.6f;
            }
        }

        // ---------- генерация ----------

        static AudioClip[] Clips(Kind k)
        {
            if (cache.TryGetValue(k, out var c)) return c;
            int variants = (k == Kind.Thud || k == Kind.Tok || k == Kind.Step || k == Kind.Cut || k == Kind.KeyClick || k == Kind.Rip) ? 3 : 1;
            c = new AudioClip[variants];
            for (int i = 0; i < variants; i++) c[i] = Make(k, i);
            cache[k] = c;
            return c;
        }

        static AudioClip Make(Kind k, int variant)
        {
            var rnd = new System.Random(1000 + (int)k * 17 + variant);
            float R() => (float)rnd.NextDouble() * 2f - 1f;
            float[] d;
            switch (k)
            {
                case Kind.UiClick:
                    d = Buf(0.04f);
                    for (int i = 0; i < d.Length; i++) { float t = T(i); d[i] = Mathf.Sin(2 * Mathf.PI * 1800 * t) * Env(t, 0.001f, 0.025f) * 0.5f + R() * Env(t, 0f, 0.004f) * 0.3f; }
                    break;
                case Kind.KeyClick:
                    d = Buf(0.05f);
                    for (int i = 0; i < d.Length; i++) { float t = T(i); d[i] = (R() * 0.6f + Mathf.Sin(2 * Mathf.PI * (2400 + variant * 300) * t) * 0.4f) * Env(t, 0f, 0.012f); }
                    break;
                case Kind.Button:
                    d = Buf(0.18f);
                    for (int i = 0; i < d.Length; i++) { float t = T(i); d[i] = (Mathf.Sin(2 * Mathf.PI * 160 * t) * 0.7f + R() * 0.3f) * Env(t, 0.002f, 0.05f) + Mathf.Sin(2 * Mathf.PI * 900 * t) * Env(t - 0.07f, 0.001f, 0.03f) * 0.3f; }
                    break;
                case Kind.Thud:
                    d = Buf(0.3f);
                    { float lp = 0f; for (int i = 0; i < d.Length; i++) { float t = T(i); lp += (R() - lp) * 0.08f; d[i] = (Mathf.Sin(2 * Mathf.PI * (85 + variant * 12) * t) * 0.8f + lp * 1.6f) * Env(t, 0.002f, 0.09f); } }
                    break;
                case Kind.Tok:
                    d = Buf(0.12f);
                    for (int i = 0; i < d.Length; i++) { float t = T(i); d[i] = (Mathf.Sin(2 * Mathf.PI * (620 + variant * 90) * t) * 0.6f + R() * 0.25f) * Env(t, 0.001f, 0.03f); }
                    break;
                case Kind.Pick:
                    d = Buf(0.18f);
                    { float lp = 0f; for (int i = 0; i < d.Length; i++) { float t = T(i); lp += (R() - lp) * 0.25f; d[i] = lp * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f)) * 0.5f; } }
                    break;
                case Kind.Whoosh:
                    d = Buf(0.55f);
                    { float lp = 0f; for (int i = 0; i < d.Length; i++) { float t = T(i); float a = Mathf.Clamp01(t / 0.55f); lp += (R() - lp) * (0.05f + 0.3f * a); d[i] = lp * Mathf.Sin(Mathf.PI * a) * 0.9f; } }
                    break;
                case Kind.Cut:
                    d = Buf(0.09f);
                    { float hp = 0f, prev = 0f; for (int i = 0; i < d.Length; i++) { float t = T(i); float n = R(); hp = 0.9f * (hp + n - prev); prev = n; d[i] = hp * Env(t, 0.005f, 0.05f) * (0.7f + 0.3f * Mathf.Sin(t * 900f)); } }
                    break;
                case Kind.Rip:
                    d = Buf(0.22f + variant * 0.05f);
                    { float lp = 0f; for (int i = 0; i < d.Length; i++) { float t = T(i); lp += (R() - lp) * 0.35f; float crackle = rnd.NextDouble() < 0.02 ? 1.8f : 1f; d[i] = lp * crackle * Env(t, 0.01f, 0.12f) * 0.9f; } }
                    break;
                case Kind.Flap:
                    d = Buf(0.2f);
                    { float lp = 0f; for (int i = 0; i < d.Length; i++) { float t = T(i); lp += (R() - lp) * 0.12f; d[i] = (lp * 1.4f + Mathf.Sin(2 * Mathf.PI * 140 * t) * 0.4f) * Env(t, 0.003f, 0.06f); } }
                    break;
                case Kind.Printer:
                    d = Buf(0.95f);
                    for (int i = 0; i < d.Length; i++)
                    {
                        float t = T(i);
                        float motor = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 110 * t)) * 0.25f + Mathf.Sin(2 * Mathf.PI * 220 * t) * 0.2f;
                        float steps = Mathf.Pow(Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 18 * t)), 8f) * R() * 0.4f;
                        d[i] = (motor + steps) * Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((0.95f - t) / 0.08f) * 0.6f;
                    }
                    break;
                case Kind.Paper:
                    d = Buf(0.16f);
                    { float lp = 0f; for (int i = 0; i < d.Length; i++) { float t = T(i); lp += (R() - lp) * 0.5f; d[i] = lp * Env(t, 0.002f, 0.06f) * 0.7f; } }
                    break;
                case Kind.Beep:
                    d = Buf(0.12f);
                    for (int i = 0; i < d.Length; i++) { float t = T(i); d[i] = Mathf.Sin(2 * Mathf.PI * 2600 * t) * Mathf.Clamp01(t / 0.004f) * Mathf.Clamp01((0.12f - t) / 0.01f) * 0.45f; }
                    break;
                case Kind.Shutter:
                    d = Buf(0.9f);
                    { float lp = 0f; for (int i = 0; i < d.Length; i++) { float t = T(i); lp += (R() - lp) * 0.15f; float slats = Mathf.Pow(Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 14 * t)), 16f); d[i] = (lp * 0.5f + slats * R() * 0.8f) * Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((0.9f - t) / 0.15f); } }
                    break;
                case Kind.Step:
                    d = Buf(0.12f);
                    { float lp = 0f; for (int i = 0; i < d.Length; i++) { float t = T(i); lp += (R() - lp) * 0.1f; d[i] = (lp * 1.2f + Mathf.Sin(2 * Mathf.PI * (110 + variant * 15) * t) * 0.5f) * Env(t, 0.002f, 0.035f); } }
                    break;
                case Kind.Mail:
                    d = Buf(0.5f);
                    for (int i = 0; i < d.Length; i++) { float t = T(i); d[i] = (Mathf.Sin(2 * Mathf.PI * 880 * t) * Env(t, 0.005f, 0.15f) + Mathf.Sin(2 * Mathf.PI * 1320 * t) * Env(t - 0.12f, 0.005f, 0.25f)) * 0.4f; }
                    break;
                case Kind.Good:
                    d = Buf(0.6f);
                    for (int i = 0; i < d.Length; i++) { float t = T(i); d[i] = (Mathf.Sin(2 * Mathf.PI * 660 * t) * Env(t, 0.005f, 0.12f) + Mathf.Sin(2 * Mathf.PI * 880 * t) * Env(t - 0.1f, 0.005f, 0.14f) + Mathf.Sin(2 * Mathf.PI * 1320 * t) * Env(t - 0.2f, 0.005f, 0.25f)) * 0.35f; }
                    break;
                default: // Bad
                    d = Buf(0.5f);
                    for (int i = 0; i < d.Length; i++) { float t = T(i); float f = t < 0.2f ? 220f : 165f; d[i] = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)) * 0.18f * Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((0.5f - t) / 0.05f); }
                    break;
            }
            var clip = AudioClip.Create(k.ToString(), d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        static float[] Buf(float seconds) => new float[Mathf.Max(1, (int)(Rate * seconds))];
        static float T(int i) => (float)i / Rate;

        /// <summary>огибающая: быстрая атака, экспоненциальное затухание (decay - время до ~1/e).</summary>
        static float Env(float t, float attack, float decay)
        {
            if (t < 0f) return 0f;
            float a = attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
            return a * Mathf.Exp(-t / Mathf.Max(1e-4f, decay));
        }
    }
}
