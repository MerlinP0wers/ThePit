using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

// Visual load paths: wall-embedded stone flights, deep soffits, corbelled
// landings and a bearing arch. This is a Gothic-inspired open-well adaptation.
public static partial class PitPrototypeBuilder
{
    static void StoneQuad(List<Vector3> v,List<int> t,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
    {
        int n=v.Count;v.AddRange(new[]{a,b,c,d});
        if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>=0)t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
        else t.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
    }

    static GameObject SolidStone(string name,Vector3[] p,bool collision=true,Material material=null,bool includeTop=true)
    {
        var v=new List<Vector3>();var t=new List<int>();Vector3 centre=Vector3.zero;
        foreach(var a in p)centre+=a/p.Length;
        foreach(var q in new[]{new[]{0,1,2,3},new[]{4,5,6,7},new[]{0,4,5,1},new[]{1,5,6,2},new[]{2,6,7,3},new[]{3,7,4,0}})
        {
            if(!includeTop && q[0]==4)continue;
            Vector3 face=(p[q[0]]+p[q[1]]+p[q[2]]+p[q[3]])*.25f;
            StoneQuad(v,t,p[q[0]],p[q[1]],p[q[2]],p[q[3]],face-centre);
        }
        return MeshObject(name,v,t,material??stone,collision);
    }

    static void BuildViewingFloor(float cx,float y)
    {
        var v=new List<Vector3>();var t=new List<int>();
        StoneQuad(v,t,new Vector3(cx-4,y,-4.5f),new Vector3(cx+4,y,-4.5f),new Vector3(cx+4,y,4.5f),new Vector3(cx-4,y,4.5f),Vector3.up);
        StoneQuad(v,t,new Vector3(cx-4,y-.3f,-4.5f),new Vector3(cx+4,y-.3f,-4.5f),new Vector3(cx+4,y-.3f,4.5f),new Vector3(cx-4,y-.3f,4.5f),Vector3.down);
        foreach(float side in new[]{-1f,1f})
        {
            float x=cx+side*4;
            StoneQuad(v,t,new Vector3(x,y,-4.5f),new Vector3(x,y,4.5f),new Vector3(x,y-.3f,4.5f),new Vector3(x,y-.3f,-4.5f),Vector3.right*side);
            // The continuous side wall supplies the middle of this face. Only
            // the corner portions need a slab face to close the portal bands.
            foreach(float end in new[]{-1f,1f})
            {
                float a=cx+end*3.45f,b=cx+end*4,z=side*4.5f;
                StoneQuad(v,t,new Vector3(a,y,z),new Vector3(b,y,z),new Vector3(b,y-.3f,z),new Vector3(a,y-.3f,z),Vector3.forward*side);
            }
        }
        MeshObject("Viewing room floor",v,t,stone,true);
    }

    static void BuildStoneFlight(Vector3 from,Vector3 to,string id)
    {
        Vector3 dir=to-from;dir.y=0;dir.Normalize();
        float cx=Mathf.Sign(from.x)*28;
        Vector3 outward=Mathf.Abs(dir.x)>.5f?Vector3.forward*Mathf.Sign(from.z):Vector3.right*Mathf.Sign(from.x-cx);
        Vector3 a=from+dir*.75f,b=to-dir*.75f;
        float run=Vector3.Distance(new Vector3(a.x,0,a.z),new Vector3(b.x,0,b.z));
        int count=Mathf.CeilToInt((from.y-to.y)/.09f);float tread=run/count;
        if(tread<.2f)throw new Exception("Insufficient stone tread depth: "+id);
        Vector3 inner=-outward*.75f,outer=outward*.85f;
        var v=new List<Vector3>();var t=new List<int>();
        Func<Vector3,float,Vector3> at=(p,y)=>new Vector3(p.x,y,p.z);
        for(int i=0;i<count;i++)
        {
            Vector3 low=a+dir*(i*tread),high=a+dir*((i+1)*tread);
            float previous=Mathf.Lerp(from.y,to.y,i/(float)count),top=Mathf.Lerp(from.y,to.y,(i+1f)/count);
            float bottom0=previous-.45f,bottom1=top-.45f;
            // Let the chamber floor supply the portions of the final tread
            // at the same elevation. The right tread still overhangs the ramp.
            if(i<count-1 || to.y!=LowerY)
                StoneQuad(v,t,at(low+inner,top),at(high+inner,top),at(high+outer,top),at(low+outer,top),Vector3.up);
            else if(cx>0)
            {
                var floorEdge=Vector3.right*(25.75f-a.x);
                StoneQuad(v,t,at(low+inner,top),at(high+inner,top),at(high+floorEdge,top),at(low+floorEdge,top),Vector3.up);
            }
            StoneQuad(v,t,at(low+inner,top),at(low+outer,top),at(low+outer,previous),at(low+inner,previous),dir);
            StoneQuad(v,t,at(low+inner,bottom0),at(high+inner,bottom1),at(high+inner,top),at(low+inner,top),-outward);
            StoneQuad(v,t,at(low+outer,bottom0),at(low+outer,top),at(high+outer,top),at(high+outer,bottom1),outward);
            StoneQuad(v,t,at(low+inner,bottom0),at(low+outer,bottom0),at(high+outer,bottom1),at(high+inner,bottom1),Vector3.down);
        }
        float firstTop=Mathf.Lerp(from.y,to.y,1f/count);
        StoneQuad(v,t,at(a+inner,from.y-.45f),at(a+inner,firstTop),at(a+outer,firstTop),at(a+outer,from.y-.45f),-dir);
        StoneQuad(v,t,at(b+inner,to.y-.45f),at(b+outer,to.y-.45f),at(b+outer,to.y),at(b+inner,to.y),dir);
        MeshObject("Solid wall-bearing stair "+id,v,t,stone,false);
        Vector3 across=Vector3.Cross(Vector3.up,dir)*.75f;
        AddWalkQuad(a-across,a+across,b-across,b+across);
        // The bottom also blocks hands/heads rising beneath the stone. Its
        // winding is downward; no internal vertical lip crosses the walk surface.
        var underside=new List<Vector3>();var undersideIndices=new List<int>();
        StoneQuad(underside,undersideIndices,a+inner-Vector3.up*.45f,b+inner-Vector3.up*.45f,b+outer-Vector3.up*.45f,a+outer-Vector3.up*.45f,Vector3.down);
        stairCollisionVertices.AddRange(undersideIndices.Select(index=>underside[index]));

        // The corner pier owns the inner quarter-metre square. Keep the two
        // sloping guards out of it without shortening the treads or walking mesh.
        Vector3 in0=a-outward*.75f,in1=b-outward*.75f;
        if (Mathf.Abs(from.z) > 1f) in0 += dir*.25f;
        if (Mathf.Abs(to.z) > 1f) in1 -= dir*.25f;
        Vector3 w=-outward*.25f;
        SolidStone("Sloping stair parapet "+id,new[]{in0-Vector3.up*.22f,in1-Vector3.up*.22f,in1+w-Vector3.up*.22f,in0+w-Vector3.up*.22f,
            in0+Vector3.up,in1+Vector3.up,in1+w+Vector3.up,in0+w+Vector3.up});
    }

    static void AddOpenWellLanding(float cx,Vector3 p,int i)
    {
        Vector3 outward=new Vector3(Mathf.Sign(p.x-cx),0,0);
        bool corner=Mathf.Abs(p.z)>1;
        Vector3 shift=outward*.05f+(corner?Vector3.forward*Mathf.Sign(p.z)*.05f:Vector3.zero);
        var landing=Cube("Wall-embedded stone landing "+cx+"/"+i,p+shift-Vector3.up*.225f,new Vector3(1.6f,.45f,corner?1.6f:1.5f),
            cx<0 && i==6 ? landingStoneSample : stone);
        Object.DestroyImmediate(landing.GetComponent<Collider>());
        float zHalf=corner?.8f:.75f;
        AddWalkQuad(p+shift+new Vector3(-.8f,0,-zHalf),p+shift+new Vector3(-.8f,0,zHalf),p+shift+new Vector3(.8f,0,-zHalf),p+shift+new Vector3(.8f,0,zHalf));
        stairCollisionVertices.AddRange(new[]{p+new Vector3(-.75f,-.45f,-.75f),p+new Vector3(.75f,-.45f,-.75f),p+new Vector3(-.75f,-.45f,.75f),
            p+new Vector3(-.75f,-.45f,.75f),p+new Vector3(.75f,-.45f,-.75f),p+new Vector3(.75f,-.45f,.75f)});
        if(!corner)Cube("Landing well parapet",p-outward*.875f+Vector3.up*.39f,new Vector3(.25f,1.22f,1.5f),stone);
        else Cube("Landing parapet corner",p-outward*.875f-Vector3.forward*Mathf.Sign(p.z)*.875f+Vector3.up*.39f,new Vector3(.25f,1.22f,.25f),stone);
        if(i%6==0)foreach(float side in new[]{-1f,1f})
        {
            Cube("Gallery threshold guard return",p+outward*1.05f+Vector3.forward*side*.875f+Vector3.up*.5f,new Vector3(.6f,1f,.25f),stone);
            // Turn the guard into the passage wall, leaving 1.5m clear between
            // both sides and keeping the actual stair walking line unobstructed.
            // The return spans |z|=.75–1. The tie begins at its outside edge.
            Cube("Gallery guard wall tie",p+outward*1.35f+Vector3.forward*side*1.2375f+Vector3.up*.5f,new Vector3(.25f,1f,.475f),stone);
        }
        for(int k=0;k<3;k++)
        {
            float projection=.95f-k*.22f;
            Vector3 support=p+outward*(.85f-projection*.5f)-Vector3.up*(.56f+k*.22f);
            if(corner)support+=Vector3.forward*Mathf.Sign(p.z)*.1f;
            Cube("Landing masonry corbel",support,new Vector3(projection,.22f,corner?1.6f:1.5f),trim);
        }
    }

    static readonly Vector3[] DungeonStairRoute = {
        new Vector3(25.4f,-14,0), new Vector3(27.75f,-15.25f,0), new Vector3(30.4f,-16.5f,0)
    };

    static void BuildDungeonStairs()
    {
        const int count=16;
        // The visible stair is solid masonry. A separate walking plane follows
        // the tread centers so neither direction needs a jump or step assist.
        var vertices=new List<Vector3>();
        var triangles=new List<int>();
        const float side=1.51f;
        float previousY=DungeonFloorHeight(25.75f);
        for(int i=0;i<count;i++)
        {
            float a=25.75f+4f*i/count, b=25.75f+4f*(i+1)/count;
            float y=DungeonFloorHeight((a+b)*.5f);
            StoneQuad(vertices,triangles,new Vector3(a,y,-side),new Vector3(a,y,side),
                new Vector3(b,y,side),new Vector3(b,y,-side),Vector3.up);
            StoneQuad(vertices,triangles,new Vector3(a,previousY,-side),new Vector3(a,previousY,side),
                new Vector3(a,y,side),new Vector3(a,y,-side),Vector3.right);
            previousY=y;
        }
        const float end=29.75f;
        float endY=DungeonFloorHeight(end);
        StoneQuad(vertices,triangles,new Vector3(end,previousY,-side),new Vector3(end,previousY,side),
            new Vector3(end,endY,side),new Vector3(end,endY,-side),Vector3.right);
        MeshObject("Dungeon stone stair treads",vertices,triangles,stone,false);
        var walking=SolidStone("Dungeon stair walking collision",new[]{
            new Vector3(25.75f,-14.4f,-1.5f),new Vector3(25.75f,-14.4f,1.5f),
            new Vector3(end,-16.9f,1.5f),new Vector3(end,-16.9f,-1.5f),
            new Vector3(25.75f,-14,-1.5f),new Vector3(25.75f,-14,1.5f),
            new Vector3(end,endY,1.5f),new Vector3(end,endY,-1.5f)});
        Object.DestroyImmediate(walking.GetComponent<MeshRenderer>());
    }

    static void BuildDungeonUnderpass()
    {
        ArchWall("Load-bearing stair underpass",new Vector3(30.65f,-16.5f,0),Vector3.right,7.9f,3.2f,1.6f,2.6f,3);
        var knots=new[]{-3.95f,-2.4f,-.75f,.75f,2.4f,3.95f};
        Func<float,float> height=z=>z<-.75f?Mathf.Lerp(-12.2625f,-12.7f,Mathf.Clamp01((z+2.4f)/1.65f)):
            z>.75f?Mathf.Lerp(-12.7f,-13.1375f,Mathf.Clamp01((z-.75f)/1.65f)):-12.7f;
        for(int i=0;i<knots.Length-1;i++)
        {
            float a=knots[i],b=knots[i+1];
            SolidStone("Stair plinth over arch",new[]{new Vector3(29.85f,-13.3f,a),new Vector3(31.45f,-13.3f,a),new Vector3(31.45f,-13.3f,b),new Vector3(29.85f,-13.3f,b),
                new Vector3(29.85f,height(a),a),new Vector3(31.45f,height(a),a),new Vector3(31.45f,height(b),b),new Vector3(29.85f,height(b),b)});
        }
        foreach(float side in new[]{-1f,1f})
        {
            float z0=side*1.5f,z1=side*1.8f;
            foreach(var range in new[]{new Vector2(25.75f,29.75f),new Vector2(29.75f,32)})
            {
                float xa=range.x,xb=range.y,ya=DungeonFloorHeight(xa)-.5f,yb=DungeonFloorHeight(xb)-.5f;
                SolidStone("Dungeon descent retaining cheek",new[]{new Vector3(xa,ya,z0),new Vector3(xb,yb,z0),new Vector3(xb,yb,z1),new Vector3(xa,ya,z1),
                    new Vector3(xa,-14,z0),new Vector3(xb,-14,z0),new Vector3(xb,-14,z1),new Vector3(xa,-14,z1)});
            }
        }
    }

    static void SealMountainPortals()
    {
        foreach(float side in new[]{-1f,1f})
        {
            for(int i=0;i<9;i++)
            {
                float a=-4.5f+i,b=a+1;
                float inner=side*21.98f,outer=side*24.3f;
                float ha=MountainHeight(side*22.6f,a,0)+.12f,hb=MountainHeight(side*22.6f,b,0)+.12f;
                float oa=MountainHeight(outer,a,.04f)+.12f,ob=MountainHeight(outer,b,.04f)+.12f;
                SolidStone("Rock over entrance portal",new[]{new Vector3(inner,2.76f,a),new Vector3(outer,2.76f,a),new Vector3(outer,2.76f,b),new Vector3(inner,2.76f,b),
                    new Vector3(inner,ha,a),new Vector3(outer,oa,a),new Vector3(outer,ob,b),new Vector3(inner,hb,b)},true,cliffStoneSample)
                    .AddComponent<UnityEngine.AI.NavMeshModifier>().ignoreFromBuild=true;
            }
        }
    }

    static float DungeonFloorHeight(float x) => x<25.75f?LowerY:x<29.75f?Mathf.Lerp(LowerY,-16.5f,(x-25.75f)/4f):-16.5f;

    static void ValidateOpenWellAndDoor()
    {
        if(Object.FindObjectsOfType<Transform>().Any(t=>t.name=="Mountain stair core"))throw new Exception("Stair core remains in open well");
        foreach(float cx in new[]{-28f,28f})
            if(!Physics.Raycast(new Vector3(cx,2.9f,0),Vector3.down,out var floor,24,1,QueryTriggerInteraction.Ignore)||floor.point.y>-13.9f)
                throw new Exception("Central stair well obstructed at "+cx);
        int doorwaySamples=0,facadeSamples=0;
        for(float x=29.75f;x<32.1f;x+=.125f)
        {
            var p=new Vector3(x,-16.5f,0);
            if(Physics.OverlapCapsule(p+Vector3.up*.38f,p+Vector3.up*2.12f,.28f,1,QueryTriggerInteraction.Ignore).Length>0)
                throw new Exception("Dungeon underpass lacks 2.4m standing clearance at "+p);
            doorwaySamples++;
        }
        foreach(float cx in new[]{-18f,18f})foreach(float side in new[]{-1f,1f})
            foreach(float z in new[]{-4.1f,4.1f})foreach(float y in new[]{-12f,-8,-5,-1})
            {
                float x=cx+side*4;var p=new Vector3(x,y,z);
                var hits=Physics.RaycastAll(p+Vector3.right*side*.2f,Vector3.left*side,.3f,1,QueryTriggerInteraction.Ignore)
                    .Where(h=>Mathf.Abs(h.point.x-x)<.005f).ToArray();
                if(hits.Length!=1)throw new Exception("Buttress facade has "+hits.Length+" coplanar surfaces at "+p);
                facadeSamples++;
            }
        var cliffs=Object.FindObjectsOfType<MeshFilter>().Single(m=>m.name=="Mountain cliff foundations");
        foreach(var v in cliffs.sharedMesh.vertices)
        {
            var p=cliffs.transform.TransformPoint(v);
            if(Mathf.Abs(p.x)<22.59f&&Mathf.Abs(p.z)<17.59f)throw new Exception("Mountain foundation protrudes inside pit: "+p);
        }
        File.WriteAllText(Path.Combine(source,"work","stone-construction-validation.json"),new JObject{
            ["openWells"]=2,["underpassHeight"]=2.4f,["underpassClearanceSamples"]=doorwaySamples,["facadeSingleSurfaceSamples"]=facadeSamples,
            ["mountainFoundationInsidePit"]=false,["moonDirection"]=PitNightAtmosphere.MoonDirection.ToString()
        }.ToString());
    }
}
