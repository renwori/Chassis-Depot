using TMPro;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// клиент: имя, характер, внешность и реплики. реплики - шаблоны, в которые подставляется заказ:
    /// {country} - «Нордвик», {countryFrom} - «Нордвика», {contents} - «книги», {Contents} - «Книги»,
    /// {weight} - «около 1,5 кг», {weightExact} - «1,5 кг», {missing} - то, что клиент не назвал (для уточнения),
    /// {code} - код заказа, {codePartial} - начало кода.
    /// из каждого списка берётся случайная строка.
    /// </summary>
    [CreateAssetMenu(menuName = "Почта/Клиент", fileName = "Customer")]
    public class CustomerProfile : ScriptableObject
    {
        public string displayName = "Клиент";
        [TextArea(2, 4)] public string personality = "";

        [Header("внешность")]
        [Tooltip("Модель телефона из Assets/Phones_LowPoly.fbx. Если задана, используется как клиент.")]
        public GameObject modelPrefab;
        [Tooltip("Если в модели несколько вариантов (например Nafin.fbx), укажите имя нужного дочернего объекта. Пусто - вся модель.")]
        public string modelVariant;
        public Color bodyColor = new Color(0.3f, 0.3f, 0.35f);
        public Color phoneColor = new Color(0.15f, 0.15f, 0.18f);
        public Color screenColor = new Color(0.2f, 0.5f, 0.9f);
        [Tooltip("время от времени полыхает огнём (Пиксель)")]
        public bool catchesFire;
        [Tooltip("Показывать имя над телефоном")]
        public bool showNameLabel;

        [Header("оформление диалога")]
        public TMP_FontAsset dialogueFont;
        public Sprite dialoguePanel;
        [Tooltip("Внешняя капсула (например, серая у Самсунь)")]
        public Sprite dialogueOuterPanel;
        public Sprite dialogueChoice;
        [Tooltip("Панель правого варианта ответа")]
        public Sprite dialogueChoiceRight;
        public Sprite dialogueChoiceHover;
        public Sprite dialogueChoiceRightHover;
        public Sprite dialogueClose;
        [Tooltip("Фон кнопки закрытия диалога")]
        public Sprite dialogueClosePanel;
        public Sprite dialogueCloseHoverPanel;
        public Sprite dialogueNumberOne;
        public Sprite dialogueNumberTwo;
        public Sprite dialogueNumberBadge;
        public Color dialoguePanelTint = Color.white;
        public Color dialogueOuterTint = Color.white;
        public Color dialogueChoiceTint = Color.white;
        public Color dialogueClosePanelTint = Color.white;
        public Color dialogueCloseIconTint = Color.white;
        public Color dialogueNumberTint = Color.white;
        [Header("раскладка диалога")]
        public float dialogueWidth = 820f;
        public float dialogueOffsetX;
        public float dialogueY = 98f;
        public float dialogueSpeakerY = -10f;
        public float dialogueCloseSize;
        public float dialogueCloseWidth;
        public float dialogueCloseHeight;
        public float dialogueCloseGap = 8f;
        public float dialogueCloseOffsetX = -8f;
        public float dialogueCloseOffsetY = -8f;
        public float dialogueCloseScale = 1f;
        public bool dialogueCloseOutside;
        public float dialogueChoiceHeight = 64f;
        public float dialogueOuterPadding = 12f;
        public bool dialogueChoicesSpanOuter;
        public Color dialogueChoiceRightTint = Color.clear;
        public float dialogueScale = 1f;
        public bool dialogueCenterGroup = true;
        public float dialogueCloseIconScale = 0.62f;
        public bool dialogueCloseSpanRows;
        public string dialogueCloseText = "";
        public Color dialogueDisabledChoiceTint = Color.clear;
        public Color dialogueDisabledTextColor = Color.clear;
        public float dialogueChoiceFontSize = 20f;
        public bool dialogueOutline;
        public Color dialogueTextColor = Color.clear;
        public Color dialogueChoiceTextColor = Color.clear;

        [Header("характер")]
        [Tooltip("обычно не называет одну характеристику заказа - её нужно уточнить (йаФон)")]
        public bool omitsOneDetail;

        [Header("реплики")]
        [TextArea(1, 3)] public string[] greetings = { "Здравствуйте." };
        [Tooltip("полное описание посылки")]
        [TextArea(1, 3)] public string[] descriptions = { "Посылка из {countryFrom}, внутри {contents}, {weight}." };
        [Tooltip("описание без страны (если omitsOneDetail)")]
        [TextArea(1, 3)] public string[] descriptionsNoCountry = { "Внутри {contents}, {weight}." };
        [Tooltip("описание без содержимого")]
        [TextArea(1, 3)] public string[] descriptionsNoContents = { "Посылка из {countryFrom}, {weight}." };
        [Tooltip("описание без веса")]
        [TextArea(1, 3)] public string[] descriptionsNoWeight = { "Посылка из {countryFrom}, внутри {contents}." };
        [Tooltip("называет код заказа (дни со светом: данные заказа смотрят в компьютере). {code} - код")]
        [TextArea(1, 3)] public string[] codeLines = { "Мой код - {code}." };
        [Tooltip("называет код не полностью (если omitsOneDetail). {codePartial} - начало кода")]
        [TextArea(1, 3)] public string[] codeLinesPartial = { "Код... {codePartial}, дальше не помню." };
        [Tooltip("покупка с витрины. {product} - товар, {Product} - с большой буквы, {country}, {countryFrom}")]
        [TextArea(1, 3)] public string[] purchaseLines = { "Хочу купить: {product}, из {countryFrom}." };
        [Tooltip("перед оплатой картой")]
        [TextArea(1, 3)] public string[] payLines = { "Оплачу картой." };
        [Tooltip("ответ на уточнение. {missing} - недостающая часть")]
        [TextArea(1, 3)] public string[] clarifyAnswers = { "{missing}." };
        [Tooltip("реакция на «Сейчас проверю»")]
        public string[] waitReplies = { "Хорошо.", "Окей.", "Жду." };
        [Tooltip("реакция на «Ваша посылка ещё не пришла»")]
        [TextArea(1, 3)] public string[] recheckRequests = { "Можете проверить склад ещё раз, пожалуйста?" };
        [Tooltip("реакция на «Хорошо, сейчас посмотрю» (пересборка)")]
        public string[] repackThanks = { "Спасибо.", "Давайте." };
        [Tooltip("прощание, если всё хорошо")]
        [TextArea(1, 3)] public string[] farewells = { "Спасибо, до свидания." };
        [Tooltip("прощание, если что-то не так или посылку не дали")]
        [TextArea(1, 3)] public string[] angryFarewells = { "Жаль. До свидания." };

        public static string Pick(string[] list)
        {
            if (list == null || list.Length == 0) return "...";

            int valid = 0;
            for (int i = 0; i < list.Length; i++)
                if (!string.IsNullOrEmpty(list[i])) valid++;
            if (valid == 0) return "...";

            int pick = Random.Range(0, valid);
            for (int i = 0; i < list.Length; i++)
            {
                if (string.IsNullOrEmpty(list[i])) continue;
                if (pick-- == 0) return list[i];
            }
            return "...";
        }
    }
}
