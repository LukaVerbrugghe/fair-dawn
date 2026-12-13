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

            // Three consoles side by side, one per job: BEARING, ELEVATION, FIRING. In the aiming
            // consoles the readings run down the left (dial, SET/GUN window, fine wheel) and the
            // coarse control sits on the right; the gun half lies in the bearing console, by the
            // controls it is read for. Bulkhead, pipe and stencil fill the rest of the room.
            Bulkhead(0, 0, 480, 270, 11);
            Stencil("No 1 TURRET", -186, 117);
            Stencil("IBS 43-B", 6, 117); // the ship's designation (World Bible)
            Stencil("AURORA INDUSTRIES  BUILT 1940  A FAIR NEW DAWN", 0, -130, scale: 1);
            Pipe(-236, 104, 352, false, valveAt: 300);
            Console("BEARING", -236, 96, 170, 220);
            Console("ELEVATION", -60, 96, 136, 220);
            Console("FIRING", 82, 96, 154, 220);

            var bearingDial = CreateDial("Bearing Dial", -192, 49, d => d.Configure("BRG", 22, DialView.FaceKind.FullCircle,
                360, 0, 0, 360, 90, 2, new[] { "0", "9", "18", "27" }, float.MaxValue, new[]
                {
                    new DialView.Hand { UnitsPerTurn = 360, Length = 19, Colour = DialView.HandColour.Brass, Stiffness = 300, DampingRatio = 0.6f, MaxSpeed = 720 },
                    new DialView.Hand { UnitsPerTurn = 360, Length = 15, Width = 2, Colour = DialView.HandColour.Red, Stiffness = 900, DampingRatio = 1f, MaxSpeed = 720 },
                }));
            var bearingWindow = CreateWindow("Bearing Window", -192, -6, "BRG", 45);
            var bearingWheel = Create<WheelView>("Bearing Wheel", -192, -63, "BRG FINE");
            Set(bearingWheel, "_tuning", tuning.BearingWheel);
            Set(bearingWheel, "_showReadout", false);
            var handle = Create<TrainingHandleView>("Bearing Handle", -110, -70, "BEARING");
            Set(handle, "_tuning", tuning.Handle);

            var card = new GameObject("Card Holder");
            card.transform.position = Pixels(-110, 30);
            var cardAudio = card.AddComponent<AudioSource>();
            cardAudio.playOnAwake = false;
            var cardView = card.AddComponent<CardView>();
            Set(cardView, "_audio", cardAudio);
            if (ship != null) Set(cardView, "_title", "GUN HALF");

            var elevationDial = CreateDial("Elevation Dial", -16, 49, d => d.Configure("ELEV", 22, DialView.FaceKind.Arc,
                0, 270, 0, 80, 20, 3, new[] { "0", "20", "40", "60", "80" }, float.MaxValue, new[]
                {
                    new DialView.Hand { Length = 19, Colour = DialView.HandColour.Brass, Stiffness = 300, DampingRatio = 0.6f, MaxSpeed = 400 },
                    new DialView.Hand { Length = 15, Width = 2, Colour = DialView.HandColour.Red, Stiffness = 900, DampingRatio = 1f, MaxSpeed = 400 },
                }));
            var elevationWindow = CreateWindow("Elevation Window", -16, -6, "ELEV", 45);
            var elevationWheel = Create<WheelView>("Elevation Wheel", -16, -63, "ELEV FINE");
            Set(elevationWheel, "_tuning", tuning.ElevationWheel);
            Set(elevationWheel, "_showReadout", false);
            var elevation = Create<LeverView>("Elevation Lever", 48, -13, "ELEV");
            Set(elevation, "_tuning", tuning.Elevation);
            Set(elevation, "_pixelsPerUnit", 2);
            Set(elevation, "_readout", (int)LeverView.ReadoutMode.None);

            // Firing: the lamps across the top, the breech checklist, then the fire lever and counter.
            var laid = CreateLampOnPlate("Laid", 123, 51, "LAID");
            var loaded = CreateLampOnPlate("Loaded", 159, 51, "LOADED");

            var cover = Create<SwitchView>("Safety Cover", 128, -50, "");
            Set(cover, "_style", (int)SwitchView.Style.Cover);
            Set(cover, "_tuning", tuning.Cover);
            var fire = Create<LeverView>("Fire Lever", 128, -78, "FIRE");
            Set(fire, "_tuning", tuning.Fire);
            Set(fire, "_startDetent", 1);
            Set(fire, "_pixelsPerUnit", 40);
            Set(fire, "_labels", (int)LeverView.LabelMode.None);
            Set(fire, "_readout", (int)LeverView.ReadoutMode.None);
            Set(fire, "_handleStyle", (int)LeverView.HandleStyle.Red);
            Set(fire, "_safetyCover", cover);
            var fired = CreateCounter("Fired Counter", 194, -65, "FIRED", 3);

            ButtonView newTarget = null;
            TestChartView chart = null;
            LampView ready = null;
            NumberWindowView breech = null, shot = null;
            if (ship == null)
            {
                // The step 1 bench: a small test chart where the breech window goes, NEW TGT above.
                newTarget = Create<ButtonView>("New Target Button", 60, 118, "NEW TGT");
                Set(newTarget, "_latching", false);

                var chartObject = new GameObject("Test Chart");
                chartObject.transform.position = Pixels(159, -2);
                chart = chartObject.AddComponent<TestChartView>();
                Set(chart, "_height", 60);
            }
            else
            {
                // The pre-fire checklist: READY from the magazine next to LAID and LOADED, and the
                // BREECH window repeating what came up the hoist, to compare with the gun half.
                ready = CreateLampOnPlate("Ready", 195, 51, "READY");
                var breechObject = new GameObject("Breech Window");
                breechObject.transform.position = Pixels(122, 0);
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

                // What the shells already fired are doing: how many are in the air, and the
                // seconds until the next one comes down (then the spotters report).
                var shotObject = new GameObject("Shot Window");
                shotObject.transform.position = Pixels(196, 0);
                shot = shotObject.AddComponent<NumberWindowView>();
                Set(shot, "_title", "SHOT");
                Set(shot, "_width", 64);
                var shotSo = new SerializedObject(shot);
                var shotLabels = shotSo.FindProperty("_lineLabels");
                shotLabels.arraySize = 3; // three lines, the same height as the breech window
                shotLabels.GetArrayElementAtIndex(0).stringValue = "IN AIR";
                shotLabels.GetArrayElementAtIndex(1).stringValue = "SPLASH";
                shotLabels.GetArrayElementAtIndex(2).stringValue = "";
                shotSo.ApplyModifiedPropertiesWithoutUndo();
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
            Set(controller, "_shotWindow", shot);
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
