using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using InputSystemHand = UnityEngine.InputSystem.XR.XRController;
using System.Collections.Generic;

public class PCPlayerController : MonoBehaviour
{
    [Header("移動設定")]
    public bool immediateMovementInput;
    public float walkSpeed = 3f;
    public float runSpeed = 6f;
    public float gravity = -9.81f;

    [Header("視角設定")]
    public Transform cameraTransform;
    public float mouseSensitivity = 2f;
    [Range(0f, 89f)] public float maxLookDown = 80f;

    public enum VRTurnMode { Smooth, Snap }
    [Header("VR 右手搖桿轉向")]
    public bool enableVRTurning = true;
    public VRTurnMode vrTurnMode = VRTurnMode.Smooth;
    [Tooltip("連續轉向速度，單位：度／秒。")]
    [Range(15f, 180f)] public float vrTurnSpeed = 60f;
    [Range(.05f, .8f)] public float vrTurnDeadzone = .2f;
    [Range(10f, 90f)] public float vrSnapAngle = 30f;
    public bool invertVRTurn;
    [Header("VR 輸入狀態（執行時查看）")]
    [SerializeField] private bool vrActive;
    [SerializeField] private bool rightStickDetected;
    [SerializeField] private Vector2 rightStickInput;
    public bool VRActive => vrActive;
    public bool RightStickDetected => rightStickDetected;
    public Vector2 RightStickInput => rightStickInput;
    [Header("VR 左手移動")]
    public bool enableVRMovement = true;
    public float vrMoveSpeed = 2f;
    [Range(.05f, .8f)] public float vrMoveDeadzone = .2f;
    [SerializeField] private bool leftStickDetected;
    [SerializeField] private Vector2 leftStickInput;
    readonly List<InputDevice> leftDevices = new List<InputDevice>();
    readonly List<InputDevice> rightDevices = new List<InputDevice>();
    InputSystemHand rightInputHand;
    Vector2Control rightThumbstick;
    internal bool MovementInputEnabled { get; set; } = true;
    float nextXRScan;
    bool snapLatched;

    private CharacterController controller;
    private float verticalVelocity;
    private float xRotation;

    void Start()
    {
        controller = GetComponent<CharacterController>();

        if (cameraTransform == null)
        {
            Camera cam = GetComponentInChildren<Camera>();
            if (cam != null)
            {
                cameraTransform = cam.transform;
            }
        }

        ReadXRInput();
        if (!vrActive)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void Update()
    {
        ReadXRInput();
        if (ChapterExitMenu.BlocksInput) return;
        if (vrActive) TurnVR();
        if (!MovementInputEnabled) return;
        if (!vrActive) Look();
        Move();

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (!vrActive && Input.GetMouseButtonDown(0))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    bool IsXRHeadActive()
    {
        return XRSettings.isDeviceActive || InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
    }
    void ReadXRInput()
    {
        if (Time.unscaledTime >= nextXRScan)
        {
            nextXRScan = Time.unscaledTime + .5f;
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Left | InputDeviceCharacteristics.Controller, leftDevices);
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller, rightDevices);
        }
        rightStickInput = Vector2.zero; rightStickDetected = false;
        var nodeDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        AccumulateRightAxis(nodeDevice);
        foreach (var device in rightDevices)
            if (device.isValid && !device.Equals(nodeDevice)) AccumulateRightAxis(device);
        var hand = InputSystemHand.rightHand;
        if (rightInputHand != hand)
        {
            rightInputHand = hand;
            rightThumbstick = hand?.TryGetChildControl<Vector2Control>("thumbstick")
                ?? hand?.TryGetChildControl<Vector2Control>("primary2DAxis");
        }
        if (rightThumbstick != null && hand.enabled && IsXRHeadActive())
            SampleRightAxis(rightThumbstick.ReadUnprocessedValue());

        leftStickInput = Vector2.zero; leftStickDetected = false;
        var leftNode = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        AccumulateLeftAxis(leftNode);
        foreach (var device in leftDevices)
            if (device.isValid && !device.Equals(leftNode)) AccumulateLeftAxis(device);
        vrActive = IsXRHeadActive() || rightStickDetected || leftStickDetected;
        if (!vrActive || !rightStickDetected) snapLatched = false;
    }
    void AccumulateRightAxis(InputDevice device)
    {
        if (!device.isValid) return;
        Vector2 value;
        if (device.TryGetFeatureValue(CommonUsages.primary2DAxis, out value)) SampleRightAxis(value);
        if (device.TryGetFeatureValue(CommonUsages.secondary2DAxis, out value)) SampleRightAxis(value);
    }

    void SampleRightAxis(Vector2 value)
    {
        if (!rightStickDetected || Mathf.Abs(value.x) > Mathf.Abs(rightStickInput.x)) rightStickInput = value;
        rightStickDetected = true;
    }
    void AccumulateLeftAxis(InputDevice device)
    {
        if (!device.isValid) return;
        Vector2 value;
        if (device.TryGetFeatureValue(CommonUsages.primary2DAxis, out value) ||
            device.TryGetFeatureValue(CommonUsages.secondary2DAxis, out value))
        {
            leftStickDetected = true;
            if (value.sqrMagnitude > leftStickInput.sqrMagnitude) leftStickInput = value;
        }
    }

    void TurnVR()
    {
        if (!enableVRTurning || !rightStickDetected) { snapLatched = false; return; }
        var xr = XRGeneralSettings.Instance;
        if (Time.timeScale <= 0f || (xr && xr.Manager && xr.Manager.activeLoader is OpenXRLoaderBase && !OpenXRUtility.IsSessionFocused))
        {
            snapLatched = true;
            return;
        }
        float x = Mathf.Clamp(rightStickInput.x, -1f, 1f);
        if (invertVRTurn) x = -x;
        float deadzone = Mathf.Clamp(vrTurnDeadzone, .05f, .8f);
        if (Mathf.Abs(x) <= deadzone) { snapLatched = false; return; }
        if (vrTurnMode == VRTurnMode.Snap)
        {
            if (!snapLatched && Mathf.Abs(x) >= Mathf.Max(.5f, deadzone))
            { RotateVR(Mathf.Sign(x) * Mathf.Clamp(vrSnapAngle, 10f, 90f)); snapLatched = true; }
        }
        else
        {
            float amount = Mathf.InverseLerp(deadzone, 1f, Mathf.Abs(x)) * Mathf.Sign(x);
            RotateVR(amount * Mathf.Clamp(vrTurnSpeed, 15f, 180f) * Time.deltaTime);
        }
    }
    void RotateVR(float degrees)
    {
        if (!cameraTransform || !cameraTransform.IsChildOf(transform))
        {
            transform.Rotate(Vector3.up, degrees, Space.World);
            return;
        }

        Vector3 eye = cameraTransform.position;
        transform.Rotate(Vector3.up, degrees, Space.World);
        Vector3 correction = eye - cameraTransform.position;
        // Move the capsule as well, or its next Move can undo the eye-pivot correction.
        if (controller && controller.enabled) controller.Move(correction);
        else transform.position += correction;
    }
    void OnDisable()
    {
        snapLatched = false; rightStickInput = Vector2.zero; rightStickDetected = false; vrActive = false;
        leftStickInput = Vector2.zero; leftStickDetected = false;
        leftDevices.Clear(); rightDevices.Clear(); nextXRScan = 0f;
    }

    void Move()
    {
        if (!controller || !controller.enabled) return;

        if (vrActive)
        {
            Vector2 input = Vector2.zero;
            if (enableVRMovement && leftStickDetected)
            {
                float magnitude = Mathf.Clamp01(leftStickInput.magnitude);
                float deadzone = Mathf.Clamp(vrMoveDeadzone, .05f, .8f);
                if (magnitude > deadzone)
                    input = leftStickInput.normalized * Mathf.InverseLerp(deadzone, 1f, magnitude);
            }
            MoveCharacter(input, false);
            return;
        }

        float x = immediateMovementInput ? Input.GetAxisRaw("Horizontal") : Input.GetAxis("Horizontal");
        float z = immediateMovementInput ? Input.GetAxisRaw("Vertical") : Input.GetAxis("Vertical");

        MoveCharacter(Vector2.ClampMagnitude(new Vector2(x, z), 1f), Input.GetKey(KeyCode.LeftShift));
    }

    private void MoveCharacter(Vector2 input, bool running)
    {
        Vector3 move = transform.right * input.x + transform.forward * input.y;
        if (vrActive && cameraTransform != null)
        {
            Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            if (forward.sqrMagnitude < .0001f)
                forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            move = right * input.x + forward * input.y;
        }
        float speed = vrActive ? vrMoveSpeed : (running ? runSpeed : walkSpeed);

        if (controller.isGrounded)
        {
            if (verticalVelocity < 0)
            {
                verticalVelocity = -1f;
            }
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        Vector3 velocity = move * speed;
        velocity.y = verticalVelocity;

        controller.Move(velocity * Time.deltaTime);
    }

    internal void Look()
    {
        if (cameraTransform == null) return;

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        transform.Rotate(Vector3.up * mouseX);

        ApplyPitch(xRotation - mouseY);
    }

    public void SetInitialLookAt(Vector3 worldPoint)
    {
        if (!cameraTransform || IsXRHeadActive()) return;
        Vector3 direction = worldPoint - cameraTransform.position;
        if (cameraTransform.parent)
            direction = cameraTransform.parent.InverseTransformDirection(direction);
        float horizontal = new Vector2(direction.x, direction.z).magnitude;
        if (horizontal < .0001f) return;
        ApplyPitch(-Mathf.Atan2(direction.y, horizontal) * Mathf.Rad2Deg);
    }

    private void ApplyPitch(float degrees)
    {
        xRotation = Mathf.Clamp(degrees, -80f, maxLookDown);
        cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}