using UnityEngine;
using UnityEngine.Rendering;

// Chapter3ViewArm selects PlayerGripHand in XR. Its wrist rounds off at z=-.170.
// The inner lip overlaps intact skin before the cap on either mirrored grip.
public sealed class Chapter3RifleSleeve : MonoBehaviour
{
    const int Sides = 24, Rings = 14, Stride = Sides + 1;
    static readonly Vector3[] Collar = {
        new Vector3(.023f,-.002f,-.140f), new Vector3(.023f,-.002f,-.1405f),
        new Vector3(.024f,-.003f,-.145f), new Vector3(.025f,-.004f,-.154f),
        new Vector3(.027f,-.006f,-.169f), new Vector3(.029f,-.008f,-.184f)
    };
    static readonly Vector2[] Width = {
        new Vector2(.018f,.026f), new Vector2(.034f,.047f), new Vector2(.035f,.048f),
        new Vector2(.036f,.049f), new Vector2(.037f,.049f), new Vector2(.039f,.050f),
        new Vector2(.044f,.054f), new Vector2(.051f,.059f), new Vector2(.058f,.063f),
        new Vector2(.060f,.065f), new Vector2(.068f,.073f), new Vector2(.083f,.082f),
        new Vector2(.083f,.082f), new Vector2(.072f,.072f)
    };
    readonly Vector3[] centers = new Vector3[Rings];
    readonly Vector3[] vertices = new Vector3[Rings * Stride + 1], normals = new Vector3[Rings * Stride + 1];
    readonly Vector2[] circle = new Vector2[Stride];
    Transform hand;
    Mesh mesh;
    bool left;
    Vector3[] fittedCollar;
    Vector2[] fittedWidth;
    bool shortCuffBuilt;

    internal static void Show(ref Chapter3RifleSleeve sleeve, Transform hand, bool left, Material cloth,
        Transform body, Transform eye, bool visible, bool carrying = false)
    {
        visible &= hand && hand.gameObject.activeInHierarchy && cloth;
        if (!sleeve && visible) sleeve = Create(hand, left, cloth);
        if (!sleeve) return;
        if (sleeve.gameObject.activeSelf != visible) sleeve.gameObject.SetActive(visible);
        if (visible) sleeve.Follow(body, eye, carrying: carrying);
    }

    internal static Chapter3RifleSleeve Create(Transform hand, bool left, Material cloth)
    {
        var obj = new GameObject(left ? "左臂織袖" : "右臂織袖", typeof(MeshFilter), typeof(MeshRenderer));
        obj.layer = hand.gameObject.layer;
        obj.transform.SetParent(hand.parent, false);
        var sleeve = obj.AddComponent<Chapter3RifleSleeve>();
        sleeve.hand = hand;
        sleeve.left = left;
        sleeve.Build(cloth);
        return sleeve;
    }

    internal static void AttachCuff(Transform hand, bool left, Mesh gripMesh, Material cloth)
    {
        if (!cloth || !gripMesh) return;
        var sleeve = Create(hand, left, cloth);
        sleeve.transform.SetParent(hand, false);
        sleeve.FitGrip(gripMesh);
        sleeve.BuildFixedCuff();
    }

    void Build(Material cloth)
    {
        mesh = new Mesh { name = left ? "左前臂與袖口" : "右前臂與袖口" };
        mesh.MarkDynamic();
        var uv = new Vector2[vertices.Length];
        var fabric = new System.Collections.Generic.List<int>();
        var edging = new System.Collections.Generic.List<int>();
        for (int s = 0; s <= Sides; s++)
        {
            float angle = 2 * Mathf.PI * s / Sides;
            circle[s] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float u = Mathf.PingPong(4f * s / Sides, 1);
            Vector2 near = Vector2.Lerp(new Vector2(.442f,.462f), new Vector2(.532f,.436f), u);
            Vector2 far = Vector2.Lerp(new Vector2(.420f,.413f), new Vector2(.494f,.384f), u);
            for (int r = 0; r < Rings; r++)
            {
                int i = r * Stride + s;
                uv[i] = Vector2.Lerp(near, far, Mathf.PingPong((r - 2) * .62f, 1));
                if (s == Sides || r == Rings - 1) continue;
                var faces = r < 3 ? edging : fabric;
                faces.Add(i); faces.Add(i + 1); faces.Add(i + Stride);
                faces.Add(i + 1); faces.Add(i + 1 + Stride); faces.Add(i + Stride);
            }
            if (s < Sides)
            {
                fabric.Add((Rings - 1) * Stride + s); fabric.Add((Rings - 1) * Stride + s + 1);
                fabric.Add(vertices.Length - 1);
            }
        }
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.subMeshCount = 2;
        mesh.SetTriangles(fabric, 0);
        mesh.SetTriangles(edging, 1);
        GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = GetComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { cloth, cloth };
        var trim = new MaterialPropertyBlock();
        trim.SetColor("_BaseColor", new Color(.52f, .40f, .30f));
        renderer.SetPropertyBlock(trim, 1);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    // A different grip can have a longer or tilted forearm. Fit the cuff to
    // cross-sections of its actual mesh, up to the cap concealed inside it.
    internal void FitGrip(Mesh gripMesh)
    {
        float wristZ = Collar[0].z;
        float endZ = gripMesh.bounds.min.z;
        float[] fractions = { 0f, .004f, .08f, .40f, .74f, .98f };
        fittedCollar = new Vector3[fractions.Length];
        fittedWidth = new Vector2[fractions.Length];
        var skin = gripMesh.vertices;
        for (int r = 0; r < fractions.Length; r++)
        {
            float z = Mathf.Lerp(wristZ, endZ, fractions[r]);
            var section = new Bounds();
            bool found = false;
            foreach (var vertex in skin)
            {
                if (Mathf.Abs(vertex.z - z) > .006f) continue;
                if (!found) { section = new Bounds(vertex, Vector3.zero); found = true; }
                else section.Encapsulate(vertex);
            }
            if (!found) { fittedCollar = null; fittedWidth = null; return; }
            fittedCollar[r] = new Vector3(section.center.x, section.center.y, z);
            float ease = r == 0 ? .90f : 1.18f;
            fittedWidth[r] = new Vector2(section.extents.x + .003f, section.extents.y + .003f) * ease;
        }
    }

    // Build in the hand mesh's own coordinates so both mirrored wrists use the same cloth.
    // The different scanned forearm lengths end inside a common 19 cm sleeve.
    void BuildFixedCuff()
    {
        var collar = fittedCollar ?? Collar;
        var widths = fittedWidth ?? Width;
        const float length = .19f;
        var end = collar[5];
        var cap = new Vector3(end.x, end.y, collar[0].z - length);
        Vector2 outerWidth = Vector2.Max(widths[4], widths[5]);
        var uv = new Vector2[vertices.Length];
        Vector2 capUV = new Vector2(.472f, .420f);
        for (int r = 0; r < Rings; r++)
        {
            float along = Mathf.Clamp01((r - 5f) / (Rings - 6f));
            Vector3 center = r < 6 ? collar[r] : Vector3.Lerp(end, cap, along);
            Vector2 width = r < 5 ? widths[r] : Vector2.Lerp(outerWidth, new Vector2(.046f, .052f), along);
            if (r == Rings - 1) width *= .94f;
            float clothLength = (collar[0].z - center.z) / length;
            for (int s = 0; s <= Sides; s++)
            {
                int i = r * Stride + s;
                Vector2 ring = circle[s];
                vertices[i] = center + new Vector3(ring.x * width.x, -ring.y * width.y, 0f);
                Vector3 normal = new Vector3(ring.x / width.x, -ring.y / width.y, 0f).normalized;
                normals[i] = r == Rings - 1 ? (Vector3.back + normal * .3f).normalized : normal;
                float around = Mathf.PingPong(4f * s / Sides, 1f);
                Vector2 near = Vector2.Lerp(new Vector2(.442f, .462f), new Vector2(.532f, .436f), around);
                Vector2 far = Vector2.Lerp(new Vector2(.420f, .413f), new Vector2(.494f, .384f), around);
                uv[i] = r == Rings - 1 ? capUV + ring * .009f : Vector2.Lerp(near, far, clothLength);
            }
        }
        int capIndex = vertices.Length - 1;
        vertices[capIndex] = cap;
        normals[capIndex] = Vector3.back;
        uv[capIndex] = capUV;
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uv;
        mesh.RecalculateBounds();
    }

    internal void Follow(Transform body, Transform eye, float unitsPerMetre = 1f, bool wristOnly = false, bool carrying = false)
    {
        // A cuff parented to a tracked hand has a fixed shape in hand space.
        if (wristOnly && shortCuffBuilt) return;
        shortCuffBuilt = wristOnly;
        var local = transform.worldToLocalMatrix;
        var grip = hand.localToWorldMatrix;
        var collar = fittedCollar ?? Collar;
        for (int r = 0; r < collar.Length; r++) centers[r] = grip.MultiplyPoint3x4(collar[r]);
        Vector3 backAlongArm = grip.MultiplyVector(collar[5] - collar[4]).normalized;
        Vector3 end = centers[5];
        Vector3 back;
        if (wristOnly)
        {
            back = end + backAlongArm * (.025f * unitsPerMetre);
            for (int r = 6; r < Rings; ++r)
                centers[r] = Vector3.Lerp(end, back, (r - 5f) / (Rings - 6f));
        }
        else
        {
            Vector3 outward = (left ? -1 : 1) * body.right;
            Vector3 shoulderOffset = carrying ? .19f * outward - .25f * Vector3.up - .15f * body.forward
                : .18f * outward - .235f * Vector3.up - .085f * body.forward;
            Vector3 shoulder = eye.position + shoulderOffset * unitsPerMetre;
            Vector3 span = shoulder - end;
            Vector3 elbow;
            if (carrying)
            {
                // Bend around the passenger's leg and keep the cap inside the torso when looking down.
                var behind = Vector3.ProjectOnPlane(outward * .75f - body.forward - Vector3.up * .3f, span).normalized;
                elbow = end + span * .4f + behind * Mathf.Min(span.magnitude * .28f, .17f * unitsPerMetre);
                back = shoulder - (body.forward * .07f + outward * .055f) * unitsPerMetre;
            }
            else
            {
                Vector3 pole = Vector3.ProjectOnPlane(outward * .65f - Vector3.up - body.forward * .25f, span).normalized;
                elbow = end + backAlongArm * Mathf.Clamp(span.magnitude * .44f, .095f * unitsPerMetre, .22f * unitsPerMetre)
                    + pole * Mathf.Min(span.magnitude * .12f, .055f * unitsPerMetre);
                back = shoulder + (outward * .07f - body.forward * .22f) * unitsPerMetre;
                back -= eye.forward * Mathf.Max(0, Vector3.Dot(back - eye.position, eye.forward) + .16f * unitsPerMetre);
            }
            centers[6] = end + backAlongArm * (.025f * unitsPerMetre);
            centers[7] = Vector3.Lerp(end, elbow, .70f);
            centers[9] = Vector3.Lerp(elbow, shoulder, .24f);
            centers[8] = (centers[7] + 2f * elbow + centers[9]) * .25f;
            centers[10] = Vector3.Lerp(elbow, shoulder, .62f);
            centers[11] = shoulder;
            centers[12] = Vector3.Lerp(shoulder, back, .50f);
            centers[13] = back;
        }
        UpdateMesh(local, grip, unitsPerMetre, wristOnly);
    }

    // The wedding grips include different lengths of scanned wrist. Keep the
    // fitted seam on that mesh and solve only the remaining arm to the torso.
    internal void FollowTracked(Transform eye, float unitsPerMetre)
    {
        var grip = hand.localToWorldMatrix;
        var collar = fittedCollar ?? Collar;
        for (int r = 0; r < collar.Length; r++) centers[r] = grip.MultiplyPoint3x4(collar[r]);
        Vector3 right = Vector3.ProjectOnPlane(eye.right, Vector3.up).normalized;
        Vector3 forward = Vector3.Cross(right, Vector3.up);
        Vector3 outwards = left ? -right : right;
        Vector3 shoulder = eye.position + (.184f * outwards - .235f * Vector3.up - .095f * forward) * unitsPerMetre;
        Vector3 end = centers[5];
        Vector3 span = (shoulder - end) / unitsPerMetre;
        float reach = Mathf.Max(.001f, span.magnitude);
        Vector3 axis = span / reach;
        float forearm = Mathf.Max(.13f, .29f - Vector3.Distance(centers[0], end) / unitsPerMetre);
        const float upper = .31f;
        float along = (forearm * forearm + reach * reach - upper * upper) / (2f * reach);
        // Unreachable tracker poses keep the grip exact and let the sleeve
        // extend. A soft bend avoids a sudden elbow lock at full reach.
        float straight = reach * forearm / (forearm + upper);
        float bend = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(upper + forearm - .085f, upper + forearm, reach));
        along = Mathf.Lerp(straight, Mathf.Clamp(along, .08f * reach, .7f * reach), bend);
        float offset = Mathf.Sqrt(Mathf.Max(0f, forearm * forearm - along * along)) * bend;
        Vector3 pole = Vector3.ProjectOnPlane(.72f * outwards - Vector3.up - .40f * forward, axis);
        Vector3 elbow = end + (axis * along + pole / Mathf.Max(.25f, pole.magnitude) * offset) * unitsPerMetre;
        Vector3 wristDir = grip.MultiplyVector(Vector3.back).normalized;
        centers[6] = Vector3.Lerp(end, elbow, .30f) + wristDir * (.016f * unitsPerMetre);
        centers[7] = Vector3.Lerp(end, elbow, .74f);
        centers[9] = Vector3.Lerp(elbow, shoulder, .22f);
        centers[8] = (centers[7] + 2f * elbow + centers[9]) * .25f;
        centers[10] = Vector3.Lerp(elbow, shoulder, .63f);
        centers[11] = shoulder;
        centers[12] = shoulder - (.038f * outwards + .072f * forward) * unitsPerMetre;
        centers[13] = shoulder - (.108f * outwards + .155f * forward + .08f * Vector3.up) * unitsPerMetre;
        UpdateMesh(transform.worldToLocalMatrix, grip, unitsPerMetre, false, true);
    }

    void UpdateMesh(Matrix4x4 local, Matrix4x4 grip, float unitsPerMetre, bool wristOnly, bool tracked = false)
    {
        var collar = fittedCollar ?? Collar;
        Vector3 previous = grip.MultiplyVector(Vector3.back).normalized;
        Vector3 across = grip.MultiplyVector(Vector3.right).normalized;
        for (int r = 0; r < Rings; r++)
        {
            Vector3 axis = r < 5 ? previous :
                (centers[Mathf.Min(Rings - 1, r + 1)] - centers[r - 1]).normalized;
            if (axis.sqrMagnitude < .5f) axis = previous;
            across = Quaternion.FromToRotation(previous, axis) * across;
            Vector3 around = Vector3.Cross(axis, across);
            // First-chapter left sleeves are children of the mirrored palm.
            if (tracked && left) around = -around;
            previous = axis;
            var widths = fittedWidth ?? Width;
            Vector2 width = r < collar.Length ? widths[r] : wristOnly ? widths[collar.Length - 1] : Width[r];
            if (tracked && r == 5) width = Vector2.Max(widths[4], width);
            for (int s = 0; s <= Sides; s++)
            {
                int i = r * Stride + s;
                Vector3 wide = across * circle[s].x, narrow = around * circle[s].y;
                vertices[i] = local.MultiplyPoint3x4(centers[r] + (wide * width.x + narrow * width.y) * unitsPerMetre);
                normals[i] = local.MultiplyVector(wide / width.x + narrow / width.y).normalized;
            }
        }
        vertices[vertices.Length - 1] = local.MultiplyPoint3x4(centers[Rings - 1]);
        normals[normals.Length - 1] = local.MultiplyVector(previous).normalized;
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.RecalculateBounds();
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }
}
