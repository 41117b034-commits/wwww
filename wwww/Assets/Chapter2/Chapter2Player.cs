using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using System.Collections.Generic;
using CommonUsages = UnityEngine.XR.CommonUsages;

// Metre-scale player shared by keyboard/mouse and tracked XR devices.
public sealed class Chapter2Player : MonoBehaviour
{
    [Header("VR 視角高度")]
    [Tooltip("在原本VR視角上提高的公尺數；0.15為提高15公分，0為原高度。")]
    [Range(-.5f, .75f)] public float vrHeightOffset = .15f;
    [Header("VR 長按快捷鍵")]
    [Min(.3f)] public float nightSkipHoldSeconds = 1.2f;
    public Chapter2Exploration Exploration { get; set; }
    public bool LeftPrimaryPressed => Buttons.XPressed;
    public bool RightPrimaryPressed => Buttons.APressed;
    readonly VRButtonState buttonState = new VRButtonState();
    int buttonFrame = -1;
    public VRButtonState Buttons
    {
        get { SampleVRButtons(); return buttonState; }
    }
    public sealed class VRButtonState
    {
        public bool APressed { get; private set; }
        public bool BPressed { get; private set; }
        public bool XPressed { get; private set; }
        public bool YPressed { get; private set; }
        public bool AHeld { get; private set; }
        public bool BHeld { get; private set; }
        public bool XHeld { get; private set; }
        public bool YHeld { get; private set; }
        public bool SkipHeldLongEnough { get; private set; }
        float yStarted = -1;
        bool skipSent;
        internal void Sample(bool a, bool b, bool x, bool y, float holdSeconds)
        {
            APressed = a && !AHeld; BPressed = b && !BHeld; XPressed = x && !XHeld; YPressed = y && !YHeld;
            AHeld = a; BHeld = b; XHeld = x; YHeld = y; SkipHeldLongEnough = false;
            if (!y) { yStarted = -1; skipSent = false; return; }
            if (yStarted < 0) yStarted = Time.unscaledTime;
            if (!skipSent && Time.unscaledTime - yStarted >= Mathf.Max(.3f, holdSeconds))
            { SkipHeldLongEnough = true; skipSent = true; }
        }
        internal void Reset()
        {
            APressed = BPressed = XPressed = YPressed = false;
            AHeld = BHeld = XHeld = YHeld = SkipHeldLongEnough = false; yStarted = -1; skipSent = false;
        }
    }
    void SampleVRButtons()
    {
        if (buttonFrame == Time.frameCount) return;
        buttonFrame = Time.frameCount;
        var right = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var left = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        bool a = right.isValid && right.TryGetFeatureValue(CommonUsages.primaryButton, out bool av) && av;
        bool b = right.isValid && right.TryGetFeatureValue(CommonUsages.secondaryButton, out bool bv) && bv;
        bool x = left.isValid && left.TryGetFeatureValue(CommonUsages.primaryButton, out bool xv) && xv;
        bool y = left.isValid && left.TryGetFeatureValue(CommonUsages.secondaryButton, out bool yv) && yv;
        buttonState.Sample(a, b, x, y, nightSkipHoldSeconds);
    }
    // Local tracking-space pose: shared by the head and Chapter2Axe.TrackHands.
    public bool TryGetHandPose(XRNode handNode, out Pose pose)
    {
        pose = default;
        if (handNode != XRNode.LeftHand && handNode != XRNode.RightHand) return false;
        var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(handNode);
        if (!device.isValid) return false;
        if (device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) return false;
        if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p) ||
           !device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion r)) return false;
        pose = new Pose(p + Vector3.up * (.05f + vrHeightOffset), r);
        return true;
    }
    // Place the tracked viewer at a shot's horizontal location, while keeping its
    // measured eye height above a walkable surface and retaining head pitch/roll.
    public void WarpViewToGround(Vector3 position, Vector3 lookAt)
    {
        if (!view) return;
        if (!IsVR) { Warp(position, lookAt); return; }
        float groundY = transform.position.y;
        float highest = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(position + Vector3.up * 5f, Vector3.down, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<Chapter2Actor>()) continue;
            if (hit.normal.y < .65f) continue;
            if (hit.point.y > highest) { highest = hit.point.y; groundY = hit.point.y + .02f; }
        }
        Vector3 flatTarget = Vector3.ProjectOnPlane(lookAt - position, Vector3.up);
        Vector3 currentForward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
        if (flatTarget.sqrMagnitude > .0001f && currentForward.sqrMagnitude > .0001f)
        {
            float yaw = Vector3.SignedAngle(currentForward, flatTarget, Vector3.up);
            bool enabledBefore = motor && motor.enabled; if (enabledBefore) motor.enabled = false;
            transform.RotateAround(view.transform.position, Vector3.up, yaw);
            if (enabledBefore) motor.enabled = true;
        }
        Vector3 next = transform.position;
        next += Vector3.ProjectOnPlane(position - view.transform.position, Vector3.up); next.y = groundY;
        RestoreGroundPosition(next);
    }
    // One owner for head pose: this component, never implicit XR plus a pose driver.
    Camera ownedTrackingCamera;
    readonly List<Behaviour> pausedPoseDrivers = new List<Behaviour>();
    bool trackingUnavailable;
    void AcquireHeadTracking()
    {
        if (!view || ownedTrackingCamera == view) return;
        ReleaseHeadTracking();
        ownedTrackingCamera = view;
        foreach (var behaviour in view.GetComponents<Behaviour>())
        {
            if (!behaviour || !behaviour.enabled) continue;
            string type = behaviour.GetType().FullName;
            if (type == "UnityEngine.InputSystem.XR.TrackedPoseDriver" ||
                type == "UnityEngine.SpatialTracking.TrackedPoseDriver" ||
                type == "Valve.VR.SteamVR_Behaviour_Pose")
            {
                pausedPoseDrivers.Add(behaviour);
                behaviour.enabled = false;
            }
        }
        UnityEngine.XR.XRDevice.DisableAutoXRCameraTracking(ownedTrackingCamera, true);
        Debug.Log("[Chapter2 VR] Head tracking owner: Chapter2Player. Implicit camera tracking disabled; paused pose drivers: " + pausedPoseDrivers.Count, this);
    }
    void ReleaseHeadTracking()
    {
        if (ownedTrackingCamera)
            UnityEngine.XR.XRDevice.DisableAutoXRCameraTracking(ownedTrackingCamera, false);
        foreach (var behaviour in pausedPoseDrivers)
            if (behaviour) behaviour.enabled = true;
        pausedPoseDrivers.Clear();
        ownedTrackingCamera = null;
    }
    void OnEnable()
    {
        Application.onBeforeRender += RefreshHeadPoseBeforeRender;
    }
    void RefreshHeadPoseBeforeRender()
    {
        if (!view) return;
        var head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (!head.isValid) return;
        AcquireHeadTracking();
        bool valid = !(head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked);
        valid &= head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position);
        valid &= head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation);
        if (!valid)
        {
            if (!trackingUnavailable)
                Debug.LogWarning("[Chapter2 VR] Head pose unavailable; retaining last valid pose.", this);
            trackingUnavailable = true;
            return;
        }
        if (trackingUnavailable) Debug.Log("[Chapter2 VR] Head tracking recovered.", this);
        trackingUnavailable = false;
        view.transform.SetLocalPositionAndRotation(position + Vector3.up * (.05f + vrHeightOffset), rotation);
    }
    void OnDisable()
    {
        Application.onBeforeRender -= RefreshHeadPoseBeforeRender;
        ReleaseHeadTracking();
        trackingUnavailable = false;
        buttonState.Reset(); buttonFrame = -1;
        PrimaryPressed = SecondaryPressed = ActionPressed = HandRaised = false;
    }

    public Camera view;
    public bool canMove;
    public bool canLook = true;
    public float speed = 2.6f;
    [Header("VR 搖桿穩定")]
    [Range(.05f, .5f)] public float moveDeadzone = .2f;
    public static Vector2 FilterMoveAxis(Vector2 axis, float deadzone)
    {
        float magnitude = Mathf.Clamp01(axis.magnitude);
        deadzone = Mathf.Clamp(deadzone, .05f, .5f);
        if (magnitude <= deadzone) return Vector2.zero;
        return axis.normalized * ((magnitude - deadzone) / (1f - deadzone));
    }
    public Chapter2RouteGuide routeGuide;
    public Chapter2WorldBoundary worldBoundary;
    public bool IsVR { get; private set; }
    public bool PrimaryPressed { get; private set; }
    public bool SecondaryPressed { get; private set; }
    public bool ActionPressed { get; private set; }
    public bool HandRaised { get; private set; }
    CharacterController motor;
    float pitch, gravity, nextSnap;
    bool previousTrigger, previousPrimary, previousSecondary;
    bool conversationView;
    Vector3 beforeChatPosition, beforeChatViewPosition;
    Quaternion beforeChatRotation, beforeChatViewRotation;
    float beforeChatPitch;
    readonly List<UnityEngine.XR.InputDevice> devices = new List<UnityEngine.XR.InputDevice>();
    public static bool Key(KeyControlName k)
    {
        var b = Keyboard.current;
        if (b == null) return false;
        switch (k) { case KeyControlName.One: return b.digit1Key.wasPressedThisFrame; case KeyControlName.Two: return b.digit2Key.wasPressedThisFrame; case KeyControlName.E: return b.eKey.wasPressedThisFrame; case KeyControlName.P: return b.pKey.wasPressedThisFrame; default: return b.spaceKey.wasPressedThisFrame; }
    }
    public enum KeyControlName { One, Two, E, Space, P }
    void Awake() { motor = GetComponent<CharacterController>(); if (!view) view = GetComponentInChildren<Camera>(true); }
    void Start()
    {
        if (!worldBoundary) worldBoundary = GetComponent<Chapter2WorldBoundary>();
        if (!worldBoundary) worldBoundary = gameObject.AddComponent<Chapter2WorldBoundary>();
        worldBoundary.Initialize(this);
    }
    void Update()
    {
        UnityEngine.XR.InputDevices.GetDevicesAtXRNode(XRNode.Head, devices);
        IsVR = devices.Count > 0 && devices[0].isValid;
        if (IsVR) RefreshHeadPoseBeforeRender();
        SampleVRButtons();
        var right = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var left = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        right.TryGetFeatureValue(CommonUsages.triggerButton, out bool trigger);
        right.TryGetFeatureValue(CommonUsages.primaryButton, out bool primary);
        left.TryGetFeatureValue(CommonUsages.primaryButton, out bool secondary);
        PrimaryPressed = Key(KeyControlName.One) || Buttons.XPressed;
        SecondaryPressed = Key(KeyControlName.Two) || Buttons.APressed;
        ActionPressed = Key(KeyControlName.E) || Key(KeyControlName.Space) || (trigger && !previousTrigger);
        previousTrigger = trigger; previousPrimary = primary; previousSecondary = secondary;
        HandRaised = IsVR && right.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 hand) && hand.y + vrHeightOffset > view.transform.localPosition.y + 0.1f;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (!IsVR && canLook && Mouse.current != null && Mouse.current.rightButton.isPressed)
        {
            var d = Mouse.current.delta.ReadValue() * 0.08f;
            transform.Rotate(0, d.x, 0); pitch = Mathf.Clamp(pitch - d.y, -75, 75);
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
        if (!canMove || motor == null || !motor.enabled) return;
        Vector2 move = Vector2.zero;
        if (Keyboard.current != null)
        {
            var k = Keyboard.current;
            move = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
        }
        if (IsVR && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 axis)) move += FilterMoveAxis(axis, moveDeadzone);
        if (IsVR && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 turn) && Mathf.Abs(turn.x) > 0.75f && Time.unscaledTime > nextSnap)
        { transform.Rotate(0, Mathf.Sign(turn.x) * 30, 0); nextSnap = Time.unscaledTime + 0.35f; }
        Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        Vector3 velocity = (forward * move.y + Vector3.Cross(Vector3.up, forward) * move.x);
        velocity = Vector3.ClampMagnitude(velocity, 1) * speed;
        // Neutral input on solid ground must not repeatedly push the capsule.
        // Gravity remains active while airborne.
        if (motor.isGrounded && move.sqrMagnitude < .000001f)
        {
            gravity = 0;
            return;
        }
        gravity = motor.isGrounded ? -1 : Mathf.Max(-15, gravity - 15 * Time.deltaTime);
        velocity.y = gravity; Move(velocity * Time.deltaTime);
    }
    public void Move(Vector3 motion)
    {
        if (!motor || !motor.enabled || !canMove) return;
        Vector3 next = transform.position + motion;
        if (routeGuide) next = routeGuide.Constrain(transform.position, next);
        if (worldBoundary && worldBoundary.enabled) next = worldBoundary.Constrain(transform.position, next);
        motor.Move(next - transform.position);
    }
    public void RestoreGroundPosition(Vector3 position)
    {
        if ((position - transform.position).sqrMagnitude < .000001f) return;
        bool wasEnabled = motor && motor.enabled;
        if (wasEnabled) motor.enabled = false;
        transform.position = position; gravity = 0;
        if (wasEnabled) motor.enabled = true;
    }
    public void Warp(Vector3 position, Vector3 lookAt)
    {
        if (motor) motor.enabled = false;
        transform.position = position;
        Vector3 forward = Vector3.ProjectOnPlane(lookAt - position, Vector3.up);
        if (forward.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(forward);
        if (!IsVR) { pitch = 0; view.transform.localPosition = new Vector3(0, 1.65f, 0); view.transform.localRotation = Quaternion.identity; }
        gravity = 0;
        if (motor) motor.enabled = true;
    }
    public void FocusOn(Vector3 target)
    {
        if (IsVR) return;
        Vector3 direction = target - view.transform.position;
        transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up));
        pitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
        view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
    }

    // A temporary conversation shot. Keep the exploration position and restore it
    // on exit; opening a chat must not permanently move either person.
    public void BeginConversationView(Transform person, float eyeHeight)
    {
        EndConversationView();
        beforeChatPosition = transform.position; beforeChatRotation = transform.rotation;
        beforeChatViewPosition = view.transform.localPosition; beforeChatViewRotation = view.transform.localRotation;
        beforeChatPitch = pitch; conversationView = true;
        Vector3 away = Vector3.ProjectOnPlane(view.transform.position - person.position, Vector3.up).normalized;
        if (away.sqrMagnitude < .01f) away = -Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        Vector3 eyes = person.position + Vector3.up * eyeHeight;
        Vector3 shot = eyes + away * 2.35f;
        // Keep a consistent distance, selecting another side if a tree blocks it.
        foreach (float angle in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 180f })
        {
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * away;
            Vector3 candidate = eyes + direction * 2.35f;
            bool blocked = false;
            foreach (var hit in Physics.SphereCastAll(eyes + direction * .45f, .16f, direction, 1.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(person) && !hit.transform.IsChildOf(transform)) { blocked = true; break; }
            if (blocked) continue;
            shot = candidate; break;
        }
        if (IsVR)
        {
            // Move the rig origin, while preserving the tracked head orientation.
            RestoreGroundPosition(transform.position + Vector3.ProjectOnPlane(shot - view.transform.position, Vector3.up));
        }
        else
        {
            view.transform.position = shot;
            view.transform.rotation = Quaternion.LookRotation(eyes - Vector3.up * .40f - shot);
        }
    }
    public void EndConversationView()
    {
        if (!conversationView) return;
        conversationView = false;
        RestoreGroundPosition(beforeChatPosition); transform.rotation = beforeChatRotation;
        if (!IsVR) { view.transform.localPosition = beforeChatViewPosition; view.transform.localRotation = beforeChatViewRotation; }
        pitch = beforeChatPitch;
    }
}
