using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using ThunderRoad;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static partial class PitPrototypeBuilder
{
    const string NativePanelName = "Arena metal spike panel";
    const string NativeTorchMaterial = "PitWallTorchAtlas";
    const string NativePanelMaterial = "PitArenaSpikePanel";
    static JObject nativeProps;

    static void ReadNativeProps()
    {
        string path = Path.Combine(source, "work", "native-props.json");
        if (!File.Exists(path))
            throw new InvalidOperationException("Run Tools/Extract-NativeProps.py against the installed game before building.");
        nativeProps = JObject.Parse(File.ReadAllText(path));
    }

    static Vector3 PropVector(JToken value) => new Vector3((float)value[0], (float)value[1], (float)value[2]);
    static Quaternion PropRotation(JToken value) =>
        new Quaternion((float)value[0], (float)value[1], (float)value[2], (float)value[3]);

    static Mesh ImportNativeMesh(string key, string meshName)
    {
        var data = nativeProps[key];
        var mesh = new Mesh { name = meshName };
        mesh.vertices = data["vertices"].Select(PropVector).ToArray();
        mesh.normals = data["normals"].Select(PropVector).ToArray();
        mesh.uv = data["uv"].Select(uv => new Vector2((float)uv[0], (float)uv[1])).ToArray();
        mesh.triangles = data["triangles"].Values<int>().ToArray();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        string path = Root + "/Generated/" + meshName + ".asset";
        SaveAsset(mesh, path);
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    static void AddArenaHazards(List<Transform> roots)
    {
        var mesh = ImportNativeMesh("panel", "ArenaMetalSpikeTrap");
        var material = MakeMaterial(NativePanelMaterial, iron.shader, new Color(.31f, .28f, .245f), .27f);
        var nodes = nativeProps["panel"]["collision"].ToArray();
        void Place(Vector3 wall, Vector3 intoRoom)
        {
            var panel = new GameObject(NativePanelName, typeof(MeshFilter), typeof(MeshRenderer), typeof(Rigidbody));
            panel.transform.SetParent(architecture);
            panel.transform.SetPositionAndRotation(wall + intoRoom * .40f,
                Quaternion.LookRotation(intoRoom) * Quaternion.Euler(-9.6f, 0f, 0f));
            panel.GetComponent<MeshFilter>().sharedMesh = mesh;
            panel.GetComponent<MeshRenderer>().sharedMaterial = material;
            var body = panel.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var handler = panel.AddComponent<CollisionHandler>();
            handler.checkMinVelocity = false;
            roots.Add(panel.transform);

            var transforms = new Transform[nodes.Length];
            var colliders = new Dictionary<long, Collider>();
            var groups = new Dictionary<long, ColliderGroup>();
            for (int i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                int parent = (int)node["parent"];
                var child = new GameObject((string)node["name"]);
                child.transform.SetParent(parent < 0 ? panel.transform : transforms[parent], false);
                child.transform.localPosition = PropVector(node["position"]);
                child.transform.localRotation = PropRotation(node["rotation"]);
                child.transform.localScale = PropVector(node["scale"]);
                transforms[i] = child.transform;

                foreach (var data in node["components"])
                {
                    Collider collider;
                    switch ((string)data["kind"])
                    {
                        case "group":
                            var group = child.AddComponent<ColliderGroup>();
                            group.colliderGroupId = (string)data["catalogId"];
                            groups.Add((long)data["id"], group);
                            continue;
                        case "box":
                            var box = child.AddComponent<BoxCollider>();
                            box.center = PropVector(data["center"]);
                            box.size = PropVector(data["size"]);
                            collider = box;
                            break;
                        case "capsule":
                            var capsule = child.AddComponent<CapsuleCollider>();
                            capsule.center = PropVector(data["center"]);
                            capsule.direction = (int)data["axis"];
                            capsule.radius = (float)data["radius"];
                            capsule.height = (float)data["height"];
                            collider = capsule;
                            break;
                        default:
                            continue;
                    }
                    collider.sharedMaterial = metalPhysics;
                    colliders.Add((long)data["id"], collider);
                }
            }

            for (int i = 0; i < nodes.Length; i++)
            foreach (var data in nodes[i]["components"].Where(c => (string)c["kind"] == "damager"))
            {
                var damager = transforms[i].gameObject.AddComponent<Damager>();
                damager.colliderGroup = groups[(long)data["group"]];
                if (colliders.TryGetValue((long)data["collider"], out var collider)) damager.colliderOnly = collider;
                damager.collisionHandler = handler;
                damager.damagerID = (string)data["catalogId"];
                damager.direction = (Damager.Direction)(int)data["direction"];
                damager.penetrationDepth = (float)data["depth"];
                damager.penetrationLength = (float)data["length"];
                damager.penetrationExitOnMaxDepth = (bool)data["exit"];
            }
        }

        const float floor = -16.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            foreach (float x in new[] { 38.05f, 42.35f })
                Place(new Vector3(x, floor, side * 4f), -Vector3.forward * side);
            Place(new Vector3(44.5f, floor, side * 1.95f), Vector3.left);
        }
    }

    static void ValidateArenaPanels()
    {
        var panels = UnityEngine.Object.FindObjectsOfType<Rigidbody>().Where(body => body.name == NativePanelName).ToArray();
        if (panels.Length != 6) throw new InvalidOperationException("Expected six Arena spike panels.");
        int checkedTips = 0;
        foreach (var panel in panels)
        {
            var damagers = panel.GetComponentsInChildren<Damager>();
            if (damagers.Count(d => d.damagerID == "PropSpike") != 25 ||
                damagers.Count(d => d.damagerID == "PropBlunt") != 1)
                throw new InvalidOperationException("Incomplete collision layout on Arena spike panel.");
            foreach (var tip in damagers.Where(d => d.damagerID == "PropSpike"))
            {
                var capsule = tip.colliderOnly as CapsuleCollider;
                if (capsule == null || tip.colliderGroup.colliderGroupId != "PropSpikes" ||
                    Vector3.Dot(tip.transform.forward, panel.transform.forward) < .85f)
                    throw new InvalidOperationException("Arena spike is missing its outward-facing damage collider.");
                var center = capsule.transform.TransformPoint(capsule.center);
                var ray = new Ray(center + tip.transform.forward * .6f, -tip.transform.forward);
                if (!capsule.Raycast(ray, out _, .65f))
                    throw new InvalidOperationException("Arena spike collider missed the frontal impact check.");
                checkedTips++;
            }
        }
        Debug.Log("THEPIT Arena panel geometry checked: " + panels.Length + " panels, " + checkedTips + " native spike colliders");
    }
}
