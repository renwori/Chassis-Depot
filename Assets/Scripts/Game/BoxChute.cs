using System.Collections;
using System.Collections.Generic;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// труба над рабочим столом: по кнопке из неё падает пустая открытая коробка (для пересборки посылки).
    /// </summary>
    public class BoxChute : MonoBehaviour
    {
        public PressButton button;
        [Tooltip("какие коробки падают (случайная из списка)")]
        public GameObject[] boxPrefabs;
        public Transform spawnPoint;
        [Tooltip("сколько пустых коробок из трубы может быть одновременно")]
        public int maxAlive = 2;
        public float cooldown = 1.5f;
        public AudioSource sound;

        readonly List<Parcel> alive = new List<Parcel>();
        float lastTime = -10f;

        void Start()
        {
            // Ссылка на кнопку могла потеряться при пересборке сцены.
            if (button == null) button = GetComponentInChildren<PressButton>(true);

            // Кнопка «Спавн коробок» может лежать отдельно от трубы.
            if (button == null)
            {
                foreach (var b in FindObjectsByType<PressButton>(FindObjectsInactive.Exclude))
                {
                    if (b == null) continue;
                    var parent = b.transform.parent;
                    if (b.name.Contains("RedButton") && parent != null && parent.name.Contains("Спавн"))
                    {
                        button = b;
                        break;
                    }
                }
            }

            if (button != null) button.Pressed += Drop;
        }

        public void Drop()
        {
            if (boxPrefabs == null || boxPrefabs.Length == 0)
            {
                var shift = FindAnyObjectByType<ShiftManager>();
                if (shift != null) boxPrefabs = shift.parcelPrefabs;
            }
            if (boxPrefabs == null || boxPrefabs.Length == 0) return;
            if (spawnPoint == null)
            {
                var sp = new GameObject("Точка выдачи коробки");
                sp.transform.SetParent(transform, false);
                sp.transform.localPosition = new Vector3(0f, 0.08f, 0.35f);
                spawnPoint = sp.transform;
            }
            if (Time.time - lastTime < cooldown) return;
            lastTime = Time.time;

            alive.RemoveAll(p => p == null || p.Delivered);
            while (alive.Count >= Mathf.Max(1, maxAlive))
            {
                var old = alive[0];
                alive.RemoveAt(0);
                Recycle(old);
            }

            var prefab = boxPrefabs[Random.Range(0, boxPrefabs.Length)];
            var go = Instantiate(prefab, spawnPoint.position, spawnPoint.rotation * Quaternion.Euler(0f, Random.Range(-10f, 10f), 0f));
            go.name = "Коробка из трубы";
            var p = go.GetComponent<Parcel>();
            if (p != null) { p.isSpare = true; alive.Add(p); }
            var box = go.GetComponent<TapedBox>();
            if (box != null)
            {
                box.spawnContentsOnStart = false;
                box.SetPendingContents(null);
                StartCoroutine(OpenNextFrame(box));
            }
            if (sound != null) sound.Play();
            BoxDropped?.Invoke(p);
        }

        /// <summary>коробку из трубы заменили новой.</summary>
        public static event System.Action<Parcel> BoxDropped;

        /// <summary>товары из коробки - на свои места, сама коробка исчезает.</summary>
        public static void Recycle(Parcel old)
        {
            if (old == null) return;
            var box = old.Box;
            var drag = FindAnyObjectByType<DragController>();
            if (drag != null && drag.Held == old.GetComponent<Draggable>()) drag.CancelHold();
            foreach (var go in box.CurrentContents())
            {
                if (go == null || !go.scene.IsValid()) continue; // префаб, а не предмет
                var home = go.GetComponent<ItemHome>();
                if (home != null && home.box != box) home.ReturnHome();
                else Destroy(go);
            }
            Destroy(old.gameObject);
        }

        static IEnumerator OpenNextFrame(TapedBox box)
        {
            yield return null; // после Start коробки
            if (box != null) box.OpenInstantly();
        }
    }
}
