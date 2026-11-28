using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// откуда берутся наклейки: принтер (наклейка медленно выезжает из щели)
    /// или блокнот на 3-й день (наклейка «от руки» появляется на блокноте).
    /// </summary>
    public class StickerPrinter : MonoBehaviour
    {
        public Sticker stickerPrefab;
        [Tooltip("откуда выезжает наклейка. её синяя ось (Z) - направление выезда")]
        public Transform outlet;
        [Tooltip("насколько выезжает (м)")]
        public float ejectDistance = 0.07f;
        public float ejectTime = 0.9f;
        [Tooltip("наклейки «от руки» (блокнот)")]
        public bool handDrawn;
        public bool powered = true;
        [Tooltip("сколько ненаклеенных наклеек может лежать сразу (старые исчезают)")]
        public int maxLoose = 6;
        public AudioSource sound;

        readonly List<Sticker> loose = new List<Sticker>();
        bool busy;

        public bool Busy => busy;
        /// <summary>принтер начал печатать (звук).</summary>
        public static event System.Action<StickerPrinter> Printed;

        public bool Print(StampType type, Country country, DetailBrand brand, float weight)
        {
            var d = new LabelData { product = type == StampType.Contents ? GameText.DetailBrandName(brand) : "", country = country,
                                    grams = float.IsNaN(weight) ? 0 : Mathf.RoundToInt(weight * 1000f) };
            return Print(d);
        }

        /// <summary>напечатать наклейку. false - принтер занят или выключен.</summary>
        public bool Print(LabelData data)
        {
            if (!powered || stickerPrefab == null || outlet == null || busy) return false;
            loose.RemoveAll(s => s == null);
            while (loose.Count >= maxLoose) { if (loose[0] != null) Destroy(loose[0].gameObject); loose.RemoveAt(0); }

            var s = Instantiate(stickerPrefab, outlet.position, outlet.rotation);
            s.Setup(data);
            loose.Add(s);
            if (sound != null) sound.Play();
            Printed?.Invoke(this);
            StartCoroutine(Eject(s));
            return true;
        }

        IEnumerator Eject(Sticker s)
        {
            busy = true;
            var rb = s.GetComponent<Rigidbody>();
            var d = s.GetComponent<PostOffice.Controls.Draggable>();
            if (rb != null) rb.isKinematic = true;
            if (d != null) d.canBeDragged = false;

            Vector3 from = outlet.position, to = outlet.position + outlet.forward * ejectDistance;
            float t = 0f;
            while (t < 1f && s != null)
            {
                t += Time.deltaTime / Mathf.Max(0.05f, ejectTime);
                Vector3 p = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                s.transform.position = p;
                if (rb != null) rb.position = p;
                yield return null;
            }
            if (s != null)
            {
                if (rb != null) rb.isKinematic = false;
                if (d != null) d.canBeDragged = true;
            }
            busy = false;
        }

        /// <summary>убрать все ненаклеенные наклейки (вечером).</summary>
        public void ClearLoose()
        {
            foreach (var s in loose) if (s != null) Destroy(s.gameObject);
            loose.Clear();
        }
    }
}
