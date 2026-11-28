using System;
using TMPro;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// оплата: на кнопочном терминале игрок сам набирает сумму и жмёт OK,
    /// потом клиент прикладывает голову к NFC-терминалу - «пик».
    /// клавиши - дочерние объекты _Key_0.._Key_9, _Key_00, _Key_Comma, _Key_Clear, _Key_Cancel, _Key_OK (с PressButton).
    /// </summary>
    public class PaymentTerminal : MonoBehaviour
    {
        public PressButton[] keys;
        public TextMeshPro keypadScreen;
        public TextMeshPro nfcScreen;
        [Tooltip("точка над NFC-терминалом, куда клиент прикладывает голову")]
        public Transform nfcPoint;
        public AudioSource sound;
        public bool powered = true;
        public int maxDigits = 6;

        /// <summary>сейчас ждём, пока игрок наберёт сумму.</summary>
        public bool IsWaiting { get; private set; }
        public event Action<int> Submitted;

        string entered = "";
        AudioClip beep;

        void Start()
        {
            foreach (var k in keys)
            {
                if (k == null) continue;
                string id = k.name.Replace("_Key_", "");
                k.Pressed += () => Press(id);
            }
            SetPowered(powered);
        }

        public void SetPowered(bool on)
        {
            powered = on;
            foreach (var k in keys) if (k != null) k.SetInteractable(on);
            if (!on) { IsWaiting = false; entered = ""; }
            Show(on ? "" : "", on ? "" : "");
        }

        /// <summary>начать ввод суммы.</summary>
        public void Begin()
        {
            if (!powered) return;
            IsWaiting = true;
            entered = "";
            Refresh();
            if (nfcScreen != null) nfcScreen.text = "ОЖИДАНИЕ";
        }

        public void Stop()
        {
            IsWaiting = false;
            entered = "";
            Show("", "");
        }

        public void Show(string keypad, string nfc)
        {
            if (keypadScreen != null) keypadScreen.text = keypad;
            if (nfcScreen != null) nfcScreen.text = nfc;
        }

        void Press(string id)
        {
            if (!powered) return;
            Click();
            if (!IsWaiting) return;
            switch (id)
            {
                case "OK":
                    if (entered.Length == 0) return;
                    IsWaiting = false;
                    int.TryParse(entered, out int sum);
                    if (keypadScreen != null) keypadScreen.text = GameText.Rub(sum) + "\n<size=60%>приложите карту</size>";
                    if (nfcScreen != null) nfcScreen.text = "ПРИЛОЖИТЕ";
                    Submitted?.Invoke(sum);
                    return;
                case "Clear":
                    if (entered.Length > 0) entered = entered.Substring(0, entered.Length - 1);
                    break;
                case "Cancel":
                    entered = "";
                    break;
                case "Comma":
                    return; // копеек нет
                case "00":
                    if (entered.Length > 0 && entered.Length + 2 <= maxDigits) entered += "00";
                    break;
                default:
                    if (id.Length == 1 && char.IsDigit(id[0]) && entered.Length < maxDigits && !(entered.Length == 0 && id == "0"))
                        entered += id;
                    break;
            }
            Refresh();
        }

        void Refresh()
        {
            if (keypadScreen == null) return;
            keypadScreen.text = entered.Length == 0
                ? "<size=60%>введите сумму</size>\n0 руб."
                : "<size=60%>сумма</size>\n" + entered + " руб.";
        }

        /// <summary>оплата прошла: «пик» и надпись на NFC.</summary>
        public void Paid()
        {
            if (nfcScreen != null) nfcScreen.text = "ОПЛАЧЕНО";
            if (keypadScreen != null) keypadScreen.text = "<size=70%>оплата прошла</size>";
            PlayBeep(1760f, 0.18f, 0.35f);
        }

        void Click() => PlayBeep(1200f, 0.03f, 0.15f);

        void PlayBeep(float freq, float seconds, float volume)
        {
            if (sound == null) return;
            int rate = 44100, n = Mathf.Max(1, (int)(rate * seconds));
            var clip = AudioClip.Create("пик", n, 1, rate, false);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float env = Mathf.Min(1f, i / 200f) * Mathf.Min(1f, (n - i) / 400f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * i / rate) * env * 0.5f;
            }
            clip.SetData(data, 0);
            sound.PlayOneShot(clip, volume);
        }
    }
}
