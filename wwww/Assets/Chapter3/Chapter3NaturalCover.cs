using System.Collections.Generic;
using UnityEngine;

// Reuses the project's walnut geometry/materials. Only its solid bark submesh
// blocks movement and bullets; transparent leaf cards never become cover.
public static class Chapter3NaturalCover
{
    static Mesh visibleMesh,barkMesh;
    static Material[] materials;
    public static Transform Tree(Transform parent,Vector3 position,int index)
    {
        if(!PrepareMesh())return null;
        var root=new GameObject("山路林木掩體 "+index,typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider)).transform;
        root.SetParent(parent,false);root.SetPositionAndRotation(position-Vector3.up*.025f,Quaternion.Euler(0,31+index*137.5f,0));
        // Vary the size of each instance around the calibrated tree.
        float[] scales={1.03f,.94f,1.09f,.86f,.80f,.98f};
        root.localScale=Vector3.one*scales[index%scales.Length];
        root.GetComponent<MeshFilter>().sharedMesh=visibleMesh;
        root.GetComponent<MeshRenderer>().sharedMaterials=materials;
        var collider=root.GetComponent<MeshCollider>();collider.sharedMesh=barkMesh;collider.convex=false;
        return root;
    }
    static bool PrepareMesh()
    {
        if(visibleMesh&&barkMesh)return true;
        var model=Resources.Load<GameObject>("Chapter3/CombatCover/BlackWalnutCover");
        if(!model){Debug.LogError("Missing Chapter 3 walnut cover model.");return false;}
        MeshFilter filter=null;MeshRenderer renderer=null;int bark=-1;
        foreach(var candidate in model.GetComponentsInChildren<MeshFilter>(true))
        {
            var r=candidate.GetComponent<MeshRenderer>();if(!r||!candidate.sharedMesh)continue;
            var mats=r.sharedMaterials;
            for(int i=0;i<mats.Length&&i<candidate.sharedMesh.subMeshCount;i++)
                if(mats[i]&&mats[i].name.ToLowerInvariant().Contains("bark"))
                {filter=candidate;renderer=r;bark=i;break;}
            if(filter)break;
        }
        if(!filter||!filter.sharedMesh.isReadable)
        {Debug.LogError("Chapter 3 walnut cover needs its readable bark submesh.");return false;}
        var source=filter.sharedMesh;var vertices=source.vertices;var triangles=source.GetTriangles(bark);
        var matrix=filter.transform.localToWorldMatrix;
        float lowest=float.PositiveInfinity,highest=float.NegativeInfinity;
        for(int i=0;i<vertices.Length;i++){vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);highest=Mathf.Max(highest,vertices[i].y);}
        foreach(int i in triangles)lowest=Mathf.Min(lowest,vertices[i].y);
        float scale=14f/Mathf.Max(.01f,highest-lowest);
        for(int i=0;i<vertices.Length;i++)vertices[i]=new Vector3(vertices[i].x*scale,(vertices[i].y-lowest)*scale,vertices[i].z*scale);

        // Measure the actual trunk at chest height, including long triangle
        // edges that have no vertex at that height. Preserve its bark/root shape.
        var section=new List<Vector3>();const float chest=1.3f;
        for(int i=0;i<triangles.Length;i+=3)
            for(int edge=0;edge<3;edge++)
            {
                Vector3 a=vertices[triangles[i+edge]],b=vertices[triangles[i+(edge+1)%3]];
                if((a.y-chest)*(b.y-chest)>0||Mathf.Abs(b.y-a.y)<.00001f)continue;
                section.Add(Vector3.Lerp(a,b,(chest-a.y)/(b.y-a.y)));
            }
        if(section.Count<3){Debug.LogError("Could not measure the walnut cover trunk.");return false;}
        Bounds cross=new Bounds(section[0],Vector3.zero);foreach(var point in section)cross.Encapsulate(point);
        Vector3 center=new Vector3(cross.center.x,0,cross.center.z);
        for(int i=0;i<vertices.Length;i++)
        {
            // Keep the planted trunk and its existing contact surface. Taper the upper branches to the forest scale.
            const float trunkHeight=2.5f;
            Vector3 point=vertices[i]-center;
            if(point.y>trunkHeight)
            {
                float crown=Mathf.SmoothStep(1f,Chapter3SceneScale.TreeHeight/14f,Mathf.InverseLerp(trunkHeight,6f,point.y));
                point.x*=crown;point.z*=crown;
                point.y=trunkHeight+(point.y-trunkHeight)*(Chapter3SceneScale.TreeHeight-trunkHeight)/(14f-trunkHeight);
            }
            vertices[i]=point;
        }
        visibleMesh=Object.Instantiate(source);visibleMesh.name="Chapter3 walnut cover visible";
        visibleMesh.vertices=vertices;visibleMesh.RecalculateNormals();visibleMesh.RecalculateBounds();
        // Keep unused leaf vertices out of the collider as well as its index
        // list. Otherwise its broadphase bounds still span the whole crown.
        var barkVertices=new List<Vector3>();var barkIndices=new int[triangles.Length];
        var remap=new Dictionary<int,int>();
        for(int i=0;i<triangles.Length;i++)
        {
            int original=triangles[i];
            if(!remap.TryGetValue(original,out int compact))
            {compact=barkVertices.Count;remap.Add(original,compact);barkVertices.Add(vertices[original]);}
            barkIndices[i]=compact;
        }
        barkMesh=new Mesh{name="Chapter3 walnut cover solid bark",indexFormat=source.indexFormat};
        barkMesh.SetVertices(barkVertices);barkMesh.triangles=barkIndices;barkMesh.RecalculateBounds();
        materials=renderer.sharedMaterials;return true;
    }
}
