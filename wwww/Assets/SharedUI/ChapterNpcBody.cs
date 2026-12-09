using UnityEngine;

// A solid body for characters animated through their skeleton rather than
// a movement controller. Its long axis follows the torso when they lean or fall.
[DefaultExecutionOrder(6500)]
public sealed class ChapterNpcBody : MonoBehaviour
{
    internal const float RadiusFraction = .145f;
    Transform actor, hips, head;
    float stature;
    CapsuleCollider capsule;

    public static void Ensure(Transform actor, Animator animator, float height)
    {
        if (!actor || !animator || height <= 0f || actor.GetComponentInParent<CharacterController>()
            || actor.GetComponentInChildren<ChapterNpcBody>(true)) return;
        foreach (var existing in actor.GetComponents<CapsuleCollider>())
            if (existing.enabled && !existing.isTrigger) return;

        var obj = new GameObject("NPC body");
        obj.layer = 2; // CharacterControllers collide, while default ground and interaction rays pass through.
        obj.transform.SetParent(animator.transform, false);
        var body = obj.AddComponent<ChapterNpcBody>();
        body.actor = actor;
        body.stature = height;
        body.hips = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Hips, "Hips", "Pelvis", "Hip");
        body.head = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Head, "Head");
        body.capsule = obj.AddComponent<CapsuleCollider>();
        body.Fit();
    }

    void LateUpdate() => Fit();

    void Fit()
    {
        Vector3 axis = head && hips ? (head.position - hips.position).normalized : Vector3.up;
        if (axis.sqrMagnitude < .5f) axis = Vector3.up;
        Vector3 top = head ? head.position + axis * (.09f * stature) : actor.position + axis * stature;
        Vector3 bottom = hips ? hips.position - axis * (.42f * stature) : actor.position;
        transform.SetPositionAndRotation((top + bottom) * .5f, Quaternion.FromToRotation(Vector3.up, axis));
        Vector3 scale = transform.lossyScale;
        float radialScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float radius = RadiusFraction * stature / Mathf.Max(.001f, radialScale);
        float height = Vector3.Distance(top, bottom) / Mathf.Max(.001f, Mathf.Abs(scale.y));
        if (!Mathf.Approximately(capsule.radius, radius)) capsule.radius = radius;
        if (!Mathf.Approximately(capsule.height, height)) capsule.height = height;
    }
}
