using System;
using System.Collections.Generic;
using MicroduckVR.Comic;
using MicroduckVR.Core;
using MicroduckVR.Duck;
using MicroduckVR.Flock;
using MicroduckVR.Player;
using MicroduckVR.World;
using UnityEngine;

namespace MicroduckVR.Games
{
    /// <summary>
    /// Roundup: a herding game in the garden for one or two players. A small flock wanders inside a soft fence and
    /// shies away from player ducks; the players walk round them to keep every duck inside the pond ring for as much
    /// of the round as they can. The score is the share of the round with the whole flock in the ring.
    /// Playing together the host runs the round (the brains, the clock, the score) and the joining PC mirrors it.
    /// </summary>
    public class RoundupGame : MonoBehaviour
    {
        /// <summary>How many ducks take part in a round.</summary>
        public const int FlockSize = 7;

        // defaults of the tunables below (m, m/s)
        const float DefPondRadius = 0.35f, DefArenaRadius = 1.0f, DefFleeRadius = 0.35f;
        const float DefFleeSpeed = 0.8f * Gait.MaxSpeed, DefWanderSpeed = 0.3f * Gait.MaxSpeed, DefStartRadius = 1.05f;
        const float ScatterMin = 0.6f, ScatterMax = 0.95f;           // where the flock starts, from the centre (m)
        static readonly Vector3 DefCentre = new Vector3(1.4f, 0f, 5.5f);   // open lawn in the garden, clear of the puddle

        /// <summary>Centre of the pond ring (world, y = 0 plane). Tunable; used by the next round.</summary>
        public static Vector3 PondCentreSetting = DefCentre;
        /// <summary>A duck inside this radius of the centre counts as in (m). Tunable.</summary>
        public static float PondRadiusSetting = DefPondRadius;
        /// <summary>The soft fence: the flock turns back towards the centre near this radius (m). Tunable.</summary>
        public static float ArenaRadiusSetting = DefArenaRadius;
        /// <summary>A flock duck shies away from any player duck closer than this (m). Tunable.</summary>
        public static float FleeRadius = DefFleeRadius;
        /// <summary>Top speed of a duck shying away from a player (m/s). Tunable.</summary>
        public static float FleeSpeed = DefFleeSpeed;
        /// <summary>Speed of a flock duck wandering on its own (m/s). Tunable.</summary>
        public static float WanderSpeed = DefWanderSpeed;
        /// <summary>How far from the centre the players start, on opposite sides (m). Tunable.</summary>
        public static float StartSpotRadius = DefStartRadius;
        /// <summary>Pop the score as a big word when a round runs to the end.</summary>
        public static bool ShowScoreAtEnd = true;

        /// <summary>The game object, once made.</summary>
        public static RoundupGame Instance { get; private set; }
        /// <summary>A round is running (on both PCs when playing together).</summary>
        public static bool Active { get; private set; }
        /// <summary>Centre of the pond ring (world, y = 0 plane).</summary>
        public static Vector3 PondCentre => PondCentreSetting;
        /// <summary>Ducks count as in when inside this radius (m).</summary>
        public static float PondRadius => PondRadiusSetting;
        /// <summary>Soft fence the flock stays inside (m).</summary>
        public static float ArenaRadius => ArenaRadiusSetting;
        /// <summary>The ducks taking part, in the same order on both PCs (empty on a joining PC until all are matched).</summary>
        public static IReadOnlyList<DuckBrain> Flock => flock;
        /// <summary>Seconds since the round started.</summary>
        public static float Elapsed { get; private set; }
        /// <summary>Length of the round (s).</summary>
        public static float Duration { get; private set; }
        /// <summary>Seconds with every flock duck inside the pond ring.</summary>
        public static float ContainedSeconds { get; private set; }
        /// <summary>ContainedSeconds / Elapsed, 0..1.</summary>
        public static float Score => Elapsed > 1e-3f ? Mathf.Clamp01(ContainedSeconds / Elapsed) : 0f;
        /// <summary>Every flock duck is inside the pond ring right now.</summary>
        public static bool AllInside { get; private set; }
        /// <summary>The round shows its timer caption.</summary>
        public static bool TimerShown { get; private set; }
        /// <summary>The last round ran to its end (false when it was stopped early).</summary>
        public static bool LastRoundCompleted { get; private set; }

        /// <summary>A round started (fires on both PCs).</summary>
        public static event Action RoundStarted;
        /// <summary>A round ended, with its score (fires on both PCs, also when stopped early).</summary>
        public static event Action<float> RoundEnded;

        static readonly List<DuckBrain> flock = new List<DuckBrain>();
        static readonly List<DuckBrain> parked = new List<DuckBrain>();
        static readonly List<string> pendingNames = new List<string>();       // joining PC: the host's flock, matched by name
        static bool mirror;                                                    // this PC mirrors the host's round
        static int serial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null; Active = false; mirror = false; serial = 0;
            flock.Clear(); parked.Clear(); pendingNames.Clear();
            Elapsed = Duration = ContainedSeconds = 0f; AllInside = false; TimerShown = false; LastRoundCompleted = false;
            RoundStarted = null; RoundEnded = null;
            PondCentreSetting = DefCentre; PondRadiusSetting = DefPondRadius; ArenaRadiusSetting = DefArenaRadius;
            FleeRadius = DefFleeRadius; FleeSpeed = DefFleeSpeed; WanderSpeed = DefWanderSpeed; StartSpotRadius = DefStartRadius;
            ShowScoreAtEnd = true;
        }

        /// <summary>The game object, made on first use.</summary>
        public static RoundupGame Ensure()
        {
            if (Instance == null) Instance = new GameObject("Roundup game").AddComponent<RoundupGame>();
            return Instance;
        }

        /// <summary>Where a player starts: 0 = the host or a single player, 1 = the joining player. Opposite sides of the pond.</summary>
        public static Vector3 StartSpot(int playerSlot)
        {
            var c = PondCentre;
            return new Vector3(c.x + (playerSlot == 1 ? StartSpotRadius : -StartSpotRadius), c.y, c.z);
        }

        // ================================================================== host (or single player)
        /// <summary>Starts a round (host or single player; does nothing on a joining PC). Stops a race or a match first.</summary>
        public static void StartRound(float seconds, int seed, bool showTimer)
        {
            if (Coop.Joined) return;
            var g = Ensure();
            if (Active) StopRound();
            StopOtherGames();
            g.PickFlock(seed);
            Begin(seconds, showTimer, 0f);
        }

        /// <summary>Stops the round early (host or single player; does nothing on a joining PC).</summary>
        public static void StopRound()
        {
            if (Coop.Joined || !Active) return;
            End(false);
        }

        static void StopOtherGames()
        {
            if (RaceGame.Active) RaceGame.Instance.StopRace();
            if (FootballGame.Active) FootballGame.Instance.StopGame();
        }

        /// <summary>The first FlockSize ducks take part (missing ones are made); the others wait in the living room.</summary>
        void PickFlock(int seed)
        {
            flock.Clear(); parked.Clear(); pendingNames.Clear();
            var rng = new System.Random(seed);
            var pd = PlayerDuck.Instance; var src = pd != null ? pd.GetComponent<DuckSetup>() : null;
            string[] skins = { SkinIds.Cream, SkinIds.Lavender, SkinIds.Sky, SkinIds.Graphite };

            // scattered round the ring, apart from each other and from where the players start
            var placed = new List<Vector3>();
            for (int i = 0; i < FlockSize; i++)
            {
                Vector3 p = PondCentre;
                for (int k = 0; k < 30; k++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Lerp(ScatterMin, ScatterMax, (float)rng.NextDouble());
                    p = PondCentre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                    if (Clear(p, placed)) break;
                }
                placed.Add(p);
            }
            int have = DuckBrain.All.Count;
            for (int i = 0; i < have; i++) (i < FlockSize ? flock : parked).Add(DuckBrain.All[i]);
            for (int i = 0; i < flock.Count; i++) flock[i].Teleport(placed[i], (float)rng.NextDouble() * Mathf.PI * 2f);
            // missing ducks are made right on their spots (a new duck's brain is not set up until its first frame)
            for (int i = flock.Count; i < FlockSize && src != null && src.rigPrefab != null; i++)
            {
                serial++;
                var rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                var made = FlockSpawner.Make(src, "Duck R" + serial, placed[i] + Vector3.up * 0.02f, rot, skins[rng.Next(skins.Length)], seed + 31 * serial, DuckBrain.All.Count);
                if (made != null) flock.Add(made);
            }
            // the rest sit out the round well away from the garden
            var spots = HouseLayout.Spawns[RoomIds.Living];
            for (int i = 0; i < parked.Count; i++)
                parked[i].Teleport(spots[i % spots.Length] + new Vector3(0.22f * (i / spots.Length), 0f, 0f), 0f);
        }

        static bool Clear(Vector3 p, List<Vector3> others)
        {
            foreach (var o in others) if (Flat(o - p).magnitude < 0.2f) return false;
            for (int s = 0; s < 2; s++) if (Flat(StartSpot(s) - p).magnitude < 0.3f) return false;
            return true;
        }

        // ================================================================== joining PC (called by the network session)
        /// <summary>Joining PC: the host started a round (or one was running when this PC joined).</summary>
        public static void MirrorStart(float seconds, bool showTimer, float elapsed, Vector3 centre, float pondRadius, float arenaRadius, IList<string> names)
        {
            Ensure();
            StopOtherGames();
            PondCentreSetting = centre; PondRadiusSetting = pondRadius; ArenaRadiusSetting = arenaRadius;
            flock.Clear(); parked.Clear(); pendingNames.Clear();
            if (names != null) pendingNames.AddRange(names);
            mirror = true;
            MatchNames();
            Begin(seconds, showTimer, elapsed);
        }

        /// <summary>Joining PC: the host's clock and count (5 times a second).</summary>
        public static void MirrorState(float elapsed, float contained, bool allInside)
        {
            if (!Active || !mirror) return;
            Elapsed = elapsed; ContainedSeconds = contained; AllInside = allInside;
        }

        /// <summary>Joining PC: the host's round ended (or the session did).</summary>
        public static void MirrorEnd(float elapsed, float contained, bool completed)
        {
            if (!Active || !mirror) return;
            Elapsed = elapsed; ContainedSeconds = contained;
            End(completed);
        }

        /// <summary>Joining PC: the host's flock as ducks here, once every one of them has arrived.</summary>
        static void MatchNames()
        {
            if (pendingNames.Count == 0) return;
            var found = new List<DuckBrain>();
            foreach (var n in pendingNames)
            {
                DuckBrain hit = null;
                foreach (var b in DuckBrain.All) if (b != null && b.gameObject.name == n) { hit = b; break; }
                if (hit == null) return;                                       // not here yet (the host's new ducks come a moment later)
                found.Add(hit);
            }
            flock.Clear(); flock.AddRange(found); pendingNames.Clear();
        }

        // ================================================================== both PCs
        static void Begin(float seconds, bool showTimer, float elapsed)
        {
            var g = Ensure();
            Active = true; LastRoundCompleted = false;
            Duration = Mathf.Max(1f, seconds); Elapsed = elapsed; ContainedSeconds = 0f; AllInside = false; TimerShown = showTimer;
            g.BuildRing();
            if (elapsed < 1f) PlacePlayer();
            var hud = GameHud.Get(); hud.Clear();
            if (showTimer) hud.Big("ROUND THEM UP!", ComicColors.Green, 1.4f);
            RoundStarted?.Invoke();
        }

        /// <summary>My own duck to its start spot, facing the pond, skates off.</summary>
        static void PlacePlayer()
        {
            var pd = PlayerDuck.Instance; if (pd == null || pd.Body == null) return;
            if (pd.Skates != null && pd.Skates.On) pd.Skates.Toggle(pd.Body.Yaw, Vector3.zero);
            var at = StartSpot(Coop.Joined ? 1 : 0);
            var to = PondCentre - at; float yaw = Mathf.Atan2(to.x, to.z);
            pd.Teleport(at + Vector3.up * 0.03f, yaw);
            pd.FaceView(yaw);
        }

        static void End(bool completed)
        {
            Active = false; mirror = false; LastRoundCompleted = completed;
            parked.Clear(); pendingNames.Clear();
            float score = Score;
            if (Instance != null) Instance.ShowRing(false);
            var hud = GameHud.Get(); hud.Clear();
            if (completed && ShowScoreAtEnd) hud.Big("SCORE " + Mathf.RoundToInt(score * 100f) + "%", ComicColors.Yellow, 3f);
            RoundEnded?.Invoke(score);
        }

        /// <summary>How many flock ducks are inside the pond ring.</summary>
        static int CountInside()
        {
            int n = 0; var c = PondCentre; float r = PondRadius;
            foreach (var d in flock) if (d != null && Flat(d.Pos - c).magnitude < r) n++;
            return n;
        }

        void Update()
        {
            if (!Active) return;
            float dt = Time.deltaTime;
            if (mirror)
            {
                if (flock.Count == 0) MatchNames();
                Elapsed = Mathf.Min(Elapsed + dt, Duration);                      // runs on between the host's updates
            }
            else
            {
                flock.RemoveAll(d => d == null);
                Elapsed += dt;
                AllInside = flock.Count > 0 && CountInside() == flock.Count;
                if (AllInside) ContainedSeconds += dt;
                if (Elapsed >= Duration) { Elapsed = Duration; End(true); return; }
            }
            int inside = CountInside();
            bool allIn = mirror ? AllInside : inside == flock.Count && flock.Count > 0;
            SetRingColour(allIn);
            if (TimerShown)
            {
                int left = Mathf.CeilToInt(Mathf.Max(0f, Duration - Elapsed));
                GameHud.Get().Caption($"ROUNDUP  {left / 60}:{left % 60:00}   " + (allIn ? "ALL IN!" : $"IN {inside}/{(flock.Count > 0 ? flock.Count : FlockSize)}"));
            }
        }

        // ================================================================== the pond ring and the fence on the lawn
        Transform ringRoot; MeshRenderer[] pondParts; Material pondOut, pondIn; bool ringIn;

        void BuildRing()
        {
            if (ringRoot != null) Destroy(ringRoot.gameObject);
            pondOut = ComicLook.ToonMaterial(ComicLook.Hex(ComicColors.Blue), "roundup_pond");
            pondIn = ComicLook.ToonMaterial(ComicLook.Hex(ComicColors.Green), "roundup_pond_in");
            ringRoot = new GameObject("Roundup ring").transform; ringRoot.SetParent(transform, false);
            var c = PondCentre;
            ringRoot.position = new Vector3(c.x, WorldQueries.GroundNear(c.x, c.z, c.y) + 0.002f, c.z);
            float r = PondRadius, a = ArenaRadius;
            var water = ToyKit.Cyl(ringRoot, Vector3.zero, r, 0.002f, "#BFE6FF", default, -1f, 40);
            var rim = ToyKit.Ring(ringRoot, new Vector3(0f, 0.001f, 0f), r + 0.012f, r - 0.008f, 0.006f, ComicColors.Blue);
            ToyKit.Ring(ringRoot, new Vector3(0f, 0.001f, 0f), a + 0.004f, a - 0.004f, 0.003f, "#FFFFFF");
            pondParts = new[] { rim.GetComponent<MeshRenderer>() };
            foreach (var mr in ringRoot.GetComponentsInChildren<MeshRenderer>()) { mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            water.GetComponent<MeshRenderer>().receiveShadows = true;
            ringIn = true; SetRingColour(false);
        }

        void SetRingColour(bool allIn)
        {
            if (pondParts == null || allIn == ringIn) return;
            ringIn = allIn;
            foreach (var mr in pondParts) if (mr != null) mr.sharedMaterial = allIn ? pondIn : pondOut;
        }

        void ShowRing(bool on) { if (ringRoot != null) ringRoot.gameObject.SetActive(on); }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
