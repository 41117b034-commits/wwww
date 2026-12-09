using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The connector and school share one daylight state before the gate handoff.
// Only runtime light values change; serialized lighting is restored on reset.
public sealed class Chapter3SchoolLighting : MonoBehaviour
{
    const float SchoolFogDensity=.0036f;
    readonly List<Light> previousLights=new List<Light>();
    Light schoolSun,previousSun;
    SunState schoolState,approachState;
    float previousFogDensity;
    bool captured,approaching;

    struct SunState
    {
        public Quaternion rotation;
        public Color color;
        public float intensity,strength,bias,normalBias,nearPlane,temperature;
        public bool enabled,useTemperature;
        public LightShadows shadows;
        public SunState(Light light)
        {
            rotation=light.transform.rotation;color=light.color;intensity=light.intensity;
            strength=light.shadowStrength;bias=light.shadowBias;normalBias=light.shadowNormalBias;
            nearPlane=light.shadowNearPlane;temperature=light.colorTemperature;
            enabled=light.enabled;useTemperature=light.useColorTemperature;shadows=light.shadows;
        }
        public void Apply(Light light)
        {
            light.transform.rotation=rotation;light.color=color;light.intensity=intensity;
            light.shadowStrength=strength;light.shadowBias=bias;light.shadowNormalBias=normalBias;
            light.shadowNearPlane=nearPlane;light.colorTemperature=temperature;
            light.useColorTemperature=useTemperature;light.shadows=shadows;light.enabled=enabled;
        }
    }

    void Capture(Chapter3SchoolController owner)
    {
        if(captured)return;
        schoolSun=owner.sun;previousSun=RenderSettings.sun;
        previousFogDensity=RenderSettings.fogDensity;
        if(schoolSun)schoolState=new SunState(schoolSun);
        captured=true;
    }
    public void Preview(Chapter3SchoolController owner)
    {
        Capture(owner);
        if(schoolSun)schoolSun.enabled=false;
    }
    public void Approach(Chapter3SchoolController owner,float worldZ)
    {
        Capture(owner);
        if(!approaching)
        {
            if(owner.flow)
                foreach(var region in new[]{owner.flow.villageRegion,owner.flow.stationRegion,owner.flow.combatRegion})
                    if(region)foreach(var light in region.GetComponentsInChildren<Light>())
                        if(light!=schoolSun&&light.isActiveAndEnabled&&light.type==LightType.Directional)
                            previousLights.Add(light);
            Light source=null;
            foreach(var light in previousLights)
                if(!source||light==previousSun||light.intensity>source.intensity&&source!=previousSun)source=light;
            approachState=source?new SunState(source):schoolState;
            if(schoolSun)
            {
                // Swap identical values in one frame, then blend one sun.
                // Two simultaneously enabled suns would over-light the trail.
                foreach(var light in previousLights)light.enabled=false;
                approachState.Apply(schoolSun);schoolSun.enabled=true;RenderSettings.sun=schoolSun;
            }
            approaching=true;
        }
        // Reach the school tone before the field is revealed at z=-28,
        // rather than waiting for the gameplay boundary near z=-18.
        float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-47,-31,worldZ));
        RenderSettings.fogDensity=Mathf.Lerp(previousFogDensity,SchoolFogDensity,t);
        if(!schoolSun)return;
        schoolSun.transform.rotation=Quaternion.Slerp(approachState.rotation,schoolState.rotation,t);
        schoolSun.color=Color.Lerp(approachState.color,schoolState.color,t);
        schoolSun.intensity=Mathf.Lerp(approachState.intensity,schoolState.intensity,t);
        schoolSun.shadowStrength=Mathf.Lerp(approachState.strength,schoolState.strength,t);
        schoolSun.shadowBias=Mathf.Lerp(approachState.bias,schoolState.bias,t);
        schoolSun.shadowNormalBias=Mathf.Lerp(approachState.normalBias,schoolState.normalBias,t);
        schoolSun.shadowNearPlane=Mathf.Lerp(approachState.nearPlane,schoolState.nearPlane,t);
        schoolSun.colorTemperature=Mathf.Lerp(approachState.temperature,schoolState.temperature,t);
        if(t>=1){schoolState.Apply(schoolSun);schoolSun.enabled=true;}
    }
    public void Enter(Chapter3SchoolController owner)
    {
        Capture(owner);
        if(schoolSun){schoolState.Apply(schoolSun);schoolSun.enabled=true;RenderSettings.sun=schoolSun;}
        RenderSettings.fogDensity=SchoolFogDensity;
    }
    public void Restore()
    {
        if(!captured)return;
        if(schoolSun)schoolState.Apply(schoolSun);
        foreach(var light in previousLights)if(light)light.enabled=true;
        previousLights.Clear();RenderSettings.sun=previousSun;RenderSettings.fogDensity=previousFogDensity;
        captured=approaching=false;
    }
    void OnDisable(){Restore();}
}

// The same scene camera draws the station, road and school. Scope the sampling
// settings to its lifetime, including direct entry and a return to the menu.
internal sealed class Chapter3RenderQuality
{
    UniversalRenderPipelineAsset pipeline;
    UniversalAdditionalCameraData cameraData;
    AntialiasingMode previousAA;
    AntialiasingQuality previousAAQuality;
    bool previousPost, desktopAA;
    float oldFog, oldScale, oldShadowDistance;
    int oldSamples, oldCascades;

    public void Apply(Camera view)
    {
        if (pipeline || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset source)) return;
        // Replacing the pipeline restarts the XR display during a scene change.
        pipeline = source;
        oldScale = pipeline.renderScale;
        oldSamples = pipeline.msaaSampleCount;
        oldShadowDistance = pipeline.shadowDistance;
        oldCascades = pipeline.shadowCascadeCount;
        cameraData = view.GetUniversalAdditionalCameraData();
        SetSampling(Mathf.Max(1.16f, oldScale), Mathf.Max(4, oldSamples));
        pipeline.shadowDistance = Mathf.Min(oldShadowDistance, 28f);
        pipeline.shadowCascadeCount = Mathf.Clamp(oldCascades, 1, 2);
        oldFog = RenderSettings.fogDensity;
        RenderSettings.fogDensity = Mathf.Min(oldFog,.0055f);
    }

    public void Restore()
    {
        if (!pipeline) return;
        ConfigureCamera(true);
        cameraData = null;
        SetSampling(oldScale, oldSamples);
        pipeline.shadowDistance = oldShadowDistance;
        pipeline.shadowCascadeCount = oldCascades;
        RenderSettings.fogDensity = oldFog;
        pipeline = null;
    }

    public void ConfigureCamera(bool vr)
    {
        bool useDesktopAA = !vr;
        if (!cameraData || desktopAA == useDesktopAA) return;
        if (useDesktopAA)
        {
            previousPost = cameraData.renderPostProcessing;
            previousAA = cameraData.antialiasing;
            previousAAQuality = cameraData.antialiasingQuality;
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
        }
        else
        {
            cameraData.renderPostProcessing = previousPost;
            cameraData.antialiasing = previousAA;
            cameraData.antialiasingQuality = previousAAQuality;
        }
        desktopAA = useDesktopAA;
    }

    void SetSampling(float scale, int samples)
    {
        bool resizing = !Mathf.Approximately(pipeline.renderScale, scale);
        pipeline.renderScale = scale;
        pipeline.msaaSampleCount = samples;
        if (!UnityEngine.XR.XRSettings.isDeviceActive) return;
        UnityEngine.Experimental.Rendering.XRSystem.SetDisplayMSAASamples((MSAASamples)samples);
        if (resizing) Chapter3XRRenderScale.Change(scale);
    }
}

// A live OpenXR display momentarily has no usable render pass when its eye
// textures change size. Let the compositor retain the last stereo frame while
// the new targets are allocated, then resume the incoming scene's cameras.
internal static class Chapter3XRRenderScale
{
    static readonly List<UniversalAdditionalCameraData> camerasToRestore = new List<UniversalAdditionalCameraData>();
    static float nextScale;
    static int firstFrame;

    public static void Change(float scale)
    {
        nextScale = scale;
        firstFrame = -1;
        RenderPipelineManager.beginContextRendering -= PrepareCameras;
        RenderPipelineManager.beginContextRendering += PrepareCameras;
        Application.quitting -= RestoreCameras;
        Application.quitting += RestoreCameras;
    }

    static void PrepareCameras(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (!Application.isPlaying || firstFrame >= 0 && Time.frameCount - firstFrame >= 2)
        {
            RestoreCameras();
            return;
        }
        foreach (var camera in cameras)
        {
            if (!camera || camera.cameraType != CameraType.Game) continue;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data.renderType != CameraRenderType.Base) continue;
            if (data.allowXRRendering)
            {
                data.allowXRRendering = false;
                camerasToRestore.Add(data);
            }
            if (firstFrame >= 0) continue;
            firstFrame = Time.frameCount;
            UnityEngine.Experimental.Rendering.XRSystem.SetRenderScale(nextScale);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void RestoreCameras()
    {
        RenderPipelineManager.beginContextRendering -= PrepareCameras;
        Application.quitting -= RestoreCameras;
        foreach (var data in camerasToRestore)
            if (data) data.allowXRRendering = true;
        camerasToRestore.Clear();
    }
}
