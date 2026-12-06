using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// Expand just the movie's vertices. Its child skip prompt keeps its normal HUD size.
[DisallowMultipleComponent, RequireComponent(typeof(RawImage))]
public sealed class Chapter2FilmViewport : BaseMeshEffect
{
    Camera view;
    VideoPlayer player;
    Chapter2OpeningFraming framing;
    Rect coverage, overlap, uv, captionArea, captionUV;
    int firstFrame;
    bool fullscreen;

    public void Bind(Camera camera, VideoPlayer video, Chapter2OpeningFraming layout)
    {
        view = camera;
        player = video;
        framing = layout && layout.clip == video.clip ? layout : null;
        fullscreen = false;
        graphic.SetVerticesDirty();
    }

    void LateUpdate()
    {
        if (!view || !view.stereoEnabled || !player || !player.clip ||
            !graphic.canvas || graphic.canvas.renderMode != RenderMode.WorldSpace)
        {
            if (fullscreen) { fullscreen = false; graphic.SetVerticesDirty(); }
            return;
        }

        var plane = new Plane(transform.forward, transform.position);
        if (!EyeBounds(Camera.MonoOrStereoscopicEye.Left, plane, out Rect left) ||
            !EyeBounds(Camera.MonoOrStereoscopicEye.Right, plane, out Rect right)) return;
        Vector2 min = Vector2.Min(left.min, right.min), max = Vector2.Max(left.max, right.max);
        Vector2 margin = (max - min) * .01f;
        var both = new Rect(min - margin, max - min + 2f * margin);
        Vector2 innerMin = Vector2.Max(left.min, right.min), innerMax = Vector2.Min(left.max, right.max);
        var shared = new Rect(innerMin, innerMax - innerMin);
        var shot = framing ? framing.ShotAt(System.Math.Max(0L, player.frame)) : default;
        if (fullscreen && firstFrame == shot.firstFrame && SameBounds(coverage, both) && SameBounds(overlap, shared)) return;

        fullscreen = true;
        firstFrame = shot.firstFrame;
        coverage = both;
        overlap = shared;
        Rect composition = coverage;
        if (shot.showWholeCard && shared.width > 0 && shared.height > 0)
        {
            // The longest title line nearly touches the source edges. Keep it inside both lenses.
            composition = new Rect(shared.min + shared.size * .08f, shared.size * .84f);
        }
        Rect source = shot.SourceRect(player.clip, composition.width / composition.height);
        var scale = new Vector2(source.width / composition.width, source.height / composition.height);
        uv = new Rect(source.min + Vector2.Scale(coverage.min - composition.min, scale),
                      Vector2.Scale(coverage.size, scale));
        FitEmbeddedCaption(shot);
        graphic.SetVerticesDirty();
    }

    void FitEmbeddedCaption(Chapter2OpeningFraming.Shot shot)
    {
        captionArea = default;
        if (shot.centeredCaptionWidth <= 0 || overlap.width <= 0 || overlap.height <= 0) return;
        float bottom = shot.keepBottomCaption ? .05f : .4f;
        captionUV = new Rect((1f - shot.centeredCaptionWidth) * .5f, bottom, shot.centeredCaptionWidth, .6f - bottom);
        var frame = new Vector2(coverage.width / uv.width, coverage.height / uv.height);
        Vector2 min = coverage.min + Vector2.Scale(captionUV.min - uv.min, frame);
        Vector2 size = Vector2.Scale(captionUV.size, frame);
        var safe = new Rect(overlap.min + overlap.size * .06f, overlap.size * .88f);
        if (safe.Contains(min) && safe.Contains(min + size)) return;

        // Keep the caption and its surrounding picture proportional. The outer strips
        // fill the remaining field from the same shot, without copying or clipping words.
        frame *= Mathf.Min(1f, safe.width / size.x, safe.height / size.y);
        size = Vector2.Scale(captionUV.size, frame);
        var inset = new Vector2((float)shot.insetPixels.x / player.clip.width, (float)shot.insetPixels.y / player.clip.height);
        // Distribute spare height according to the picture above and below the captions.
        // A low subtitle should not stretch the last few source rows across the bottom of the lens.
        float below = Mathf.InverseLerp(inset.y, 1f - inset.y - captionUV.height, captionUV.yMin);
        var preferredMin = new Vector2(safe.center.x - size.x * .5f, Mathf.Lerp(coverage.yMin, coverage.yMax - size.y, below));
        captionArea = new Rect(Vector2.Max(safe.min, Vector2.Min(preferredMin, safe.max - size)), size);
        var scale = new Vector2(1f / frame.x, 1f / frame.y);
        uv.min = Vector2.Max(inset, captionUV.min + Vector2.Scale(coverage.min - captionArea.min, scale));
        uv.max = Vector2.Min(Vector2.one - inset, captionUV.max + Vector2.Scale(coverage.max - captionArea.max, scale));
    }

    bool EyeBounds(Camera.MonoOrStereoscopicEye eye, Plane plane, out Rect bounds)
    {
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int i = 0; i < 4; i++)
        {
            Ray ray = view.ViewportPointToRay(new Vector3(i & 1, i >> 1, 0), eye);
            if (!plane.Raycast(ray, out float depth)) { bounds = default; return false; }
            Vector2 corner = transform.InverseTransformPoint(ray.GetPoint(depth));
            min = Vector2.Min(min, corner);
            max = Vector2.Max(max, corner);
        }
        bounds = new Rect(min, max - min);
        return bounds.width > 0 && bounds.height > 0;
    }

    static bool SameBounds(Rect a, Rect b) =>
        (a.min - b.min).sqrMagnitude < .25f && (a.max - b.max).sqrMagnitude < .25f;

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive() || !fullscreen || vertices.currentVertCount == 0) return;
        if (captionArea.width > 0) { FillAroundCaption(vertices); return; }
        Rect layout = graphic.GetPixelAdjustedRect();
        var vertex = new UIVertex();
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            Vector2 corner = Rect.PointToNormalized(layout, vertex.position);
            vertex.position = Rect.NormalizedToPoint(coverage, corner);
            vertex.uv0 = uv.min + Vector2.Scale(vertex.uv0, uv.size);
            vertices.SetUIVertex(vertex, i);
        }
    }

    void FillAroundCaption(VertexHelper vertices)
    {
        var vertex = new UIVertex();
        vertices.PopulateUIVertex(ref vertex, 0);
        vertices.Clear();
        var x = new Vector4(coverage.xMin, captionArea.xMin, captionArea.xMax, coverage.xMax);
        var y = new Vector4(coverage.yMin, captionArea.yMin, captionArea.yMax, coverage.yMax);
        var u = new Vector4(uv.xMin, captionUV.xMin, captionUV.xMax, uv.xMax);
        var v = new Vector4(uv.yMin, captionUV.yMin, captionUV.yMax, uv.yMax);
        for (int row = 0; row < 4; row++)
        for (int col = 0; col < 4; col++)
        {
            vertex.position = new Vector2(x[col], y[row]);
            vertex.uv0 = new Vector2(u[col], v[row]);
            vertices.AddVert(vertex);
            if (row == 0 || col == 0) continue;
            int i = row * 4 + col;
            vertices.AddTriangle(i - 5, i - 1, i);
            vertices.AddTriangle(i, i - 4, i - 5);
        }
    }
}
