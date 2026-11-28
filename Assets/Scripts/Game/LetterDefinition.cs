using System.Collections.Generic;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>Набор страниц одного письма/пачки писем.</summary>
    [CreateAssetMenu(menuName = "PostOffice/Letter Definition", fileName = "LetterDefinition")]
    public class LetterDefinition : ScriptableObject
    {
        public List<LetterContent> pages = new List<LetterContent>();
    }
}
