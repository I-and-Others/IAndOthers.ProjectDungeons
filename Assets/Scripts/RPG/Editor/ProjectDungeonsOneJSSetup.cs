using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Headless OneJS bootstrap: adds a JSRunner to a scene (if missing) and
    /// runs the same three steps as the "Initialize Project" inspector button:
    /// PopulateDefaultFiles -> EnsureProjectFolderAndAssets -> EnsureProjectSetup.
    /// The working directory (~/) is then scaffolded; run `npm install` and
    /// `npm run build` inside it.
    /// </summary>
    public static class ProjectDungeonsOneJSSetup
    {
        public const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        public const string TownScenePath = "Assets/Scenes/Town.unity";

        [MenuItem("Tools/Project Dungeons/Setup OneJS UI")]
        public static void SetupOneJS()
        {
            SetupOneJSForScene(SampleScenePath);
        }

        public static void SetupOneJSForTown()
        {
            SetupOneJSForScene(TownScenePath);
        }

        /// <summary>Scaffolds OneJS for any saved scene (headless-safe).</summary>
        public static void SetupOneJSForScene(string scenePath)
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogError($"[OneJS] Scene not found: {scenePath}");
                return;
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            var runnerGO = GameObject.Find("App");
            if (runnerGO == null)
            {
                runnerGO = new GameObject("App");
                Debug.Log($"[OneJS] Created 'App' GameObject for JSRunner in {scenePath}.");
            }

            var runner = runnerGO.GetComponent<JSRunner>();
            if (runner == null)
                runner = runnerGO.AddComponent<JSRunner>();

            runner.PopulateDefaultFiles();
            runner.EnsureProjectFolderAndAssets(true);
            runner.EnsureProjectSetup();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[OneJS] Scaffold complete for {scenePath}. Run 'npm install' + 'npm run build' in the ~/ working directory.");
        }
    }
}
