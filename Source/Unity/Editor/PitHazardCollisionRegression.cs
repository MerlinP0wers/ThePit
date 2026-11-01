using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

// Exercise actual layer-filtered dynamic contacts. Collider.Raycast alone ignores
// the collision matrix and therefore failed to expose the previous layer error.
public static class PitHazardCollisionRegression
{
    public static void Run(string source)
    {
        if (Object.FindObjectsOfType<Rigidbody>().Any(b => !b.isKinematic))
            throw new Exception("Collision regression requires an editor scene without existing dynamic bodies.");
        bool auto = Physics.autoSimulation;
        var root = new GameObject("Temporary hazard collision regression");
        var names = new[] { "Ragdoll", "Ragdoll", "Avatar", "NPC", "PlayerLocomotion" };
        var actors = new Rigidbody[names.Length];
        var maximumChange = new float[names.Length];
        try
        {
            Physics.autoSimulation = false;
            var mesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Personal/ThePit/Generated/KatanaCollision140.asset");
            for (int i = 0; i < names.Length; i++)
            {
                var blade = new GameObject("Test blade " + i);
                blade.transform.SetParent(root.transform);
                blade.transform.position = new Vector3(i * 3, 100, 0);
                blade.layer = LayerMask.NameToLayer(i == 0 ? "PhysicObject" : "Default");
                var body = blade.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var collider = blade.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                collider.convex = true;
                var actor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                actor.transform.SetParent(root.transform);
                actor.transform.position = new Vector3(i * 3 + .05f, 102.2f, 0);
                actor.transform.localScale = Vector3.one * .24f;
                actor.layer = LayerMask.NameToLayer(names[i]);
                var rb = actor.AddComponent<Rigidbody>();
                rb.useGravity = false;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.velocity = Vector3.down * 2;
                actors[i] = rb;
            }
            Physics.SyncTransforms();
            for (int step = 0; step < 120; step++)
            {
                Physics.Simulate(1f / 120);
                for (int i = 0; i < actors.Length; i++)
                    maximumChange[i] = Mathf.Max(maximumChange[i], (actors[i].velocity - Vector3.down * 2).magnitude);
            }
            var results = new JArray();
            for (int i = 0; i < names.Length; i++)
                results.Add(new JObject { ["bladeLayer"] = i == 0 ? "PhysicObject" : "Default",
                    ["bodyLayer"] = names[i], ["velocityChange"] = maximumChange[i],
                    ["collisionResponse"] = maximumChange[i] > .05f });
            File.WriteAllText(Path.Combine(source, "work", "hazard-collision-regression.json"), results.ToString());
            if (maximumChange[0] > .05f || maximumChange.Skip(1).Any(v => v <= .05f))
                throw new Exception("Layer collision regression failed; inspect hazard-collision-regression.json.");
            Debug.Log("THEPIT physics regression passed: old layer permits pass-through; solid layer contacts all four character layers.");
        }
        finally
        {
            Object.DestroyImmediate(root);
            Physics.autoSimulation = auto;
        }
    }
}
