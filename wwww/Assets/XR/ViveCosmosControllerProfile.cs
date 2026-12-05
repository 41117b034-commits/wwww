using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.XR;
using UnityEngine.Scripting;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;

#if UNITY_EDITOR
[UnityEditor.XR.OpenXR.Features.OpenXRFeature(
    UiName = "HTC VIVE Cosmos Controller Profile",
    BuildTargetGroups = new[] { UnityEditor.BuildTargetGroup.Standalone },
    Company = "Wushe", Version = "1.0.0",
    Desc = "Map the Cosmos face buttons, sticks, triggers and tracked poses.",
    OpenxrExtensionStrings = Extension, FeatureId = "wushe.openxr.input.vivecosmos",
    Category = UnityEditor.XR.OpenXR.Features.FeatureCategory.Interaction)]
#endif
public sealed class ViveCosmosControllerProfile : OpenXRInteractionFeature
{
    const string Extension = "XR_HTC_vive_cosmos_controller_interaction";
    const string Profile = "/interaction_profiles/htc/vive_cosmos_controller";
    const string Product = "HTC VIVE Cosmos Controller OpenXR";

    // These twelve controls have the same types and state order as the Unity G2 layout.
    // The bindings below supply the Cosmos paths, including its digital grip and trigger switch.
    [Preserve, InputControlLayout(displayName = "VIVE Cosmos Controller", commonUsages = new[] { "LeftHand", "RightHand" })]
    public sealed class CosmosController : HPReverbG2ControllerProfile.ReverbG2Controller { }

    protected override string GetDeviceLayoutName() => nameof(CosmosController);
    protected override void RegisterDeviceLayout()
    {
        // Input System resolves a derived layout's controls when it is registered.
        // The compatible layout is also needed when the G2 feature is disabled or loads later.
        if (InputSystem.LoadLayout(nameof(HPReverbG2ControllerProfile.ReverbG2Controller)) == null)
            InputSystem.RegisterLayout<HPReverbG2ControllerProfile.ReverbG2Controller>();
        InputSystem.RegisterLayout<CosmosController>(matches: new InputDeviceMatcher()
            .WithInterface(XRUtilities.InterfaceMatchAnyVersion).WithProduct(Product));
    }
    protected override void UnregisterDeviceLayout() => InputSystem.RemoveLayout(nameof(CosmosController));

    protected override void RegisterActionMapsWithRuntime()
    {
        if (OpenXRRuntime.IsExtensionEnabled(Extension)) AddActionMap(CreateControllerMap());
    }

    static ActionMapConfig CreateControllerMap()
    {
        const InputDeviceCharacteristics common = InputDeviceCharacteristics.Controller |
            InputDeviceCharacteristics.TrackedDevice | InputDeviceCharacteristics.HeldInHand;
        return new ActionMapConfig
        {
            name = "vivecosmoscontroller", localizedName = Product, manufacturer = "HTC", serialNumber = "",
            desiredInteractionProfile = Profile,
            deviceInfos = new List<DeviceConfig>
            {
                new DeviceConfig { userPath = UserPaths.leftHand, characteristics = common | InputDeviceCharacteristics.Left },
                new DeviceConfig { userPath = UserPaths.rightHand, characteristics = common | InputDeviceCharacteristics.Right }
            },
            actions = new List<ActionConfig>
            {
                Action("primaryButton", "PrimaryButton", ActionType.Binary,
                    Bind("/input/x/click", UserPaths.leftHand), Bind("/input/a/click", UserPaths.rightHand)),
                Action("secondaryButton", "SecondaryButton", ActionType.Binary,
                    Bind("/input/y/click", UserPaths.leftHand), Bind("/input/b/click", UserPaths.rightHand)),
                Action("menu", "MenuButton", ActionType.Binary, Bind("/input/menu/click", UserPaths.leftHand)),
                Action("grip", "Grip", ActionType.Axis1D, Bind("/input/squeeze/click")),
                Action("gripPressed", "GripButton", ActionType.Binary, Bind("/input/squeeze/click")),
                Action("trigger", "Trigger", ActionType.Axis1D, Bind("/input/trigger/value")),
                Action("triggerPressed", "TriggerButton", ActionType.Binary, Bind("/input/trigger/click")),
                Action("thumbstick", "Primary2DAxis", ActionType.Axis2D, Bind("/input/thumbstick")),
                Action("thumbstickClicked", "Primary2DAxisClick", ActionType.Binary, Bind("/input/thumbstick/click")),
                Action("devicePose", "Device", ActionType.Pose, Bind("/input/grip/pose")),
                Action("pointer", "Pointer", ActionType.Pose, Bind("/input/aim/pose")),
                Action("haptic", "Haptic", ActionType.Vibrate, Bind("/output/haptic"))
            }
        };
    }

    static ActionConfig Action(string name, string usage, ActionType type, params ActionBinding[] bindings) =>
        new ActionConfig { name = name, localizedName = usage, type = type,
            usages = new List<string> { usage }, bindings = new List<ActionBinding>(bindings) };

    static ActionBinding Bind(string path, string hand = null) =>
        new ActionBinding { interactionPath = path, interactionProfileName = Profile,
            userPaths = hand == null ? null : new List<string> { hand } };
}
