using MicroduckVR.Audio;
using MicroduckVR.Comic;
using MicroduckVR.Core;
using MicroduckVR.Duck;
using MicroduckVR.Flock;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MicroduckVR.EditorTools
{
    public static partial class AssetExport
    {
        // ------------------------------------------------------------------ game prefabs: the flock duck
        const string GameDuckDir = GameRoot + "/Ducks";
        const string FlockDuckPath = GameDuckDir + "/Flock Duck.prefab";

        /// <summary>
        /// The flock duck as FlockSpawner.Make builds it (DuckBody, DuckSetup with the rig and joint map, DuckBrain,
        /// DuckAudio), saved inactive: the rig is only built in DuckSetup.Awake, so the prefab holds no model, and
        /// nothing runs until the spawner has set the name, skin and seeds and switches it on.
        /// </summary>
        static partial void MakeDuckGamePrefabs(GamePrefabs gp)
        {
            var glb = AssetDatabase.LoadAssetAtPath<GameObject>(RigImporter.GlbPath);
            var map = AssetDatabase.LoadAssetAtPath<DuckJointMap>(RigImporter.JointMapPath);
            if (glb == null || map == null) Warn("duck rig or joint map missing (Microduck/Import Duck Rig); the flock duck takes them from the player's duck");
            EnsureFolder(GameDuckDir);

            // inactive before the first component goes on, so no Awake or OnEnable runs here (none of them run in edit
            // mode anyway: the duck scripts are not [ExecuteAlways] and have no OnValidate)
            var go = new GameObject("Flock Duck");
            go.SetActive(false);
            go.AddComponent<DuckBody>();
            var setup = go.AddComponent<DuckSetup>();
            setup.rigPrefab = glb; setup.jointMap = map; setup.skin = SkinIds.Cream;
            go.AddComponent<DuckBrain>();
            go.AddComponent<DuckAudio>();

            var saved = PrefabUtility.SaveAsPrefabAsset(go, FlockDuckPath, out bool ok);
            Object.DestroyImmediate(go);
            if (ok && saved != null)
            {
                written.Add(FlockDuckPath); nPrefabs++;
                gp.flockDuck = saved;
            }
            else Warn("could not save the flock duck prefab");
        }
    }
}
