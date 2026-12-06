using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ThunderRoad;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ThePit
{
    // Runtime diagnostic, scoped to this level. It logs before changing lighting,
    // then enforces valid distant linear fog after level initialization finishes.
    public sealed partial class PitLightingModule : LevelModule
    {
        public string planetTextureAddress;
        public string cloudTextureAddress;
        public string[] stoneTextureAddresses;
        public string arenaPanelMaterialAddress;
        AsyncOperationHandle<Material> arenaPanelMaterialHandle;
        readonly Dictionary<Renderer, Material> originalPanelMaterials = new Dictionary<Renderer, Material>();
        static readonly string[] StoneSampleNames = {
            "PitCutstone", "PitChippedStone", "PitCliffRock", "PitOutpostWall", "PitFlagstone", "PitInteriorCutstone", "PitWallTorchAtlas"
        };
        readonly List<AsyncOperationHandle<Texture2D>> stoneHandles = new List<AsyncOperationHandle<Texture2D>>();
        readonly Dictionary<Renderer,Material[]> originalStoneMaterials = new Dictionary<Renderer,Material[]>();
        readonly List<Material> ownedStoneMaterials = new List<Material>();
        bool stoneLoadingStarted, unloaded;
        Material originalSky, ownedSky;
        AsyncOperationHandle<Texture2D> planetHandle, cloudHandle;
        bool originalFog;
        FogMode originalFogMode;
        Color originalFogColor;
        float originalFogStart, originalFogEnd;
        bool captured;
        int stage;
        float nextSample;
        readonly List<CollisionHandler> hazardHandlers = new List<CollisionHandler>();
        int supportContactSamples, floorContactSamples;

        public override IEnumerator OnPlayerSpawnCoroutine()
        {
            stage = 1;
            nextSample = Time.unscaledTime + 1;
            yield return null;
            if(ownedSky!=null) yield break;
            originalSky=RenderSettings.skybox;
            if(originalSky==null || originalSky.shader.name!="ThePit/Prototype Night Sky") yield break;
            ownedSky=new Material(originalSky);
            RenderSettings.skybox=ownedSky;
            if(!string.IsNullOrEmpty(planetTextureAddress))
            {
                planetHandle=Addressables.LoadAssetAsync<Texture2D>(planetTextureAddress);
                yield return planetHandle;
                if(ownedSky==null) yield break;
                if(planetHandle.Status==AsyncOperationStatus.Succeeded)
                {
                    ownedSky.SetTexture("_PlanetTex",planetHandle.Result);ownedSky.SetFloat("_NativePlanet",1);
                    Debug.Log("TPLIGHT SKY planet loaded: "+planetTextureAddress);
                }
                else Debug.LogWarning("TPLIGHT SKY native planet unavailable; using fallback disc");
            }
            if(!string.IsNullOrEmpty(cloudTextureAddress))
            {
                cloudHandle=Addressables.LoadAssetAsync<Texture2D>(cloudTextureAddress);
                yield return cloudHandle;
                if(ownedSky==null) yield break;
                if(cloudHandle.Status==AsyncOperationStatus.Succeeded)
                {
                    ownedSky.SetTexture("_CloudTex",cloudHandle.Result);ownedSky.SetFloat("_NativeClouds",1);
                    Debug.Log("TPLIGHT SKY clouds loaded: "+cloudTextureAddress);
                }
                else Debug.LogWarning("TPLIGHT SKY native cloud mask unavailable; clouds omitted");
            }
            yield return LoadArenaPanelMaterial();
            yield return LoadStoneSamples();
            yield return LoadTorchFlames();
        }

        IEnumerator LoadArenaPanelMaterial()
        {
            if (string.IsNullOrEmpty(arenaPanelMaterialAddress)) yield break;
            arenaPanelMaterialHandle = Addressables.LoadAssetAsync<Material>(arenaPanelMaterialAddress);
            yield return arenaPanelMaterialHandle;
            if (unloaded) yield break;
            if (arenaPanelMaterialHandle.Status != AsyncOperationStatus.Succeeded || arenaPanelMaterialHandle.Result == null)
            {
                Debug.LogWarning("THEPIT could not load the native Arena panel material.");
                yield break;
            }
            foreach (var root in level.gameObject.scene.GetRootGameObjects())
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.sharedMaterial?.name != "PitArenaSpikePanel") continue;
                originalPanelMaterials.Add(renderer, renderer.sharedMaterial);
                renderer.sharedMaterial = arenaPanelMaterialHandle.Result;
            }
            Debug.Log("THEPIT native Arena material applied to " + originalPanelMaterials.Count + " panels");
        }

        IEnumerator LoadStoneSamples()
        {
            if (stoneLoadingStarted || unloaded || stoneTextureAddresses == null) yield break;
            stoneLoadingStarted = true;
            var scene = level.gameObject.scene;
            var renderers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            for (int i = 0; i < Math.Min(stoneTextureAddresses.Length, StoneSampleNames.Length); i++)
            {
                if (string.IsNullOrEmpty(stoneTextureAddresses[i])) continue;
                string materialName = StoneSampleNames[i];
                var targets = renderers.Where(renderer => renderer != null &&
                    renderer.sharedMaterials.Any(material => material != null && material.name == materialName)).ToArray();
                if (targets.Length == 0) continue;
                var handle = Addressables.LoadAssetAsync<Texture2D>(stoneTextureAddresses[i]);
                stoneHandles.Add(handle);
                yield return handle;
                if (unloaded) yield break;
                if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
                {
                    Debug.LogWarning("THEPIT material using fallback: " + materialName);
                    continue;
                }
                var firstTarget = targets.FirstOrDefault(renderer => renderer != null);
                if (firstTarget == null) continue;
                var original = firstTarget.sharedMaterials.First(m => m != null && m.name == materialName);
                var textured = new Material(original);
                textured.SetTexture("_BaseMap", handle.Result);
                ownedStoneMaterials.Add(textured);
                foreach (var target in targets)
                {
                    if (target == null) continue;
                    if (!originalStoneMaterials.ContainsKey(target)) originalStoneMaterials.Add(target, target.sharedMaterials);
                    var slots = target.sharedMaterials;
                    for (int slot = 0; slot < slots.Length; slot++)
                        if (slots[slot] != null && slots[slot].name == materialName) slots[slot] = textured;
                    target.sharedMaterials = slots;
                }
                Debug.Log("THEPIT material loaded: " + materialName);
            }
        }

        public override void Update()
        {
            // A delayed lighting-preset application may reassign the original
            // material. Retain this level's clone with its loaded native textures.
            if(ownedSky!=null && RenderSettings.skybox==originalSky) RenderSettings.skybox=ownedSky;
            UpdateTorchFlames();
            if (stage == 0 || Time.unscaledTime < nextSample) return;
            if (stage == 1)
            {
                Snapshot("before-fog-guard");
                ApplyRuntimeFog();
                InitializeHazards();
                nextSample = Time.unscaledTime + 2;
                stage = 2;
            }
            else if (stage == 2)
            {
                Snapshot("after-fog-guard-2s");
                nextSample = Time.unscaledTime + 4;
                stage = 3;
            }
            else { Snapshot("after-fog-guard-6s"); stage = 0; }
        }

        void ApplyRuntimeFog()
        {
            if (captured) return;
            originalFog = RenderSettings.fog;
            originalFogMode = RenderSettings.fogMode;
            originalFogColor = RenderSettings.fogColor;
            originalFogStart = RenderSettings.fogStartDistance;
            originalFogEnd = RenderSettings.fogEndDistance;
            captured = true;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 500;
            RenderSettings.fogEndDistance = 1000;
            RenderSettings.fogColor = new Color(.012f, .018f, .045f, 1);
            Debug.Log("TPLIGHT v0.12 lower-level night fog guard enabled (500–1000m); scene moonlight retained; bridge width=3m");
        }

        void InitializeHazards()
        {
            if (hazardHandlers.Count != 0) return;
            var spikeData = Catalog.GetData<DamagerData>("PropSpike", false);
            var slashData = Catalog.GetData<DamagerData>("SwordSlash1H", false);
            var groupData = Catalog.GetData<ColliderGroupData>("PropSpikes", false);
            if (spikeData == null || slashData == null || groupData == null)
            {
                Debug.LogError("TPLIGHT HAZARD_INIT missing native PropSpike/SwordSlash1H/PropSpikes data");
                return;
            }
            InitializeArenaPanels(spikeData, groupData);
            foreach (var group in UnityEngine.Object.FindObjectsOfType<ColliderGroup>().Where(g =>
                g.gameObject.scene == level.gameObject.scene && g.colliderGroupId == "PropSpikes"))
            {
                var handler = group.GetComponent<CollisionHandler>();
                if (handler == null) continue;
                bool hadData = group.data != null;
                bool wasActive = handler.active && handler.enabled;
                // ColliderGroup.Start skips catalog loading when a handler already
                // exists. Environment groups with our handler therefore need this.
                group.Load(groupData);
                handler.SetMaxCollision(Catalog.gameData.maxObjectCollision);
                handler.active = true;
                handler.enabled = true;
                handler.checkMinVelocity = false;
                int tips = 0, edges = 0;
                var collider = group.GetComponentInChildren<Collider>();
                if (collider != null)
                    foreach (string target in new[] { "Ragdoll", "Avatar", "NPC", "PlayerLocomotion" })
                    {
                        int targetLayer = LayerMask.NameToLayer(target);
                        bool collides = targetLayer >= 0 && !Physics.GetIgnoreLayerCollision(collider.gameObject.layer, targetLayer);
                        Debug.Log($"TPLIGHT HAZARD_LAYER group={group.name} blade={LayerMask.LayerToName(collider.gameObject.layer)} target={target} collides={collides}");
                    }
                foreach (var damager in group.GetComponentsInChildren<Damager>())
                {
                    bool edge = damager.name == "Upward cutting edge";
                    if (damager.data == null || damager.collisionHandler != handler)
                        damager.Load(edge ? slashData : spikeData, handler);
                    // Load clones the catalog data, so this only affects our hazard.
                    damager.data.minSelfVelocity = 0;
                    if (edge) edges++; else tips++;
                }
                handler.OnCollisionStartEvent += OnHazardContact;
                hazardHandlers.Add(handler);
                Debug.Log($"TPLIGHT HAZARD_INIT group={group.name} priorData={hadData} priorActive={wasActive} tips={tips} edges={edges} loadedData={group.data?.id} handler={handler.active}/{handler.enabled}");
            }
        }

        void InitializeArenaPanels(DamagerData spikeData, ColliderGroupData spikeGroup)
        {
            var metalGroup = Catalog.GetData<ColliderGroupData>("PropMetal", false);
            var bluntData = Catalog.GetData<DamagerData>("PropBlunt", false);
            foreach (var handler in UnityEngine.Object.FindObjectsOfType<CollisionHandler>().Where(h =>
                h.gameObject.scene == level.gameObject.scene && h.name == "Arena metal spike panel"))
            {
                foreach (var group in handler.GetComponentsInChildren<ColliderGroup>())
                {
                    var data = group.colliderGroupId == "PropSpikes" ? spikeGroup : metalGroup;
                    if (group.data == null && data != null) group.Load(data);
                }
                handler.SetMaxCollision(Catalog.gameData.maxObjectCollision);
                handler.active = true;
                handler.enabled = true;
                handler.checkMinVelocity = false;
                int spikes = 0;
                foreach (var damager in handler.GetComponentsInChildren<Damager>())
                {
                    bool piercing = damager.damagerID == "PropSpike";
                    var data = piercing ? spikeData : bluntData;
                    if (data == null) continue;
                    if (damager.data == null || damager.collisionHandler != handler) damager.Load(data, handler);
                    // The mounted panel is stationary. A moving target provides the impact.
                    if (piercing) { damager.data.minSelfVelocity = 0; spikes++; }
                }
                handler.OnCollisionStartEvent += OnHazardContact;
                hazardHandlers.Add(handler);
                Debug.Log("THEPIT Arena panel initialized with " + spikes + " piercing points");
            }
        }

        void OnHazardContact(CollisionInstance collision)
        {
            var part = collision.targetCollider?.GetComponentInParent<RagdollPart>()
                ?? collision.sourceCollider?.GetComponentInParent<RagdollPart>();
            if (part == null) return;
            var group = collision.sourceColliderGroup?.colliderGroupId == "PropSpikes"
                ? collision.sourceColliderGroup : collision.targetColliderGroup;
            if (group == null || group.colliderGroupId != "PropSpikes") return;
            bool support = group.name.StartsWith("Support blade hazards");
            if (support ? supportContactSamples >= 24 : floorContactSamples >= 24) return;
            if (support) supportContactSamples++; else floorContactSamples++;
            Debug.Log($"TPLIGHT HAZARD_CONTACT group={group.name} part={part.name} source={collision.sourceCollider?.name} target={collision.targetCollider?.name} damager={collision.damageStruct.damager?.name} penetration={collision.damageStruct.penetration} damage={collision.damageStruct.damage} ignored={collision.ignoreDamage}");
        }

        static string C(Color c) => $"({c.r:F3},{c.g:F3},{c.b:F3},{c.a:F3})";
        static void Snapshot(string stage)
        {
            try
            {
                Debug.Log($"TPLIGHT stage={stage} fog={RenderSettings.fog} mode={RenderSettings.fogMode} start={RenderSettings.fogStartDistance} end={RenderSettings.fogEndDistance} fogColor={C(RenderSettings.fogColor)} shaderFogParams={Shader.GetGlobalVector("unity_FogParams")} shaderFogColor={Shader.GetGlobalVector("unity_FogColor")}");
                Debug.Log($"TPLIGHT stage={stage} pipeline={GraphicsSettings.currentRenderPipeline?.name} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} ambientMode={RenderSettings.ambientMode} ambient={C(RenderSettings.ambientLight)} ambientIntensity={RenderSettings.ambientIntensity} fog={RenderSettings.fog} lightmaps={LightmapSettings.lightmaps.Length} unityProbes={LightmapSettings.lightProbes?.count ?? 0} nativeVolumes={LightProbeVolume.list.Count}");
                Debug.Log($"TPLIGHT stage={stage} tonemapping={Shader.GetGlobalVector("_TonemappingSettings")} masterBlend={Shader.GetGlobalFloat("_TonemappingMasterBlend")} mainLight={Shader.GetGlobalVector("_MainLightColor")} SHAr={Shader.GetGlobalVector("unity_SHAr")} oceanUnder={Shader.GetGlobalFloat("GlobalOceanUnder")} oceanUse={Shader.GetGlobalFloat("GlobalOceanUse")}");
                foreach (var light in UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.type == LightType.Directional || l.name.Contains("visibility") || l.name.Contains("Combat")))
                    Debug.Log($"TPLIGHT light={light.name} type={light.type} enabled={light.isActiveAndEnabled} intensity={light.intensity} color={C(light.color)} isBaked={light.bakingOutput.isBaked} bakingMode={light.bakingOutput.lightmapBakeType} mask={light.cullingMask} position={light.transform.position} sun={light == RenderSettings.sun}");
                foreach (var volume in UnityEngine.Object.FindObjectsOfType<Volume>())
                {
                    ColorAdjustments color;
                    if (volume.sharedProfile != null && volume.sharedProfile.TryGet(out color))
                        Debug.Log($"TPLIGHT volume={volume.name} enabled={volume.isActiveAndEnabled} global={volume.isGlobal} weight={volume.weight} priority={volume.priority} postExposure={color.postExposure.value} contrast={color.contrast.value} saturation={color.saturation.value} filter={C(color.colorFilter.value)}");
                }
                foreach (var renderer in UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r is SkinnedMeshRenderer || r.name.StartsWith("Bridge slab")).Take(12))
                {
                    var properties = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(properties);
                    Debug.Log($"TPLIGHT propertyBlock renderer={renderer.name} empty={properties.isEmpty} volume={properties.GetFloat("_UseProbeVolume")} SHAr={properties.GetVector("unity_SHAr")} probeTexture={properties.GetTexture("_ProbeVolumeShR")?.name}");
                    foreach (var mat in renderer.sharedMaterials.Where(m => m != null).Take(1))
                        Debug.Log($"TPLIGHT renderer={renderer.name} shader={mat.shader?.name} lightmap={renderer.lightmapIndex} probes={renderer.lightProbeUsage} base={(mat.HasProperty("_BaseColor") ? C(mat.GetColor("_BaseColor")) : "n/a")} volume={(mat.HasProperty("_UseProbeVolume") ? mat.GetFloat("_UseProbeVolume").ToString() : "n/a")} probeTexture={(mat.HasProperty("_ProbeVolumeShR") ? mat.GetTexture("_ProbeVolumeShR")?.name : "n/a")} keywords={string.Join(",", mat.shaderKeywords)}");
                }
            }
            catch (Exception e) { Debug.LogWarning("TPLIGHT snapshot failed: " + e.Message); }
        }

        public override void OnUnload()
        {
            unloaded = true;
            UnloadTorchFlames();
            foreach (var entry in originalPanelMaterials)
                if (entry.Key != null) entry.Key.sharedMaterial = entry.Value;
            originalPanelMaterials.Clear();
            if (arenaPanelMaterialHandle.IsValid()) Addressables.Release(arenaPanelMaterialHandle);
            foreach (var entry in originalStoneMaterials)
                if (entry.Key != null) entry.Key.sharedMaterials = entry.Value;
            originalStoneMaterials.Clear();
            foreach (var material in ownedStoneMaterials) UnityEngine.Object.Destroy(material);
            ownedStoneMaterials.Clear();
            foreach (var handle in stoneHandles)
                if (handle.IsValid()) Addressables.Release(handle);
            stoneHandles.Clear();
            if(ownedSky!=null)
            {
                if(RenderSettings.skybox==ownedSky) RenderSettings.skybox=originalSky;
                UnityEngine.Object.Destroy(ownedSky);ownedSky=null;
            }
            if(planetHandle.IsValid()) Addressables.Release(planetHandle);
            if(cloudHandle.IsValid()) Addressables.Release(cloudHandle);
            foreach (var handler in hazardHandlers)
                if (handler != null) handler.OnCollisionStartEvent -= OnHazardContact;
            hazardHandlers.Clear();
            if (captured)
            {
                RenderSettings.fog = originalFog;
                RenderSettings.fogMode = originalFogMode;
                RenderSettings.fogColor = originalFogColor;
                RenderSettings.fogStartDistance = originalFogStart;
                RenderSettings.fogEndDistance = originalFogEnd;
                captured = false;
            }
        }
    }
}
