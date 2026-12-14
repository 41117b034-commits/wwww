using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;

// Metre-scale player shared by keyboard/mouse and tracked XR devices.
[DefaultExecutionOrder(-100)]
public sealed class Chapter2Player : MonoBehaviour
{
    [Header("VR 額外高度（公尺，可直接輸入）")]
    [Tooltip("在原本VR視角上提高的公尺數；0.15為提高15公分，0為原高度。")]
    [Min(-.5f)] public float vrHeightOffset = DefaultVRHeightOffset;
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
        public bool AHeld { get; private set; }
        public bool BHeld { get; private set; }
        public bool XHeld { get; private set; }
        internal void Sample(bool a, bool b, bool x)
        {
            APressed = a && !AHeld;
            BPressed = b && !BHeld;
            XPressed = x && !XHeld;
            AHeld = a;
            BHeld = b;
            XHeld = x;
        }
        internal void Suppress(){ APressed = BPressed = XPressed = false; }
        internal void Reset()
        {
            APressed = BPressed = XPressed = false;
            AHeld = BHeld = XHeld = false;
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
        buttonState.Sample(a, b, x);
        if (ChapterExitMenu.BlocksInput) buttonState.Suppress();
    }
    internal const float StandingEyeHeight = 1.65f;
    internal const float DefaultVRHeightOffset = .24f;
    internal const float WalkSpeed = 2.6f;
    internal const float TrackingClearance = .05f;
    XRInputSubsystem trackingSubsystem;
    TrackingOriginModeFlags calibratedOrigin;
    bool hasHeightReference;
    float originLift;
    float TrackingLift => originLift + TrackingClearance + vrHeightOffset;

    void SetTrackingSubsystem(XRInputSubsystem subsystem)
    {
        if (trackingSubsystem == subsystem) return;
        if (trackingSubsystem != null) trackingSubsystem.trackingOriginUpdated -= ResetHeightReference;
        trackingSubsystem = subsystem;
        if (trackingSubsystem != null) trackingSubsystem.trackingOriginUpdated += ResetHeightReference;
        ResetHeightReference(subsystem);
    }

    void ResetHeightReference(XRInputSubsystem _)
    {
        hasHeightReference = false;
        HasTrackedHeadPose = false;
    }

    bool CalibrateHeight(Vector3 rawHead)
    {
        var origin = trackingSubsystem?.GetTrackingOriginMode() ?? TrackingOriginModeFlags.Unknown;
        if (hasHeightReference && calibratedOrigin == origin) return true;
        if (!TryGetOriginLift(origin, rawHead.y, out originLift)) return false;
        calibratedOrigin = origin;
        hasHeightReference = true;
        return true;
    }

    internal static bool TryGetOriginLift(TrackingOriginModeFlags origin, float headY, out float lift)
    {
        bool floor = (origin & TrackingOriginModeFlags.Floor) != 0;
        lift = StandingEyeHeight - headY;
        if (floor) lift = Mathf.Max(0f, lift);
        return !floor || headY >= .2f;
    }

    // Local tracking-space pose: shared by the head and Chapter2Axe.TrackHands.
    public bool TryGetHandPose(XRNode handNode, out Pose pose)
    {
        pose = default;
        if (!hasHeightReference ||
            (handNode != XRNode.LeftHand && handNode != XRNode.RightHand)) return false;
        var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(handNode);
        if (!TryGetTrackedPosition(device, out Vector3 p, InputTrackingState.Position | InputTrackingState.Rotation) ||
            !device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion r)) return false;
        pose = new Pose(p + Vector3.up * TrackingLift, r);
        return true;
    }
    public bool TryGetTrackedHeadPosition(out Vector3 position)
    {
        if (!TryGetTrackedPosition(head, out position) || !CalibrateHeight(position)) return false;
        position.y += TrackingLift;
        return true;
    }
    // Place the tracked viewer at a shot's horizontal location, while keeping its
    // measured eye height above a walkable surface and retaining head pitch/roll.
    public void WarpViewToGround(Vector3 position, Vector3 lookAt, float? forestFloor = null)
    {
        if (!view) return;
        if (!IsVR) { Warp(position, lookAt); return; }
        float groundY = forestFloor.HasValue ? forestFloor.Value + .02f : WalkableHeight(position);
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
    float WalkableHeight(Vector3 position)
    {
        float groundY = transform.position.y;
        float highest = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(position + Vector3.up * 5f, Vector3.down, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<Chapter2Actor>()) continue;
            if (hit.normal.y < .65f) continue;
            if (hit.point.y > highest) { highest = hit.point.y; groundY = hit.point.y + .02f; }
        }
        return groundY;
    }
    // Measure without writing transforms or changing rendering/tracking settings.
    float diagnosticStarted, diagnosticFrameTotal, diagnosticLongestFrame;
    int diagnosticFrames, diagnosticSlowFrames;
    bool diagnosticDone, diagnosticHasSample, diagnosticPoseWritten;
    Vector3 diagnosticRootStart, diagnosticHeadStart, diagnosticExpectedPosition;
    Quaternion diagnosticExpectedRotation;
    float diagnosticRootSpan, diagnosticHeadSpan, diagnosticLatePosition, diagnosticLateAngle;
    bool forestDiagnosticStarted;
    XRDisplaySubsystem diagnosticDisplay;
    readonly System.Collections.Generic.List<XRDisplaySubsystem> diagnosticDisplays = new System.Collections.Generic.List<XRDisplaySubsystem>();
    float diagnosticGpuSeconds;
    int diagnosticGpuFrames;

    void BeginDiagnosticWindow()
    {
        diagnosticDisplay = null;
        SubsystemManager.GetSubsystems(diagnosticDisplays);
        foreach (var display in diagnosticDisplays)
            if (display.running) { diagnosticDisplay = display; break; }
        diagnosticGpuSeconds = 0;
        diagnosticGpuFrames = 0;
        diagnosticStarted = Time.realtimeSinceStartup;
        diagnosticFrameTotal = diagnosticLongestFrame = 0;
        diagnosticFrames = diagnosticSlowFrames = 0;
        diagnosticDone = diagnosticHasSample = diagnosticPoseWritten = false;
        diagnosticRootSpan = diagnosticHeadSpan = diagnosticLatePosition = diagnosticLateAngle = 0;
    }
    void OnEnable()
    {
        forestDiagnosticStarted = false;
        BeginDiagnosticWindow();
        if (!view) return;
        XRDevice.DisableAutoXRCameraTracking(view, true);
        Application.onBeforeRender += ApplyRenderPose;
        RefreshHead();
    }
    void RecordTrackingSample(Vector3 rawHead)
    {
        if (diagnosticDone) return;
        if (!diagnosticHasSample)
        {
            diagnosticRootStart = transform.position;
            diagnosticHeadStart = rawHead;
            diagnosticHasSample = true;
        }
        diagnosticRootSpan = Mathf.Max(diagnosticRootSpan, Vector3.Distance(transform.position, diagnosticRootStart));
        diagnosticHeadSpan = Mathf.Max(diagnosticHeadSpan, Vector3.Distance(rawHead, diagnosticHeadStart));
        diagnosticExpectedPosition = view.transform.localPosition;
        diagnosticExpectedRotation = view.transform.localRotation;
        diagnosticPoseWritten = true;
    }
    void LateUpdate()
    {
        if (!IsVR || !view) return;
        if (!forestDiagnosticStarted && Exploration && Exploration.Active)
        {
            forestDiagnosticStarted = true;
            BeginDiagnosticWindow();
        }
        if (diagnosticDone) return;
        if (diagnosticDisplay != null && diagnosticDisplay.running &&
            diagnosticDisplay.TryGetAppGPUTimeLastFrame(out var gpuSeconds) && gpuSeconds > 0)
        {
            diagnosticGpuSeconds += gpuSeconds;
            diagnosticGpuFrames++;
        }
        float dt = Time.unscaledDeltaTime;
        diagnosticFrameTotal += dt; diagnosticFrames++;
        diagnosticLongestFrame = Mathf.Max(diagnosticLongestFrame, dt);
        if (dt > 1f / 45f) diagnosticSlowFrames++;
        if (diagnosticHasSample)
            diagnosticRootSpan = Mathf.Max(diagnosticRootSpan, Vector3.Distance(transform.position, diagnosticRootStart));
        if (diagnosticPoseWritten)
        {
            diagnosticLatePosition = Mathf.Max(diagnosticLatePosition, Vector3.Distance(view.transform.localPosition, diagnosticExpectedPosition));
            diagnosticLateAngle = Mathf.Max(diagnosticLateAngle, Quaternion.Angle(view.transform.localRotation, diagnosticExpectedRotation));
        }
        diagnosticPoseWritten = false;
        if (Time.realtimeSinceStartup - diagnosticStarted < 10f || diagnosticFrames < 30) return;
        diagnosticDone = true;
        float fps = diagnosticFrames / Mathf.Max(.001f, diagnosticFrameTotal);
        string window = forestDiagnosticStarted ? "forest exploration" : "chapter entry";
        string gpu = diagnosticGpuFrames > 0 ? (1000 * diagnosticGpuSeconds / diagnosticGpuFrames).ToString("F2") + "ms" : "unavailable";
        string refresh = diagnosticDisplay != null && diagnosticDisplay.running && diagnosticDisplay.TryGetDisplayRefreshRate(out var hz) && hz > 0
            ? hz.ToString("F1") + "Hz" : "unavailable";
        Debug.Log($"[Chapter2 VR Report] phase={window}; display={refresh}; appGPU(avg)={gpu}; FPS(avg)={fps:F1}; longestFrame={diagnosticLongestFrame * 1000:F1}ms; framesOver22ms={diagnosticSlowFrames}/{diagnosticFrames}; rootTravel={diagnosticRootSpan * 100:F2}cm; rawHeadTravel={diagnosticHeadSpan * 100:F2}cm; cameraChangeAfterPlayerUpdate={diagnosticLatePosition * 100:F2}cm/{diagnosticLateAngle:F2}deg; canMove={canMove}; boundaryRecoveries={(worldBoundary ? worldBoundary.Recoveries : 0)}. These are measurements, not a diagnosis.", this);
    }
    void OnDisable()
    {
        Application.onBeforeRender -= ApplyRenderPose;
        SetTrackingSubsystem(null);
        RestoreDesktopView();
        if (view) XRDevice.DisableAutoXRCameraTracking(view, false);
        buttonState.Reset(); buttonFrame = -1;
        PrimaryPressed = SecondaryPressed = ActionPressed = false;
    }

    public Camera view;
    public bool canMove;
    public bool canLook = true;
    public float speed = WalkSpeed;
    public Chapter2RouteGuide routeGuide;
    public Chapter2WorldBoundary worldBoundary;
    public bool IsVR { get; private set; }
    public bool PrimaryPressed { get; private set; }
    public bool SecondaryPressed { get; private set; }
    public bool ActionPressed { get; private set; }
    public bool HandRaised => IsVR
        && TryGetTrackedPosition(head, out Vector3 headPosition)
        && TryGetTrackedPosition(UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand), out Vector3 handPosition)
        && handPosition.y > headPosition.y + .15f;

    static bool TryGetTrackedPosition(UnityEngine.XR.InputDevice device, out Vector3 position, InputTrackingState required = InputTrackingState.Position)
    {
        position = default;
        if (!device.isValid || (device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked)) return false;
        if (device.TryGetFeatureValue(CommonUsages.trackingState, out var state) && (state & required) != required) return false;
        return device.TryGetFeatureValue(CommonUsages.devicePosition, out position);
    }

    CharacterController motor;
    float pitch, gravity, nextSnap;
    bool previousTrigger, previousPrimary, previousSecondary;
    bool conversationView;
    Vector3 beforeChatPosition, beforeChatViewPosition;
    Quaternion beforeChatRotation, beforeChatViewRotation;
    float beforeChatPitch;
    UnityEngine.XR.InputDevice head;
    Pose desktopView;
    public bool HasTrackedHeadPose { get; private set; }

    void RefreshHead()
    {
        head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.Head);
        SetTrackingSubsystem(head.isValid ? head.subsystem : null);
        if (!head.isValid)
        {
            RestoreDesktopView();
            return;
        }

        if (!IsVR)
        {
            desktopView = new Pose(view.transform.localPosition, view.transform.localRotation);
            IsVR = true;
            view.transform.localPosition = new Vector3(desktopView.position.x, StandingEyeHeight + TrackingClearance + vrHeightOffset, desktopView.position.z);
        }
        if (ApplyHeadPose(out Vector3 rawPosition)) RecordTrackingSample(rawPosition);
    }

    void ApplyRenderPose()
    {
        // Only refresh the tracked transform here. Gameplay input is sampled in Update.
        if (IsVR && head.isValid) ApplyHeadPose(out _);
    }

    bool ApplyHeadPose(out Vector3 position)
    {
        position = default;
        if (head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) return false;
        bool hasState = head.TryGetFeatureValue(CommonUsages.trackingState, out var state);
        bool positioned = (!hasState || (state & InputTrackingState.Position) != 0)
            && head.TryGetFeatureValue(CommonUsages.devicePosition, out position) && CalibrateHeight(position);
        if (positioned) view.transform.localPosition = position + Vector3.up * TrackingLift;
        if ((!hasState || (state & InputTrackingState.Rotation) != 0)
            && head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
        {
            view.transform.localRotation = rotation;
            if (positioned) HasTrackedHeadPose = true;
        }
        return positioned;
    }

    void RestoreDesktopView()
    {
        if (IsVR && view) view.transform.SetLocalPositionAndRotation(desktopView.position, desktopView.rotation);
        IsVR = HasTrackedHeadPose = false;
    }
    public static bool Key(KeyControlName k)
    {
        var b = Keyboard.current;
        if (b == null) return false;
        switch (k)
        {
            case KeyControlName.One: return b.digit1Key.wasPressedThisFrame;
            case KeyControlName.Two: return b.digit2Key.wasPressedThisFrame;
            case KeyControlName.E: return b.eKey.wasPressedThisFrame;
            case KeyControlName.X: return b.xKey.wasPressedThisFrame;
            default: return b.spaceKey.wasPressedThisFrame;
        }
    }
    public enum KeyControlName { One, Two, E, Space, X }
    void Awake()
    {
        motor = GetComponent<CharacterController>();
        if (!view) view = GetComponentInChildren<Camera>();
    }
    void Start()
    {
        if (!worldBoundary) worldBoundary = GetComponent<Chapter2WorldBoundary>();
        if (worldBoundary) worldBoundary.Initialize(this);
    }
    void Update()
    {
        diagnosticPoseWritten = false;
        RefreshHead();
        SampleVRButtons();
        if (ChapterExitMenu.BlocksInput)
        {
            PrimaryPressed=SecondaryPressed=ActionPressed=false;
            previousTrigger=true;
            return;
        }
        var right = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var left = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        right.TryGetFeatureValue(CommonUsages.triggerButton, out bool trigger);
        right.TryGetFeatureValue(CommonUsages.primaryButton, out bool primary);
        left.TryGetFeatureValue(CommonUsages.primaryButton, out bool secondary);
        PrimaryPressed = Key(KeyControlName.One) || Buttons.XPressed;
        SecondaryPressed = Key(KeyControlName.Two) || Buttons.APressed;
        ActionPressed = Key(KeyControlName.E) || Key(KeyControlName.Space) ||
            (trigger && !previousTrigger && !ChapterVRMenuPointer.OwnsRightTrigger);
        previousTrigger = trigger; previousPrimary = primary; previousSecondary = secondary;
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
        if (IsVR && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 axis))
        {
            // Raw XR axes can remain slightly off centre when the stick is released.
            const float deadzone = .18f;
            float magnitude = axis.magnitude;
            if (magnitude > deadzone) move += axis.normalized * Mathf.InverseLerp(deadzone, 1f, magnitude);
        }
        if (IsVR && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 turn) && Mathf.Abs(turn.x) > 0.75f && Time.unscaledTime > nextSnap)
        { transform.Rotate(0, Mathf.Sign(turn.x) * 30, 0); nextSnap = Time.unscaledTime + 0.35f; }
        Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        Vector3 velocity = (forward * move.y + Vector3.Cross(Vector3.up, forward) * move.x);
        velocity = Vector3.ClampMagnitude(velocity, 1) * speed;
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
        if (motor) motor.enabled = false;
        transform.position = position; gravity = 0;
        if (motor) motor.enabled = true;
    }
    public void Warp(Vector3 position, Vector3 lookAt)
    {
        if (motor) motor.enabled = false;
        transform.position = position;
        Vector3 forward = Vector3.ProjectOnPlane(lookAt - position, Vector3.up);
        if (forward.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(forward);
        if (!IsVR) { pitch = 0; view.transform.localPosition = new Vector3(0, StandingEyeHeight, 0); view.transform.localRotation = Quaternion.identity; }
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
