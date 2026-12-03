#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

#if UNITY_2021_1_OR_NEWER
using UnityEditor.Search;
#endif

namespace KnotStudios
{
    public static class EditorUtil
    {
        [MenuItem("Knot Studios/Utilities/Fix Materials in Scene")]
        public static void FixSceneMaterials()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include);
            foreach (Renderer renderer in renderers)
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                        continue;

                    if (pipeline == null && materials[i].shader.name == "Universal Render Pipeline/Lit")
                        materials[i] = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
                    else if(pipeline != null && materials[i].shader.name == "Standard")
                        materials[i] = pipeline.defaultMaterial;

                    changed = true;
                }

                if (changed)
                {
                    Undo.RecordObject(renderer, "Fix Scene Materials");
                    renderer.sharedMaterials = materials;
                    EditorUtility.SetDirty(renderer);
                }
            }            
        }

        [MenuItem("Knot Studios/Utilities/Reload Current Scene")]
        public static void ReloadCurrentScene()
        {
            var activeScene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorSceneManager.OpenScene(activeScene.path);
        }

        [MenuItem("Knot Studios/Utilities/Reload All Active Scenes")]
        public static void ReloadAllActiveScenes()
        {
            int sceneCount = SceneManager.sceneCount;
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            for (int i = 0; i < sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                EditorSceneManager.OpenScene(scene.path);
            }
        }
    }
}
#endif