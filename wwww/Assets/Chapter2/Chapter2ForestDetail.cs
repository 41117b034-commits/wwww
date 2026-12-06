using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// This component follows the daytime scenery, including its suspension during the film.
public sealed class Chapter2ForestDetail : MonoBehaviour
{
    public Camera view;
    public Renderer ground;
    public Material detailedFloor;
    Material previousFloor;
    Chapter2Player player;
    UniversalAdditionalCameraData cameraData;
    AntialiasingMode previousAA;
    AntialiasingQuality previousAAQuality;
    bool previousPostProcessing, desktopAA;

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        if (ground && detailedFloor)
        {
            previousFloor = ground.sharedMaterial;
            ground.sharedMaterial = detailedFloor;
        }
        if (!view) return;
        cameraData = view.GetUniversalAdditionalCameraData();
        player = view.GetComponentInParent<Chapter2Player>();
        Update();
    }

    void Update()
    {
        if (!cameraData) return;
        bool wantsDesktopAA = !(player ? player.IsVR : view.stereoEnabled);
        if (wantsDesktopAA == desktopAA) return;
        if (wantsDesktopAA)
        {
            previousAA = cameraData.antialiasing;
            previousAAQuality = cameraData.antialiasingQuality;
            previousPostProcessing = cameraData.renderPostProcessing;
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
            desktopAA = true;
        }
        else RestoreCamera();
    }

    void RestoreCamera()
    {
        if (desktopAA && cameraData)
        {
            cameraData.antialiasing = previousAA;
            cameraData.antialiasingQuality = previousAAQuality;
            cameraData.renderPostProcessing = previousPostProcessing;
        }
        desktopAA = false;
    }

    void OnDisable()
    {
        if (ground && previousFloor) ground.sharedMaterial = previousFloor;
        RestoreCamera();
    }
}

// The chapter owns one pipeline override across the film, forest and council.
internal sealed class Chapter2RenderQuality
{
    enum Mode { Project, DesktopForest, VR }
    Mode mode;
    RenderPipelineAsset previousQuality;
    UniversalRenderPipelineAsset pipeline;
    Light firelight;
    LightShadows previousFireShadows;

    public void Configure(bool vr, bool forest, Light fire)
    {
        Mode next = vr ? Mode.VR : forest ? Mode.DesktopForest : Mode.Project;
        if (next == mode) return;
        Restore();
        if (next == Mode.Project) return;

        previousQuality = QualitySettings.renderPipeline;
        var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (!source) return;
        pipeline = Object.Instantiate(source);
        pipeline.hideFlags = HideFlags.DontSave;
        pipeline.name = vr ? "Chapter 2 VR" : "Chapter 2 morning detail";
        pipeline.renderScale = Mathf.Max(1f, source.renderScale);
        if (vr)
        {
            pipeline.msaaSampleCount = Mathf.Max(4, source.msaaSampleCount);
            pipeline.mainLightShadowmapResolution = Mathf.Min(2048, source.mainLightShadowmapResolution);
            pipeline.shadowDistance = Mathf.Min(40f, source.shadowDistance);
            pipeline.shadowCascadeCount = Mathf.Min(2, source.shadowCascadeCount);
            if (fire)
            {
                // A shadowed point light renders the council into six shadow-map faces.
                firelight = fire;
                previousFireShadows = fire.shadows;
                fire.shadows = LightShadows.None;
            }
        }
        else
        {
            pipeline.mainLightShadowmapResolution = 4096;
            pipeline.shadowDistance = 65f;
            pipeline.shadowCascadeCount = 4;
        }
        QualitySettings.renderPipeline = pipeline;
        mode = next;
    }

    public void Restore()
    {
        if (firelight)
        {
            firelight.shadows = previousFireShadows;
            firelight = null;
        }
        if (pipeline)
        {
            if (QualitySettings.renderPipeline == pipeline) QualitySettings.renderPipeline = previousQuality;
            Object.Destroy(pipeline);
            pipeline = null;
        }
        mode = Mode.Project;
    }
}
