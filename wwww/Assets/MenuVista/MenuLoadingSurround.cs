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

// Keep the tracked stereo village in front. The compositor can still show the
// surroundings beyond the last eye frame when scene activation stalls Unity.
public sealed class MenuLoadingSurround : MonoBehaviour
{
    static readonly Vector3[] FaceAngles =
    {
        Vector3.zero, new Vector3(0, 90, 0), new Vector3(0, 180, 0),
        new Vector3(0, -90, 0), new Vector3(-90, 0, 0), new Vector3(90, 0, 0)
    };
    // A runtime can share one swapchain image across quads. Every quad reads
    // from the same 3x3 atlas. The front takes four tiles for the Chinese text.
    const int Tile = 1024, AtlasSize = 3 * Tile;
    static readonly RectInt[] Tiles =
    {
        new RectInt(0, 0, 2, 2), new RectInt(2, 0, 1, 1), new RectInt(2, 1, 1, 1),
        new RectInt(0, 2, 1, 1), new RectInt(1, 2, 1, 1), new RectInt(2, 2, 1, 1)
    };

    // OpenXR calls this on the graphics thread. Do not touch Unity objects there.
    static readonly ConcurrentDictionary<int, byte> Pending = new ConcurrentDictionary<int, byte>();
    static readonly OpenXRLayerUtility.RenderTextureIdCallbackDelegate TextureReady = OnTextureReady;
    readonly int[] layerIds = new int[FaceAngles.Length];
    Texture2D panorama;
    float distance;
    string destination;

    public static MenuLoadingSurround Begin(Transform owner, Camera view, Transform panel, string destination)
    {
        if (!view || !view.stereoEnabled || !panel || !OpenXRSettings.Instance ||
            OpenXRSettings.Instance.GetFeature<OpenXRCompositionLayersFeature>()?.enabled != true)
            return null;

        // Anchor to the original menu axes even when the player is looking sideways.
        var root = new GameObject("Chapter Loading Surround");
        root.transform.SetParent(owner, false);
        root.transform.SetPositionAndRotation(view.transform.position, panel.rotation);
        var surround = root.AddComponent<MenuLoadingSurround>();
        surround.distance = Mathf.Max(.5f, Vector3.Dot(panel.position - root.transform.position, panel.forward));
        surround.destination = destination;
        return surround;
    }

    public IEnumerator Capture(Camera view)
    {
        var capture = new GameObject("Loading Capture Camera").AddComponent<Camera>();
        capture.transform.SetParent(transform, false);
        capture.CopyFrom(view);
        capture.enabled = false;
        capture.usePhysicalProperties = false;
        capture.rect = new Rect(0, 0, 1, 1);
        capture.aspect = 1;
        capture.fieldOfView = 90f;
        capture.ResetProjectionMatrix();
        capture.GetUniversalAdditionalCameraData().allowXRRendering = false;

        var faces = new GameObject("Village Surround Faces");
        faces.transform.SetParent(transform, false);
        faces.SetActive(false);
        try
        {
            for (int i = 0; i < FaceAngles.Length; i++)
            {
                if (!view || !view.stereoEnabled || !CaptureFace(capture, faces.transform, i))
                    yield break;
                yield return null;
            }
            faces.SetActive(true);
        }
        finally
        {
            Destroy(capture.gameObject);
            if (!faces.activeSelf) Destroy(gameObject);
        }

        // Never hold up chapter entry indefinitely on an unavailable runtime.
        float deadline = Time.realtimeSinceStartup + .35f;
        yield return null;
        while (view && view.stereoEnabled && Time.realtimeSinceStartup < deadline && WaitingForImages())
            yield return null;
        // The provider copies the images during onBeforeRender.
        yield return null;
        yield return null;
    }

    bool CaptureFace(Camera camera, Transform faces, int index)
    {
        var region = Tiles[index];
        int size = region.width * Tile;
        RenderTexture target = null;
        try
        {
            var rotation = transform.rotation * Quaternion.Euler(FaceAngles[index]);
            camera.transform.SetPositionAndRotation(transform.position, rotation);
            target = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            // Include the world-space briefing in the captured front view as well.
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(camera, request);
            if (!panorama)
            {
                panorama = new Texture2D(AtlasSize, AtlasSize, target.graphicsFormat,
                    UnityEngine.Experimental.Rendering.TextureCreationFlags.None);
                panorama.wrapMode = TextureWrapMode.Clamp;
                panorama.Apply(false, true);
            }
            // OpenXR subimages start at the top, CopyTexture starts at the bottom.
            Graphics.CopyTexture(target, 0, 0, 0, 0, size, size,
                panorama, 0, 0, region.x * Tile, AtlasSize - region.yMax * Tile);

            var face = new GameObject("Village Face " + index);
            face.transform.SetParent(faces, false);
            face.transform.SetPositionAndRotation(transform.position + rotation * Vector3.forward * distance, rotation);
            var layer = face.AddComponent<CompositionLayer>();
            layer.ChangeLayerDataType(new QuadLayerData { Size = Vector2.one * (2f * distance) });
            var source = face.AddComponent<TexturesExtension>();
            source.LeftTexture = panorama;
            source.CustomRects = true;
            source.LeftEyeSourceRect = source.RightEyeSourceRect =
                new Rect(region.x / 3f, region.y / 3f, region.width / 3f, region.height / 3f);
            layer.Order = -1 - index;
            layerIds[index] = layer.GetInstanceID();
            Pending.TryAdd(layerIds[index], 0);
            return true;
        }
        catch (System.Exception error)
        {
            Debug.LogWarning("無法準備山村環景，繼續使用選章相機。" + error.Message, this);
            return false;
        }
        finally
        {
            if (target) RenderTexture.ReleaseTemporary(target);
        }
    }

    bool WaitingForImages()
    {
        bool waiting = false;
        foreach (int id in layerIds)
        {
            if (!Pending.ContainsKey(id)) continue;
            OpenXRLayerUtility.RequestRenderTextureId(id, TextureReady);
            waiting = true;
        }
        return waiting;
    }

    [AOT.MonoPInvokeCallback(typeof(OpenXRLayerUtility.RenderTextureIdCallbackDelegate))]
    static void OnTextureReady(int layerId, uint textureId)
    {
        if (textureId != 0) Pending.TryRemove(layerId, out _);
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
        foreach (int id in layerIds) Pending.TryRemove(id, out _);
        if (panorama) Destroy(panorama);
    }
}
