using FairDawn.Presentation.Cards;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.GunHouse;
using FairDawn.Presentation.MagazineRoom;
using FairDawn.Simulation.Controls;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static FairDawn.Editor.SceneBuilding;

namespace FairDawn.Editor
{
    /// <summary>
    /// Builds the magazine (step 3). Menu: Fair Dawn / Build Magazine Scene. Until step 4 joins
    /// the rooms it is its own scene with a drill: magazine halves arrive in the card holder and a
    /// stand-in gun house fires after Ready. Layout in native pixels, origin in the middle.
    /// </summary>
    public static class MagazineSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Magazine.unity";

        [MenuItem("Fair Dawn/Build Magazine Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Leave Play mode before building the magazine scene.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            CreateGlobalLight();
            EnsureTuningFolder();

            var knobTuning = AssetDatabase.LoadAssetAtPath<DetentTuning>($"{TuningFolder}/ShellSelector.asset");

            // Stock counters across the top (GDD: one per shell, a subtotal, shells fired).
            var he = CreateCounter("HE Counter", -186, 100, "HE", 2);
            var ap = CreateCounter("AP Counter", -140, 100, "AP", 2);
            var ill = CreateCounter("ILL Counter", -94, 100, "ILL", 2);
            var total = CreateCounter("Total Counter", -36, 100, "TOTAL", 3);
            var fired = CreateCounter("Fired Counter", 24, 100, "FIRED", 3);

            // The card holder and the drill's result window on the left.
            var cardObject = new GameObject("Card Holder");
            cardObject.transform.position = Pixels(-180, 12);
            var cardAudio = cardObject.AddComponent<AudioSource>();
            cardAudio.playOnAwake = false;
            var card = cardObject.AddComponent<CardView>();
            Set(card, "_audio", cardAudio);
            Set(card, "_title", "MAG HALF");

            var resultsObject = new GameObject("Drill Window");
            resultsObject.transform.position = Pixels(-180, -88);
            var results = resultsObject.AddComponent<NumberWindowView>();
            Set(results, "_title", "DRILL");
            Set(results, "_width", 64);
            SetStrings(results, "_lineLabels", "LAST", "TIME", "SCORE");

            // Shell knob, charge lever, hoist lever: the order the hands work in, left to right.
            var shell = Create<KnobView>("Shell Knob", -86, 8, "SHELL");
            if (knobTuning != null) Set(shell, "_tuning", knobTuning);
            Set(shell, "_degreesPerUnit", 90f);
            SetStrings(shell, "_positionNames", "HE", "AP", "ILL");

            var charge = Create<LeverView>("Charge Lever", -22, 4, "CHARGE");
            Set(charge, "_tuning", Detent("ChargeLever", false, new DetentSettings
            {
                Min = 1, Max = 3, DetentStep = 1,
                Stiffness = 280, SnapStiffness = 900, DampingRatio = 0.9, MaxSpeed = 18,
                DetentPull = 120, DetentCapture = 0.2,
            }));
            Set(charge, "_startDetent", 2);
            Set(charge, "_pixelsPerUnit", 18);
            Set(charge, "_readout", (int)LeverView.ReadoutMode.None);

            var hoist = Create<LeverView>("Hoist Lever", 34, 4, "HOIST");
            Set(hoist, "_tuning", Detent("HoistLever", false, new DetentSettings
            {
                // The print lever's signed-off pull: heavy, springs back after the trigger.
                Min = 0, Max = 1, DetentStep = 1, ReturnDetent = 1, TriggerDetent = 0,
                Stiffness = 140, SnapStiffness = 260, DampingRatio = 0.8, MaxSpeed = 3.5,
                DetentPull = 0, DetentCapture = 0,
            }));
            Set(hoist, "_startDetent", 1);
            Set(hoist, "_pixelsPerUnit", 40);
            Set(hoist, "_labels", (int)LeverView.LabelMode.None);
            Set(hoist, "_readout", (int)LeverView.ReadoutMode.None);

            var shaftObject = new GameObject("Hoist Shaft");
            shaftObject.transform.position = Pixels(100, 4);
            var shaft = shaftObject.AddComponent<HoistShaftView>();

            // Ready latches down with its lamp lit, and springs up when the gun fires.
            var ready = Create<ButtonView>("Ready Button", 176, 4, "READY");
            Set(ready, "_latching", true);

            Help("Drill Help", -22, -96, "DRILL", 100, 50, "SET SHELL", "AND CHARGE", "PULL HOIST", "PRESS READY");

            // The controller connects the room to the simulation.
            var controllerObject = new GameObject("Magazine");
            var audio = controllerObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            var hoistAudio = controllerObject.AddComponent<AudioSource>();
            hoistAudio.playOnAwake = false;
            hoistAudio.loop = true;
            var controller = controllerObject.AddComponent<MagazineController>();
            Set(controller, "_tuning", AssetDatabase.LoadAssetAtPath<GunTuning>($"{TuningFolder}/GunTuning.asset"));
            Set(controller, "_shellKnob", shell);
            Set(controller, "_chargeLever", charge);
            Set(controller, "_hoistLever", hoist);
            Set(controller, "_readyButton", ready);
            Set(controller, "_card", card);
            Set(controller, "_shaft", shaft);
            Set(controller, "_heCounter", he);
            Set(controller, "_apCounter", ap);
            Set(controller, "_illCounter", ill);
            Set(controller, "_totalCounter", total);
            Set(controller, "_firedCounter", fired);
            Set(controller, "_results", results);
            Set(controller, "_audio", audio);
            Set(controller, "_hoistAudio", hoistAudio);

            LoadOrCreateSoundBank();
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath, first: false); // the command post stays the scene a build opens
            Debug.Log($"Magazine scene built at {ScenePath}.");
        }

        private static void Help(string objectName, int x, int y, string title, int width, int height, params string[] lines)
        {
            var help = new GameObject(objectName);
            help.transform.position = Pixels(x, y);
            var plate = help.AddComponent<PlateView>();
            Set(plate, "_title", title);
            Set(plate, "_width", width);
            Set(plate, "_height", height);
            var text = new GameObject(objectName + " Text");
            text.transform.SetParent(help.transform, false);
            text.transform.localPosition = Pixels(0, 5);
            SetStrings(text.AddComponent<EngravingView>(), "_lines", lines);
        }

        private static void SetStrings(Object target, string field, params string[] values)
        {
            var so = new SerializedObject(target);
            var array = so.FindProperty(field);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).stringValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
