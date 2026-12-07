using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.OpenXR;

[DisallowMultipleComponent, RequireComponent(typeof(StandaloneInputModule))]
public sealed class SettingsMenuVR : MonoBehaviour
{
    [SerializeField] XROrigin rigPrefab;
    [SerializeField] Canvas menu;
    [SerializeField] Camera desktopCamera;

    const float ViewingDistance = 2.6f;
    const float CanvasWidth = 1.8f;
    readonly ChapterVRButtons buttons = new ChapterVRButtons();
    StandaloneInputModule desktopInput;
    XRUIInputModule xrInput;
    AudioListener desktopListener;
    Camera originalEventCamera;
    XROrigin rig;
    XRInputSubsystem tracking;
    RectTransform panel;
    Vector3 originalPosition, originalScale;
    Quaternion originalRotation;
    Button chinese, seediq;
    TextMeshProUGUI chineseLabel, seediqLabel;
    readonly List<Graphic> decorativeGraphics = new List<Graphic>();
    readonly List<(Graphic graphic, Vector4 padding)> volumeTargets = new List<(Graphic, Vector4)>();
    bool inVR, needsPlacement;

    void Awake()
    {
        desktopInput = GetComponent<StandaloneInputModule>();
        desktopListener = desktopCamera.GetComponent<AudioListener>();
        originalEventCamera = menu.worldCamera;
        panel = (RectTransform)menu.transform;
        originalPosition = panel.position;
        originalRotation = panel.rotation;
        originalScale = panel.localScale;
    }

    public void BindLanguageButton(GameSubtitleLanguage language, Button button, TextMeshProUGUI label)
    {
        if (language == GameSubtitleLanguage.Chinese) { chinese = button; chineseLabel = label; }
        if (language == GameSubtitleLanguage.Seediq) { seediq = button; seediqLabel = label; }
        UpdateLanguageLabels();
    }

    void Update()
    {
        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (head.isValid && !inVR) EnterVR();
        else if (!head.isValid && inVR) ExitVR();
        if (!inVR) return;

        if (tracking != head.subsystem)
        {
            UnsubscribeTracking();
            tracking = head.subsystem;
            if (tracking != null) tracking.trackingOriginUpdated += OnRecentered;
            needsPlacement = true;
        }

        buttons.Read(OpenXRUtility.IsSessionFocused, InputDevices.GetDeviceAtXRNode(XRNode.LeftHand),
            InputDevices.GetDeviceAtXRNode(XRNode.RightHand));
        Button choice = buttons.XPressed ? chinese : buttons.APressed ? seediq : null;
        if (!needsPlacement && choice && choice.isActiveAndEnabled && choice.IsInteractable()) choice.onClick.Invoke();
    }

    void EnterVR()
    {
        desktopInput.enabled = false;
        desktopCamera.enabled = false;
        if (desktopListener) desktopListener.enabled = false;
        if (!xrInput) xrInput = gameObject.AddComponent<XRUIInputModule>();
        xrInput.enabled = true;
        if (!rig)
        {
            rig = Instantiate(rigPrefab, transform, false);
            foreach (var ray in rig.GetComponentsInChildren<CurveVisualController>(true))
            {
                // The starter rig retracts to 25 cm over empty space. Keep the
                // pointing direction visible while the player is finding a button.
                ray.lineDynamicsMode = LineDynamicsMode.Traditional;
                ray.extendLineToEmptyHit = true;
                ray.restingVisualLineLength = ViewingDistance + .6f;
                StyleRay(ray.noValidHitProperties, ChapterVRMenuPointer.IdleColor);
                StyleRay(ray.uiHitProperties, ChapterVRMenuPointer.HoverColor);
                StyleRay(ray.uiPressHitProperties, Color.white);
            }
            var locomotion = rig.GetComponentInChildren<LocomotionMediator>(true);
            if (locomotion) locomotion.gameObject.SetActive(false);
        }
        else rig.gameObject.SetActive(true);
        PrepareRayTargets();
        menu.worldCamera = rig.Camera;
        menu.enabled = false;
        panel.localScale = originalScale * (CanvasWidth / (panel.rect.width * originalScale.x));
        inVR = needsPlacement = true;
        UpdateLanguageLabels();
    }

    static void StyleRay(LineProperties style, Color color)
    {
        style.smoothlyCurveLine = false;
        style.adjustWidth = style.adjustGradient = true;
        style.starWidth = style.endWidth = .006f;
        style.endWidthScaleDistanceFactor = 0f;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        style.gradient = gradient;
    }

    void PrepareRayTargets()
    {
        foreach (var graphic in menu.GetComponentsInChildren<Graphic>(true))
        {
            if (!graphic.raycastTarget) continue;
            var control = graphic.GetComponentInParent<Selectable>(true);
            if (!control || !control.enabled || !control.interactable)
            {
                decorativeGraphics.Add(graphic);
                graphic.raycastTarget = false;
            }
            else if (graphic == control.targetGraphic)
            {
                var label = control.GetComponentInChildren<TextMeshProUGUI>(true);
                if (!label || (label.text.Trim() != "+" && label.text.Trim() != "-")) continue;
                // Give the small volume symbols a wider hit area within their row.
                volumeTargets.Add((graphic, graphic.raycastPadding));
                graphic.raycastPadding -= Vector4.one * 8f;
            }
        }
    }

    void LateUpdate()
    {
        if (!inVR || !needsPlacement) return;
        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        const InputTrackingState pose = InputTrackingState.Position | InputTrackingState.Rotation;
        if (rig.CurrentTrackingOriginMode == TrackingOriginModeFlags.Unknown || !head.isValid
            || (head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked)
            || (head.TryGetFeatureValue(CommonUsages.trackingState, out var state) && (state & pose) != pose)
            || !head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position)
            || !head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation)) return;
        // A newly spawned camera can still be at its prefab pose before the first tracked render.
        Transform space = rig.CameraFloorOffsetObject.transform;
        Vector3 forward = Vector3.ProjectOnPlane(space.TransformDirection(rotation * Vector3.forward), Vector3.up).normalized;
        if (forward.sqrMagnitude < .5f) return;
        // Anchor once at eye level. Turning the head then leaves the targets still for the hand rays.
        panel.SetPositionAndRotation(space.TransformPoint(position) + forward * ViewingDistance, Quaternion.LookRotation(forward, Vector3.up));
        menu.enabled = true;
        needsPlacement = false;
    }

    void OnRecentered(XRInputSubsystem _) => needsPlacement = true;

    void UnsubscribeTracking()
    {
        if (tracking != null) tracking.trackingOriginUpdated -= OnRecentered;
        tracking = null;
    }

    void ExitVR()
    {
        inVR = false;
        foreach (var graphic in decorativeGraphics)
            if (graphic) graphic.raycastTarget = true;
        foreach (var target in volumeTargets)
            if (target.graphic) target.graphic.raycastPadding = target.padding;
        decorativeGraphics.Clear();
        volumeTargets.Clear();
        UnsubscribeTracking();
        buttons.Read(false, default, default);
        if (rig && rig.gameObject.activeInHierarchy) rig.gameObject.SetActive(false);
        if (xrInput) xrInput.enabled = false;
        if (desktopInput) desktopInput.enabled = true;
        if (desktopCamera) desktopCamera.enabled = true;
        if (desktopListener) desktopListener.enabled = true;
        if (menu) { menu.worldCamera = originalEventCamera; menu.enabled = true; }
        if (panel)
        {
            panel.localScale = originalScale;
            panel.SetPositionAndRotation(originalPosition, originalRotation);
        }
        UpdateLanguageLabels();
    }

    void UpdateLanguageLabels()
    {
        if (chineseLabel) chineseLabel.text = inVR ? "<size=82%>中文</size>  <size=58%>左手 X</size>" : "中文";
        if (seediqLabel) seediqLabel.text = inVR ? "<size=82%>賽德克語</size>  <size=58%>右手 A</size>" : "賽德克語";
    }

    void OnDisable()
    {
        if (inVR) ExitVR();
    }
}
