using System;
using System.Collections;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// настольный звонок для вызова персонала (модель SM_ServiceBell, кнопка - дочерний _Button).
    /// клик по звонку или вызов Ring() из кода (например, покупатель позвонил): кнопка нажимается,
    /// звучит «дзынь», вылетают нотки и кольца (через FXHooks). событие Rang - чтобы реагировать в игре.
    /// </summary>
    public class ServiceBell : MonoBehaviour, IClickable, IHoverTarget
    {
        [Tooltip("кнопка звонка (по умолчанию ищется дочерний _Button)")]
        public Transform button;
        public float pressDepth = 0.004f;
        public float cooldown = 0.35f;
        [Tooltip("можно ли звонить кликом игрока (звонок для покупателей - можно выключить)")]
        public bool playerCanRing = true;
        public AudioSource sound;
        [Range(0f, 1f)] public float volume = 0.5f;

        public static event Action<ServiceBell> Rang;
        public event Action OnRang;

        Vector3 buttonRest;
        float last = -10f;
        static AudioClip ding;

        void Awake()
        {
            if (button == null) button = transform.Find("_Button");
            if (button != null) buttonRest = button.localPosition;
            if (sound == null)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.spatialBlend = 0.8f;
                sound.maxDistance = 15f;
            }
            if (GetComponentInChildren<Collider>() == null)
            {
                var bc = gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.03f, 0f);
                bc.size = new Vector3(0.09f, 0.062f, 0.09f);
            }
        }

        public string HoverName => playerCanRing ? "Звонок" : null;
        public Transform HighlightRoot => null;
        public bool CanClick(Draggable held) => playerCanRing;
        public void OnClicked(RaycastHit hit) => Ring();

        /// <summary>позвонить.</summary>
        public void Ring()
        {
            if (Time.time - last < cooldown) return;
            last = Time.time;
            if (button != null) { StopAllCoroutines(); StartCoroutine(Press()); }
            if (sound != null) sound.PlayOneShot(Ding(), volume);
            try { Rang?.Invoke(this); }
            catch (Exception e) { Debug.LogWarning("ServiceBell: обработчик звонка упал: " + e.Message); }
            try { OnRang?.Invoke(); }
            catch (Exception e) { Debug.LogWarning("ServiceBell: OnRang упал: " + e.Message); }
        }

        IEnumerator Press()
        {
            Vector3 down = buttonRest + Vector3.down * pressDepth;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.05f) { button.localPosition = Vector3.Lerp(buttonRest, down, t); yield return null; }
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.12f) { button.localPosition = Vector3.Lerp(down, buttonRest, t); yield return null; }
            button.localPosition = buttonRest;
        }

        /// <summary>«дзынь»: несколько затухающих синусов, как у металлического колокольчика.</summary>
        static AudioClip Ding()
        {
            if (ding != null) return ding;
            int rate = 44100, n = (int)(rate * 1.4f);
            var data = new float[n];
            float[] f = { 2093f, 5240f, 7900f }, a = { 0.6f, 0.25f, 0.1f }, d = { 3f, 6f, 10f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate, s = 0f;
                for (int k = 0; k < f.Length; k++) s += a[k] * Mathf.Exp(-d[k] * t) * Mathf.Sin(2f * Mathf.PI * f[k] * t);
                data[i] = s * Mathf.Clamp01(t * 400f);
            }
            ding = AudioClip.Create("дзынь", n, 1, rate, false);
            ding.SetData(data, 0);
            return ding;
        }
    }
}
