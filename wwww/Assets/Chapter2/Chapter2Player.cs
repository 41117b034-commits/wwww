using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;

// Metre-scale player shared by keyboard/mouse and tracked XR devices.
[DefaultExecutionOrder(-100)]
public sealed class Chapter2Player : MonoBehaviour
{
    public Camera view;
    public bool canMove;
    public bool canLook = true;
    public float speed = 2.6f;
    public Chapter2RouteGuide routeGuide;
    public Chapter2WorldBoundary worldBoundary;
    public bool IsVR { get; private set; }
    public bool RightPrimaryPressed { get; private set; }
    public bool LeftPrimaryPressed { get; private set; }
    public Chapter2Exploration Exploration { private get; set; }
    public bool PrimaryPressed { get; private set; }
    public bool SecondaryPressed { get; private set; }
    public bool ActionPressed { get; private set; }
    public bool HandRaised { get; private set; }
    CharacterController motor;
    Vector3 desktopEye;
    UnityEngine.XR.InputDevice head;
    Vector3 trackedHead;
    bool hasHeadPosition;
    float pitch, gravity, nextSnap;
    bool previousTrigger, previousPrimary, previousSecondary;
    bool conversationView;
    Vector3 beforeChatPosition, beforeChatViewPosition;
    Quaternion beforeChatRotation, beforeChatViewRotation;
    float beforeChatPitch;
    public static bool Key(KeyControlName k)
    {
        var b = Keyboard.current;
        if (b == null) return false;
        switch(k) { case KeyControlName.One: return b.digit1Key.wasPressedThisFrame; case KeyControlName.Two: return b.digit2Key.wasPressedThisFrame; case KeyControlName.E: return b.eKey.wasPressedThisFrame; case KeyControlName.P: return b.pKey.wasPressedThisFrame; default: return b.spaceKey.wasPressedThisFrame; }
    }
    public enum KeyControlName { One, Two, E, Space, P }
    void Awake()
    {
        motor = GetComponent<CharacterController>();
        if (!view) view = GetComponentInChildren<Camera>();
        desktopEye = view.transform.localPosition;
    }
    void OnEnable()
    {
        // The player supplies the corrected pose for both game logic and stereo rendering.
        XRDevice.DisableAutoXRCameraTracking(view, true);
        Application.onBeforeRender += ApplyHeadPose;
        UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand).TryGetFeatureValue(CommonUsages.primaryButton, out previousPrimary);
        UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(CommonUsages.primaryButton, out previousSecondary);
    }
    void OnDisable()
    {
        Application.onBeforeRender -= ApplyHeadPose;
        if (view) XRDevice.DisableAutoXRCameraTracking(view, false);
    }
    void Start()
    {
        if (!worldBoundary) worldBoundary = GetComponent<Chapter2WorldBoundary>();
        if (!worldBoundary) worldBoundary = gameObject.AddComponent<Chapter2WorldBoundary>();
        worldBoundary.Initialize(this);
    }
    void Update()
    {
        head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (IsVR != head.isValid)
        {
            IsVR = head.isValid;
            view.transform.localPosition = desktopEye;
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
        ApplyHeadPose();
        var right = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var left = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        right.TryGetFeatureValue(CommonUsages.triggerButton, out bool trigger);
        right.TryGetFeatureValue(CommonUsages.primaryButton, out bool primary);
        left.TryGetFeatureValue(CommonUsages.primaryButton, out bool secondary);
        RightPrimaryPressed = primary && !previousPrimary;
        LeftPrimaryPressed = secondary && !previousSecondary;
        PrimaryPressed = Key(KeyControlName.One) || RightPrimaryPressed;
        SecondaryPressed = Key(KeyControlName.Two) || LeftPrimaryPressed;
        ActionPressed = Key(KeyControlName.E) || Key(KeyControlName.Space) || (trigger && !previousTrigger);
        previousTrigger = trigger; previousPrimary = primary; previousSecondary = secondary;
        HandRaised = hasHeadPosition && right.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 hand) && hand.y > trackedHead.y + 0.1f;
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
            bool aSkips = Exploration && Exploration.Active && Exploration.allowSkipExploration;
            bool moveLeft = k.leftArrowKey.isPressed || (k.aKey.isPressed && !aSkips);
            move = new Vector2((k.dKey.isPressed?1:0)-(moveLeft?1:0), (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
        }
        if (IsVR && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 axis)) move += axis;
        if (IsVR && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 turn) && Mathf.Abs(turn.x) > 0.75f && Time.unscaledTime > nextSnap)
        { transform.Rotate(0, Mathf.Sign(turn.x) * 30, 0); nextSnap = Time.unscaledTime + 0.35f; }
        Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        Vector3 velocity = (forward * move.y + Vector3.Cross(Vector3.up, forward) * move.x);
        velocity = Vector3.ClampMagnitude(velocity, 1) * speed;
        gravity = motor.isGrounded ? -1 : Mathf.Max(-15, gravity - 15 * Time.deltaTime);
        velocity.y = gravity; Move(velocity * Time.deltaTime);
    }
    void ApplyHeadPose()
    {
        hasHeadPosition = false;
        if (!IsVR || !head.isValid) return;
        if (head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) return;
        bool hasState = head.TryGetFeatureValue(CommonUsages.trackingState, out var state);
        if ((!hasState || (state & InputTrackingState.Rotation) != 0) &&
            head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
            view.transform.localRotation = rotation;

        var origin = head.subsystem?.GetTrackingOriginMode() ?? TrackingOriginModeFlags.Unknown;
        if (origin == TrackingOriginModeFlags.Unknown || (hasState && (state & InputTrackingState.Position) == 0) ||
            !head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position)) return;
        // Floor poses already include the wearer's height. Device poses are offsets from the headset origin.
        trackedHead = position;
        hasHeadPosition = true;
        if ((origin & TrackingOriginModeFlags.Floor) == 0) position.y += desktopEye.y;
        view.transform.localPosition = position;
    }
    public bool TryGetHandPose(XRNode node, out Pose pose)
    {
        pose = Pose.identity;
        if (!hasHeadPosition) return false;
        var hand = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
        if (!hand.isValid || (hand.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked))
            return false;
        bool hasState = hand.TryGetFeatureValue(CommonUsages.trackingState, out var state);
        if ((hasState && (state & InputTrackingState.Position) == 0) ||
            !hand.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position)) return false;
        pose.position = position + (view.transform.localPosition - trackedHead);
        if ((!hasState || (state & InputTrackingState.Rotation) != 0) &&
            hand.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation)) pose.rotation = rotation;
        return true;
    }
    public void Move(Vector3 motion)
    {
        if(!motor||!motor.enabled||!canMove)return;
        Vector3 next=transform.position+motion;
        if(routeGuide)next=routeGuide.Constrain(transform.position,next);
        if(worldBoundary && worldBoundary.enabled)next=worldBoundary.Constrain(transform.position,next);
        motor.Move(next-transform.position);
    }
    public void RestoreGroundPosition(Vector3 position)
    {
        if (motor) motor.enabled = false;
        if (IsVR && worldBoundary && worldBoundary.GroundHeight(position, out float floor)) position.y = floor;
        transform.position = position; gravity = 0;
        if (motor) motor.enabled = true;
    }
    public void Warp(Vector3 position, Vector3 lookAt)
    {
        Vector3 forward = Vector3.ProjectOnPlane(lookAt-position, Vector3.up);
        if (forward.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(forward);
        if (!IsVR) { pitch = 0; view.transform.localPosition = desktopEye; view.transform.localRotation = Quaternion.identity; }
        RestoreGroundPosition(position);
    }
    public void WarpViewToGround(Vector3 eyePoint, Vector3 lookAt)
    {
        // A film camera may be below a standing person's eyes. Place the rig on the forest floor.
        // Account for room-scale movement so re-framing from the current eyes never adds the head offset twice.
        Vector3 forward = Vector3.ProjectOnPlane(lookAt - eyePoint, Vector3.up);
        if (forward.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(forward);
        Vector3 eyeOffset = Vector3.ProjectOnPlane(view.transform.position - transform.position, Vector3.up);
        RestoreGroundPosition(eyePoint - eyeOffset);
    }
    public void FocusOn(Vector3 target)
    {
        if(IsVR)return;
        Vector3 direction=target-view.transform.position;
        transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(direction,Vector3.up));
        pitch=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
        view.transform.localRotation=Quaternion.Euler(pitch,0,0);
    }

    // A temporary conversation shot. Keep the exploration position and restore it
    // on exit; opening a chat must not permanently move either person.
    public void BeginConversationView(Transform person, float eyeHeight)
    {
        EndConversationView();
        beforeChatPosition=transform.position; beforeChatRotation=transform.rotation;
        beforeChatViewPosition=view.transform.localPosition; beforeChatViewRotation=view.transform.localRotation;
        beforeChatPitch=pitch; conversationView=true;
        Vector3 away=Vector3.ProjectOnPlane(view.transform.position-person.position,Vector3.up).normalized;
        if(away.sqrMagnitude<.01f)away=-Vector3.ProjectOnPlane(view.transform.forward,Vector3.up).normalized;
        Vector3 eyes=person.position+Vector3.up*eyeHeight;
        Vector3 shot=eyes+away*2.35f;
        // Keep a consistent distance, selecting another side if a tree blocks it.
        foreach(float angle in new[]{0f,30f,-30f,60f,-60f,90f,-90f,180f})
        {
            Vector3 direction=Quaternion.AngleAxis(angle,Vector3.up)*away;
            Vector3 candidate=eyes+direction*2.35f;
            bool blocked=false;
            foreach(var hit in Physics.SphereCastAll(eyes+direction*.45f,.16f,direction,1.9f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(person)&&!hit.transform.IsChildOf(transform)){blocked=true;break;}
            if(blocked)continue;
            shot=candidate;break;
        }
        if(IsVR)
        {
            // Move the rig origin, while preserving the tracked head orientation.
            RestoreGroundPosition(transform.position+Vector3.ProjectOnPlane(shot-view.transform.position,Vector3.up));
        }
        else
        {
            view.transform.position=shot;
            view.transform.rotation=Quaternion.LookRotation(eyes-Vector3.up*.40f-shot);
        }
    }
    public void EndConversationView()
    {
        if(!conversationView)return;
        conversationView=false;
        RestoreGroundPosition(beforeChatPosition);transform.rotation=beforeChatRotation;
        if (!IsVR)
        {
            view.transform.localPosition=beforeChatViewPosition;view.transform.localRotation=beforeChatViewRotation;
        }
        pitch=beforeChatPitch;
    }
}
