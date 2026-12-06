using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace A4Audio.EditorTools
{
    /// <summary>
    /// Finds and removes the FPS Microgame's built-in audio.
    /// Tools > A4 Audio > 1. Report old audio   (read-only, writes OldAudioReport.txt next to Assets/)
    /// Tools > A4 Audio > 2. Remove old audio   (clears every AudioClip reference in prefabs + open scenes)
    /// Skips anything in the A4Audio namespace and the Assets/A4Audio folder.
    /// Microgame code that plays clips mostly checks "if (clip)" first, so clearing the
    /// references silences it without breaking scripts.
    /// </summary>
    public static class OldAudioCleaner
    {
        const string OurFolder = "Assets/A4Audio";

        [MenuItem("Tools/A4 Audio/1. Report old audio")]
        static void Report() => Run(false);

        [MenuItem("Tools/A4 Audio/2. Remove old audio")]
        static void Remove()
        {
            if (!EditorUtility.DisplayDialog(
                    "Remove old audio",
                    "This clears every AudioClip reference in all prefabs under Assets/ (except Assets/A4Audio) " +
                    "and in the open scene(s).\n\nBack up your project first (copy the folder or commit to git).\n\nContinue?",
                    "Remove", "Cancel"))
                return;

            Run(true);
        }

        static void Run(bool clear)
        {
            var sb = new StringBuilder();
            int total = 0;

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int g = 0; g < guids.Length; g++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[g]);
                if (!path.EndsWith(".prefab") || path.StartsWith(OurFolder)) continue;

                EditorUtility.DisplayProgressBar("A4 Audio", path, (float)g / guids.Length);

                if (clear)
                {
                    GameObject root = PrefabUtility.LoadPrefabContents(path);
                    int n = Process(root, true, path, sb);
                    if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                    PrefabUtility.UnloadPrefabContents(root);
                    total += n;
                }
                else
                {
                    var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (root != null) total += Process(root, false, path, sb);
                }
            }
            EditorUtility.ClearProgressBar();

            for (int s = 0; s < EditorSceneManager.sceneCount; s++)
            {
                var scene = EditorSceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;

                int n = 0;
                foreach (var go in scene.GetRootGameObjects())
                    n += Process(go, clear, "Scene: " + scene.path, sb);

                if (clear && n > 0) EditorSceneManager.MarkSceneDirty(scene);
                total += n;
            }

            if (clear) AssetDatabase.SaveAssets();

            string reportPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "OldAudioReport.txt"));
            File.WriteAllText(reportPath, sb.ToString());

            Debug.Log($"[A4Audio] {(clear ? "Cleared" : "Found")} {total} AudioClip reference(s). " +
                      $"Full list: {reportPath}" + (clear ? "  -> Save the scene (Ctrl+S)." : ""));
        }

        static int Process(GameObject root, bool clear, string where, StringBuilder sb)
        {
            int n = 0;
            foreach (var comp in root.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) continue;   // missing script
                string ns = comp.GetType().Namespace;
                if (ns != null && ns.StartsWith("A4Audio")) continue;

                var so = new SerializedObject(comp);
                var it = so.GetIterator();
                bool changed = false;

                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (!(it.objectReferenceValue is AudioClip clip)) continue;

                    n++;
                    sb.AppendLine($"{where} :: {PathOf(comp.transform)} :: {comp.GetType().Name}.{it.propertyPath} = {clip.name}");

                    if (clear)
                    {
                        it.objectReferenceValue = null;
                        changed = true;
                    }
                }

                if (changed) so.ApplyModifiedProperties();
            }
            return n;
        }

        static string PathOf(Transform t)
        {
            string p = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                p = t.name + "/" + p;
            }
            return p;
        }
    }
}
