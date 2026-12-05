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
    public bool IsVR { get; private set; }
    public bool ControlsFocused => IsVR ? UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused : Application.isFocused;
    public bool ActionPressed { get; private set; }
    public bool RightAPressed { get; private set; }
    public bool RightBPressed { get; private set; }
    public bool LeftXHeld { get; private set; }
    public bool RightHandFlicked { get; private set; }
    CharacterController motor;
    UnityEngine.XR.InputDevice head;
    Vector3 desktopEye;
    float pitch, gravity, nextSnap;
    bool previousTrigger;
    bool faceButtonsReady, previousA, previousB, hasFlickSample, flickArmed;
    UnityEngine.XR.InputDevice previousRightDevice;
    float lastFlickSample;
    Vector3 previousHand, smoothedHand, smoothedRelativeHand;
    Quaternion previousRotation, smoothedRotation;
    void Awake()
    {
        motor = GetComponent<CharacterController>();
        speed = WalkSpeed;
        if (!view) view = GetComponentInChildren<Camera>();
        if (view) desktopEye = view.transform.localPosition;
    }
    void OnEnable()
    {
        if (!view) return;
        faceButtonsReady = hasFlickSample = false;
        XRDevice.DisableAutoXRCameraTracking(view, true);
        Application.onBeforeRender += ApplyHeadPose;
        RefreshHead();
    }
    void OnDisable()
    {
        Application.onBeforeRender -= ApplyHeadPose;
        if (view) XRDevice.DisableAutoXRCameraTracking(view, false);
    }
    void RefreshHead()
    {
        head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (IsVR != head.isValid)
        {
            IsVR = head.isValid;
            view.transform.localPosition = desktopEye;
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
        ApplyHeadPose();
    }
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
        if ((origin & TrackingOriginModeFlags.Floor) == 0) position.y += desktopEye.y;
        view.transform.localPosition = position;
    }
    void Update()
    {
        RefreshHead();
        var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        ReadControllerActions(right, left);
        right.TryGetFeatureValue(CommonUsages.triggerButton, out bool trigger);
        ActionPressed = Keyboard.current?.eKey.wasPressedThisFrame == true || (trigger && !previousTrigger);
        previousTrigger = trigger;
        if (!IsVR && !DialogueFraming && canLook && (Mouse.current?.rightButton.isPressed == true || ((combat || (school&&school.Battle&&school.Battle.CombatActive)) && Cursor.lockState==CursorLockMode.Locked)))
        {
            var d = Mouse.current.delta.ReadValue() * .08f;
            transform.Rotate(0, d.x, 0); pitch = Mathf.Clamp(pitch - d.y, -70, 70);
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
        if (!canMove || DialogueFraming) return;
        Vector2 move = Vector2.zero;
        var k = Keyboard.current;
        if (k != null) move = new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0), (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
        if (IsVR && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 axis)) move += axis;
        if (IsVR && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 turn) && Mathf.Abs(turn.x) > .75f && Time.unscaledTime > nextSnap)
        { transform.Rotate(0, Mathf.Sign(turn.x) * 30, 0); nextSnap = Time.unscaledTime + .35f; }
        Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        Vector3 velocity = Vector3.ClampMagnitude(forward * move.y + Vector3.Cross(Vector3.up, forward) * move.x, 1) * speed;
        gravity = motor.isGrounded ? -1 : Mathf.Max(-15, gravity - 15 * Time.deltaTime);
        velocity.y = gravity;
        Move(velocity * Time.deltaTime);
    }
    void ReadControllerActions(UnityEngine.XR.InputDevice right, UnityEngine.XR.InputDevice left)
    {
        RightAPressed = RightBPressed = LeftXHeld = RightHandFlicked = false;
        if (!IsVR || !ControlsFocused)
        {
            faceButtonsReady = hasFlickSample = false;
            return;
        }
        LeftXHeld = left.TryGetFeatureValue(CommonUsages.primaryButton, out bool x) && x;
        if (!right.isValid || right != previousRightDevice)
        {
            faceButtonsReady = hasFlickSample = false;
            previousRightDevice = right;
            if (!right.isValid) return;
        }
        bool hasA = right.TryGetFeatureValue(CommonUsages.primaryButton, out bool a);
        right.TryGetFeatureValue(CommonUsages.secondaryButton, out bool b);
        RightAPressed = faceButtonsReady && a && !previousA;
        RightBPressed = faceButtonsReady && b && !previousB;
        previousA = a; previousB = b; faceButtonsReady = hasA;
        RightHandFlicked = ReadFlick(right);
    }
    bool ReadFlick(UnityEngine.XR.InputDevice right)
    {
        if (!TrackedPosition(head, InputTrackingState.Position, out var headPosition) ||
            !TrackedPosition(right, InputTrackingState.Position | InputTrackingState.Rotation, out var hand) ||
            !right.TryGetFeatureValue(CommonUsages.deviceRotation, out var rotation))
        {
            hasFlickSample = false;
            return false;
        }
        Vector3 relative = hand - headPosition;
        float now = Time.unscaledTime, elapsed = now - lastFlickSample;
        lastFlickSample = now;
        // Some runtimes hold their last valid pose across an interruption and
        // resume at a different position without announcing a disconnected device.
        bool jumped = (hand - previousHand).sqrMagnitude > .35f * .35f || Quaternion.Angle(previousRotation, rotation) > 105f;
        previousHand = hand; previousRotation = rotation;
        if (!hasFlickSample || elapsed > .35f || jumped)
        {
            smoothedHand = hand; smoothedRelativeHand = relative; smoothedRotation = rotation;
            hasFlickSample = flickArmed = true;
            return false;
        }
        // A quick wrist turn or hand movement produces one gesture. Whole-body
        // movement and head motion alone cancel out in one of these two spaces.
        float travel = Mathf.Min(Vector3.Distance(hand, smoothedHand), Vector3.Distance(relative, smoothedRelativeHand));
        float turn = Quaternion.Angle(rotation, smoothedRotation);
        float blend = 1 - Mathf.Exp(-elapsed / .10f);
        smoothedHand = Vector3.Lerp(smoothedHand, hand, blend);
        smoothedRelativeHand = Vector3.Lerp(smoothedRelativeHand, relative, blend);
        smoothedRotation = Quaternion.Slerp(smoothedRotation, rotation, blend);
        if (travel < .025f && turn < 10f) flickArmed = true;
        float travelThreshold = Mathf.Max(.085f, .65f * elapsed);
        float turnThreshold = Mathf.Max(32f, 190f * elapsed);
        if (!flickArmed || (travel < travelThreshold && turn < turnThreshold)) return false;
        flickArmed = false;
        return true;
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
