using System.IO;
using MicroduckVR.Core;
using MicroduckVR.Duck;
using MicroduckVR.Audio;
using MicroduckVR.Flock;
using MicroduckVR.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MicroduckVR.EditorTools
{
    /// <summary>The main scene: the whole house, the player's duck, a flock spread over the rooms, toys.</summary>
    public static class SceneBuilderHouse
    {
        public const string ScenePath = "Assets/MicroduckVR/Scenes/House.unity";

        [MenuItem("Microduck/Scenes/Build House (main)")]
        public static void Build()
        {
            SceneBuilderM1.EnsureLayers();
            Directory.CreateDirectory("Assets/MicroduckVR/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.2f; sun.shadows = LightShadows.Hard;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.transform.rotation = Quaternion.Euler(64f, 205f, 0f);   // sunlight comes in from the garden side

            // soft fill without extra lights: a three-colour ambient (cool sky above, neutral walls, warm floor
            // bounce from below). ToonLit reads its hue and up/down gradient (normalised, so the bands stay hard)
            // and leans the shadow sides of things towards it, so shaded walls, floors and undersides differ.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.80f, 0.98f);
            RenderSettings.ambientEquatorColor = new Color(0.80f, 0.78f, 0.76f);
            RenderSettings.ambientGroundColor = new Color(0.82f, 0.64f, 0.48f);
            RenderSettings.ambientIntensity = 1f;
            DynamicGI.UpdateEnvironment();

            HouseBuilder.Build();

            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigImporter.GlbPath);
            var map = AssetDatabase.LoadAssetAtPath<DuckJointMap>(RigImporter.JointMapPath);
            var player = SceneBuilderM1.MakePlayer(new Vector3(-0.2f, 0f, 1.5f), 180f, rigPrefab, map);
            var pa = player.gameObject.AddComponent<DuckAudio>(); pa.seed = 3; pa.idleChirps = false;
            SavePlayerPrefab(player);

            // the flock: two in the living room, one in each other room (web spawn points, X mirrored)
            var flock = new (string room, Vector3 pos, float yaw)[]
            {
                ("living", new Vector3(0.9f, 0f, 0.6f), 40f), ("living", new Vector3(1.6f, 0f, -1.4f), -60f),
                ("kitchen", new Vector3(-3.8f, 0f, 1.6f), 0f), ("bedroom", new Vector3(4.2f, 0f, 0.4f), 0f),
                ("hallway", new Vector3(2.5f, 0f, 3.22f), 90f), ("garden", new Vector3(0.6f, 0f, 5.2f), 0f),
            };
            string[] skins = { "cream", "lavender", "sky", "graphite", "cream", "sky" };
            // made from the flock duck prefab when Make Game Prefabs has run, so the scene's ducks follow edits to it
            var gp = AssetDatabase.LoadAssetAtPath<GamePrefabs>(AssetExport.GamePrefabsAsset);
            var duckPrefab = gp != null ? gp.flockDuck : null;
            for (int i = 0; i < flock.Length; i++)
            {
                var (room, pos, yaw) = flock[i];
                string name = "Duck " + (i + 1) + " (" + room + ")";
                if (duckPrefab != null && MakeFlockDuckFromPrefab(duckPrefab, name, pos, yaw, rigPrefab, map, skins[i], 11 + i * 7, i)) continue;
                var d = SceneBuilderM1.MakeDuck(name, pos, yaw, rigPrefab, map, false);
                d.GetComponent<DuckSetup>().skin = skins[i];
                var brain = d.AddComponent<DuckBrain>();
                brain.seed = 11 + i * 7; brain.index = i;
                d.AddComponent<DuckAudio>().seed = 11 + i * 7;
            }

            // thought bubbles over the flock
            var tb = new GameObject("Thought Bubbles").AddComponent<ThoughtBubbles>();
            tb.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/MicroduckVR/Fonts/Bangers-Regular.ttf");
            tb.viewer = player.cam;

            // toys from the bag catalogue, out around the house (built when the scene starts)
            var spawner = new GameObject("Toys").AddComponent<ToySpawner>();
            spawner.items = new[]
            {
                T("toy_duck", -0.9f, 0f, 1.0f, 30f), T("foam_cube", -1.2f, 0f, 1.3f), T("toy_brick", -1.0f, 0f, 1.55f, 20f), T("ring", -0.7f, 0f, -1.0f),
                T("pencil", 0.0f, 0.75f, 0.1f, 70f), T("cookie", -0.2f, 0.75f, 0.25f), T("sock_ball", 1.6f, 0f, 1.25f), T("wicker_ball", 2.3f, 0f, 0.2f),
                T("chess_pawn", 1.4f, 0.4f, -0.85f), T("chess_knight", 1.52f, 0.4f, -0.8f, 200f),
                T("strawberry", -4.3f, 0f, 1.7f), T("grape", -5.9f, 0f, 1.5f), T("bread_crust", -4.6f, 0f, 1.15f, 40f), T("cracker", -5.6f, 0f, -0.3f, 15f),
                T("toast", -4.2f, 0f, -0.6f, 60f), T("croissant", -5.6f, 0.765f, 0.6f, 100f), T("bottle_cap", -6.2f, 0f, 0.0f), T("button", -3.7f, 0f, -0.3f),
                T("toy_figure", 3.5f, 0f, -1.6f, 150f), T("crayon_red", 3.4f, 0f, 0.6f, 20f), T("crayon_green", 3.45f, 0f, 0.75f, 60f),
                T("rubber_duck_pink", 5.3f, 0.165f, -1.9f, 250f), T("key", 6.55f, 0.645f, -0.35f, 30f),
                T("rubber_duck_blue", -0.8f, 0f, 3.3f, 90f), T("toy_car", 1.0f, 0f, 3.35f, 80f),
                T("pebble", -0.6f, 0f, 6.1f), T("leaf", 1.5f, 0f, 5.5f, 40f), T("rubber_duck_mint", -1.0f, 0f, 5.45f, 200f), T("crayon", 0.4f, 0f, 6.3f, 120f),
            };

            EditorSceneManager.SaveScene(scene, ScenePath);
            SceneBuilder.AddToBuild(ScenePath);
            Debug.Log("[Microduck] Built " + ScenePath);
            // opt-in (Microduck/Assets/Relink House After Build): the house is built from code exactly as before, then its
            // items are swapped for the exported prefabs they match, so edits made to those prefabs come back
            if (AssetExport.RelinkAfterBuild) AssetExport.RelinkBuiltHouse(scene);
        }

        /// <summary>One of the house's starting AI ducks as an instance of the flock duck prefab, set up as the code
        /// path sets it up; false (nothing left in the scene) when the prefab lacks one of the duck components.</summary>
        static bool MakeFlockDuckFromPrefab(GameObject prefab, string name, Vector3 pos, float yawDeg, GameObject rigPrefab, DuckJointMap map,
                                            string skin, int seed, int index)
        {
            var d = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (d == null) return false;
            var s = d.GetComponent<DuckSetup>(); var brain = d.GetComponent<DuckBrain>(); var audio = d.GetComponent<DuckAudio>();
            if (s == null || brain == null || audio == null)
            {
                Debug.LogWarning("[Microduck] the flock duck prefab is missing DuckSetup, DuckBrain or DuckAudio; building " + name + " in code");
                Object.DestroyImmediate(d);
                return false;
            }
            d.name = name;
            d.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
            if (s.rigPrefab == null) s.rigPrefab = rigPrefab;
            if (s.jointMap == null) s.jointMap = map;
            s.skin = skin;
            brain.seed = seed; brain.index = index;
            audio.seed = seed;
            d.SetActive(true);   // the prefab is saved inactive; the scene's ducks start switched on
            return true;
        }

        static ToySpawner.Item T(string kind, float x, float y, float z, float yaw = 0f) => new ToySpawner.Item { kind = kind, pos = new Vector3(x, y, z), yaw = yaw };

        /// <summary>Where the player prefab is saved.</summary>
        public const string PlayerPrefabPath = AssetExport.GameRoot + "/Player/Player.prefab";

        /// <summary>
        /// Puts the player's duck and its XR Origin under one "Player" root at the world origin (both keep their world
        /// placement; the root never moves, so the duck and the rig still move independently) and saves that as
        /// Prefabs/Game/Player/Player.prefab, leaving the scene's player as an instance of it. References from other
        /// scene objects (the thought bubbles' viewer, the tutorial) keep pointing at the instance.
        /// </summary>
        static void SavePlayerPrefab(MicroduckVR.Player.PlayerDuck player)
        {
            var root = new GameObject("Player").transform;
            player.transform.SetParent(root, true);
            if (player.xrOrigin != null) player.xrOrigin.SetParent(root, true);
            Directory.CreateDirectory(Path.GetDirectoryName(PlayerPrefabPath));
            AssetDatabase.Refresh();
            var saved = PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, PlayerPrefabPath, InteractionMode.AutomatedAction, out bool ok);
            Debug.Log(ok && saved != null ? "[Microduck] Player prefab saved: " + PlayerPrefabPath : "[Microduck] could not save the player prefab; the player stays a plain scene object");
        }
    }
}
