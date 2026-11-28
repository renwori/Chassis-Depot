using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Сохраняет прежнее поведение рабочего стола: коробку в зоне стола можно взять или приблизиться
    /// и работать с инструментами (скотч, нож, весы).
    /// </summary>
    public class DeskBoxMenu : MonoBehaviour
    {
        public ClickZoom deskZoom;
        public Bounds deskArea = new Bounds(new Vector3(1.38f, 1.05f, -0.06f), new Vector3(0.55f, 0.6f, 1.05f));
        public DragController hand;

        void Start()
        {
            // Коробки и инструменты берутся обычным кликом в руку.
            // Меню с «Взаимодействовать» и физического drag-and-drop больше нет.
            DragController.BeforePickUp = null;
            DragController.UsePhysicsDrag = null;
        }

        void OnDestroy()
        {
            DragController.BeforePickUp = null;
            DragController.UsePhysicsDrag = null;
        }
    }
}
