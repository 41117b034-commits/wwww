using UnityEngine;

// Work in a unit cylinder, with Y pointing through the opening. The model
// transform supplies the radius and depth, independently of the player's grip.
public sealed class Chapter1CupWine : MonoBehaviour
{
    const int Segments = 32;
    const int StripSize = 2 * (Segments + 1);
    static Mesh jarSurface;
    Mesh liquid;
    Transform surface;
    Vector3[] vertices, normals;
    Vector3 previous, velocity, slosh, sloshSpeed, lastNormal;
    bool sampled;

    internal static void Fill(Transform cup, Material wine, Material clay, Texture tile, bool footed)
    {
        if (!cup || cup.GetComponent<Chapter1CupWine>()) return;
        var model = cup.GetComponentInChildren<MeshFilter>(true);
        if (!model || !model.sharedMesh) return;
        if (clay && model.TryGetComponent(out MeshRenderer shell))
        {
            shell.sharedMaterial = clay;
            if (tile)
            {
                // Mirror a clean piece of the jar texture. The cup UVs
                // would otherwise cross gaps between islands on the jar atlas.
                var patch = new MaterialPropertyBlock();
                shell.GetPropertyBlock(patch);
                patch.SetTexture("_BaseMap", tile);
                patch.SetVector("_BaseMap_ST", new Vector4(7f, 8f, 0f, 0f));
                shell.SetPropertyBlock(patch);
            }
        }
        if (!wine) return;
        var fill = cup.gameObject.AddComponent<Chapter1CupWine>();
        fill.BuildLiquid();
        fill.surface = CreateSurface(model.transform, "小米酒液面", wine, fill.liquid);
        Bounds b = model.sharedMesh.bounds;
        // FeastCup is Z-up and has a raised foot. The taller hand cup is Y-up
        // with an off-centre opening. Both fits stop just inside the rim.
        if (footed)
        {
            fill.surface.localRotation = Quaternion.Euler(90f, 0, 0);
            fill.surface.localPosition = b.center + Vector3.forward * (.27f * b.size.z);
            fill.surface.localScale = new Vector3(b.size.x * .459f, b.size.z * .195f, b.size.x * .459f);
        }
        else
        {
            fill.surface.localPosition = b.center + Vector3.Scale(b.size, new Vector3(.062f, .081f, -.022f));
            fill.surface.localScale = new Vector3(b.size.x * .369f, b.size.y * .375f, b.size.x * .369f);
        }
        fill.UpdateSurface();
    }

    public static void FillOpenJar(Transform jar, Material material)
    {
        if (!jar || !material || jar.GetComponent<Chapter1CupWine>()) return;
        if (!jarSurface) BuildJarSurface();
        jar.gameObject.AddComponent<Chapter1CupWine>();
        Transform top = CreateSurface(jar, "甕中米酒", material, jarSurface);
        top.localPosition = new Vector3(0f, 0f, .416f);
        top.localRotation = Quaternion.Euler(90f, 0f, 0f);
        top.localScale = new Vector3(.267f, .014f, .267f);
    }

    static Transform CreateSurface(Transform parent, string label, Material material, Mesh mesh)
    {
        var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    void BuildLiquid()
    {
        // Two strips share the low edge when the wine reaches the lip. No
        // triangle ever extends outside the vessel, including at a 90° roll.
        vertices = new Vector3[2 * StripSize];
        normals = new Vector3[vertices.Length];
        var indices = new int[2 * Segments * 6];
        int index = 0;
        for (int strip = 0; strip < 2; strip++)
        for (int i = 0; i < Segments; i++)
        {
            int a = strip * StripSize + 2 * i;
            indices[index++] = a; indices[index++] = a + 1; indices[index++] = a + 2;
            indices[index++] = a + 2; indices[index++] = a + 1; indices[index++] = a + 3;
        }
        liquid = new Mesh { name = "杯內米酒" };
        liquid.MarkDynamic();
        liquid.vertices = vertices;
        liquid.triangles = indices;
        liquid.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        Application.onBeforeRender += UpdateSurface;
    }

    // Integral of the filled fraction of a circular cross section, cut at x.
    static float SegmentIntegral(float x)
    {
        if (x <= -1f) return 0;
        if (x >= 1f) return x;
        return (x * Mathf.Acos(-x) + (2f + x * x) * Mathf.Sqrt(1f - x * x) / 3f) / Mathf.PI;
    }

    static float Level(float radial, float axial)
    {
        // Retain the serving during the quest. Integrate from base to rim to
        // keep the same volume as gravity moves through the cup's local axes.
        const float fraction = .82f;
        if (radial < (2f - 2f * fraction) * axial) return (2f * fraction - 1f) * axial;
        if (axial < .001f) return .528f * radial;
        float lo = 0, hi = radial + axial;
        for (int i = 0; i < 12; i++)
        {
            float mid = (lo + hi) * .5f;
            float area = SegmentIntegral((mid + axial) / radial) - SegmentIntegral((mid - axial) / radial);
            if (area * radial < 2f * axial * fraction) lo = mid;
            else hi = mid;
        }
        return (lo + hi) * .5f;
    }

    void LateUpdate()
    {
        if (!surface) return;
        float dt = Mathf.Min(Time.deltaTime, .05f);
        if (dt <= 0) return;
        Vector3 delta = (surface.position - previous) / Chapter1PlayerScale.UnitsPerMetre;
        previous = surface.position;
        if (!sampled || delta.sqrMagnitude > .09f)
        {
            velocity = slosh = sloshSpeed = Vector3.zero;
            sampled = true;
        }
        else
        {
            Vector3 speed = Vector3.ProjectOnPlane(delta, Vector3.up) / Mathf.Max(.005f, dt);
            sloshSpeed += Vector3.ClampMagnitude(speed - velocity, 1.5f) * 3f;
            velocity = speed;
            sloshSpeed = (sloshSpeed - slosh * (135f * dt)) * Mathf.Exp(-6f * dt);
            slosh = Vector3.ClampMagnitude(slosh + sloshSpeed * dt, .21f);
        }
        UpdateSurface();
    }

    // Re-sample after the last OpenXR pose, but integrate motion only once.
    [BeforeRenderOrder(110)]
    void UpdateSurface()
    {
        if (!surface || !isActiveAndEnabled) return;
        Vector3 n = surface.localToWorldMatrix.transpose.MultiplyVector(Vector3.up + slosh).normalized;
        if ((n - lastNormal).sqrMagnitude < .0000001f) return;
        lastNormal = n;
        float radial = new Vector2(n.x, n.z).magnitude;
        float h = Level(radial, Mathf.Abs(n.y));
        Vector3 across = radial > .00001f ? new Vector3(n.x, 0, n.z) / radial : Vector3.right;
        Vector3 side = Vector3.Cross(across, Vector3.up);
        Vector3 along = across * n.y - Vector3.up * radial;
        // p = n*h + along*t + side*z. Intersect with both ends and the
        // cylindrical wall. This parameterisation also works edge-on.
        float lo = -2, hi = 2;
        if (Mathf.Abs(n.y) > .00001f)
        {
            float middle = -h * radial / n.y;
            lo = middle - 1 / Mathf.Abs(n.y);
            hi = middle + 1 / Mathf.Abs(n.y);
        }
        if (radial > .00001f)
        {
            lo = Mathf.Max(lo, (h * n.y - 1) / radial);
            hi = Mathf.Min(hi, (h * n.y + 1) / radial);
        }
        WriteStrip(0, n * h, along, side, n, lo, hi);
        float lip = Mathf.Clamp((h - n.y) / Mathf.Max(.00001f, radial), -1f, 1f);
        WriteStrip(StripSize, Vector3.up, across, side, Vector3.up, -1f, lip);
        liquid.vertices = vertices;
        liquid.normals = normals;
    }

    void WriteStrip(int offset, Vector3 origin, Vector3 along, Vector3 side, Vector3 normal, float lo, float hi)
    {
        for (int i = 0; i <= Segments; i++)
        {
            float t = .5f - .5f * Mathf.Cos(Mathf.PI * i / Segments);
            Vector3 p = origin + along * Mathf.Lerp(lo, hi, t);
            Vector3 half = side * Mathf.Sqrt(Mathf.Max(0f, 1f - p.x * p.x - p.z * p.z));
            int k = offset + 2 * i;
            vertices[k] = p - half;
            vertices[k + 1] = p + half;
            normals[k] = normals[k + 1] = normal;
        }
    }

    void OnDisable() => sampled = false;

    void OnDestroy()
    {
        Application.onBeforeRender -= UpdateSurface;
        if (liquid) Destroy(liquid);
    }

    static void BuildJarSurface()
    {
        const int sides = 32;
        var vertices = new Vector3[sides * 2 + 1];
        var triangles = new int[sides * 9];
        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2 / sides;
            var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            int inner = i + 1, next = (i + 1) % sides + 1;
            vertices[inner] = radial * .92f;
            vertices[inner + sides] = radial + Vector3.up * .22f;
            int n = i * 9;
            triangles[n] = 0; triangles[n+1] = next; triangles[n+2] = inner;
            triangles[n+3] = inner; triangles[n+4] = next+sides; triangles[n+5] = inner+sides;
            triangles[n+6] = inner; triangles[n+7] = next; triangles[n+8] = next+sides;
        }
        jarSurface = new Mesh { name = "甕中米酒與液面邊緣", vertices = vertices, triangles = triangles };
        var normals = new Vector3[vertices.Length];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
        jarSurface.normals = normals;
    }
}
