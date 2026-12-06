using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class PitPrototypeBuilder
{
    static void ValidateMasonrySeams()
    {
        int faces=0,thresholds=0,edges=0,cheeks=0;
        foreach(float cx in new[]{-18f,18f})foreach(float dx in new[]{-3.7f,0,3.7f})foreach(float z in new[]{-4.5f,4.5f})
            foreach(float y in new[]{-3.65f,-7.15f,-10.65f})
            {
                var p=new Vector3(cx+dx,y,z);float sign=Mathf.Sign(z);
                var hits=Physics.RaycastAll(p+Vector3.forward*sign*.1f,Vector3.back*sign,.2f,1,QueryTriggerInteraction.Ignore)
                    .Where(h=>Mathf.Abs(h.point.z-z)<.005f).ToArray();
                if(hits.Length!=1)throw new Exception("Coincident buttress floor-band faces at "+p+": "+hits.Length);
                faces++;
            }
        foreach(float side in new[]{-1f,1f})foreach(float y in new[]{0f,-3.5f,-7,-10.5f})
            foreach(float x in new[]{24.51f,24.55f,24.59f})
            {CheckOneFloor(new Vector3(side*x,y,0));thresholds++;}
        Func<Vector3,string> key=p=>Mathf.RoundToInt(p.x*10000)+","+Mathf.RoundToInt(p.y*10000)+","+Mathf.RoundToInt(p.z*10000);
        foreach(var filter in Object.FindObjectsOfType<MeshFilter>().Where(m=>m.name.StartsWith("Flared cylindrical column base ")))
        {
            var mesh=filter.sharedMesh;var v=mesh.vertices;var t=mesh.triangles;var counts=new Dictionary<string,int>();
            for(int i=0;i<t.Length;i+=3)for(int j=0;j<3;j++)
            {
                string a=key(v[t[i+j]]),b=key(v[t[i+(j+1)%3]]);
                string edge=string.CompareOrdinal(a,b)<0?a+"/"+b:b+"/"+a;
                counts[edge]=counts.TryGetValue(edge,out int n)?n+1:1;
            }
            var invalid=counts.Where(e=>e.Value!=2).Take(3).ToArray();
            if(invalid.Length>0)throw new Exception("Open/non-manifold column masonry: "+filter.name+" "+string.Join(";",invalid.Select(e=>e.Key+"="+e.Value)));
            edges+=counts.Count;
            var collider=filter.GetComponent<MeshCollider>();
            foreach(float dx in new[]{-.7f,0,.7f})
                if(!collider.Raycast(new Ray(new Vector3(filter.transform.position.x+v.Average(q=>q.x)+dx,-13,0),Vector3.up),out var hit,3))
                    throw new Exception("Missing arch roof reveal: "+filter.name);
        }
        var retainingWalls=Object.FindObjectsOfType<MeshCollider>().Where(c=>c.name=="Dungeon descent retaining cheek").ToArray();
        foreach(float x in new[]{26f,27,28,29,29.75f,30.5f,31.5f})foreach(float side in new[]{-1f,1f})
        {
            var p=new Vector3(x,DungeonFloorHeight(x)+.03f,0);
            if(!retainingWalls.Any(c=>c.Raycast(new Ray(p,Vector3.forward*side),out var hit,1.6f)))
                throw new Exception("Gap at descent retaining wall foot: "+p);
            cheeks++;
        }
        int rampWallFaces=0;
        foreach(float x in new[]{26.2f,27f,28.5f,29.4f})foreach(float side in new[]{-1f,1f})
        {
            var p=new Vector3(x,-14.12f,0);
            var facesAtEdge=Physics.RaycastAll(p,Vector3.forward*side,1.53f,1,QueryTriggerInteraction.Ignore)
                .Where(h=>Mathf.Abs(h.point.z-side*1.5f)<.005f).ToArray();
            if(facesAtEdge.Length!=1 || facesAtEdge[0].collider.name!="Dungeon descent retaining cheek")
                throw new Exception("Ramp retaining face overlaps or is missing at "+p+" side "+side+": "+string.Join(", ",facesAtEdge.Select(h=>h.collider.name+" at "+h.point.ToString("F4"))));
            rampWallFaces++;
        }
        int chamberPortalFaces=0;
        foreach(float side in new[]{-1f,1f})
        foreach(float x in new[]{35.9f,36.025f,36.15f})
        foreach(float y in new[]{-16.3f,-15.2f,-14.1f})
        {
            var point=new Vector3(x,y,0);
            var facesAtJamb=Physics.RaycastAll(point,Vector3.forward*side,1.53f,1,QueryTriggerInteraction.Ignore)
                .Where(h=>Mathf.Abs(h.point.z-side*1.5f)<.005f).ToArray();
            if(facesAtJamb.Length!=1)
                throw new Exception("Expected one chamber doorway jamb at "+point+" side "+side+": "+
                    string.Join(", ",facesAtJamb.Select(h=>h.collider.name)));
            chamberPortalFaces++;
        }
        File.WriteAllText(Path.Combine(source,"work","masonry-seam-validation.json"),new JObject{
            ["buttressBandFaces"]=faces,["thresholdFloorSamples"]=thresholds,["closedColumnMeshEdges"]=edges,["rampCheekFootSamples"]=cheeks,["stairWallFaces"]=rampWallFaces,["chamberPortalFaces"]=chamberPortalFaces
        }.ToString());
    }
}
