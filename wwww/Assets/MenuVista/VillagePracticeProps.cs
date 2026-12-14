using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// Temporary objects on the existing village deck. All dimensions are in the menu's metres.
internal sealed class VillagePracticeProps
{
    public readonly Transform Root, Bucket, Ring;
    public Transform Target { get; private set; }
    public Vector3 Mark => badge.position;
    public static readonly Vector3 Start = new Vector3(0, -.014f, 1.98f);
    public static readonly Vector3 Landing = new Vector3(.40f, -.014f, 1.93f);
    readonly Material wood, gold;
    readonly Mesh staves;
    Transform badge;

    public VillagePracticeProps(Material wood, Material hoop)
    {
        this.wood = wood;
        Root = new GameObject("山村教學道具").transform;
        Bucket = Child(Root, "練習木桶", Start);
        gold = new Material(Shader.Find("Sprites/Default")) { color = new Color(1, .76f, .22f) };
        staves = MakeBucket();
        Bucket.gameObject.AddComponent<MeshFilter>().sharedMesh = staves;
        Bucket.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { wood, hoop };
        Part(Bucket, "桶底", PrimitiveType.Cylinder, Vector3.up * .04f, new Vector3(.417f, .021f, .417f), wood);
        for (int side = -1; side <= 1; side += 2)
        {
            var handle = Loop(Bucket, "提環", new Vector3(0, .46f, side * .296f), .092f, .018f, hoop);
            handle.localRotation = Quaternion.Euler(90, 0, 0);
            Part(Bucket, "提環座", PrimitiveType.Cube, new Vector3(0, .533f, side * .286f),
                new Vector3(.078f, .076f, .052f), hoop);
        }
        Ring = Loop(Root, "木臺上的金圈", Start + Vector3.up * .02f, .354f, .029f, gold);
    }

    static Transform Child(Transform parent, string name, Vector3 position)
    {
        var item = new GameObject(name).transform;
        item.SetParent(parent, false);
        item.localPosition = position;
        return item;
    }

    static Transform Part(Transform parent, string name, PrimitiveType kind, Vector3 position, Vector3 size, Material material)
    {
        var item = GameObject.CreatePrimitive(kind);
        Object.Destroy(item.GetComponent<Collider>());
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = position;
        item.transform.localScale = size;
        item.GetComponent<Renderer>().sharedMaterial = material;
        return item.transform;
    }

    static Transform Loop(Transform parent, string name, Vector3 center, float radius, float width, Material material)
    {
        var item = Child(parent, name, center);
        var line = item.gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = false;
        line.loop = true;
        line.generateLightingData = true;
        line.widthMultiplier = width;
        line.positionCount = 48;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2 / line.positionCount;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
        }
        return item;
    }

    // Individual tapered boards with a visible rim and inside wall, batched into one mesh.
    static Mesh MakeBucket()
    {
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var indices = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u)
        {
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            uv.Add(new Vector2(u, 0)); uv.Add(new Vector2(u + .16f, 0));
            uv.Add(new Vector2(u + .16f, 1)); uv.Add(new Vector2(u, 1));
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }
        const int count = 18;
        for (int i = 0; i < count; i++)
        {
            var l = Quaternion.Euler(0, 360f * i / count + .24f, 0) * Vector3.forward;
            var r = Quaternion.Euler(0, 360f * (i + 1) / count - .24f, 0) * Vector3.forward;
            Vector3 top = Vector3.up * .6f;
            float offset = i * .19f;
            Quad(l*.224f, r*.224f, top+r*.294f, top+l*.294f, offset);
            Quad(r*.196f, l*.196f, top+l*.266f, top+r*.266f, offset);
            Quad(top+l*.294f, top+r*.294f, top+r*.266f, top+l*.266f, offset);
            Quad(l*.196f, l*.224f, top+l*.294f, top+l*.266f, offset);
            Quad(r*.224f, r*.196f, top+r*.266f, top+r*.294f, offset);
        }
        // The metal bands wrap the outside only. Looking down into the bucket
        // must reveal the inner boards all the way to the bottom.
        var boards = indices;
        indices = new List<int>();
        foreach (float y in new[] { .115f, .49f })
        {
            float radius = .224f + .07f * y / .6f + .01f;
            for (int i = 0; i < count; i++)
            {
                var l = Quaternion.Euler(0, 360f * i / count, 0) * Vector3.forward;
                var r = Quaternion.Euler(0, 360f * (i+1) / count, 0) * Vector3.forward;
                Vector3 top = Vector3.up * (y + .02f), bottom = Vector3.up * (y - .02f);
                Quad(bottom+l*radius, bottom+r*radius, top+r*radius, top+l*radius, 0);
                Quad(top+l*radius, top+r*radius, top+r*(radius-.015f), top+l*(radius-.015f), 0);
            }
        }
        var mesh = new Mesh { name = "木桶板與桶緣", subMeshCount = 2 };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(boards, 0);
        mesh.SetTriangles(indices, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        return mesh;
    }

    public void RaiseTarget()
    {
        Ring.gameObject.SetActive(false);
        // The rear slope in 霧社晨光山村 is at y = -.992 at this point.
        var basePoint = new Vector3(0, -.992f, -12);
        Part(Root, "練習靶底座", PrimitiveType.Cube, basePoint, new Vector3(1.55f, .18f, .74f), wood);
        Target = Child(Root, "警察造型練習靶", basePoint);
        Part(Target, "木製靶板", PrimitiveType.Cube, new Vector3(0, 1.24f, -.12f),
            new Vector3(1.26f, 2.42f, .12f), wood);
        var figure = Child(Target, "警察圖像", new Vector3(0, .17f, .035f));
        figure.localRotation = Quaternion.Euler(-90, 0, 0);
        figure.localScale = new Vector3(2.08f, .38f, 2.08f);
        figure.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>("Chapter3/ActorDetailMeshes/PoliceFar");
        figure.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Chapter3/PoliceUniform");
        badge = Loop(Target, "金色標記", new Vector3(0, 1.38f, .22f), .38f, .049f, gold);
        badge.localRotation = Quaternion.Euler(90, 0, 0);
        Loop(badge, "內圈", Vector3.zero, .18f, .03f, gold);
    }

    public void ConfirmHit()
    {
        gold.color = new Color(.29f, 1, .66f);
        badge.localScale = Vector3.one * 1.2f;
    }

    public void Dispose()
    {
        if (Root) { Root.gameObject.SetActive(false); Object.Destroy(Root.gameObject); }
        Object.Destroy(staves);
        Object.Destroy(gold);
    }
}
