using FairDawn.Presentation.Chart;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static FairDawn.Editor.SceneBuilding;

namespace FairDawn.Editor
{
    /// <summary>
    /// Builds the step 0 scene: the command post's work zone with the gridded chart, its tool and
    /// marker knobs, the bearing rings for the line tool, a grid reference window and the scratch
    /// pad. Menu: Fair Dawn / Build Command Post Scene. The computer, printers and tubes join it in
    /// later steps.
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

            // The knobs and rings share the feel-tested tuning of the bench's shell knob and digit rings.
            var knobTuning = AssetDatabase.LoadAssetAtPath<DetentTuning>($"{TuningFolder}/ShellSelector.asset");
            var ringTuning = AssetDatabase.LoadAssetAtPath<DetentTuning>($"{TuningFolder}/DigitRing.asset");

            var readoutObject = new GameObject("Grid Reference Window");
            readoutObject.transform.position = Pixels(96, 104);
            var readout = readoutObject.AddComponent<NumberWindowView>();
            Set(readout, "_title", "GRID REF");
            Set(readout, "_width", 64);
            SetLabels(readout, "_lineLabels", "POS", "MARK", "SQR");

            var rings = Create<DigitRingsView>("Line Bearing Rings", 186, 102, "BRG LINE");
            if (ringTuning != null) Set(rings, "_tuning", ringTuning);
            Set(rings, "_rings", 4); // 000.0 to 359.9: tenths keep the bearing error inside the hit radius
            Set(rings, "_decimals", 1);

            var tool = Create<KnobView>("Tool Knob", 94, 36, "TOOL");
            if (knobTuning != null) Set(tool, "_tuning", knobTuning);
            Set(tool, "_degreesPerUnit", 90f); // room for three-letter labels beside the knob
            SetLabels(tool, "_positionNames", "MRK", "RUL", "BRG");

            var marker = Create<KnobView>("Marker Knob", 176, 36, "MARKER");
            if (knobTuning != null) Set(marker, "_tuning", knobTuning);
            Set(marker, "_degreesPerUnit", 90f);
            SetLabels(marker, "_positionNames", "SHP", "OBS", "TGT");

            var chart = Create<ChartView>("Chart", -92, 3, "CHART");
            Set(chart, "_width", 280);
            Set(chart, "_height", 210);
            Set(chart, "_readout", readout);
            Set(chart, "_toolKnob", tool);
            Set(chart, "_markerKnob", marker);
            Set(chart, "_bearingRings", rings);

            var pad = Create<ScratchPadView>("Scratch Pad", 100, -76, "");
            Set(pad, "_chart", chart);

            var help = new GameObject("Help Plate");
            help.transform.position = Pixels(190, -76);
            var plate = help.AddComponent<PlateView>();
            Set(plate, "_title", "SCROLL ZOOM");
            Set(plate, "_width", 78);
            Set(plate, "_height", 72);
            CreateHelpText(help.transform);

            LoadOrCreateSoundBank();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log($"Command post scene built at {ScenePath}.");
        }

        private static void SetLabels(Object target, string field, params string[] labels)
        {
            var so = new SerializedObject(target);
            var array = so.FindProperty(field);
            array.arraySize = labels.Length;
            for (int i = 0; i < labels.Length; i++) array.GetArrayElementAtIndex(i).stringValue = labels[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Engraved lines on the help plate: how the chart's mouse buttons work.</summary>
        private static void CreateHelpText(Transform parent)
        {
            var text = new GameObject("Help Text");
            text.transform.SetParent(parent, false);
            text.transform.localPosition = Pixels(0, 5);
            var engraving = text.AddComponent<EngravingView>();
            SetLabels(engraving, "_lines", "CLICK  USE TOOL", "R-DRAG MOVE MAP", "R-CLICK ERASE", "CLICK PAD  TEAR");
        }
    }
}
