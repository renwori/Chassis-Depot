using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// поломка 3-го дня: отключается свет. основной свет тускнеет, загорается аварийная лампа,
    /// электронные весы не работают (остаются механические с гирями), окно открывается только руками,
    /// а маркировка рисуется «от руки».
    /// </summary>
    public class Blackout : MonoBehaviour
    {
        [Tooltip("основной свет, который гаснет")]
        public Light[] mainLights;
        [Range(0f, 1f)] public float dimFactor = 0.12f;
        [Tooltip("аварийная лампа (включается при отключении света)")]
        public Light emergencyLamp;
        public WeighingScale electronicScale;
        public WindowShutter shutter;
        [Tooltip("компьютер (без света не работает, принтер тоже)")]
        public ComputerTerminal computer;
        public PaymentTerminal paymentTerminal;
        [Tooltip("включаются, когда света нет (механические весы, блокнот для наклеек от руки)")]
        public GameObject[] showWhenDark;
        [Tooltip("прячутся, когда света нет (электронные весы)")]
        public GameObject[] hideWhenDark;

        public bool Active { get; private set; }

        float[] savedIntensity;
        Color savedAmbient;
        float savedAmbientIntensity;

        public void Set(bool on)
        {
            if (on == Active) return;
            if (on)
            {
                savedIntensity = new float[mainLights.Length];
                for (int i = 0; i < mainLights.Length; i++)
                    if (mainLights[i] != null) { savedIntensity[i] = mainLights[i].intensity; mainLights[i].intensity *= dimFactor; }
                savedAmbient = RenderSettings.ambientLight;
                savedAmbientIntensity = RenderSettings.ambientIntensity;
                RenderSettings.ambientLight = savedAmbient * dimFactor;
                RenderSettings.ambientIntensity = savedAmbientIntensity * dimFactor;
            }
            else if (savedIntensity != null)
            {
                for (int i = 0; i < mainLights.Length; i++)
                    if (mainLights[i] != null) mainLights[i].intensity = savedIntensity[i];
                RenderSettings.ambientLight = savedAmbient;
                RenderSettings.ambientIntensity = savedAmbientIntensity;
            }

            if (emergencyLamp != null) emergencyLamp.enabled = on;
            if (electronicScale != null) electronicScale.powered = !on;
            if (shutter != null) shutter.SetManual(on);
            StampTool.HandDrawn = on;
            if (computer != null) computer.SetPowered(!on);
            if (paymentTerminal != null) paymentTerminal.SetPowered(!on);
            if (showWhenDark != null) foreach (var g in showWhenDark) if (g != null) g.SetActive(on);
            if (hideWhenDark != null) foreach (var g in hideWhenDark) if (g != null) g.SetActive(!on);
            Active = on;
        }

        void OnDestroy()
        {
            if (Active) Set(false);
        }
    }
}
