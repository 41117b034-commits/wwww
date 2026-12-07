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
    const float EyeEdgeMargin = .235f;
    static readonly int PictureBounds = Shader.PropertyToID("_PictureBounds");
    static readonly int BackdropSampling = Shader.PropertyToID("_BackdropSampling");
    static readonly int BackdropTexture = Shader.PropertyToID("_BackdropTex");
    Rect coverage, overlap, uv;
    Material filmMaterial, originalMaterial;
    int firstFrame;
    bool fullscreen;

    public void Bind(Camera camera, VideoPlayer video, Chapter2OpeningFraming layout)
    {
        view = camera;
        player = video;
        framing = layout && layout.clip == video.clip ? layout : null;
        RestoreMaterial();
        graphic.SetVerticesDirty();
    }

    void LateUpdate()
    {
        if (!view || !view.stereoEnabled || !player || !player.clip ||
            !graphic.canvas || graphic.canvas.renderMode != RenderMode.WorldSpace)
        {
            RestoreMaterial();
            return;
        }

        var plane = new Plane(transform.forward, transform.position);
        if (!EyeBounds(Camera.MonoOrStereoscopicEye.Left, plane, out Rect left) ||
            !EyeBounds(Camera.MonoOrStereoscopicEye.Right, plane, out Rect right)) return;
        Vector2 min = Vector2.Min(left.min, right.min), max = Vector2.Max(left.max, right.max);
        Vector2 margin = (max - min) * .01f;
        var both = new Rect(min - margin, max - min + 2f * margin);
        Vector2 innerMin = Vector2.Max(left.min + left.size * EyeEdgeMargin, right.min + right.size * EyeEdgeMargin);
        Vector2 innerMax = Vector2.Min(left.max - left.size * EyeEdgeMargin, right.max - right.size * EyeEdgeMargin);
        var shared = new Rect(innerMin, innerMax - innerMin);
        if (shared.width <= 0f || shared.height <= 0f) return;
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

        // Cover the union of the eyes. Fit the entire authored picture inside
        // their intersection, with room for the wearer to see all four edges.
        float pixelAspect = player.clip.pixelAspectRatioDenominator == 0 ? 1f :
            (float)player.clip.pixelAspectRatioNumerator / player.clip.pixelAspectRatioDenominator;
        float aspect = player.clip.width * pixelAspect * source.width / (player.clip.height * source.height);
        float width = Mathf.Min(shared.width, shared.height * aspect);
        Vector2 size = new Vector2(width, width / aspect);
        var picture = new Rect(shared.center - size * .5f, size);
        var scale = new Vector2(source.width / picture.width, source.height / picture.height);
        uv = new Rect(source.min + Vector2.Scale(coverage.min - picture.min, scale),
            Vector2.Scale(coverage.size, scale));
        filmMaterial.SetVector(PictureBounds, new Vector4(source.xMin, source.yMin, source.xMax, source.yMax));
        // Captioned shots have a clean full-resolution frame from the same sequence.
        // Other shots use the current movie frame in both the centre and the surround.
        Rect backdrop = shot.surroundStill ? new Rect(0, 0, 1, 1) : source;
        float zoom = Mathf.Min(backdrop.width / uv.width, backdrop.height / uv.height);
        Vector2 origin = backdrop.center - uv.center * zoom;
        filmMaterial.SetVector(BackdropSampling, new Vector4(zoom, origin.x, origin.y, shot.showWholeCard ? 0f : 1f));
        filmMaterial.SetTexture(BackdropTexture, shot.surroundStill ? (Texture)shot.surroundStill : player.targetTexture);
        graphic.SetVerticesDirty();
    }

    void RestoreMaterial()
    {
        if (!fullscreen) return;
        fullscreen = false;
        if (filmMaterial) filmMaterial.SetTexture(BackdropTexture, null);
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
