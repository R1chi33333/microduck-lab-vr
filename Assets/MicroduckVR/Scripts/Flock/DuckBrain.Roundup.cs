using MicroduckVR.Games;
using MicroduckVR.Player;
using UnityEngine;

namespace MicroduckVR.Flock
{
    public partial class DuckBrain
    {
        // ------------------------------------------------------------------ roundup: the flock shies from the players
        bool roundupParked; Vector3? herdGoal; float herdPause, herdT;

        /// <summary>During a roundup: a flock duck wanders slowly inside the fence and shies away from player ducks;
        /// a duck that is not in the flock sits the round out. Null when no round is on.</summary>
        (float v, float w)? Roundup(float dt)
        {
            if (!RoundupGame.Active)
            {
                if (roundupParked) { roundupParked = false; body.SitTarget = false; Pick(AiState.Idle); }
                herdGoal = null; herdPause = 0f;
                return null;
            }
            DropHeld(); body.LookAt.weight = 0f;
            bool inFlock = false;
            var flock = RoundupGame.Flock;
            for (int i = 0; i < flock.Count; i++) if (flock[i] == this) { inFlock = true; break; }
            if (!inFlock)
            {
                roundupParked = true; Mode(AiState.Sit); body.SitTarget = true;
                return (0f, 0f);
            }
            Mode(AiState.Herd); body.SitTarget = false;

            Vector3 c = RoundupGame.PondCentre, p = Pos;
            Vector3 fromC = Flat(p - c); float rc = fromC.magnitude, edge = RoundupGame.ArenaRadius;
            Vector3 outward = rc > 1e-4f ? fromC / rc : Vector3.forward;

            // shy away from every player duck within the flee radius, harder the closer it is
            Vector3 away = Vector3.zero; float fr = Mathf.Max(0.01f, RoundupGame.FleeRadius);
            for (int i = 0, n = PlayerTargets.Count; i < n; i++)
            {
                var pb = PlayerTargets.Get(i); if (pb == null) continue;
                var d = Flat(p - pb.Pos); float L = d.magnitude;
                if (L < fr && L > 1e-4f) away += d / L * (1f - L / fr);
            }
            if (away.sqrMagnitude > 1e-6f)
            {
                Vector3 dir = away.normalized;
                // near the fence, slide along it instead of running out of the field
                float o = Vector3.Dot(dir, outward);
                if (o > 0f) dir -= outward * o * Mathf.InverseLerp(edge * 0.8f, edge, rc);
                if (dir.sqrMagnitude < 1e-4f) dir = new Vector3(outward.z, 0f, -outward.x) * (index % 2 == 1 ? 1f : -1f);
                herdGoal = null; herdPause = 0f;
                float speed = Mathf.Lerp(RoundupGame.WanderSpeed, RoundupGame.FleeSpeed, Mathf.Clamp01(away.magnitude));
                return SteerAvoid(p + dir.normalized * 0.3f, speed, 0.01f);
            }

            // outside the fence: walk back in
            if (rc > edge) { herdGoal = null; return SteerAvoid(c + outward * edge * 0.7f, RoundupGame.WanderSpeed, 0.02f); }

            // otherwise graze: short slow walks to nearby spots inside the fence, with pauses between
            if (herdPause > 0f) { herdPause -= dt; return (0f, 0f); }
            herdT += dt;
            if (!herdGoal.HasValue || herdT > 6f)
            {
                float a = R(0f, Mathf.PI * 2f), r = R(0.1f, 0.35f);
                var g = p + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                var gc = Flat(g - c); if (gc.magnitude > edge * 0.85f) g = c + gc.normalized * edge * 0.85f;
                herdGoal = new Vector3(g.x, p.y, g.z); herdT = 0f;
            }
            if (Flat(herdGoal.Value - p).magnitude < 0.04f) { herdGoal = null; herdPause = R(1f, 3f); return (0f, 0f); }
            return SteerAvoid(herdGoal.Value, RoundupGame.WanderSpeed, 0.03f);
        }
    }
}
