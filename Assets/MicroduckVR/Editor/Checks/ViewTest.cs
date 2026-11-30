using MicroduckVR.Player;
using UnityEditor;
using UnityEngine;

namespace MicroduckVR.EditorTools
{
    /// <summary>
    /// Play-mode check for steering in the third-person view: the tutorial card is up, the right stick turns smoothly at
    /// the set speed, and turning your head neither turns the duck nor changes the way the left stick walks it.
    /// </summary>
    public static class ViewTest
    {
        static float t0, nextLog; static int f0; static int phase; static float yaw0, view0; static Vector3 pos0;
        static PlayerDuck P => PlayerDuck.Instance;

        [MenuItem("Microduck/Debug/View Test")]
        public static void Run()
        {
            if (!Application.isPlaying || P == null) { Debug.Log("[Microduck] ViewTest needs Play mode"); return; }
            Debug.Log("[Microduck] view test: tutorial card " + TutorialCoach.DebugTitle + ", turn mode " + P.turnMode + " " + P.smoothTurnDegPerSec + " deg/s");
            TutorialCoach.HideAll();
            if (!P.thirdPerson) P.SetThirdPerson(true);
            phase = 0; t0 = Time.time; f0 = Time.frameCount; nextLog = 0f; view0 = P.ViewYaw;
            PlayerDuck.DebugTurn = 1f;
            EditorApplication.update += Tick;
        }

        static float T => Time.time - t0;   // game time, so a slow editor frame rate doesn't skew it

        static void Tick()
        {
            if (!Application.isPlaying || P == null) { Done(); return; }
            if (phase == 0 && T >= nextLog) { Debug.Log($"[Microduck] view test t={T:F2} view {P.ViewYaw:F1} duck {P.Body.Yaw * Mathf.Rad2Deg:F1} third {P.thirdPerson}"); nextLog += 0.25f; }
            if (phase == 0 && T > 2f)
            {
                PlayerDuck.DebugTurn = null;
                Debug.Log($"[Microduck] view test: right stick held 2 s turned the view {Mathf.DeltaAngle(view0, P.ViewYaw):F0} deg ({Time.frameCount - f0} frames, timeScale {Time.timeScale}, captureDeltaTime {Time.captureDeltaTime})");
                phase = 4; t0 = Time.time;
            }
            else if (phase == 4 && T > 1f)          // let the eased turn come to a stop first
            {
                // look 70 degrees to the right with the head, stand still, then walk forward
                PlayerDuck.DebugHead = Quaternion.Euler(0f, 70f, 0f);
                yaw0 = P.Body.Yaw * Mathf.Rad2Deg; view0 = P.ViewYaw; phase = 1; t0 = Time.time;
            }
            else if (phase == 1 && T > 1.5f)
            {
                Debug.Log($"[Microduck] view test: head turned 70 deg, duck turned {Mathf.DeltaAngle(yaw0, P.Body.Yaw * Mathf.Rad2Deg):F1} deg (want ~0)");
                pos0 = P.Body.Pos; PlayerDuck.DebugMove = new Vector2(0f, 1f); phase = 2; t0 = Time.time;
            }
            else if (phase == 2 && T > 1.5f)
            {
                var d = P.Body.Pos - pos0; d.y = 0f;
                float walkDeg = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                Debug.Log($"[Microduck] view test: walked {d.magnitude:F2} m at {Mathf.DeltaAngle(view0, walkDeg):F0} deg from the view heading (want ~0, head was at 70)");
                Done();
            }
        }

        static void Done()
        {
            PlayerDuck.DebugTurn = null; PlayerDuck.DebugMove = null; PlayerDuck.DebugHead = null;
            EditorApplication.update -= Tick;
        }
    }
}
