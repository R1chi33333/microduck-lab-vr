using System;
using MicroduckVR.Core;
using MicroduckVR.Custom;
using MicroduckVR.Duck;
using MicroduckVR.Games;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MicroduckVR.EditorTools
{
    public static partial class AssetExport
    {
        // ------------------------------------------------------------------ gameplay objects
        /// <summary>Where the gameplay prefabs go, under Prefabs/ (their meshes and materials go under Meshes/ and Materials/).</summary>
        const string GameplayCategory = "Game/Gameplay";

        /// <summary>
        /// The fixed geometry of the mirror station, the race gates, the next-gate pointer and the skates, built by the
        /// game's own builders, saved with their meshes and materials. What only exists while the game runs (the
        /// mirror's render texture, the boards, the gates' places and colours, smoke puffs) stays in code. The football
        /// and the toy train are house props and keep their slots empty.
        /// </summary>
        static partial void MakeGameplayPrefabs(GamePrefabs gp)
        {
            EnsureFolder($"{Root}/{GameplayCategory}");
            EnsureFolder($"{MeshRoot}/{GameplayCategory}");
            var temp = OpenTemp();
            try
            {
                gp.mirrorStation = MakeGameplayPrefab(temp.root, "Mirror station", MirrorStation.BuildBody);
                gp.raceGate = MakeGameplayPrefab(temp.root, "Race gates", root =>
                {
                    for (int i = 0; i < RaceGame.GateCount; i++)
                    {
                        var g = new GameObject(RaceGame.GateName(i)).transform; g.SetParent(root, false);
                        RaceGame.BuildGate(g, i, null);      // the game puts the HUD's font on the numbers
                    }
                });
                gp.raceBeacon = MakeGameplayPrefab(temp.root, "Next gate pointer", RaceGame.BuildBeacon);
                gp.skates = MakeGameplayPrefab(temp.root, "Skates", root =>
                {
                    foreach (var n in new[] { SkatePair.LeftName, SkatePair.RightName })
                    {
                        var sk = SkatePair.Build(n, SkatePair.DeckHex, SkatePair.WheelHex);
                        sk.SetParent(root, false);
                        sk.gameObject.SetActive(false);      // hidden until attached, as the game keeps them
                    }
                });
                gp.footballBall = null;
                gp.toyTrain = null;
            }
            catch (Exception ex) { Debug.LogException(ex); Warn("Make Game Prefabs: gameplay objects stopped early: " + ex.Message); }
            finally { CloseTemp(temp); }
        }

        /// <summary>Builds one gameplay object under a fresh root, saves it and returns the saved prefab (null when it failed).</summary>
        static GameObject MakeGameplayPrefab(Transform parent, string file, Action<Transform> build)
        {
            var go = new GameObject(file);
            go.transform.SetParent(parent, false);
            try
            {
                build(go.transform);
                // text meshes are made by the text component when it wakes up: do not save them as assets
                foreach (var tmp in go.GetComponentsInChildren<TMPro.TMP_Text>(true))
                {
                    var mf = tmp.GetComponent<MeshFilter>();
                    if (mf != null) mf.sharedMesh = null;
                }
                Save(go, GameplayCategory, file, file, null);
            }
            finally { Object.DestroyImmediate(go); }
            var path = $"{Root}/{GameplayCategory}/{file}.prefab";
            var prefab = written.Contains(path) ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
            if (prefab == null) Warn("gameplay prefab not saved: " + path);
            return prefab;
        }
    }
}
