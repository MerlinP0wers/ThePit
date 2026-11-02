using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

public static partial class PitPrototypeBuilder
{
    static void BuildValleyMist()
    {
        var shader=Shader.Find("ThePit/Chasm Mist");if(shader==null)throw new Exception("Chasm mist shader missing");
        var material=MakeMaterial("ChasmMist",shader,new Color(.07f,.10f,.16f),0);
        // Layered local mist stays outside the pit. Depth testing naturally hides
        // it behind foreground masonry without modifying global LitMoss fog.
        for(int layer=0;layer<10;layer++)
        {
            float y=-16-layer*2;var v=new List<Vector3>();var t=new List<int>();
            foreach(float side in new[]{-1f,1f})
            {
                int n=v.Count;
                v.AddRange(new[]{new Vector3(-180,y,side*18),new Vector3(180,y,side*18),new Vector3(180,y,side*180),new Vector3(-180,y,side*180)});
                t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            var go=MeshObject("Local valley mist "+layer,v,t,material,false);
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;
            var colors=new Color[mesh.vertexCount];for(int i=0;i<colors.Length;i++)colors[i]=new Color(1,1,1,.09f+layer*.027f);
            mesh.colors=colors;EditorUtility.SetDirty(mesh);
            var renderer=go.GetComponent<MeshRenderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;
            go.AddComponent<NavMeshModifier>().ignoreFromBuild=true;
        }
    }
}
