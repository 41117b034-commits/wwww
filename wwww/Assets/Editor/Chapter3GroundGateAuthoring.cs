using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static class Chapter3GroundGateAuthoring
{
    public static Material TrailMaterial => AssetDatabase.LoadAssetAtPath<Material>("Assets/Chapter3/Environment/TrailSurfaces/Mountain trail.mat");
    public static Material ValleyPreview => AssetDatabase.LoadAssetAtPath<Material>("Assets/Chapter3/Environment/TrailSurfaces/Valley trail preview.mat");
    static Material StationPreview => AssetDatabase.LoadAssetAtPath<Material>("Assets/Chapter3/Environment/TrailSurfaces/Station trail preview.mat");
    const string MeshPath="Assets/Chapter3/Station/Continuous courtyard and road.asset";
    [MenuItem("Tools/Chapter 3/Fix Station Ground and Stone Collisions")]
    public static void Apply()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");
        var flow=Object.FindFirstObjectByType<Chapter3Flow>();
        if(!flow||flow.gameObject.scene.path!="Assets/Scenes/第三章.unity")throw new InvalidOperationException("Open the main Chapter 3 scene.");
        var root=flow.stationRegion.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="駐在所山坳與道路");
        var slabs=root.GetComponentsInChildren<BoxCollider>(true)
            .Where(c=>c.name=="庭院可行走地面"||c.name.StartsWith("前往霧社的土路 "))
            .OrderBy(c=>c.name=="庭院可行走地面"?0:1).ThenBy(c=>c.name,StringComparer.Ordinal).ToArray();
        foreach(var slab in slabs) slab.GetComponent<Renderer>().enabled=false;
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,MeshPath);}
        mesh.name="Single non-overlapping station surface";
        Chapter3StationSurface.Build(mesh,root,slabs);EditorUtility.SetDirty(mesh);
        var surface=root.Find("駐在所連續路面");if(!surface){surface=new GameObject("駐在所連續路面",typeof(MeshFilter),typeof(MeshRenderer)).transform;surface.SetParent(root,false);}
        surface.GetComponent<MeshFilter>().sharedMesh=mesh;
        flow.mountainTrail=TrailMaterial;
        var stationTrail = StationPreview;
        surface.GetComponent<MeshRenderer>().sharedMaterials=new[]{stationTrail,stationTrail};
        foreach(var stone in flow.stationRegion.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="庭院石緣"))
        {var collider=stone.GetComponent<BoxCollider>();if(!collider)collider=stone.gameObject.AddComponent<BoxCollider>();collider.enabled=true;collider.isTrigger=false;}
        // These decorative stones previously had no physics and intruded into
        // the leader's destination and Pihu's side of the same escort route.
        // Keep the solid stones on the verge rather than making actors pass through them.
        MoveStone(flow,new Vector3(13.868722f,.17f,3.2f),14.6f);
        MoveStone(flow,new Vector3(12.984826f,.17f,-.5f),12f);
        MoveStone(flow,new Vector3(13.741431f,.17f,-4.2f),12.2f);
        EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);EditorSceneManager.SaveScene(flow.gameObject.scene);AssetDatabase.SaveAssets();
    }
    static void MoveStone(Chapter3Flow flow,Vector3 original,float x)
    {
        var moved=new Vector3(x,original.y,original.z);
        var stone=flow.stationRegion.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="庭院石緣"&&
            (Vector3.Distance(t.position,original)<.025f||Vector3.Distance(t.position,moved)<.025f));
        stone.position=moved;
    }
}
