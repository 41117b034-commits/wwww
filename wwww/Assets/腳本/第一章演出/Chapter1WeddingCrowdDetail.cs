using System.Collections.Generic;
using UnityEngine;

// The body renderer, material slots and skeleton stay attached when changing detail.
// Only install on the wedding cast before any speech, costume or grip surfaces are added.
[DisallowMultipleComponent]
public sealed class Chapter1WeddingCrowdDetail : MonoBehaviour
{
    private struct Body
    {
        public SkinnedMeshRenderer renderer;
        public Mesh source, crowd;
    }

    private readonly List<Body> bodies = new List<Body>();
    private bool storyDetail, portrait;
    private SkinnedMeshRenderer cupHand;

    internal SkinnedMeshRenderer BeginCupGrip(Transform wrist, out Quaternion frame, out int shape)
    {
        frame = Quaternion.identity;
        shape = -1;
        foreach (var body in bodies)
        {
            shape = body.crowd.GetBlendShapeIndex("Wedding cup grip");
            if (shape < 0 || !Chapter1DanceHandShape.TryGet(body.source.name,
                System.Array.IndexOf(body.renderer.bones, wrist), out var palm)) continue;
            frame = palm.frame;
            cupHand = body.renderer;
            cupHand.sharedMesh = body.crowd;
            return cupHand;
        }
        return null;
    }

    internal void EndCupGrip()
    {
        cupHand = null;
        SetPortrait(portrait);
    }

    public static void Stage(Transform actor, Animator animator)
    {
        if (!actor || !animator || actor.TryGetComponent(out Chapter1WeddingCrowdDetail _)) return;
        var detail = actor.gameObject.AddComponent<Chapter1WeddingCrowdDetail>();
        foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh source = skin.sharedMesh;
            if (!source || source.vertexCount < 50000 || source.blendShapeCount != 0) continue;
            Mesh crowd = Resources.Load<Mesh>("WeddingCrowdMeshes/" + source.name);
            if (!crowd || !crowd.isReadable || crowd.vertexCount >= source.vertexCount ||
                crowd.subMeshCount != source.subMeshCount || crowd.bindposeCount != source.bindposeCount) continue;
            detail.bodies.Add(new Body { renderer = skin, source = source, crowd = crowd });
            skin.sharedMesh = crowd;
        }
    }

    public string SourceName(SkinnedMeshRenderer skin)
    {
        foreach (var body in bodies)
            if (skin == body.renderer && skin.sharedMesh == body.crowd) return body.source.name;
        return skin.sharedMesh.name;
    }

    public void SetPortrait(bool visible)
    {
        portrait = visible;
        bool high = visible || storyDetail;
        foreach (var body in bodies)
        {
            if (!body.renderer || body.renderer == cupHand) continue;
            // Another effect can own a temporary grip or clothing mesh.
            Mesh current = body.renderer.sharedMesh;
            if (current == body.crowd || current == body.source)
                body.renderer.sharedMesh = high ? body.source : body.crowd;
        }
    }

    public static void UseStoryDetail(Transform actor)
    {
        if (!actor || !actor.TryGetComponent(out Chapter1WeddingCrowdDetail detail)) return;
        detail.storyDetail = true;
        detail.SetPortrait(true);
    }
}
