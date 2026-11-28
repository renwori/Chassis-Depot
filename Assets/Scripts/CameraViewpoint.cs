using UnityEngine;

namespace PostOffice.Controls
{
    public enum ViewDirection { Left, Right, Up, Down }

    /// <summary>
    /// точка обзора («окно»): склад, стол, весы, окно выдачи, мусорка...
    /// камера встаёт ровно в позицию и поворот этого объекта.
    /// переходить можно только к соседям, указанным ниже.
    /// </summary>
    public class CameraViewpoint : MonoBehaviour
    {
        [Tooltip("название - просто для удобства")]
        public string displayName;

        [Header("соседи (пусто - в эту сторону перейти нельзя)")]
        public CameraViewpoint left;
        public CameraViewpoint right;
        public CameraViewpoint up;
        public CameraViewpoint down;

        [Header("камера в этой точке")]
        [Range(20f, 100f)] public float fieldOfView = 60f;

        [Tooltip("камера здесь не двигается: без покачивания, взгляда вверх-вниз и приближения (окно выдачи)")]
        public bool lockCamera;
        [Tooltip("насколько сильно камера тянется за мышью в этой точке (0 - стоит неподвижно)")]
        [Min(0f)] public float swayMultiplier = 1f;

        public CameraViewpoint GetNeighbor(ViewDirection dir)
        {
            switch (dir)
            {
                case ViewDirection.Left: return left;
                case ViewDirection.Right: return right;
                case ViewDirection.Up: return up;
                case ViewDirection.Down: return down;
            }
            return null;
        }

        /// <summary>
        /// пкм по компоненту → «связать соседей в обе стороны».
        /// если у этой точки справа стоит B, то у B слева станет эта точка, и т.д.
        /// </summary>
        [ContextMenu("связать соседей в обе стороны")]
        void LinkBothWays()
        {
            if (left != null) { RecordUndo(left); left.right = this; }
            if (right != null) { RecordUndo(right); right.left = this; }
            if (up != null) { RecordUndo(up); up.down = this; }
            if (down != null) { RecordUndo(down); down.up = this; }
        }

        static void RecordUndo(Object o)
        {
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(o, "Link viewpoints");
#endif
        }

        void OnDrawGizmos()
        {
            Matrix4x4 old = Gizmos.matrix;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawFrustum(Vector3.zero, fieldOfView, 0.6f, 0.05f, 16f / 9f);
            Gizmos.matrix = old;

            DrawLink(left, Color.yellow);
            DrawLink(right, Color.yellow);
            DrawLink(up, Color.green);
            DrawLink(down, Color.green);
        }

        void DrawLink(CameraViewpoint other, Color c)
        {
            if (other == null) return;
            Gizmos.color = c;
            Vector3 a = transform.position + transform.forward * 0.4f;
            Vector3 b = other.transform.position + other.transform.forward * 0.4f;
            Gizmos.DrawLine(a, b);
        }
    }
}
