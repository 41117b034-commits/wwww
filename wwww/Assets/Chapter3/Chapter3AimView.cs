using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

// The world is rendered once. A foreground camera in the same URP stack keeps
// tracked hands, the rifle and the player's UI at their original angular size.
public sealed class Chapter3AimView : MonoBehaviour
{
    internal float Zoom { get; private set; } = 1;
    internal Vector3 AimPoint { get; private set; }
    internal bool DrawSky { get; private set; }
    internal Camera SkyCamera => foreground;

    Camera world, foreground;
    UniversalAdditionalCameraData worldData;
    Canvas hud;
    int layer, savedMask;
    float restFov;
    CameraClearFlags restClear;
    bool active, desktop;
    readonly List<(GameObject item, int layer)> originalLayers = new List<(GameObject, int)>(128);

    internal void Show(Chapter3Combat combat, Vector3 point, float weight)
        => Show(combat.player.view, combat.player.IsVR, combat.weapons.transform, combat.ui.canvas, null, point, weight);

    internal void Show(Camera camera, bool vr, Transform equipment, Canvas canvas, Transform marker, Vector3 point, float weight)
    {
        if (active && desktop == vr) Release();
        if (weight <= 0) { Release(); return; }
        if (!active)
        {
            world = camera;
            worldData = world.GetUniversalAdditionalCameraData();
            if (!foreground)
            {
                layer = LayerMask.NameToLayer("Chapter3Foreground");
                var child = new GameObject("持槍與介面攝影機");
                child.transform.SetParent(world.transform, false);
                foreground = child.AddComponent<Camera>();
                foreground.enabled = false;
            }
            MoveToForeground(equipment);
            if (marker) MoveToForeground(marker);
            hud = canvas;
            MoveToForeground(hud.transform);
            savedMask = world.cullingMask;
            restFov = world.fieldOfView;
            restClear = world.clearFlags;
            foreground.CopyFrom(world);
            foreground.enabled = false;
            foreground.cullingMask = 1 << layer;
            foreground.useOcclusionCulling = false;
            var frontData = foreground.GetUniversalAdditionalCameraData();
            frontData.renderType = CameraRenderType.Overlay;
            frontData.renderShadows = false;
            frontData.renderPostProcessing = false;
            frontData.requiresDepthTexture = false;
            frontData.requiresColorTexture = false;
            XRDevice.DisableAutoXRCameraTracking(foreground, true);
            desktop = !vr;
            if (desktop && hud.renderMode == RenderMode.ScreenSpaceCamera) hud.worldCamera = foreground;
            DrawSky = !desktop && restClear == CameraClearFlags.Skybox &&
                (RenderSettings.skybox || (world.TryGetComponent<Skybox>(out var sky) && sky.material));
            if (DrawSky)
            {
                // URP skips the ordinary sky on the world camera. The sky list
                // needs a camera whose own clear mode still requests a skybox.
                if (world.TryGetComponent<Skybox>(out var sourceSky) && sourceSky.material)
                {
                    if (!foreground.TryGetComponent<Skybox>(out var skybox)) skybox = foreground.gameObject.AddComponent<Skybox>();
                    skybox.material = sourceSky.material;
                }
                world.clearFlags = CameraClearFlags.SolidColor;
            }
            world.cullingMask = savedMask & ~(1 << layer);
            worldData.cameraStack.Add(foreground);
            foreground.enabled = true;
            active = true;
        }
        AimPoint = point;
        Zoom = Mathf.Lerp(1f, 3f, weight);
        if (desktop)
            world.fieldOfView = 2 * Mathf.Atan(Mathf.Tan(restFov * Mathf.Deg2Rad * .5f) / Zoom) * Mathf.Rad2Deg;
    }

    internal void Include(Transform root)
    {
        if (active) MoveToForeground(root);
    }

    void MoveToForeground(Transform root)
    {
        var obj = root.gameObject;
        if (obj.layer != layer)
        {
            originalLayers.Add((obj, obj.layer));
            obj.layer = layer;
        }
        for (int i = 0; i < root.childCount; ++i) MoveToForeground(root.GetChild(i));
    }

    internal void Release()
    {
        if (!active) return;
        active = false;
        Zoom = 1;
        if (hud && hud.worldCamera == foreground) hud.worldCamera = world;
        if (foreground) foreground.enabled = false;
        if (worldData && worldData.cameraStack != null) worldData.cameraStack.Remove(foreground);
        foreach (var entry in originalLayers)
            if (entry.item) entry.item.layer = entry.layer;
        originalLayers.Clear();
        if (world)
        {
            int bit = 1 << layer;
            world.cullingMask = (world.cullingMask & ~bit) | (savedMask & bit);
            if (desktop) world.fieldOfView = restFov;
            if (DrawSky) world.clearFlags = restClear;
        }
        DrawSky = false;
    }

    void OnDisable() => Release();
}
