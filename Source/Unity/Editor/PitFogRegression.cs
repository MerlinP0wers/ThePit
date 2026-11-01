using System;
using System.IO;
using Newtonsoft.Json.Linq;
using ThunderRoad.AssetSorcery;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Render the actual desktop-export shader, whose fog directives differ from the
// editor shader. Temporary objects/materials never enter the packaged scene.
public static class PitFogRegression
{
    public static void Run(string sourceRoot)
    {
        bool editorMode = AssetSorceryPlatform.GetEditorMode();
        bool fog = RenderSettings.fog;
        var mode = RenderSettings.fogMode;
        float start = RenderSettings.fogStartDistance, end = RenderSettings.fogEndDistance;
        var color = RenderSettings.fogColor;
        var previous = RenderTexture.active;
        bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
        Shader shader = null;
        GameObject root = null;
        RenderTexture rt = null;
        var materials = new Material[3];
        AssetSorceryShaderAsset package = null;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            package = AssetSorceryShader.GetPackageFromPath("Assets/SDK/Shadowood/LitMoss/LitMoss-ASshader.ASshader");
            AssetSorceryPlatform.SetEditorMode(false, false);
            string desktop = AssetSorceryShader.ProcessShaderSource(false, AssetSorceryPlatformRuntime.ePlatformAS.Desktop,
                package.GetSource(), package, package.targetShader.name, "ThePit/Temporary Desktop Fog Regression");
            AssetSorceryPlatform.SetEditorMode(editorMode, false);
            File.WriteAllText(Path.Combine(sourceRoot, "work", "desktop-fog-shader.shader"), desktop);
            shader = ShaderUtil.CreateShaderAsset(desktop, false);
            root = new GameObject("Temporary desktop fog regression");
            var camera = new GameObject("Regression camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0, 100, -5);
            camera.orthographic = true;
            camera.orthographicSize = 1.3f;
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            rt = new RenderTexture(512, 256, 24);
            camera.targetTexture = rt;
            var cubes = new Transform[3];
            var colors = new[] { Color.red, Color.green, Color.blue };
            for (int i = 0; i < 3; i++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.SetParent(root.transform);
                cube.layer = 31;
                cube.transform.position = new Vector3((i - 1) * 1.4f, 100, 0);
                cube.transform.localScale = new Vector3(.9f, 1, .1f);
                materials[i] = new Material(shader);
                materials[i].SetColor("_BaseColor", colors[i]);
                cube.GetComponent<Renderer>().sharedMaterial = materials[i];
                cubes[i] = cube.transform;
            }
            RenderSettings.fog = false;
            var off = Capture(camera, rt, cubes, Path.Combine(sourceRoot, "Previews", "desktop-fog-disabled.png"));
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 500;
            RenderSettings.fogEndDistance = 1000;
            var on = Capture(camera, rt, cubes, Path.Combine(sourceRoot, "Previews", "desktop-fog-corrected.png"));
            bool distinct = on[0].r > on[0].g + .1f && on[1].g > on[1].r + .1f && on[2].b > on[2].r + .1f;
            bool uniform = Vector3.Distance(new Vector3(off[0].r, off[0].g, off[0].b), new Vector3(off[1].r, off[1].g, off[1].b)) < .02f
                && Vector3.Distance(new Vector3(off[0].r, off[0].g, off[0].b), new Vector3(off[2].r, off[2].g, off[2].b)) < .02f;
            File.WriteAllText(Path.Combine(sourceRoot, "work", "fog-regression.json"), new JObject {
                ["shader"] = shader.name, ["disabledFogErasesColour"] = uniform,
                ["distantFogRestoresRGB"] = distinct, ["disabledRGB"] = Samples(off), ["correctedRGB"] = Samples(on)
            }.ToString());
            if (!distinct) throw new Exception("Desktop shader fog regression did not restore distinct RGB; inspect previews.");
            Debug.Log("THEPIT fog regression: disabled fog uniform=" + uniform + "; corrected fog distinct RGB=" + distinct);
        }
        finally
        {
            AssetSorceryPlatform.SetEditorMode(editorMode, false);
            ShaderUtil.allowAsyncCompilation = asyncCompilation;
            RenderSettings.fog = fog;
            RenderSettings.fogMode = mode;
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = end;
            RenderSettings.fogColor = color;
            RenderTexture.active = previous;
            if (root != null) Object.DestroyImmediate(root);
            if (rt != null) Object.DestroyImmediate(rt);
            foreach (var material in materials) if (material != null) Object.DestroyImmediate(material);
            if (shader != null) Object.DestroyImmediate(shader);
            if (package != null) Object.DestroyImmediate(package);
        }
    }

    static JArray Samples(Color[] colors)
    {
        var result = new JArray();
        foreach (var c in colors) result.Add(new JArray(c.r, c.g, c.b));
        return result;
    }

    static Color[] Capture(Camera camera, RenderTexture rt, Transform[] cubes, string path)
    {
        camera.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try
        {
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            var samples = new Color[3];
            for (int i = 0; i < cubes.Length; i++)
            {
                var viewport = camera.WorldToViewportPoint(cubes[i].position);
                samples[i] = image.GetPixel((int)(viewport.x * rt.width), (int)(viewport.y * rt.height));
            }
            return samples;
        }
        finally { Object.DestroyImmediate(image); }
    }
}
