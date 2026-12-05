using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.FeelTest;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FairDawn.Editor
{
    /// <summary>
    /// Builds the control feel-test bench from code, so the scene never has to be edited by hand.
    /// Menu: Fair Dawn / Build Feel Test Scene. Rebuilding keeps the tuning assets (and the
    /// values you tuned); Fair Dawn / Reset Control Tuning puts the defaults back.
    /// </summary>
    public static class FeelTestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/FeelTest.unity";
        private const string TuningFolder = "Assets/Data/Tuning";
        private const string OldTuningPath = TuningFolder + "/GunElevationLever.asset";

        [MenuItem("Fair Dawn/Build Feel Test Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Leave Play mode before building the feel-test scene.");
                return;
            }

            // Load the tuning assets after NewScene: opening a scene unloads unused assets, which
            // would turn references loaded earlier into dead objects.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var tuning = LoadOrCreateTuning(reset: false);
            CreateCamera();
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;

            // Fire control computer side: entering data.
            var rings = Create<DigitRingsView>("Bearing Rings", -95, 80, "BEARING");
            Set(rings, "_tuning", tuning.Ring);

            var knob = Create<KnobView>("Shell Selector", -20, 80, "SHELL");
            Set(knob, "_tuning", tuning.Knob);

            var wheel = Create<WheelView>("Correction Wheel", -95, -40, "CORR");
            Set(wheel, "_tuning", tuning.Wheel);

            var toggle = Create<SwitchView>("Trajectory Switch", -25, -45, "TRAJ");
            Set(toggle, "_tuning", tuning.Switch);

            var print = Create<LeverView>("Print Lever", 75, 55, "PRINT");
            Set(print, "_tuning", tuning.Print);
            Set(print, "_startDetent", 1);
            Set(print, "_pixelsPerUnit", 40);
            Set(print, "_labels", (int)LeverView.LabelMode.None);
            Set(print, "_readout", (int)LeverView.ReadoutMode.None);
            Set(print, "_triggerSound", (int)LeverView.TriggerSound.Print);
            CreateLamp("Print Lamp", 101, 72, print);

            // Gun side: laying, loading, firing.
            var elevation = Create<LeverView>("Elevation Lever", -190, 5, "ELEV");
            Set(elevation, "_tuning", tuning.Elevation);
            CreateLamp("Elevation Lamp", -162, 21, elevation);

            var ready = Create<ButtonView>("Ready Button", 25, -45, "READY");

            var cover = Create<SwitchView>("Safety Cover", 165, 28, "");
            Set(cover, "_style", (int)SwitchView.Style.Cover);
            Set(cover, "_tuning", tuning.Cover);

            var fire = Create<LeverView>("Fire Lever", 165, 0, "FIRE");
            Set(fire, "_tuning", tuning.Fire);
            Set(fire, "_startDetent", 1);
            Set(fire, "_pixelsPerUnit", 40);
            Set(fire, "_labels", (int)LeverView.LabelMode.None);
            Set(fire, "_readout", (int)LeverView.ReadoutMode.None);
            Set(fire, "_handleStyle", (int)LeverView.HandleStyle.Red);
            Set(fire, "_triggerSound", (int)LeverView.TriggerSound.Fire);
            Set(fire, "_safetyCover", cover);
            Set(fire, "_resetOnTrigger", ready);
            CreateLamp("Fire Lamp", 165, 45, fire);

            // Gauges: things you only read.
            var bearingDial = CreateDial("Bearing Repeater", 90, -85, d => d.Configure("BRG", 20, DialView.FaceKind.FullCircle,
                360, 0, 0, 360, 90, 2, new[] { "0", "90", "180", "270" }, float.MaxValue, new[]
                {
                    new DialView.Hand { UnitsPerTurn = 360, Length = 11, Width = 2, Stiffness = 120, DampingRatio = 0.45f, MaxSpeed = 400 },
                    new DialView.Hand { UnitsPerTurn = 10, Length = 17, Colour = DialView.HandColour.Red, Stiffness = 160, DampingRatio = 0.4f, MaxSpeed = 60 },
                }));
            var elevationDial = CreateDial("Elevation Dial", 150, -85, d => d.Configure("SET GUN", 20, DialView.FaceKind.Arc,
                0, 270, 0, 45, 15, 2, new[] { "0", "15", "30", "45" }, float.MaxValue, new[]
                {
                    new DialView.Hand { Length = 17, Colour = DialView.HandColour.Brass, Stiffness = 200, DampingRatio = 0.6f, MaxSpeed = 400 },
                    new DialView.Hand { Length = 13, Width = 2, Colour = DialView.HandColour.Red, Stiffness = 600, DampingRatio = 1f, MaxSpeed = 1000 },
                }));
            var alert = CreateDial("Alert Gauge", 207, -85, d => d.Configure("ALERT", 16, DialView.FaceKind.Arc,
                0, 240, 0, 10, 5, 4, new string[0], 8, new[]
                {
                    new DialView.Hand { Length = 13, Stiffness = 90, DampingRatio = 0.3f, MaxSpeed = 60 },
                }));
            var clock = CreateDial("Clock", 200, 95, d => d.Configure("CLOCK", 20, DialView.FaceKind.FullCircle,
                12, 0, 0, 12, 3, 2, new[] { "12", "3", "6", "9" }, float.MaxValue, new[]
                {
                    new DialView.Hand { UnitsPerTurn = 12, Length = 10, Width = 2, Stiffness = 80, DampingRatio = 0.8f, MaxSpeed = 10 },
                    new DialView.Hand { UnitsPerTurn = 60, Length = 16, Stiffness = 250, DampingRatio = 0.35f, MaxSpeed = 200 },
                }));
            var cards = CreateCounter("Cards Counter", 89, -22, "CARDS", 3);
            var fired = CreateCounter("Fired Counter", 214, 0, "FIRED", 3);

            var wiring = new GameObject("Bench Wiring").AddComponent<BenchWiring>();
            Set(wiring, "_bearingRings", rings);
            Set(wiring, "_bearingRepeater", bearingDial);
            Set(wiring, "_elevationLever", elevation);
            Set(wiring, "_elevationDial", elevationDial);
            Set(wiring, "_correctionWheel", wheel);
            Set(wiring, "_alertGauge", alert);
            Set(wiring, "_clock", clock);
            Set(wiring, "_printLever", print);
            Set(wiring, "_cardsCounter", cards);
            Set(wiring, "_fireLever", fire);
            Set(wiring, "_firedCounter", fired);

            LoadOrCreateSoundBank();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log($"Feel-test scene built at {ScenePath}. Tuning assets in {TuningFolder}.");
        }

        [MenuItem("Fair Dawn/Reset Control Tuning To Defaults")]
        public static void ResetTuning()
        {
            LoadOrCreateTuning(reset: true);
            Debug.Log("Control tuning reset to the defaults.");
        }

        // --- Tuning assets ---

        private sealed class TuningSet
        {
            public DetentTuning Elevation, Print, Fire, Knob, Ring, Switch, Cover;
            public WheelTuning Wheel;
        }

        private static TuningSet LoadOrCreateTuning(bool reset)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder(TuningFolder)) AssetDatabase.CreateFolder("Assets/Data", "Tuning");
            if (AssetDatabase.LoadAssetAtPath<Object>(OldTuningPath) != null) AssetDatabase.DeleteAsset(OldTuningPath);

            var set = new TuningSet
            {
                Elevation = Detent("ElevationLever", reset, new DetentSettings
                {
                    Min = 0, Max = 45, DetentStep = 5,
                    Stiffness = 280, SnapStiffness = 900, DampingRatio = 0.9, MaxSpeed = 90,
                    DetentPull = 600, DetentCapture = 0.2,
                }),
                Print = Detent("PrintLever", reset, new DetentSettings
                {
                    Min = 0, Max = 1, DetentStep = 1, ReturnDetent = 1, TriggerDetent = 0,
                    Stiffness = 140, SnapStiffness = 260, DampingRatio = 0.8, MaxSpeed = 3.5,
                    DetentPull = 0, DetentCapture = 0,
                }),
                Fire = Detent("FireLever", reset, new DetentSettings
                {
                    Min = 0, Max = 1, DetentStep = 1, ReturnDetent = 1, TriggerDetent = 0,
                    Stiffness = 120, SnapStiffness = 300, DampingRatio = 0.8, MaxSpeed = 3,
                    DetentPull = 0, DetentCapture = 0,
                }),
                Knob = Detent("ShellSelector", reset, KnobView.DefaultSettings(3)),
                Ring = Detent("DigitRing", reset, new DetentSettings
                {
                    Min = 0, Max = 10, DetentStep = 1, Cyclic = true,
                    Stiffness = 160, SnapStiffness = 700, DampingRatio = 0.9, MaxSpeed = 18,
                    DetentPull = 400, DetentCapture = 0.2,
                }),
                Switch = Detent("TrajectorySwitch", reset, SwitchView.DefaultSettings()),
                Cover = Detent("SafetyCover", reset, SwitchView.DefaultSettings()),
                Wheel = Asset<WheelTuning>("CorrectionWheel", reset, t => t.Apply(new WheelSettings
                {
                    Stiffness = 220, DampingRatio = 0.8, MaxSpeed = 600, Friction = 700,
                    TickEvery = 30, UnitsPerTurn = 1, Limited = true, MinValue = -5, MaxValue = 5,
                })),
            };
            AssetDatabase.SaveAssets();
            return set;
        }

        private static DetentTuning Detent(string assetName, bool reset, DetentSettings defaults) =>
            Asset<DetentTuning>(assetName, reset, t => t.Apply(defaults));

        private static T Asset<T>(string assetName, bool reset, System.Action<T> applyDefaults) where T : ScriptableObject
        {
            string path = $"{TuningFolder}/{assetName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                applyDefaults(asset);
                AssetDatabase.CreateAsset(asset, path);
            }
            else if (reset)
            {
                applyDefaults(asset);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        // --- Scene objects ---

        private static void CreateCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(0, 0, -10);
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = PlaceholderPalette.Room;
            go.AddComponent<AudioListener>();

            // 480x270 native pixels at 16 pixels per unit, rendered to a low-res texture and
            // scaled up by whole numbers, so every art pixel stays a crisp square.
            var pixelPerfect = go.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = PixelCanvas.PixelsPerUnit;
            pixelPerfect.refResolutionX = 480;
            pixelPerfect.refResolutionY = 270;
            pixelPerfect.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
            pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.Windowbox;
        }

        private static T Create<T>(string objectName, int x, int y, string title) where T : ControlView
        {
            var go = new GameObject(objectName);
            go.transform.position = Pixels(x, y);
            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var view = go.AddComponent<T>();
            Set(view, "_audio", audio);
            Set(view, "_title", title);
            return view;
        }

        private static DialView CreateDial(string objectName, int x, int y, System.Action<DialView> configure)
        {
            var go = new GameObject(objectName);
            go.transform.position = Pixels(x, y);
            var dial = go.AddComponent<DialView>();
            configure(dial);
            return dial;
        }

        private static CounterView CreateCounter(string objectName, int x, int y, string title, int digits)
        {
            var go = new GameObject(objectName);
            go.transform.position = Pixels(x, y);
            var counter = go.AddComponent<CounterView>();
            Set(counter, "_title", title);
            Set(counter, "_digits", digits);
            return counter;
        }

        /// <summary>The asset where real sound files go; empty slots keep the placeholders.</summary>
        private static void LoadOrCreateSoundBank()
        {
            const string path = "Assets/Resources/SoundBank.asset";
            if (AssetDatabase.LoadAssetAtPath<SoundBank>(path) != null) return;
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SoundBank>(), path);
            AssetDatabase.SaveAssets();
        }

        private static void CreateLamp(string objectName, int x, int y, ControlView control)
        {
            var go = new GameObject(objectName);
            go.transform.position = Pixels(x, y);
            go.AddComponent<SpriteRenderer>().sortingOrder = 2;
            Set(go.AddComponent<LampView>(), "_control", control);
        }

        private static void AddToBuildSettings(string path)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static Vector3 Pixels(int x, int y) =>
            new Vector3((float)x / PixelCanvas.PixelsPerUnit, (float)y / PixelCanvas.PixelsPerUnit, 0);

        /// <summary>Set a private [SerializeField] through the serialization system.</summary>
        private static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null)
            {
                Debug.LogError($"{target.GetType().Name} has no serialized field '{field}'.");
                return;
            }

            switch (value)
            {
                case Object reference: property.objectReferenceValue = reference; break;
                case string text: property.stringValue = text; break;
                case int number when property.propertyType == SerializedPropertyType.Enum: property.enumValueIndex = number; break;
                case int number: property.intValue = number; break;
                case float number: property.floatValue = number; break;
                case bool flag: property.boolValue = flag; break;
                default: Debug.LogError($"Unsupported value for '{field}'."); return;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
