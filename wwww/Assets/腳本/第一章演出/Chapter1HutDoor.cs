using UnityEngine;

// A short, opaque vestibule extends in front of the original closed hut facade.
public sealed class Chapter1HutDoor : MonoBehaviour
{
    public Transform hinge;
    public GameObject wallCollision;
    [HideInInspector] public Mesh originalFacadeMesh;
    public float openAngle = -96f;
    public float OpenAmount { get; private set; }
    public Vector3 Threshold => transform.TransformPoint(new Vector3(0f, 0.7f, -0.8f));

    public Mesh thatchedRoof;
    public Material roofMaterial, wovenMaterial;
    Mesh porchMesh, wallMesh;

    void Start()
    {
        var jamb = transform.Find("Left door jamb");
        if (!jamb || !jamb.TryGetComponent<MeshFilter>(out var board) || !board.sharedMesh) return;
        var timber = jamb.GetComponent<Renderer>().sharedMaterial;
        var boards = new System.Collections.Generic.List<CombineInstance>();
        void Beam(Vector3 position, Vector3 size, Quaternion rotation)
        {
            boards.Add(new CombineInstance { mesh = board.sharedMesh, transform = Matrix4x4.TRS(position, rotation, size) });
        }
        void Straight(Vector3 position, Vector3 size) => Beam(position, size, Quaternion.identity);
        void Finish(string label, Material material, out Mesh mesh)
        {
            mesh = new Mesh { name = label };
            mesh.CombineMeshes(boards.ToArray());
            boards.Clear();
            Display(label, mesh, material);
        }
        void Display(string label, Mesh mesh, Material material)
        {
            var part = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform,false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // The facade wings leave the centre recess and the full swing of the existing door clear.
        foreach (int sign in new[]{-1,1})
        {
            Straight(new Vector3(sign*9.35f,9.8f,.5f),new Vector3(6.5f,18.7f,.5f));
            Straight(new Vector3(sign*12.45f,9.8f,5.4f),new Vector3(.48f,18.7f,10.6f));
        }
        Straight(new Vector3(0,9.8f,10.7f),new Vector3(25.2f,18.7f,.5f));
        // A continuous lining under the thatch covers the porch, threshold and room.
        // Adjacent woven panels share edges and the perimeter rails meet the walls.
        const float panelWidth = 3.32f;
        for (int i = 0; i < 8; i++)
            Straight(new Vector3((i - 3.5f) * panelWidth, 19.85f, 5f), new Vector3(panelWidth, .4f, 19f));
        Finish("門廊竹編牆面與頂棚", wovenMaterial ? wovenMaterial : timber, out wallMesh);
        foreach (float side in new[] { -12.45f, 12.45f })
            Straight(new Vector3(side, 19.35f, 5.4f), new Vector3(.65f, .9f, 11.15f));
        Straight(new Vector3(0f, 19.35f, 10.7f), new Vector3(25.3f, .9f, .6f));
        Straight(new Vector3(0f, 19.54f, .48f), new Vector3(25.3f, .56f, .66f));
        foreach (float z in new[] { -2.4f, 3.25f, 7f })
            Straight(new Vector3(0f, 19.48f, z), new Vector3(26.4f, .4f, .46f));
        foreach (int sign in new[]{-1,1})
        {
            foreach(float z in new[]{-.05f,10.6f})
                Straight(new Vector3(sign*12.6f,10,z),new Vector3(.78f,20.3f,.72f));
            foreach(float y in new[]{.8f,8.4f,18.6f})
            {
                Straight(new Vector3(sign*9.35f,y,-.12f),new Vector3(6.8f,.55f,.65f));
                Straight(new Vector3(sign*12.65f,y,5.2f),new Vector3(.68f,.55f,11));
            }
            Straight(new Vector3(sign*7.3f,10,-3.25f),new Vector3(.68f,20,.68f));
            Beam(new Vector3(sign*8.45f,18.6f,-3.25f),new Vector3(.45f,3.7f,.46f),Quaternion.Euler(0,0,-sign*42));
            Straight(new Vector3(sign*7.3f,19.75f,-.8f),new Vector3(.72f,.68f,5.7f));
        }
        Straight(new Vector3(0,20,-3.25f),new Vector3(27,.7f,.72f));
        Finish("木屋簷板、斜撐與編竹側牆", timber, out porchMesh);
        if (thatchedRoof && roofMaterial) Display("茅草斜屋頂",thatchedRoof,roofMaterial);
    }
    void OnDestroy()
    {
        if (porchMesh) Destroy(porchMesh);
        if (wallMesh) Destroy(wallMesh);
    }

    void OnEnable()
    {
        if (wallCollision) wallCollision.SetActive(true);
    }

    void OnDisable()
    {
        if (wallCollision) wallCollision.SetActive(false);
    }

    public void SetOpen(float amount)
    {
        OpenAmount = Mathf.Clamp01(amount);
        if (hinge != null) hinge.localRotation = Quaternion.Euler(0f, openAngle * OpenAmount, 0f);
    }

    public static Chapter1HutDoor UpgradeExisting(GameObject entry, Material timber)
    {
        var door = entry.GetComponent<Chapter1HutDoor>();
        if (door == null) door = entry.AddComponent<Chapter1HutDoor>();
        if (door.hinge != null) return door;
        Transform shadow = entry.transform.Find("Shadowed doorway");
        if (shadow != null) shadow.localPosition = new Vector3(0f, 9.4f, 9.8f);
        for (int i = 0; i < 6; i++)
        {
            Transform line = entry.transform.Find("Interior plank " + i);
            if (line != null) line.gameObject.SetActive(false);
        }
        var pivot = new GameObject("Door hinge");
        pivot.transform.SetParent(entry.transform, false);
        pivot.transform.localPosition = new Vector3(-5.05f, 0.7f, -0.85f);
        door.hinge = pivot.transform;
        for (int i = 0; i < 8; i++)
            Box(pivot.transform, "Door plank " + (i + 1),
                new Vector3(0.635f + i * 1.26f, 9.25f, 0f), new Vector3(1.275f, 18.5f, 0.38f), timber);
        Box(pivot.transform, "Lower brace", new Vector3(5.05f, 4f, -0.28f), new Vector3(9.6f, 0.6f, 0.3f), timber);
        Box(pivot.transform, "Upper brace", new Vector3(5.05f, 14.4f, -0.28f), new Vector3(9.6f, 0.6f, 0.3f), timber);
        Box(pivot.transform, "Wooden handle", new Vector3(9.1f, 8.8f, -0.55f), new Vector3(0.35f, 1.45f, 0.5f), timber);
        Box(entry.transform, "Entry floor", new Vector3(0f, 0.35f, 4.6f), new Vector3(10.2f, 0.7f, 9.8f), timber);
        door.SetOpen(0f);
        return door;
    }

    static void Box(Transform parent, string label, Vector3 position, Vector3 size, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = label;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = material;
    }
}
