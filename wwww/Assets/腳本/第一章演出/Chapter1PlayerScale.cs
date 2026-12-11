using UnityEngine;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using UnityEngine.InputSystem.XR;
using UnityEngine.InputSystem.Controls;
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
    [SerializeField] Material handSkin;
    MeshRenderer leftHand, rightHand;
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
        if (rightHand) rightHand.enabled = false;
    }

    internal void Release(Transform item)
    {
        if (!item || item != heldItem) return;
        item.SetParent(null, true);
        heldItem = null;
        if (rightHand) rightHand.enabled = true;
    }

    internal bool HasHeadset => XRSettings.isDeviceActive || InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;

    // Use the actual interaction profile's grip for the palm and its aim for pointing.
    // These controls are updated by the Input System alongside the tracked camera.
    sealed class HandControls
    {
        public XRController device;
        public PoseControl grip, aim;
        public ButtonControl click;
        public AxisControl trigger;
        public bool sharedPoseState;
    }
    readonly HandControls leftInput = new HandControls(), rightInput = new HandControls();

    HandControls Controls(XRNode node)
    {
        var input = node == XRNode.LeftHand ? leftInput : rightInput;
        var device = node == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
        if (input.device != device)
        {
            input.device = device;
            input.grip = device?.TryGetChildControl<PoseControl>("devicePose");
            input.aim = device?.TryGetChildControl<PoseControl>("pointer");
            input.sharedPoseState = input.grip != null && input.aim != null
                && input.grip.position.stateBlock.byteOffset == input.aim.position.stateBlock.byteOffset
                && input.grip.rotation.stateBlock.byteOffset == input.aim.rotation.stateBlock.byteOffset;
            input.click = device?.TryGetChildControl<ButtonControl>("triggerPressed");
            input.trigger = device?.TryGetChildControl<AxisControl>("trigger");
        }
        return input;
    }

    internal bool TriggerDown(XRNode node, bool held)
    {
        var input = Controls(node);
        var legacy = InputDevices.GetDeviceAtXRNode(node);
        return (input.click != null && input.click.isPressed)
            || (input.trigger != null && input.trigger.ReadValue() >= (held ? .45f : .7f))
            || (legacy.TryGetFeatureValue(CommonUsages.triggerButton, out bool click) && click)
            || (legacy.TryGetFeatureValue(CommonUsages.trigger, out float pull) && pull >= (held ? .45f : .7f));
    }

    bool LocalPose(XRNode node, bool aim, out Pose pose)
    {
        var input = Controls(node);
        var device = input.device;
        var control = aim ? input.aim : input.grip;
        if (control == null)
            return ChapterVRMenuPointer.TryDevicePose(InputDevices.GetDeviceAtXRNode(node), aim, out pose);
        var sample = control.ReadValue();
        const InputTrackingState full = InputTrackingState.Position | InputTrackingState.Rotation;
        pose = new Pose(sample.position, sample.rotation);
        // Some OpenXR layouts expose the native true byte (1) as a normalized
        // button value of 1/255. Its default button press threshold reads false.
        if (!device.added || !device.enabled || control.isTracked.ReadValue() <= 0f || (sample.trackingState & full) != full) return false;
        // A controller layout can alias grip and aim to the same state block.
        // OpenXR still exposes the two native poses separately for each hand.
        if (input.sharedPoseState) return ChapterVRMenuPointer.TryDevicePose(InputDevices.GetDeviceAtXRNode(node), aim, out pose);
        return Quaternion.Dot(sample.rotation, sample.rotation) > .9f;
    }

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
        if (leftHand) leftHand.enabled = focused;
        if (rightHand) rightHand.enabled = focused && !heldItem;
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
        leftHand = MakeHand(leftController, true);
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
