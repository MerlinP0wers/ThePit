using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using ThunderRoad;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Coordinates: bridge walking plane y=0, pit floor y=-14, bridge axis X.
// Local U points toward the mountain on either tower; V is world Z.
public static partial class PitPrototypeBuilder
{
    const float LowerY = -14, StairWidth = 1.5f;
    static int expectedBladeCount, expansionMeshId;
    static readonly List<Vector3[]> stairRoutes = new List<Vector3[]>();
    static readonly List<Vector3> lowerProbePoints = new List<Vector3>();
    static Vector3 P(float cx, float u, float y, float v) => new Vector3(cx + Mathf.Sign(cx) * u, y, v);

    [MenuItem("The Pit/Render Review Previews")]
    static void RenderLowerReview()
    {
        source=File.ReadAllText(Root+"/source-path.txt").Trim();
        SeedEditorTextSettings();
        PitNightAtmosphere.ResolveNativeAssets(source);
        try
        {
            RenderPreview(new Vector3(-25.35f,1.65f,0),new Vector3(-25.35f,-.3f,-3.15f),"staircase.png");
            RenderPreview(new Vector3(-18,1.65f,.4f),new Vector3(-25,1.25f,0),"stair-entrance.png");
            RenderPreview(new Vector3(37.3f,-14.8f,0),new Vector3(44,-14.1f,0),"underground-arena.png");
            RenderPreview(new Vector3(-18,-12.35f,-1.2f),new Vector3(-18,-12.5f,1.5f),"lower-books.png");
            RenderPreview(new Vector3(-25.35f,-5.35f,0),new Vector3(-28,-3.6f,2.4f),"stone-stair-underside.png");
            RenderPreview(new Vector3(-18,5,0),new Vector3(-23,4,0),"sealed-upper-portal.png");
            RenderPreview(new Vector3(0,1.7f,-2),new Vector3(0,-19,-90),"valley-mist.png");
            var mist=Object.FindObjectsOfType<MeshRenderer>().Where(m=>m.name.StartsWith("Local valley mist ")).ToArray();
            foreach(var m in mist)m.enabled=false;
            try {RenderPreview(new Vector3(0,1.7f,-2),new Vector3(0,-19,-90),"valley-without-mist.png");}
            finally {foreach(var m in mist)m.enabled=true;}
        }
        finally {PitNightAtmosphere.ReleasePreviewAssets();}
    }

    static void BuildLowerArchitecture()
    {
        expansionMeshId=0;stairRoutes.Clear();lowerProbePoints.Clear();
        foreach(float cx in new[]{-18f,18f})
        {
            BuildButtress(cx);
            BuildMountainStairs(Mathf.Sign(cx)*28);
            foreach(float z in new[]{-11.05f,11.05f})
                Cube("Pit floor beside buttress",new Vector3(cx,-14.3f,z),new Vector3(8,.6f,13.1f),trim)
                    .AddComponent<NavMeshModifier>().ignoreFromBuild=true;
        }
        BuildEnclosure();BuildSpikeCorridor();BuildUndergroundRoom();BuildNearMountains();SealMountainPortals();BuildValleyMist();
    }

    static void BuildButtress(float cx)
    {
        float side=Mathf.Sign(cx);Vector3 outward=Vector3.right*side;
        // A single roof has no coplanar overlapping wings or open stair holes.
        Cube("Continuous buttress roof",P(cx,0,-.15f,0),new Vector3(8,.3f,9),stone);
        Cube("Buttress lower floor",P(cx,0,-14.2f,0),new Vector3(8,.4f,9),stone);
        foreach(float y in new[]{-3.5f,-7,-10.5f})
            BuildViewingFloor(cx,y);
        foreach(float z in new[]{-4.225f,4.225f})
            Cube("Buttress stone side",P(cx,0,-7.15f,z),new Vector3(6.9f,13.7f,.55f),trim);
        foreach(float floor in new[]{-14f,-10.5f,-7f,-3.5f})
        {
            if(floor==LowerY)
                ArchWall("Lower buttress arch",P(cx,-3.725f,floor,0),-outward,9,3.2f,.55f,2.5f,2.75f);
            else if(floor==-3.5f)
                RectWindow(cx,floor,.85f,1.05f,1.6f);
            else
            {
                Cube("Embrasure solid sill",P(cx,-3.725f,floor+.425f,0),new Vector3(.55f,.85f,9),stone);
                ArchWall("Arched viewing window",P(cx,-3.725f,floor+.85f,0),-outward,9,2.35f,.55f,2,1.5f);
            }
            ArchWall("Mountain passage portal",P(cx,3.725f,floor,0),outward,9,3.2f,.55f,2.2f,2.75f);
            BuildTowerPassage(cx,floor);
            lowerProbePoints.Add(P(cx,0,floor+1.4f,0));
        }
        // This is the original retaining-wall position, now a door directly into
        // the mountain. No stairwell, gallery or canopy sits on the platform.
        ArchWall("Mountain entrance",P(cx,3.725f,0,0),outward,9,2.9f,.55f,2.2f,2.65f);
        BuildTowerPassage(cx,0);
        foreach(float z in new[]{-4.25f,4.25f})
        {
            Cube("Platform parapet",new Vector3(cx,.6f,z),new Vector3(8,1.2f,.5f),stone);
            Cube("Guardian pedestal",P(cx,-3.3f,.55f,z),new Vector3(1.2f,1.1f,1.2f),trim);
            Cube("Obelisk base",P(cx,2.6f,1.1f,z),new Vector3(.8f,2.2f,.8f),stone);
        }
        foreach(float z in new[]{-2.875f,2.875f})
            Cube("Bridge entrance half wall",P(cx,-3.75f,.6f,z),new Vector3(.5f,1.2f,2.75f),stone);
    }

    static void RectWindow(float cx,float floor,float sill,float openingHeight,float openingWidth)
    {
        float pier=(9-openingWidth)*.5f;
        foreach(float side in new[]{-1f,1f})
            Cube("Upper window jamb",P(cx,-3.725f,floor+1.6f,side*(openingWidth*.5f+pier*.5f)),new Vector3(.55f,3.2f,pier),stone);
        Cube("Upper window sill",P(cx,-3.725f,floor+sill*.5f,0),new Vector3(.55f,sill,openingWidth),stone);
        float header=3.2f-sill-openingHeight;
        Cube("Upper window lintel",P(cx,-3.725f,floor+sill+openingHeight+header*.5f,0),new Vector3(.55f,header,openingWidth),stone);
    }

    static void BuildTowerPassage(float cx,float y)
    {
        float side=Mathf.Sign(cx),mid=side*23f;
        Cube("Mountain access floor",new Vector3(side*(y==LowerY?23f:23.25f),y-.15f,0),new Vector3(y==LowerY?2f:2.5f,.3f,2.6f),stone);
        foreach(float z in new[]{-1.475f,1.475f})
            Cube("Mountain access wall",new Vector3(mid,y+1.4f,z),new Vector3(2.2f,2.8f,.35f),stone);
        Cube("Mountain access ceiling",new Vector3(mid,y+2.95f,0),new Vector3(2.2f,.3f,3.3f),trim);
        lowerProbePoints.Add(new Vector3(mid,y+1.4f,0));
    }

    static readonly List<Vector3> stairCollisionVertices=new List<Vector3>();
    static void BuildMountainStairs(float cx)
    {
        stairCollisionVertices.Clear();
        float side=Mathf.Sign(cx);Vector3 outward=Vector3.right*side;
        if(cx<0)Cube("Mountain lower landing",P(cx,0,-14.2f,0),new Vector3(8,.4f,9),stone);
        else
        {
            Cube("Mountain lower landing",new Vector3(24.875f,-14.2f,0),new Vector3(1.75f,.4f,9),stone);
            foreach(float z in new[]{-3f,3f})Cube("Mountain lower floor wing",new Vector3(28.875f,-14.2f,z),new Vector3(6.25f,.4f,3),stone);
            SolidStone("Mountain dungeon descent",new[]{new Vector3(25.75f,-14.4f,-1.5f),new Vector3(25.75f,-14.4f,1.5f),new Vector3(29.75f,-16.9f,1.5f),new Vector3(29.75f,-16.9f,-1.5f),new Vector3(25.75f,-14,-1.5f),new Vector3(25.75f,-14,1.5f),new Vector3(29.75f,-16.5f,1.5f),new Vector3(29.75f,-16.5f,-1.5f)});
        }
        if(cx>0) {Cube("Dungeon arch threshold",new Vector3(30.875f,-16.7f,0),new Vector3(2.25f,.4f,3),stone);BuildDungeonUnderpass();}
        foreach(float z in new[]{-4.225f,4.225f})Cube("Mountain stair outer wall",P(cx,0,-5.5f,z),new Vector3(6.9f,17,.55f),trim);
        if(cx<0)Cube("Mountain stair far wall",P(cx,3.725f,-5.5f,0),new Vector3(.55f,17,9),trim);
        else ArchWall("Dungeon stair exit",P(cx,3.725f,-16.5f,0),outward,9,19.5f,.55f,2.6f,3.1f);
        foreach(float y in new[]{-14f,-10.5f,-7f,-3.5f,0})
            ArchWall("Stair gallery portal",P(cx,-3.725f,y,0),-outward,9,y==0?3:3.2f,.55f,2.2f,2.75f);
        foreach(float y in new[]{-10.5f,-7f,-3.5f,0f})foreach(float z in new[]{-2.8f,2.8f})
            Cube("Stair facade floor band",P(cx,-3.725f,y-.15f,z),new Vector3(.55f,.3f,3.4f),stone);
        Cube("Buried stairwell roof",P(cx,0,3.15f,0),new Vector3(8,.3f,9),trim);
        var shape=new[]{new Vector2(-2.65f,0),new Vector2(-2.65f,-3.15f),new Vector2(2.65f,-3.15f),
            new Vector2(2.65f,0),new Vector2(2.65f,3.15f),new Vector2(-2.65f,3.15f)};
        var weights=new[]{.5f,1f,.5f,.5f,1f,.5f};var nodes=new List<Vector3>();float progress=0;
        for(int i=0;i<=24;i++)
        {
            var q=shape[i%6];var p=P(cx,q.x,-progress*.875f,q.y);nodes.Add(p);
            // At the bottom, the chamber floor supplies the landing. No second
            // surface is drawn on top of it.
            if(i<24)AddOpenWellLanding(cx,p,i);
            if(i%3==0)lowerProbePoints.Add(p+Vector3.up*1.4f);
            if(i<24)progress+=weights[i%6];
        }
        for(int i=0;i<24;i++)StairFlight(nodes[i],nodes[i+1],cx+"/"+i);
        var walk=MeshObject("Unified staircase collision "+cx,stairCollisionVertices,Enumerable.Range(0,stairCollisionVertices.Count).ToList(),stone,true);
        Object.DestroyImmediate(walk.GetComponent<MeshRenderer>());
        stairRoutes.Add(nodes.ToArray());
    }

    static void StairFlight(Vector3 from,Vector3 to,string id) => BuildStoneFlight(from,to,id);

    static void AddWalkQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {
        if(Vector3.Cross(b-a,c-a).y>0)stairCollisionVertices.AddRange(new[]{a,b,c,b,d,c});
        else stairCollisionVertices.AddRange(new[]{a,c,b,b,c,d});
    }
    static float BaseRadius(float y) => Mathf.Lerp(1.8f,.8f,Mathf.SmoothStep(0,1,(y-LowerY)/3.3f));
    static void BuildColumnArch(float x) => BuildJoinedColumn(x);

    static float CorridorWidth(float x)
    {
        float ax=Mathf.Abs(x);
        if(ax>11) return Mathf.Lerp(1.5f,2.25f,Mathf.Clamp01((14-ax)/3));
        float middle=Mathf.Min(Mathf.Abs(x-3.5f),Mathf.Abs(x+3.5f));
        return 2.25f+.75f*Mathf.Exp(-middle*middle/2.5f);
    }
    static bool LowerSafeArea(Vector3 p)
    {
        if(Mathf.Abs(p.x)>=13.6f && Mathf.Abs(p.z)<4.8f)return true;
        // Leave a small blade clearance beyond the walking width, including the
        // curved blade point; no invisible kill volume replaces removed spikes.
        if(Mathf.Abs(p.x)<14.2f && Mathf.Abs(p.z)<CorridorWidth(p.x)*.5f+.25f)return true;
        return new[]{-7f,0f,7f}.Any(x=>Mathf.Abs(p.x-x)<1.35f && Mathf.Abs(p.z)<1.8f);
    }

    static void BuildSpikeCorridor()
    {
        var v=new List<Vector3>(); var t=new List<int>();
        for(int i=0;i<=112;i++)
        {
            float x=-14+i*.25f,w=CorridorWidth(x)*.5f;
            v.Add(new Vector3(x,LowerY,-w));v.Add(new Vector3(x,LowerY,w));
            if(i>0){int k=i*2;t.AddRange(new[]{k-2,k-1,k,k-1,k+1,k});}
        }
        MeshObject("Cleared spike corridor",v,t,stone,true);
        foreach(float side in new[]{-1f,1f})
        {
            var lawn=new List<Vector3>();var tris=new List<int>();
            for(int i=0;i<=112;i++)
            {
                float x=-14+i*.25f,w=CorridorWidth(x)*.5f;
                lawn.Add(new Vector3(x,LowerY,side*w));lawn.Add(new Vector3(x,LowerY,side*17.6f));
                if(i>0){int k=i*2;tris.AddRange(side>0?new[]{k-2,k-1,k,k-1,k+1,k}:new[]{k-2,k,k-1,k-1,k,k+1});}
            }
            MeshObject("Spike lawn floor "+side,lawn,tris,trim,true).AddComponent<NavMeshModifier>().ignoreFromBuild=true;
        }

    }

    static void BuildEnclosure()
    {
        foreach(float z in new[]{-17f,17f})
        {
            Cube("Half-height pit enclosure",new Vector3(0,-10.5f,z),new Vector3(45.1f,7,1.2f),stone);
            Cube("Enclosure coping",new Vector3(0,-7.05f,z),new Vector3(45.1f,.3f,1.45f),trim);
        }
        foreach(float side in new[]{-1f,1f})foreach(float z in new[]{-10.75f,10.75f})
            Cube("Pit end enclosure",new Vector3(side*22.275f,-10.5f,z),new Vector3(.55f,7,12.5f),stone);
    }

    static void BuildUndergroundRoom()
    {
        int firstChild=architecture.childCount;
        // Level four-metre approach beyond the lowered stair underpass.
        // The generated chamber is translated with its floor to y=-16.5.
        var floor=new List<Vector3>{new Vector3(22,-15,-1.5f),new Vector3(22,-15,1.5f),
            new Vector3(26,-15,-1.5f),new Vector3(26,-15,1.5f)};
        MeshObject("Descending mountain passage",floor,new List<int>{0,1,2,1,3,2},stone,true);
        foreach(float z in new[]{-1.8f,1.8f})
            Cube("Approach heavy wall",new Vector3(24,-12.3f,z),new Vector3(4,5.4f,.6f),stone);
        foreach(float x in new[]{22.5f,25.8f})
            ArchWall("Gothic approach arch",new Vector3(x,-15,0),Vector3.right,4.2f,5.4f,.5f,3,4.3f);
        Cube("Approach ceiling",new Vector3(24,-9.65f,0),new Vector3(4.5f,.5f,4.2f),trim);
        // 8 x 8 clear floor, walls outside its bounds, spring height 3.7 m and
        // a pointed ridge ceiling reaching 5.8 m.
        Cube("Underground arena floor",new Vector3(30.5f,-15.25f,0),new Vector3(9,.5f,8),stone);
        foreach(float z in new[]{-4.3f,4.3f})
            Cube("Underground arena side",new Vector3(30.5f,-13.025f,z),new Vector3(9,3.95f,.6f),stone);
        ArchWall("Arena entrance",new Vector3(26.3f,-15f,0),Vector3.right,9.2f,5.8f,.6f,3,4.3f);
        Cube("Arena far wall",new Vector3(34.8f,-12.125f,0),new Vector3(.6f,6.35f,9.2f),stone);
        foreach(float z in new[]{-1f,1f})
        {
            var v=new List<Vector3>{new Vector3(25.9f,-11.05f,z*4.6f),new Vector3(35.1f,-11.05f,z*4.6f),
                new Vector3(25.9f,-8.95f,0),new Vector3(35.1f,-8.95f,0)};
            MeshObject("Pointed stone vault",v,z<0?new List<int>{0,2,1,1,2,3}:new List<int>{0,1,2,1,3,2},trim,true);
        }
        foreach(float x in new[]{27f,30.5f,34f})
        {
            // Narrow rib arch leaves the full central fighting floor open.
            ArchWall("Vault stone rib",new Vector3(x,-15f,0),Vector3.right,9.2f,5.8f,.22f,7.8f,5.6f);
        }
        for(float x=27;x<=34;x+=2)
            foreach(float z in new[]{-2.5f,0,2.5f}) lowerProbePoints.Add(new Vector3(x+10,-14.75f,z));
        for(int i=firstChild;i<architecture.childCount;i++)architecture.GetChild(i).position+=new Vector3(10,-1.5f,0);
    }

    static void AddArenaHazards(List<Transform> roots)
    {
        var group=CreatePiercingGroup("Dungeon wall blade hazards"); roots.Add(group.transform);
        var instances=new List<CombineInstance>();
        Action<Vector3,Vector3> add=(p,dir)=>{
            p+=new Vector3(10,-1.5f,0);
            Quaternion q=Quaternion.FromToRotation(Vector3.up,dir);
            var spike=Spike(p,dir,.85f);
            instances.Add(new CombineInstance{mesh=spikeMesh,transform=spike.transform.localToWorldMatrix});
            AddPiercingBlade(group,p,q,.85f,.6f);Object.DestroyImmediate(spike);
        };
        foreach(float z in new[]{-3.97f,3.97f})
            for(int i=0;i<9;i++) foreach(float y in new[]{-13.7f,-12.8f})
            {
                // Keep the entrance third and a rear recess clear.
                float x=28.5f+i*.55f;
                if(x>31.4f && x<32.7f)continue;
                add(new Vector3(x,y,z),new Vector3(0,.12f,-Mathf.Sign(z)).normalized);
            }
        for(int i=0;i<9;i++) foreach(float y in new[]{-13.7f,-12.8f})
            add(new Vector3(34.47f,y,-2.5f+i*.625f),new Vector3(-1,.12f,0).normalized);
        var mesh=new Mesh{name="DungeonWallBlades"};mesh.CombineMeshes(instances.ToArray());
        SaveAsset(mesh,Root+"/Generated/DungeonWallBlades.asset");
        var visual=new GameObject("Dungeon wall blades",typeof(MeshFilter),typeof(MeshRenderer));visual.transform.SetParent(architecture);
        visual.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"/Generated/DungeonWallBlades.asset");
        visual.GetComponent<MeshRenderer>().sharedMaterial=iron;
    }

    static void ConfigureLowerBooks()
    {
        var waves=new GameObject("LowerWaveSpawner").AddComponent<WaveSpawner>();
        waves.beginWaveOnStart=false;waves.spawns=new List<Transform>();
        foreach(var p in new[]{new Vector3(39,-16.45f,0),new Vector3(42,-16.45f,1.5f),new Vector3(42,-16.45f,-1.5f)})
        {
            var t=new GameObject("Lower enemy spawn").transform;t.SetParent(waves.transform);t.position=p;t.rotation=Quaternion.Euler(0,-90,0);waves.spawns.Add(t);
        }
        var book=Prefab("WaveAltar",new Vector3(-18.85f,LowerY,1.5f),90);book.name="LowerWaveAltar";
        var ui=book.GetComponentInChildren<UIWaveSpawner>(true);ui.id="Arena";ui.waveSpawner=waves;
        var item=Prefab("ItemAltar",new Vector3(-17.1f,LowerY,1.5f),90);item.name="LowerItemAltar";
        foreach(var root in new[]{book,item})foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {GameObjectUtility.SetStaticEditorFlags(r.gameObject,0);r.receiveGI=ReceiveGI.LightProbes;}
    }

    static void ConfigureLowerLights()
    {
        var points=new List<Vector3>();
        foreach(float x in new[]{-11f,-3.5f,3.5f,11f})
            AddDungeonLamp(new Vector3(x,-10.6f,1.8f),new Color(.5f,.65f,1),1.8f,9);
        foreach(var nodes in stairRoutes)for(int i=1;i<nodes.Length;i+=3)
            AddDungeonLamp(nodes[i]+Vector3.up*2.5f,new Color(1,.65f,.32f),1.8f,6);
        foreach(float x in new[]{-18f,18f}) AddDungeonLamp(new Vector3(x,-11.3f,0),new Color(1,.65f,.32f),2.5f,8);
        foreach(var p in new[]{new Vector3(34,-12.8f,0),new Vector3(38,-12.9f,-3),new Vector3(43,-12.9f,3)})
            AddDungeonLamp(p,new Color(1,.62f,.28f),3.3f,10);
        for(float x=-13;x<=13;x+=2)foreach(float y in new[]{-13.4f,-11.8f})points.Add(new Vector3(x,y,0));
        points.AddRange(lowerProbePoints);
        var probes=new GameObject("Lower level light probes").AddComponent<LightProbeGroup>();probes.transform.SetParent(architecture);probes.probePositions=points.ToArray();
    }
    static void AddDungeonLamp(Vector3 p,Color color,float intensity,float range)
    {
        var l=new GameObject("Lower masonry lamp").AddComponent<Light>();l.transform.SetParent(architecture);l.transform.position=p;
        l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;l.lightmapBakeType=LightmapBakeType.Mixed;
        // A small emissive stone inset makes the illumination source visible.
        var m=MakeMaterial("DungeonLamp",Shader.Find("Universal Render Pipeline/Unlit"),new Color(1,.7f,.38f)*2,0);
        var fixture=Cube("Lamp iron socket",p,new Vector3(.24f,.18f,.24f),iron);
        Cube("Lamp luminous inset",p+Vector3.down*.12f,new Vector3(.16f,.12f,.16f),m);
    }

    // Solid arched wall with an actual hole: no overlaid doorway hiding a box.
    // Horizontal W crosses the wall, D follows its normal. Curved spandrels are
    // extruded closed prisms, also providing collision in the deep reveals.
    static void ArchWall(string name,Vector3 origin,Vector3 normal,float span,float height,float depth,float opening,float crown)
    {
        Vector3 w=Vector3.Cross(Vector3.up,normal).normalized;
        float half=opening*.5f,spring=crown-half;
        var vertices=new List<Vector3>();var triangles=new List<int>();
        Action<Vector2[]> prism=poly=>{
            int start=vertices.Count,n=poly.Length;
            foreach(float d in new[]{-depth*.5f,depth*.5f})foreach(var q in poly)vertices.Add(origin+w*q.x+Vector3.up*q.y+normal*d);
            for(int i=1;i<n-1;i++){triangles.AddRange(new[]{start,start+i+1,start+i,start+n,start+n+i,start+n+i+1});}
            for(int i=0;i<n;i++){int j=(i+1)%n;triangles.AddRange(new[]{start+i,start+j,start+n+i,start+j,start+n+j,start+n+i});}
        };
        prism(new[]{new Vector2(-span*.5f,0),new Vector2(-half,0),new Vector2(-half,height),new Vector2(-span*.5f,height)});
        prism(new[]{new Vector2(half,0),new Vector2(span*.5f,0),new Vector2(span*.5f,height),new Vector2(half,height)});
        const int segments=16;
        for(int i=0;i<segments;i++)
        {
            float a=Mathf.PI-i*Mathf.PI/segments,b=Mathf.PI-(i+1)*Mathf.PI/segments;
            float x1=Mathf.Cos(a)*half,x2=Mathf.Cos(b)*half,y1=spring+Mathf.Sin(a)*half,y2=spring+Mathf.Sin(b)*half;
            prism(new[]{new Vector2(x1,y1),new Vector2(x2,y2),new Vector2(x2,height),new Vector2(x1,height)});
        }
        // Keep broad masonry faces flat. Averaging a narrow segment's front,
        // back and reveal normals makes the whole arch look like striped fins.
        var flat=triangles.Select(i=>vertices[i]).ToList();
        MeshObject(name,flat,Enumerable.Range(0,flat.Count).ToList(),stone,true);
    }

    static GameObject MeshObject(string name,List<Vector3> vertices,List<int> triangles,Material material,bool collision)
    {
        if(name=="Pointed stone vault")
        {
            // The underside is visible and solid from inside the chamber.
            // Separate vertices keep opposing face normals from cancelling.
            int n=vertices.Count;var underside=triangles.ToArray();
            vertices.AddRange(vertices.Take(n).Select(v=>v-Vector3.up*.25f).ToArray());
            for(int i=0;i<underside.Length;i+=3)triangles.AddRange(new[]{underside[i]+n,underside[i+2]+n,underside[i+1]+n});
        }
        if(vertices.Any(v=>float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)||float.IsInfinity(v.x)||float.IsInfinity(v.y)||float.IsInfinity(v.z)))
            throw new Exception("Invalid mesh vertex: "+name);
        var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);
        mesh.SetUVs(0,vertices.Select(v=>new Vector2(v.x+v.y,v.z+v.y)*.3f).ToList());mesh.RecalculateNormals();mesh.RecalculateBounds();
        Unwrapping.GenerateSecondaryUVSet(mesh);
        if(mesh.normals.Any(v=>float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z))
            ||mesh.uv2.Any(v=>float.IsNaN(v.x)||float.IsNaN(v.y)))throw new Exception("Invalid mesh lighting channels: "+name);
        string path=Root+"/Generated/ExpansionMesh"+(expansionMeshId++)+".asset";SaveAsset(mesh,path);
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(architecture);
        go.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);go.GetComponent<MeshRenderer>().sharedMaterial=material;
        if(collision){var c=go.AddComponent<MeshCollider>();c.sharedMesh=go.GetComponent<MeshFilter>().sharedMesh;c.sharedMaterial=stonePhysics;}
        return go;
    }

    static float MountainHeight(float x,float z,float t)
    {
        float n=Mathf.Clamp01(Mathf.PerlinNoise(x*.073f+19,z*.067f+43));
        float fine=Mathf.Clamp01(Mathf.PerlinNoise(x*.19f+71,z*.14f+11));
        float shoulder=Mathf.SmoothStep(0,1,(Mathf.Abs(x)-12)/10.6f);
        float valley=-7.2f-Mathf.Min(1,t*5)*24;
        float growth=Mathf.SmoothStep(0,1,Mathf.Min(1,t*4));
        float peak=7+4*n+growth*(22+18*Mathf.Pow(n,1.7f))+fine*3;
        return Mathf.Lerp(valley,peak,shoulder);
    }
    static void BuildNearMountains()
    {
        // One closed perimeter and one height function join both mountain
        // shoulders to the falling central valleys without seams or gaps.
        const float hx=22.6f,hz=17.6f,ox=64,oz=48;
        var perimeter=new List<Vector2>();
        for(int i=0;i<48;i++)perimeter.Add(new Vector2(Mathf.Lerp(-hx,hx,i/48f),-hz));
        var zKnots=new SortedSet<float>();for(int i=0;i<=48;i++)zKnots.Add(Mathf.Lerp(-hz,hz,i/48f));
        zKnots.Add(-4.5f);zKnots.Add(4.5f);
        foreach(float z in zKnots.Where(z=>z<hz))perimeter.Add(new Vector2(hx,z));
        for(int i=0;i<48;i++)perimeter.Add(new Vector2(Mathf.Lerp(hx,-hx,i/48f),hz));
        foreach(float z in zKnots.Reverse().Where(z=>z>-hz))perimeter.Add(new Vector2(-hx,z));
        var fractions=new[]{0f,.04f,.1f,.2f,.35f,.55f,.8f,1f};int count=perimeter.Count;
        var v=new List<Vector3>();var tris=new List<int>();
        foreach(float t in fractions)foreach(var p in perimeter)
        {
            float x=p.x*Mathf.Lerp(1,ox/hx,t),z=p.y*Mathf.Lerp(1,oz/hz,t);
            v.Add(new Vector3(x,MountainHeight(x,z,t),z));
        }
        for(int ring=0;ring<fractions.Length-1;ring++)for(int i=0;i<count;i++)
        {
            int a=ring*count+i,b=ring*count+(i+1)%count,c=a+count,d=b+count;
            tris.AddRange(new[]{a,c,b,b,c,d});
        }
        // Reverse if the chosen perimeter winding produces downward normals.
        if(Vector3.Cross(v[count]-v[0],v[1]-v[0]).y<0)
            for(int i=0;i<tris.Count;i+=3){int swap=tris[i+1];tris[i+1]=tris[i+2];tris[i+2]=swap;}
        MeshObject("Joined mountain and chasm terrain",v,tris,trim,true).AddComponent<NavMeshModifier>().ignoreFromBuild=true;
        var skirt=new List<Vector3>();var indices=new List<int>();
        for(int i=0;i<count;i++)
        {
            Vector2 a=perimeter[i],b=perimeter[(i+1)%count];
            bool doorSide=Mathf.Abs(a.x-b.x)<.01f && Mathf.Abs(a.x)>22;
            bool behindTower=doorSide && Mathf.Abs((a.y+b.y)*.5f)<4.5f;
            float bottom=behindTower?2.85f:-32;
            Func<Vector2,float,Vector3> cliffPoint=(p,fraction)=>{
                float y=Mathf.Lerp(bottom,MountainHeight(p.x,p.y,0),fraction);
                Vector2 normal=new Vector2(Mathf.Abs(p.x)>hx-.01f?Mathf.Sign(p.x):0,Mathf.Abs(p.y)>hz-.01f?Mathf.Sign(p.y):0).normalized;
                float fold=Mathf.Sin(fraction*Mathf.PI)*(.25f+.8f*Mathf.Clamp01(Mathf.PerlinNoise(p.x*.42f+y*.08f+60,p.y*.38f+y*.11f+80)));
                // Keep the edge where the portal cut starts perfectly straight;
                // the neighbouring foundation has a different bottom elevation.
                if(Mathf.Abs(p.x)>hx-.01f)fold*=Mathf.Clamp01(Mathf.Abs(Mathf.Abs(p.y)-4.5f)*2);
                return new Vector3(p.x+normal.x*fold,y,p.y+normal.y*fold);
            };
            for(int row=0;row<6;row++)
            {
                int n=skirt.Count;float lo=row/6f,hi=(row+1)/6f;
                skirt.AddRange(new[]{cliffPoint(a,lo),cliffPoint(b,lo),cliffPoint(a,hi),cliffPoint(b,hi)});
                indices.AddRange(new[]{n,n+1,n+2,n+1,n+3,n+2});
            }
        }
        MeshObject("Mountain cliff foundations",skirt,indices,trim,true).AddComponent<NavMeshModifier>().ignoreFromBuild=true;
        foreach(float x in new[]{-62f,62f})InvisibleBoundary(new Vector3(x,25,0),new Vector3(1,110,94));
        foreach(float z in new[]{-46f,46f})InvisibleBoundary(new Vector3(0,25,z),new Vector3(126,110,1));
    }


    static void InvisibleBoundary(Vector3 p,Vector3 size)
    {
        var go=new GameObject("Concealed outer containment",typeof(BoxCollider));go.transform.SetParent(architecture);go.transform.position=p;
        go.GetComponent<BoxCollider>().size=size;go.AddComponent<NavMeshModifier>().ignoreFromBuild=true;
    }

    static void ValidateLowerRoutes()
    {
        Physics.SyncTransforms();var tests=new JArray();
        var diagnosis=new JArray();
        for(int x=-18;x<45;x++)
        {
            float y=DungeonFloorHeight(x);
            var point=new Vector3(x,y,0);
            bool found=NavMesh.SamplePosition(point+Vector3.up*.08f,out var sample,.45f,NavMesh.AllAreas);
            var path=new NavMeshPath();
            bool connected=found&&NavMesh.CalculatePath(new Vector3(-13,LowerY,0),sample.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete;
            diagnosis.Add(new JObject{["x"]=x,["sample"]=found,["position"]=sample.position.ToString(),["connected"]=connected});
        }
        File.WriteAllText(Path.Combine(source,"work","lower-nav-diagnosis.json"),diagnosis.ToString());
        Action<Vector3,Vector3,string> check=(a,b,label)=>{
            if(!NavMesh.SamplePosition(a+Vector3.up*.08f,out var ah,.45f,NavMesh.AllAreas)
                ||!NavMesh.SamplePosition(b+Vector3.up*.08f,out var bh,.45f,NavMesh.AllAreas))throw new Exception("Lower navigation sample failed: "+label+" "+a+" / "+b);
            var path=new NavMeshPath();bool ok=NavMesh.CalculatePath(ah.position,bh.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete;
            float distance=0;for(int i=1;i<path.corners.Length;i++)distance+=Vector3.Distance(path.corners[i-1],path.corners[i]);
            if(label.StartsWith("stair ") && distance>Vector3.Distance(a,b)*1.6f+2)ok=false;
            if((label.StartsWith("entire lower")||label.StartsWith("books to"))&&path.corners.Any(p=>p.y>-11))ok=false;
            tests.Add(new JObject{["route"]=label,["complete"]=ok,["corners"]=path.corners.Length});
            if(!ok)throw new Exception("Lower route incomplete: "+label);
        };
        foreach(var route in stairRoutes)
        {
            for(int i=0;i<route.Length-1;i++) {check(route[i],route[i+1],"stair "+route[0].x+" down "+i);check(route[i+1],route[i],"stair "+route[0].x+" up "+i);}
            foreach(int i in new[]{6,12,18})check(route[i],new Vector3(route[0].x<0?-18:18,route[i].y,0),"viewing gallery "+route[0].x+"/"+i);
            check(new Vector3(route[0].x<0?-18:18,0,0),route[0],"upper entrance "+route[0].x);
            check(route.Last(),new Vector3(route[0].x<0?-13:13,LowerY,0),"stair exit "+route[0].x);
        }
        check(new Vector3(-13,LowerY,0),new Vector3(13,LowerY,0),"entire lower corridor");
        check(new Vector3(-18,LowerY,0),new Vector3(40,-16.5f,0),"books to underground chamber");
        foreach(var wave in Object.FindObjectsOfType<WaveSpawner>())foreach(var spawn in wave.spawns)
            check(spawn.position,new Vector3(wave.name=="LowerWaveSpawner"?-18:-18,wave.name=="LowerWaveSpawner"?LowerY:0,0),wave.name+" spawn "+spawn.position);
        // Check actual standing capsules along every tread/landing, independent
        // of navigation. The small bottom margin excludes the supporting floor.
        int clearanceSamples=0;
        foreach(var route in stairRoutes)for(int i=0;i<route.Length-1;i++)
        {
            Vector3 a=route[i],b=route[i+1];
            int count=Mathf.CeilToInt(Vector3.Distance(a,b)/.2f);
            for(int j=0;j<=count;j++)
            {
                Vector3 p=Vector3.Lerp(a,b,j/(float)count);
                if(!Physics.Raycast(p+Vector3.up*.7f,Vector3.down,out var floor,1.4f,1,QueryTriggerInteraction.Ignore))throw new Exception("Missing stair floor: "+p);
                Vector3 bottom=floor.point+Vector3.up*.36f,top=floor.point+Vector3.up*1.72f;
                var hits=Physics.OverlapCapsule(bottom,top,.28f,1,QueryTriggerInteraction.Ignore);
                if(hits.Any(c=>c.bounds.max.y>floor.point.y+.2f && c.bounds.min.y<floor.point.y+2))
                    throw new Exception("Stair capsule blocked at "+p+" by "+string.Join(",",hits.Select(c=>c.name)));
                clearanceSamples++;
            }
        }
        int lowerClearanceSamples=0;
        for(float x=-18;x<=43;x+=.25f)
        {
            float y=DungeonFloorHeight(x);
            var p=new Vector3(x,y,0);
            if(!Physics.Raycast(p+Vector3.up*.7f,Vector3.down,out var floor,1.4f,1,QueryTriggerInteraction.Ignore))
                throw new Exception("Missing lower passage floor: "+p);
            var hits=Physics.OverlapCapsule(floor.point+Vector3.up*.36f,floor.point+Vector3.up*1.72f,.28f,1,QueryTriggerInteraction.Ignore);
            if(hits.Any(c=>c.bounds.max.y>floor.point.y+.2f && c.bounds.min.y<floor.point.y+2))
                throw new Exception("Lower corridor capsule blocked: "+p+" by "+string.Join(",",hits.Select(c=>c.name)));
            lowerClearanceSamples++;
        }
        ValidateWalkingAscent();
        ValidateSingleSurfaces();
        ValidateOpenWellAndDoor();
        ValidateMasonrySeams();
        if(Object.FindObjectsOfType<Zone>().Any(z=>z.transform.position.y>-30 && (z.killPlayer||z.killNPC)))throw new Exception("Lethal zone intersects playable lower level.");
        var books=Object.FindObjectsOfType<UIWaveSpawner>();
        if(books.Length!=2||books.Any(b=>b.waveSpawner==null)||books[0].waveSpawner==books[1].waveSpawner)throw new Exception("Wave books must bind separate spawners.");
        File.WriteAllText(Path.Combine(source,"work","lower-validation.json"),new JObject{
            ["version"]=Version,["buttressFootprint"]=new JArray(8,9),["descentMetres"]=14,
            ["circuits"]=4f,["stairWidth"]=StairWidth,["maxRiser"]=.09f,["standingClearanceSamples"]=clearanceSamples,["lowerPassageClearanceSamples"]=lowerClearanceSamples,
            ["routes"]=tests,["independentWaveSpawners"]=2,["floorKillZones"]=0,["arenaFloor"]=new JArray(8,8),["hallDescent"]=2.5f
        }.ToString());
        Debug.Log("THEPIT lower traversal passed: "+tests.Count+" routes, "+clearanceSamples+" standing capsules.");
    }
}
