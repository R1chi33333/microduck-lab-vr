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
        /// used. Anything the scene, the game prefabs or another prefab still points at is kept, and so is the only
        /// prefab of a prop.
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

            // a prefab goes only when the scene uses another variant of the same prop instead (so a prop the scene keeps
            // as a plain object, such as the train cars, still has its prefab in the library)
            var cats = new[] { "Furniture", "Clutter" };
            var entries = LoadIndex().items.Where(e => cats.Contains(e.category)).ToList();
            var keptFamilies = new HashSet<string>(entries.Where(e => keep.Contains(e.prefab)).Select(e => e.category + "/" + e.family));
            var gone = entries.Where(e => !keep.Contains(e.prefab) && keptFamilies.Contains(e.category + "/" + e.family)).Select(e => e.prefab).ToList();
            foreach (var p in gone) AssetDatabase.DeleteAsset(p);

            // meshes that no prefab left and nothing in the scene uses any more
            var left = AssetDatabase.FindAssets("t:Prefab", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath);
            var used = new HashSet<string>(AssetDatabase.GetDependencies(roots.Concat(left).ToArray(), true));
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
