using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using FairDawn.Presentation.Decor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FairDawn.Editor
{
    /// <summary>Shared helpers for the editor scripts that build scenes from code.</summary>
    internal static class SceneBuilding
    {
        internal const string TuningFolder = "Assets/Data/Tuning";

        internal static void EnsureTuningFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder(TuningFolder)) AssetDatabase.CreateFolder("Assets/Data", "Tuning");
        }

        internal static void CreateGlobalLight()
        {
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
        }

        internal static DetentTuning Detent(string assetName, bool reset, DetentSettings defaults) =>
            Asset<DetentTuning>(assetName, reset, t => t.Apply(defaults));

        internal static T Asset<T>(string assetName, bool reset, System.Action<T> applyDefaults) where T : ScriptableObject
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

        internal static void CreateCamera()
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

        internal static T Create<T>(string objectName, int x, int y, string title) where T : ControlView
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

        internal static DialView CreateDial(string objectName, int x, int y, System.Action<DialView> configure)
        {
            var go = new GameObject(objectName);
            go.transform.position = Pixels(x, y);
            var dial = go.AddComponent<DialView>();
            configure(dial);
            return dial;
        }

        internal static CounterView CreateCounter(string objectName, int x, int y, string title, int digits)
        {
            var go = new GameObject(objectName);
            go.transform.position = Pixels(x, y);
            var counter = go.AddComponent<CounterView>();
            Set(counter, "_title", title);
            Set(counter, "_digits", digits);
            return counter;
        }

        /// <summary>The asset where real sound files go; empty slots keep the placeholders.</summary>
        internal static void LoadOrCreateSoundBank()
        {
            const string path = "Assets/Resources/SoundBank.asset";
            if (AssetDatabase.LoadAssetAtPath<SoundBank>(path) != null) return;
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SoundBank>(), path);
            AssetDatabase.SaveAssets();
        }

        internal static void CreateLamp(string objectName, int x, int y, ControlView control)
        {
            var go = new GameObject(objectName);
            go.transform.position = Pixels(x, y);
            go.AddComponent<SpriteRenderer>().sortingOrder = 2;
            Set(go.AddComponent<LampView>(), "_control", control);
        }

        /// <summary>A lamp on a small riveted plate with its name engraved under it.</summary>
        internal static LampView CreateLampOnPlate(string objectName, int x, int y, string title)
        {
            var plate = new GameObject(objectName + " Plate");
            plate.transform.position = Pixels(x, y);
            var plateView = plate.AddComponent<PlateView>();
            Set(plateView, "_title", title);
            Set(plateView, "_width", 32);
            Set(plateView, "_height", 26);

            var lamp = new GameObject(objectName + " Lamp");
            lamp.transform.SetParent(plate.transform, false);
            lamp.transform.localPosition = Pixels(0, 4);
            lamp.AddComponent<SpriteRenderer>().sortingOrder = 2;
            return lamp.AddComponent<LampView>();
        }

        /// <summary>Adds the scene to the build; <paramref name="first"/> makes it the one a build starts in.</summary>
        internal static void AddToBuildSettings(string path, bool first = true)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            if (first) scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            else scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // --- Room dressing (FairDawn.Presentation.Decor) ---

        internal static void Bulkhead(int x, int y, int width, int height, int seed)
        {
            var view = Decor<BulkheadView>("Bulkhead", x, y);
            Set(view, "_width", width);
            Set(view, "_height", height);
            Set(view, "_seed", seed);
        }

        /// <summary>A console by its edges: left, top, width and height in native pixels.</summary>
        internal static void Console(string title, int left, int top, int width, int height)
        {
            var view = Decor<ConsoleView>(title + " Console", left + width / 2, top - height / 2);
            Set(view, "_title", title);
            Set(view, "_width", width);
            Set(view, "_height", height);
        }

        /// <summary>A pipe from (x, y) along +x (or +y when vertical), <paramref name="valveAt"/> pixels from its start.</summary>
        internal static void Pipe(int x, int y, int length, bool vertical, int valveAt = -1, int thickness = 6)
        {
            var view = Decor<PipeView>("Pipe", vertical ? x : x + length / 2, vertical ? y + length / 2 : y);
            Set(view, "_length", length);
            Set(view, "_vertical", vertical);
            Set(view, "_valveAt", valveAt);
            Set(view, "_thickness", thickness);
        }

        internal static void Stencil(string text, int x, int y, int scale = 2, bool hazard = false, bool red = false)
        {
            var view = Decor<StencilView>("Stencil " + text, x, y);
            Set(view, "_text", text);
            Set(view, "_scale", scale);
            Set(view, "_hazardStripe", hazard);
            Set(view, "_red", red);
        }

        private static T Decor<T>(string objectName, int x, int y) where T : DecorView
        {
            var go = new GameObject(objectName);
            go.transform.position = Pixels(x, y);
            return go.AddComponent<T>();
        }

        internal static Vector3 Pixels(int x, int y) =>
            new Vector3((float)x / PixelCanvas.PixelsPerUnit, (float)y / PixelCanvas.PixelsPerUnit, 0);

        /// <summary>Set a private [SerializeField] through the serialization system.</summary>
        internal static void Set(Object target, string field, object value)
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
                case null when property.propertyType == SerializedPropertyType.ObjectReference: property.objectReferenceValue = null; break;
                case Object reference: property.objectReferenceValue = reference; break;
                case Object[] references:
                    property.arraySize = references.Length;
                    for (int i = 0; i < references.Length; i++)
                        property.GetArrayElementAtIndex(i).objectReferenceValue = references[i];
                    break;
                case string text: property.stringValue = text; break;
                case int number when property.propertyType == SerializedPropertyType.Enum: property.enumValueIndex = number; break;
                case int number: property.intValue = number; break;
                case float number: property.floatValue = number; break;
                case bool flag: property.boolValue = flag; break;
                case Vector2Int v: property.vector2IntValue = v; break;
                case int[] ints:
                    property.arraySize = ints.Length;
                    for (int i = 0; i < ints.Length; i++) property.GetArrayElementAtIndex(i).intValue = ints[i];
                    break;
                default: Debug.LogError($"Unsupported value for '{field}'."); return;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
