using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class Chapter1RoastingSpit : MonoBehaviour
{
    [SerializeField] Mesh distantRoast, nearRoast, nearStand;
    MeshFilter stand, roast;
    float angle;

    // Model-space centre and direction of the wood shaft between the two forks.
    static readonly Vector3 Bearing = new Vector3(-.000010f, 0f, .000161f);
    static readonly Vector3 Axle = new Vector3(-.0008f, 1f, -.0255f).normalized;

    void Awake()
    {
        stand = GetComponent<MeshFilter>();
        var pivot = new GameObject("乳豬與烤叉");
        pivot.layer = gameObject.layer;
        pivot.transform.SetParent(transform, false);
        pivot.transform.localPosition = Bearing;
        roast = pivot.AddComponent<MeshFilter>();
        roast.sharedMesh = distantRoast;
        var source = GetComponent<MeshRenderer>();
        var surface = pivot.AddComponent<MeshRenderer>();
        surface.sharedMaterials = source.sharedMaterials;
        surface.shadowCastingMode = source.shadowCastingMode;
        surface.receiveShadows = source.receiveShadows;
    }

    void LateUpdate()
    {
        Mesh detail = stand.sharedMesh == nearStand ? nearRoast : distantRoast;
        if (roast.sharedMesh != detail) roast.sharedMesh = detail;
        if (Time.timeScale <= 0f) return;
        angle = Mathf.Repeat(angle + 24f * Time.deltaTime, 360f);
        roast.transform.localRotation = Quaternion.AngleAxis(angle, Axle);
    }
}
