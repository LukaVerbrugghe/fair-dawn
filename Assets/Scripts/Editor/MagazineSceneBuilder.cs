using FairDawn.Presentation.Cards;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.GunHouse;
using FairDawn.Presentation.MagazineRoom;
using FairDawn.Presentation.Ships;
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
            Populate(null);

            LoadOrCreateSoundBank();
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath, first: false); // the command post stays the scene a build opens
            Debug.Log($"Magazine scene built at {ScenePath}.");
        }

        /// <summary>
        /// Creates the room's objects in the open scene, around the origin. With a ship the halves
        /// come by tube and the gun house fires: no drill window.
        /// </summary>
        internal static void Populate(ShipHost ship)
        {
            EnsureTuningFolder();

            var knobTuning = AssetDatabase.LoadAssetAtPath<DetentTuning>($"{TuningFolder}/ShellSelector.asset");

            // Dressing: the STOCK console along the top (left of the frame on the ship), then three
            // consoles in loading order: ORDER (the card half and how to load), LOADING (the hand
            // controls left to right as they are worked), HOIST (the shaft and Ready). A hazard band
            // runs along the deck.
            Bulkhead(0, 0, 480, 270, 23);
            Console("STOCK", -236, 131, ship != null ? 348 : 472, 62);
            Console("ORDER", -236, 63, 106, 163);
            Console("LOADING", -124, 63, 246, 163);
            Console("HOIST", 128, 63, 108, 163);
            Stencil("NO NAKED LIGHTS", -150, -116, hazard: true, red: true);
            // The deck pipe comes up through the floor and runs off to the right.
            Pipe(-14, -112, 254, false, valveAt: 184);
            Pipe(-14, -140, 31, true);
            // Lore lettering in the corner under the frame.
            if (ship != null)
            {
                Stencil("AURORA IND", 178, 88);
                Stencil("BUILT 1940  IBS 43-B", 178, 74, scale: 1);
            }

            // Stock counters (GDD: one per shell, a subtotal, shells fired).
            // Three more shutters wait for shell types still to come (GDD: other shells later).
            var he = CreateCounter("HE Counter", -211, 98, "HE", 2);
            var ap = CreateCounter("AP Counter", -173, 98, "AP", 2);
            var ill = CreateCounter("ILL Counter", -135, 98, "ILL", 2);
            for (int i = 0; i < 3; i++)
                Set(CreateCounter($"Spare Counter {i + 1}", -97 + i * 38, 98, "---", 2), "_locked", true);
            var total = CreateCounter("Total Counter", 25, 98, "TOTAL", 3);
            var fired = CreateCounter("Fired Counter", 76, 98, "FIRED", 3);

            // The card holder, with the drill's result window up in the stock console off the ship.
            var cardObject = new GameObject("Card Holder");
            cardObject.transform.position = Pixels(-183, 9);
            var cardAudio = cardObject.AddComponent<AudioSource>();
            cardAudio.playOnAwake = false;
            var card = cardObject.AddComponent<CardView>();
            Set(card, "_audio", cardAudio);
            Set(card, "_title", "MAG HALF");

            NumberWindowView results = null;
            if (ship == null)
            {
                var resultsObject = new GameObject("Drill Window");
                resultsObject.transform.position = Pixels(160, 98);
                results = resultsObject.AddComponent<NumberWindowView>();
                Set(results, "_title", "DRILL");
                Set(results, "_width", 64);
                SetStrings(results, "_lineLabels", "LAST", "TIME", "SCORE");
            }

            // The hand controls in the order they are worked: flash door, shell knob, tray lever and
            // bag across the top, the cage window and EMPTY under them; the hoist lever and Ready sit
            // in the hoist console by the shaft. Earlier order, left to right: flash door, shell knob,
            // tray lever, bag button (one press per bag; EMPTY clears a wrong load), hoist, Ready.
            var door = Create<SwitchView>("Flash Door Switch", -89, 19, "FLASH DOOR");
            Set(door, "_upName", "SHUT");
            Set(door, "_downName", "OPEN");
            Set(door, "_startDetent", 1);

            var shell = Create<KnobView>("Shell Knob", -24, 18, "SHELL");
            if (knobTuning != null) Set(shell, "_tuning", knobTuning);
            Set(shell, "_degreesPerUnit", 90f);
            SetStrings(shell, "_positionNames", "HE", "AP", "ILL");

            var tray = Create<LeverView>("Tray Lever", 37, 17, "TRAY");
            Set(tray, "_tuning", Detent("TrayLever", false, new DetentSettings
            {
                // Like the print lever, a little lighter: it only tips a shell out of its rack.
                Min = 0, Max = 1, DetentStep = 1, ReturnDetent = 1, TriggerDetent = 0,
                Stiffness = 160, SnapStiffness = 280, DampingRatio = 0.8, MaxSpeed = 4,
                DetentPull = 0, DetentCapture = 0,
            }));
            Set(tray, "_startDetent", 1);
            Set(tray, "_pixelsPerUnit", 40);
            Set(tray, "_labels", (int)LeverView.LabelMode.None);
            Set(tray, "_readout", (int)LeverView.ReadoutMode.None);

            var bag = Create<ButtonView>("Bag Button", 85, 12, "BAG");
            Set(bag, "_latching", false);
            var empty = Create<ButtonView>("Empty Button", 85, -56, "EMPTY");
            Set(empty, "_latching", false);

            var hoist = Create<LeverView>("Hoist Lever", 211, 16, "HOIST");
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
            shaftObject.transform.position = Pixels(152, -21);
            var shaft = shaftObject.AddComponent<HoistShaftView>();

            var cageObject = new GameObject("Cage Window");
            cageObject.transform.position = Pixels(-27, -54);
            var cage = cageObject.AddComponent<NumberWindowView>();
            Set(cage, "_title", "CAGE");
            Set(cage, "_width", 150);
            SetStrings(cage, "_lineLabels", "SHELL", "BAGS", "");

            // Ready latches down with its lamp lit, and springs up when the gun fires.
            var ready = Create<ButtonView>("Ready Button", 211, -60, "READY");
            Set(ready, "_latching", true);

            Help("Drill Help", -183, -64, ship == null ? "DRILL" : "HOW TO LOAD", 94, 50, "OPEN DOOR  TRAY", "BAG PER CHARGE", "SHUT DOOR  HOIST", "PRESS READY");

            // The controller connects the room to the simulation.
            var controllerObject = new GameObject("Magazine");
            var audio = controllerObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            var hoistAudio = controllerObject.AddComponent<AudioSource>();
            hoistAudio.playOnAwake = false;
            hoistAudio.loop = true;
            var controller = controllerObject.AddComponent<MagazineController>();
            if (ship != null) Set(controller, "_ship", ship);
            Set(controller, "_tuning", AssetDatabase.LoadAssetAtPath<GunTuning>($"{TuningFolder}/GunTuning.asset"));
            Set(controller, "_flashDoor", door);
            Set(controller, "_shellKnob", shell);
            Set(controller, "_trayLever", tray);
            Set(controller, "_bagButton", bag);
            Set(controller, "_emptyButton", empty);
            Set(controller, "_hoistLever", hoist);
            Set(controller, "_cageWindow", cage);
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
