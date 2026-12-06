using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ThunderRoad;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ThePit
{
    public sealed partial class PitLightingModule
    {
        public string torchPrefabAddress;
        // The native motion-vector material, the wall torch's color sheet,
        // and its matching motion-vector sheet.
        public string[] torchFireAddresses;
        const string TorchFlameMount = "Wall torch flame mount";

        sealed class TorchFlame
        {
            public Transform mount;
            public MeshRenderer fallback;
            public GameObject effect;
        }

        readonly List<TorchFlame> torchFlames = new List<TorchFlame>();
        AsyncOperationHandle<GameObject> torchPrefabHandle;
        AsyncOperationHandle<Material> torchFireHandle;
        AsyncOperationHandle<Texture2D> torchColorHandle, torchMotionHandle;
        Material wallFire;
        GameObject inactiveTemplateRoot, emberTemplate;
        float nextTorchUpdate;

        IEnumerator LoadTorchFlames()
        {
            if (unloaded) yield break;
            if (torchFireAddresses?.Length == 3 && torchFireAddresses.All(a => !string.IsNullOrEmpty(a)))
            {
                torchFireHandle = Addressables.LoadAssetAsync<Material>(torchFireAddresses[0]);
                torchColorHandle = Addressables.LoadAssetAsync<Texture2D>(torchFireAddresses[1]);
                torchMotionHandle = Addressables.LoadAssetAsync<Texture2D>(torchFireAddresses[2]);
                yield return torchFireHandle;
                if (unloaded) yield break;
                yield return torchColorHandle;
                if (unloaded) yield break;
                yield return torchMotionHandle;
                if (unloaded) yield break;
                if (torchFireHandle.Status == AsyncOperationStatus.Succeeded &&
                    torchColorHandle.Status == AsyncOperationStatus.Succeeded &&
                    torchMotionHandle.Status == AsyncOperationStatus.Succeeded &&
                    torchFireHandle.Result != null && torchFireHandle.Result.shader != null &&
                    torchFireHandle.Result.shader.isSupported)
                {
                    wallFire = new Material(torchFireHandle.Result) { name = "The Pit wall torch flipbook" };
                    wallFire.SetTexture("_MainTex", torchColorHandle.Result);
                    wallFire.SetTexture("_MotionVectors", torchMotionHandle.Result);
                    var tint = new Color(4f, 1.6156863f, 0f, 0f);
                    wallFire.SetColor("_Color", tint);
                    if (wallFire.HasProperty("Color_c0e80bc0092a45d7a36289291c3774f4"))
                        wallFire.SetColor("Color_c0e80bc0092a45d7a36289291c3774f4", tint);
                    wallFire.SetFloat("_New_Flowmap_Intensity", .1f);
                    wallFire.SetFloat("_Flowmap_Intensity", .15f);
                }
            }

            if (!string.IsNullOrEmpty(torchPrefabAddress))
            {
                torchPrefabHandle = Addressables.LoadAssetAsync<GameObject>(torchPrefabAddress);
                yield return torchPrefabHandle;
                if (unloaded) yield break;
                var embers = torchPrefabHandle.Status == AsyncOperationStatus.Succeeded
                    ? torchPrefabHandle.Result?.transform.Find("Effects/Flames/FireEmbers (1)")
                    : null;
                if (embers != null)
                {
                    // Particle-only copy. The handheld item controls its own
                    // effect through scripts that expect the rest of the item.
                    inactiveTemplateRoot = new GameObject("The Pit ember template");
                    inactiveTemplateRoot.SetActive(false);
                    inactiveTemplateRoot.transform.SetParent(level.transform, false);
                    emberTemplate = Object.Instantiate(embers.gameObject, inactiveTemplateRoot.transform, false);
                    foreach (var component in emberTemplate.GetComponentsInChildren<Component>(true))
                        if (component != null && !(component is Transform || component is ParticleSystem ||
                                                   component is ParticleSystemRenderer))
                            Object.Destroy(component);
                    yield return null;
                    if (unloaded) yield break;
                }
            }

            if (wallFire == null)
                Debug.LogWarning("THEPIT wall-torch shader or textures unavailable; using animated fallback flames.");
            if (wallFire == null && emberTemplate == null) yield break;
            foreach (var root in level.gameObject.scene.GetRootGameObjects())
            foreach (var mount in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == TorchFlameMount))
                torchFlames.Add(new TorchFlame { mount = mount, fallback = mount.GetComponent<MeshRenderer>() });
            Debug.Log("THEPIT torch effects loaded at " + torchFlames.Count + " mounts; wall flipbook=" +
                (wallFire != null) + ", embers=" + (emberTemplate != null));
            UpdateTorchFlames();
        }

        void AddWallFlame(Transform parent)
        {
            var flame = new GameObject("Character-selection torch flame", typeof(ParticleSystem));
            flame.transform.SetParent(parent, false);
            flame.transform.localRotation = new Quaternion(-.5f, .5f, .5f, .5f);
            var particles = flame.GetComponent<ParticleSystem>();
            var main = particles.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = false;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(.15f, .25f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
            main.startColor = new Color(.2264151f, .2264151f, .2264151f, 1);
            main.maxParticles = 45;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            var emission = particles.emission;
            emission.rateOverTime = 5;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .03f;
            var force = particles.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.y = .1f;
            force.z = new ParticleSystem.MinMaxCurve(-.03f, .03f);
            force.randomized = true;
            var rotation = particles.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = Mathf.PI / 4;
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1f, .78236f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            // The game's shader interpolates its 64 frames using this stream
            // and the motion-vector texture. Unity's sheet animation stays off.
            var data = particles.customData;
            data.enabled = true;
            data.SetMode(ParticleSystemCustomData.Custom1, ParticleSystemCustomDataMode.Vector);
            data.SetVectorComponentCount(ParticleSystemCustomData.Custom1, 1);
            data.SetVector(ParticleSystemCustomData.Custom1, 0,
                new ParticleSystem.MinMaxCurve(64f, AnimationCurve.Linear(0f, 0f, 1f, 1f)));

            var renderer = flame.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = wallFire;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.alignment = ParticleSystemRenderSpace.Facing;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.maxParticleSize = 100f;
            renderer.allowRoll = false;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream> {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Custom1X
            });
        }

        void UpdateTorchFlames()
        {
            if (torchFlames.Count == 0 || Player.local == null || Time.unscaledTime < nextTorchUpdate) return;
            nextTorchUpdate = Time.unscaledTime + .3f;
            Vector3 origin = Player.local.transform.position;
            foreach (var torch in torchFlames)
            {
                if (torch.mount == null) continue;
                var effect = torch.effect;
                bool active = effect != null && effect.activeSelf;
                float range = active ? 30f : 26f;
                bool nearby = (torch.mount.position - origin).sqrMagnitude < range * range;
                if (nearby == active) continue;
                if (!nearby)
                {
                    effect.SetActive(false);
                    if (torch.fallback != null) torch.fallback.enabled = true;
                    continue;
                }
                if (effect == null)
                {
                    effect = new GameObject("Wall torch particles");
                    effect.SetActive(false);
                    effect.transform.SetParent(torch.mount, false);
                    if (wallFire != null) AddWallFlame(effect.transform);
                    if (emberTemplate != null)
                        Object.Instantiate(emberTemplate, effect.transform, false);
                    torch.effect = effect;
                }
                effect.SetActive(true);
                foreach (var system in effect.GetComponentsInChildren<ParticleSystem>())
                    system.Play(false);
                if (wallFire != null && torch.fallback != null) torch.fallback.enabled = false;
            }
        }

        void UnloadTorchFlames()
        {
            foreach (var torch in torchFlames)
            {
                if (torch.effect != null) { torch.effect.SetActive(false); Object.Destroy(torch.effect); }
                if (torch.fallback != null) torch.fallback.enabled = true;
            }
            torchFlames.Clear();
            if (inactiveTemplateRoot != null) Object.Destroy(inactiveTemplateRoot);
            if (wallFire != null) Object.Destroy(wallFire);
            if (torchPrefabHandle.IsValid()) Addressables.Release(torchPrefabHandle);
            if (torchFireHandle.IsValid()) Addressables.Release(torchFireHandle);
            if (torchColorHandle.IsValid()) Addressables.Release(torchColorHandle);
            if (torchMotionHandle.IsValid()) Addressables.Release(torchMotionHandle);
        }
    }
}
