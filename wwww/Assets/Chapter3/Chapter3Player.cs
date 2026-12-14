using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;

// Chapter 3 has its own walkable corridor, without Chapter 2's logging boundary.
[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(-100)]
public sealed class Chapter3Player : MonoBehaviour
{
    public Camera view;
    public Chapter3Controller chapter;
    public Chapter3StationController station;
    public Chapter3Combat combat;
    public Chapter3SchoolController school;
    public bool canMove, canLook;
    public bool DialogueFraming {get;set;}
    public const float WalkSpeed = 2.7f;
    public float speed = WalkSpeed;
    [SerializeField, Tooltip("第三章 VR 視角額外提高的公尺數")]
    float vrEyeHeightOffset = .30f;
    float calibratedEyeOffset;
    XRInputSubsystem eyeSubsystem;
    TrackingOriginModeFlags eyeOrigin;
    public bool IsVR { get; private set; }
    // Keep the visual lift out of body-based story triggers. Leaning and crouching still move the body point.
    public Vector3 TorsoPosition => view.transform.position - Vector3.up * (.38f + (IsVR ? vrEyeHeightOffset : 0f));
    public Vector3 InteractionPosition => IsVR
        ? new Vector3(view.transform.position.x, transform.position.y, view.transform.position.z)
        : transform.position;
    public bool ControlsFocused => IsVR ? UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused : Application.isFocused;
    public bool ActionPressed { get; private set; }
    public bool RifleFirePressed => IsVR && ControlsFocused && canMove && !DialogueFraming && RightAPressed;
    public bool SupplyPressed => IsVR ? buttons.YPressed : ActionPressed;
    public string SupplyKey => IsVR ? "左手 Y" : "互動鍵";
    readonly ChapterVRButtons buttons = new ChapterVRButtons();
    int menuFrame = -1;
    bool holdingAction;
    public bool RightAPressed => buttons.APressed && menuFrame != Time.frameCount;
    public bool RightAHeld => buttons.AHeld;
    public bool RightBPressed => buttons.BPressed && menuFrame != Time.frameCount;
    public bool LeftXPressed => buttons.XPressed && menuFrame != Time.frameCount;
    public bool LeftXHeld => buttons.XHeld;
    public bool RifleAimHeld { get; private set; }
    public bool ChoiceHeld => buttons.XHeld || buttons.AHeld;
    public string HoldKey => IsVR ? "右手 A" : "互動鍵";
    public string InteractKey => IsVR ? "右手扳機" : "互動鍵";

    public int ReadChoice(int count)
    {
        if (ChapterExitMenu.BlocksInput) return 0;
        if (menuFrame == Time.frameCount) return 0;
        var keys = Keyboard.current;
        int choice = 0;
        if (buttons.XPressed || keys?.digit1Key.wasPressedThisFrame == true) choice = 1;
        else if (buttons.APressed || keys?.digit2Key.wasPressedThisFrame == true) choice = 2;
        else if (count == 3 && (buttons.BPressed || keys?.digit3Key.wasPressedThisFrame == true)) choice = 3;
        if (choice != 0) menuFrame = Time.frameCount;
        return choice;
    }

    public bool ConsumeRetryPress()
    {
        if (menuFrame == Time.frameCount || !(RightAPressed || Keyboard.current?.rKey.wasPressedThisFrame == true)) return false;
        menuFrame = Time.frameCount;
        RifleAimHeld=false;
        return true;
    }

    public bool HoldAction(bool available)
    {
        if (!available || !buttons.AHeld) holdingAction = false;
        if (available && RightAPressed) holdingAction = true;
        return available && (holdingAction || Keyboard.current?.eKey.isPressed == true);
    }
    CharacterController motor;
    ChapterPlayerCrouch crouch;
    UnityEngine.XR.InputDevice head;
    Vector3 desktopEye;
    float pitch, gravity, nextSnap;
    bool triggerArmed;
    static readonly InputFeatureUsage<Quaternion> PointerRotation = new InputFeatureUsage<Quaternion>("PointerRotation");
    static readonly InputFeatureUsage<InputTrackingState> PointerState = new InputFeatureUsage<InputTrackingState>("PointerTrackingState");
    UnityEngine.XR.InputDevice previousRightDevice;
    ControllerSwing knifeSwing;
    void Awake()
    {
        motor = GetComponent<CharacterController>();
        crouch = new ChapterPlayerCrouch(motor);
        speed = WalkSpeed;
        if (!view) view = GetComponentInChildren<Camera>();
        if (view) desktopEye = view.transform.localPosition;
    }
    void OnEnable()
    {
        if (!view) return;
        holdingAction = triggerArmed = RifleAimHeld = false;
        ResetKnifeMotion();
        buttons.Read(false, default, default);
        XRDevice.DisableAutoXRCameraTracking(view, true);
        Application.onBeforeRender += ApplyHeadPose;
        RefreshHead();
        ApplyHeadPose();
    }
    void OnDisable()
    {
        StopWorkHaptics();
        Application.onBeforeRender -= ApplyHeadPose;
        if (eyeSubsystem != null) eyeSubsystem.trackingOriginUpdated -= RecenterEyes;
        eyeSubsystem = null;
        eyeOrigin = TrackingOriginModeFlags.Unknown;
        if (view) XRDevice.DisableAutoXRCameraTracking(view, false);
    }
    float nextWorkPulse;
    bool workHapticsActive;
    void LateUpdate()
    {
        float strength = 0;
        var battle = school ? school.Battle : null;
        if (battle && IsVR && ControlsFocused && Time.timeScale > 0)
        {
            var rescue = battle.Rescue;
            if (rescue && rescue.isActiveAndEnabled && rescue.Pose &&
                (rescue.Supporting || rescue.CurrentStage == Chapter3Rescue.Stage.Handoff))
                strength = .18f * rescue.Pose.CarryWeight;
            else if (battle.isActiveAndEnabled && battle.Fighting && battle.Selected == Chapter3SchoolBattle.Mission.Bawan)
            {
                if (battle.Step == 0 && battle.WorkProgress > 0) strength = .22f;
                if (battle.GateWorking && battle.GateWorkProgress < 1) strength = .30f;
            }
        }
        if (strength <= .01f) { StopWorkHaptics(); return; }
        if (workHapticsActive && Time.unscaledTime < nextWorkPulse) return;
        // Short overlapping impulses keep resistance continuous and let tracking
        // or focus loss expire an impulse even if the runtime stops delivering frames.
        workHapticsActive = true;
        nextWorkPulse = Time.unscaledTime + .12f;
        PulseHand(XRNode.LeftHand, strength);
        PulseHand(XRNode.RightHand, strength);
    }
    static void PulseHand(XRNode node, float strength)
    {
        var hand = InputDevices.GetDeviceAtXRNode(node);
        if (hand.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse && caps.numChannels > 0)
            hand.SendHapticImpulse(0, strength, .22f);
    }
    void StopWorkHaptics()
    {
        if (!workHapticsActive) return;
        workHapticsActive = false;
        InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).StopHaptics();
        InputDevices.GetDeviceAtXRNode(XRNode.RightHand).StopHaptics();
    }
    void OnApplicationFocus(bool focused) { if (!focused) StopWorkHaptics(); }
    void RefreshHead()
    {
        head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        var subsystem = head.isValid ? head.subsystem : null;
        if (eyeSubsystem != subsystem)
        {
            if (eyeSubsystem != null) eyeSubsystem.trackingOriginUpdated -= RecenterEyes;
            eyeSubsystem = subsystem;
            if (subsystem != null) subsystem.trackingOriginUpdated += RecenterEyes;
            RecenterEyes(subsystem);
        }
        if (IsVR != head.isValid)
        {
            IsVR = head.isValid;
            view.transform.localPosition = IsVR ? desktopEye + Vector3.up * vrEyeHeightOffset : desktopEye;
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
    }
    void RecenterEyes(XRInputSubsystem _) => eyeOrigin = TrackingOriginModeFlags.Unknown;
    void ApplyHeadPose()
    {
        if (!head.isValid || (head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked)) return;
        bool hasState = head.TryGetFeatureValue(CommonUsages.trackingState, out var state);
        if ((!hasState || (state & InputTrackingState.Rotation) != 0) &&
            head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
            view.transform.localRotation = rotation;

        var origin = head.subsystem?.GetTrackingOriginMode() ?? TrackingOriginModeFlags.Unknown;
        if (origin == TrackingOriginModeFlags.Unknown || (hasState && (state & InputTrackingState.Position) == 0) ||
            !head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position)) return;
        if (eyeOrigin != origin)
        {
            if ((origin & TrackingOriginModeFlags.Floor) != 0 && position.y < .20f) return;
            float standingEye = Mathf.Max(1.70f, desktopEye.y) + vrEyeHeightOffset;
            calibratedEyeOffset = standingEye - position.y;
            if ((origin & TrackingOriginModeFlags.Floor) != 0) calibratedEyeOffset = Mathf.Max(0, calibratedEyeOffset);
            eyeOrigin = origin;
        }
        view.transform.localPosition = TrackingPosition(position);
    }
    Vector3 TrackingPosition(Vector3 position)
    {
        position.y += calibratedEyeOffset - crouch.Drop;
        return position;
    }
    public bool TryGetHandPose(XRNode node, out Pose pose)
    {
        pose = default;
        if (!IsVR || !ControlsFocused) return false;
        var origin = head.subsystem?.GetTrackingOriginMode() ?? TrackingOriginModeFlags.Unknown;
        var hand = InputDevices.GetDeviceAtXRNode(node);
        if (origin == TrackingOriginModeFlags.Unknown || eyeOrigin != origin ||
            !TrackedPosition(hand, InputTrackingState.Position | InputTrackingState.Rotation, out var position) ||
            !hand.TryGetFeatureValue(CommonUsages.deviceRotation, out var rotation)) return false;
        pose = new Pose(transform.TransformPoint(TrackingPosition(position)), transform.rotation * rotation);
        return true;
    }
    public Quaternion RightPointerRotation(Quaternion gripRotation)
    {
        var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (right.TryGetFeatureValue(PointerState, out var state) && (state & InputTrackingState.Rotation) == 0)
            return gripRotation;
        return right.TryGetFeatureValue(PointerRotation, out var direction) && Quaternion.Dot(direction, direction) > .9f
            ? transform.rotation * direction : gripRotation;
    }
    void Update()
    {
        RefreshHead();
        var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        ReadControllerActions(right, left);
        if (ChapterExitMenu.BlocksInput)
        {
            if (IsVR) ApplyHeadPose();
            return;
        }
        var keys = Keyboard.current;
        crouch.Tick(canMove && !DialogueFraming && ControlsFocused && Time.timeScale > 0,
            IsVR && RightBPressed, !IsVR && keys?.ctrlKey.isPressed == true);
        if (IsVR) ApplyHeadPose();
        else if (!DialogueFraming) view.transform.localPosition = desktopEye - Vector3.up * crouch.Drop;
        if (!IsVR && !DialogueFraming && canLook && (Mouse.current?.rightButton.isPressed == true || ((combat || (school&&school.Battle&&school.Battle.CombatActive)) && Cursor.lockState==CursorLockMode.Locked)))
        {
            var encounter = combat ? combat : school && school.flow ? school.flow.combat : null;
            float zoom = encounter && encounter.weapons ? encounter.weapons.ScopeZoom : 1f;
            var d = Mouse.current.delta.ReadValue() * (.08f / zoom);
            transform.Rotate(0, d.x, 0); pitch = Mathf.Clamp(pitch - d.y, -70, 70);
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
        if (!canMove || DialogueFraming || (IsVR && !ControlsFocused)) return;
        Vector2 move = Vector2.zero;
        var k = Keyboard.current;
        if (k != null) move = new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0), (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
        if (IsVR && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 axis)) move += axis;
        if (IsVR && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 turn) && Mathf.Abs(turn.x) > .75f && Time.unscaledTime > nextSnap)
        { transform.Rotate(0, Mathf.Sign(turn.x) * 30, 0); nextSnap = Time.unscaledTime + .35f; }
        Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        Vector3 velocity = Vector3.ClampMagnitude(forward * move.y + Vector3.Cross(Vector3.up, forward) * move.x, 1) * (crouch.Lowered ? .6f * speed : speed);
        gravity = motor.isGrounded ? -1 : Mathf.Max(-15, gravity - 15 * Time.deltaTime);
        velocity.y = gravity;
        Move(velocity * Time.deltaTime);
    }
    void ReadControllerActions(UnityEngine.XR.InputDevice right, UnityEngine.XR.InputDevice left)
    {
        bool vrInput = IsVR && ControlsFocused;
        buttons.Read(vrInput, left, right);
        if (!buttons.AHeld) holdingAction = false;
        ActionPressed = ControlsFocused && Keyboard.current?.eKey.wasPressedThisFrame == true;
        if (!vrInput || !right.isValid)
        {
            ResetKnifeMotion();
            RifleAimHeld = false;
            triggerArmed = false;
            return;
        }
        if (right != previousRightDevice)
        {
            ResetKnifeMotion();
            RifleAimHeld = false;
            previousRightDevice = right;
            triggerArmed = false;
        }
        bool hasTrigger = right.TryGetFeatureValue(CommonUsages.triggerButton, out bool down);
        if (!hasTrigger && right.TryGetFeatureValue(CommonUsages.trigger, out float pressure))
        {
            down = pressure >= (triggerArmed ? .7f : .35f);
            hasTrigger = true;
        }
        bool pressed = hasTrigger && down && triggerArmed && !ChapterVRMenuPointer.OwnsRightTrigger;
        ActionPressed |= pressed;
        RifleAimHeld = hasTrigger && down && canMove && !DialogueFraming && !ChapterVRMenuPointer.OwnsRightTrigger &&
            (pressed || RifleAimHeld);
        triggerArmed = hasTrigger && !down;
    }
    Vector3 signalHand, signalHead, signalFacing, previousSignalHand, previousSignalHead;
    float signalStart, lastSignalSample = -1f, lastSignalMotion;
    bool signalMoving;

    public void ResetEscortWave() { lastSignalSample = -1; signalMoving = false; }
    public bool ReadEscortWave()
    {
        if (!ControlsFocused || !TryGetHandPose(XRNode.RightHand, out _) ||
            !TrackedPosition(previousRightDevice, InputTrackingState.Position, out var hand) ||
            !TrackedPosition(head, InputTrackingState.Position, out var eye))
        { lastSignalSample = -1; return false; }

        var facing = Vector3.ProjectOnPlane(transform.InverseTransformDirection(view.transform.forward), Vector3.up).normalized;
        float now = Time.unscaledTime;
        Vector3 delta = hand - previousSignalHand, headDelta = eye - previousSignalHead;
        float step = Mathf.Min(Vector3.Dot(delta, facing), Vector3.Dot(delta-headDelta, facing));
        bool reset = lastSignalSample < 0 || now-lastSignalSample > .30f ||
            Vector3.Dot(facing, signalFacing) < .92f || delta.magnitude > .35f || step < -.025f;
        if (reset || (signalMoving && (now-lastSignalMotion > .23f || now-signalStart > .85f)))
        {
            signalMoving = false; signalFacing = facing;
        }
        if (!reset && step > .0006f)
        {
            if (!signalMoving)
            {
                signalHand = previousSignalHand; signalHead = previousSignalHead;
                signalFacing = facing; signalStart = lastSignalSample; signalMoving = true;
            }
            lastSignalMotion = now;
        }
        previousSignalHand = hand; previousSignalHead = eye; lastSignalSample = now;
        if (!signalMoving) return false;
        Vector3 travel = hand-signalHand;
        float forward = Mathf.Min(Vector3.Dot(travel,signalFacing), Vector3.Dot(travel-(eye-signalHead),signalFacing));
        if (forward < .15f || now-signalStart < .055f || travel.magnitude > .85f) return false;
        lastSignalSample = -1;
        return true;
    }
    public void ResetKnifeMotion() => knifeSwing = default;

    public bool ReadKnifeSwing() => knifeSwing.Read(head, previousRightDevice);
    internal bool ReadBladeSwing(Vector3 tipFromGrip, bool inContact) => knifeSwing.Read(head, previousRightDevice, tipFromGrip, inContact);

    internal struct ControllerSwing
    {
        TrackingOriginModeFlags trackingOrigin;
        bool followBlade, risingContact;
        public bool Read(UnityEngine.XR.InputDevice headset, UnityEngine.XR.InputDevice controller, Vector3 tipFromGrip = default, bool inContact = false)
        {
            var origin = headset.subsystem?.GetTrackingOriginMode() ?? TrackingOriginModeFlags.Unknown;
            if (origin != trackingOrigin) { this = default; trackingOrigin = origin; }
            if (!TrackedPosition(headset, InputTrackingState.Position, out var eye) ||
                !TrackedPosition(controller, InputTrackingState.Position | InputTrackingState.Rotation, out var hand))
            {
                this = default;
                return false;
            }
            if (!headset.TryGetFeatureValue(CommonUsages.deviceRotation, out var facing)) facing = Quaternion.identity;
            followBlade = tipFromGrip.sqrMagnitude > 0;
            risingContact = followBlade && inContact;
            if (followBlade && controller.TryGetFeatureValue(CommonUsages.deviceRotation, out var rotation))
                hand += rotation * tipFromGrip;
            return Sample(hand, eye, facing, Time.unscaledTime);
        }

        const float MinTravel = .16f, ReturnTravel = .12f;
        const float MovingSpeed = .18f, MinSwingSpeed = .40f;
        const float MaxSampleInterval = .28f;
        enum Phase { Ready, AwaitReturn, Returning }
        struct SamplePoint
        {
            public Vector3 hand, head;
            public Quaternion headRotation;
            public float time;

            // Like the axe, count motion seen both in tracking space and relative to the headset.
            public float TravelAlong(SamplePoint from, Vector3 direction)
            {
                Vector3 move = hand - from.hand;
                return Mathf.Min(Vector3.Dot(move, direction), Vector3.Dot(move - (head - from.head), direction));
            }

            public bool TurnedWithHead(SamplePoint from)
            {
                var before = Vector3.ProjectOnPlane(from.headRotation * Vector3.forward, Vector3.up);
                var after = Vector3.ProjectOnPlane(headRotation * Vector3.forward, Vector3.up);
                if (before.sqrMagnitude < .05f || after.sqrMagnitude < .05f) return false;
                float yaw = Vector3.SignedAngle(before, after, Vector3.up);
                if (Mathf.Abs(yaw) < 12f) return false;
                Vector3 carriedOffset = Quaternion.AngleAxis(yaw, Vector3.up) * (from.hand - from.head);
                return (hand - head - carriedOffset).sqrMagnitude < .07f * .07f;
            }
        }

        Phase phase;
        SamplePoint last, start, furthest;
        Vector3 swingDirection, returnDirection;
        float lastMotionTime;
        int movingSamples;
        bool sampled;

        bool HasReturned(SamplePoint current)
        {
            float travel = (current.hand - furthest.hand).magnitude;
            if (current.TravelAlong(furthest, swingDirection) > .55f * travel) furthest = current;
            var direction = -swingDirection;
            if (current.TravelAlong(furthest, direction) < ReturnTravel)
            {
                // A player can also bring the controller back toward their body after a sideways stroke.
                direction = Vector3.ProjectOnPlane(furthest.head - furthest.hand, Vector3.up).normalized;
                if (Vector3.Dot(direction, swingDirection) > .35f ||
                    current.TravelAlong(furthest, direction) < ReturnTravel) return false;
            }
            if (current.TurnedWithHead(furthest)) return false;
            returnDirection = direction;
            return true;
        }

        public bool Sample(Vector3 hand, Vector3 head, Quaternion headRotation, float time)
        {
            var current = new SamplePoint { hand = hand, head = head, headRotation = headRotation, time = time };
            var previous = last;
            last = current;
            Vector3 step = hand - previous.hand;
            float dt = time - previous.time;
            if (!sampled)
            {
                sampled = true;
                return false;
            }
            float maxStep = followBlade ? Mathf.Min(.72f, .065f + 8f * dt) : Mathf.Min(.32f, .05f + 4f * dt);
            bool jump = step.magnitude > maxStep ||
                Vector3.Distance(head, previous.head) > Mathf.Min(.32f, .06f + 3f * dt);
            if (dt <= 0 || dt > MaxSampleInterval || jump)
            {
                // Discard an incomplete gesture. A slow frame must not turn a consumed swing's return into a new swing.
                movingSamples = 0;
                lastMotionTime = time;
                if (jump && phase == Phase.AwaitReturn) furthest = current;
                return false;
            }
            if (phase == Phase.AwaitReturn)
            {
                if (HasReturned(current))
                {
                    phase = Phase.Returning;
                    lastMotionTime = time;
                }
                return false;
            }
            float advance = current.TravelAlong(previous, step.normalized);
            if (phase == Phase.Returning)
            {
                // Crossing the return distance arms the next swing. The rest of this return is still one movement.
                if (current.TravelAlong(previous, returnDirection) > MovingSpeed * dt)
                {
                    lastMotionTime = time;
                    return false;
                }
                if (advance < MovingSpeed * dt && time - lastMotionTime < .09f) return false;
                phase = Phase.Ready;
            }
            if (advance < MovingSpeed * dt) return false;
            Vector3 path = previous.hand - start.hand;
            if (movingSamples == 0 || previous.time - lastMotionTime > .09f || time - start.time > .55f ||
                Vector3.Dot(step, path) < -.2f * step.magnitude * path.magnitude)
            {
                start = previous;
                movingSamples = 0;
            }
            lastMotionTime = time;
            movingSamples++;
            Vector3 direction = (hand - start.hand).normalized;
            float duration = time - start.time;
            // Raising the hand in empty space prepares the next stroke.
            bool insufficient = followBlade ? duration < .035f || (movingSamples < 2 && dt < .045f)
                : movingSamples < 2 || duration < .055f;
            if ((direction.y > .70f && !risingContact) || insufficient ||
                current.TravelAlong(start, direction) < Mathf.Max(followBlade ? .115f : MinTravel, MinSwingSpeed * duration) ||
                current.TurnedWithHead(start)) return false;
            phase = Phase.AwaitReturn;
            furthest = current;
            swingDirection = direction;
            movingSamples = 0;
            return true;
        }
    }
    static bool TrackedPosition(UnityEngine.XR.InputDevice device, InputTrackingState needed, out Vector3 position)
    {
        position = default;
        return device.isValid && (!device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || tracked) &&
            (!device.TryGetFeatureValue(CommonUsages.trackingState, out var state) || (state & needed) == needed) &&
            device.TryGetFeatureValue(CommonUsages.devicePosition, out position);
    }
    public void Move(Vector3 motion)
    {
        if (!canMove || DialogueFraming || !motor || !motor.enabled) return;
        Vector3 next = transform.position + motion;
        if (chapter) next = chapter.Constrain(transform.position, next);
        else if (station) next = station.Constrain(transform.position, next);
        else if (combat) next = combat.Constrain(transform.position, next);
        else if (school) next = school.Constrain(transform.position, next);
        motor.Move(next - transform.position);
        if (transform.position.y < -3)
        {
            Vector3 safe=school?school.spawn:combat?combat.WorldPoint(combat.spawn):new Vector3(0,.1f,0);
            Warp(safe,safe+Vector3.forward*12);
        }
    }
    public void Warp(Vector3 position, Vector3 lookAt)
    {
        if (!motor) motor = GetComponent<CharacterController>();
        motor.enabled = false;
        // Story and checkpoint positions include clearance for the capsule. Anchor the eyes to the walkable surface.
        if (Physics.Raycast(position + Vector3.up * .25f, Vector3.down, out var hit, .6f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > .65f)
            position.y = hit.point.y;
        transform.position = position; gravity = 0; motor.enabled = true;
        if (IsVR)
        {
            Vector3 forward = Vector3.ProjectOnPlane(lookAt - position, Vector3.up);
            if (forward.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(forward);
        }
        else FocusOn(lookAt);
    }
    public void FocusOn(Vector3 position)
    {
        if (IsVR) return;
        Vector3 direction = position - view.transform.position;
        if (Vector3.ProjectOnPlane(direction, Vector3.up).sqrMagnitude < .001f) return;
        transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up));
        pitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
        view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
    }
}
