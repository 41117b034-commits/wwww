using UnityEngine;
using UnityEngine.XR;

// The courtyard was authored in larger units. The tracked camera and both
// controllers are children of this space, beneath the player movement root.
[DefaultExecutionOrder(-150)]
public sealed class Chapter1PlayerScale : MonoBehaviour
{
    // Same adult and child rigs in the courtyard and the metre-scale forest.
    public const float UnitsPerMetre = 6.1f;
    // Head joint to midpoint of the ankles in the forest cast's standing bind poses.
    internal const float AdultStature = 1.89f, ChildStature = 1.399f, OfficerStature = 1.826f;

    // The bind pose gives a standing measurement even when the current idle
    // or dance pose bends the knees. Renderer bounds also include clothes.
    internal static bool TryGetStandingHeight(Animator animator, out float height)
    {
        height = 0f;
        if (!animator) return false;
        Transform head = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Head, "Head");
        Transform left = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftFoot, "L_Foot", "LeftFoot");
        Transform right = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightFoot, "R_Foot", "RightFoot");
        if (!head || !left || !right) return false;
        foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = skin.sharedMesh;
            if (!mesh) continue;
            var bones = skin.bones;
            int h = System.Array.IndexOf(bones, head), l = System.Array.IndexOf(bones, left), r = System.Array.IndexOf(bones, right);
            if (h < 0 || l < 0 || r < 0 || mesh.bindposeCount <= Mathf.Max(h, Mathf.Max(l, r))) continue;
            var rest = mesh.bindposes;
            Vector3 ankle = ((Vector3)rest[l].inverse.GetColumn(3) + (Vector3)rest[r].inverse.GetColumn(3)) * .5f;
            height = skin.transform.TransformVector((Vector3)rest[h].inverse.GetColumn(3) - ankle).magnitude;
            if (height > .05f) return true;
        }
        return false;
    }
    XRInputSubsystem tracking;
    TrackingOriginModeFlags origin;
    bool calibrated;

    void Awake()
    {
        transform.localScale = Vector3.one * UnitsPerMetre;
        var player = GetComponentInParent<PCPlayerController>();
        player.walkSpeed = player.vrMoveSpeed = Chapter2Player.WalkSpeed * UnitsPerMetre;
    }

    void OnEnable()
    {
        SetLift(Chapter2Player.StandingEyeHeight);
        UpdateTracking();
        Application.onBeforeRender += UpdateTracking;
    }

    void Update() => UpdateTracking();

    void UpdateTracking()
    {
        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        var current = head.isValid ? head.subsystem : null;
        if (tracking != current)
        {
            if (tracking != null) tracking.trackingOriginUpdated -= ResetReference;
            tracking = current;
            if (tracking != null) tracking.trackingOriginUpdated += ResetReference;
            ResetReference(current);
            if (current == null) SetLift(Chapter2Player.StandingEyeHeight);
        }
        if (!head.isValid) return;
        var mode = tracking?.GetTrackingOriginMode() ?? TrackingOriginModeFlags.Unknown;
        if (calibrated && mode == origin) return;
        if ((head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked)
            || (head.TryGetFeatureValue(CommonUsages.trackingState, out var state) && (state & InputTrackingState.Position) == 0)
            || !head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position)
            || !Chapter2Player.TryGetOriginLift(mode, position.y, out float lift)) return;
        origin = mode;
        calibrated = true;
        SetLift(lift + Chapter2Player.TrackingClearance + Chapter2Player.DefaultVRHeightOffset);
    }

    void SetLift(float metres) => transform.localPosition = Vector3.up * (metres * UnitsPerMetre);
    void ResetReference(XRInputSubsystem _) => calibrated = false;

    void OnDisable()
    {
        Application.onBeforeRender -= UpdateTracking;
        if (tracking != null) tracking.trackingOriginUpdated -= ResetReference;
        tracking = null;
        calibrated = false;
    }
}
