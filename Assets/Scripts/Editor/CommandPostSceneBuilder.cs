using FairDawn.Presentation.Cards;
using FairDawn.Presentation.Chart;
using FairDawn.Presentation.CommandPost;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Desk;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.GunHouse;
using FairDawn.Presentation.Intercom;
using FairDawn.Presentation.Ships;
using FairDawn.Simulation.Ships;
using FairDawn.Simulation.Controls;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static FairDawn.Editor.SceneBuilding;

namespace FairDawn.Editor
{
    /// <summary>
    /// Builds the command post (steps 0 and 2). Menu: Fair Dawn / Build Command Post Scene.
    /// The room is taller than the screen: the chart desk on top (camera at 0), the fire-control
    /// computer below (camera 160 px lower), and a strip both views share with the scratch pad,
    /// the intercom and the view switch. Layout in native pixels, origin in the chart view's middle.
    /// </summary>
    public static class CommandPostSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/CommandPost.unity";

        [MenuItem("Fair Dawn/Build Command Post Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Leave Play mode before building the command post scene.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            CreateGlobalLight();
            Populate(null);

            LoadOrCreateSoundBank();
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log($"Command post scene built at {ScenePath}.");
        }

        /// <summary>What the ship scene needs from the command post to wire the frame and the rails.</summary>
        internal sealed class Parts
        {
            public ViewRail View;
            public IntercomView Intercom;
        }

        /// <summary>
        /// Creates the room's objects in the open scene, around the origin. With a ship the room joins
        /// it: no stand-in gun (FIRE, LAID, READY, FIRED), but the two tube stations under the chart,
        /// and the view rail leaves the camera to the room rail.
        /// </summary>
        internal static Parts Populate(ShipHost ship)
        {
            EnsureTuningFolder();

            // Knobs and rings share the feel-tested tuning of the bench's shell knob and digit rings.
            var knobTuning = AssetDatabase.LoadAssetAtPath<DetentTuning>($"{TuningFolder}/ShellSelector.asset");
            var ringTuning = AssetDatabase.LoadAssetAtPath<DetentTuning>($"{TuningFolder}/DigitRing.asset");

            // --- Chart view, laid out as GDD section 4: intercom left, chart in the middle, printer
            // and tubes right, tools in a drawer on the chart. The strip under the chart (scratch pad,
            // bin, view switch) and the printer are also seen from the computer view below. ---
            // The room's wall behind both views, and a pipe run through the gap under the frame.
            Bulkhead(0, -80, 480, 430, 5);
            // The intercom runs most of the way down the left: more of the day's messages stay readable.
            var intercom = Create<IntercomView>("Intercom", -195, 22, "INTERCOM");
            Set(intercom, "_height", 220);

            var chart = Create<ChartView>("Chart", -15, 38, "CHART");
            Set(chart, "_width", 256);
            Set(chart, "_height", 168);

            // The tool drawer on the chart's right edge; its tools ride on its panel.
            var drawer = Create<ToolDrawerView>("Tool Drawer", 113, 35, "TOOLS");
            Set(drawer, "_panelWidth", 84);
            Set(drawer, "_panelHeight", 170);
            var panel = new GameObject("Panel").transform;
            panel.SetParent(drawer.transform, false);
            panel.localPosition = Pixels(-43, 0);
            Transform InDrawer(Component c) { c.transform.SetParent(panel, true); return c.transform; }

            var readoutObject = new GameObject("Grid Reference Window");
            readoutObject.transform.position = Pixels(70, 94);
            var readout = readoutObject.AddComponent<NumberWindowView>();
            Set(readout, "_title", "GRID REF");
            Set(readout, "_width", 64);
            SetStrings(readout, "_lineLabels", "POS", "MARK", "SQR");
            InDrawer(readout);

            var lineRings = Rings("Line Bearing Rings", 70, 50, "BRG LINE", 4, 1, ringTuning);
            InDrawer(lineRings);

            var tool = Create<LatchButtonsView>("Tool Keys", 70, 8, "TOOL");
            SetStrings(tool, "_labels", "MRK", "RUL", "BRG");
            InDrawer(tool);
            var marker = Create<LatchButtonsView>("Marker Keys", 70, -25, "MARKER");
            SetStrings(marker, "_labels", "SHP", "OBS", "TGT");
            InDrawer(marker);

            Set(chart, "_readout", readout);
            Set(chart, "_toolKnob", tool);
            Set(chart, "_markerKnob", marker);
            Set(chart, "_bearingRings", lineRings);

            // PLOT: dial the grid reference from an order (F5 80 20) and press PLOT; the marker
            // drops exactly there and the chart glides to it. In the gap under the frame.
            Stencil("FIRE CONTROL", 178, 90);
            var plot = Rings("Plot Rings", 165, 62, "PLOT GRID REF", 6, 0, ringTuning);
            SetStrings(plot, "_ringSymbols", "ABCDEFGHIJ", "", "", "", "", "");
            Set(plot, "_groupAfter", new[] { 1, 3 });
            Set(plot, "_keyLabel", "PLOT");
            Set(chart, "_plotRings", plot);

            // --- Strip under the chart, seen from both views ---
            var pad = Create<ScratchPadView>("Scratch Pad", -104, -98, "");
            Set(pad, "_chart", chart);

            // The desk: intercom items torn off the printer lie on the chart, readable; bin bottom left.
            var deskObject = new GameObject("Desk");
            var deskAudio = deskObject.AddComponent<AudioSource>();
            deskAudio.playOnAwake = false;
            var desk = deskObject.AddComponent<WorkZoneView>();
            Set(desk, "_audio", deskAudio);
            Set(desk, "_binCentre", new Vector2Int(-158, -114)); // beside the rulebook slot, under the intercom
            Set(desk, "_ship", ship);
            Set(intercom, "_workZone", desk);

            // The orders desk (GDD 4.4): the rulebook's slot under the intercom, the stamp drawer
            // under the chart. Without a campaign both stay empty and shut.
            var rulebook = Create<RulebookSlotView>("Rulebook Slot", -207, -114, "RULEBOOK");
            Set(rulebook, "_ship", ship);
            Set(rulebook, "_zone", desk);
            var stamps = Create<StampDrawerView>("Stamp Drawer", 0, -100, "STAMPS");
            Set(stamps, "_ship", ship);
            Set(stamps, "_zone", desk);

            var view = Create<SwitchView>("View Switch", 90, -100, "VIEW");
            Set(view, "_upName", "CHART");
            Set(view, "_downName", "COMP");
            Set(view, "_startDetent", 1);

            // --- Fire-control computer ---
            // Four consoles left to right in the order a fire order is worked out: the target from
            // the scratch pad, the weather, the corrections from the splash reports, the ammunition.
            Console("TARGET", -239, -136, 96, 160);
            Console("", -141, -136, 84, 160); // WIND: its two controls say so; a nameplate would not fit over the knob
            Console("CORRECTIONS", -55, -136, 172, 160);
            Console("AMMUNITION", 119, -136, 120, 160);

            var bearing = Rings("Target Bearing Rings", -191, -182, "TGT BRG", 4, 1, ringTuning);
            var range = Rings("Target Range Rings", -191, -244, "TGT RNG M", 5, 0, ringTuning);

            var windDirection = Create<KnobView>("Wind Direction Dial", -99, -172, "WIND FROM");
            Set(windDirection, "_tuning", Detent("WindDirectionDial", false, KnobView.DefaultSettings(8)));
            Set(windDirection, "_degreesPerUnit", 45f);
            Set(windDirection, "_angleOffset", 157.5f); // N at the top, clockwise round to NW
            SetStrings(windDirection, "_positionNames", "N", "NE", "E", "SE", "S", "SW", "W", "NW");
            Set(windDirection, "_startDetent", 4);

            // The LOW/HIGH trajectory switch waits until the high arc has a use (land to fire over,
            // step 5); the computer fires the low arc meanwhile.

            // Shell knob and charge lever (step 3). The red CHARGE lamp lights while the bags set on the
            // lever cannot reach the entered range (GDD section 4).
            var shell = Create<KnobView>("Shell Knob", 153, -186, "SHELL");
            if (knobTuning != null) Set(shell, "_tuning", knobTuning);
            Set(shell, "_degreesPerUnit", 90f);
            SetStrings(shell, "_positionNames", "HE", "AP", "ILL");

            var charge = Create<LeverView>("Charge Lever", 213, -186, "CHARGE");
            Set(charge, "_tuning", Detent("ChargeLever", false, new DetentSettings
            {
                Min = 1, Max = 3, DetentStep = 1,
                Stiffness = 280, SnapStiffness = 900, DampingRatio = 0.9, MaxSpeed = 18,
                DetentPull = 120, DetentCapture = 0.2,
            }));
            Set(charge, "_startDetent", 2);
            Set(charge, "_pixelsPerUnit", 18);
            Set(charge, "_readout", (int)LeverView.ReadoutMode.None);
            var chargeLamp = CreateLampOnPlate("Charge", 213, -252, "LOW");
            // How far each charge throws the shell on the knob, along the entered bearing and wind.
            var reachObject = new GameObject("Reach Window");
            reachObject.transform.position = Pixels(155, -250);
            var reach = reachObject.AddComponent<NumberWindowView>();
            Set(reach, "_title", "REACH M");
            Set(reach, "_width", 60);
            SetStrings(reach, "_lineLabels", "CH1", "CH2", "CH3"); // right under the lever it warns about
            Set(chargeLamp, "_red", true);

            var print = Create<LeverView>("Print Lever", 140, -90, "PRINT"); // right of the chart, seen from both views, under the frame
            var printTuning = AssetDatabase.LoadAssetAtPath<DetentTuning>($"{TuningFolder}/PrintLever.asset");
            if (printTuning != null) Set(print, "_tuning", printTuning);
            Set(print, "_startDetent", 1);
            Set(print, "_pixelsPerUnit", 40);
            Set(print, "_labels", (int)LeverView.LabelMode.None);
            Set(print, "_readout", (int)LeverView.ReadoutMode.None);
            Set(print, "_triggerSound", (int)LeverView.TriggerSound.Print);

            var cardObject = new GameObject("Card Printer");
            cardObject.transform.position = Pixels(205, -95); // its top clears the frame in the computer view
            var cardAudio = cardObject.AddComponent<AudioSource>();
            cardAudio.playOnAwake = false;
            var card = cardObject.AddComponent<CardView>();
            Set(card, "_audio", cardAudio);
            Set(card, "_title", "FIRE ORDER");

            var windSpeed = Wheel("Wind Speed Wheel", -99, -238, "WIND M/S", "WindSpeedWheel",
                new WheelSettings
                {
                    Stiffness = 220, DampingRatio = 0.8, MaxSpeed = 600, Friction = 6000,
                    TickEvery = 36, UnitsPerTurn = 10, Limited = true, MinValue = 0, MaxValue = 30,
                }, "0");
            var add = Wheel("Range Correction Wheel", -13, -238, "ADD/DROP M", "RangeCorrectionWheel", Correction(), "+0;-0;0");
            var right = Wheel("Lateral Correction Wheel", 75, -238, "RIGHT/LEFT M", "LateralCorrectionWheel", Correction(), "R0;L0;0"); // R40 or L40: no sign to remember

            // The splash report on the intercom says where the shot fell; the wheels move the aim the
            // other way. The stand-in gun crew (FIRE, LAID) needs no note: it lays to the newest card.
            // A key over each wheel: what the splash report says, and which way to turn it.
            Help("Range Correction Key", -13, -180, "REPORT > WHEEL", 80, 46, "OVER > DROP", "SHORT > ADD", "SAME METRES");
            Help("Lateral Correction Key", 75, -180, "REPORT > WHEEL", 80, 46, "LEFT > RIGHT", "RIGHT > LEFT", "SAME METRES");
            // The wheels count only what to add to the last card; they zero when a card prints.
            ButtonView fire = null;
            LampView laid = null, ready = null;
            CounterView fired = null;
            if (ship == null)
            {
                // Stand-in gun until the rooms share one ship (the ship scene).
                fire = Create<ButtonView>("Fire Button", 150, 30, "FIRE");
                Set(fire, "_latching", false);
                laid = CreateLampOnPlate("Laid", 200, 50, "LAID");
                ready = CreateLampOnPlate("Ready", 200, 20, "READY");
                fired = CreateCounter("Fired Counter", 200, -12, "FIRED", 3);
            }
            else
            {
                // The two tubes, under the card printer where the stand-in gun was: drag each half of
                // a printed card into its tube (GDD: next to the printer).
                // Right above the printer, so a printed card's halves land where the card comes out.
                // Each tube's pipe leaves the mouth for its room, off the right edge.
                Tube("Gun Tube", 180, 14, "GUN TUBE", ship, HalfKind.Gun);
                Tube("Magazine Tube", 180, -31, "MAG TUBE", ship, HalfKind.Magazine);
                Pipe(208, 16, 36, false, thickness: 10);
                Pipe(208, -29, 36, false, thickness: 10);
            }

            // --- Controller and camera rail ---
            var controllerObject = new GameObject("Command Post");
            var audio = controllerObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            var controller = controllerObject.AddComponent<CommandPostController>();
            if (ship != null)
            {
                Set(controller, "_ship", ship);
                Set(controller, "_hiddenChance", 0.34f); // about one target in three known only from bearings
            }
            Set(controller, "_tuning", AssetDatabase.LoadAssetAtPath<GunTuning>($"{TuningFolder}/GunTuning.asset"));
            Set(controller, "_chart", chart);
            Set(controller, "_intercom", intercom);
            Set(controller, "_bearingRings", bearing);
            Set(controller, "_rangeRings", range);
            Set(controller, "_windDirection", windDirection);
            Set(controller, "_windSpeed", windSpeed);
            Set(controller, "_rangeCorrection", add);
            Set(controller, "_lateralCorrection", right);
            Set(controller, "_printLever", print);
            Set(controller, "_card", card);
            Set(controller, "_shellKnob", shell);
            Set(controller, "_chargeLever", charge);
            Set(controller, "_chargeLamp", chargeLamp);
            Set(controller, "_reachWindow", reach);
            Set(controller, "_readyLamp", ready);
            Set(controller, "_fireButton", fire);
            Set(controller, "_laidLamp", laid);
            Set(controller, "_firedCounter", fired);
            Set(controller, "_audio", audio);

            var camera = Camera.main.gameObject;
            var railAudio = camera.AddComponent<AudioSource>();
            railAudio.playOnAwake = false;
            var rail = camera.AddComponent<ViewRail>();
            Set(rail, "_switch", view);
            Set(rail, "_audio", railAudio);
            if (ship != null) Set(rail, "_moveCamera", false);
            return new Parts { View = rail, Intercom = intercom };
        }

        private static void Tube(string objectName, int x, int y, string title, ShipHost ship, HalfKind kind)
        {
            var station = Create<TubeStationView>(objectName, x, y, title);
            Set(station, "_ship", ship);
            Set(station, "_kind", (int)kind);
        }

        private static DigitRingsView Rings(string objectName, int x, int y, string title, int rings, int decimals, DetentTuning tuning)
        {
            var view = Create<DigitRingsView>(objectName, x, y, title);
            if (tuning != null) Set(view, "_tuning", tuning);
            Set(view, "_rings", rings);
            Set(view, "_decimals", decimals);
            return view;
        }

        private static WheelView Wheel(string objectName, int x, int y, string title, string asset, WheelSettings defaults, string format)
        {
            var view = Create<WheelView>(objectName, x, y, title);
            Set(view, "_tuning", Asset<WheelTuning>(asset, false, t => t.Apply(defaults)));
            Set(view, "_format", format);
            return view;
        }

        /// <summary>200 m per turn, a tick every 25 m, end stops at plus and minus 1000 m; barely coasts.</summary>
        private static WheelSettings Correction() => new WheelSettings
        {
            Stiffness = 220, DampingRatio = 0.8, MaxSpeed = 600, Friction = 6000,
            TickEvery = 45, UnitsPerTurn = 200, Limited = true, MinValue = -1000, MaxValue = 1000,
        };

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
