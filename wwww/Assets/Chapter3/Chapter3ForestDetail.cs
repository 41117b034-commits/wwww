using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The original bark and leaf meshes are shared by the visible forest. Use the same
// material slots and UVs at distance and keep all interaction colliders on the original trunks.
public sealed class Chapter3ForestDetail : MonoBehaviour
{
    struct Tree
    {
        public MeshFilter filter;
        public Mesh original;
        public Renderer renderer;
        public ShadowCastingMode shadows;
    }
    struct TextureDetail
    {
        public int aniso;
        public float bias;
    }
    readonly List<Tree> trees = new List<Tree>();
    readonly List<(GameObject obj,int layer)> understory = new List<(GameObject,int)>();
    readonly Dictionary<Texture,TextureDetail> textures = new Dictionary<Texture,TextureDetail>();
    Mesh distant;
    Camera view;
    float[] savedCull;
    float nextCheck;

    void OnEnable()
    {
        var flow=GetComponent<Chapter3Flow>();
        if(!flow || !flow.player || !flow.player.view)return;
        view=flow.player.view;
        distant=Resources.Load<Mesh>("Chapter3/CombatCover/WalnutDistant");
        int layer=LayerMask.NameToLayer("Chapter3Understory");
        if(layer>=0)
        {
            savedCull=view.layerCullDistances;
            var distances=(float[])savedCull.Clone();
            distances[layer]=36f;
            view.layerCullDistances=distances;
        }
        foreach(var root in gameObject.scene.GetRootGameObjects())
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!filter.sharedMesh || !filter.TryGetComponent<Renderer>(out var renderer))continue;
            if(distant && filter.sharedMesh.name=="BlackWalnutTree_Spring")
            {
                trees.Add(new Tree{filter=filter,original=filter.sharedMesh,renderer=renderer,shadows=renderer.shadowCastingMode});
                ImproveSampling(renderer);
            }
            else if(layer>=0 && IsFern(filter.transform))
            {
                understory.Add((filter.gameObject,filter.gameObject.layer));
                filter.gameObject.layer=layer;
            }
            else if(filter.name=="山路地面" || filter.name=="交戰山谷地形" || filter.name=="駐在所連續路面" ||
                    filter.name=="連續緩坡與林路" || filter.name=="彎道內側林坡" || filter.name=="Station mountain ground")
                ImproveSampling(renderer);
        }
    }
    static bool IsFern(Transform part)
    {
        for(var t=part;t;t=t.parent)
            if(t.name.Contains("蕨草") || t.name.Contains("蕨叢"))return true;
        return false;
    }
    void ImproveSampling(Renderer renderer)
    {
        foreach(var material in renderer.sharedMaterials)
        {
            if(!material)continue;
            var texture=material.mainTexture;
            if(!texture || texture.mipmapCount<2 || textures.ContainsKey(texture))continue;
            textures.Add(texture,new TextureDetail{aniso=texture.anisoLevel,bias=texture.mipMapBias});
            texture.anisoLevel=Mathf.Max(8,texture.anisoLevel);
            texture.mipMapBias=Mathf.Min(-.30f,texture.mipMapBias);
        }
    }
    void LateUpdate()
    {
        if(!view || Time.unscaledTime<nextCheck)return;
        nextCheck=Time.unscaledTime+.18f;
        Vector3 eye=view.transform.position;
        foreach(var tree in trees)
        {
            if(!tree.filter || !tree.filter.gameObject.activeInHierarchy)continue;
            bool far=tree.filter.sharedMesh==distant;
            // Hysteresis keeps leaves stable when the player hovers near the transition.
            float limit=far?19f:24f;
            bool next=(tree.filter.transform.position-eye).sqrMagnitude>limit*limit;
            if(next==far)continue;
            tree.filter.sharedMesh=next?distant:tree.original;
            tree.renderer.shadowCastingMode=next?ShadowCastingMode.Off:tree.shadows;
        }
    }
    void OnDisable()
    {
        foreach(var tree in trees)if(tree.filter){tree.filter.sharedMesh=tree.original;tree.renderer.shadowCastingMode=tree.shadows;}
        foreach(var entry in understory)if(entry.obj)entry.obj.layer=entry.layer;
        foreach(var pair in textures)if(pair.Key){pair.Key.anisoLevel=pair.Value.aniso;pair.Key.mipMapBias=pair.Value.bias;}
        if(view && savedCull!=null)view.layerCullDistances=savedCull;
        trees.Clear();understory.Clear();textures.Clear();nextCheck=0;
    }
}
