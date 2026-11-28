using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// «родное место» товара: полка витрины или коробка посылки. туда товар возвращается,
    /// если коробку из трубы заменили новой.
    /// </summary>
    public class ItemHome : MonoBehaviour
    {
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        [Tooltip("если задано - товар возвращается в эту коробку")]
        public TapedBox box;

        public static ItemHome Set(GameObject go, TapedBox homeBox = null)
        {
            var h = go.GetComponent<ItemHome>();
            if (h == null) h = go.AddComponent<ItemHome>();
            h.position = go.transform.position;
            h.rotation = go.transform.rotation;
            h.box = homeBox;
            return h;
        }

        public void ReturnHome()
        {
            transform.SetParent(null, true);
            gameObject.SetActive(true);
            if (box != null) { box.PutInside(gameObject); return; }
            var rb = GetComponent<Rigidbody>();
            transform.SetPositionAndRotation(position, rotation);
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.position = position;
                rb.rotation = rotation;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
}
