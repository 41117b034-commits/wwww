using System.Collections.Generic;
using UnityEngine;

// The courtyard and road colliders can overlap at bends. Paint their union
// once so the depth buffer never has to choose between two dirt surfaces.
public static class Chapter3StationSurface
{
    static readonly Vector2[] Corners = {
        new Vector2(-.5f, -.5f), new Vector2(.5f, -.5f),
        new Vector2(.5f, .5f), new Vector2(-.5f, .5f)
    };

    public static void Build(Mesh mesh, Transform space, IList<BoxCollider> slabs, BoxCollider adjoiningRoad = null)
    {
        var covered = new List<List<Vector2>>();
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var courtyard = new List<int>();
        var trail = new List<int>();
        if (adjoiningRoad) covered.Add(TopOutline(adjoiningRoad, space, out _));
        foreach (var slab in slabs)
        {
            var outline = TopOutline(slab, space, out float height);
            AddSurface(outline, height, covered, vertices, uv, slab.name == "庭院可行走地面" ? courtyard : trail);
        }
        WriteMesh(mesh, vertices, uv, courtyard, trail);
    }

    static List<Vector2> TopOutline(BoxCollider slab, Transform space, out float height)
    {
        var outline = new List<Vector2>(4);
        height = 0;
        foreach (var corner in Corners)
        {
            var top = slab.center + Vector3.Scale(slab.size, new Vector3(corner.x, .5f, corner.y));
            var point = space.InverseTransformPoint(slab.transform.TransformPoint(top));
            outline.Add(new Vector2(point.x, point.z));
            height = point.y;
        }
        if (SignedArea(outline) < 0) outline.Reverse();
        return outline;
    }

    // The baked campus batch contains only the field, clearings and dirt paths.
    // Keep their footprint, including the two forked approaches at the gate.
    public static void UnifySchoolGround(Mesh mesh, int fieldIndexCount)
    {
        var source = mesh.vertices;
        var indices = mesh.triangles;
        var covered = new List<List<Vector2>>();
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var field = new List<int>();
        var trail = new List<int>();
        for (int i = 0; i < indices.Length; i += 3)
        {
            var outline = new List<Vector2>(3);
            for (int j = 0; j < 3; j++)
            {
                Vector3 v = source[indices[i + j]];
                outline.Add(new Vector2(v.x, v.z));
            }
            AddSurface(outline, .018f, covered, vertices, uv, i < fieldIndexCount ? field : trail);
        }
        WriteMesh(mesh, vertices, uv, field, trail);
    }

    static void AddSurface(List<Vector2> outline, float height, List<List<Vector2>> covered,
        List<Vector3> vertices, List<Vector2> uv, List<int> triangles)
    {
        if (SignedArea(outline) < 0) outline.Reverse();
        var pieces = new List<List<Vector2>> { outline };
        foreach (var earlier in covered)
        {
            var next = new List<List<Vector2>>();
            foreach (var piece in pieces) Subtract(piece, earlier, next);
            pieces = next;
        }
        foreach (var piece in pieces)
        {
            int first = vertices.Count;
            foreach (var p in piece)
            {
                vertices.Add(new Vector3(p.x, height, p.y));
                uv.Add(p / 8f);
            }
            for (int i = 1; i + 1 < piece.Count; i++)
            {
                if (Cross(piece[i] - piece[0], piece[i + 1] - piece[0]) <= .000001f) continue;
                triangles.Add(first); triangles.Add(first + i + 1); triangles.Add(first + i);
            }
        }
        covered.Add(outline);
    }

    static void WriteMesh(Mesh mesh, List<Vector3> vertices, List<Vector2> uv, List<int> packed, List<int> trail)
    {
        mesh.Clear();
        mesh.SetVertices(vertices); mesh.SetUVs(0, uv);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(packed, 0); mesh.SetTriangles(trail, 1);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
    }

    static void Subtract(List<Vector2> polygon, List<Vector2> clip, List<List<Vector2>> output)
    {
        // Disjoint polygons, including ones sharing just an edge, need no cuts.
        for (int i = 0; i < clip.Count; i++)
        {
            var a = clip[i]; var edge = clip[(i + 1) % clip.Count] - a;
            if (polygon.TrueForAll(p => Cross(edge, p - a) <= .000001f))
            { output.Add(polygon); return; }
        }
        for (int i = 0; i < clip.Count && polygon.Count >= 3; i++)
        {
            var a = clip[i]; var b = clip[(i + 1) % clip.Count];
            var outside = Clip(polygon, a, b, false);
            if (SignedArea(outside) > .00001f) output.Add(outside);
            polygon = Clip(polygon, a, b, true);
        }
    }

    static List<Vector2> Clip(List<Vector2> polygon, Vector2 a, Vector2 b, bool inside)
    {
        var result = new List<Vector2>();
        for (int i = 0; i < polygon.Count; i++)
        {
            var p = polygon[i]; var q = polygon[(i + 1) % polygon.Count];
            float dp = Cross(b - a, p - a), dq = Cross(b - a, q - a);
            bool keepP = inside ? dp >= 0 : dp <= 0;
            bool keepQ = inside ? dq >= 0 : dq <= 0;
            if (keepP) result.Add(p);
            if (keepP != keepQ) result.Add(Vector2.LerpUnclamped(p, q, dp / (dp - dq)));
        }
        return result;
    }

    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    static float SignedArea(List<Vector2> polygon)
    {
        float area = 0;
        for (int i = 0; i < polygon.Count; i++) area += Cross(polygon[i], polygon[(i + 1) % polygon.Count]);
        return area * .5f;
    }
}
