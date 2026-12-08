using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// The black surround covers both eyes. The complete movie sits inside their shared view.
[DisallowMultipleComponent, RequireComponent(typeof(RawImage))]
public sealed class Chapter2FilmViewport : BaseMeshEffect
{
    Camera view;
    VideoPlayer player;
    RectTransform shortcut;
    const float EyeEdgeMargin = .12f;
    Rect coverage, overlap, uv;
    Material filmMaterial, originalMaterial;
    bool fullscreen, wasStereo;

    public void Bind(Camera camera, VideoPlayer video, RectTransform skipPrompt = null)
    {
        view = camera;
        player = video;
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

        Rect screen = graphic.GetPixelAdjustedRect();
        Rect both = screen, shared = screen;
        bool stereo = graphic.canvas.renderMode == RenderMode.WorldSpace && view.stereoEnabled;
        if (stereo)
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
        if (screen.width <= 0f || screen.height <= 0f || player.clip.width == 0 || player.clip.height == 0) return;
        if (fullscreen && wasStereo == stereo && SameBounds(coverage, both) && SameBounds(overlap, shared)) return;
        if (!fullscreen)
        {
            originalMaterial = graphic.material;
            if (!filmMaterial) filmMaterial = new Material(Resources.Load<Shader>("DialogueUI/FullFrameFilm"))
                { hideFlags = HideFlags.HideAndDontSave };
            graphic.material = filmMaterial;
            fullscreen = true;
        }
        wasStereo = stereo;
        coverage = both;
        overlap = shared;
        float pixelAspect = player.clip.pixelAspectRatioDenominator == 0 ? 1f :
            (float)player.clip.pixelAspectRatioNumerator / player.clip.pixelAspectRatioDenominator;
        float aspect = player.clip.width * pixelAspect / player.clip.height;
        // Cap the physical screen size even when a headset has a very wide field of view.
        float maxWidth = Mathf.Min(screen.width, shared.width);
        float maxHeight = Mathf.Min(screen.height, shared.height * (stereo ? .78f : 1f));
        float width = Mathf.Min(maxWidth, maxHeight * aspect);
        Vector2 size = new Vector2(width, width / aspect);
        var picture = new Rect(shared.center - size * .5f, size);
        uv = new Rect((coverage.xMin - picture.xMin) / size.x, (coverage.yMin - picture.yMin) / size.y,
            coverage.width / size.x, coverage.height / size.y);
        if (shortcut)
        {
            shortcut.anchorMin = shortcut.anchorMax = graphic.rectTransform.pivot;
            float labelWidth = shared.width * .25f;
            float labelHeight = Mathf.Min(shared.height * .065f, labelWidth * .24f);
            shortcut.sizeDelta = new Vector2(labelWidth, labelHeight);
            float labelY = stereo
                ? Mathf.Min(shared.yMax - labelHeight * .5f, picture.yMax + shared.height * .025f + labelHeight * .5f)
                : shared.yMin + shared.height * .89f;
            shortcut.anchoredPosition = new Vector2(shared.center.x, labelY);
        }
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
