using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Верхний обзор открытой коробки: камера стоит над центром коробки
    /// и показывает корпус, раскрытые клапаны и содержимое. Поза считается
    /// от реальных границ рендереров, поэтому работает для S/M/L.
    /// </summary>
    public static class BoxInteriorView
    {
        const string ViewObjectName = "BoxInteriorView";
        const float ViewFov = 55f;

        public static bool Enter(TapedBox box)
        {
            if (box == null || !box.IsCut) return false;

            Transform viewTransform = box.transform.Find(ViewObjectName);
            if (viewTransform == null)
            {
                var viewObject = new GameObject(ViewObjectName);
                viewTransform = viewObject.transform;
                viewTransform.SetParent(box.transform, false);
            }

            var zoom = viewTransform.GetComponent<ClickZoom>();
            if (zoom == null) zoom = viewTransform.gameObject.AddComponent<ClickZoom>();

            Bounds worldBounds = RendererBounds(box);
            Vector3 localCenter = box.transform.InverseTransformPoint(worldBounds.center);
            float horizontal = Mathf.Max(worldBounds.size.x, worldBounds.size.z, 0.12f);
            // Выше, чтобы в кадр попадала часть стола вокруг коробки:
            // можно складывать/перекладывать предметы, не выходя из просмотра.
            float distance = Mathf.Max(0.18f, horizontal * 1.35f);

            viewTransform.localPosition = localCenter + Vector3.up * distance;
            // Верхний вид, повёрнутый на 90 градусов вокруг вертикали.
            viewTransform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.right);

            zoom.cameraPose = viewTransform;
            zoom.fieldOfView = ViewFov;
            zoom.clickToEnter = false;
            zoom.displayName = "Просмотр коробки";
            // Плавный подход камеры к коробке; EnterInstant оставляем только
            // для технических/стартовых переходов.
            zoom.Enter();
            return true;
        }

        static Bounds RendererBounds(TapedBox box)
        {
            bool has = false;
            Bounds bounds = new Bounds(box.transform.position, Vector3.one * 0.1f);
            foreach (var renderer in box.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (!has) { bounds = renderer.bounds; has = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }
    }
}
