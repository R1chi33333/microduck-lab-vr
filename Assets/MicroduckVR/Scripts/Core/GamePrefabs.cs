using System;
using System.Collections.Generic;
using UnityEngine;

namespace MicroduckVR.Core
{
    /// <summary>
    /// The prefabs the game spawns while it runs: the flock duck, every bag toy, and the gameplay objects (mirror
    /// station, football, race gates, toy train, skates). One asset at Resources/GamePrefabs, filled by
    /// Microduck > Assets > Make Game Prefabs. Each slot may be empty: the code that spawns the object then builds it
    /// in code as before, so the game still runs from a fresh checkout before the prefabs are made.
    /// </summary>
    [CreateAssetMenu(menuName = "Microduck/Game Prefabs", fileName = "GamePrefabs")]
    public class GamePrefabs : ScriptableObject
    {
        /// <summary>Path under a Resources folder, without extension.</summary>
        public const string ResourcePath = "GamePrefabs";

        /// <summary>A prefab for one toy kind (the kind id in ToyCatalog).</summary>
        [Serializable]
        public struct Toy
        {
            public string kind;
            public GameObject prefab;
        }

        [Header("Ducks")]
        [Tooltip("An AI duck of the flock: DuckBody, DuckSetup, DuckBrain and DuckAudio, saved inactive.")]
        public GameObject flockDuck;

        [Header("Toys")]
        [Tooltip("One live toy per kind: model, collider, physics, Grabbable and ToyTag.")]
        public List<Toy> toys = new List<Toy>();

        [Header("Gameplay objects")]
        [Tooltip("The bedroom mirror's frame, glass and mirror camera; the game adds the reflection, the boards and the sign.")]
        public GameObject mirrorStation;
        [Tooltip("Unused: the match ball is a house prop (built with the House scene, linked by Link Scene To Prefabs).")]
        public GameObject footballBall;
        [Tooltip("Every race gate, unplaced, as children 'Race gate 0..9' (each gate has its own size); the game places and colours them.")]
        public GameObject raceGate;
        [Tooltip("The 'Next gate pointer' over the gate to go for.")]
        public GameObject raceBeacon;
        [Tooltip("Unused: the toy train is part of the House scene (its cars are scene objects the ToyTrain component points at).")]
        public GameObject toyTrain;
        [Tooltip("Both roller skates, as children 'Skate left' and 'Skate right', in the standard colours.")]
        public GameObject skates;

        static GamePrefabs cached;
        static bool looked;
        static Dictionary<string, GameObject> toyMap;

        /// <summary>The project's prefab set, or null when it has not been made yet.</summary>
        public static GamePrefabs Instance
        {
            get
            {
                if (!looked) { cached = Resources.Load<GamePrefabs>(ResourcePath); looked = true; }
                return cached;
            }
        }

        /// <summary>The live prefab for a toy kind, or null.</summary>
        public static GameObject ToyPrefab(string kind)
        {
            var gp = Instance; if (gp == null || string.IsNullOrEmpty(kind)) return null;
            if (toyMap == null)
            {
                toyMap = new Dictionary<string, GameObject>();
                foreach (var t in gp.toys) if (t.prefab != null && !string.IsNullOrEmpty(t.kind)) toyMap[t.kind] = t.prefab;
            }
            return toyMap.TryGetValue(kind, out var p) ? p : null;
        }

        /// <summary>Forget the cached lookup (after the asset is rebuilt in the editor).</summary>
        public static void Forget() { cached = null; looked = false; toyMap = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Forget();

        void OnValidate() => toyMap = null;
    }
}
