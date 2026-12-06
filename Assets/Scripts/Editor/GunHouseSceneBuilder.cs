using FairDawn.Presentation.Cards;
using FairDawn.Presentation.Chart;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.GunHouse;
using FairDawn.Presentation.Ships;
using FairDawn.Simulation.Controls;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static FairDawn.Editor.SceneBuilding;

namespace FairDawn.Editor
{
    /// <summary>
    /// Builds the step 1 scene: the gun house room with a temporary test chart.
    /// Menu: Fair Dawn / Build Gun House Scene. Rebuilding keeps the tuning assets.
    /// Layout is in native pixels (480x270, origin in the middle of the screen).
    /// </summary>
    public static class GunHouseSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/GunHouse.unity";

        [MenuItem("Fair Dawn/Build Gun House Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Leave Play mode before building the gun house scene.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            CreateGlobalLight();
            Populate(null);

            LoadOrCreateSoundBank();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log($"Gun house scene built at {ScenePath}. Tuning assets in {TuningFolder}.");
        }

        /// <summary>
        /// Creates the room's objects in the open scene, around the origin. With a ship the room lays
        /// to the gun half from the tube: no test chart or NEW TGT button, but the READY lamp and the
        /// BREECH checklist window.
        /// </summary>
        internal static void Populate(ShipHost ship)
        {
            var tuning = LoadOrCreateTuning(reset: false);

            // Bearing, top row: training handle (coarse), trim wheel (fine), dial and window.
            var handle = Create<TrainingHandleView>("Bearing Handle", -195, 72, "BEARING");
            Set(handle, "_tuning", tuning.Handle);
            var bearingWheel = Create<WheelView>("Bearing Wheel", -118, 76, "BRG FINE");
            Set(bearingWheel, "_tuning", tuning.BearingWheel);
            Set(bearingWheel, "_showReadout", false);
            var bearingDial = CreateDial("Bearing Dial", -52, 78, d => d.Configure("BRG", 22, DialView.FaceKind.FullCircle,
                360, 0, 0, 360, 90, 2, new[] { "0", "9", "18", "27" }, float.MaxValue, new[]
                {
                    new DialView.Hand { UnitsPerTurn = 360, Length = 19, Colour = DialView.HandColour.Brass, Stiffness = 300, DampingRatio = 0.6f, MaxSpeed = 720 },
                    new DialView.Hand { UnitsPerTurn = 360, Length = 15, Width = 2, Colour = DialView.HandColour.Red, Stiffness = 900, DampingRatio = 1f, MaxSpeed = 720 },
                }));
            var bearingWindow = CreateWindow("Bearing Window", -52, 18, "BRG", 45);

            // Elevation, bottom row and the tall lever.
            var elevation = Create<LeverView>("Elevation Lever", 5, -10, "ELEV");
            Set(elevation, "_tuning", tuning.Elevation);
            Set(elevation, "_pixelsPerUnit", 2);
            Set(elevation, "_readout", (int)LeverView.ReadoutMode.None);
            var elevationWheel = Create<WheelView>("Elevation Wheel", -118, -62, "ELEV FINE");
            Set(elevationWheel, "_tuning", tuning.ElevationWheel);
            Set(elevationWheel, "_showReadout", false);
            var elevationDial = CreateDial("Elevation Dial", -52, -48, d => d.Configure("ELEV", 22, DialView.FaceKind.Arc,
                0, 270, 0, 80, 20, 3, new[] { "0", "20", "40", "60", "80" }, float.MaxValue, new[]
                {
                    new DialView.Hand { Length = 19, Colour = DialView.HandColour.Brass, Stiffness = 300, DampingRatio = 0.6f, MaxSpeed = 400 },
                    new DialView.Hand { Length = 15, Width = 2, Colour = DialView.HandColour.Red, Stiffness = 900, DampingRatio = 1f, MaxSpeed = 400 },
                }));
            var elevationWindow = CreateWindow("Elevation Window", -52, -108, "ELEV", 45);

            // The card, the firing gear and the lamps.
            var card = new GameObject("Card Holder");
            card.transform.position = Pixels(-195, -58);
            var cardAudio = card.AddComponent<AudioSource>();
            cardAudio.playOnAwake = false;
            var cardView = card.AddComponent<CardView>();
            Set(cardView, "_audio", cardAudio);
            if (ship != null) Set(cardView, "_title", "GUN HALF");

            var cover = Create<SwitchView>("Safety Cover", 62, -2, "");
            Set(cover, "_style", (int)SwitchView.Style.Cover);
            Set(cover, "_tuning", tuning.Cover);
            var fire = Create<LeverView>("Fire Lever", 62, -30, "FIRE");
            Set(fire, "_tuning", tuning.Fire);
            Set(fire, "_startDetent", 1);
            Set(fire, "_pixelsPerUnit", 40);
            Set(fire, "_labels", (int)LeverView.LabelMode.None);
            Set(fire, "_readout", (int)LeverView.ReadoutMode.None);
            Set(fire, "_handleStyle", (int)LeverView.HandleStyle.Red);
            Set(fire, "_safetyCover", cover);
            var fired = CreateCounter("Fired Counter", 62, -102, "FIRED", 3);

            var laid = CreateLampOnPlate("Laid", 47, 28, "LAID");
            var loaded = CreateLampOnPlate("Loaded", 80, 28, "LOADED");

            ButtonView newTarget = null;
            TestChartView chart = null;
            LampView ready = null;
            NumberWindowView breech = null;
            if (ship == null)
            {
                newTarget = Create<ButtonView>("New Target Button", 62, 84, "NEW TGT");
                Set(newTarget, "_latching", false);

                var chartObject = new GameObject("Test Chart");
                chartObject.transform.position = Pixels(170, -6);
                chart = chartObject.AddComponent<TestChartView>();
            }
            else
            {
                // The pre-fire checklist: READY from the magazine next to LAID and LOADED, and the
                // BREECH window repeating what came up the hoist, to compare with the gun half.
                ready = CreateLampOnPlate("Ready", 113, 28, "READY");
                var breechObject = new GameObject("Breech Window");
                breechObject.transform.position = Pixels(170, -30);
                breech = breechObject.AddComponent<NumberWindowView>();
                Set(breech, "_title", "BREECH");
                Set(breech, "_width", 64);
                var so = new SerializedObject(breech);
                var labels = so.FindProperty("_lineLabels");
                labels.arraySize = 3;
                labels.GetArrayElementAtIndex(0).stringValue = "CARD";
                labels.GetArrayElementAtIndex(1).stringValue = "SHELL";
                labels.GetArrayElementAtIndex(2).stringValue = "CHG";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // The controller connects the room to the simulation.
            var controllerObject = new GameObject("Gun House");
            var gunAudio = controllerObject.AddComponent<AudioSource>();
            gunAudio.playOnAwake = false;
            var motorAudio = controllerObject.AddComponent<AudioSource>();
            motorAudio.playOnAwake = false;
            motorAudio.loop = true;
            var controller = controllerObject.AddComponent<GunHouseController>();
            if (ship != null) Set(controller, "_ship", ship);
            Set(controller, "_readyLamp", ready);
            Set(controller, "_breechWindow", breech);
            Set(controller, "_tuning", tuning.Gun);
            Set(controller, "_bearingHandle", handle);
            Set(controller, "_bearingWheel", bearingWheel);
            Set(controller, "_bearingDial", bearingDial);
            Set(controller, "_bearingWindow", bearingWindow);
            Set(controller, "_elevationLever", elevation);
            Set(controller, "_elevationWheel", elevationWheel);
            Set(controller, "_elevationDial", elevationDial);
            Set(controller, "_elevationWindow", elevationWindow);
            Set(controller, "_fireLever", fire);
            Set(controller, "_laidLamp", laid);
            Set(controller, "_loadedLamp", loaded);
            Set(controller, "_firedCounter", fired);
            Set(controller, "_card", cardView);
            Set(controller, "_chart", chart);
            Set(controller, "_newTargetButton", newTarget);
            Set(controller, "_gunAudio", gunAudio);
            Set(controller, "_motorAudio", motorAudio);
        }

        [MenuItem("Fair Dawn/Reset Gun House Tuning To Defaults")]
        public static void ResetTuning()
        {
            LoadOrCreateTuning(reset: true);
            Debug.Log("Gun house tuning reset to the defaults.");
        }

        private sealed class TuningSet
        {
            public DetentTuning Handle, Elevation, Fire, Cover;
            public WheelTuning BearingWheel, ElevationWheel;
            public GunTuning Gun;
        }

        private static TuningSet LoadOrCreateTuning(bool reset)
        {
            EnsureTuningFolder();
            var set = new TuningSet
            {
                Handle = Detent("BearingHandle", reset, TrainingHandleView.DefaultSettings(36)),
                Elevation = Detent("GunHouseElevationLever", reset, new DetentSettings
                {
                    Min = 0, Max = 80, DetentStep = 5,
                    Stiffness = 280, SnapStiffness = 900, DampingRatio = 0.9, MaxSpeed = 90,
                    DetentPull = 600, DetentCapture = 0.2,
                }),
                // Shared with the feel-test bench, which Luka signed off.
                Fire = Detent("FireLever", false, new DetentSettings
                {
                    Min = 0, Max = 1, DetentStep = 1, ReturnDetent = 1, TriggerDetent = 0,
                    Stiffness = 120, SnapStiffness = 300, DampingRatio = 0.8, MaxSpeed = 3,
                    DetentPull = 0, DetentCapture = 0,
                }),
                Cover = Detent("SafetyCover", false, SwitchView.DefaultSettings()),
                BearingWheel = Asset<WheelTuning>("BearingTrimWheel", reset, t => t.Apply(TrimWheel(5))),
                ElevationWheel = Asset<WheelTuning>("ElevationTrimWheel", reset, t => t.Apply(TrimWheel(3))),
                Gun = Asset<GunTuning>("GunTuning", reset, t => { }),
            };
            if (reset && set.Gun != null)
            {
                // A fresh instance carries the field defaults; copy them over the tuned values.
                var defaults = ScriptableObject.CreateInstance<GunTuning>();
                EditorUtility.CopySerialized(defaults, set.Gun);
                Object.DestroyImmediate(defaults);
                EditorUtility.SetDirty(set.Gun);
            }
            AssetDatabase.SaveAssets();
            return set;
        }

        /// <summary>
        /// One degree per turn, with end stops at the trim limits. Geared to a screw, so it barely
        /// coasts: a flywheel coast of a quarter degree would overshoot the 0.2 degree LAID band.
        /// </summary>
        private static WheelSettings TrimWheel(double range) => new WheelSettings
        {
            Stiffness = 220, DampingRatio = 0.8, MaxSpeed = 600, Friction = 6000,
            TickEvery = 30, UnitsPerTurn = 1, Limited = true, MinValue = -range, MaxValue = range,
        };

        private static NumberWindowView CreateWindow(string objectName, int x, int y, string title, int width)
        {
            var go = new GameObject(objectName);
            go.transform.position = Pixels(x, y);
            var window = go.AddComponent<NumberWindowView>();
            Set(window, "_title", title);
            Set(window, "_width", width);
            var so = new SerializedObject(window);
            var labels = so.FindProperty("_lineLabels");
            labels.arraySize = 2;
            labels.GetArrayElementAtIndex(0).stringValue = "SET";
            labels.GetArrayElementAtIndex(1).stringValue = "GUN";
            so.ApplyModifiedPropertiesWithoutUndo();
            return window;
        }
    }
}
