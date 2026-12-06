using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class PitPrototypeBuilder
{
    static void PlaceWallTorches()
    {
        var hardware = ImportNativeMesh("torch", "CharacterSelectionWallTorch");
        var hardwareMaterial = MakeMaterial(NativeTorchMaterial, iron.shader, Color.white, .22f);
        // Native handheld particles attach at the wall torch's basket.
        // The editor preview and failed asset loads use the lightweight flame.
        var cup = new Vector3(.007f,.26f,.331f);

        var flameShader = Shader.Find("ThePit/Torch Flame");
        if (flameShader == null) throw new InvalidOperationException("Torch flame shader missing");
        var flameMaterial = MakeMaterial("TorchFlame",flameShader,Color.white,0);
        flameMaterial.enableInstancing = true;
        var flame = CreateTorchFlame();
        string flamePath = Root+"/Generated/TorchFlame.asset";
        SaveAsset(flame,flamePath);
        var wallMounts = new List<(Vector3 point,Vector3 normal)>();

        void Place(string name, Vector3 mount, Vector3 normal, float intensity, float range)
        {
            wallMounts.Add((mount,normal));
            var torch = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            torch.transform.SetParent(architecture);
            torch.transform.SetPositionAndRotation(mount,Quaternion.LookRotation(normal,Vector3.up));
            torch.GetComponent<MeshFilter>().sharedMesh = hardware;
            torch.GetComponent<MeshRenderer>().sharedMaterial = hardwareMaterial;
            GameObjectUtility.SetStaticEditorFlags(torch,StaticEditorFlags.BatchingStatic);
            var flameObject = new GameObject("Wall torch flame mount",typeof(MeshFilter),typeof(MeshRenderer));
            flameObject.transform.SetParent(torch.transform,false);
            flameObject.transform.localPosition = cup+Vector3.up*.065f;
            flameObject.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(flamePath);
            var renderer = flameObject.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = flameMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var light = new GameObject("Torch flame light").AddComponent<Light>();
            light.transform.SetParent(torch.transform,false);
            light.transform.localPosition = cup+new Vector3(0,.2f,.06f);
            light.type = LightType.Point;
            light.color = new Color(1f,.67f,.39f);
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Mixed;
        }

        foreach (float side in new[] { -1f,1f })
        {
            foreach (float zSide in new[] { -1f,1f })
            {
                foreach (float floor in new[] { -3.5f,-7f,-10.5f })
                    Place("Viewing room wall torch",new Vector3(side*18,floor+1.75f,zSide*3.95f),
                        Vector3.back*zSide,1.8f,5.5f);
                Place("Lower pit entry torch",new Vector3(side*14,LowerY+1.65f,zSide*1.83f),
                    Vector3.left*side,3.3f,8.5f);
                Place("Upper mountain entry torch",new Vector3(side*21.45f,1.68f,zSide*1.72f),
                    Vector3.left*side,2.3f,6f);
            }
        }

        foreach (var nodes in stairRoutes)
        {
            float side = Mathf.Sign(nodes[0].x);
            for (int i = 0; i < nodes.Length; i++)
            {
                Vector3 mount = nodes[i]+Vector3.up*1.72f;
                Vector3 normal;
                if (Mathf.Abs(mount.z) > 1)
                {
                    normal = Vector3.back*Mathf.Sign(mount.z);
                    mount.z = Mathf.Sign(mount.z)*3.95f;
                }
                else if (i%6 == 3)
                {
                    mount.x = side*31.45f;
                    normal = Vector3.left*side;
                }
                else
                {
                    // The center of a gallery landing is a doorway.
                    mount.x = side*24.55f;
                    mount.z = 1.27f;
                    normal = Vector3.right*side;
                }
                Place("Stair landing wall torch",mount,normal,1.65f,4.3f);
            }
        }

        foreach (float zSide in new[] { -1f,1f })
        {
            Place("Dungeon approach torch",new Vector3(34f,-14.8f,zSide*1.55f),
                Vector3.back*zSide,1.7f,4f);
            Place("Dungeon chamber torch",new Vector3(40.2f,-13.95f,zSide*4f),
                Vector3.back*zSide,2.6f,6.5f);
        }
        Place("Dungeon chamber torch",new Vector3(44.5f,-13.95f,0),
            Vector3.left,2.6f,6.5f);

        Physics.SyncTransforms();
        foreach (var mount in wallMounts)
            if (!Physics.Raycast(mount.point+mount.normal*.075f,-mount.normal,.14f,1,QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Wall torch has no wall behind its mounting plate: "+mount.point);
        Debug.Log("THEPIT supported wall torches: "+wallMounts.Count);
    }

    static Mesh CreateTorchFlame()
    {
        const int sides = 10;
        float[] heights = { 0,.045f,.12f,.23f,.33f,.42f };
        float[] radii = { .037f,.091f,.081f,.049f,.024f,.002f };
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        for (int row = 0; row < heights.Length; row++)
        for (int side = 0; side < sides; side++)
        {
            float angle = side*2*Mathf.PI/sides + row*.18f;
            float radius = radii[row]*(1+.16f*Mathf.Sin(angle*3+row));
            vertices.Add(new Vector3(radius*Mathf.Cos(angle),heights[row],radius*Mathf.Sin(angle)));
            uv.Add(new Vector2(side/(float)sides,heights[row]/.42f));
            if (row==0) continue;
            int a = (row-1)*sides+side, b = (row-1)*sides+(side+1)%sides;
            triangles.AddRange(new[] { a,a+sides,b,b,a+sides,b+sides });
        }
        var mesh = new Mesh { name = "Animated torch flame mesh" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(triangles,0);
        mesh.bounds = new Bounds(Vector3.up*.21f,new Vector3(.45f,.7f,.45f));
        return mesh;
    }
}
