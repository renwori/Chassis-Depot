using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>Настенный выключатель слева от компьютера: клик по нему включает/выключает свет в комнате.</summary>
    public class RoomLightSwitch : MonoBehaviour, IClickable, IHoverTarget
    {
        public Transform lightsRoot;
        public string hoverText = "Выключатель света";

        Light[] lights;
        bool on = true;

        public string HoverName => hoverText;
        public Transform HighlightRoot => transform;
        public bool CanClick(Draggable held) => held == null;

        void Start()
        {
            if (lightsRoot == null)
            {
                var root = GameObject.Find("Свет");
                if (root != null) lightsRoot = root.transform;
            }
            if (lightsRoot != null) lights = lightsRoot.GetComponentsInChildren<Light>(true);

            // у модели переключателя может не быть коллайдера
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.GetComponent<Collider>() != null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.GetComponent<HoverName>() == null)
                    r.gameObject.AddComponent<HoverName>().text = hoverText;
        }

        public void OnClicked(RaycastHit hit) => Toggle();

        public void Toggle()
        {
            on = !on;
            if (lights != null)
                foreach (var l in lights)
                    if (l != null) l.enabled = on;
            GameUI.Instance?.ShowToast(on ? "Свет включён" : "Свет выключен",
                new Color(0.8f, 0.9f, 1f), 1.5f);
        }
    }
}
