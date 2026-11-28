using UnityEngine;
using UnityEngine.Events;

namespace PostOffice.Controls
{
    /// <summary>
    /// механические весы с двумя чашами: на одну кладут посылку, на другую - гири.
    /// коромысло наклоняется в сторону более тяжёлой чаши; когда массы равны, стрелка стоит по центру.
    /// чаши - кинематические тела (едут вверх-вниз вместе с коромыслом и везут то, что на них лежит),
    /// над каждой - DropZone, по которой считается масса.
    /// </summary>
    public class BalanceScale : MonoBehaviour
    {
        [Header("части")]
        public DropZone leftZone;
        public DropZone rightZone;
        [Tooltip("чаши - кинематические Rigidbody")]
        public Rigidbody leftPan;
        public Rigidbody rightPan;
        [Tooltip("коромысло - поворачивается вокруг своей локальной оси Z")]
        public Transform beam;
        [Tooltip("стрелка (необязательно) - поворачивается вокруг локальной оси Z вместе с коромыслом")]
        public Transform pointer;

        [Header("поведение")]
        [Tooltip("расстояние от оси коромысла до точки опоры чаши (м)")]
        public float armLength = 0.45f;
        [Tooltip("максимальный наклон коромысла (градусы)")]
        public float maxAngle = 10f;
        [Tooltip("при какой разнице масс коромысло наклоняется полностью (кг)")]
        public float fullTiltDifference = 0.25f;
        [Tooltip("скорость наклона (градусы в секунду)")]
        public float tiltSpeed = 25f;
        [Tooltip("разница масс, при которой весы считаются уравновешенными (кг)")]
        public float balanceTolerance = 0.01f;

        [Header("события")]
        [Tooltip("весы уравновесились (с непустыми чашами)")]
        public UnityEvent onBalanced = new UnityEvent();

        /// <summary>масса на левой / правой чаше (кг).</summary>
        public float LeftMass { get; private set; }
        public float RightMass { get; private set; }
        /// <summary>чаши уравновешены и не пусты.</summary>
        public bool IsBalanced { get; private set; }
        /// <summary>текущий наклон коромысла: &gt;0 - левая чаша ниже.</summary>
        public float Angle => angle;

        float angle;
        Vector3 leftRestLocal, rightRestLocal;
        Quaternion leftRestRot, rightRestRot;
        Quaternion beamRestRot, pointerRestRot;

        void Awake()
        {
            if (leftPan != null) { leftRestLocal = transform.InverseTransformPoint(leftPan.position); leftRestRot = leftPan.rotation; }
            if (rightPan != null) { rightRestLocal = transform.InverseTransformPoint(rightPan.position); rightRestRot = rightPan.rotation; }
            if (beam != null) beamRestRot = beam.localRotation;
            if (pointer != null) pointerRestRot = pointer.localRotation;
        }

        static float SumMass(DropZone zone)
        {
            if (zone == null) return 0f;
            float sum = 0f;
            foreach (var d in zone.PlacedItems)
                if (d != null && d.isActiveAndEnabled && d.Body != null) sum += d.Body.mass;
            return sum;
        }

        void FixedUpdate()
        {
            LeftMass = SumMass(leftZone);
            RightMass = SumMass(rightZone);
            float diff = LeftMass - RightMass;

            float target = maxAngle * Mathf.Clamp(diff / Mathf.Max(1e-4f, fullTiltDifference), -1f, 1f);
            angle = Mathf.MoveTowards(angle, target, tiltSpeed * Time.fixedDeltaTime);

            // левая чаша тяжелее → коромысло поворачивается так, что левый конец опускается.
            Quaternion tilt = Quaternion.Euler(0f, 0f, angle);
            if (beam != null) beam.localRotation = beamRestRot * tilt;
            if (pointer != null) pointer.localRotation = pointerRestRot * tilt;

            float dy = armLength * Mathf.Sin(angle * Mathf.Deg2Rad);
            if (leftPan != null) leftPan.MovePosition(transform.TransformPoint(leftRestLocal + Vector3.down * dy));
            if (rightPan != null) rightPan.MovePosition(transform.TransformPoint(rightRestLocal + Vector3.up * dy));
            if (leftPan != null) leftPan.MoveRotation(leftRestRot);
            if (rightPan != null) rightPan.MoveRotation(rightRestRot);

            bool balanced = LeftMass > 0f && RightMass > 0f && Mathf.Abs(diff) <= balanceTolerance;
            if (balanced && !IsBalanced) onBalanced.Invoke();
            IsBalanced = balanced;

            // уравновесили посылку гирями - запоминаем её вес (масса на другой чаше).
            if (balanced)
            {
                var pl = FindParcel(leftZone);
                var pr = FindParcel(rightZone);
                if (pl != null && pr == null) { pl.SetMeasuredWeight(RightMass); PostOffice.Game.WeightLog.Record(RightMass); }
                else if (pr != null && pl == null) { pr.SetMeasuredWeight(LeftMass); PostOffice.Game.WeightLog.Record(LeftMass); }
            }
        }

        static PostOffice.Game.Parcel FindParcel(DropZone zone)
        {
            if (zone == null) return null;
            foreach (var d in zone.PlacedItems)
            {
                if (d == null) continue;
                var p = d.GetComponent<PostOffice.Game.Parcel>();
                if (p != null) return p;
            }
            return null;
        }
    }
}
