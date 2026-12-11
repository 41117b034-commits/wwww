using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRInputDevices = UnityEngine.XR.InputDevices;
using XRUsages = UnityEngine.XR.CommonUsages;

// A self-contained walking rig. No chapter progress or dialogue is stored here.
[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(-100)]
public sealed class Chapter4Player : MonoBehaviour
{
    public const float WalkSpeed = 2.4f;
    public Camera view;
    public float speed = WalkSpeed;
    public bool canMove = true;
    public bool canLook = true;
    public float mouseSensitivity = .08f;
    public bool IsVR { get; private set; }
    public bool MenuPressed { get; private set; }
    public bool SubmitPressed { get; private set; }
    public ChapterVRButtons Buttons { get; } = new ChapterVRButtons();
    int choiceFrame = -1;
    internal bool ChoseThisFrame => choiceFrame == Time.frameCount;
    public int ReadChoice()
    {
        if (choiceFrame == Time.frameCount) return 0;
        int choice = Buttons.XPressed ? 1 : Buttons.APressed ? 2 : 0;
        if (choice != 0) choiceFrame = Time.frameCount;
        return choice;
    }
    public bool InteractPressed { get; private set; }
    public bool MoveStonePressed { get; private set; }
    public bool RetryPressed { get; private set; }
    public bool ContactPressed { get; private set; }
    public bool FirePressed { get; private set; }
    public bool KnifePressed { get; private set; }
    bool InputFocused => IsVR ? UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused : focused;
    internal bool AcceptsWeaponMotion => InputFocused && canMove && !ChapterVRMenuPointer.OwnsRightTrigger;
    public bool ReloadPressed { get; private set; }
    public bool AimHeld { get; private set; }
    public bool IsGrounded => motor && motor.enabled && motor.isGrounded;
    public CharacterController Motor => motor;
    public Vector3 InteractionFeet
    {
        get
        {
            Vector3 feet = transform.position;
            if (!IsVR || !view || calibratedOrigin == TrackingOriginModeFlags.Unknown) return feet;
            Vector3 eye = view.transform.position;
            return new Vector3(eye.x, feet.y, eye.z);
        }
    }
    public Chapter4Evacuation Evacuation { get; set; }
    public bool IsBracing { get; private set; }
    public float CurrentSpeed => speed * (Evacuation ? 1.15f : 1) * (IsBracing ? .55f : 1);

    CharacterController motor;
    ChapterPlayerCrouch crouch;
    Vector3 desktopEyePosition;
    float pitch, verticalSpeed, nextSnapTime, collapseWeight;
    bool focused = true, previousMenu, previousTrigger;
    int ignoreLookThroughFrame;
    UnityEngine.XR.InputDevice head;
    XRInputSubsystem trackingSubsystem;
    TrackingOriginModeFlags calibratedOrigin;
    float trackingHeightOffset;

    void Awake()
    {
        motor = GetComponent<CharacterController>();
        crouch = new ChapterPlayerCrouch(motor);
        if (!view) view = GetComponentInChildren<Camera>();
        if (view)
        {
            desktopEyePosition = view.transform.localPosition;
            pitch = Mathf.DeltaAngle(0, view.transform.localEulerAngles.x);
        }
        focused = Application.isFocused;
        ReleasePointer();
    }

    void OnEnable()
    {
        if (view) XRDevice.DisableAutoXRCameraTracking(view, true);
        Application.onBeforeRender += ApplyHeadPose;
    }

    void RefreshHead()
    {
        head = XRInputDevices.GetDeviceAtXRNode(XRNode.Head);
        var subsystem = head.isValid ? head.subsystem : null;
        if (subsystem != trackingSubsystem)
        {
            if (trackingSubsystem != null) trackingSubsystem.trackingOriginUpdated -= ResetOrigin;
            trackingSubsystem = subsystem;
            if (subsystem != null) subsystem.trackingOriginUpdated += ResetOrigin;
            ResetOrigin(subsystem);
        }
        if (IsVR != head.isValid)
        {
            IsVR = head.isValid;
            ReleasePointer();
            if (!IsVR && view)
                view.transform.SetLocalPositionAndRotation(desktopEyePosition, Quaternion.Euler(pitch, 0, 0));
        }
    }

    void ResetOrigin(XRInputSubsystem subsystem)
    {
        calibratedOrigin = TrackingOriginModeFlags.Unknown;
        ResetStoneThrow();
    }

    void ApplyHeadPose()
    {
        if (!view || !head.isValid || (head.TryGetFeatureValue(XRUsages.isTracked, out bool tracked) && !tracked)) return;
        bool hasState = head.TryGetFeatureValue(XRUsages.trackingState, out var state);
        if ((!hasState || (state & InputTrackingState.Rotation) != 0) &&
            head.TryGetFeatureValue(XRUsages.deviceRotation, out var rotation))
            view.transform.localRotation = rotation;
        var origin = trackingSubsystem?.GetTrackingOriginMode() ?? TrackingOriginModeFlags.Unknown;
        if (origin == TrackingOriginModeFlags.Unknown || (hasState && (state & InputTrackingState.Position) == 0) ||
            !head.TryGetFeatureValue(XRUsages.devicePosition, out var position)) return;
        if (origin != calibratedOrigin)
        {
            if ((origin & TrackingOriginModeFlags.Floor) != 0 && position.y < .25f) return;
            // Calibrate once. A seated start gets standing eye level, and
            // subsequent leaning and crouching keep their real displacement.
            trackingHeightOffset = desktopEyePosition.y - position.y;
            if ((origin & TrackingOriginModeFlags.Floor) != 0)
                trackingHeightOffset = Mathf.Max(0, trackingHeightOffset);
            calibratedOrigin = origin;
        }
        view.transform.localPosition = position + Vector3.up * (trackingHeightOffset - crouch.Drop);
    }

    public bool TryGetHandPose(XRNode node, out Pose pose)
    {
        pose = default;
        if (!IsVR || calibratedOrigin == TrackingOriginModeFlags.Unknown) return false;
        if (!TryGetTrackedPose(XRInputDevices.GetDeviceAtXRNode(node), out var grip)) return false;
        pose = new Pose(transform.TransformPoint(grip.position + Vector3.up * (trackingHeightOffset - crouch.Drop)), transform.rotation * grip.rotation);
        return true;
    }

    static bool TryGetTrackedPose(UnityEngine.XR.InputDevice device, out Pose pose)
    {
        pose = default;
        const InputTrackingState required = InputTrackingState.Position | InputTrackingState.Rotation;
        if (!device.isValid || (device.TryGetFeatureValue(XRUsages.isTracked, out bool tracked) && !tracked) ||
            (device.TryGetFeatureValue(XRUsages.trackingState, out var state) && (state & required) != required) ||
            !device.TryGetFeatureValue(XRUsages.devicePosition, out var p) ||
            !device.TryGetFeatureValue(XRUsages.deviceRotation, out var r)) return false;
        pose = new Pose(p, r);
        return true;
    }

    struct ThrowSample
    {
        public double time;
        public Vector3 hand, relativeToHead, forward;
    }

    readonly Queue<ThrowSample> throwSamples = new Queue<ThrowSample>(48);
    ThrowSample lastThrowSample;
    UnityEngine.XR.InputDevice throwHand;

    internal void ResetStoneThrow() => throwSamples.Clear();

    internal bool ReadStoneThrow(out Vector3 direction)
    {
        direction = Vector3.zero;
        var left = XRInputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (left != throwHand) { ResetStoneThrow(); throwHand = left; }
        if (!IsVR || !canMove || !InputFocused || MenuPressed || calibratedOrigin == TrackingOriginModeFlags.Unknown ||
            !TryGetTrackedPose(left, out var grip) || !TryGetTrackedPose(head, out var eye))
        {
            ResetStoneThrow();
            return false;
        }

        double now = Time.unscaledTimeAsDouble;
        var sample = new ThrowSample { time = now, hand = grip.position, relativeToHead = grip.position - eye.position,
            forward = Vector3.ProjectOnPlane(eye.rotation * Vector3.forward, Vector3.up).normalized };
        if (now - lastThrowSample.time > .16 || (sample.hand - lastThrowSample.hand).sqrMagnitude > .32f * .32f)
            ResetStoneThrow();
        while (throwSamples.Count > 0 && now - throwSamples.Peek().time > .32) throwSamples.Dequeue();

        // Tracking-space travel excludes stick movement. Arm extension excludes walking or leaning with the hand.
        if (throwSamples.Count >= 2 && Vector3.Dot(sample.hand - lastThrowSample.hand, sample.forward) > .001f)
        {
            foreach (var start in throwSamples)
            {
                double elapsed = now - start.time;
                if (elapsed < .04 || Vector3.Dot(start.forward, sample.forward) < .90f) continue;
                Vector3 travel = sample.hand - start.hand, extension = sample.relativeToHead - start.relativeToHead;
                float forward = Mathf.Min(Vector3.Dot(travel, start.forward), Vector3.Dot(extension, start.forward));
                if (forward < .16f || forward < .65f * Mathf.Max(travel.magnitude, extension.magnitude) ||
                    forward < .65f * elapsed || Vector3.Dot(lastThrowSample.hand - start.hand, start.forward) < .035f) continue;
                direction = transform.TransformDirection(extension.normalized);
                ResetStoneThrow();
                return true;
            }
        }
        throwSamples.Enqueue(sample);
        lastThrowSample = sample;
        return false;
    }

    void Update()
    {
        RefreshHead();
        var left = XRInputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        var right = XRInputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var keyboard = Keyboard.current;
        left.TryGetFeatureValue(XRUsages.menuButton, out bool leftMenu);
        right.TryGetFeatureValue(XRUsages.menuButton, out bool rightMenu);
        if (!right.TryGetFeatureValue(XRUsages.triggerButton, out bool trigger) && right.TryGetFeatureValue(XRUsages.trigger, out float pressure))
            trigger = pressure >= (previousTrigger ? .35f : .7f);
        bool menu = leftMenu || rightMenu;
        MenuPressed = (focused && keyboard?.escapeKey.wasPressedThisFrame == true) || (InputFocused && menu && !previousMenu);
        SubmitPressed = InputFocused && trigger && !previousTrigger && !ChapterVRMenuPointer.OwnsRightTrigger;
        Buttons.Read(IsVR && InputFocused, left, right);
        bool overUI = Cursor.lockState != CursorLockMode.Locked && EventSystem.current && EventSystem.current.IsPointerOverGameObject();
        InteractPressed = (focused && Keyboard.current?.eKey.wasPressedThisFrame == true) || Buttons.APressed;
        MoveStonePressed = canMove && (IsVR ? Buttons.XPressed : focused && keyboard?.xKey.wasPressedThisFrame == true);
        bool weaponInput = InputFocused && canMove && !menu && !MenuPressed && !overUI;
        FirePressed = weaponInput && (IsVR ? Buttons.APressed : Mouse.current?.rightButton.wasPressedThisFrame == true);
        KnifePressed = weaponInput && !IsVR && Mouse.current?.leftButton.wasPressedThisFrame == true;
        ReloadPressed = canMove && !MenuPressed && (IsVR ? Buttons.XPressed : focused && keyboard != null &&
            (keyboard.bKey.wasPressedThisFrame || keyboard.rKey.wasPressedThisFrame));
        AimHeld = weaponInput && (IsVR ? trigger && !ChapterVRMenuPointer.OwnsRightTrigger && (SubmitPressed || AimHeld) : Mouse.current?.leftButton.isPressed == true);
        crouch.Tick(InputFocused && canMove && !MenuPressed,
            IsVR && Buttons.BPressed, !IsVR && keyboard?.ctrlKey.isPressed == true);
        IsBracing = crouch.Lowered;
        if (IsVR) ApplyHeadPose();
        else if (view) view.transform.localPosition = desktopEyePosition - Vector3.up * (desktopEyePosition.y * .62f * collapseWeight + crouch.Drop);
        RetryPressed = focused && Keyboard.current?.rKey.wasPressedThisFrame == true;
        ContactPressed = canMove && (IsVR ? Buttons.YPressed : focused &&
            (Gamepad.current?.buttonNorth.wasPressedThisFrame == true || keyboard?.yKey.wasPressedThisFrame == true));
        previousMenu = menu;
        previousTrigger = trigger;
        if (!InputFocused || !view) return;

        // Escape releases the pointer before the controller opens its menu.
        if (MenuPressed) ReleasePointer();
        if ((!canMove && !canLook) || MenuPressed) return;

        var mouse = Mouse.current;
        if (!IsVR && canLook && mouse != null && !overUI)
        {
            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                ignoreLookThroughFrame = Time.frameCount + 1;
            }
            if (mouse.rightButton.wasPressedThisFrame)
                ignoreLookThroughFrame = Time.frameCount;
            if (Time.frameCount > ignoreLookThroughFrame &&
                (Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed))
            {
                float lookScale = AimHeld ? Mathf.Clamp01(Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad) / Mathf.Tan(30f * Mathf.Deg2Rad)) : 1f;
                Vector2 delta = mouse.delta.ReadValue() * (mouseSensitivity * lookScale);
                transform.Rotate(0, delta.x, 0);
                pitch = Mathf.Clamp(pitch - delta.y, -75, 75);
                view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
        }

        if (IsVR && canLook && right.TryGetFeatureValue(XRUsages.primary2DAxis, out Vector2 turn) &&
            Mathf.Abs(turn.x) > .75f && Time.unscaledTime >= nextSnapTime)
        {
            transform.Rotate(0, Mathf.Sign(turn.x) * 30, 0);
            nextSnapTime = Time.unscaledTime + .35f;
        }
        if (!canMove) return;
        Vector2 input = Vector2.zero;
        if (keyboard != null)
            input = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
        if (IsVR && left.TryGetFeatureValue(XRUsages.primary2DAxis, out Vector2 stick))
            input += stick.sqrMagnitude > .04f ? stick : Vector2.zero;
        Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = transform.forward;
        Vector3 velocity = Vector3.ClampMagnitude(forward * input.y + Vector3.Cross(Vector3.up, forward) * input.x, 1) * CurrentSpeed;
        verticalSpeed = IsGrounded ? -2 : Mathf.Max(-25, verticalSpeed - 20 * Time.deltaTime);
        velocity.y = verticalSpeed;
        Move(velocity * Time.deltaTime);
    }

    public void Move(Vector3 displacement)
    {
        if (canMove && motor && motor.enabled) motor.Move(Evacuation ? Evacuation.ConstrainPlayerStep(transform.position, displacement) : displacement);
    }

    public void SetInputEnabled(bool enabled) => SetInputEnabled(enabled, false);

    public void SetInputEnabled(bool enabled, bool allowLooking)
    {
        canMove = enabled;
        canLook = enabled || allowLooking;
        if (!enabled) { IsBracing = false; ResetStoneThrow(); }
        ignoreLookThroughFrame = Time.frameCount + 1;
        if (!canLook) ReleasePointer();
    }

    public void WatchTrail(Vector3 target)
    {
        SetInputEnabled(false, true);
        if (IsVR || !view) return;
        Vector3 direction = Vector3.ProjectOnPlane(target - view.transform.position, Vector3.up);
        if (direction.sqrMagnitude < .01f) return;
        transform.rotation = Quaternion.LookRotation(direction);
        pitch = 0;
        view.transform.localRotation = Quaternion.identity;
    }

    // Only the desktop eye lowers. XR tracking always owns the headset pose.
    public void SetCollapseVisual(float weight) { collapseWeight = Mathf.Clamp01(weight); }

    public void WarpTo(Transform destination, bool alignDesktopView = true)
    {
        if (!destination) return;
        if (!motor) motor = GetComponent<CharacterController>();
        bool wasEnabled = motor.enabled;
        motor.enabled = false;
        transform.position = destination.position;
        verticalSpeed = 0;
        // A headset can already be connected before the first Update.
        bool headsetConnected = XRInputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
        if (alignDesktopView && !headsetConnected)
        {
            transform.rotation = Quaternion.Euler(0, destination.eulerAngles.y, 0);
            pitch = 0;
            if (view) view.transform.localRotation = Quaternion.identity;
        }
        motor.enabled = wasEnabled;
        ignoreLookThroughFrame = Time.frameCount + 1;
    }

    public void ReleasePointer()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ignoreLookThroughFrame = Time.frameCount + 1;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        focused = hasFocus;
        if (!hasFocus) ResetStoneThrow();
        ReleasePointer();
    }

    void OnDisable()
    {
        Application.onBeforeRender -= ApplyHeadPose;
        if (trackingSubsystem != null) trackingSubsystem.trackingOriginUpdated -= ResetOrigin;
        trackingSubsystem = null;
        calibratedOrigin = TrackingOriginModeFlags.Unknown;
        ResetStoneThrow();
        if (view) XRDevice.DisableAutoXRCameraTracking(view, false);
        ReleasePointer();
    }
}
