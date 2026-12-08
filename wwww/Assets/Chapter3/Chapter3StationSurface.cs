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

    public static void Build(Mesh mesh, Transform space, IList<BoxCollider> slabs)
    {
        var covered = new List<List<Vector2>>();
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        foreach (var slab in slabs)
        {
            var outline = new List<Vector2>(4);
            float height = 0;
            foreach (var corner in Corners)
            {
                var top = slab.center + Vector3.Scale(slab.size, new Vector3(corner.x, .5f, corner.y));
                var point = space.InverseTransformPoint(slab.transform.TransformPoint(top));
                outline.Add(new Vector2(point.x, point.z));
                height = point.y;
            }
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
                    triangles.Add(first); triangles.Add(first + i + 1); triangles.Add(first + i);
                }
            }
            covered.Add(outline);
        }
        mesh.Clear();
        mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.SetUVs(0, uv);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
    }

    static void Subtract(List<Vector2> polygon, List<Vector2> clip, List<List<Vector2>> output)
    {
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
