using MicroduckVR.Core;
using UnityEditor;
using UnityEngine;

namespace MicroduckVR.EditorTools
{
    public static partial class AssetExport
    {
        // ================================================================== 5. Make Game Prefabs
        /// <summary>Where the runtime prefabs live (separate from the frozen showcase prefabs above).</summary>
        public const string GameRoot = Root + "/Game";
        public const string GamePrefabsAsset = "Assets/MicroduckVR/Resources/GamePrefabs.asset";

        /// <summary>
        /// Saves the objects the game spawns while it runs (flock duck, bag toys, mirror station, football, race gates,
        /// toy train, skates) as prefabs under Prefabs/Game and lists them in Resources/GamePrefabs, which the
        /// runtime code loads. Built by the same code the game uses, so a prefab matches what the code would build.
        /// </summary>
        [MenuItem("Microduck/Assets/Make Game Prefabs")]
        public static void MakeGamePrefabs()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Microduck] Make Game Prefabs: leave Play mode first"); return; }
            Reset();
            EnsureFolder(GameRoot);
            EnsureFolder("Assets/MicroduckVR/Resources");
            var gp = AssetDatabase.LoadAssetAtPath<GamePrefabs>(GamePrefabsAsset);
            if (gp == null) { gp = ScriptableObject.CreateInstance<GamePrefabs>(); AssetDatabase.CreateAsset(gp, GamePrefabsAsset); }
            int before = nPrefabs;
            MakeDuckGamePrefabs(gp);
            MakeToyGamePrefabs(gp);
            MakeGameplayPrefabs(gp);
            EditorUtility.SetDirty(gp);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            GamePrefabs.Forget();
            Debug.Log($"[Microduck] Make Game Prefabs: {nPrefabs - before} prefabs, {nMeshes} meshes, {nMaterials} materials, {nWarnings} warnings; " +
                      $"duck {(gp.flockDuck != null ? "yes" : "no")}, toys {gp.toys.Count}, mirror {(gp.mirrorStation != null ? "yes" : "no")}, " +
                      $"ball {(gp.footballBall != null ? "yes" : "no")}, race gate {(gp.raceGate != null ? "yes" : "no")}, train {(gp.toyTrain != null ? "yes" : "no")}, skates {(gp.skates != null ? "yes" : "no")}");
        }

        // Each part lives in its own file (AssetExport.Game.Ducks.cs, .Toys.cs, .Gameplay.cs).
        static partial void MakeDuckGamePrefabs(GamePrefabs gp);
        static partial void MakeToyGamePrefabs(GamePrefabs gp);
        static partial void MakeGameplayPrefabs(GamePrefabs gp);
    }
}
