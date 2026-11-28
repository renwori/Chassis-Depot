using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>Добавляет интерактивность существующим дверцам сцены.</summary>
    public static class PostOfficeProps
    {
        public static void Setup()
        {
            // Почтовый ящик и шкаф должны оставаться закрытыми: не навешиваем
            // на их дверцы DragHinge/Draggable. Если компоненты остались в
            // сцене с прошлых правок — выключаем их.
            LockDoor(GameObject.Find("Mailbox_Door"));

            // У комода дверцы в FBX спрятаны внутри корпуса. Собираем видимые
            // створки, но корпусной коллайдер НЕ отключаем: он держит нож,
            // скотч и посылки на полке.
            CabinetDoors.Setup();
        }

        static void LockDoor(GameObject go)
        {
            if (go == null) return;
            foreach (var hinge in go.GetComponentsInChildren<DragHinge>(true)) hinge.enabled = false;
            foreach (var draggable in go.GetComponentsInChildren<Draggable>(true)) draggable.enabled = false;
        }

        static void SetupDoor(GameObject go, string label, Vector3 axis, float maxAngle,
            bool disableParentCollider = false)
        {
            if (go == null) return;
            if (go.GetComponent<DragHinge>() == null)
            {
                // Важно: CustomDrag кэшируется в Draggable.Awake.
                // Поэтому сначала добавляем DragHinge, только потом Draggable.
                var hinge = go.AddComponent<DragHinge>();
                hinge.axis = axis;
                hinge.maxAngle = maxAngle;

                var d = go.GetComponent<Draggable>();
                if (d == null) d = go.AddComponent<Draggable>();
                d.canBeDragged = true;
                d.keepUpright = false;
                d.allowTeleport = false;
                d.controlRotation = false;
                d.RefreshParts();
            }

            // Корпус трубы может перекрывать дверцу своим коллайдером. Для
            // комода этого делать нельзя — иначе предметы падают сквозь полку.
            if (disableParentCollider)
            {
                var parent = go.transform.parent;
                if (parent != null)
                {
                    var pc = parent.GetComponent<Collider>();
                    if (pc != null && parent.GetComponent<Draggable>() == null) pc.enabled = false;
                }
            }

            if (go.GetComponent<Collider>() == null)
            {
                var mf = go.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
                else
                {
                    go.AddComponent<BoxCollider>();
                }
            }

            if (go.GetComponent<HoverName>() == null)
                go.AddComponent<HoverName>().text = label;
        }
    }
}
