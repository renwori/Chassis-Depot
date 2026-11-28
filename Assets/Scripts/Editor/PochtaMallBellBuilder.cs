using PostOffice.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PostOffice.EditorTools
{
    /// <summary>
    /// Tools → Почта → Добавить ТЦ и звонок в сцену: ставит в открытую сцену коридор торгового центра за окном
    /// (SM_MallCorridor) и звонок на полочке под окном (SM_ServiceBell + ServiceBell) по расстановке из _Location.blend.
    /// можно запускать повторно: старые копии заменяются.
    /// </summary>
    public static class PochtaMallBellBuilder
    {
        const string ModelsDir = "Assets/Pochta_Rossii/Assets/Models/";
        const string LocationPath = "Assets/Pochta_Rossii/_Location.blend";

        [MenuItem("Tools/Почта/Добавить ТЦ и звонок в сцену")]
        static void Build()
        {
            // запасные позиции (Unity), если _Location.blend не читается
            Vector3 mallPos = Vector3.zero, bellPos = new Vector3(1.15f, 1.03f, 2.81f);
            float mallYaw = 0f, bellYaw = 0f;
            var loc = AssetDatabase.LoadAssetAtPath<GameObject>(LocationPath);
            if (loc != null)
            {
                var inst = (GameObject)Object.Instantiate(loc);
                foreach (Transform t in inst.transform)
                {
                    if (t.name == "SM_MallCorridor") { mallPos = t.position; mallYaw = t.rotation.eulerAngles.y; }
                    if (t.name == "SM_ServiceBell") { bellPos = t.position; bellYaw = t.rotation.eulerAngles.y; }
                }
                Object.DestroyImmediate(inst);
            }

            var mall = Place("SM_MallCorridor", mallPos, mallYaw);
            var bell = Place("SM_ServiceBell", bellPos, bellYaw);
            if (mall != null)
            {
                foreach (var mf in mall.GetComponentsInChildren<MeshFilter>())
                    if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                GameObjectUtility.SetStaticEditorFlags(mall, StaticEditorFlags.BatchingStatic);
            }
            if (bell != null)
            {
                var bc = bell.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.031f, 0f);
                bc.size = new Vector3(0.09f, 0.062f, 0.09f);
                bell.AddComponent<ServiceBell>();
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("ТЦ и звонок добавлены в сцену");
        }

        static GameObject Place(string name, Vector3 pos, float yaw)
        {
            var old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + name + ".fbx");
            if (src == null) { Debug.LogError("нет " + ModelsDir + name + ".fbx"); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Undo.RegisterCreatedObjectUndo(go, "Добавить " + name);
            return go;
        }
    }
}
