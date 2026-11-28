using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// канцелярский нож. когда игрок несёт его в руке и касается скотча заклеенной коробки (TapedBox),
    /// запускается разрез: нож «встаёт на рельсы» вдоль скотча, а камера смотрит на коробку сверху.
    /// вешается на нож рядом с Draggable и Rigidbody.
    /// </summary>
    public class StationeryKnife : RailTool
    {
        [Header("геометрия ножа (локальные координаты, см. гизмо при выделении)")]
        [Tooltip("кончик лезвия - эта точка ведётся по скотчу")]
        public Vector3 tipLocal = new Vector3(7.7f, 0.2f, 0.25f);
        [Tooltip("направление от кончика лезвия к рукоятке")]
        public Vector3 tipToHandleLocal = Vector3.left;
        [Tooltip("нормаль к плоскости лезвия (тонкая ось ножа)")]
        public Vector3 bladeNormalLocal = Vector3.up;

        [Header("разрез")]
        [Tooltip("наклон ножа от вертикали во время разреза (градусы)")]
        [Range(0f, 85f)] public float cutTilt = 50f;
        [Tooltip("насколько кончик лезвия уходит в скотч (м)")]
        public float bladeDepth = 0.002f;

        [Header("фиксированная поза при разрезе")]
        [Tooltip("Если включено, нож при разрезе получает заданный мировой поворот, а не считается по шву.")]
        public bool overrideRailRotation;
        [Tooltip("Мировой поворот ножа при разрезе: X:180, Y:0, Z:-120.")]
        public Vector3 railEuler = new Vector3(180f, 0f, -120f);

        protected override void GetRailPose(Vector3 point, Vector3 dir, Vector3 up, float progressMeters,
                                            out Vector3 position, out Quaternion rotation)
        {
            float a = cutTilt * Mathf.Deg2Rad;
            Vector3 handleDir = (up * Mathf.Cos(a) - dir * Mathf.Sin(a)).normalized; // рукоятка - назад, против хода
            Vector3 bladeNormal = Vector3.Cross(up, dir).normalized;

            rotation = overrideRailRotation ? Quaternion.Euler(railEuler) : RotationFor(handleDir, bladeNormal);
            Vector3 tipWorld = point - up * bladeDepth;
            position = tipWorld - rotation * Vector3.Scale(tipLocal, transform.lossyScale);
        }

        protected override Quaternion GetRestRotation(Vector3 dir) => RotationFor(-dir, Vector3.up); // плашмя вдоль шва

        /// <summary>поворот, при котором рукоятка смотрит в handleDirWorld, а плоскость лезвия - поперёк bladeNormalWorld.</summary>
        Quaternion RotationFor(Vector3 handleDirWorld, Vector3 bladeNormalWorld)
        {
            return Quaternion.LookRotation(handleDirWorld, bladeNormalWorld)
                 * Quaternion.Inverse(Quaternion.LookRotation(tipToHandleLocal, bladeNormalLocal));
        }

        void OnDrawGizmosSelected()
        {
            Vector3 tip = transform.TransformPoint(tipLocal);
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(tip, 0.01f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(tip, tip + transform.TransformDirection(tipToHandleLocal).normalized * 0.15f);
        }
    }
}
