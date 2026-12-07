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
    const float EyeEdgeMargin = .09f;
    static readonly int PictureBounds = Shader.PropertyToID("_PictureBounds");
    static readonly int SurroundTexture = Shader.PropertyToID("_SurroundTex");
    Rect coverage, overlap, uv;
    Material filmMaterial, originalMaterial;
    RenderTexture surround;
    Texture lastTexture;
    long lastVideoFrame;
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
        if (!sameLayout)
            filmMaterial.SetTexture(SurroundTexture, shot.showWholeCard ? Texture2D.blackTexture : (Texture)surround);
        if (!shot.showWholeCard) UpdateSurround(((RawImage)graphic).texture, source, frame);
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
        graphic.SetVerticesDirty();
    }

    void UpdateSurround(Texture movie, Rect picture, long frame)
    {
        if (!movie || (surround && movie == lastTexture && frame == lastVideoFrame)) return;
        if (!surround)
        {
            // A tiny mip chain supplies soft colours without stretching individual
            // pixels, figures or subtitles across the wearer's peripheral vision.
            surround = new RenderTexture(64, 40, 0, RenderTextureFormat.ARGB32)
            {
                name = "Chapter 2 film surround",
                hideFlags = HideFlags.HideAndDontSave,
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            filmMaterial.SetTexture(SurroundTexture, surround);
        }
        var previous = RenderTexture.active;
        Graphics.Blit(movie, surround, picture.size, picture.min);
        RenderTexture.active = previous;
        lastTexture = movie;
        lastVideoFrame = frame;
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
        if (surround)
        {
            filmMaterial.SetTexture(SurroundTexture, null);
            surround.Release();
            Destroy(surround);
            surround = null;
            lastTexture = null;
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
