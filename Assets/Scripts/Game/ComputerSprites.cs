using System.Collections.Generic;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Набор спрайтов интерфейса компьютера. Лежит в Resources, чтобы игра находила его
    /// и в редакторе, и в собранном билде. Идентификатор - путь ассета без "Assets/" и ".png".
    /// </summary>
    public class ComputerSprites : ScriptableObject
    {
        [System.Serializable]
        public struct Entry
        {
            public string id;
            public Sprite sprite;
        }

        public Entry[] entries = new Entry[0];

        Dictionary<string, Sprite> map;

        public Sprite Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (map == null)
            {
                map = new Dictionary<string, Sprite>(entries.Length);
                foreach (var e in entries)
                {
                    if (e.sprite != null && !string.IsNullOrEmpty(e.id)) map[e.id] = e.sprite;
                }
            }
            return map.TryGetValue(id, out var sprite) ? sprite : null;
        }

        void OnEnable() => map = null;
    }
}
