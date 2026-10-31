using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using ThunderRoad;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Editor-only generator: the shipped scene uses native ThunderRoad components.
public static class PitPrototypeBuilder
{
    const string Root = "Assets/Personal/ThePit";
    const string ScenePath = Root + "/Generated/PitPrototype.unity";
    const string SceneAddress = "MaxP0wers.ThePit.Level.Prototype";
    const string ModFolder = "ThePitPrototype";
    static Transform architecture;
    static Material stone, trim, iron, moonMaterial;
    static PhysicMaterial stonePhysics, metalPhysics;
    static string source;

    [MenuItem("The Pit/Build Prototype")]
    public static void Build()
    {
        try
        {
            source = Argument("-pitSource");
            if (string.IsNullOrEmpty(source) && File.Exists(Root + "/source-path.txt")) source = File.ReadAllText(Root + "/source-path.txt").Trim();
            if (string.IsNullOrEmpty(source)) throw new Exception("Pass -pitSource with ThePit source repository path.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new Exception("Select Windows 64-bit as the SDK build target before building this PCVR prototype.");
            Directory.CreateDirectory(Root + "/Generated");
            AssetDatabase.Refresh();
            Debug.Log("THEPIT: generating scene");
            GenerateScene();
            Debug.Log("THEPIT: preparing catalogs and addressables");
            AssetBundleGroup bundle = ConfigureBundle();
            WriteCatalog();
            AssetDatabase.SaveAssets();
            Debug.Log("THEPIT: building Windows asset bundles");
            if (!AssetBundleBuilder.Build(bundle, false)) throw new Exception("SDK bundle build failed; see Unity log.");
            string output = Path.Combine(source, "Builds", ModFolder);
            Directory.CreateDirectory(output);
            string builtAssets = Path.GetFullPath(AssetBundleBuilder.assetsLocalPath);
            CopyTree(builtAssets, output);
            CopyTree(Path.Combine("BuildStaging", "Catalogs", "Mods", ModFolder), output);
            CopyTree(AssetBundleBuilderGUI.GenerateManifest(bundle), output);
            // Keep an inspectable source snapshot with stable Unity asset GUIDs.
            CopyTree(Root + "/Generated", Path.Combine(source, "Source", "Unity", "Generated"));
            File.Copy(Root + "/Generated.meta", Path.Combine(source, "Source", "Unity", "Generated.meta"), true);
            if (!Directory.GetFiles(output, "*.bundle", SearchOption.AllDirectories).Any()) throw new Exception("No built bundles found.");
            File.WriteAllText(Path.Combine(source, "work", "build-success.json"), new JObject {
                ["version"] = "0.1.0", ["levelId"] = "ThePitPrototype", ["sceneAddress"] = SceneAddress,
                ["output"] = output, ["utc"] = DateTime.UtcNow.ToString("O"),
                ["unity"] = Application.unityVersion
            }.ToString());
            Debug.Log("THEPIT_BUILD_SUCCESS " + output);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw;
        }
    }

    static void GenerateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "The Pit Prototype";
        var level = new GameObject("Level - The Pit").AddComponent<Level>();
        level.customReferences = new List<Level.CustomReference>();
        var spawn = new GameObject("PlayerSpawner").AddComponent<PlayerSpawner>();
        spawn.transform.SetParent(level.transform);
        spawn.transform.position = new Vector3(-14, 0.08f, 0);
        spawn.transform.rotation = Quaternion.Euler(0, 90, 0);
        architecture = new GameObject("Architecture").transform;
        stonePhysics = AssetDatabase.LoadAssetAtPath<PhysicMaterial>("Assets/SDK/PhysicMaterials/Stone.physicMaterial");
        metalPhysics = AssetDatabase.LoadAssetAtPath<PhysicMaterial>("Assets/SDK/PhysicMaterials/Metal.physicMaterial");
        Shader shader = Shader.Find("ThunderRoad/LitMoss - ASshader");
        if (shader == null) throw new Exception("SDK LitMoss shader was not found.");
        Debug.Log("THEPIT: using shader " + shader.name);
        stone = MakeMaterial("Stone", shader, new Color(.51f, .49f, .43f), .12f);
        trim = MakeMaterial("Trim", shader, new Color(.34f, .35f, .32f), .15f);
        iron = MakeMaterial("Iron", shader, new Color(.22f, .23f, .24f), .3f);
        iron.SetFloat("_Metallic", .5f);
        moonMaterial = MakeMaterial("Moon", shader, new Color(.72f, .84f, 1), .05f);
        if (moonMaterial.HasProperty("_EmissionColor"))
        {
            moonMaterial.SetColor("_EmissionColor", new Color(.35f, .55f, 1) * 2);
            moonMaterial.EnableKeyword("_EMISSION");
        }
        // Repeatable, gently varied masonry surface, deliberately inexpensive for VR.
        var texture = new Texture2D(128, 128, TextureFormat.RGB24, true) { name = "StoneGrain", wrapMode = TextureWrapMode.Repeat };
        var random = new System.Random(910);
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
        {
            float n = .78f + .16f * Mathf.PerlinNoise(x * .13f, y * .13f) + (float)random.NextDouble() * .06f;
            texture.SetPixel(x, y, new Color(n, n, n));
        }
        texture.Apply();
        SaveAsset(texture, Root + "/Generated/StoneGrain.asset");
        stone.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Generated/StoneGrain.asset"));
        stone.SetTextureScale("_BaseMap", new Vector2(3, 3));

        // Twenty metre bridge, 4.4m wide. Top surface y=0; pit floor y=-14.
        for (int i = 0; i < 10; i++)
        {
            Cube("Bridge slab " + (i + 1), new Vector3(-9 + 2 * i, -.5f, 0), new Vector3(2.005f, 1, 4.4f), stone);
            Cube("Slab front fascia", new Vector3(-9 + 2 * i, -.78f, -2.25f), new Vector3(1.94f, .35f, .18f), trim);
            Cube("Slab back fascia", new Vector3(-9 + 2 * i, -.78f, 2.25f), new Vector3(1.94f, .35f, .18f), trim);
        }
        foreach (float x in new[] { -14f, 14f })
        {
            Cube("End platform", new Vector3(x, -.6f, 0), new Vector3(8, 1.2f, 9), stone);
            Cube("End tower", new Vector3(x, -7.6f, 0), new Vector3(8, 12.8f, 9), trim);
            float outside = x < 0 ? -18.25f : 18.25f;
            Cube("End retaining wall", new Vector3(outside, 1.2f, 0), new Vector3(.5f, 2.4f, 9), stone);
            foreach (float z in new[] { -4.25f, 4.25f })
            {
                Cube("Platform parapet", new Vector3(x, .6f, z), new Vector3(8, 1.2f, .5f), stone);
                Cube("Guardian pedestal", new Vector3(x < 0 ? -10.7f : 10.7f, .55f, z), new Vector3(1.2f, 1.1f, 1.2f), trim);
                Cube("Obelisk base", new Vector3(x < 0 ? -16.6f : 16.6f, 1.1f, z), new Vector3(.8f, 2.2f, .8f), stone);
            }
        }
        foreach (float x in new[] { -7f, 0f, 7f })
        {
            Cylinder("Column shaft", new Vector3(x, -7.35f, 0), .8f, 12.7f, stone);
            Cylinder("Column capital", new Vector3(x, -1.1f, 0), 1.65f, .6f, trim);
            Cylinder("Column collar", new Vector3(x, -1.55f, 0), 1.15f, .4f, stone);
            for (int ring = 0; ring < 4; ring++)
            {
                float y = -3.1f - ring * 2.7f;
                Cylinder("Iron spike collar", new Vector3(x, y, 0), .86f, .12f, iron);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4;
                    Vector3 radial = new Vector3(Mathf.Cos(a), .38f, Mathf.Sin(a)).normalized;
                    Spike(new Vector3(x + .78f * Mathf.Cos(a), y, .78f * Mathf.Sin(a)), radial, .85f);
                }
            }
        }
        Cube("Pit floor", new Vector3(0, -14.3f, 0), new Vector3(42, .6f, 30), trim);
        // Distant wall courses frame the drop without blocking the view of the sky.
        for (int row = 0; row < 7; row++)
            Cube("Pit rear masonry course", new Vector3(0, -13 + row * 1.6f, 12), new Vector3(42, 1.52f, 1.5f), stone);
        for (int x = -17; x <= 17; x += 2) for (int z = -10; z <= 10; z += 2)
            Spike(new Vector3(x, -14, z), Vector3.up, 1.4f);

        var hazard = new GameObject("Pit lethal fall zone");
        int zoneLayer = LayerMask.NameToLayer("Zone");
        hazard.layer = zoneLayer < 0 ? 0 : zoneLayer;
        hazard.transform.position = new Vector3(0, -12.4f, 0);
        var trigger = hazard.AddComponent<BoxCollider>();
        trigger.size = new Vector3(45, 3, 34);
        trigger.isTrigger = true;
        var zone = hazard.AddComponent<Zone>();
        zone.killPlayer = true;
        zone.killNPC = true;
        zone.despawnItem = true;
        zone.despawnNPC = true;
        zone.despawnDelay = 12;
        // Secondary catch below the entire scene for objects that bypass the pit.
        var fallback = Object.Instantiate(hazard);
        fallback.name = "Below-world cleanup";
        fallback.transform.position = new Vector3(0, -40, 0);
        fallback.GetComponent<BoxCollider>().size = new Vector3(300, 10, 300);

        foreach (Transform t in architecture.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.NavigationStatic | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);
        AssetDatabase.SaveAssets();
        ConfigureBooksAndWaves();
        ConfigureLighting();
        var surface = new GameObject("Navigation").AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Volume;
        surface.center = new Vector3(0, .5f, 0);
        surface.size = new Vector3(39, 5, 12);
        surface.layerMask = 1 << 0;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        Physics.SyncTransforms();
        surface.BuildNavMesh();
        if (surface.navMeshData == null) throw new Exception("Navigation bake produced no data.");
        surface.navMeshData.name = "PitNavigation";
        SaveAsset(surface.navMeshData, Root + "/Generated/PitNavigation.asset");
        surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(Root + "/Generated/PitNavigation.asset");
        surface.RemoveData();
        surface.AddData();
        var path = new NavMeshPath();
        Debug.Log("THEPIT nav vertices: " + NavMesh.CalculateTriangulation().vertices.Length);
        NavMeshHit startHit, endHit;
        bool startFound = NavMesh.SamplePosition(new Vector3(-14, .2f, 0), out startHit, 2, NavMesh.AllAreas);
        bool endFound = NavMesh.SamplePosition(new Vector3(14, .2f, 0), out endHit, 2, NavMesh.AllAreas);
        Debug.Log("THEPIT nav samples: " + startFound + " " + startHit.position + " / " + endFound + " " + endHit.position);
        if (!startFound || !endFound || !NavMesh.CalculatePath(startHit.position, endHit.position, NavMesh.AllAreas, path)
            || path.status != NavMeshPathStatus.PathComplete) throw new Exception("AI cannot navigate across the bridge.");
        EditorSceneManager.SaveScene(scene, ScenePath);
        ValidateScene();
        RenderPreview(new Vector3(-27, 10, -30), new Vector3(0, -3, 0), "overview.png");
        RenderPreview(new Vector3(-12, 1.75f, -1), new Vector3(6, .4f, 0), "player-view.png");
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("THEPIT: scene validated; navigation path crosses bridge");
    }

    static void ConfigureBooksAndWaves()
    {
        var waves = new GameObject("WaveSpawner").AddComponent<WaveSpawner>();
        waves.beginWaveOnStart = false;
        waves.spawns = new List<Transform>();
        foreach (Vector3 p in new[] { new Vector3(14, .05f, 0), new Vector3(15, .05f, 2), new Vector3(15, .05f, -2) })
        {
            var t = new GameObject("Enemy spawn").transform;
            t.SetParent(waves.transform);
            t.position = p;
            t.rotation = Quaternion.Euler(0, -90, 0);
            waves.spawns.Add(t);
        }
        GameObject waveBook = Prefab("WaveAltar", new Vector3(-15.8f, 0, 2.5f), 180);
        var ui = waveBook.GetComponentInChildren<UIWaveSpawner>(true);
        if (ui == null) throw new Exception("WaveAltar missing UIWaveSpawner.");
        ui.id = "Arena";
        ui.waveSpawner = waves;
        Prefab("ItemAltar", new Vector3(-12.3f, 0, 2.5f), 180);
    }

    static void ConfigureLighting()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.18f, .24f, .36f);
        RenderSettings.ambientEquatorColor = new Color(.10f, .14f, .22f);
        RenderSettings.ambientGroundColor = new Color(.055f, .06f, .08f);
        RenderSettings.ambientIntensity = 1;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(.012f, .025f, .065f);
        RenderSettings.fogDensity = .0065f;
        var main = new GameObject("Moonlight").AddComponent<Light>();
        main.type = LightType.Directional;
        main.color = new Color(.65f, .77f, 1);
        main.intensity = 1.05f;
        main.shadows = LightShadows.Soft;
        main.shadowStrength = .85f;
        main.transform.rotation = Quaternion.Euler(38, -35, 0);
        RenderSettings.sun = main;
        var fill = new GameObject("Soft sky fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(.45f, .58f, .9f);
        fill.intensity = .28f;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(65, 145, 0);
        var moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        moon.name = "Moon";
        moon.transform.position = new Vector3(10, 35, 105);
        moon.transform.localScale = Vector3.one * 7;
        moon.GetComponent<Renderer>().sharedMaterial = moonMaterial;
        Object.DestroyImmediate(moon.GetComponent<Collider>());
    }

    static AssetBundleGroup ConfigureBundle()
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        if (settings == null) throw new Exception("SDK Addressables settings are missing.");
        var group = settings.FindGroup(ModFolder) ?? settings.CreateGroup(ModFolder, false, false, false, null,
            typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema), typeof(ThunderRoadAAGroupSchema));
        var schema = group.GetSchema<BundledAssetGroupSchema>();
        schema.BuildPath.SetVariableByName(settings, "DefaultBuildPath");
        schema.LoadPath.SetVariableByName(settings, "ModLoadPath");
        var entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(ScenePath), group);
        entry.address = SceneAddress;
        entry.SetLabel("Windows", true, true);
        var bundle = AssetDatabase.LoadAssetAtPath<AssetBundleGroup>(Root + "/ThePitPrototype.asset");
        if (bundle == null)
        {
            bundle = ScriptableObject.CreateInstance<AssetBundleGroup>();
            AssetDatabase.CreateAsset(bundle, Root + "/ThePitPrototype.asset");
        }
        bundle.folderName = ModFolder;
        bundle.modName = "The Pit - Prototype";
        bundle.modDescription = "MK1-inspired bridge arena. Prototype 0.1: scale, combat and fall testing.";
        bundle.modAuthor = "MaxP0wers";
        bundle.modVersion = "0.1.0";
        bundle.addressableAssetGroups = new List<AddressableAssetGroup> { group };
        bundle.scriptBridges = new List<ScriptBridge>();
        EditorUtility.SetDirty(bundle);
        EditorUtility.SetDirty(group);
        settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
        return bundle;
    }

    static void WriteCatalog()
    {
        string path = Directory.GetFiles("BuildStaging/Catalogs/Default", "Level_Arena.json", SearchOption.AllDirectories).Single();
        JObject catalog = JObject.Parse(File.ReadAllText(path));
        catalog["id"] = "ThePitPrototype";
        catalog["name"] = "The Pit - Prototype";
        catalog["description"] = "A moonlit bridge above a spike pit. Prototype: test scale, duels and falls. Books are on the starting platform.";
        catalog["descriptionLocalizationId"] = "";
        catalog["sceneAddress"] = SceneAddress;
        catalog["mapLocationIndex"] = 90;
        catalog["groupPath"] = "Modded Arenas";
        catalog["modes"] = new JArray(((JArray)catalog["modes"]).First(m => (string)m["name"] == "Sandbox"));
        ((JObject)catalog["modes"][0])["modules"] = new JArray(new JObject {
            ["$type"] = "ThunderRoad.LevelModuleCleaner, ThunderRoad", ["cleanerRate"] = 5.0
        });
        string target = Path.Combine("BuildStaging", "Catalogs", "Mods", ModFolder);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "Level_ThePitPrototype.json"), catalog.ToString());
        File.WriteAllText(Path.Combine(source, "Source", "Catalogs", "Level_ThePitPrototype.json"), catalog.ToString());
    }

    static void ValidateScene()
    {
        if (Object.FindObjectsOfType<Level>().Length != 1 || Object.FindObjectsOfType<PlayerSpawner>().Length != 1)
            throw new Exception("Scene must contain one Level and one player spawn.");
        foreach (var renderer in Object.FindObjectsOfType<MeshRenderer>())
            if (renderer.sharedMaterials.Any(m => m == null || m.shader == null)) throw new Exception("Missing material on " + renderer.name);
        foreach (var component in Object.FindObjectsOfType<Transform>())
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(component.gameObject) != 0)
                throw new Exception("Missing script on " + component.name);
        if (Object.FindObjectsOfType<Camera>().Length != 0) throw new Exception("A development camera was left in the scene.");
        File.WriteAllText(Path.Combine(source, "work", "scene-validation.json"), new JObject {
            ["levelCount"] = 1, ["playerSpawners"] = 1, ["enemySpawners"] = 3,
            ["bridgeLengthMetres"] = 20, ["bridgeWidthMetres"] = 4.4,
            ["pitDepthMetres"] = 14, ["navigationComplete"] = true,
            ["renderers"] = Object.FindObjectsOfType<MeshRenderer>().Length,
            ["missingScripts"] = 0, ["cameras"] = 0
        }.ToString());
    }

    static void RenderPreview(Vector3 position, Vector3 target, string file)
    {
        var camera = new GameObject("Temporary preview camera").AddComponent<Camera>();
        camera.transform.position = position;
        camera.transform.LookAt(target);
        camera.fieldOfView = 65;
        camera.farClipPlane = 250;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.012f, .025f, .065f);
        var rt = new RenderTexture(1440, 900, 24);
        camera.targetTexture = rt;
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var image = new Texture2D(1440, 900, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1440, 900), 0, 0);
        image.Apply();
        File.WriteAllBytes(Path.Combine(source, "Previews", file), image.EncodeToPNG());
        RenderTexture.active = previous;
        camera.targetTexture = null;
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camera.gameObject);
    }

    static Material MakeMaterial(string name, Shader shader, Color color, float smoothness)
    {
        string path = Root + "/Generated/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_DstBlend", 0);
        material.SetFloat("_AlphaClip", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        EditorUtility.SetDirty(material);
        return material;
    }

    static GameObject Cube(string name, Vector3 position, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(architecture);
        go.transform.position = position;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = material;
        go.GetComponent<Collider>().sharedMaterial = material == iron ? metalPhysics : stonePhysics;
        return go;
    }

    static void Cylinder(string name, Vector3 position, float radius, float height, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(architecture);
        go.transform.position = position;
        go.transform.localScale = new Vector3(radius * 2, height * .5f, radius * 2);
        go.GetComponent<Renderer>().sharedMaterial = material;
        go.GetComponent<Collider>().sharedMaterial = material == iron ? metalPhysics : stonePhysics;
    }

    static Mesh spikeMesh;
    static void Spike(Vector3 position, Vector3 direction, float length)
    {
        if (spikeMesh == null)
        {
            spikeMesh = new Mesh { name = "Spike" };
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3, b = (i + 1) * Mathf.PI / 3;
                int start = vertices.Count;
                vertices.Add(new Vector3(.10f * Mathf.Cos(a), 0, .10f * Mathf.Sin(a)));
                vertices.Add(Vector3.up);
                vertices.Add(new Vector3(.10f * Mathf.Cos(b), 0, .10f * Mathf.Sin(b)));
                indices.AddRange(new[] { start, start + 1, start + 2 });
            }
            spikeMesh.SetVertices(vertices); spikeMesh.SetTriangles(indices, 0); spikeMesh.RecalculateNormals();
            SaveAsset(spikeMesh, Root + "/Generated/Spike.asset");
            spikeMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Generated/Spike.asset");
        }
        var go = new GameObject("Spike", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(architecture);
        go.transform.position = position;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, direction);
        go.transform.localScale = new Vector3(1, length, 1);
        go.GetComponent<MeshFilter>().sharedMesh = spikeMesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = iron;
        // Visual spikes only in this milestone. Native Zone handles lethal falls.
    }

    static GameObject Prefab(string name, Vector3 position, float yaw)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SDK/Examples/Prefabs/" + name + ".prefab");
        if (asset == null) throw new Exception("Missing SDK prefab " + name);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        instance.transform.position = position;
        instance.transform.rotation = Quaternion.Euler(0, yaw, 0);
        return instance;
    }

    static void SaveAsset(Object asset, string path)
    {
        var existing = AssetDatabase.LoadMainAssetAtPath(path);
        if (existing == null) AssetDatabase.CreateAsset(asset, path);
        else EditorUtility.CopySerialized(asset, existing);
    }

    static void CopyTree(string from, string to)
    {
        if (!Directory.Exists(from)) throw new DirectoryNotFoundException(from);
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string relative = file.Substring(from.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string destination = Path.Combine(to, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(file, destination, true);
        }
    }

    static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}

