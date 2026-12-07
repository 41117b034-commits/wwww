using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Native story/combat bodies are extremely dense. Keep the original near the
// player, and use authored, bone-compatible derivatives beyond five metres.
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
        public Mesh Current=>skin?skin.sharedMesh:filter?filter.sharedMesh:null;
        public void Set(Mesh mesh)
        {
            if(filter){filter.sharedMesh=mesh;return;}
            Bounds bounds=skin.localBounds;
            var weights=new float[skin.sharedMesh.blendShapeCount];for(int i=0;i<weights.Length;i++)weights[i]=skin.GetBlendShapeWeight(i);
            skin.sharedMesh=mesh;skin.localBounds=bounds;for(int i=0;i<weights.Length;i++)skin.SetBlendShapeWeight(i,weights[i]);
        }
    }
    readonly List<Binding> bindings=new List<Binding>();
    readonly HashSet<int> known=new HashSet<int>();
    Chapter3Flow flow;
    Chapter3CrowdDetailCatalog catalog;
    string region;
    float nextDiscovery,discoveryUntil,nextDistanceCheck;
    int battleStage=-1, battleStep=-1, rescueStage=-1;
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
    }
    void LateUpdate()
    {
        if(!flow||!flow.player||!catalog)return;
        var battle=flow.school?flow.school.Battle:null;
        int stage=battle?(int)battle.CurrentStage:-1, step=battle?battle.Step:-1;
        int rescue=battle&&battle.Rescue?(int)battle.Rescue.CurrentStage:-1;
        if(region!=flow.Region || battleStage!=stage || battleStep!=step || rescueStage!=rescue)
        {
            region=flow.Region; battleStage=stage; battleStep=step; rescueStage=rescue;
            nextDiscovery=nextDistanceCheck=0; discoveryUntil=Time.unscaledTime+4;
        }
        if(Time.unscaledTime<nextDistanceCheck)return;
        nextDistanceCheck=Time.unscaledTime+.09f;
        if(Time.unscaledTime>=nextDiscovery&&Time.unscaledTime<=discoveryUntil){Discover();nextDiscovery=Time.unscaledTime+1;}
        Vector3 eye=flow.player.view.transform.position;
        foreach(var b in bindings)
        {
            if(!b.skin&&!b.filter)continue;
            if(b.Current!=b.original&&b.Current!=b.distant)continue;
            float limit=b.far?catalog.leaveDistance:catalog.enterDistance;
            var owner=b.skin?b.skin.transform:b.filter.transform;
            Vector3 centre=b.skin?b.skin.bounds.center:owner.position;
            bool far=owner.gameObject.activeInHierarchy&&(centre-eye).sqrMagnitude>limit*limit;
            if(far==b.far)continue;
            // localBounds and the bone array belong to the pose system.
            b.Set(far?b.distant:b.original);b.far=far;
        }
    }
    void Discover()
    {
        for(int i=bindings.Count-1;i>=0;i--)if(!bindings[i].skin&&!bindings[i].filter){known.Remove(bindings[i].id);bindings.RemoveAt(i);}
        foreach(var root in flow.gameObject.scene.GetRootGameObjects())
        foreach(var actor in root.GetComponentsInChildren<Chapter2Actor>(true))
        {
            if(!actor.isActiveAndEnabled||!actor.Rig)continue;
            // Existing background LOD owns spectators and runners.
            if(actor.GetComponentInParent<Chapter3SchoolAmbient>())continue;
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
    }
    void OnDisable()
    {
        foreach(var b in bindings){if((b.skin||b.filter)&&b.Current==b.distant)b.Set(b.original);b.far=false;}
        region=null;
    }
}
