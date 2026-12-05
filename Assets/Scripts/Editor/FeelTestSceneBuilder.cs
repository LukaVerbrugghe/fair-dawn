using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Placeholder;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FairDawn.Editor
{
    /// <summary>
    /// Builds the lever feel-test scene from code, so the scene never has to be edited by hand.
    /// Menu: Fair Dawn / Build Feel Test Scene. Running it again rebuilds the scene from scratch
    /// but keeps the tuning asset (and its values).
    /// </summary>
    public static class FeelTestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/FeelTest.unity";
        private const string TuningFolder = "Assets/Data/Tuning";
        private const string TuningPath = TuningFolder + "/GunElevationLever.asset";

        [MenuItem("Fair Dawn/Build Feel Test Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Leave Play mode before building the feel-test scene.");
                return;
            }

            var tuning = LoadOrCreateTuning();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera();

            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;

            var leverObject = new GameObject("Elevation Lever");
            var audio = leverObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            var lever = leverObject.AddComponent<LeverView>();
            SetField(lever, "_tuning", tuning);
            SetField(lever, "_audio", audio);

            var lampObject = new GameObject("Laid Lamp");
            lampObject.transform.position = Pixels(26, 20);
            lampObject.AddComponent<SpriteRenderer>().sortingOrder = 1;
            SetField(lampObject.AddComponent<LampView>(), "_lever", lever);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Selection.activeObject = tuning;
            Debug.Log($"Feel-test scene built at {ScenePath}. Tuning: {TuningPath}");
        }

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

        private static LeverTuning LoadOrCreateTuning()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<LeverTuning>(TuningPath);
            if (tuning != null) return tuning;

            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder(TuningFolder)) AssetDatabase.CreateFolder("Assets/Data", "Tuning");
            tuning = ScriptableObject.CreateInstance<LeverTuning>();
            AssetDatabase.CreateAsset(tuning, TuningPath);
            AssetDatabase.SaveAssets();
            return tuning;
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

        private static void SetField(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null)
            {
                Debug.LogError($"{target.GetType().Name} has no serialized field '{field}'.");
                return;
            }
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
