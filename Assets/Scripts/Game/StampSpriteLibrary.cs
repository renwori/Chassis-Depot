using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Спрайты штампов, которые должны появляться на коробке.
    /// </summary>
    [CreateAssetMenu(menuName = "Почта/Спрайты штампов", fileName = "StampSpriteLibrary")]
    public class StampSpriteLibrary : ScriptableObject
    {
        [Header("Страны")]
        public Sprite countryNordvik;
        public Sprite countrySolveira;
        public Sprite countryTamiran;

        [Header("Вес, 1..5 кг")]
        public Sprite[] weight = new Sprite[5];

        [Header("Содержимое")]
        public Sprite general;
        public Sprite yaFon;
        public Sprite samsun;
        public Sprite pihl;
        public Sprite nafin;

        public Sprite Get(StampType type, Country country, DetailBrand brand, float weightKg)
        {
            switch (type)
            {
                case StampType.Country:
                    if (country == Country.Nordvik) return countryNordvik;
                    if (country == Country.Solveira) return countrySolveira;
                    if (country == Country.Tamiran) return countryTamiran;
                    return null;
                case StampType.Weight:
                    int i = Mathf.Clamp(Mathf.RoundToInt(weightKg), 1, 5) - 1;
                    return weight != null && i >= 0 && i < weight.Length ? weight[i] : null;
                case StampType.Contents:
                    switch (brand)
                    {
                        case DetailBrand.YaFon: return yaFon;
                        case DetailBrand.Samsun: return samsun;
                        case DetailBrand.Pihl: return pihl;
                        case DetailBrand.Nafin: return nafin;
                        default: return general;
                    }
                default:
                    return null;
            }
        }
    }
}
