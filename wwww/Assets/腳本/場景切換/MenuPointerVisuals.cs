using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

[DisallowMultipleComponent]
public sealed class MenuPointerVisuals : MonoBehaviour
{
    const float MinimumReach = 3.2f;
    float menuDistance;
    readonly List<LineRenderer> hiddenLines = new List<LineRenderer>();

    public void HideForLoading()
    {
        foreach (var ray in GetComponentsInChildren<CurveVisualController>(true))
        {
            var line = ray.lineRenderer;
            if (!line || line.forceRenderingOff) continue;
            line.forceRenderingOff = true;
            hiddenLines.Add(line);
        }
    }

    public void RestoreAfterLoading()
    {
        foreach (var line in hiddenLines)
            if (line) line.forceRenderingOff = false;
        hiddenLines.Clear();
    }

    public static void Attach(XROrigin rig, float distance)
    {
        if (!rig) return;
        if (!rig.TryGetComponent<MenuPointerVisuals>(out var visuals))
            visuals = rig.gameObject.AddComponent<MenuPointerVisuals>();
        visuals.menuDistance = distance;
        visuals.enabled = true;
    }

    void Update()
    {
        // A headset may be connected after a desktop menu has already opened.
        if (!InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid) return;
        float reach = Mathf.Max(MinimumReach, menuDistance + .6f);
        float width = Mathf.Clamp(.006f * reach / MinimumReach, .006f, .028f);
        foreach (var caster in GetComponentsInChildren<CurveInteractionCaster>(true))
            caster.castDistance = Mathf.Max(caster.castDistance, reach);
        foreach (var ray in GetComponentsInChildren<CurveVisualController>(true))
        {
            ray.lineDynamicsMode = LineDynamicsMode.Traditional;
            ray.extendLineToEmptyHit = true;
            ray.maxVisualCurveDistance = Mathf.Max(ray.maxVisualCurveDistance, reach);
            ray.restingVisualLineLength = reach;
            Style(ray.noValidHitProperties, ChapterVRMenuPointer.IdleColor, width);
            Style(ray.uiHitProperties, ChapterVRMenuPointer.HoverColor, width);
            Style(ray.uiPressHitProperties, Color.white, width);
        }
        enabled = false;
    }

    static void Style(LineProperties style, Color color, float width)
    {
        style.smoothlyCurveLine = false;
        style.adjustWidth = style.adjustGradient = true;
        style.starWidth = style.endWidth = width;
        style.endWidthScaleDistanceFactor = 0f;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        style.gradient = gradient;
    }
}
