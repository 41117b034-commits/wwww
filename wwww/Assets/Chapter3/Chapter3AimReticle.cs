using UnityEngine;
using UnityEngine.UI;

// A single, untextured HUD graphic shared by the road, school and forest encounters.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class Chapter3AimReticle : MaskableGraphic
{
    static readonly Color32 Outline = new Color32(32, 27, 23, 255);
    static readonly Color32 Ivory = new Color32(255, 247, 217, 255);
    static readonly Color32 Amber = new Color32(255, 206, 103, 255);
    static readonly Color32 Brass = new Color32(202, 157, 91, 255);
    Chapter3Weapons.Weapon weapon;
    float focus;
    Canvas worldCanvas;
    Transform hudParent;
    int hudIndex;

    public bool PlaceInWorld(Transform owner, Camera view, Vector3 point)
    {
        Vector3 offset = point - view.transform.position;
        if (Vector3.Dot(offset, view.transform.forward) <= view.nearClipPlane + .015f) return false;
        if (!worldCanvas)
        {
            // The reticle can leave the HUD before its first visible frame.
            // Give the tracked graphic the same depth-independent material here.
            if (!TryGetComponent<GameDialogueOverlayGraphic>(out _)) gameObject.AddComponent<GameDialogueOverlayGraphic>();
            worldCanvas = new GameObject("手把準星", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            worldCanvas.gameObject.layer = gameObject.layer;
            worldCanvas.transform.SetParent(owner, false);
            worldCanvas.renderMode = RenderMode.WorldSpace;
            worldCanvas.worldCamera = view;
            ((RectTransform)worldCanvas.transform).sizeDelta = rectTransform.sizeDelta;
        }
        if (transform.parent != worldCanvas.transform)
        {
            hudParent = transform.parent;
            hudIndex = transform.GetSiblingIndex();
            transform.SetParent(worldCanvas.transform, false);
            rectTransform.anchoredPosition3D = Vector3.zero;
        }
        worldCanvas.transform.SetPositionAndRotation(point - offset * .002f, view.transform.rotation);
        worldCanvas.transform.localScale = Vector3.one * (.00082f * offset.magnitude);
        return true;
    }

    public void RestoreHud()
    {
        if (!hudParent) return;
        transform.SetParent(hudParent, false);
        transform.SetSiblingIndex(hudIndex);
        rectTransform.anchoredPosition3D = Vector3.zero;
        hudParent = null;
    }

    public void SetState(bool visible, Chapter3Weapons.Weapon selected, float aim)
    {
        if (enabled != visible) enabled = visible;
        if (!visible || (weapon == selected && Mathf.Approximately(focus, aim))) return;
        weapon = selected;
        focus = aim;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Vector2 center = rectTransform.rect.center;
        if (weapon == Chapter3Weapons.Weapon.Knife)
        {
            // Retain the small interaction cross for the knife.
            Quad(mesh, center + new Vector2(-6, -1), center + new Vector2(-6, 1),
                center + new Vector2(6, 1), center + new Vector2(6, -1), Ivory);
            Quad(mesh, center + new Vector2(-1, -6), center + new Vector2(-1, 6),
                center + new Vector2(1, 6), center + new Vector2(1, -6), Ivory);
            return;
        }

        if (focus < 1)
        {
            float radius = Mathf.Lerp(20, 13, focus);
            for (int i = 0; i < 4; i++)
            {
                float angle = 45 + i * 90;
                Arc(mesh, center, angle, 23, radius, 3.6f, Fade(Outline, 1 - focus));
                Arc(mesh, center, angle, 17, radius, 1.7f, Fade(Ivory, 1 - focus));
            }
            Diamond(mesh, center, 5.8f, Fade(Outline, 1 - focus));
            Diamond(mesh, center, 3.6f, Fade(Ivory, 1 - focus));
        }
        if (focus <= 0) return;
        float gap = Mathf.Lerp(43, 16.5f, focus);
        var border = Fade(Outline, focus);
        var bone = Fade(Ivory, focus);
        var brass = Fade(Brass, focus);
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        {
            Vector2 tip = center + new Vector2(x * gap, 0);
            Vector2 elbow = tip + new Vector2(x * 8, y * 7.4f);
            Vector2 accent = elbow + Vector2.right * (x * 6.4f);
            Stroke(mesh, tip, elbow, 2.5f, 2.05f, border);
            Stroke(mesh, elbow, accent + Vector2.right * (x * 3.6f), 2.05f, 1.52f, border);
            Stroke(mesh, tip, elbow, 1.4f, .99f, bone);
            Stroke(mesh, elbow, accent, .99f, .65f, bone);
            Stroke(mesh, accent, accent + Vector2.right * (x * 3.6f), .73f, .50f, brass);
        }
        Stroke(mesh, center + Vector2.down * 14, center + Vector2.down * 20, 1.95f, 1.48f, border);
        Stroke(mesh, center + Vector2.down * 14, center + Vector2.down * 20, .92f, .53f, bone);
        DiamondRing(mesh, center, 6.8f, 1.7f, border);
        DiamondRing(mesh, center, 5.6f, 3.0f, Fade(Amber, focus));
        Diamond(mesh, center, 1.10f, bone);
    }

    static Color32 Fade(Color32 tint, float amount)
    {
        tint.a = (byte)Mathf.RoundToInt(255 * amount);
        return tint;
    }
    static void Stroke(VertexHelper mesh, Vector2 a, Vector2 b, float from, float to, Color32 tint)
    {
        Vector2 side = Vector2.Perpendicular((b - a).normalized);
        Quad(mesh, a + side * from, b + side * to, b - side * to, a - side * from, tint);
    }
    static void DiamondRing(VertexHelper mesh, Vector2 center, float outer, float inner, Color32 tint)
    {
        Vector2 a = Vector2.up;
        for (int i = 0; i < 4; i++)
        {
            Vector2 b = Vector2.Perpendicular(a);
            Quad(mesh, center + a * inner, center + b * inner, center + b * outer, center + a * outer, tint);
            a = b;
        }
    }

    static void Arc(VertexHelper mesh, Vector2 center, float angle, float halfArc, float radius, float halfWidth, Color32 tint)
    {
        const int segments = 8;
        int first = mesh.currentVertCount;
        for (int i = 0; i <= segments; i++)
        {
            float a = (angle - halfArc + 2 * halfArc * i / segments) * Mathf.Deg2Rad;
            var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            mesh.AddVert(center + radial * (radius + halfWidth), tint, Vector2.zero);
            mesh.AddVert(center + radial * (radius - halfWidth), tint, Vector2.zero);
            if (i == 0) continue;
            int n = first + 2 * i;
            mesh.AddTriangle(n - 2, n - 1, n);
            mesh.AddTriangle(n, n - 1, n + 1);
        }
    }

    static void Diamond(VertexHelper mesh, Vector2 center, float radius, Color32 tint)
    {
        Quad(mesh, center + Vector2.left * radius, center + Vector2.up * radius,
            center + Vector2.right * radius, center + Vector2.down * radius, tint);
    }

    static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
    {
        int first = mesh.currentVertCount;
        mesh.AddVert(a, tint, Vector2.zero);
        mesh.AddVert(b, tint, Vector2.zero);
        mesh.AddVert(c, tint, Vector2.zero);
        mesh.AddVert(d, tint, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
}
