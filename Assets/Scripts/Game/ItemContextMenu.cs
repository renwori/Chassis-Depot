using System.Collections.Generic;
using PostOffice.Controls;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PostOffice.Game
{
    /// <summary>
    /// ПКМ по предмету без взятого в руку предмета: «Переместить» -> список точек интереса.
    /// Не мешает вращению предмета на ПКМ, пока он в руке.
    /// </summary>
    public class ItemContextMenu : MonoBehaviour
    {
        public Camera cam;
        public float maxDistance = 12f;
        public LayerMask mask = ~0;

        DragController drag;
        bool prevRight;

        void Awake()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null) cam = Camera.main;
            drag = GetComponent<DragController>();
            if (drag == null) drag = FindAnyObjectByType<DragController>();
        }

        void Update()
        {
            bool right = MouseInput.RightHeld;
            bool down = right && !prevRight;
            prevRight = right;
            if (!down) return;
            if (drag != null && drag.IsDragging) return;
            if (HudControls.Instance != null && HudControls.Instance.MenuOpen) return;
            if (GameUI.Instance != null && GameUI.Instance.PanelOpen) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            // ПКМ в приближении сначала выходит из него (ClickZoom), не открывая меню предмета
            if (ClickZoom.Active != null) return;
            // ПКМ во время разреза/заклеивания отменяет работу коробки, а не открывает меню
            if (TapedBox.Active != null) return;
            if (FindAnyObjectByType<MarkingStation>() is MarkingStation m && m.IsOpen) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            if (!Physics.Raycast(cam.ScreenPointToRay(MouseInput.Position), out var hit, maxDistance, mask, QueryTriggerInteraction.Ignore)) return;
            var item = hit.collider.GetComponentInParent<Draggable>();
            if (item == null) return;
            // клик мог попасть в крышку/деталь коробки - двигаем саму коробку
            while (item.partOf != null && item.partOf != item) item = item.partOf;
            if (!item.canBeDragged) return;
            // кнопки, ставню и инструменты с ограничением зоны нельзя телепортировать меню
            if (item.GetComponent<PressButton>() != null ||
                item.GetComponent<WindowShutter>() != null ||
                item.GetComponent<AreaLimit>() != null) return;

            var hud = HudControls.Instance;
            if (hud == null) return;

            var box = item.GetComponent<TapedBox>();
            if (box != null)
            {
                // У коробок нет drag-and-drop, но перенос между столами
                // остаётся через меню ПКМ.
                var choices = new List<GameUI.Choice>();
                if (box.IsCut)
                    choices.Add(new GameUI.Choice("Посмотреть", () => BoxInteriorView.Enter(box)));
                choices.Add(new GameUI.Choice("Переместить", () => ShowDestinations(item, hud)));
                choices.Add(new GameUI.Choice("Отмена", null));
                hud.ShowMenu(choices);
                return;
            }

            hud.ShowMenu(new List<GameUI.Choice>
            {
                new GameUI.Choice("Переместить", () => ShowDestinations(item, hud)),
                new GameUI.Choice("Отмена", null),
            });
        }

        void ShowDestinations(Draggable item, HudControls hud)
        {
            var choices = new List<GameUI.Choice>();
            foreach (var poi in PointOfInterest.All)
            {
                if (poi == null || !poi.isActiveAndEnabled) continue;
                var target = poi;
                choices.Add(new GameUI.Choice(target.displayName, () => PointOfInterest.MoveItem(item, target)));
            }
            if (choices.Count == 0)
            {
                GameUI.Instance?.ShowToast("Нет доступных точек перемещения", new Color(1f, 0.5f, 0.4f), 2f);
                return;
            }
            choices.Add(new GameUI.Choice("Отмена", null));
            hud.ShowMenu(choices);
        }
    }
}
