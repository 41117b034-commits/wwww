using System.Collections.Generic;
using UnityEngine;

// Join the existing regions once, before either is shown. The player never
// moves as part of the station-to-combat handoff. Distances are game staging.
public sealed class Chapter3StationLink : MonoBehaviour
{
    public static readonly Vector3 Origin=new Vector3(-22,0,-101);
    readonly List<Mesh> meshes=new List<Mesh>();
    AnimationCurve stationSeam;
    Chapter3Flow flow;
    public void Build(Chapter3Flow owner)
    {
        flow=owner;var station=flow.station;var root=flow.stationRegion.transform;
        root.position=Origin;
        for(int i=0;i<station.approachPath.Length;i++)station.approachPath[i]+=Origin;
        var local=new[]{new Vector3(0,0,-1.5f),new Vector3(5.5f,0,-3),new Vector3(8.5f,0,-1),
            new Vector3(8.5f,0,3),new Vector3(13,0,3),new Vector3(18,0,6),new Vector3(22,0,10)};
        station.departurePath=new Vector3[local.Length];
        for(int i=0;i<local.Length;i++)station.departurePath[i]=Origin+local[i];
        AlignRoadSign(root,station.departurePath);
        var roadSlabs=new List<BoxCollider>();
        MeshFilter surface=null;
        Material road=null;
        foreach(var t in root.GetComponentsInChildren<Transform>(true))
        {
            if(t.name.StartsWith("前往霧社的土路 "))
            {road=t.GetComponent<Renderer>().sharedMaterial;t.gameObject.SetActive(false);}
            if(t.name=="庭院可行走地面")
            {
                roadSlabs.Add(t.GetComponent<BoxCollider>());
                t.GetComponent<Renderer>().enabled=false;
            }
            if(t.name=="駐在所連續路面")surface=t.GetComponent<MeshFilter>();
            // Remove the old path's far scenery, and stones inside the new
            // physical connector. Keep the courtyard and building intact.
            // This side of the old station hillside is cut away below. Its
            // ferns must leave with the trees: the continuous combat handoff
            // keeps the station visible, exposing plants at the old hill height.
            if((t.name.StartsWith("駐在所林木 ")||t.name.StartsWith("路側蕨草 "))&&t.position.z>-93)t.gameObject.SetActive(false);
            // The shorter connector crosses this old roadside trunk.
            // Move the existing tree, including its colliders, onto the verge.
            if(t.name=="駐在所林木 83")t.position+=new Vector3(3,0,-3);
            if(t.name=="庭院石緣"&&t.position.x>-10&&t.position.z>-101)t.gameObject.SetActive(false);
            if(t.name=="Station mountain ground")
            {
                var filter=t.GetComponent<MeshFilter>();Trim(filter,-93,false);
                var heights=new SortedDictionary<float,float>();
                foreach(var v in filter.sharedMesh.vertices)
                {var point=t.TransformPoint(v);if(Mathf.Abs(point.z+93)<.005f)heights[point.x]=point.y;}
                stationSeam=new AnimationCurve();foreach(var pair in heights)stationSeam.AddKey(pair.Key,pair.Value);
                for(int key=0;key<stationSeam.length;key++)stationSeam.SmoothTangents(key,0);
            }
        }
        for(int i=1;i<local.Length;i++)roadSlabs.Add(Road(root,station.departurePath[i-1],station.departurePath[i],i));
        var mountainRoad=System.Array.Find(flow.combatRegion.GetComponentsInChildren<BoxCollider>(true),c=>c.name=="山路地面");
        // The authored regions overlap before play. Once positioned, the roads share one world-space surface plan.
        if(mountainRoad && flow.mountainTrail)
            mountainRoad.GetComponent<Renderer>().sharedMaterial=flow.mountainTrail;
        roadSlabs.Add(Road(root,station.departurePath[local.Length-1],flow.combat.WorldPoint(new Vector3(0,0,-8)),local.Length));
        if(!surface)
        {
            var go=new GameObject("駐在所連續路面",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root,false);surface=go.GetComponent<MeshFilter>();go.GetComponent<MeshRenderer>().sharedMaterial=road;
        }
        var joined=new Mesh{name="Station courtyard and connecting road"};
        Chapter3StationSurface.Build(joined,surface.transform,roadSlabs,mountainRoad);
        surface.sharedMesh=joined;meshes.Add(joined);
        var surfaceRenderer=surface.GetComponent<MeshRenderer>();
        var trailMaterial=mountainRoad && mountainRoad.TryGetComponent<Renderer>(out var trailRenderer) ? trailRenderer.sharedMaterial : road;
        surfaceRenderer.sharedMaterials=new[]{trailMaterial,trailMaterial};
        foreach(var t in flow.combatRegion.GetComponentsInChildren<Transform>(true))
        {
            if(t.name=="交戰山谷地形"||t.name=="山路地面")Trim(t.GetComponent<MeshFilter>(),-93,true);
            if(t.name.StartsWith("交戰道路林木 ")&&t.position.z<-92)t.gameObject.SetActive(false);
            else if(t.name.StartsWith("交戰道路林木 ")||t.name.StartsWith("交戰道路蕨草 "))
            {var point=t.position;point.y=JoinedValleyHeight(point);t.position=point;}
        }
    }
    static void AlignRoadSign(Transform root,Vector3[] route)
    {
        foreach(var sign in root.GetComponentsInChildren<Transform>(true))
        {
            if(sign.name!="往霧社的路標")continue;
            Vector3 nearest=sign.position,direction=Vector3.right;float best=float.MaxValue;
            for(int i=1;i<route.Length;i++)
            {
                Vector3 delta=route[i]-route[i-1];
                float along=Mathf.Clamp01(Vector3.Dot(sign.position-route[i-1],delta)/delta.sqrMagnitude);
                Vector3 point=route[i-1]+delta*along;float distance=(point-sign.position).sqrMagnitude;
                if(distance>=best)continue;best=distance;nearest=point;direction=delta.normalized;
            }
            Vector3 side=Vector3.ProjectOnPlane(sign.position-nearest,Vector3.up).normalized;
            if(side.sqrMagnitude<.01f)side=Vector3.Cross(direction,Vector3.up);
            // The printed arrow is local +X. Point it along the actual new
            // road, and put the original post/collider outside the 4.2 m lane.
            sign.position=nearest+side*3.1f;
            sign.rotation=Quaternion.LookRotation(Vector3.Cross(direction,Vector3.up),Vector3.up);
        }
    }
    static BoxCollider Road(Transform parent,Vector3 a,Vector3 b,int index)
    {
        var go=new GameObject("前往霧社的土路 連接 "+index,typeof(BoxCollider));
        go.transform.SetParent(parent,true);go.transform.position=(a+b)*.5f+Vector3.down*.08f;
        go.transform.rotation=Quaternion.LookRotation(b-a);go.transform.localScale=new Vector3(4.2f,.15f,Vector3.Distance(a,b)+.12f);
        return go.GetComponent<BoxCollider>();
    }
    void Trim(MeshFilter filter,float seam,bool keepNorth)
    {
        if(!filter||!filter.sharedMesh||!filter.sharedMesh.isReadable)return;
        var original=filter.sharedMesh;var source=original.vertices;var uv=original.uv;
        var verts=new List<Vector3>();var tex=new List<Vector2>();var triangles=new List<int>();
        var indices=original.triangles;
        bool road=filter.name=="山路地面";
        for(int i=0;i<indices.Length;i+=3)
        {
            var polygon=new List<(Vector3 p,Vector2 uv)>();
            for(int j=0;j<3;j++){int n=indices[i+j];polygon.Add((filter.transform.TransformPoint(source[n]),uv.Length==source.Length?uv[n]:Vector2.zero));}
            bool roadTop=road && Vector3.Cross(polygon[1].p-polygon[0].p,polygon[2].p-polygon[0].p).y>0;
            var clipped=new List<(Vector3 p,Vector2 uv)>();
            for(int j=0;j<polygon.Count;j++)
            {
                var a=polygon[j];var b=polygon[(j+1)%polygon.Count];
                bool insideA=keepNorth?a.p.z>=seam:a.p.z<=seam,insideB=keepNorth?b.p.z>=seam:b.p.z<=seam;
                if(insideA)clipped.Add(a);
                if(insideA!=insideB){float t=(seam-a.p.z)/(b.p.z-a.p.z);clipped.Add((Vector3.Lerp(a.p,b.p,t),Vector2.Lerp(a.uv,b.uv,t)));}
            }
            int start=verts.Count;
            foreach(var v in clipped)
            {
                var point=v.p;
                if(keepNorth&&filter.name=="交戰山谷地形")point.y=JoinedValleyHeight(point);
                verts.Add(filter.transform.InverseTransformPoint(point));
                // Continue the courtyard's eight-metre dirt tiles along the 49 m road.
                Vector3 stationPoint=point-Origin;
                tex.Add(roadTop ? new Vector2(stationPoint.x,stationPoint.z)/8f : v.uv);
            }
            for(int n=1;n+1<clipped.Count;n++)triangles.AddRange(new[]{start,start+n,start+n+1});
        }
        var mesh=new Mesh{name=original.name+" continuous station join",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
        mesh.SetVertices(verts);mesh.SetUVs(0,tex);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);
        filter.sharedMesh=mesh;var collider=filter.GetComponent<MeshCollider>();if(collider)collider.sharedMesh=mesh;
    }
    float JoinedValleyHeight(Vector3 point)
    {
        if(stationSeam==null||stationSeam.length==0||point.z>=-65)return point.y;
        // The old north/south cut exposed the valley's 11 m western slope
        // directly behind the 5 m station roof. Match the courtyard edge,
        // then regain the original hillside gradually across 28 metres.
        float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-93,-65,point.z));
        return Mathf.Lerp(stationSeam.Evaluate(point.x),point.y,blend);
    }
    public void Preview()
    {
        flow.combatRegion.SetActive(true);flow.combat.PrepareScenery();flow.combat.Suspend();
        flow.combat.PreviewRoadPatrol();
        flow.combat.bawan.gameObject.SetActive(false);flow.combat.pihu.gameObject.SetActive(false);
        flow.Approach.Prepare();
        foreach(var light in flow.combatRegion.GetComponentsInChildren<Light>(true))light.enabled=false;
    }
    void OnDestroy(){foreach(var mesh in meshes)if(mesh)Destroy(mesh);}
}
