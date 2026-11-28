using System.Collections.Generic;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Безопасная подготовка данных сцены: пустые/битые ссылки не должны
    /// приводить к NullReferenceException и разрушать состояние смены.
    /// </summary>
    public static class ContentValidation
    {
        /// <summary>Оставляет только элементы с ItemInfo. Пустые ссылки пропускает с предупреждением.</summary>
        public static GameObject[] SanitizeCatalog(GameObject[] source)
        {
            var result = new List<GameObject>();
            if (source == null)
            {
                Debug.LogWarning("[ContentValidation] itemCatalog не задан.");
                return result.ToArray();
            }

            for (int i = 0; i < source.Length; i++)
            {
                var go = source[i];
                if (go == null)
                {
                    Debug.LogWarning($"[ContentValidation] itemCatalog[{i}] = null, элемент пропущен.");
                    continue;
                }
                if (go.GetComponent<ItemInfo>() == null)
                {
                    Debug.LogWarning($"[ContentValidation] {go.name} не содержит ItemInfo, элемент пропущен.");
                    continue;
                }
                result.Add(go);
            }
            return result.ToArray();
        }

        /// <summary>Оставляет только префабы, из которых действительно можно собрать посылку.</summary>
        public static GameObject[] SanitizeParcelPrefabs(GameObject[] source)
        {
            var result = new List<GameObject>();
            if (source == null) return result.ToArray();

            for (int i = 0; i < source.Length; i++)
            {
                var go = source[i];
                if (go == null)
                {
                    Debug.LogWarning($"[ContentValidation] parcelPrefabs[{i}] = null, элемент пропущен.");
                    continue;
                }
                if (go.GetComponent<Parcel>() == null || go.GetComponent<TapedBox>() == null)
                {
                    Debug.LogWarning($"[ContentValidation] {go.name} не является префабом посылки (нужны Parcel и TapedBox), элемент пропущен.");
                    continue;
                }
                result.Add(go);
            }
            return result.ToArray();
        }

        /// <summary>Убирает null-ссылки из массива. Если массив не задан, возвращает пустой.</summary>
        public static T[] Sanitize<T>(T[] source, string field) where T : Object
        {
            if (source == null) return new T[0];

            var result = new List<T>();
            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] == null)
                {
                    Debug.LogWarning($"[ContentValidation] {field}[{i}] = null, элемент пропущен.");
                    continue;
                }
                result.Add(source[i]);
            }
            return result.ToArray();
        }
    }
}
