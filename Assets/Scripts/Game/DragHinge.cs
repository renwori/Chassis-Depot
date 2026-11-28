using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>Дверца/ящик, который открывается перетаскиванием мыши.</summary>
    public class DragHinge : MonoBehaviour, ICustomDrag
    {
        public Vector3 axis = Vector3.right;
        public float maxAngle = 95f;
        public float sensitivity = 0.65f;
        public bool invert;

        Quaternion rest;
        float angle;
        float lastY;

        void Awake() => rest = transform.localRotation;

        public void BeginCustomDrag(Ray ray)
        {
            lastY = MouseInput.Position.y;
        }

        public void UpdateCustomDrag(Ray ray)
        {
            float y = MouseInput.Position.y;
            float d = (y - lastY) * sensitivity * (invert ? -1f : 1f);
            angle = Mathf.Clamp(angle + d, -maxAngle, maxAngle);
            transform.localRotation = rest * Quaternion.AngleAxis(angle, axis.normalized);
            lastY = y;
        }

        public void EndCustomDrag() { }
    }
}
