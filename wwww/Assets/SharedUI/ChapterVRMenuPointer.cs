using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.InputSystem.XR;
using UnityEngine.InputSystem.Controls;
using InputTrackingState = UnityEngine.XR.InputTrackingState;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.OpenXR;

// The story scenes drive their own cameras without an XR Origin. Cast against their
// actual world-space canvas, in the same calibrated tracking space as the camera.
[DisallowMultipleComponent, RequireComponent(typeof(Canvas)), DefaultExecutionOrder(-210)]
public sealed class ChapterVRMenuPointer : MonoBehaviour
{
    internal Chapter1PlayerScale PlayerSpace { get; set; }
    Transform trackingSpace;
    Vector3 menuPalm, menuEmitter;
    readonly ChapterVRHandInput controllerInput = new ChapterVRHandInput();
    internal bool HoldingSelection => left.pressed || right.pressed;
    internal float Reach { get; set; } = 5f;
    internal float UnitsPerMetre { get; set; } = 1f;
    const InputTrackingState PoseTracked = InputTrackingState.Position | InputTrackingState.Rotation;
    static readonly InputFeatureUsage<Vector3> AimPosition = new InputFeatureUsage<Vector3>("PointerPosition");
    static readonly InputFeatureUsage<Quaternion> AimRotation = new InputFeatureUsage<Quaternion>("PointerRotation");
    static readonly InputFeatureUsage<InputTrackingState> AimState = new InputFeatureUsage<InputTrackingState>("PointerTrackingState");
    internal static readonly Color IdleColor = new Color(.38f, .89f, 1f);
    internal static readonly Color HoverColor = new Color(1f, .82f, .38f);

    sealed class Hand
    {
        public readonly XRNode node;
        public readonly List<Vector3> points = new List<Vector3> { Vector3.zero, Vector3.zero };
        public TrackedDeviceEventData pointer;
        public LineRenderer line, ring;
        public Selectable hover, pressed;
        public Transform menuController;
        public InputDevice device;
        public bool down, armed;
        public Hand(XRNode node) { this.node = node; }
    }

    readonly Hand left = new Hand(XRNode.LeftHand), right = new Hand(XRNode.RightHand);
    readonly List<RaycastResult> hits = new List<RaycastResult>();
    static readonly Vector2[] Circle = CreateCircle();
    Selectable[] controls = new Selectable[16];
    Canvas board;
    EventSystem events;
    TrackedDeviceGraphicRaycaster caster;
    Material lineMaterial;
    readonly HashSet<Selectable> typingKeys = new HashSet<Selectable>();
    Selectable lastClicked;
    int lastClickFrame = -1;
    static int rightUIFrame = -1, trackedFrame = -1;
    public static bool OwnsRightTrigger => rightUIFrame == Time.frameCount;
    public static bool HasTrackedHand => trackedFrame == Time.frameCount;
    // In-world prompts light the ray only when the hand points near them.
    readonly HashSet<Selectable> contextualButtons = new HashSet<Selectable>();
    readonly List<RectTransform> visibleContextButtons = new List<RectTransform>();
    Selectable pauseButton;

    public void RegisterContextButton(Selectable button)
    {
        if (button) contextualButtons.Add(button);
    }

    internal void RegisterPauseButton(Selectable button)
    {
        RegisterContextButton(button);
        pauseButton = button;
    }

    public void UnregisterContextButton(Selectable button)
    {
        contextualButtons.Remove(button);
        if (pauseButton == button) pauseButton = null;
    }

    // Two hands may hold different phonetic keys. Menu actions still take one press at a time.
    public void RegisterTypingKey(Selectable key)
    {
        if (key) typingKeys.Add(key);
    }

    bool CanPress(Selectable target, Hand other)
    {
        bool typing = typingKeys.Contains(target);
        if (other.pressed && (!typing || other.pressed == target || !typingKeys.Contains(other.pressed))) return false;
        return lastClickFrame != Time.frameCount || (typing && lastClicked != target && typingKeys.Contains(lastClicked));
    }

    public static ChapterVRMenuPointer For(Canvas canvas)
    {
        return canvas.TryGetComponent<ChapterVRMenuPointer>(out var pointer)
            ? pointer : canvas.gameObject.AddComponent<ChapterVRMenuPointer>();
    }

    internal void BindMenuControllers(Transform origin, Transform leftController, Transform rightController,
        Vector3 palmInModel, Vector3 emitterInModel)
    {
        trackingSpace = origin;
        menuPalm = palmInModel;
        menuEmitter = emitterInModel;
        left.menuController = leftController;
        right.menuController = rightController;
    }

    void Awake() => board = GetComponent<Canvas>();

    void OnEnable() => Application.onBeforeRender += RefreshLines;

    [BeforeRenderOrder(300)]
    void RefreshLines()
    {
        if (PlayerSpace || trackingSpace) UpdatePointers(false);
    }

    internal bool IsExitPointer { get; set; }
    static int exitLeft=-1,exitRight=-1;
    internal void UpdateExitRays() => UpdatePointers(true);
    void Update() { if(!IsExitPointer)UpdatePointers(true); }

    void UpdatePointers(bool dispatch)
    {
        if (!IsExitPointer && ChapterExitMenu.BlocksInput)
        {
            if(dispatch)ClearHands();
            return;
        }
        var camera = board.worldCamera;
        Pose head = Pose.identity;
        if (board.renderMode != RenderMode.WorldSpace || !board.isActiveAndEnabled || !camera ||
            !EventSystem.current || !OpenXRUtility.IsSessionFocused ||
            (PlayerSpace ? !PlayerSpace.HasHeadset : !TryGripPose(InputDevices.GetDeviceAtXRNode(XRNode.Head), out head)))
        {
            if (dispatch) ClearHands();
            else { Hide(left); Hide(right); SetModelActive(left, false); SetModelActive(right, false); }
            return;
        }
        if (events != EventSystem.current)
        {
            if (!dispatch) return;
            ClearHands();
            events = EventSystem.current;
            left.pointer = Pointer(left, -101);
            right.pointer = Pointer(right, -102);
        }
        bool modal = HasMenuControl();
        Quaternion trackingRotation = camera.transform.rotation * Quaternion.Inverse(head.rotation);
        UpdateHand(left, right, head.position, trackingRotation, camera, modal, dispatch);
        if (isActiveAndEnabled) UpdateHand(right, left, head.position, trackingRotation, camera, modal, dispatch);
    }

    TrackedDeviceEventData Pointer(Hand hand, int id) => new TrackedDeviceEventData(events)
    {
        pointerId = id, layerMask = ~0, rayPoints = hand.points, button = PointerEventData.InputButton.Left
    };

    bool HasMenuControl()
    {
        visibleContextButtons.Clear();
        bool modal = false;
        int count = Selectable.allSelectableCount;
        if (controls.Length < count) controls = new Selectable[count];
        count = Selectable.AllSelectablesNoAlloc(controls);
        for (int i = 0; i < count; ++i)
        {
            var item = controls[i];
            if (!Available(item) || item.targetGraphic.canvas != board) continue;
            if (contextualButtons.Contains(item)) visibleContextButtons.Add((RectTransform)item.transform);
            else modal = true;
        }
        return modal;
    }

    static bool Available(Selectable item) => item && item.isActiveAndEnabled && item.IsInteractable() &&
        item.targetGraphic && item.targetGraphic.isActiveAndEnabled && item.targetGraphic.raycastTarget;

    static bool TryGripPose(InputDevice device, out Pose pose)
    {
        pose = Pose.identity;
        return device.isValid && (!device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || tracked) &&
            (!device.TryGetFeatureValue(CommonUsages.trackingState, out var state) || (state & PoseTracked) == PoseTracked) &&
            device.TryGetFeatureValue(CommonUsages.devicePosition, out pose.position) &&
            device.TryGetFeatureValue(CommonUsages.deviceRotation, out pose.rotation);
    }

    static bool TryAimPose(InputDevice device, out Pose pose)
    {
        if (!TryGripPose(device, out pose)) return false;
        if ((!device.TryGetFeatureValue(AimState, out var state) || (state & PoseTracked) == PoseTracked) &&
            device.TryGetFeatureValue(AimPosition, out var origin) && device.TryGetFeatureValue(AimRotation, out var rotation) &&
            Quaternion.Dot(rotation, rotation) > .9f)
            pose = new Pose(origin, rotation);
        return true;
    }

    internal static bool TryDevicePose(InputDevice device, bool aim, out Pose pose)
    {
        if (!TryGripPose(device, out pose)) return false;
        if (!aim || !device.TryGetFeatureValue(AimPosition, out var origin)) return true;
        if ((device.TryGetFeatureValue(AimState, out var state) && (state & PoseTracked) != PoseTracked)
            || !device.TryGetFeatureValue(AimRotation, out var direction) || Quaternion.Dot(direction, direction) < .9f) return false;
        pose = new Pose(origin, direction);
        return true;
    }

    void RaycastUI(Hand hand)
    {
        if (!Available(pauseButton))
        {
            caster.Raycast(hand.pointer, hits);
            return;
        }

        // Double the hit height. Only the hand holding pause gets extra room to drift.
        var graphic = pauseButton.targetGraphic;
        var padding = graphic.raycastPadding;
        float halfHeight = graphic.rectTransform.rect.height * .5f;
        float drift = hand.pressed == pauseButton ? halfHeight : 0f;
        float vertical = halfHeight + drift;
        // Scope padding to this XR ray so mouse clicks and the other hand stay independent.
        graphic.raycastPadding = padding - new Vector4(drift, vertical, drift, vertical);
        try { caster.Raycast(hand.pointer, hits); }
        finally { graphic.raycastPadding = padding; }
    }

    void UpdateHand(Hand hand, Hand other, Vector3 head, Quaternion rotation, Camera camera, bool modal, bool dispatch)
    {
        if(!IsExitPointer && (hand==right?exitRight:exitLeft)==Time.frameCount)
        {
            if(dispatch)Clear(hand,other);
            else Hide(hand);
            return;
        }
        var device = InputDevices.GetDeviceAtXRNode(hand.node);
        if (device != hand.device)
        {
            if (!dispatch) { Hide(hand); return; }
            Clear(hand, other);
            hand.device = device;
        }
        Vector3 origin, direction, start;
        if (PlayerSpace && PlayerSpace.TryPointer(hand.node, out var aim, out start))
        {
            origin = aim.origin;
            direction = aim.direction;
        }
        else if (trackingSpace)
        {
            bool hasGrip = controllerInput.LocalPose(hand.node, false, out var grip);
            SetModelActive(hand, hasGrip);
            if (hasGrip && hand.menuController)
                hand.menuController.SetPositionAndRotation(trackingSpace.TransformPoint(grip.position - grip.rotation * menuPalm),
                    trackingSpace.rotation * grip.rotation);
            if (!hasGrip || !controllerInput.LocalPose(hand.node, true, out var menuAim))
            {
                if (dispatch) Clear(hand, other); else Hide(hand);
                return;
            }
            origin = trackingSpace.TransformPoint(menuAim.position);
            direction = trackingSpace.rotation * menuAim.rotation * Vector3.forward;
            start = hand.menuController ? hand.menuController.TransformPoint(menuEmitter) : origin;
        }
        else if (!PlayerSpace && TryAimPose(device, out var pose))
        {
            start = origin = camera.transform.position + rotation * ((pose.position - head) * UnitsPerMetre);
            direction = rotation * pose.rotation * Vector3.forward;
        }
        else
        {
            if (dispatch) Clear(hand, other); else Hide(hand);
            return;
        }
        if (dispatch) trackedFrame = Time.frameCount;
        float reach = Reach * UnitsPerMetre;
        Vector3 end = origin + direction * reach;
        Selectable target = null;
        bool show = modal;
        if (modal || visibleContextButtons.Count > 0)
        {
            if (!caster)
            {
                caster = board.GetComponent<TrackedDeviceGraphicRaycaster>();
                if (!caster) caster = board.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            }
            var plane = new Plane(board.transform.forward, board.transform.position);
            if (plane.Raycast(new Ray(origin, direction), out var distance) && distance <= reach)
                end = origin + direction * distance;
            hand.points[0] = origin;
            hand.points[1] = origin + direction * reach;
            hits.Clear();
            RaycastUI(hand);
            if (hits.Count > 0)
            {
                var hit = hits[0];
                var item = hit.gameObject.GetComponentInParent<Selectable>();
                if (Available(item))
                {
                    target = item;
                    end = hit.worldPosition;
                    hand.pointer.position = hit.screenPosition;
                }
                hand.pointer.pointerCurrentRaycast = hit;
            }
            else hand.pointer.pointerCurrentRaycast = default;
            if (!modal && !target)
                foreach (var rect in visibleContextButtons)
                {
                    if (Vector3.Angle(direction, rect.TransformPoint(rect.rect.center) - origin) >= 14f) continue;
                    show = true;
                    break;
                }
        }
        if (!dispatch)
        {
            Draw(hand, start, end, show || target, Available(target));
            return;
        }
        if(IsExitPointer && (target || hand.pressed))
        {
            if(hand==right)exitRight=Time.frameCount;
            else exitLeft=Time.frameCount;
        }
        SetHover(hand, other, target);
        bool down = PlayerSpace ? PlayerSpace.TriggerDown(hand.node, hand.down)
            : trackingSpace ? controllerInput.TriggerDown(hand.node, hand.down)
            : device.TryGetFeatureValue(CommonUsages.triggerButton, out bool click) ? click
            : device.TryGetFeatureValue(CommonUsages.trigger, out float value) && value >= (hand.down ? .45f : .7f);
        if (down && (target || modal || hand.pressed) && hand == right) rightUIFrame = Time.frameCount;
        if (hand.pressed && !Available(hand.pressed)) Release(hand, false);
        if (down && !hand.down && hand.armed && target && CanPress(target, other))
        {
            hand.pressed = target;
            var data = hand.pointer;
            data.pressPosition = data.position;
            data.pointerPressRaycast = data.pointerCurrentRaycast;
            data.pointerPress = data.rawPointerPress = target.gameObject;
            data.clickCount = 1;
            data.eligibleForClick = true;
            ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerDownHandler);
        }
        if (!down && hand.down && hand.pressed) Release(hand, hand.pressed == target);
        // A chapter click can disable this pointer synchronously as the loading board opens.
        if (!isActiveAndEnabled) return;
        hand.down = down;
        hand.armed = !down;
        Draw(hand, start, end, show || target, Available(target));
    }

    void SetHover(Hand hand, Hand other, Selectable target)
    {
        if (hand.hover == target) return;
        if (hand.hover && hand.hover != other.hover)
            ExecuteEvents.Execute(hand.hover.gameObject, hand.pointer, ExecuteEvents.pointerExitHandler);
        hand.hover = target;
        hand.pointer.pointerEnter = target ? target.gameObject : null;
        if (target && target != other.hover)
            ExecuteEvents.Execute(target.gameObject, hand.pointer, ExecuteEvents.pointerEnterHandler);
    }

    internal XRNode ClickHand { get; private set; }

    void Release(Hand hand, bool click)
    {
        var item = hand.pressed;
        hand.pressed = null;
        if (item)
        {
            ExecuteEvents.Execute(item.gameObject, hand.pointer, ExecuteEvents.pointerUpHandler);
            if (click && Available(item))
            {
                lastClickFrame = Time.frameCount;
                lastClicked = item;
                ClickHand = hand.node;
                ExecuteEvents.Execute(item.gameObject, hand.pointer, ExecuteEvents.pointerClickHandler);
            }
        }
        hand.pointer.eligibleForClick = false;
        hand.pointer.pointerPress = hand.pointer.rawPointerPress = null;
    }

    static Vector2[] CreateCircle()
    {
        var points = new Vector2[20];
        for (int i = 0; i < points.Length; ++i)
        {
            float angle = 2f * Mathf.PI * i / points.Length;
            points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return points;
    }

    LineRenderer MakeLine(string label, int count, float width, bool loop)
    {
        if (!lineMaterial) lineMaterial = new Material(Resources.Load<Shader>("DialogueUI/ReadableUI"))
        { renderQueue = 4010, hideFlags = HideFlags.HideAndDontSave };
        var go = new GameObject(label) { layer = board.gameObject.layer };
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = lineMaterial;
        line.useWorldSpace = true;
        line.positionCount = count;
        line.loop = loop;
        line.startWidth = line.endWidth = width * UnitsPerMetre;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = board.sortingOrder + 1;
        return line;
    }

    void Draw(Hand hand, Vector3 origin, Vector3 end, bool visible, bool hit)
    {
        if (!visible) { Hide(hand); return; }
        if (!hand.line) hand.line = MakeLine(hand.node + " UI ray", 2, .006f, false);
        var color = hand.pressed ? Color.white : hit ? HoverColor : IdleColor;
        hand.line.enabled = true;
        hand.line.startColor = hand.line.endColor = color;
        hand.line.SetPosition(0, origin);
        hand.line.SetPosition(1, end);
        if (hit)
        {
            if (!hand.ring) hand.ring = MakeLine(hand.node + " UI cursor", Circle.Length, .0035f, true);
            hand.ring.enabled = true;
            hand.ring.startColor = hand.ring.endColor = color;
            float radius = .015f * UnitsPerMetre;
            Vector3 across = board.transform.right * radius, up = board.transform.up * radius;
            for (int i = 0; i < Circle.Length; ++i)
                hand.ring.SetPosition(i, end + across * Circle[i].x + up * Circle[i].y);
        }
        else if (hand.ring) hand.ring.enabled = false;
    }

    static void Hide(Hand hand)
    {
        if (hand.line) hand.line.enabled = false;
        if (hand.ring) hand.ring.enabled = false;
    }

    void Clear(Hand hand, Hand other)
    {
        if (hand.pointer != null)
        {
            if (hand.pressed) Release(hand, false);
            SetHover(hand, other, null);
        }
        hand.armed = hand.down = false;
        Hide(hand);
    }

    static void SetModelActive(Hand hand, bool active)
    {
        if (hand.menuController && hand.menuController.gameObject.activeSelf != active)
            hand.menuController.gameObject.SetActive(active);
    }

    void ClearHands()
    {
        Clear(left, right);
        Clear(right, left);
        SetModelActive(left, false);
        SetModelActive(right, false);
    }
    void OnDisable()
    {
        Application.onBeforeRender -= RefreshLines;
        ClearHands();
    }
    void OnDestroy() { if (lineMaterial) Destroy(lineMaterial); }
}

internal sealed class ChapterVRHandInput
{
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

    internal bool LocalPose(XRNode node, bool aim, out Pose pose)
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
}
