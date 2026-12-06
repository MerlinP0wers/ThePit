using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class PitPrototypeBuilder
{
    static Material bridgeStoneSample, landingStoneSample, cliffStoneSample;
    static Material interiorWall, interiorFlagstone, interiorCutstone;
    static readonly string[] StoneSampleNames = {
        "PitCutstone", "PitChippedStone", "PitCliffRock", "PitOutpostWall", "PitFlagstone", "PitInteriorCutstone", NativeTorchMaterial
    };
    static readonly HashSet<string> ExposedMasonry = new HashSet<string> {
        "Slab front fascia", "Slab back fascia", "Platform parapet",
        "Guardian pedestal", "Obelisk base", "Bridge entrance half wall",
        "Half-height pit enclosure", "Enclosure coping", "Pit end enclosure",
        "Cleared spike corridor", "Pit floor beside buttress", "Column capital", "Column collar"
    };

    static Material GetInteriorFinish(string name, Vector3 normal, Vector3 point)
    {
        if (name == "Dungeon descent retaining cheek" ||
            (name == "Lower buttress arch" && Mathf.Abs(point.z) <= 1.251f &&
             point.y < -11.3f && Mathf.Abs(normal.x) < .5f))
            return landingStoneSample;
        switch (name)
        {
            case "Dungeon stair exit":
                return normal.x < -.5f ? interiorWall : interiorCutstone;
            case "Mountain stair outer wall":
            case "Mountain stair far wall":
            case "Buttress stone side":
            case "Upper window jamb":
            case "Mountain access wall":
            case "Mountain access ceiling":
            case "Buried stairwell roof":
            case "Approach heavy wall":
            case "Approach ceiling":
            case "Underground arena side":
            case "Arena far wall":
            case "Pointed stone vault":
            case "Stair plinth over arch":
                return interiorWall;
            case "Mountain entrance":
            case "Stair gallery portal":
            case "Upper window sill":
            case "Upper window lintel":
            case "Arched viewing window":
            case "Embrasure solid sill":
            case "Mountain passage portal":
            case "Gothic approach arch":
            case "Arena entrance":
            case "Vault stone rib":
            case "Load-bearing stair underpass":
            case "Landing well parapet":
            case "Landing parapet corner":
            case "Gallery threshold guard return":
            case "Gallery guard wall tie":
            case "Landing masonry corbel":
            case "Stair facade floor band":
                return interiorCutstone;
            case "Viewing room floor":
            case "Buttress lower floor":
            case "Mountain access floor":
            case "Mountain lower landing":
            case "Mountain lower floor wing":
            case "Dungeon stone stair treads":
            case "Dungeon arch threshold":
            case "Descending mountain passage":
            case "Underground arena floor":
                return normal.y > .5f ? interiorFlagstone : interiorWall;
            case "Continuous buttress roof":
                return normal.y < -.5f ? interiorWall : null;
            case "Lower buttress arch":
                return interiorCutstone;
        }
        if (name.StartsWith("Sloping stair parapet ")) return interiorCutstone;
        if (name.StartsWith("Wall-embedded stone landing ") || name.StartsWith("Solid wall-bearing stair "))
            return normal.y > .5f ? interiorFlagstone : interiorCutstone;
        return null;
    }

    static void ApplyMasonryFinishes()
    {
        int exteriorMeshId = 0;
        foreach (var renderer in architecture.GetComponentsInChildren<MeshRenderer>())
        {
            string name = renderer.name;
            bool exposed = ExposedMasonry.Contains(name) || name.StartsWith("Spike lawn floor ") ||
                name.StartsWith("Flared cylindrical column base ");
            Func<Vector3,bool> exteriorFace = null;
            float outward = Mathf.Sign(renderer.bounds.center.x);
            switch (name)
            {
                case "Continuous buttress roof":
                    exteriorFace = normal => normal.y > -.5f;
                    break;
                case "Buttress stone side":
                    float side = Mathf.Sign(renderer.bounds.center.z);
                    exteriorFace = normal => normal.z * side > .5f;
                    break;
                case "Viewing room floor":
                case "Buttress lower floor":
                    exteriorFace = normal => Mathf.Abs(normal.y) < .5f;
                    break;
                case "Mountain entrance":
                    exteriorFace = normal => normal.x * outward < -.5f;
                    break;
                case "Lower buttress arch":
                case "Arched viewing window":
                case "Embrasure solid sill":
                case "Upper window jamb":
                case "Upper window sill":
                case "Upper window lintel":
                    exteriorFace = normal => normal.x * outward < -.5f;
                    break;
            }
            bool hasInteriorFinish = GetInteriorFinish(name, Vector3.up, renderer.bounds.center) != null;
            if (exteriorFace == null && !exposed && !hasInteriorFinish) continue;
            if (name.StartsWith("Flared cylindrical column base ") || name == "Column capital" || name == "Column collar")
            {
                renderer.sharedMaterial = bridgeStoneSample;
                continue;
            }
            var filter = renderer.GetComponent<MeshFilter>();
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            var original = renderer.sharedMaterial;
            var trianglesByMaterial = new Dictionary<Material,List<int>>();
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i+1], c = triangles[i+2];
                Vector3 first = filter.transform.TransformPoint(vertices[a]);
                Vector3 normal = Vector3.Cross(filter.transform.TransformPoint(vertices[b]) - first,
                    filter.transform.TransformPoint(vertices[c]) - first).normalized;
                // The outermost jamb end faces meet the buttress side walls.
                // Keep the narrow reveals inside the openings on their original material.
                bool exteriorJambEnd = exteriorFace != null && Mathf.Abs(first.z) > 4.49f &&
                    Mathf.Abs(normal.z) > .99f && (name == "Mountain entrance" || name == "Lower buttress arch" ||
                    name == "Arched viewing window" || name == "Embrasure solid sill" || name == "Upper window jamb");
                Material finish = GetInteriorFinish(name, normal, first);
                bool exterior = exposed || (exteriorFace != null && exteriorFace(normal)) || exteriorJambEnd;
                Material material = finish == landingStoneSample ? finish : exterior ? bridgeStoneSample : finish ?? original;
                if (!trianglesByMaterial.TryGetValue(material, out var destination))
                    trianglesByMaterial.Add(material, destination = new List<int>());
                destination.Add(a); destination.Add(b); destination.Add(c);
                if (material == original) continue;
                foreach (int index in new[] { a, b, c })
                {
                    Vector3 point = filter.transform.TransformPoint(vertices[index]);
                    if (Mathf.Abs(normal.y) > .5f) uvs[index] = new Vector2(point.x, point.z) / 2;
                    else if (Mathf.Abs(normal.x) > .5f) uvs[index] = new Vector2(point.z, point.y) / 2;
                    else uvs[index] = new Vector2(point.x, point.y) / 2;
                }
            }
            mesh.uv = uvs;
            var materials = trianglesByMaterial.Keys.ToArray();
            mesh.subMeshCount = materials.Length;
            for (int slot = 0; slot < materials.Length; slot++)
                mesh.SetTriangles(trianglesByMaterial[materials[slot]], slot);
            string path = Root + "/Generated/ExteriorMasonry" + exteriorMeshId++ + ".asset";
            SaveAsset(mesh, path);
            filter.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            renderer.sharedMaterials = materials;
        }
        Debug.Log("THEPIT masonry finishes applied to meshes: " + exteriorMeshId);
    }

    static void ValidateGalleryGuardSeams()
    {
        Physics.SyncTransforms();
        var guards = architecture.GetComponentsInChildren<BoxCollider>();
        var returns = guards.Where(c => c.name == "Gallery threshold guard return").ToArray();
        var ties = guards.Where(c => c.name == "Gallery guard wall tie").ToArray();
        if (returns.Length != 16 || ties.Length != returns.Length)
            throw new InvalidOperationException("Missing gallery guard pieces");
        foreach (var guard in returns)
        {
            var tie = ties.OrderBy(c => Vector3.SqrMagnitude(c.bounds.center - guard.bounds.center)).First();
            bool positiveZ = guard.bounds.center.z > 0;
            float guardEdge = positiveZ ? guard.bounds.max.z : guard.bounds.min.z;
            float tieEdge = positiveZ ? tie.bounds.min.z : tie.bounds.max.z;
            if (Mathf.Abs(guardEdge - tieEdge) > .001f)
                throw new InvalidOperationException("Gap or overlap at gallery guard " + guard.bounds.center);
        }
        Debug.Log("THEPIT gallery guard seams checked: " + returns.Length);
        var corners = guards.Where(c => c.name == "Landing parapet corner").ToArray();
        foreach (var corner in corners)
        {
            var ray = new Ray(new Vector3(corner.bounds.center.x, corner.bounds.max.y+.1f, corner.bounds.center.z), Vector3.down);
            var overlapping = Physics.RaycastAll(ray, .35f, 1, QueryTriggerInteraction.Ignore)
                .Any(hit => hit.collider.name.StartsWith("Sloping stair parapet "));
            if (overlapping) throw new InvalidOperationException("Sloping guard overlaps its corner pier: " + ray.origin);
        }
        Debug.Log("THEPIT stair parapet corners checked: " + corners.Length);
    }

    static void CreateMaterialSamples(Shader shader)
    {
        var fallback = stone.GetTexture("_BaseMap");
        bridgeStoneSample = MakeMaterial(StoneSampleNames[0], shader, new Color(.76f,.73f,.66f), .10f);
        landingStoneSample = MakeMaterial(StoneSampleNames[1], shader, new Color(.70f,.67f,.61f), .08f);
        cliffStoneSample = MakeMaterial(StoneSampleNames[2], shader, new Color(.45f,.47f,.49f), .06f);
        interiorWall = MakeMaterial(StoneSampleNames[3], shader, new Color(.82f,.78f,.71f), .09f);
        interiorFlagstone = MakeMaterial(StoneSampleNames[4], shader, new Color(.86f,.82f,.75f), .10f);
        interiorCutstone = MakeMaterial(StoneSampleNames[5], shader, new Color(.94f,.90f,.81f), .12f);
        var samples = new[] { bridgeStoneSample, landingStoneSample, cliffStoneSample, interiorWall, interiorFlagstone, interiorCutstone };
        var scales = new[] { new Vector2(1.25f,1.8f), Vector2.one, Vector2.one, Vector2.one, Vector2.one, Vector2.one };
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i].name = StoneSampleNames[i];
            samples[i].SetTexture("_BaseMap", fallback);
            samples[i].SetTextureScale("_BaseMap", scales[i]);
        }
    }

    static void RenderMaterialSamples()
    {
        var originals = new Dictionary<Renderer,Material[]>();
        var previews = new Dictionary<string,Material>();
        try
        {
            foreach (var renderer in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    var material = materials[slot];
                    int index = material == null ? -1 : Array.IndexOf(StoneSampleNames, material.name);
                    if (index < 0 || PitNightAtmosphere.StonePreviews[index] == null) continue;
                    if (!previews.TryGetValue(material.name, out var preview))
                    {
                        preview = new Material(material);
                        preview.SetTexture("_BaseMap", PitNightAtmosphere.StonePreviews[index]);
                        previews.Add(material.name, preview);
                    }
                    if (!originals.ContainsKey(renderer)) originals.Add(renderer, renderer.sharedMaterials);
                    materials[slot] = preview;
                }
                if (originals.ContainsKey(renderer)) renderer.sharedMaterials = materials;
            }
            Debug.Log("THEPIT material preview bindings: " + string.Join(", ", previews.Keys.OrderBy(name => name)));
            RenderPreview(new Vector3(-12.7f,1.65f,-.4f),new Vector3(-7f,-.5f,0),"cutstone-bridge.png");
            RenderPreview(new Vector3(-24.1f,-2.15f,0),new Vector3(-25.55f,-3.65f,0),"interior-stair-landing.png");
            RenderPreview(new Vector3(-20.4f,-1.85f,-1.9f),new Vector3(-15.5f,-2.15f,0),"interior-viewing-room.png");
            RenderPreview(new Vector3(26.35f,-1.95f,0),new Vector3(31.4f,-2.6f,0),"dungeon-buttress-back-wall.png");
            RenderPreview(new Vector3(27f,-13.2f,0),new Vector3(30.5f,-15.4f,0),"dungeon-stairs-downhill.png");
            RenderPreview(new Vector3(31.7f,-14.95f,0),new Vector3(26.4f,-14.1f,0),"dungeon-stairs-uphill.png");
            RenderPreview(new Vector3(36.9f,-14.8f,0),new Vector3(43,-15.2f,0),"dungeon-spike-panels.png");
            RenderPreview(new Vector3(0,-10f,-1.6f),new Vector3(-14,-12.3f,0),"torchlit-pit.png");
            RenderPreview(new Vector3(-17.8f,1.65f,-.4f),new Vector3(-21.5f,1.8f,0),"wall-torch-entrance.png");
            RenderPreview(new Vector3(38.5f,-14.8f,-.6f),new Vector3(43,-14.5f,0),"torchlit-dungeon.png");
            RenderPreview(new Vector3(-12f,3.4f,-1),new Vector3(-24f,3.8f,-6),"cliff-rock.png");
            RenderPreview(new Vector3(-7f,3.4f,-12),new Vector3(-16f,-3f,0),"exterior-masonry.png");
        }
        finally
        {
            foreach (var entry in originals) entry.Key.sharedMaterials = entry.Value;
            foreach (var preview in previews.Values) UnityEngine.Object.DestroyImmediate(preview);
        }
    }
}
