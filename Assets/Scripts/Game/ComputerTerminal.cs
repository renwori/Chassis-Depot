using TMPro;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// компьютер (или блокнот для наклеек от руки): клик по нему открывает окно ComputerUI.
    /// без света компьютер не работает - экран чёрный.
    /// </summary>
    public class ComputerTerminal : MonoBehaviour
    {
        [Tooltip("по чему кликать (экран монитора, блокнот)")]
        public PressButton clickTarget;
        public string windowTitle = "Терминал отделения";
        [Tooltip("есть вкладка «Заказы». у блокнота - нет")]
        public bool ordersTab = true;
        public StickerPrinter printer;
        public bool powered = true;

        [Header("экран (необязательно)")]
        public Renderer screen;
        public TextMeshPro screenText;
        public Color screenOn = new Color(0.12f, 0.3f, 0.55f);
        [TextArea] public string idleText = "ТЕРМИНАЛ\n<size=60%>нажмите, чтобы открыть</size>";

        MaterialPropertyBlock mpb;

        void Start()
        {
            if (clickTarget != null) clickTarget.Pressed += OnClick;
            SetPowered(powered);
        }

        void OnClick()
        {
            if (!powered) return;
            var ui = ComputerUI.Ensure();
            if (ui != null) ui.Open(windowTitle, printer, ordersTab);
        }

        public void SetPowered(bool on)
        {
            powered = on;
            if (printer != null) printer.powered = on;
            if (clickTarget != null) clickTarget.SetInteractable(on);
            if (screenText != null) screenText.text = on ? idleText : "";
            if (screen != null)
            {
                if (mpb == null) mpb = new MaterialPropertyBlock();
                Color c = on ? screenOn : new Color(0.02f, 0.02f, 0.03f);
                screen.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", c);
                mpb.SetColor("_Color", c);
                mpb.SetColor("_EmissionColor", on ? c * 0.8f : Color.black);
                screen.SetPropertyBlock(mpb);
            }
            if (!on && ComputerUI.Instance != null && ComputerUI.Instance.IsOpen) ComputerUI.Instance.Close();
        }
    }
}
