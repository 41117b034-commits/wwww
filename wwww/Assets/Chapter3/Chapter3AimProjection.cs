using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// OpenXR supplies distinct, frequently asymmetric frusta. Magnify each about
// the same tracked world point, without changing eye separation or head pose.
public sealed class Chapter3AimProjection : ScriptableRendererFeature
{
    ProjectionPass world, sky, restore;

    public override void Create()
    {
        world = new ProjectionPass(RenderPassEvent.BeforeRenderingPrePasses);
        sky = new ProjectionPass(RenderPassEvent.AfterRenderingSkybox);
        restore = new ProjectionPass(RenderPassEvent.AfterRenderingTransparents);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
    {
        var cam = data.cameraData;
        if (!cam.xr.enabled || cam.renderType != CameraRenderType.Base ||
            !cam.camera.TryGetComponent<Chapter3AimView>(out var view) || view.Zoom <= 1) return;
        renderer.EnqueuePass(world);
        if (view.DrawSky) renderer.EnqueuePass(sky);
        renderer.EnqueuePass(restore);
    }

    sealed class ProjectionPass : ScriptableRenderPass
    {
        static readonly int InverseProjection = Shader.PropertyToID("unity_MatrixInvP");
        static readonly int InverseViewProjection = Shader.PropertyToID("unity_MatrixInvVP");
        sealed class Data
        {
            public Matrix4x4 view0, view1, proj0, proj1;
            public bool stereo, flipped, drawSky;
            public RendererListHandle skyList;
        }

        public ProjectionPass(RenderPassEvent timing) { renderPassEvent = timing; }

        static Matrix4x4 Magnify(Matrix4x4 projection, Matrix4x4 view, Vector3 point, float zoom)
        {
            Vector4 clip = projection * (view * new Vector4(point.x, point.y, point.z, 1));
            if (clip.w <= .001f) return projection;
            var crop = Matrix4x4.identity;
            crop.m00 = crop.m11 = zoom;
            crop.m03 = (1 - zoom) * Mathf.Clamp(clip.x / clip.w, -1, 1);
            crop.m13 = (1 - zoom) * Mathf.Clamp(clip.y / clip.w, -1, 1);
            return crop * projection;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var cam = frame.Get<UniversalCameraData>();
            var targets = frame.Get<UniversalResourceData>();
            var aim = cam.camera.GetComponent<Chapter3AimView>();
            bool drawSky = renderPassEvent == RenderPassEvent.AfterRenderingSkybox;
            float zoom = renderPassEvent == RenderPassEvent.AfterRenderingTransparents ? 1 : aim.Zoom;
            using var builder = graph.AddRasterRenderPass<Data>(drawSky ? "第三章瞄準天空" : "第三章瞄準投影", out var data);
            data.flipped = SystemInfo.graphicsUVStartsAtTop && !targets.isActiveTargetBackBuffer;
            data.stereo = cam.xr.singlePassEnabled;
            data.view0 = cam.GetViewMatrix();
            data.proj0 = Magnify(cam.GetProjectionMatrix(), data.view0, aim.AimPoint, zoom);
            if (data.stereo)
            {
                data.view1 = cam.GetViewMatrix(1);
                data.proj1 = Magnify(cam.GetProjectionMatrix(1), data.view1, aim.AimPoint, zoom);
            }
            data.drawSky = drawSky;
            if (drawSky)
            {
                data.skyList = data.stereo
                    ? graph.CreateSkyboxRendererList(aim.SkyCamera, data.proj0, data.view0, data.proj1, data.view1)
                    : graph.CreateSkyboxRendererList(aim.SkyCamera, data.proj0, data.view0);
                builder.UseRendererList(data.skyList);
                builder.SetRenderAttachment(targets.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(targets.activeDepthTexture, AccessFlags.Read);
            }
            builder.AllowPassCulling(false);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc((Data d, RasterGraphContext ctx) =>
            {
                var cmd = ctx.cmd;
                cmd.SetViewProjectionMatrices(d.view0, d.proj0);
                if (d.stereo)
                {
                    XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(d.view0, d.proj0, d.flipped, 0);
                    XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(d.view1, d.proj1, d.flipped, 1);
                    XRBuiltinShaderConstants.SetBuiltinShaderConstants(cmd);
                }
                else
                {
                    // Multi-pass uses the native view/projection set above. Overwriting
                    // its forward matrices with GPU-adjusted ones flips the image twice.
                    var invProjection = GL.GetGPUProjectionMatrix(d.proj0, d.flipped).inverse;
                    cmd.SetGlobalMatrix(InverseProjection, invProjection);
                    cmd.SetGlobalMatrix(InverseViewProjection, d.view0.inverse * invProjection);
                }
                if (d.drawSky)
                {
                    if (d.stereo) cmd.SetSinglePassStereo(SystemInfo.supportsMultiview ? SinglePassStereoMode.Multiview : SinglePassStereoMode.Instancing);
                    cmd.DrawRendererList(d.skyList);
                    if (d.stereo) cmd.SetSinglePassStereo(SinglePassStereoMode.None);
                }
            });
        }
    }
}
