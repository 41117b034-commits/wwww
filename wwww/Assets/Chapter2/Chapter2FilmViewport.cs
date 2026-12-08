using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// A single movie surface covers both eyes. Keep the shortcut inside their shared view.
[DisallowMultipleComponent, RequireComponent(typeof(RawImage))]
public sealed class Chapter2FilmViewport : BaseMeshEffect
{
    Camera view;
    VideoPlayer player;
    Chapter2OpeningFraming framing;
    RectTransform shortcut;
    const float EyeEdgeMargin = .04f;
    static readonly int PictureBounds = Shader.PropertyToID("_PictureBounds");
    Rect coverage, overlap, uv;
    Material filmMaterial, originalMaterial;
    int firstFrame;
    bool fullscreen;

    public void Bind(Camera camera, VideoPlayer video, Chapter2OpeningFraming layout, RectTransform skipPrompt = null)
    {
        view = camera;
        player = video;
        framing = layout && layout.clip == video.clip ? layout : null;
        shortcut = skipPrompt;
        RestoreMaterial();
        graphic.SetVerticesDirty();
    }

    void LateUpdate()
    {
        if (!view || !player || !player.clip || !graphic.canvas)
        {
            RestoreMaterial();
            return;
        }

        Rect both = graphic.GetPixelAdjustedRect(), shared = both;
        if (graphic.canvas.renderMode == RenderMode.WorldSpace && view.stereoEnabled)
        {
            var plane = new Plane(transform.forward, transform.position);
            if (!EyeBounds(Camera.MonoOrStereoscopicEye.Left, plane, out Rect left) ||
                !EyeBounds(Camera.MonoOrStereoscopicEye.Right, plane, out Rect right)) return;
            Vector2 min = Vector2.Min(left.min, right.min), max = Vector2.Max(left.max, right.max);
            Vector2 margin = (max - min) * .01f;
            both = new Rect(min - margin, max - min + 2f * margin);
            Vector2 innerMin = Vector2.Max(left.min + left.size * EyeEdgeMargin, right.min + right.size * EyeEdgeMargin);
            Vector2 innerMax = Vector2.Min(left.max - left.size * EyeEdgeMargin, right.max - right.size * EyeEdgeMargin);
            shared = new Rect(innerMin, innerMax - innerMin);
        }
        if (both.width <= 0f || both.height <= 0f || shared.width <= 0f || shared.height <= 0f) return;
        long frame = player.frame;
        var shot = framing ? framing.ShotAt(System.Math.Max(0L, frame)) : default;
        Rect source = shot.PictureRect(player.clip);
        bool sameLayout = fullscreen && firstFrame == shot.firstFrame && SameBounds(coverage, both) && SameBounds(overlap, shared);
        if (!fullscreen)
        {
            originalMaterial = graphic.material;
            if (!filmMaterial) filmMaterial = new Material(Resources.Load<Shader>("DialogueUI/FullFrameFilm"))
                { hideFlags = HideFlags.HideAndDontSave };
            graphic.material = filmMaterial;
            fullscreen = true;
        }
        if (sameLayout) return;
        firstFrame = shot.firstFrame;
        coverage = both;
        overlap = shared;
        if (shortcut)
        {
            // These coordinates are on the movie plane. In a headset its visible
            // extent is larger than the original canvas rectangle.
            shortcut.anchorMin = shortcut.anchorMax = graphic.rectTransform.pivot;
            shortcut.anchoredPosition = new Vector2(shared.center.x, shared.yMin + shared.height * .89f);
            float labelWidth = shared.width * .25f;
            shortcut.sizeDelta = new Vector2(labelWidth, Mathf.Min(shared.height * .065f, labelWidth * .24f));
        }

        // One projection for both eyes. Ordinary shots fill the view. Protect the
        // embedded text before choosing the zoom for a captioned shot.
        float pixelAspect = player.clip.pixelAspectRatioDenominator == 0 ? 1f :
            (float)player.clip.pixelAspectRatioNumerator / player.clip.pixelAspectRatioDenominator;
        float aspect = player.clip.width * pixelAspect * source.width / (player.clip.height * source.height);
        float width = Mathf.Max(both.width, both.height * aspect);
        if (shot.showWholeCard) width = Mathf.Min(shared.width, shared.height * aspect);
        else if (shot.centeredCaptionWidth > 0f)
            width = Mathf.Min(width, shared.width * source.width / shot.centeredCaptionWidth, shared.height * aspect);
        Vector2 size = new Vector2(width, width / aspect);
        var center = shot.showWholeCard || shot.centeredCaptionWidth > 0f ? shared.center : both.center;
        var picture = new Rect(center - size * .5f, size);
        if (shot.keepBottomCaption) picture.y = shared.yMin;
        var scale = new Vector2(source.width / picture.width, source.height / picture.height);
        uv = new Rect(source.min + Vector2.Scale(coverage.min - picture.min, scale),
            Vector2.Scale(coverage.size, scale));
        filmMaterial.SetVector(PictureBounds, new Vector4(source.xMin, source.yMin, source.xMax, source.yMax));
        graphic.SetVerticesDirty();
    }

    void RestoreMaterial()
    {
        if (!fullscreen) return;
        fullscreen = false;
        if (graphic)
        {
            graphic.material = originalMaterial;
            graphic.SetVerticesDirty();
        }
    }

    protected override void OnDisable()
    {
        RestoreMaterial();
        base.OnDisable();
    }

    protected override void OnDestroy()
    {
        if (filmMaterial) Destroy(filmMaterial);
        base.OnDestroy();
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
}
