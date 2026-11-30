using MicroduckVR.World;
using UnityEditor;
using UnityEngine;

namespace MicroduckVR.EditorTools
{
    /// <summary>Play-mode check for soft props: knocks each one and logs how far it squashed and whether it sprang back.</summary>
    public static class SquishTest
    {
        static Squishy[] soft;
        static double t0;
        static float[] peak;

        [MenuItem("Microduck/Debug/Squish Test")]
        public static void Run()
        {
            if (!Application.isPlaying) { Debug.Log("[Microduck] SquishTest needs Play mode"); return; }
            soft = Object.FindObjectsByType<Squishy>(FindObjectsInactive.Exclude);
            peak = new float[soft.Length];
            foreach (var s in soft) s.Hit(Vector3.right, 2f);
            t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        static float Squash(Squishy s)
        {
            var p = s.transform.Find("squish");
            return p == null ? -1f : 1f - p.localScale.y;
        }

        static void Tick()
        {
            if (!Application.isPlaying) { EditorApplication.update -= Tick; return; }
            for (int i = 0; i < soft.Length; i++) if (soft[i] != null) peak[i] = Mathf.Max(peak[i], Squash(soft[i]));
            if (EditorApplication.timeSinceStartup - t0 < 2.5) return;
            EditorApplication.update -= Tick;
            int ok = 0;
            for (int i = 0; i < soft.Length; i++)
            {
                if (soft[i] == null) continue;
                float end = Squash(soft[i]);
                bool good = peak[i] > 0.03f && Mathf.Abs(end) < 0.01f;
                if (good) ok++;
                Debug.Log($"[Microduck] squish {soft[i].name}: peak {peak[i]:0.000} end {end:0.000} {(good ? "ok" : "FAIL")}");
            }
            Debug.Log($"[Microduck] squish test: {ok}/{soft.Length} sprang back");
        }
    }
}
