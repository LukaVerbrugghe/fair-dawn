using System.Collections.Generic;
using System.Linq;
using FairDawn.Presentation.GunHouse;
using FairDawn.Presentation.Ships;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static FairDawn.Editor.SceneBuilding;

namespace FairDawn.Editor
{
    /// <summary>
    /// Builds the ship (GDD step 4): the command post, the gun house and the magazine in one scene on
    /// one shared simulation, one below the other in ship order. The camera moves between them with
    /// the room rail; the frame (room arrows, clock, message lamp) rides on the camera. Each room is
    /// built by its own builder around the origin and then moved down to its deck.
    /// Menu: Fair Dawn / Build Ship Scene. It becomes the scene a build opens.
    /// </summary>
    public static class ShipSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Ship.unity";

        // Camera heights of the rooms, native pixels. The command post's computer view sits 160 px
        // below its chart view, so the decks below start well clear of it.
        private const int GunHouseY = -700;
        private const int MagazineY = -1100;

        [MenuItem("Fair Dawn/Build Ship Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Leave Play mode before building the ship scene.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            CreateGlobalLight();
            EnsureTuningFolder();

            var hostObject = new GameObject("Ship");
            var host = hostObject.AddComponent<ShipHost>();
            Set(host, "_tuning", AssetDatabase.LoadAssetAtPath<GunTuning>($"{TuningFolder}/GunTuning.asset"));
            // The story slice runs on the ship by default (GDD 6): days 3, 4 and 5.
            Set(host, "_campaignDays", new Object[]
            {
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/Campaign/day3.json"),
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/Campaign/day4.json"),
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/Campaign/day5.json"),
            });

            CommandPostSceneBuilder.Parts commandPost = null;
            Room(scene, "Command Post Room", 0, () => commandPost = CommandPostSceneBuilder.Populate(host));
            Room(scene, "Gun House Room", GunHouseY, () => GunHouseSceneBuilder.Populate(host));
            Room(scene, "Magazine Room", MagazineY, () => MagazineSceneBuilder.Populate(host));

            // The room rail and the frame ride on the camera.
            var camera = Camera.main.gameObject;
            var railAudio = camera.AddComponent<AudioSource>();
            railAudio.playOnAwake = false;
            var rail = camera.AddComponent<RoomRail>();
            Set(rail, "_commandPostView", commandPost.View);
            Set(rail, "_audio", railAudio);
            var so = new SerializedObject(rail);
            var rooms = so.FindProperty("_rooms");
            var entries = new[] { ("COMMAND POST", 0), ("GUN HOUSE", GunHouseY), ("MAGAZINE", MagazineY) };
            rooms.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                var element = rooms.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Name").stringValue = entries[i].Item1;
                element.FindPropertyRelative("Y").intValue = entries[i].Item2;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // Top right of the screen, where every room keeps a corner free.
            var frame = Create<FrameView>("Frame", 0, 0, "");
            frame.transform.SetParent(camera.transform, false);
            frame.transform.localPosition = Pixels(178, 118) + new Vector3(0, 0, 10); // in front of the camera
            Set(frame, "_rail", rail);
            Set(frame, "_ship", host);
            Set(frame, "_intercom", commandPost.Intercom);

            // The alarm and the whistle of enemy shells are heard in every room.
            Set(hostObject.AddComponent<DangerSounds>(), "_ship", host);

            LoadOrCreateSoundBank();
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath); // the ship is what a build opens now
            Debug.Log($"Ship scene built at {ScenePath}.");
        }

        /// <summary>Run a room builder, gather what it made under one root and move it to its deck.</summary>
        private static void Room(Scene scene, string rootName, int y, System.Action populate)
        {
            var before = new HashSet<GameObject>(scene.GetRootGameObjects());
            populate();
            var made = scene.GetRootGameObjects().Where(go => !before.Contains(go)).ToList();
            var root = new GameObject(rootName);
            foreach (var go in made) go.transform.SetParent(root.transform, true);
            root.transform.position = Pixels(0, y);
        }
    }
}
