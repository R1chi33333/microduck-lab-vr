using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MicroduckVR.EditorTools
{
    public static partial class AssetExport
    {
        /// <summary>
        /// Deletes house prefabs (Furniture, Clutter) that the House scene no longer uses, for example the old version of
        /// a prop after the builder changed it and Export Prefabs wrote a new variant, plus the meshes only those prefabs
        /// used. Anything the scene, the game prefabs or another prefab still points at is kept.
        /// </summary>
        [MenuItem("Microduck/Assets/Remove Unused House Prefabs")]
        public static void RemoveUnusedHousePrefabs()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Microduck] Remove Unused House Prefabs: leave Play mode first"); return; }
            var house = EnsureHouseScene();
            if (!house.IsValid()) return;
            AssetDatabase.SaveAssets();

            // everything the scene and the game prefabs need, nested prefabs and meshes included
            var roots = new List<string> { house.path };
            if (System.IO.File.Exists(GamePrefabsAsset)) roots.Add(GamePrefabsAsset);
            var keep = new HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true));

            var cats = new[] { "Furniture", "Clutter" };
            var gone = new List<string>();
            foreach (var c in cats)
                foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { $"{Root}/{c}" }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(g);
                    if (!keep.Contains(p)) gone.Add(p);
                }
            foreach (var p in gone) AssetDatabase.DeleteAsset(p);

            // meshes no kept prefab or scene uses any more
            var used = new HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true));
            int meshes = 0;
            foreach (var c in cats)
            {
                string dir = $"{MeshRoot}/{c}";
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                foreach (var g in AssetDatabase.FindAssets("t:Mesh", new[] { dir }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(g);
                    if (!used.Contains(p) && AssetDatabase.DeleteAsset(p)) meshes++;
                }
            }

            var index = LoadIndex();   // drops entries whose prefab file is gone
            SaveIndex(index);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Microduck] Remove Unused House Prefabs: deleted {gone.Count} prefabs and {meshes} meshes: " + string.Join(", ", gone.Select(System.IO.Path.GetFileNameWithoutExtension).Take(40)));
        }
    }
}
