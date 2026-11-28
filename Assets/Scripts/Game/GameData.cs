using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>страны, из которых приходят посылки. None - предмет общий (бывает везде).</summary>
    public enum Country { None, Nordvik, Solveira, Tamiran }

    /// <summary>что внутри посылки (маркировка «внутренности»).</summary>
    public enum ContentsCategory { None, Body, Power, Boards, Modules }

    /// <summary>производитель характерной детали для маркировки «Содержимое».</summary>
    public enum DetailBrand { General, YaFon, Samsun, Pihl, Nafin }

    /// <summary>виды штампов.</summary>
    public enum StampType { Weight, Country, Contents }

    /// <summary>все тексты, которые видит игрок, про страны и категории - в одном месте.</summary>
    public static class GameText
    {
        public static readonly Country[] AllCountries = { Country.Nordvik, Country.Solveira, Country.Tamiran };
        public static readonly ContentsCategory[] AllCategories =
            { ContentsCategory.Body, ContentsCategory.Power, ContentsCategory.Boards, ContentsCategory.Modules };
        public static readonly DetailBrand[] AllBrands =
            { DetailBrand.General, DetailBrand.YaFon, DetailBrand.Samsun, DetailBrand.Pihl, DetailBrand.Nafin };

        public static string CountryName(Country c)
        {
            switch (c)
            {
                case Country.Nordvik: return "Вольт-Кремния";
                case Country.Solveira: return "Фокалис";
                case Country.Tamiran: return "Люминея";
                default: return "?";
            }
        }

        /// <summary>как пишут на деталях: «Made in Nordvik».</summary>
        public static string CountryLatin(Country c)
        {
            switch (c)
            {
                case Country.Nordvik: return "Volt-Cremnia";
                case Country.Solveira: return "Focalis";
                case Country.Tamiran: return "Luminea";
                default: return "?";
            }
        }

        /// <summary>«из Нордвика», «из Сольвейры»...</summary>
        public static string CountryFrom(Country c)
        {
            switch (c)
            {
                case Country.Nordvik: return "Вольт-Кремнии";
                case Country.Solveira: return "Фокалиса";
                case Country.Tamiran: return "Люминеи";
                default: return "?";
            }
        }

        public static string CategoryName(ContentsCategory c)
        {
            switch (c)
            {
                case ContentsCategory.Body: return "Корпуса и стёкла";
                case ContentsCategory.Power: return "Аккумуляторы и зарядки";
                case ContentsCategory.Boards: return "Платы и модули";
                case ContentsCategory.Modules: return "Платы и модули";
                default: return "?";
            }
        }

        /// <summary>в середине фразы: «внутри книги».</summary>
        public static string CategoryLower(ContentsCategory c) => CategoryName(c).ToLowerInvariant();

        public static string DetailBrandName(DetailBrand b)
        {
            switch (b)
            {
                case DetailBrand.YaFon: return "йаФон";
                case DetailBrand.Samsun: return "Самсунь";
                case DetailBrand.Pihl: return "Пихель";
                case DetailBrand.Nafin: return "Нафин";
                default: return "Общее";
            }
        }

        public static string StampName(StampType t)
        {
            switch (t)
            {
                case StampType.Weight: return "Вес";
                case StampType.Country: return "Страна";
                default: return "Содержимое";
            }
        }

        static readonly System.Globalization.CultureInfo Ru = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");

        /// <summary>«1,45 кг».</summary>
        public static string Kg(float kg) => kg.ToString("0.##", Ru) + " кг";

        /// <summary>«около 1,5 кг» - как говорят клиенты (округление до 0,5).</summary>
        public static string KgApprox(float kg)
        {
            float r = Mathf.Max(0.5f, Mathf.Round(kg * 2f) / 2f);
            return "около " + Kg(r);
        }

        /// <summary>«350 руб.».</summary>
        public static string Rub(int r) => r.ToString("N0", Ru) + " руб.";

        public static Color StampInk(StampType t)
        {
            switch (t)
            {
                case StampType.Weight: return new Color(0.75f, 0.1f, 0.1f);
                case StampType.Country: return new Color(0.1f, 0.25f, 0.7f);
                default: return new Color(0.1f, 0.5f, 0.2f);
            }
        }
    }
}

namespace PostOffice.Game
{
    /// <summary>последнее взвешивание посылки на любых весах - его печатает наклейка веса.</summary>
    public static class WeightLog
    {
        /// <summary>вес (кг). NaN - ещё ничего не взвешивали.</summary>
        public static float Last { get; private set; } = float.NaN;
        public static event System.Action<float> Changed;

        public static void Record(float kg)
        {
            if (kg <= 0f || Mathf.Approximately(kg, Last)) return;
            Last = kg;
            Changed?.Invoke(kg);
        }

        public static void Clear() => Last = float.NaN;
    }
}

namespace PostOffice.Game
{
    /// <summary>данные на наклейке посылки: товар, страна, вес (г) и, у пришедших посылок, код заказа.</summary>
    [System.Serializable]
    public class LabelData
    {
        public string product;
        public Country country;
        public int grams;
        public string code;
        public bool productErased, countryErased, gramsErased;

        public bool Complete => !productErased && !countryErased && !gramsErased
                                && !string.IsNullOrEmpty(product) && country != Country.None && grams > 0;

        public LabelData Clone() => (LabelData)MemberwiseClone();

        const string Erased = "<color=#a59a8a>~~~~~~</color>";

        public string Text()
        {
            var sb = new System.Text.StringBuilder();
            if (!string.IsNullOrEmpty(code)) sb.Append("Заказ ").Append(code).Append('\n');
            sb.Append("Товар: ").Append(productErased ? Erased : product).Append('\n');
            sb.Append("Страна: ").Append(countryErased ? Erased : GameText.CountryName(country)).Append('\n');
            sb.Append("Вес: ").Append(gramsErased ? Erased : grams + " г");
            return sb.ToString();
        }
    }
}
