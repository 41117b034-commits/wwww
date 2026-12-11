using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// The menu canvas owns both the visible beam and its UI events.
[DisallowMultipleComponent]
public sealed class MenuPointerVisuals : MonoBehaviour
{
    // In the starter controller model the squeeze button is at palm height.
    // The front centre vertex on its shell is the visible laser emitter for both hands.
    static readonly Vector3 PalmInModel = new Vector3(0f, -.0286f, -.0773f);
    static readonly Vector3 EmitterInModel = new Vector3(0f, -.0034f, -.0198f);
    ChapterVRMenuPointer pointer;
    bool loading;

    public void HideForLoading()
    {
        loading = true;
        if (pointer) pointer.enabled = false;
    }

    public void RestoreAfterLoading()
    {
        loading = false;
        if (pointer) pointer.enabled = isActiveAndEnabled;
    }

    public static void Attach(XROrigin rig, Canvas menu, float distance)
    {
        if (!rig || !menu) return;
        if (!rig.TryGetComponent<MenuPointerVisuals>(out var visuals))
            visuals = rig.gameObject.AddComponent<MenuPointerVisuals>();
        if (!visuals.pointer)
        {
            visuals.pointer = ChapterVRMenuPointer.For(menu);
            var hands = rig.GetComponentInChildren<XRInputModalityManager>(true);
            if (hands) hands.enabled = false;
            visuals.pointer.BindMenuControllers(rig.CameraFloorOffsetObject.transform,
                ModelRoot(hands ? hands.leftController : null), ModelRoot(hands ? hands.rightController : null),
                PalmInModel, EmitterInModel);
        }
        visuals.pointer.Reach = Mathf.Max(3.2f, distance + .65f);
        visuals.pointer.enabled = visuals.isActiveAndEnabled && !visuals.loading;
    }

    static Transform ModelRoot(GameObject controller)
    {
        if (!controller) return null;
        // Only the controller roots switch to the same profile-aware pose used by the beam.
        if (controller.TryGetComponent<TrackedPoseDriver>(out var original)) original.enabled = false;
        foreach (var interactor in controller.GetComponentsInChildren<XRBaseInteractor>(true))
        {
            interactor.enabled = false;
            if (interactor.gameObject != controller) interactor.gameObject.SetActive(false);
        }
        return controller.transform;
    }

    void OnEnable()
    {
        if (pointer) pointer.enabled = !loading;
    }

    void OnDisable()
    {
        if (pointer) pointer.enabled = false;
    }
}
