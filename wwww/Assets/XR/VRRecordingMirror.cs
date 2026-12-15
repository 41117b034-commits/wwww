#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.XR;

// Copy the finished left eye after URP has drawn the last camera, including overlays.
// OpenXR's normal desktop crop can exclude both the tutorial and the player's hands.
static class VRRecordingMirror
{
    static readonly List<XRDisplaySubsystem> Displays = new();
    static Material material;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        // Play Mode can run with domain reload disabled.
        RenderPipelineManager.endContextRendering -= Present;
        RenderPipelineManager.endContextRendering += Present;
        Application.quitting -= Shutdown;
        Application.quitting += Shutdown;
    }

    static void Shutdown()
    {
        RenderPipelineManager.endContextRendering -= Present;
        Application.quitting -= Shutdown;
        Displays.Clear();
        if (material) Object.Destroy(material);
        material = null;
    }

    static void Present(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (!Application.isPlaying || !XRSettings.isDeviceActive) return;
        foreach (var camera in cameras)
        {
            if (!camera || camera.cameraType != CameraType.Game || camera.targetTexture ||
                camera.targetDisplay != 0 || !camera.stereoEnabled) continue;

            SubsystemManager.GetSubsystems(Displays);
            foreach (var display in Displays)
            {
                if (!display.running || display.GetRenderPassCount() < 1) continue;
                // During a scene's render-scale change OpenXR can still report the old
                // pass count after releasing its textures. Wait for a valid mirror image.
                if (!display.GetMirrorViewBlitDesc(null, out var desc, XRMirrorViewBlitMode.LeftEye))
                    return;
                RenderTexture source;
                XRDisplaySubsystem.XRRenderParameter eye;
                try
                {
                    if (desc.blitParamsCount > 0)
                    {
                        desc.GetBlitParameter(0, out var left);
                        source = left.srcTex;
                    }
                    else if (desc.nativeBlitAvailable)
                        source = display.GetRenderTextureForRenderPass(0);
                    else return;
                    if (!source || !source.IsCreated()) return;

                    display.GetRenderPass(0, out var pass);
                    if (pass.GetRenderParameterCount() == 0) return;
                    pass.GetRenderParameter(camera, 0, out eye);
                }
                catch (System.IndexOutOfRangeException)
                {
                    // The runtime invalidated the pass between queries. Keep URP's output this frame.
                    return;
                }
                Draw(context, source, eye);
                return;
            }
            return;
        }
    }

    static void Draw(ScriptableRenderContext context, RenderTexture source,
        XRDisplaySubsystem.XRRenderParameter eye)
    {
        bool array = source.dimension == TextureDimension.Tex2DArray;
        if (!array && source.dimension != TextureDimension.Tex2D) return;
        if (array && (eye.textureArraySlice < 0 || eye.textureArraySlice >= source.volumeDepth)) return;

        var uv = eye.viewport;
        int width = Screen.width, height = Screen.height;
        if (width <= 0 || height <= 0 || uv.width <= 0 || uv.height <= 0) return;

        // The projection, not the swapchain resolution, gives the visible proportions.
        float aspect = Mathf.Abs(eye.projection.m11 / eye.projection.m00);
        if (!(aspect > 0f) || float.IsInfinity(aspect)) return;
        float w = Mathf.Min(width, height * aspect), h = w / aspect;
        var frame = new Rect((width - w) * .5f, (height - h) * .5f, w, h);

        if (!material)
        {
            var shader = Resources.Load<Shader>("VRRecordingMirror");
            if (!shader || !shader.isSupported) return;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        // Use URP's own mirror sampling and colour conversion, but take the full eye viewport.
        CoreUtils.SetKeyword(material, "RECORD_TEXTURE_ARRAY", array);
        material.SetTexture("_SourceTex", source);
        material.SetFloat("_SourceTexArraySlice", array ? eye.textureArraySlice : 0);
        material.SetVector("_ScaleBias", new Vector4(uv.width, uv.height, uv.x, uv.y));
        material.SetVector("_ScaleBiasRt", new Vector4(1, 1, 0, 0));
        bool srgbRead = !source.sRGB && (source.graphicsFormat == GraphicsFormat.R8G8B8A8_UNorm ||
                                         source.graphicsFormat == GraphicsFormat.B8G8R8A8_UNorm);
        material.SetFloat("_SRGBRead", srgbRead ? 1 : 0);
        material.SetFloat("_SRGBWrite", QualitySettings.activeColorSpace == ColorSpace.Gamma ? 1 : 0);

        var cmd = CommandBufferPool.Get("Full VR view on monitor");
        cmd.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
        cmd.ClearRenderTarget(false, true, Color.black);
        cmd.SetViewport(frame);
        cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Quads, 4);
        // Pixels the headset lenses hide have no rendered colour. Mask these on the PC only.
        if (eye.occlusionMesh) cmd.DrawMesh(eye.occlusionMesh, Matrix4x4.identity, material, 0, 1);
        cmd.SetViewport(new Rect(0, 0, width, height));
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
        context.Submit();
    }
}
#endif
