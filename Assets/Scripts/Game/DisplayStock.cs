using System.Collections.Generic;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// витрина с товарами. Restock - заполнить всё заново, RefillMissing - вернуть на пустые места новые товары.
    /// </summary>
    public class DisplayStock : MonoBehaviour
    {
        [System.Serializable]
        public class Slot
        {
            public GameObject prefab;
            public Vector3 localPosition;
            public Quaternion localRotation = Quaternion.identity;
        }

        public List<Slot> slots = new List<Slot>();
        public bool fillOnStart = true;

        /// <summary>вызывается для каждого появившегося товара (задать страну, вес).</summary>
        public System.Action<GameObject> onSpawn;

        readonly Dictionary<Slot, GameObject> spawned = new Dictionary<Slot, GameObject>();

        void Start()
        {
            if (fillOnStart) Restock();
        }

        public void Restock()
        {
            foreach (var g in spawned.Values) if (g != null) Destroy(g);
            spawned.Clear();
            RefillMissing();
        }

        /// <summary>на места, откуда товар забрали (продан, удалён), кладём новый.</summary>
        public void RefillMissing()
        {
            foreach (var s in slots)
            {
                if (s.prefab == null) continue;
                if (spawned.TryGetValue(s, out var existing) && existing != null) continue;
                var g = Instantiate(s.prefab, transform.TransformPoint(s.localPosition), transform.rotation * s.localRotation);
                g.name = s.prefab.name;
                spawned[s] = g;
                onSpawn?.Invoke(g);
            }
        }

        /// <summary>товары, которые сейчас на витрине (или были взяты с неё и ещё существуют).</summary>
        public IEnumerable<GameObject> Items()
        {
            foreach (var g in spawned.Values) if (g != null) yield return g;
        }
    }
}
