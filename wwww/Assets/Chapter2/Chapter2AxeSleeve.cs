using UnityEngine;
using UnityEngine.Rendering;

// The first rings sit inside the gripping palm. The last ring tucks behind
// the viewer so a raised or turned wrist never exposes a free end.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class Chapter2AxeSleeve : MonoBehaviour
{
    const int Sides = 16, Rings = 14;
    readonly Vector3[] centers = new Vector3[Rings];
    readonly Vector3[] vertices = new Vector3[Rings * (Sides + 1)];
    readonly Vector3[] normals = new Vector3[Rings * (Sides + 1)];
    static readonly float[] Radius = { .017f,.021f,.023f,.027f,.030f,.034f,.045f,.049f,.050f,.052f,.062f,.073f,.074f,.068f };
    Transform hand;
    Chapter2Player player;
    Mesh mesh;

    public void Bind(Transform grip, Chapter2Player wearer, Material skin, Material cloth, Material cuff)
    {
        hand = grip;
        player = wearer;
        mesh = new Mesh { name = "Continuous wrist and woven sleeve" };
        mesh.MarkDynamic();
        var uv = new Vector2[vertices.Length];
        var indices = new System.Collections.Generic.List<int>[] {
            new System.Collections.Generic.List<int>(), new System.Collections.Generic.List<int>(), new System.Collections.Generic.List<int>()
        };
        for (int ring = 0; ring < Rings; ring++)
        {
            for (int side = 0; side <= Sides; side++)
            {
                int index = ring * (Sides + 1) + side;
                // Mirror repeats within a single intact cloth island of the project's youth costume atlas.
                float u = Mathf.PingPong(4f * side / Sides, 1f);
                float v = Mathf.PingPong((ring - 3) * .64f, 1f);
                Vector2 near = Vector2.Lerp(new Vector2(.442f,.462f),new Vector2(.532f,.436f),u);
                Vector2 far = Vector2.Lerp(new Vector2(.420f,.413f),new Vector2(.494f,.384f),u);
                uv[index] = Vector2.Lerp(near, far, v);
                if (side == Sides || ring == Rings - 1) continue;
                int next = index + Sides + 1;
                var triangles = indices[ring < 3 ? 0 : ring == 3 ? 2 : 1];
                triangles.Add(index); triangles.Add(index + 1); triangles.Add(next);
                triangles.Add(index + 1); triangles.Add(next + 1); triangles.Add(next);
            }
        }
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.subMeshCount = indices.Length;
        for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
        GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = GetComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { skin, cloth, cuff };
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        LateUpdate();
    }

    void LateUpdate()
    {
        if (!hand || !player || !player.view) return;
        Transform eye = player.view.transform;
        bool left = hand.localScale.z < 0;
        Vector3 side = player.transform.right * (left ? -1f : 1f);
        Vector3 shoulder = eye.position + side * .18f - Vector3.up * .24f - player.transform.forward * .09f;
        centers[0] = hand.TransformPoint(new Vector3(.038f,-.024f,.006f));
        Vector3 palm = centers[0];
        float scale = hand.TransformVector(Vector3.up).magnitude;
        Vector3 reach = shoulder - palm;
        Vector3 pole = Vector3.ProjectOnPlane(side * .60f - Vector3.up - player.transform.forward * .24f, reach);
        Vector3 elbow = palm + reach * .48f + pole.normalized *
            Mathf.Sqrt(Mathf.Max(.0004f, .29f * .29f - reach.sqrMagnitude * .24f));
        Vector3 forearm = elbow - palm;
        Vector3 wristDirection = forearm.normalized;
        Vector3 palmDirection = hand.TransformVector(new Vector3(.8f,-.4f,-.18f)).normalized;
        float alignment = Mathf.Max(0f, Vector3.Dot(wristDirection, palmDirection));
        wristDirection = Vector3.Slerp(wristDirection, palmDirection, .25f * alignment);
        Vector3 wrist = palm + wristDirection * Mathf.Min(.067f * scale, forearm.magnitude * .38f);
        centers[1] = Vector3.Lerp(palm, wrist, .37f);
        centers[2] = Vector3.Lerp(palm, wrist, .73f);
        centers[3] = wrist;
        centers[4] = Vector3.Lerp(wrist, elbow, .06f);
        centers[5] = Vector3.Lerp(wrist, elbow, .19f);
        centers[6] = Vector3.Lerp(wrist, elbow, .56f);
        centers[7] = Vector3.Lerp(elbow, wrist, .19f);
        centers[9] = Vector3.Lerp(elbow, shoulder, .19f);
        centers[8] = (centers[7] + 2f * elbow + centers[9]) * .25f;
        centers[10] = Vector3.Lerp(centers[9], shoulder, .52f);
        centers[11] = shoulder;
        // Continue behind the shoulder, clear of the near plane when looking down.
        Vector3 back = shoulder + side * .12f - player.transform.forward * .22f;
        back -= eye.forward * Mathf.Max(0f, Vector3.Dot(back - eye.position, eye.forward) + .16f);
        centers[12] = Vector3.Lerp(shoulder, back, .48f);
        centers[13] = back;
        Vector3 previousAxis = (centers[1] - palm).normalized;
        Vector3 across = Vector3.ProjectOnPlane(hand.up, previousAxis);
        for (int ring = 0; ring < Rings; ring++)
        {
            Vector3 axis = (centers[Mathf.Min(Rings - 1,ring + 1)] - centers[Mathf.Max(0,ring - 1)]).normalized;
            across = Quaternion.FromToRotation(previousAxis, axis) * across;
            if (across.sqrMagnitude < .0001f)
                across = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.forward);
            across.Normalize();
            previousAxis = axis;
            Vector3 around = Vector3.Cross(axis, across);
            float thickness = ring <= 3 ? .80f : ring == 4 ? .87f : .96f;
            for (int i = 0; i <= Sides; i++)
            {
                float angle = 2f * Mathf.PI * i / Sides;
                Vector3 wide = across * Mathf.Cos(angle), narrow = around * Mathf.Sin(angle);
                int index = ring * (Sides + 1) + i;
                vertices[index] = transform.InverseTransformPoint(centers[ring] + (wide + narrow * thickness) * (Radius[ring] * scale));
                normals[index] = transform.InverseTransformDirection((wide + narrow / thickness).normalized);
            }
        }
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.RecalculateBounds();
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }
}
