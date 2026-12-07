using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Native story/combat bodies are extremely dense. Keep the original near the
// player, and use authored, bone-compatible derivatives at gameplay distances.
// Separate face renderers, transforms, poses and colliders are untouched.
[DefaultExecutionOrder(4950)]
public sealed class Chapter3ActorDetail : MonoBehaviour
{
    sealed class Binding
    {
        public SkinnedMeshRenderer skin;
        public MeshFilter filter;
        public Mesh original,distant;
        public bool far;
        public int id;
        float[] weights;
        public Mesh Current=>skin?skin.sharedMesh:filter?filter.sharedMesh:null;
        public void Set(Mesh mesh)
        {
            if(filter){filter.sharedMesh=mesh;return;}
            Bounds bounds=skin.localBounds;
            if(weights==null)weights=new float[skin.sharedMesh.blendShapeCount];
            for(int i=0;i<weights.Length;i++)weights[i]=skin.GetBlendShapeWeight(i);
            skin.sharedMesh=mesh;skin.localBounds=bounds;for(int i=0;i<weights.Length;i++)skin.SetBlendShapeWeight(i,weights[i]);
        }
    }
    readonly List<Binding> bindings=new List<Binding>();
    readonly HashSet<int> known=new HashSet<int>();
    Chapter3Flow flow;
    Chapter3CrowdDetailCatalog catalog;
    float nextDistanceCheck;
    public int BindingCount=>bindings.Count;
    public int DistantCount {get{int n=0;foreach(var b in bindings)if(b.far)n++;return n;}}
    public static IEnumerator LoadForChapter(Chapter3Flow flow)
    {
        if (flow.GetComponent<Chapter3ActorDetail>()) yield break;
        var request = Resources.LoadAsync<Chapter3CrowdDetailCatalog>("Chapter3/ActorDetailCatalog");
        yield return request;
        var data = request.asset as Chapter3CrowdDetailCatalog;
        if (!data || !data.automatic) yield break;
        var detail = flow.gameObject.AddComponent<Chapter3ActorDetail>();
        detail.flow = flow;
        detail.catalog = data;
        detail.Discover();
    }
    void OnEnable()
    {
        Chapter2Actor.RigReady+=Register;
        if(flow&&catalog)Discover();
    }
    void LateUpdate()
    {
        if(!flow||!flow.player||!catalog)return;
        if(Time.unscaledTime<nextDistanceCheck)return;
        nextDistanceCheck=Time.unscaledTime+.09f;
        Vector3 eye=flow.player.view.transform.position;
        bool inAction=flow.combat && flow.combat.Fighting;
        for(int i=bindings.Count-1;i>=0;i--)
        {
            var b=bindings[i];
            if(!b.skin&&!b.filter){known.Remove(b.id);bindings.RemoveAt(i);continue;}
            if(b.Current!=b.original&&b.Current!=b.distant)continue;
            float limit=b.far?catalog.leaveDistance:catalog.enterDistance;
            if(inAction)limit=Mathf.Min(limit,b.far?1.7f:2.4f);
            var owner=b.skin?b.skin.transform:b.filter.transform;
            if(!owner.gameObject.activeInHierarchy)continue;
            Vector3 centre=b.skin?b.skin.bounds.center:owner.position;
            bool far=(centre-eye).sqrMagnitude>limit*limit;
            if(far==b.far)continue;
            // localBounds and the bone array belong to the pose system.
            b.Set(far?b.distant:b.original);b.far=far;
        }
    }
    void Discover()
    {
        foreach(var root in flow.gameObject.scene.GetRootGameObjects())
            foreach(var actor in root.GetComponentsInChildren<Chapter2Actor>(true))
                if(actor.Rig)Register(actor);
    }
    void Register(Chapter2Actor actor)
    {
        if(!catalog || !flow || actor.gameObject.scene!=flow.gameObject.scene)return;
        // Existing background LOD owns spectators and runners.
        if(actor.GetComponentInParent<Chapter3SchoolAmbient>(true))return;
        nextDistanceCheck=0;
        foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if(known.Contains(skin.GetInstanceID()))continue;
            Mesh source=skin.sharedMesh,posed=null;
            if(actor.Rig&&actor.Rig.TryGetGripMeshes(skin,out var authored,out var grip)){source=authored;posed=grip;}
            foreach(var e in catalog.entries)
                if(e.source==source&&e.sourceBones==skin.bones.Length)
                {
                    Mesh distant=posed?e.posedDistant:e.distant;
                    if(!distant||skin.sharedMesh!=(posed?posed:source)||distant.blendShapeCount!=skin.sharedMesh.blendShapeCount)continue;
                    bindings.Add(new Binding{skin=skin,original=skin.sharedMesh,distant=distant,id=skin.GetInstanceID()});known.Add(skin.GetInstanceID());break;
                }
        }
        var rifle=actor.GetComponent<Chapter2Rifle>();
        if(rifle&&rifle.weapon)foreach(var filter in rifle.weapon.GetComponentsInChildren<MeshFilter>(true))
        {
            if(known.Contains(filter.GetInstanceID()))continue;
            foreach(var e in catalog.entries)if(e.source==filter.sharedMesh&&e.sourceBones==0&&e.distant)
            {bindings.Add(new Binding{filter=filter,original=e.source,distant=e.distant,id=filter.GetInstanceID()});known.Add(filter.GetInstanceID());break;}
        }
    }
    void OnDisable()
    {
        Chapter2Actor.RigReady-=Register;
        foreach(var b in bindings){if((b.skin||b.filter)&&b.Current==b.distant)b.Set(b.original);b.far=false;}
        nextDistanceCheck=0;
    }
}
