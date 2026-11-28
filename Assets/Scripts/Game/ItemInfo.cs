using TMPro;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// описание предмета (товара): название, категория, страна-производитель и вес.
    /// у деталей телефона страна и вес свои у каждого экземпляра (Init).
    /// </summary>
    public class ItemInfo : MonoBehaviour
    {
        public string displayName = "Предмет";
        public ContentsCategory category = ContentsCategory.None;
        [Tooltip("Производитель характерной детали для маркировки «Содержимое»")]
        public DetailBrand detailBrand = DetailBrand.General;
        [Tooltip("None - общий предмет (бывает в посылках из любой страны)")]
        public Country country = Country.None;
        [Tooltip("обычный вес товара (г). у экземпляров он немного отличается")]
        public int baseGrams = 100;
        [Tooltip("этикетка «Made in …» (необязательно)")]
        public TextMeshPro madeInLabel;

        /// <summary>вес этого экземпляра (г).</summary>
        public int Grams => Mathf.RoundToInt(Mass * 1000f);

        /// <summary>масса из Rigidbody (или 0.5 кг, если его нет).</summary>
        public float Mass
        {
            get
            {
                var rb = GetComponent<Rigidbody>();
                return rb != null ? rb.mass : 0.5f;
            }
        }

        /// <summary>задать страну и вес экземпляра.</summary>
        public void Init(Country c, int grams)
        {
            country = c;
            var rb = GetComponent<Rigidbody>();
            if (rb != null) rb.mass = Mathf.Max(1, grams) / 1000f;
            // Текст страны на деталях больше не показываем: страна определяется
            // по справочнику и набору деталей.
            if (madeInLabel != null) madeInLabel.gameObject.SetActive(false);
        }

        /// <summary>случайная страна и вес (±12% от обычного).</summary>
        public void InitRandom()
        {
            var all = GameText.AllCountries;
            Init(all[Random.Range(0, all.Length)], Mathf.RoundToInt(baseGrams * Random.Range(0.88f, 1.12f)));
        }
    }
}
