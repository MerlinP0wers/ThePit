using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class PitPrototypeBuilder
{
    static void ValidateWalkingAscent()
    {
        var result=new JArray();
        var actor=new GameObject("Temporary walking regression");
        var controller=actor.AddComponent<CharacterController>();
        controller.height=1.9f;controller.radius=.28f;controller.center=Vector3.up*.95f;
        controller.skinWidth=.02f;controller.stepOffset=0;controller.slopeLimit=35;controller.minMoveDistance=0;
        try
        {
            foreach(var original in stairRoutes.Concat(new[]{DungeonStairRoute}))foreach(bool uphill in new[]{false,true})
            {
                var nodes=uphill?original.Reverse().ToArray():original;
                controller.enabled=false;actor.transform.position=nodes[0]+Vector3.up*.04f;controller.enabled=true;Physics.SyncTransforms();
                int moves=0;
                for(int i=1;i<nodes.Length;i++)
                {
                    Vector3 target=nodes[i];
                    int limit=500;
                    while(limit-->0)
                    {
                        Vector3 delta=target-actor.transform.position;delta.y=0;
                        if(delta.magnitude<.035f)break;
                        Vector3 motion=Vector3.ClampMagnitude(delta,.035f);motion.y=-.05f;
                        controller.Move(motion);moves++;
                    }
                    for(int settle=0;settle<8;settle++)controller.Move(Vector3.down*.035f);
                    Vector3 error=target-actor.transform.position;
                    if(new Vector2(error.x,error.z).magnitude>.06f || Mathf.Abs(error.y)>.16f)
                        throw new Exception("Walking without jumping failed: "+original[0].x+" "+(uphill?"up":"down")+" landing "+i+" expected "+target+" actual "+actor.transform.position);
                }
                result.Add(new JObject{["staircaseX"]=original[0].x,["direction"]=uphill?"up":"down",["jumping"]=false,["stepOffset"]=0,["moves"]=moves,["reachedEnd"]=true});
            }
        }
        finally{Object.DestroyImmediate(actor);}
        File.WriteAllText(Path.Combine(source,"work","walking-regression.json"),result.ToString());
        Debug.Log("THEPIT walking regression passed: both mountain stairs and the dungeon stairs up/down, no jumps or step assistance.");
    }

    static void ValidateSingleSurfaces()
    {
        if(Object.FindObjectsOfType<Transform>().Any(t=>t.name.StartsWith("Entrance gallery")||t.name.StartsWith("Upper platform core")))
            throw new Exception("Old rooftop stair gallery remains.");
        int tests=0;
        foreach(float cx in new[]{-18f,18f})
            foreach(float x in new[]{cx-2,cx,cx+2})foreach(float z in new[]{-2f,0,2f})
            {CheckOneFloor(new Vector3(x,0,z));tests++;}
        for(float x=-13.5f;x<=13.5f;x+=.5f){CheckOneFloor(new Vector3(x,LowerY,0));tests++;}
        foreach(float cx in new[]{-18f,18f})
        {
            float face=cx-Mathf.Sign(cx)*3.725f;
            // The upper rectangular window stays wholly below the bridge slab.
            if(!Physics.Raycast(new Vector3(face-Mathf.Sign(cx),-1.4f,0),Vector3.right*Mathf.Sign(cx),out var hit,2,1))
                throw new Exception("Missing upper facade masonry.");
            foreach(float y in new[]{-3.5f,-7,-10.5f})CheckOneFloor(new Vector3(cx,y,0));
        }
        File.WriteAllText(Path.Combine(source,"work","surface-validation.json"),new JObject{["singleSurfaceSamples"]=tests+6,["rooftopGalleries"]=0,["spikeFieldWidth"]=46*SpikeSpacing,["pitWallCentresZ"]=new JArray(-17,17)}.ToString());
    }
    static void CheckOneFloor(Vector3 point)
    {
        var hits=Physics.RaycastAll(point+Vector3.up*.06f,Vector3.down,.12f,1,QueryTriggerInteraction.Ignore)
            .Where(h=>Mathf.Abs(h.point.y-point.y)<.01f).ToArray();
        if(hits.Length!=1)throw new Exception("Expected one floor surface at "+point+", found "+hits.Length+": "+string.Join(",",hits.Select(h=>h.collider.name)));
    }
}
