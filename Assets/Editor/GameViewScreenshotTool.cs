#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PostOffice.EditorQA
{
    /// <summary>
    /// ВРЕМЕННЫЙ QA-инструмент. Снимает текущий Game View в Play Mode.
    /// Удалить: Assets/Editor/GameViewScreenshotTool.cs.
    /// </summary>
    public static class GameViewScreenshotTool
    {
        const string FolderName = "QA_Screenshots";

        public static string ScreenshotFolder =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", FolderName));

        /// <summary>
        /// Вызывается из меню, из консоли или через pipeline eval.
        /// Возвращает путь к файлу, который будет создан в конце кадра.
        /// </summary>
        public static string Request(string label = "manual")
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[GameViewScreenshot] Скриншот Game View доступен только в Play Mode.");
                return string.Empty;
            }

            Directory.CreateDirectory(ScreenshotFolder);
            string safeLabel = Sanitize(label);
            string fileName = "GameView_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + safeLabel + ".png";
            string path = Path.Combine(ScreenshotFolder, fileName);

            GameViewScreenshotRunner.GetOrCreate().Enqueue(path, safeLabel);
            return path;
        }

        [MenuItem("Tools/QA/Capture Game View %#F12")]
        static void CaptureMenu()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "Game View screenshot",
                    "Войдите в Play Mode, затем нажмите Tools/QA/Capture Game View (Ctrl+Shift+F12).",
                    "OK");
                return;
            }

            string path = Request("menu");
            if (!string.IsNullOrEmpty(path))
                Debug.Log("[GameViewScreenshot] Поставлен в очередь: " + path);
        }

        [MenuItem("Tools/QA/Open Screenshot Folder")]
        static void OpenFolder()
        {
            Directory.CreateDirectory(ScreenshotFolder);
            EditorUtility.RevealInFinder(ScreenshotFolder);
        }

        static string Sanitize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "shot";

            var sb = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                    sb.Append(c);
                else if (char.IsWhiteSpace(c))
                    sb.Append('_');
            }

            string result = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(result) ? "shot" : result;
        }
    }

    /// <summary>
    /// Ждёт конец кадра (когда Game View уже отрисован) и только потом
    /// просит Unity сохранить скриншот. Сам по себе в билд не попадает:
    /// файл лежит в Assets/Editor.
    /// </summary>
    internal sealed class GameViewScreenshotRunner : MonoBehaviour
    {
        static GameViewScreenshotRunner instance;

        readonly Queue<Shot> queue = new Queue<Shot>();
        bool running;

        struct Shot
        {
            public string path;
            public string label;

            public Shot(string path, string label)
            {
                this.path = path;
                this.label = label;
            }
        }

        public static GameViewScreenshotRunner GetOrCreate()
        {
            if (instance != null) return instance;

            var go = new GameObject("[GameViewScreenshotRunner]");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameViewScreenshotRunner>();
            return instance;
        }

        public void Enqueue(string path, string label)
        {
            queue.Enqueue(new Shot(path, label));
            if (!running) StartCoroutine(CaptureLoop());
        }

        IEnumerator CaptureLoop()
        {
            running = true;

            while (queue.Count > 0)
            {
                Shot shot = queue.Dequeue();

                // Ждём именно конец кадра: к этому моменту Game View уже
                // содержит актуальную картинку, включая UI.
                yield return new WaitForEndOfFrame();

                string error = null;
                try
                {
                    ScreenCapture.CaptureScreenshot(shot.path);
                }
                catch (Exception e)
                {
                    error = e.Message;
                }

                // CaptureScreenshot пишет файл не сразу, а после завершения кадра.
                float deadline = Time.realtimeSinceStartup + 3f;
                while (string.IsNullOrEmpty(error) && !File.Exists(shot.path) && Time.realtimeSinceStartup < deadline)
                    yield return null;

                yield return null;

                if (!File.Exists(shot.path))
                    error = error ?? "Файл не появился после CaptureScreenshot.";

                var meta = new StringBuilder();
                meta.AppendLine("label=" + shot.label);
                meta.AppendLine("path=" + shot.path);
                meta.AppendLine("utc=" + DateTime.UtcNow.ToString("O"));
                meta.AppendLine("screen=" + Screen.width + "x" + Screen.height);
                meta.AppendLine("playMode=" + EditorApplication.isPlaying);
                meta.AppendLine("scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);
                if (!string.IsNullOrEmpty(error)) meta.AppendLine("error=" + error);
                try { File.WriteAllText(shot.path + ".txt", meta.ToString(), Encoding.UTF8); }
                catch (Exception e) { Debug.LogWarning("[GameViewScreenshot] Не удалось записать .txt: " + e.Message); }

                if (string.IsNullOrEmpty(error))
                    Debug.Log("[GameViewScreenshot] Сохранён: " + shot.path);
                else
                    Debug.LogError("[GameViewScreenshot] " + error);
            }

            running = false;
        }
    }
}
#endif
