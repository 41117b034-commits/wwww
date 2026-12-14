using System.Collections;
using System.Collections.Concurrent;
using Unity.XR.CompositionLayers;
using Unity.XR.CompositionLayers.Extensions;
using Unity.XR.CompositionLayers.Layers;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.CompositionLayers;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;

// The headset can reproject these world-locked faces outside the last submitted eye
// image while Unity's main thread is busy activating a chapter. The live stereo
// village and the chapter text are still drawn in the ordinary projection layer.
public sealed class MenuLoadingSurround : MonoBehaviour
{
    const int FacePixels = 1280;
    const int Columns = 3, Rows = 2;
    float distance;
    static readonly Vector3[] FaceAngles =
    {
        Vector3.zero, new Vector3(0, 90, 0), new Vector3(0, 180, 0),
        new Vector3(0, -90, 0), new Vector3(-90, 0, 0), new Vector3(90, 0, 0)
    };
    // The OpenXR texture callback runs on the graphics thread. It only removes IDs.
    static readonly ConcurrentDictionary<int, byte> WaitingForTexture = new ConcurrentDictionary<int, byte>();
    static readonly OpenXRLayerUtility.RenderTextureIdCallbackDelegate TextureReady = OnTextureReady;
    readonly int[] layerIds = new int[FaceAngles.Length];
    Texture2D panorama;
    string destination;

    public static MenuLoadingSurround Begin(Transform owner, Camera view, RectTransform panel, string sceneName)
    {
        if (!view || !panel || !view.stereoEnabled || !OpenXRSettings.Instance ||
            OpenXRSettings.Instance.GetFeature<OpenXRCompositionLayersFeature>()?.enabled != true)
            return null;

        var root = new GameObject("Chapter Loading Surround");
        root.transform.SetParent(owner, false);
        root.transform.position = view.transform.position;
        var surround = root.AddComponent<MenuLoadingSurround>();
        surround.destination = sceneName;
        // Match the front underlay to the real menu plane. Keep both eyes'
        // normal projection and depth for the menu itself throughout loading.
        surround.distance = Mathf.Max(.5f, Vector3.Dot(panel.position - view.transform.position, panel.forward));
        return surround;
    }

    public IEnumerator Capture(Camera view)
    {
        var capture = new GameObject("Loading Capture Camera").AddComponent<Camera>();
        capture.transform.SetParent(transform, false);
        capture.CopyFrom(view);
        capture.enabled = false;
        // Never bake a second, monoscopic copy of the briefing into the background.
        capture.cullingMask &= ~(1 << LayerMask.NameToLayer("UI"));
        capture.stereoTargetEye = StereoTargetEyeMask.None;
        capture.usePhysicalProperties = false;
        capture.rect = new Rect(0, 0, 1, 1);
        capture.aspect = 1;
        capture.fieldOfView = 90f;
        capture.ResetProjectionMatrix();
        capture.GetUniversalAdditionalCameraData().allowXRRendering = false;
        var target = RenderTexture.GetTemporary(FacePixels, FacePixels, 24, RenderTextureFormat.ARGB32);
        var faces = new GameObject("Village Surround Faces");
        faces.transform.SetParent(transform, false);
        faces.SetActive(false);
        try
        {
            panorama = new Texture2D(Columns * FacePixels, Rows * FacePixels, target.graphicsFormat,
                UnityEngine.Experimental.Rendering.TextureCreationFlags.None);
            panorama.wrapMode = TextureWrapMode.Clamp;
            panorama.Apply(false, true);
            for (int i = 0; i < FaceAngles.Length; i++)
            {
                if (!view || !CaptureFace(capture, target, faces.transform, i)) yield break;
                yield return null;
            }
            faces.SetActive(true);
            yield return null;
            float deadline = Time.realtimeSinceStartup + 2f;
            while (view && view.stereoEnabled && Time.realtimeSinceStartup < deadline && RequestPendingTextures())
                yield return null;
            // The provider writes the atlas in onBeforeRender. Let it submit that
            // frame before LoadSceneAsync can hold the main thread.
            yield return null;
            yield return null;
        }
        finally
        {
            if (capture) Destroy(capture.gameObject);
            RenderTexture.ReleaseTemporary(target);
        }
    }

    bool CaptureFace(Camera camera, RenderTexture target, Transform faces, int index)
    {
        try
        {
            var orientation = Quaternion.Euler(FaceAngles[index]);
            camera.transform.rotation = orientation;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(camera, request);
            // The compositor may reuse a texture for layers with the same descriptor.
            // Every submission carries the same atlas and selects its own subimage.
            int column = index % Columns, row = index / Columns;
            Graphics.CopyTexture(target, 0, 0, 0, 0, FacePixels, FacePixels,
                panorama, 0, 0, column * FacePixels, (Rows - 1 - row) * FacePixels);

            var face = new GameObject("Village Face " + index);
            face.transform.SetParent(faces, false);
            face.transform.SetPositionAndRotation(transform.position + orientation * Vector3.forward * distance, orientation);
            var layer = face.AddComponent<CompositionLayer>();
            // Core OpenXR quads also work on runtimes without the optional cube extension.
            layer.ChangeLayerDataType(new QuadLayerData { Size = Vector2.one * (2f * distance) });
            var source = face.AddComponent<TexturesExtension>();
            source.LeftTexture = panorama;
            source.CustomRects = true;
            source.LeftEyeSourceRect = source.RightEyeSourceRect =
                new Rect((float)column / Columns, (float)row / Rows, 1f / Columns, 1f / Rows);
            layer.Order = -1 - index;
            layerIds[index] = layer.GetInstanceID();
            WaitingForTexture.TryAdd(layerIds[index], 0);
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("無法擷取選章山村環景，繼續以選章相機載入。" + e.Message, this);
            return false;
        }
    }

    bool RequestPendingTextures()
    {
        bool pending = false;
        foreach (int id in layerIds)
        {
            if (!WaitingForTexture.ContainsKey(id)) continue;
            OpenXRLayerUtility.RequestRenderTextureId(id, TextureReady);
            pending = true;
        }
        return pending;
    }

    [AOT.MonoPInvokeCallback(typeof(OpenXRLayerUtility.RenderTextureIdCallbackDelegate))]
    static void OnTextureReady(int layerId, uint textureId)
    {
        if (textureId != 0) WaitingForTexture.TryRemove(layerId, out _);
    }

    void OnEnable()
    {
        RenderPipelineManager.endCameraRendering += OnCameraRendered;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnCameraRendered(ScriptableRenderContext _, Camera camera)
    {
        if (camera.cameraType != CameraType.Game || camera.targetTexture || camera.gameObject.scene.name != destination) return;
        if (XRSettings.isDeviceActive && !camera.stereoEnabled) return;
        Destroy(gameObject);
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single && scene.name != destination) Destroy(gameObject);
    }

    void OnDisable()
    {
        RenderPipelineManager.endCameraRendering -= OnCameraRendered;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnDestroy()
    {
        foreach (int id in layerIds) WaitingForTexture.TryRemove(id, out _);
        if (panorama) Destroy(panorama);
    }
}
