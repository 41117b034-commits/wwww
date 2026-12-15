#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

// A wide monitor needs actual scenery outside the headset's image. Draw a mono
// camera after the headset, using the same frame's eye pose and the full screen.
static class VRRecordingMirror
{
    static Camera source, monitor, foreground;
    static UniversalAdditionalCameraData monitorData;
    static Skybox sky;
    static Camera[] cameras = new Camera[4];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        Shutdown();
        Application.onBeforeRender += Prepare;
        RenderPipelineManager.endCameraRendering += MatchEye;
        Application.quitting += Shutdown;
    }

    static void Shutdown()
    {
        Application.onBeforeRender -= Prepare;
        RenderPipelineManager.endCameraRendering -= MatchEye;
        Application.quitting -= Shutdown;
        if (monitor) Object.Destroy(monitor.gameObject);
        source = monitor = foreground = null;
        sky = null;
        monitorData = null;
    }

    static Camera HeadsetCamera()
    {
        if (!XRSettings.isDeviceActive) return null;
        int count = Camera.allCamerasCount;
        if (cameras.Length < count) cameras = new Camera[count];
        count = Camera.GetAllCameras(cameras);
        Camera top = null;
        for (int i = 0; i < count; ++i)
        {
            var cam = cameras[i];
            cameras[i] = null;
            if (cam == monitor || cam == foreground || cam.cameraType != CameraType.Game ||
                cam.targetTexture || cam.targetDisplay != 0 || !cam.stereoEnabled) continue;
            if (cam.TryGetComponent<UniversalAdditionalCameraData>(out var data) &&
                (!data.allowXRRendering || data.renderType != CameraRenderType.Base)) continue;
            if (!top || cam.depth > top.depth) top = cam;
        }
        return top;
    }

    static Camera CreateCamera(string name, Transform parent = null)
    {
        var go = new GameObject(name) { hideFlags = HideFlags.HideInHierarchy };
        if (parent) go.transform.SetParent(parent, false);
        else Object.DontDestroyOnLoad(go);
        var cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.depth = 100;
        var data = cam.GetUniversalAdditionalCameraData();
        data.allowXRRendering = false;
        data.renderType = parent ? CameraRenderType.Overlay : CameraRenderType.Base;
        return cam;
    }

    static void Prepare()
    {
        var active = HeadsetCamera();
        if (!active)
        {
            if (monitor) monitor.enabled = false;
            if (foreground) foreground.enabled = false;
            source = null;
            return;
        }
        if (!monitor)
        {
            monitor = CreateCamera("電腦錄影畫面");
            monitorData = monitor.GetUniversalAdditionalCameraData();
            sky = monitor.gameObject.AddComponent<Skybox>();
        }
        source = active;
        if (monitor.depth <= source.depth) monitor.depth = source.depth + 100;
        if (!monitor.enabled) monitor.enabled = true;
    }

    // Use the same 16:9 framing across headsets. Narrower windows reveal
    // more vertically so they still contain the full width of the recording.
    const float MonitorVerticalFov = 58f;
    static readonly float MonitorFocalScale = 1f / Mathf.Tan(MonitorVerticalFov * .5f * Mathf.Deg2Rad);

    static Matrix4x4 FrameForMonitor(Matrix4x4 p, float aspect)
    {
        float scale = MonitorFocalScale * Mathf.Min(1f, aspect / (16f / 9f));
        // Scale whole rows to retain the eye's asymmetric optical offsets.
        p.SetRow(0, p.GetRow(0) * (scale / (aspect * Mathf.Abs(p.m00))));
        p.SetRow(1, p.GetRow(1) * (scale / Mathf.Abs(p.m11)));
        return p;
    }

    static void Configure(Camera dst, Camera src, Matrix4x4 pose, Matrix4x4 projection)
    {
        // Use the source's current background, including during lens transitions.
        dst.clearFlags = src.clearFlags;
        dst.backgroundColor = src.backgroundColor;
        dst.cullingMask = src.cullingMask;
        dst.nearClipPlane = src.nearClipPlane;
        dst.farClipPlane = src.farClipPlane;
        dst.useOcclusionCulling = src.useOcclusionCulling;
        dst.allowHDR = src.allowHDR;
        dst.allowMSAA = src.allowMSAA;
        dst.transform.SetPositionAndRotation(pose.GetColumn(3),
            Quaternion.LookRotation(-pose.GetColumn(2), pose.GetColumn(1)));
        dst.projectionMatrix = projection;
    }

    static void MatchEye(ScriptableRenderContext context, Camera camera)
    {
        if (camera != source || !monitor || !monitor.enabled) return;
        // A scene can pause stereo rendering in beginContextRendering while
        // OpenXR reallocates its targets. No stereo matrices exist on that frame.
        camera.TryGetComponent<UniversalAdditionalCameraData>(out var data);
        bool stereo = camera.stereoEnabled && (!data || data.allowXRRendering);
        var view = stereo ? camera.GetStereoViewMatrix(Camera.StereoscopicEye.Left) : camera.worldToCameraMatrix;
        var projection = stereo ? camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left) : camera.projectionMatrix;
        if (projection.m00 == 0 || projection.m11 == 0) return;
        var pose = view.inverse;
        projection = FrameForMonitor(projection, (float)Screen.width / Mathf.Max(1, Screen.height));
        var world = projection;
        bool zoomed = camera.TryGetComponent<Chapter3AimView>(out var lens) && lens.Zoom > 1f;
        if (zoomed) world = Chapter3AimProjection.Magnify(projection, view, lens.AimPoint, lens.Zoom);

        Configure(monitor, camera, pose, world);
        sky.material = camera.TryGetComponent<Skybox>(out var original) && original.enabled && original.material
            ? original.material : RenderSettings.skybox;

        if (data)
        {
            monitorData.renderShadows = data.renderShadows;
            monitorData.renderPostProcessing = data.renderPostProcessing;
            monitorData.volumeLayerMask = data.volumeLayerMask;
            monitorData.volumeTrigger = data.volumeTrigger;
        }

        // While the world is magnified, the original stack draws the hands and UI
        // at normal size. Give the monitor its own overlay without changing the XR stack.
        var stack = monitorData.cameraStack;
        if (zoomed && lens.SkyCamera && lens.SkyCamera.isActiveAndEnabled)
        {
            if (!foreground)
            {
                foreground = CreateCamera("電腦前景", monitor.transform);
                var layer = foreground.GetUniversalAdditionalCameraData();
                layer.renderShadows = layer.renderPostProcessing = false;
                layer.requiresDepthTexture = layer.requiresColorTexture = false;
            }
            Configure(foreground, lens.SkyCamera, pose, projection);
            if (stack.Count == 0) stack.Add(foreground);
            foreground.enabled = true;
        }
        else if (foreground)
        {
            foreground.enabled = false;
            stack.Clear();
        }
    }
}
#endif
