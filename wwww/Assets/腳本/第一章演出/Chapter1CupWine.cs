using UnityEngine;

// The rim is measured before any hand mesh is attached.
public sealed class Chapter1CupWine : MonoBehaviour
{
    static Mesh surfaceMesh;
    static Material wine;
    Transform surface;
    Quaternion level;
    Vector3 previous;

    public static void Fill(Transform cup)
    {
        if (!cup || cup.GetComponent<Chapter1CupWine>()) return;
        var parts = cup.GetComponentsInChildren<MeshRenderer>();
        if (parts.Length == 0) return;
        Bounds bounds = parts[0].bounds;
        foreach (var part in parts) bounds.Encapsulate(part.bounds);
        var fill = cup.gameObject.AddComponent<Chapter1CupWine>();
        var go = new GameObject("小米酒液面", typeof(MeshFilter), typeof(MeshRenderer));
        if (!surfaceMesh) BuildSurface();
        go.GetComponent<MeshFilter>().sharedMesh = surfaceMesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = wine;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fill.surface = go.transform;
        fill.surface.position = new Vector3(bounds.center.x, bounds.max.y - bounds.size.y * .105f, bounds.center.z);
        fill.surface.localScale = new Vector3(bounds.size.x * .39f, bounds.size.y * .035f, bounds.size.z * .39f);
        fill.surface.SetParent(cup, true);
        fill.level = fill.surface.localRotation;
        fill.previous = cup.position;
    }

    static void BuildSurface()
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
        surfaceMesh = new Mesh { name = "杯中酒與液面邊緣", vertices = vertices, triangles = triangles };
        surfaceMesh.RecalculateNormals();
        wine = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        wine.color = new Color(.76f,.51f,.23f);
        if (wine.HasProperty("_Smoothness")) wine.SetFloat("_Smoothness", .88f);
    }

    void LateUpdate()
    {
        if (!surface) return;
        Quaternion neutral = transform.rotation * level;
        Vector3 up = neutral * Vector3.up;
        float incline = Vector3.Dot(up, Vector3.up);
        if (surface.gameObject.activeSelf != (incline > .45f)) surface.gameObject.SetActive(incline > .45f);
        Vector3 motion = Vector3.ClampMagnitude((transform.position - previous) / Mathf.Max(.005f,Time.deltaTime), 1.5f);
        previous = transform.position;
        Vector3 normal = Vector3.RotateTowards(up, Vector3.up - Vector3.ProjectOnPlane(motion,Vector3.up) * .055f, .085f, 0);
        surface.rotation = Quaternion.Slerp(surface.rotation, Quaternion.FromToRotation(up, normal) * neutral, 1-Mathf.Exp(-10*Time.deltaTime));
    }
}
