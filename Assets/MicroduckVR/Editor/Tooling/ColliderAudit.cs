using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace MicroduckVR.EditorTools
{
    /// <summary>
    /// Checks the game's prefabs and the open scene for physics gaps: a Rigidbody with no collider under it (falls
    /// through the floor), a prefab with nothing to collide with, and colliders whose mesh is missing. Writes the report
    /// to Logs/collider_audit.txt.
    /// </summary>
    public static class ColliderAudit
    {
        [MenuItem("Microduck/Tools/Audit Colliders")]
        public static void Run()
        {
            var sb = new StringBuilder();
            int problems = 0;
            sb.AppendLine("== Prefabs under " + AssetExport.Root);
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { AssetExport.Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                problems += Check(go, path, sb, true);
            }
            sb.AppendLine("== Scene roots");
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true))
                    problems += CheckBody(rb, rb.gameObject.name, sb);
            int sceneCols = 0;
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                sceneCols += root.GetComponentsInChildren<Collider>(true).Length;
            sb.AppendLine("scene colliders: " + sceneCols);
            sb.Insert(0, "problems: " + problems + "\n");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/collider_audit.txt", sb.ToString());
            Debug.Log("[Microduck] collider audit: " + problems + " problems (Logs/collider_audit.txt)");
        }

        static int Check(GameObject go, string label, StringBuilder sb, bool listAll)
        {
            int p = 0;
            var cols = go.GetComponentsInChildren<Collider>(true);
            var bodies = go.GetComponentsInChildren<Rigidbody>(true);
            var renderers = go.GetComponentsInChildren<Renderer>(true).Length;
            foreach (var rb in bodies) p += CheckBody(rb, label + ":" + rb.name, sb);
            foreach (var c in cols)
                if (c is MeshCollider mc && mc.sharedMesh == null) { sb.AppendLine("  MISSING MESH  " + label + ":" + c.name); p++; }
            string flag = cols.Length == 0 && renderers > 0 ? "  NO COLLIDER" : "";
            if (listAll || flag != "") sb.AppendLine($"{label}  colliders={cols.Length} trig={Count(cols, true)} bodies={bodies.Length}{flag}");
            return p;
        }

        static int Count(Collider[] cols, bool trigger) { int n = 0; foreach (var c in cols) if (c.isTrigger == trigger) n++; return n; }

        static int CheckBody(Rigidbody rb, string label, StringBuilder sb)
        {
            if (rb.isKinematic) return 0;
            foreach (var c in rb.GetComponentsInChildren<Collider>(true))
                if (!c.isTrigger && c.attachedRigidbody == rb || (!c.isTrigger && c.GetComponentInParent<Rigidbody>(true) == rb)) return 0;
            sb.AppendLine("  BODY WITHOUT SOLID COLLIDER  " + label);
            return 1;
        }
    }
}
