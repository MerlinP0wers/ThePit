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
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Editor-only generator: the shipped scene uses native ThunderRoad components.
public static partial class PitPrototypeBuilder
{
    const string Root = "Assets/Personal/ThePit";
    const string ScenePath = Root + "/Generated/PitPrototype.unity";
    const string SceneAddress = "MaxP0wers.ThePit.Level.Prototype";
    const string ModFolder = "ThePitPrototype";
    const string Version = "0.19.0";
    const float BridgeWidth = 3f;
    const float SpikeSpacing = 2f / 3f;
    static Transform architecture;
    static Material stone, trim, iron, moonMaterial;
    static PhysicMaterial stonePhysics, metalPhysics;
    static string source;
    static Mesh closedSpikeMesh;
    static readonly Dictionary<int, Mesh> collisionBladeMeshes = new Dictionary<int, Mesh>();

    [InitializeOnLoadMethod]
    static void InitializeEditorAssets()
    {
        EditorApplication.delayCall += SeedEditorTextSettings;
    }

    // SDK's TMP fork resolves settings through cached runtime bundles, even in edit
    // mode. Use the actual project asset for editor previews after moving the SDK.
    static void SeedEditorTextSettings()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var guids = AssetDatabase.FindAssets("t:TMP_Settings");
        if (guids.Length == 0) return;
        var settings = AssetDatabase.LoadAssetAtPath<TMPro.TMP_Settings>(AssetDatabase.GUIDToAssetPath(guids[0]));
        var field = typeof(TMPro.TMP_Settings).GetField("s_Instance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        field?.SetValue(null, settings);
    }

    [MenuItem("The Pit/Build Prototype")]
    public static void Build()
    {
        try
        {
            source = Argument("-pitSource");
            if (string.IsNullOrEmpty(source) && File.Exists(Root + "/source-path.txt")) source = File.ReadAllText(Root + "/source-path.txt").Trim();
            if (string.IsNullOrEmpty(source)) throw new Exception("Pass -pitSource with ThePit source repository path.");
            string runtimeDll = Path.Combine(source, "work", "ThePit.Runtime.dll");
            if (!File.Exists(runtimeDll)) throw new Exception("Run Tools/Build-Runtime.ps1 before building the lighting diagnostic.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new Exception("Select Windows 64-bit as the SDK build target before building this PCVR prototype.");
            Directory.CreateDirectory(Root + "/Generated");
            AssetDatabase.Refresh();
            Debug.Log("THEPIT: generating scene");
            PitNightAtmosphere.ResolveNativeAssets(source);
            ReadNativeProps();
            GenerateScene();
            PitNightAtmosphere.ReleasePreviewAssets();
            PitFogRegression.Run(source);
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
            File.Copy(runtimeDll, Path.Combine(output, "ThePit.Runtime.dll"), true);
            // Keep an inspectable source snapshot with stable Unity asset GUIDs.
            CopyTree(Root + "/Generated", Path.Combine(source, "Source", "Unity", "Generated"));
            File.Copy(Root + "/Generated.meta", Path.Combine(source, "Source", "Unity", "Generated.meta"), true);
            if (!Directory.GetFiles(output, "*.bundle", SearchOption.AllDirectories).Any()) throw new Exception("No built bundles found.");
            File.WriteAllText(Path.Combine(source, "work", "build-success.json"), new JObject {
                ["version"] = Version, ["levelId"] = "ThePitPrototype", ["sceneAddress"] = SceneAddress,
                ["output"] = output, ["utc"] = DateTime.UtcNow.ToString("O"),
                ["unity"] = Application.unityVersion
            }.ToString());
            Debug.Log("THEPIT_BUILD_SUCCESS " + output);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            PitNightAtmosphere.ReleasePreviewAssets();
            Debug.LogException(e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw;
        }
    }

    static void GenerateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SeedEditorTextSettings();
        spikeMesh = null;
        closedSpikeMesh = null;
        collisionBladeMeshes.Clear();
        expectedBladeCount = 0;
        scene.name = "The Pit Prototype";
        var level = new GameObject("Level - The Pit").AddComponent<Level>();
        level.customReferences = new List<Level.CustomReference>();
        var spawn = new GameObject("PlayerSpawner").AddComponent<PlayerSpawner>();
        spawn.transform.SetParent(level.transform);
        spawn.transform.position = new Vector3(-18, 0.08f, 0);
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
        CreateMaterialSamples(shader);

        // Slabs are visual only: one continuous collider avoids internal seam contacts.
        for (int i = 0; i < 14; i++)
        {
            var slab = Cube("Bridge slab " + (i + 1), new Vector3(-13 + 2 * i, -.5f, 0), new Vector3(2f, 1, BridgeWidth), bridgeStoneSample);
            if (i % 2 == 1) slab.transform.rotation = Quaternion.Euler(0, 180, 0);
            Object.DestroyImmediate(slab.GetComponent<Collider>());
            Cube("Slab front fascia", new Vector3(-13 + 2 * i, -.78f, -BridgeWidth / 2 - .05f), new Vector3(1.94f, .35f, .10f), trim);
            Cube("Slab back fascia", new Vector3(-13 + 2 * i, -.78f, BridgeWidth / 2 + .05f), new Vector3(1.94f, .35f, .10f), trim);
        }
        var deck = new GameObject("Continuous bridge collision", typeof(BoxCollider));
        deck.transform.SetParent(architecture);
        deck.transform.position = new Vector3(0, -.5f, 0);
        deck.GetComponent<BoxCollider>().size = new Vector3(28, 1, BridgeWidth);
        deck.GetComponent<BoxCollider>().sharedMaterial = stonePhysics;
        BuildLowerArchitecture();
        var physicalRoots = new List<Transform>();
        foreach (float x in new[] { -7f, 0f, 7f })
        {
            BuildColumnArch(x);
            Cylinder("Column capital", new Vector3(x, -1.1f, 0), 1.65f, .6f, trim);
            Cylinder("Column collar", new Vector3(x, -1.55f, 0), 1.15f, .4f, stone);
            var supportGroup = CreatePiercingGroup("Support blade hazards " + x);
            physicalRoots.Add(supportGroup.transform);
            var supportVisuals = new List<CombineInstance>();
            for (int ring = 0; ring < 6; ring++)
            {
                float y = Mathf.Lerp(-3.1f, -11.2f, ring / 5f);
                Cylinder("Iron spike collar", new Vector3(x, y, 0), .86f, .12f, iron);
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8 + (ring % 2) * Mathf.PI / 16;
                    Vector3 radial = new Vector3(Mathf.Cos(a), .38f, Mathf.Sin(a)).normalized;
                    Vector3 cuttingEdge = Vector3.ProjectOnPlane(Vector3.up, radial).normalized;
                    Vector3 basePosition = new Vector3(x + .78f * Mathf.Cos(a), y, .78f * Mathf.Sin(a));
                    var blade = Spike(basePosition, radial, 1.7f);
                    blade.transform.rotation = Quaternion.LookRotation(Vector3.Cross(cuttingEdge, radial), radial);
                    supportVisuals.Add(new CombineInstance { mesh = spikeMesh, transform = blade.transform.localToWorldMatrix });
                    AddPiercingBlade(supportGroup, basePosition, blade.transform.rotation, 1.7f, 1.35f);
                    Object.DestroyImmediate(blade);
                }
            }
            var visual = new GameObject("Support sword blades " + x, typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(architecture);
            var mesh = new Mesh { name = "SupportBlades" + x };
            mesh.CombineMeshes(supportVisuals.ToArray());
            string meshPath = Root + "/Generated/SupportBlades" + x + ".asset";
            SaveAsset(mesh, meshPath);
            visual.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            visual.GetComponent<MeshRenderer>().sharedMaterial = iron;
        }
        var floorGroups = new Dictionary<Vector2Int, ColliderGroup>();
        // Triple linear density along both axes; batch decorative spikes into one mesh.
        var decorative = new List<CombineInstance>();
        for (int ix = -31; ix <= 31; ix++) for (int iz = -23; iz <= 23; iz++)
        {
            Vector3 p = new Vector3(ix * SpikeSpacing, -14, iz * SpikeSpacing);
            if (LowerSafeArea(p)) continue;
            var spike = Spike(p, Vector3.up, 1.4f);
            decorative.Add(new CombineInstance { mesh = spikeMesh, transform = spike.transform.localToWorldMatrix });
            // All visible floor blades are physical. Small compound bodies avoid
            // scanning thousands of damagers for a single ragdoll contact.
            var cell = new Vector2Int((ix + 31) / 9, (iz + 23) / 7);
            if (!floorGroups.TryGetValue(cell, out var group))
            {
                group = CreatePiercingGroup("Pit blade hazards " + cell);
                floorGroups.Add(cell, group);
                physicalRoots.Add(group.transform);
            }
            AddPiercingBlade(group, p, Quaternion.identity, 1.4f, .8f);
            Object.DestroyImmediate(spike);
        }
        var bed = new GameObject("Dense spike bed", typeof(MeshFilter), typeof(MeshRenderer));
        bed.transform.SetParent(architecture);
        var bedMesh = new Mesh { name = "DenseSpikeBed", indexFormat = IndexFormat.UInt32 };
        bedMesh.CombineMeshes(decorative.ToArray());
        SaveAsset(bedMesh, Root + "/Generated/DenseSpikeBed.asset");
        bed.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Generated/DenseSpikeBed.asset");
        bed.GetComponent<MeshRenderer>().sharedMaterial = iron;

        AddArenaHazards(physicalRoots);
        // The pit floor is playable. Only the below-world catch remains.
        var hazard = new GameObject("Below-world cleanup");
        int zoneLayer = LayerMask.NameToLayer("Zone");
        hazard.layer = zoneLayer < 0 ? 0 : zoneLayer;
        // Let the body contact spike tips first; catch missed impacts close to the floor.
        hazard.transform.position = new Vector3(0, -40, 0);
        var trigger = hazard.AddComponent<BoxCollider>();
        trigger.size = new Vector3(300, 10, 300);
        trigger.isTrigger = true;
        var zone = hazard.AddComponent<Zone>();
        zone.killPlayer = true;
        zone.killNPC = true;
        zone.despawnItem = true;
        zone.despawnNPC = true;
        zone.despawnDelay = 30;
        ApplyMasonryFinishes();
        ValidateGalleryGuardSeams();
        foreach (Transform t in architecture.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.NavigationStatic | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);
        foreach (MeshRenderer renderer in architecture.GetComponentsInChildren<MeshRenderer>())
            if ((renderer.gameObject.GetComponent<Collider>() != null || renderer.name.StartsWith("Bridge slab"))
                && !renderer.name.Contains("fascia") && renderer.name != "Iron spike collar")
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) | StaticEditorFlags.ContributeGI);
        foreach (var root in physicalRoots)
            root.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        foreach (var root in physicalRoots)
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        AssetDatabase.SaveAssets();
        ConfigureBooksAndWaves();
        ConfigureLowerBooks();
        ConfigureLighting();
        ConfigureLowerLights();
        PitNightAtmosphere.CreateMountains(Root, architecture);
        var surface = new GameObject("Navigation").AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Volume;
        surface.center = new Vector3(7, -7, 0);
        surface.size = new Vector3(84, 25, 23);
        surface.overrideVoxelSize = true;
        surface.voxelSize = .035f;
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
        bool startFound = NavMesh.SamplePosition(new Vector3(-18, .2f, 0), out startHit, 2, NavMesh.AllAreas);
        bool endFound = NavMesh.SamplePosition(new Vector3(18, .2f, 0), out endHit, 2, NavMesh.AllAreas);
        Debug.Log("THEPIT nav samples: " + startFound + " " + startHit.position + " / " + endFound + " " + endHit.position);
        if (!startFound || !endFound || !NavMesh.CalculatePath(startHit.position, endHit.position, NavMesh.AllAreas, path)
            || path.status != NavMeshPathStatus.PathComplete) throw new Exception("AI cannot navigate across the bridge.");
        ValidateLowerRoutes();
        EditorSceneManager.SaveScene(scene, ScenePath);
        BakeDaylight();
        ValidateScene();
        PitHazardCollisionRegression.Run(source);
        RenderPreview(new Vector3(0, 12, -16), new Vector3(0, -1, 0), "overview.png");
        RenderPreview(new Vector3(-16, 1.75f, -1), new Vector3(6, .4f, 0), "player-view.png");
        RenderPreview(new Vector3(-18, 2.7f, -2.8f), new Vector3(-18, 1.6f, 2.5f), "books.png");
        RenderPreview(new Vector3(-3, -3.6f, -7), new Vector3(0, -6, 0), "support-blades.png");
        RenderPreview(new Vector3(0, 5, -16), new Vector3(4, 5, 0), "night-atmosphere.png");
        RenderPreview(new Vector3(-12.5f, -12.3f, 0), new Vector3(13, -12.5f, 0), "lower-corridor.png");
        RenderPreview(new Vector3(39.6f, -13.9f, -2.8f), new Vector3(44, -13.7f, 1), "underground-arena.png");
        RenderPreview(new Vector3(-25.35f, 1.65f, 0), new Vector3(-25.35f, -.1f, -3.15f), "staircase.png");
        EditorSceneManager.SaveScene(scene, ScenePath);
        RenderPreview(new Vector3(-18,1.65f,.6f),new Vector3(-24,1.4f,0),"mountain-entrance.png");
        RenderPreview(new Vector3(-18,-1.85f,-1),new Vector3(-8,-2.2f,0),"upper-window.png");
        RenderPreview(new Vector3(-18,-12.35f,-2),new Vector3(-14,-12.6f,0),"lower-landing.png");
        RenderPreview(new Vector3(-3,-11.8f,-4),new Vector3(0,-12,0),"column-base.png");
        RenderPreview(new Vector3(0,4,-15),new Vector3(-20,-2,-9),"terrain-join.png");
        RenderPreview(new Vector3(-28,.5f,0),new Vector3(-28,-14,0),"open-stairwell.png");
        RenderPreview(new Vector3(28,-14.85f,0),new Vector3(33,-15,0),"dungeon-underpass.png");
        RenderPreview(new Vector3(0,1.7f,0),new Vector3(0,100,0),"overhead-moon.png");
        RenderPreview(new Vector3(-23,-5,-9),new Vector3(-18,-7,0),"buttress-floor-bands.png");
        RenderPreview(new Vector3(-23.8f,-1.9f,-.1f),new Vector3(-25.7f,-3.7f,0),"gallery-threshold.png");
        RenderPreview(new Vector3(-2.5f,-12.5f,-1),new Vector3(.3f,-12,0),"joined-column-arch.png");
        RenderPreview(new Vector3(29,-15,.7f),new Vector3(31,-16.2f,1.5f),"ramp-retaining-foot.png");
        RenderMaterialSamples();
        Debug.Log("THEPIT: scene validated; navigation path crosses bridge");
    }

    static void ConfigureBooksAndWaves()
    {
        var waves = new GameObject("WaveSpawner").AddComponent<WaveSpawner>();
        waves.beginWaveOnStart = false;
        waves.spawns = new List<Transform>();
        foreach (Vector3 p in new[] { new Vector3(18, .05f, 0), new Vector3(19, .05f, 2), new Vector3(19, .05f, -2) })
        {
            var t = new GameObject("Enemy spawn").transform;
            t.SetParent(waves.transform);
            t.position = p;
            t.rotation = Quaternion.Euler(0, -90, 0);
            waves.spawns.Add(t);
        }
        GameObject waveBook = Prefab("WaveAltar", new Vector3(-19.8f, 0, 2.5f), 90);
        var ui = waveBook.GetComponentInChildren<UIWaveSpawner>(true);
        if (ui == null) throw new Exception("WaveAltar missing UIWaveSpawner.");
        ui.id = "Arena";
        ui.waveSpawner = waves;
        Prefab("ItemAltar", new Vector3(-16.3f, 0, 2.5f), 90);
        // SDK books contain overlapping decorative UVs; moving props should use probes.
        foreach (var book in Object.FindObjectsOfType<UIWaveSpawner>().Select(u => u.transform.root.gameObject)
            .Concat(new[] { GameObject.Find("ItemAltar") }).Where(g => g != null))
            foreach (var renderer in book.GetComponentsInChildren<MeshRenderer>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) & ~StaticEditorFlags.ContributeGI);
                renderer.receiveGI = ReceiveGI.LightProbes;
            }
    }

    static void ConfigureLighting()
    {
        var skyShader = Shader.Find("ThePit/Prototype Night Sky");
        if (skyShader == null) throw new Exception("Prototype night sky shader is missing.");
        var sky = MakeMaterial("NightSky", skyShader, Color.white, 0);
        sky.SetVector("_MoonDirection", PitNightAtmosphere.MoonDirection);
        sky.SetColor("_Zenith", new Color(.012f,.018f,.045f));
        sky.SetColor("_Horizon", new Color(.10f,.14f,.23f));
        sky.SetFloat("_MoonBrightness", 2.2f);
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.12f, .16f, .30f);
        RenderSettings.ambientEquatorColor = new Color(.08f, .11f, .18f);
        RenderSettings.ambientGroundColor = new Color(.05f, .055f, .08f);
        RenderSettings.ambientIntensity = 1.2f;
        // LitMoss-ASshader forces FOG_LINEAR in player builds. Disabling Unity fog
        // leaves that compiled path active with invalid/no-fog parameters, masking
        // surface colours. Keep valid linear fog well beyond the playable space.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 500;
        RenderSettings.fogEndDistance = 1000;
        RenderSettings.fogColor = new Color(.012f, .018f, .045f, 1);
        var main = new GameObject("Moonlight key").AddComponent<Light>();
        main.transform.SetParent(architecture);
        main.type = LightType.Directional;
        main.color = new Color(.67f, .76f, 1f);
        main.intensity = 1.35f;
        main.lightmapBakeType = LightmapBakeType.Mixed;
        main.shadows = LightShadows.Soft;
        main.shadowStrength = .5f;
        main.transform.rotation = Quaternion.LookRotation(-PitNightAtmosphere.MoonDirection, Vector3.forward);
        RenderSettings.sun = main;
        var fill = new GameObject("Baked moonlit sky fill").AddComponent<Light>();
        fill.transform.SetParent(architecture);
        fill.type = LightType.Directional;
        fill.color = new Color(.38f, .46f, .70f);
        fill.intensity = .55f;
        fill.lightmapBakeType = LightmapBakeType.Baked;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(65, 145, 0);
        // Soft sky illumination keeps moving fighters readable on the side that
        // faces away from the moon, without adding another visible light source.
        var skyFill = new GameObject("Moonlit sky visibility fill").AddComponent<Light>();
        skyFill.transform.SetParent(architecture);
        skyFill.type = LightType.Directional;
        skyFill.color = new Color(.45f, .55f, .8f);
        skyFill.intensity = .4f;
        skyFill.lightmapBakeType = LightmapBakeType.Realtime;
        skyFill.shadows = LightShadows.None;
        skyFill.transform.rotation = Quaternion.Euler(65,145,0);
        // Two ordinary point lights provide independent real-time fill for fighters.
        foreach (float x in new[] { -7f, 7f })
        {
            var light = new GameObject("Combat visibility fill").AddComponent<Light>();
            light.transform.SetParent(architecture);
            light.type = LightType.Point;
            light.transform.position = new Vector3(x, 5, 0);
            light.range = 22;
            light.intensity = 1.6f;
            light.color = new Color(.6f, .7f, 1f);
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.shadows = LightShadows.None;
        }
        var probes = new GameObject("Fighter light probes").AddComponent<LightProbeGroup>();
        probes.transform.SetParent(architecture);
        var points = new List<Vector3>();
        for (int x = -20; x <= 20; x += 4)
            foreach (float y in new[] { .4f, 1.5f, 3f })
                foreach (float z in new[] { -2.5f, 0, 2.5f }) points.Add(new Vector3(x, y, z));
        probes.probePositions = points.ToArray();
        var settings = new LightingSettings {
            name = "PrototypeMoonlight", bakedGI = true, realtimeGI = false,
            lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
            lightmapResolution = 3, lightmapMaxSize = 1024,
            directSampleCount = 32, indirectSampleCount = 64, environmentSampleCount = 32,
            maxBounces = 2, minBounces = 1, mixedBakeMode = MixedLightingMode.Shadowmask
        };
        SaveAsset(settings, Root + "/Generated/PrototypeDaylight.lighting");
        Lightmapping.lightingSettings = AssetDatabase.LoadAssetAtPath<LightingSettings>(Root + "/Generated/PrototypeDaylight.lighting");
        var lightingGroup = architecture.gameObject.AddComponent<LightingGroup>();
        var preset = AssetDatabase.LoadAssetAtPath<LightingPreset>(Root + "/Generated/DaylightPreset.asset");
        if (preset == null)
        {
            preset = ScriptableObject.CreateInstance<LightingPreset>();
            AssetDatabase.CreateAsset(preset, Root + "/Generated/DaylightPreset.asset");
        }
        lightingGroup.lightingPreset = preset;
        preset.applyAtRuntime = true;
        preset.fog = LightingPreset.State.Enabled;
        preset.clouds = LightingPreset.State.Disabled;
        preset.skybox = LightingPreset.State.Enabled;
        preset.GetSceneSettings();
        EditorUtility.SetDirty(preset);
        AssetDatabase.SaveAssets();
    }

    static void BakeDaylight()
    {
        Debug.Log("THEPIT: baking daylight and fighter probes");
        if (!Lightmapping.Bake()) throw new Exception("Daylight bake failed.");
        if (LightmapSettings.lightmaps.Length == 0) throw new Exception("Daylight bake produced no lightmaps.");
        var group = architecture.GetComponent<LightingGroup>();
        group.UpdateReferencesAndSave(false);
        group.lightingPreset.applyAtRuntime = true;
        group.lightingPreset.fog = LightingPreset.State.Enabled;
        group.lightingPreset.fogStartDistance = 500;
        group.lightingPreset.fogEndDistance = 1000;
        group.lightingPreset.fogColor = RenderSettings.fogColor;
        group.lightingPreset.clouds = LightingPreset.State.Disabled;
        group.lightingPreset.skybox = LightingPreset.State.Enabled;
        EditorUtility.SetDirty(group.lightingPreset);
        EditorUtility.SetDirty(group);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        Debug.Log("THEPIT: saved " + LightmapSettings.lightmaps.Length + " baked lightmaps and runtime daylight preset");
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
        bundle.modDescription = "Moonlit Pit with enclosed spiral stairs, a lower spike corridor and a mountain dungeon.";
        bundle.modAuthor = "MaxP0wers";
        bundle.modVersion = Version;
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
        catalog["description"] = "Moonlit Pit: bridge arena, spiral stairs, traversable spike corridor and underground chamber.";
        catalog["descriptionLocalizationId"] = "";
        catalog["sceneAddress"] = SceneAddress;
        catalog["mapLocationIndex"] = 90;
        catalog["groupPath"] = "Modded Arenas";
        catalog["modes"] = new JArray(((JArray)catalog["modes"]).First(m => (string)m["name"] == "Sandbox"));
        ((JObject)catalog["modes"][0])["modules"] = new JArray(new JObject {
            ["$type"] = "ThunderRoad.LevelModuleCleaner, ThunderRoad", ["cleanerRate"] = 5.0
        }, new JObject {
            ["$type"] = "ThePit.PitLightingModule, ThePit.Runtime",
            ["planetTextureAddress"] = PitNightAtmosphere.PlanetAddress,
            ["cloudTextureAddress"] = PitNightAtmosphere.CloudAddress,
            ["stoneTextureAddresses"] = new JArray(PitNightAtmosphere.StoneAddresses),
            ["arenaPanelMaterialAddress"] = PitNightAtmosphere.ArenaPanelMaterialAddress,
            ["torchPrefabAddress"] = PitNightAtmosphere.TorchPrefabAddress,
            ["torchFireAddresses"] = new JArray(PitNightAtmosphere.TorchFireAddresses)
        });
        string target = Path.Combine("BuildStaging", "Catalogs", "Mods", ModFolder);
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "Level_ThePitPrototype.json"), catalog.ToString());
        File.WriteAllText(Path.Combine(source, "Source", "Catalogs", "Level_ThePitPrototype.json"), catalog.ToString());
    }

    static void ValidateScene()
    {
        var preset = architecture.GetComponent<LightingGroup>().lightingPreset;
        if (!RenderSettings.fog || RenderSettings.fogMode != FogMode.Linear
            || RenderSettings.fogStartDistance < 500 || RenderSettings.fogEndDistance <= RenderSettings.fogStartDistance
            || preset.fog != LightingPreset.State.Enabled || preset.fogStartDistance < 500)
            throw new Exception("LitMoss player builds require valid distant linear fog in both scene and lighting preset.");
        if (Object.FindObjectsOfType<Level>().Length != 1 || Object.FindObjectsOfType<PlayerSpawner>().Length != 1)
            throw new Exception("Scene must contain one Level and one player spawn.");
        foreach (var renderer in Object.FindObjectsOfType<MeshRenderer>())
            if (renderer.sharedMaterials.Any(m => m == null || m.shader == null)) throw new Exception("Missing material on " + renderer.name);
        foreach (var component in Object.FindObjectsOfType<Transform>())
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(component.gameObject) != 0)
                throw new Exception("Missing script on " + component.name);
        if (Object.FindObjectsOfType<Camera>().Length != 0) throw new Exception("A development camera was left in the scene.");
        Physics.SyncTransforms();
        ValidateArenaPanels();
        int physicalBladeTests = 0;
        foreach (var group in Object.FindObjectsOfType<ColliderGroup>().Where(g => g.colliderGroupId == "PropSpikes"))
        {
            foreach (var collider in group.GetComponentsInChildren<MeshCollider>())
            {
                foreach (string target in new[] { "Ragdoll", "Avatar", "NPC", "PlayerLocomotion" })
                {
                    int layer = LayerMask.NameToLayer(target);
                    if (layer < 0 || Physics.GetIgnoreLayerCollision(collider.gameObject.layer, layer))
                        throw new Exception("Blade collision is disabled against " + target);
                }
                if (!collider.convex || Vector3.Distance(collider.transform.lossyScale, Vector3.one) > .001f)
                    throw new Exception("Hazard collision must be convex with an unscaled damager frame.");
                float length = collider.sharedMesh.bounds.max.y;
                var ray = new Ray(collider.transform.TransformPoint(new Vector3(.05f, length * 1.2f, 0)), -collider.transform.up);
                if (!collider.Raycast(ray, out var hit, length * 1.5f)) throw new Exception("Blade collider misses ray near its point.");
                physicalBladeTests++;
            }
            foreach (var edge in group.GetComponentsInChildren<Damager>().Where(d => d.name == "Upward cutting edge"))
                if (Vector3.Dot(edge.transform.forward, Vector3.up) < .9f)
                    throw new Exception("Support blade cutting edge does not face upward.");
        }
        if (physicalBladeTests != expectedBladeCount) throw new Exception("Hazard count differs from generated blades: " + physicalBladeTests + " / " + expectedBladeCount);
        foreach (float side in new[] { -1f, 1f }) foreach (float z in new[] { -2.8f, 2.8f })
            if (!Physics.Raycast(new Vector3(side * 13.5f, .7f, z), Vector3.right * side, 1.2f, 1))
                throw new Exception("Missing half wall beside bridge entrance.");
        int floorSamples = 0;
        for (int x = -13; x <= 13; x++) foreach (float z in new[] { -1.2f, 0, 1.2f })
        {
            RaycastHit hit;
            if (!Physics.Raycast(new Vector3(x, .25f, z), Vector3.down, out hit, .5f, 1, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(hit.point.y) > .015f) throw new Exception("Uneven walking surface at " + x + "," + z);
            floorSamples++;
        }
        RaycastHit obstruction;
        if (Physics.CapsuleCast(new Vector3(-13.5f, .35f, 0), new Vector3(-13.5f, 1.5f, 0), .3f,
            Vector3.right, out obstruction, 27, 1, QueryTriggerInteraction.Ignore))
            throw new Exception("Bridge walking capsule obstructed by " + obstruction.collider.name);
        File.WriteAllText(Path.Combine(source, "work", "scene-validation.json"), new JObject {
            ["levelCount"] = 1, ["playerSpawners"] = 1, ["enemySpawners"] = 6,
            ["bridgeLengthMetres"] = 28, ["bridgeWidthMetres"] = BridgeWidth,
            ["spikeSpacingMetres"] = SpikeSpacing,
            ["piercingDamagers"] = Object.FindObjectsOfType<Damager>().Count(d => d.damagerID == "PropSpike"),
            ["physicalBladeRaycasts"] = physicalBladeTests,
            ["bladeLayer"] = "Default", ["characterLayerPairsEnabled"] = true,
            ["upwardCuttingEdges"] = Object.FindObjectsOfType<Damager>().Count(d => d.name == "Upward cutting edge"),
            ["platformEdgesMetres"] = new JArray(-14, 14), ["columnCentresMetres"] = new JArray(-7, 0, 7),
            ["equalSpanMetres"] = 7, ["entranceHalfWalls"] = 4,
            ["supportRingsPerColumn"] = 6, ["bladesPerSupportRing"] = 16, ["supportBladeLengthMetres"] = 1.7f,
            ["bakedLightmaps"] = LightmapSettings.lightmaps.Length,
            ["levelFloorSamples"] = floorSamples, ["walkingCapsuleClear"] = true,
            ["pitDepthMetres"] = 14, ["navigationComplete"] = true,
            ["renderers"] = Object.FindObjectsOfType<MeshRenderer>().Length,
            ["fogEnabled"] = RenderSettings.fog, ["fogMode"] = RenderSettings.fogMode.ToString(),
            ["fogStartMetres"] = RenderSettings.fogStartDistance, ["fogEndMetres"] = RenderSettings.fogEndDistance,
            ["bookYawDegrees"] = GameObject.Find("WaveAltar").transform.eulerAngles.y,
            ["missingScripts"] = 0, ["cameras"] = 0
        }.ToString());
    }

    static void RenderPreview(Vector3 position, Vector3 target, string file)
    {
        var camera = new GameObject("Temporary preview camera").AddComponent<Camera>();
        camera.transform.position = position;
        camera.transform.rotation=Quaternion.LookRotation(target-position,Mathf.Abs(Vector3.Dot((target-position).normalized,Vector3.up))>.98f?Vector3.forward:Vector3.up);
        camera.fieldOfView = 65;
        camera.farClipPlane = 600;
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.backgroundColor = new Color(.50f, .68f, .88f);
        var rt = new RenderTexture(1440, 900, 24);
        camera.targetTexture = rt;
        var originalSky = RenderSettings.skybox;
        var previewSky = PitNightAtmosphere.PreviewSky(originalSky);
        RenderSettings.skybox = previewSky;
        try { camera.Render(); }
        finally { RenderSettings.skybox = originalSky; Object.DestroyImmediate(previewSky); }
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
        material.shader = shader;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", 0);
        if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 0);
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
        // A primitive cylinder comes with a capsule collider. Its radius forces
        // shallow capitals above the deck; use the actual cylindrical mesh instead.
        Object.DestroyImmediate(go.GetComponent<Collider>());
        var collider = go.AddComponent<MeshCollider>();
        collider.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        collider.sharedMaterial = material == iron ? metalPhysics : stonePhysics;
    }

    static Mesh spikeMesh;
    static GameObject Spike(Vector3 position, Vector3 direction, float length)
    {
        if (spikeMesh == null) spikeMesh = GetClosedSpikeMesh();
        var go = new GameObject("Spike", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(architecture);
        go.transform.position = position;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, direction);
        go.transform.localScale = new Vector3(1, length, 1);
        go.GetComponent<MeshFilter>().sharedMesh = spikeMesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = iron;
        return go;
    }

    static Mesh GetClosedSpikeMesh()
    {
        if (closedSpikeMesh != null) return closedSpikeMesh;
        closedSpikeMesh = new Mesh { name = "SwordBlade" };
        // Thin single-edged katana profile: a flat spine, one sharp edge (+X),
        // slight curvature and an oblique point. Local Y runs along the blade.
        var crossSection = new[] { new Vector3(.035f, 0, 0),
            new Vector3(-.035f, 0, .006f), new Vector3(-.035f, 0, -.006f) };
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        Action<Vector3, Vector3, Vector3> face = (a, b, c) => {
            int index = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            triangles.AddRange(new[] { index, index + 1, index + 2 });
        };
        var heights = new[] { 0f, .5f, .96f };
        var curves = new[] { 0f, .005f, .025f };
        for (int i = 0; i < 3; i++)
        {
            Vector3 a = crossSection[i], b = crossSection[(i + 1) % 3];
            for (int j = 0; j < heights.Length - 1; j++)
            {
                Vector3 low = new Vector3(curves[j], heights[j], 0);
                Vector3 high = new Vector3(curves[j + 1], heights[j + 1], 0);
                face(a + low, a + high, b + low);
                face(b + low, a + high, b + high);
            }
            Vector3 shoulder = new Vector3(.025f, .96f, 0);
            face(a + shoulder, new Vector3(.075f, 1, 0), b + shoulder);
            face(Vector3.zero, a, b);
        }
        closedSpikeMesh.SetVertices(vertices);
        closedSpikeMesh.SetTriangles(triangles, 0);
        closedSpikeMesh.RecalculateNormals();
        SaveAsset(closedSpikeMesh, Root + "/Generated/SpikeCollision.asset");
        closedSpikeMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Generated/SpikeCollision.asset");
        return closedSpikeMesh;
    }

    static ColliderGroup CreatePiercingGroup(string name)
    {
        var root = new GameObject(name);
        root.transform.SetParent(architecture);
        var body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        root.AddComponent<CollisionHandler>().checkMinVelocity = false;
        var group = root.AddComponent<ColliderGroup>();
        group.colliderGroupId = "PropSpikes";
        return group;
    }

    static Mesh CollisionBladeMesh(float length)
    {
        int key = Mathf.RoundToInt(length * 100);
        if (collisionBladeMeshes.TryGetValue(key, out var existing)) return existing;
        var mesh = Object.Instantiate(GetClosedSpikeMesh());
        mesh.name = "KatanaCollision" + key;
        mesh.vertices = mesh.vertices.Select(v => new Vector3(v.x, v.y * length, v.z)).ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = Root + "/Generated/KatanaCollision" + key + ".asset";
        SaveAsset(mesh, path);
        mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        collisionBladeMeshes.Add(key, mesh);
        return mesh;
    }

    static void AddPiercingBlade(ColliderGroup group, Vector3 position, Quaternion rotation, float length, float depth)
    {
        expectedBladeCount++;
        var physical = new GameObject("Piercing sword collider");
        // PhysicObject ignores characters in B&S. These are solid environment
        // hazards, so use the layer shared by the bridge and platform geometry.
        physical.layer = LayerMask.NameToLayer("Default");
        physical.transform.SetParent(group.transform);
        physical.transform.SetPositionAndRotation(position, rotation);
        var collider = physical.AddComponent<MeshCollider>();
        // Keep native damager frames at unit scale; bake length into the mesh.
        collider.sharedMesh = CollisionBladeMesh(length);
        collider.convex = true;
        collider.sharedMaterial = metalPhysics;
        var tip = new GameObject("Piercing tip").transform;
        tip.SetParent(physical.transform, false);
        tip.localPosition = new Vector3(.075f, length, 0);
        tip.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        var damager = tip.gameObject.AddComponent<Damager>();
        damager.colliderGroup = group;
        damager.colliderOnly = collider;
        damager.collisionHandler = group.GetComponent<CollisionHandler>();
        damager.damagerID = "PropSpike";
        damager.direction = Damager.Direction.Forward;
        damager.penetrationDepth = depth;
        damager.penetrationLength = 0;
        damager.penetrationExitOnMaxDepth = false;
        if (group.name.StartsWith("Support blade hazards"))
        {
            // A falling body meets the upward cutting edge, not necessarily the tip.
            var edge = new GameObject("Upward cutting edge").transform;
            edge.SetParent(physical.transform, false);
            edge.localPosition = new Vector3(.045f, .49f * length, 0);
            edge.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            var cut = edge.gameObject.AddComponent<Damager>();
            cut.colliderGroup = group;
            cut.colliderOnly = collider;
            cut.collisionHandler = damager.collisionHandler;
            // Loaded explicitly by the runtime initializer after the catalog is ready.
            cut.direction = Damager.Direction.Forward;
            cut.penetrationDepth = .07f;
            cut.penetrationLength = length * .92f;
            cut.penetrationExitOnMaxDepth = false;
        }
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
        else if(asset is Mesh incoming && existing is Mesh mesh)
        {
            // Updating serialized Mesh fields alone can leave Unity's existing
            // native/GPU buffers stale when a procedural asset changes shape.
            // Refill through Mesh APIs and explicitly refresh its render data.
            mesh.Clear(false);mesh.indexFormat=incoming.indexFormat;
            mesh.vertices=incoming.vertices;mesh.normals=incoming.normals;
            if(incoming.tangents.Length>0)mesh.tangents=incoming.tangents;
            if(incoming.colors.Length>0)mesh.colors=incoming.colors;
            for(int channel=0;channel<8;channel++)
            {
                var uv=new List<Vector4>();incoming.GetUVs(channel,uv);
                if(uv.Count>0)mesh.SetUVs(channel,uv);
            }
            mesh.subMeshCount=incoming.subMeshCount;
            for(int i=0;i<incoming.subMeshCount;i++)mesh.SetIndices(incoming.GetIndices(i),incoming.GetTopology(i),i,false);
            mesh.bounds=incoming.bounds;mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);
        }
        else { EditorUtility.CopySerialized(asset, existing); EditorUtility.SetDirty(existing); }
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

