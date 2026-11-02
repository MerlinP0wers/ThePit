using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class PitPrototypeBuilder
{
    static void BuildJoinedColumn(float x)
    {
        const float half=.825f,spring=-12.275f;
        const int segments=48;
        var levels=new List<Vector2>();
        for(int k=0;k<=20;k++)levels.Add(new Vector2(Mathf.Lerp(-14.05f,spring,k/20f),half));
        for(int k=1;k<=32;k++)
        {
            float a=k*Mathf.PI/64;
            levels.Add(new Vector2(spring+half*Mathf.Sin(a),k==32?0:half*Mathf.Cos(a)));
        }
        for(int k=1;k<=8;k++)levels.Add(new Vector2(Mathf.Lerp(spring+half,-10.7f,k/8f),0));
        for(int k=1;k<=40;k++)levels.Add(new Vector2(Mathf.Lerp(-10.7f,-1,k/40f),0));
        var v=new List<Vector3>();var t=new List<int>();
        // The opening boundary, exterior and reveals all use the same samples.
        // No independent clipping approximation can leave a crack at the arch.
        foreach(float side in new[]{-1f,1f})
        {
            int start=v.Count;
            foreach(var row in levels)
            {
                float radius=BaseRadius(row.x),angle=Mathf.Asin(row.y/radius),span=Mathf.Sqrt(radius*radius-row.y*row.y);
                for(int k=0;k<=segments;k++)
                {
                    float a=Mathf.Lerp(angle,Mathf.PI-angle,k/(float)segments);
                    v.Add(new Vector3(x+(k==0?span:k==segments?-span:radius*Mathf.Cos(a)),row.x,
                        side*(k==0||k==segments?row.y:radius*Mathf.Sin(a))));
                }
            }
            for(int row=0;row<levels.Count-1;row++)for(int k=0;k<segments;k++)
            {
                int a=start+row*(segments+1)+k,b=a+segments+1;
                if(side>0)t.AddRange(new[]{a,b,a+1,a+1,b,b+1});
                else t.AddRange(new[]{a,a+1,b,a+1,b+1,b});
            }
            foreach(int row in new[]{0,levels.Count-1})
            {
                int first=start+row*(segments+1);
                int centre=v.Count;v.Add(new Vector3(x,levels[row].x,side*(levels[row].y+BaseRadius(levels[row].x))*.5f));
                for(int k=0;k<=segments;k++)
                {
                    int a=first+k,b=first+(k+1)%(segments+1);
                    Vector3 n=Vector3.Cross(v[a]-v[centre],v[b]-v[centre]);
                    if(n.y*(row==0?-1:1)>0)t.AddRange(new[]{centre,a,b});else t.AddRange(new[]{centre,b,a});
                }
            }
        }
        var outline=new List<Vector2>();
        for(int k=0;k<=52;k++)outline.Add(new Vector2(-levels[k].y,levels[k].x));
        for(int k=51;k>=0;k--)outline.Add(new Vector2(levels[k].y,levels[k].x));
        for(int k=0;k<outline.Count-1;k++)
        {
            var a=outline[k];var b=outline[k+1];
            float sa=Mathf.Sqrt(BaseRadius(a.y)*BaseRadius(a.y)-a.x*a.x),sb=Mathf.Sqrt(BaseRadius(b.y)*BaseRadius(b.y)-b.x*b.x);
            var normal=new Vector3(0,-Mathf.Max(0,(a.y+b.y)*.5f-spring),-(a.x+b.x)*.5f);
            StoneQuad(v,t,new Vector3(x-sa,a.y,a.x),new Vector3(x+sa,a.y,a.x),new Vector3(x+sb,b.y,b.x),new Vector3(x-sb,b.y,b.x),normal);
        }
        MeshObject("Flared cylindrical column base "+x,v,t,stone,true);
    }
}
