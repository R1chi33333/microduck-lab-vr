using System;
using System.Collections.Generic;
using MicroduckVR.Core;
using MicroduckVR.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MicroduckVR.EditorTools
{
    public static partial class AssetExport
    {
        // ------------------------------------------------------------------ bag toys
        const string GameToysCategory = "Game/Toys";
        const string GameToysPhysicsDir = GameRoot + "/Toys/Physics";

        /// <summary>
        /// One live prefab per bag toy, in catalogue order: Prefabs/Game/Toys/&lt;kind&gt;.prefab, built by
        /// ToyCatalog.BuildLive (the same code as ToyCatalog.Spawn) and kept exactly as built (rests on y = 0, front +z,
        /// no pivot or rotation fix). Meshes go to Meshes/Game/Toys (shared meshes are saved once), toon materials to
        /// Materials/Game/Toys and each toy's physics material to Prefabs/Game/Toys/Physics.
        /// </summary>
        static partial void MakeToyGamePrefabs(GamePrefabs gp)
        {
            gp.toys.Clear();
            EnsureFolder($"{Root}/{GameToysCategory}");
            EnsureFolder($"{MeshRoot}/{GameToysCategory}");
            EnsureFolder(GameToysPhysicsDir);
            var shared = new Dictionary<Mesh, Mesh>();
            foreach (var entry in ToyCatalog.All)
            {
                GameObject go = null;
                try
                {
                    go = ToyCatalog.BuildLive(entry.kind);
                    if (go == null) { Warn("game toy " + entry.kind + " did not build"); continue; }
                    go.name = entry.kind;                                   // the prefab root takes the file name anyway
                    PersistToyPhysics(go);
                    Save(go, GameToysCategory, entry.kind, entry.kind, shared);
                    string path = $"{Root}/{GameToysCategory}/{entry.kind}.prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null) { Warn("game toy prefab missing after save: " + path); continue; }
                    gp.toys.Add(new GamePrefabs.Toy { kind = entry.kind, prefab = prefab });
                }
                catch (Exception ex) { Debug.LogException(ex); Warn("game toy " + entry.kind + " failed: " + ex.Message); }
                finally { if (go != null) Object.DestroyImmediate(go); }
            }
        }

        /// <summary>The toy's physics material, made in code, saved under Prefabs/Game/Toys/Physics before the rest is saved.</summary>
        static void PersistToyPhysics(GameObject go)
        {
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
            {
                var pm = col.sharedMaterial;
                if (pm == null || AssetDatabase.Contains(pm)) continue;
                if (!savedMaterials.TryGetValue(pm, out var saved)) { saved = SaveCopy(pm, GameToysPhysicsDir, ".physicMaterial"); savedMaterials[pm] = saved; }
                col.sharedMaterial = (PhysicsMaterial)saved;
            }
        }
    }
}
