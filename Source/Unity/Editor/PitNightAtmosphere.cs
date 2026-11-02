using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class PitNightAtmosphere
{
    public static readonly Vector3 MoonDirection = Vector3.up;
    public static string PlanetAddress, CloudAddress;
    static Texture2D planet, clouds;
    static readonly Dictionary<string,AssetBundle> previewBundles = new Dictionary<string,AssetBundle>();

    public static void ResolveNativeAssets(string source)
    {
        var settings=JObject.Parse(File.ReadAllText(Path.Combine(source,"Tools","local.settings.json")));
        string folder=Path.Combine((string)settings["gamePath"],"BladeAndSorcery_Data","StreamingAssets","Default");
        var catalog=JsonUtility.FromJson<ContentCatalogData>(File.ReadAllText(Path.Combine(folder,"catalog_bas.json")));
        var locator=catalog.CreateLocator();
        PlanetAddress=Resolve(locator,folder,"/Textures/Planets/jovian_render_1_fm.png",out planet);
        CloudAddress=Resolve(locator,folder,"/Textures/Generic/clouds_mask_03.tga",out clouds);
        File.WriteAllText(Path.Combine(source,"work","native-sky-assets.json"),new JObject {
            ["planetAddress"]=PlanetAddress,["cloudAddress"]=CloudAddress,
            ["planetPreviewLoaded"]=planet!=null,["cloudPreviewLoaded"]=clouds!=null,
            ["planetFormat"]=planet!=null?planet.format.ToString():"missing"
        }.ToString());
    }

    static string Resolve(ResourceLocationMap locator,string folder,string suffix,out Texture2D texture)
    {
        var entry=locator.Locations.First(k=>k.Key is string && k.Value.Count==1
            && k.Value.Any(l=>l.InternalId.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)));
        var location=entry.Value.First(l=>l.InternalId.EndsWith(suffix,StringComparison.OrdinalIgnoreCase));
        texture=null;
        try
        {
            var dependency=location.Dependencies.First(d=>d.InternalId.Contains(".bundle"));
            string filename=Path.GetFileName(dependency.InternalId.Replace('\\','/'));
            if(!previewBundles.TryGetValue(filename,out var bundle))
            {
                bundle=AssetBundle.LoadFromFile(Path.Combine(folder,filename));
                if(bundle!=null) previewBundles.Add(filename,bundle);
            }
            if(bundle!=null) texture=bundle.LoadAsset<Texture2D>(location.InternalId);
            Debug.Log("THEPIT native sky asset: "+entry.Key+"; editor preview="+(texture!=null));
        }
        catch(Exception e) { Debug.LogWarning("Native sky preview unavailable: "+e.Message); }
        // Require a key with exactly one location; broad labels are ambiguous.
        return (string)entry.Key;
    }

    public static Material PreviewSky(Material source)
    {
        var sky=new Material(source);
        if(planet!=null) {sky.SetTexture("_PlanetTex",planet);sky.SetFloat("_NativePlanet",1);}
        if(clouds!=null) {sky.SetTexture("_CloudTex",clouds);sky.SetFloat("_NativeClouds",1);}
        return sky;
    }

    public static void ReleasePreviewAssets()
    {
        foreach(var bundle in previewBundles.Values) if(bundle!=null) bundle.Unload(true);
        previewBundles.Clear(); planet=null;clouds=null;
    }

    public static void CreateMountains(string root,Transform parent)
    {
        var shader=Shader.Find("ThePit/Mountain Silhouette");
        if(shader==null) throw new Exception("Mountain silhouette shader missing");
        for(int layer=0;layer<3;layer++)
        {
            const int segments=192;
            float radius=70+layer*40;
            var vertices=new List<Vector3>(); var triangles=new List<int>(); var colors=new List<Color>();
            for(int ring=0;ring<4;ring++) for(int i=0;i<=segments;i++)
            {
                float a=i*Mathf.PI*2/segments;
                float n=Mathf.PerlinNoise(Mathf.Cos(a)*5+layer*17+40,Mathf.Sin(a)*5+layer*11+40);
                float jagged=Mathf.PerlinNoise(Mathf.Cos(a)*17+70+layer*8,Mathf.Sin(a)*17+70);
                float peak=(22+layer*9)+Mathf.Pow(n,1.8f)*(35+layer*20)+jagged*12;
                float r=radius+ring*23;
                float y=ring==0?-23:(ring==1?peak*.55f:(ring==2?peak:-30));
                vertices.Add(new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r));
                float facet=.65f+.35f*Mathf.PerlinNoise(i*.32f,ring+layer*20);
                colors.Add(new Color(facet,facet,facet,1));
            }
            for(int ring=0;ring<3;ring++) for(int i=0;i<segments;i++)
            {
                int a=ring*(segments+1)+i,b=a+segments+1;
                triangles.AddRange(new[]{a,a+1,b,a+1,b+1,b});
            }
            var mesh=new Mesh{name="DistantRidge"+layer};
            mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetColors(colors);mesh.RecalculateNormals();
            string path=root+"/Generated/DistantRidge"+layer+".asset";
            Save(mesh,path);
            var material=new Material(shader){name="DistantRidge"+layer};
            var tint=layer==0?new Color(.025f,.04f,.075f):layer==1?new Color(.04f,.06f,.11f):new Color(.06f,.085f,.15f);
            material.SetColor("_BaseColor",tint);
            string matPath=root+"/Generated/DistantRidge"+layer+".mat"; Save(material,matPath);
            var go=new GameObject("Distant mountain ridge "+layer,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent); go.layer=LayerMask.NameToLayer("SkyDome");
            go.GetComponent<MeshFilter>().sharedMesh=UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(matPath);
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;
        }
    }

    static void Save(Object asset,string path)
    {
        var existing=UnityEditor.AssetDatabase.LoadMainAssetAtPath(path);
        if(existing==null) UnityEditor.AssetDatabase.CreateAsset(asset,path);
        else {UnityEditor.EditorUtility.CopySerialized(asset,existing);UnityEditor.EditorUtility.SetDirty(existing);}
    }
}
