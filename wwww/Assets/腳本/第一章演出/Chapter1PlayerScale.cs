using UnityEngine;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputTrackingState = UnityEngine.XR.InputTrackingState;
using InputDevices = UnityEngine.XR.InputDevices;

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
    [SerializeField] Transform leftController, rightController;
    [SerializeField] Mesh bareHandMesh;
    [SerializeField] Material handSkin, sleeveFabric;
    MeshRenderer rightHand;
    Transform heldItem;

    // Palm and wrist centres in metres, measured on the two authored meshes.
    static readonly Vector3 ClosedPalm = new Vector3(.004f, .003f, -.057f);
    static readonly Vector3 CupPalm = new Vector3(.045f, .018f, -.045f);
    static Quaternion PalmRotation(bool cup)
    {
        Vector3 wrist = cup ? new Vector3(.064f, -.018f, -.146f) : new Vector3(.017f, -.008f, -.143f);
        return Quaternion.Inverse(Quaternion.LookRotation((cup ? CupPalm : ClosedPalm) - wrist, Vector3.up));
    }

    MeshRenderer MakeHand(Transform controller, bool left)
    {
        if (!controller || !bareHandMesh || !handSkin) return null;
        var hand = new GameObject(left ? "Tracked left palm" : "Tracked right palm", typeof(MeshFilter), typeof(MeshRenderer));
        hand.transform.SetParent(controller, false);
        Vector3 mirror = left ? new Vector3(-1f, 1f, 1f) : Vector3.one;
        Quaternion alignment = PalmRotation(false);
        if (left) alignment = new Quaternion(alignment.x, -alignment.y, -alignment.z, alignment.w);
        hand.transform.localScale = mirror;
        hand.transform.SetLocalPositionAndRotation(-(alignment * Vector3.Scale(ClosedPalm, mirror)), alignment);
        hand.GetComponent<MeshFilter>().sharedMesh = bareHandMesh;
        var skin = hand.GetComponent<MeshRenderer>();
        skin.sharedMaterial = handSkin;
        skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Chapter3RifleSleeve.AttachCuff(hand.transform, left, bareHandMesh, sleeveFabric);
        return skin;
    }

    internal void Hold(Transform item, Transform mesh, bool cup)
    {
        if (!rightController || (item == heldItem && item.parent == rightController)) return;
        heldItem = item;
        item.SetParent(rightController, false);
        item.localScale = Vector3.one;
        Quaternion align = PalmRotation(cup);
        Quaternion rotation = align * Quaternion.Inverse(mesh.localRotation);
        item.SetLocalPositionAndRotation(-(rotation * mesh.localPosition + align * (cup ? CupPalm : ClosedPalm)), rotation);
        if (rightHand) rightHand.gameObject.SetActive(false);
    }

    internal void Release(Transform item)
    {
        if (!item || item != heldItem) return;
        item.SetParent(null, true);
        heldItem = null;
        if (rightHand) rightHand.gameObject.SetActive(true);
    }

    internal bool HasHeadset => XRSettings.isDeviceActive || InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;

    readonly ChapterVRHandInput controllerInput = new ChapterVRHandInput();
    internal bool TriggerDown(XRNode node, bool held) => controllerInput.TriggerDown(node, held);
    bool LocalPose(XRNode node, bool aim, out Pose pose) => controllerInput.LocalPose(node, aim, out pose);

    internal bool TryRightPalm(out Vector3 position)
    {
        position = default;
        if (!rightController || !rightController.gameObject.activeInHierarchy) return false;
        position = rightController.position;
        return true;
    }

    internal bool TryPointer(XRNode node, out Ray ray, out Vector3 start)
    {
        ray = default;
        start = default;
        if (!LocalPose(node, false, out Pose grip) || !LocalPose(node, true, out Pose aim)) return false;
        ray = new Ray(transform.TransformPoint(aim.position), transform.rotation * aim.rotation * Vector3.forward);
        // The hardware aim can be in front of or above the physical controller.
        // Begin the visible line at the knuckles and end it at the actual aim hit.
        start = transform.TransformPoint(grip.position + grip.rotation * (Vector3.forward * .035f));
        return true;
    }

    void UpdateControllers()
    {
        bool headset = HasHeadset;
        bool focused = headset && UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused;
        UpdateController(leftController, XRNode.LeftHand, focused);
        UpdateController(rightController, XRNode.RightHand, focused);
        // Tracking controls each controller root, including its palm, cuff and held item.
        bool empty = !heldItem;
        if (rightHand && rightHand.gameObject.activeSelf != empty) rightHand.gameObject.SetActive(empty);
    }

    void UpdateController(Transform controller, XRNode node, bool focused)
    {
        if (!controller) return;
        Pose grip = default;
        bool tracked = focused && LocalPose(node, false, out grip);
        if (tracked) controller.SetLocalPositionAndRotation(grip.position, grip.rotation);
        if (controller.gameObject.activeSelf != tracked) controller.gameObject.SetActive(tracked);
    }

    [BeforeRenderOrder(100)]
    void SampleTrackedPlayer()
    {
        UpdateTracking();
        UpdateControllers();
    }

    XRInputSubsystem tracking;
    TrackingOriginModeFlags origin;
    bool calibrated;

    void Awake()
    {
        transform.localScale = Vector3.one * UnitsPerMetre;
        MakeHand(leftController, true);
        rightHand = MakeHand(rightController, false);
        var player = GetComponentInParent<PCPlayerController>();
        player.walkSpeed = player.vrMoveSpeed = Chapter2Player.WalkSpeed * UnitsPerMetre;
    }

    void OnEnable()
    {
        SetLift(Chapter2Player.StandingEyeHeight);
        SampleTrackedPlayer();
        Application.onBeforeRender += SampleTrackedPlayer;
    }

    void Update() => SampleTrackedPlayer();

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
        Application.onBeforeRender -= SampleTrackedPlayer;
        if (tracking != null) tracking.trackingOriginUpdated -= ResetReference;
        tracking = null;
        calibrated = false;
    }
}
