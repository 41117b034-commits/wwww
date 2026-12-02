using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第一章酒罐破裂。
/// 婚宴演出在甕身撞地時散開碎片，結束後依每片所在地形停穩。
/// </summary>
public class Chapter1BreakableWineJar : MonoBehaviour
{
    [Header("Break Model")]
    public GameObject brokenPrefab;

    [Tooltip("最大碎片約佔完整酒罐尺寸的比例。")]
    [Range(0.2f, 1.5f)]
    public float largestShardToJarRatio = 0.45f;

    [Tooltip("整體額外大小倍率。")]
    [Range(0.3f, 3f)]
    public float brokenScaleMultiplier = 0.85f;

    [Header("Automatic Trigger")]
    public bool breakWhenTilted = true;

    [Range(5f, 170f)]
    public float breakTiltAngle = 55f;

    public bool breakOnCollision = true;
    public float minimumImpactSpeed = 0.5f;
    public float armDelay = 1f;

    [Header("Sound")]
    public AudioClip breakClip;

    [Range(0f, 2f)]
    public float breakVolume = 1.8f;

    [Range(0f, 1f)]
    public float spatialBlend = 0.35f;

    public float audioMinDistance = 5f;
    public float audioMaxDistance = 30f;

    [Header("Natural Ground Layout")]
    [Tooltip("保留 Broken Prefab 原本碎片位置，再稍微散開。")]
    public bool preservePrefabLayout = true;

    [Range(0f, 1f)]
    public float extraScatter = 0.12f;

    [Tooltip("全部碎片共用這個地面高度。負值會再壓進地面一點。")]
    public float groundYOffset = -0.02f;

    [Tooltip("使用完整酒罐在破裂瞬間的最低點作為地面高度。")]
    public bool useIntactJarBottomAsGround = true;

    [Tooltip("若不使用酒罐最低點，改從酒罐位置往下 Raycast 找地面。")]
    public LayerMask groundLayers = ~0;

    public float groundRayStartHeight = 6f;
    public float groundRayDistance = 30f;

    [Header("Shard Rotation")]
    [Tooltip("只做小角度隨機傾斜，避免大片碎片直立。")]
    [Range(0f, 40f)]
    public float randomTiltDegrees = 12f;

    [Range(0f, 180f)]
    public float randomYawDegrees = 80f;

    [Header("Lifetime")]
    public bool autoRemoveBrokenObject = true;
    public float brokenObjectLifetime = 6f;

    [Header("Debug")]
    public bool debugLog = true;

    private Quaternion initialRotation;
    private bool broken;
    private float armedAt;

    private void Awake()
    {
        initialRotation = transform.rotation;
        armedAt = Time.time + Mathf.Max(0f, armDelay);
    }

    private void Start()
    {
        initialRotation = transform.rotation;

        if (debugLog)
        {
            Debug.Log(
                "[BreakableWineJar] READY：等待酒罐傾倒 "
                + breakTiltAngle
                + " 度。",
                this);
        }
    }

    private void Update()
    {
        if (broken || !breakWhenTilted || Time.time < armedAt)
            return;

        float angle = Quaternion.Angle(
            initialRotation,
            transform.rotation);

        if (angle >= breakTiltAngle)
            BreakNow();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (broken || !breakOnCollision || Time.time < armedAt)
            return;

        if (collision.relativeVelocity.magnitude >= minimumImpactSpeed)
            BreakNow();
    }

    [ContextMenu("Break Now")]
    public void BreakNow()
    {
        PrepareBreak(Vector3.zero);
    }

    // Run the settling motion on the scene controller; the intact jar is hidden
    // on the contact frame, which stops coroutines owned by this GameObject.
    public System.Collections.IEnumerator BreakAtLanding(Vector3 direction) => PrepareBreak(direction);

    private struct ShardLanding
    {
        public Transform piece;
        public Vector3 centerLocal, from, to;
        public Quaternion fromRotation, toRotation;
        public float arc, duration;
    }

    private System.Collections.IEnumerator PrepareBreak(Vector3 direction)
    {
        if (broken) return null;
        broken = true;
        if (!TryGetRendererBounds(gameObject, out Bounds jar))
            jar = new Bounds(transform.position, Vector3.one);
        PlayBreakSound(jar.center);
        foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        if (!brokenPrefab)
        {
            Debug.LogError("[BreakableWineJar] Broken Prefab 沒有指定！", this);
            gameObject.SetActive(false);
            return null;
        }

        bool animate = direction.sqrMagnitude > .001f;
        float ground = ResolveGroundY(jar);
        // The shard model is authored as pieces laid out around their shared
        // model origin. Give it a level frame independent of the toppled jar.
        var root = Instantiate(brokenPrefab, jar.center, animate ? Quaternion.identity : transform.rotation);
        FreezeAllRigidbodies(root);
        DisableAllColliders(root, out var colliders, out var states);
        ScaleBrokenPiecesToJar(root, jar);
        var pieces = CollectVisiblePieceRoots(root);
        if (animate)
        {
            // The imported model contains a coincident .001 copy of each shard.
            // Their geometry differs by at most 1.2e-7 model units.
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                Transform piece = pieces[i];
                if (piece.name.EndsWith(".001", System.StringComparison.Ordinal) &&
                    root.transform.Find(piece.name.Substring(0, piece.name.Length - 4)))
                {
                    piece.gameObject.SetActive(false);
                    pieces.RemoveAt(i);
                }
            }
        }

        var landings = animate ? new List<ShardLanding>(pieces.Count) : null;
        float width = Mathf.Max(jar.size.x, jar.size.z);
        Terrain terrain = null;
        if (animate)
        {
            foreach (Terrain candidate in Terrain.activeTerrains)
            {
                Vector3 local = jar.center - candidate.GetPosition();
                Vector3 size = candidate.terrainData.size;
                if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
                terrain = candidate;
                break;
            }
        }
        for (int i = 0; i < pieces.Count; i++)
        {
            Transform piece = pieces[i];
            if (!TryGetPieceBounds(piece, out Bounds original)) continue;
            Vector3 radial = Vector3.ProjectOnPlane(original.center - jar.center, Vector3.up);
            Vector3 centerLocal = piece.InverseTransformPoint(original.center);
            if (preservePrefabLayout) piece.position += radial.normalized * extraScatter;

            // Imported shard pivots coincide. Rotate each shard around its own
            // visible center so an orientation change cannot fling it sideways.
            Vector3 endCenter = piece.TransformPoint(centerLocal) + direction * width * .14f;
            Quaternion originalRotation = piece.rotation;
            float tilt = animate ? Mathf.Min(9f, randomTiltDegrees) : randomTiltDegrees;
            float yaw = animate ? Mathf.Min(32f, randomYawDegrees) : randomYawDegrees;
            piece.rotation = Quaternion.Euler(Random.Range(-tilt, tilt), Random.Range(-yaw, yaw),
                Random.Range(-tilt, tilt)) * originalRotation;
            piece.position += endCenter - piece.TransformPoint(centerLocal);
            float floor = terrain ? terrain.SampleHeight(endCenter) + terrain.GetPosition().y : ground;
            ForcePieceToGroundY(piece, floor + groundYOffset);
            if (!animate) continue;

            Vector3 to = piece.TransformPoint(centerLocal);
            Vector3 from = Vector3.Lerp(jar.center, to, .34f);
            from.y = Mathf.Lerp(floor + width * .07f, jar.center.y, .65f);
            var landing = new ShardLanding
            {
                piece = piece, centerLocal = centerLocal, from = from, to = to,
                fromRotation = Quaternion.AngleAxis(30f + i % 4 * 10f, Vector3.Cross(Vector3.up, direction)) * originalRotation,
                toRotation = piece.rotation, arc = width * (.055f + .018f * (i % 4)),
                duration = .31f + .033f * (i % 5)
            };
            piece.rotation = landing.fromRotation;
            piece.position += from - piece.TransformPoint(centerLocal);
            landings.Add(landing);
        }

        if (autoRemoveBrokenObject) Destroy(root, Mathf.Max(.5f, brokenObjectLifetime));
        gameObject.SetActive(false);
        if (debugLog) Debug.Log("[BreakableWineJar] " + pieces.Count + " visible pieces at ground impact.", root);
        if (animate) return SettleShards(landings, colliders, states);
        RestoreAllColliders(colliders, states);
        return null;
    }

    private System.Collections.IEnumerator SettleShards(List<ShardLanding> landings, Collider[] colliders, bool[] states)
    {
        float elapsed = 0f;
        bool moving;
        do
        {
            moving = false;
            foreach (var shard in landings)
            {
                if (!shard.piece) continue;
                float t = Mathf.Clamp01(elapsed / shard.duration);
                float slide = 1f - (1f - t) * (1f - t);
                Vector3 center = Vector3.Lerp(shard.from, shard.to, slide);
                center.y = Mathf.Lerp(shard.from.y, shard.to.y, t * t) + 4f * shard.arc * t * (1f - t);
                shard.piece.rotation = Quaternion.Slerp(shard.fromRotation, shard.toRotation, Mathf.SmoothStep(0f, 1f, t));
                shard.piece.position += center - shard.piece.TransformPoint(shard.centerLocal);
                moving |= t < 1f;
            }
            if (!moving) break;
            yield return null;
            elapsed += Time.deltaTime;
        } while (moving);
        RestoreAllColliders(colliders, states);
    }

    private float ResolveGroundY(Bounds intactBounds)
    {
        if (useIntactJarBottomAsGround)
        {
            return intactBounds.min.y;
        }

        Vector3 rayOrigin =
            new Vector3(
                intactBounds.center.x,
                intactBounds.max.y + groundRayStartHeight,
                intactBounds.center.z);

        RaycastHit[] hits =
            Physics.RaycastAll(
                rayOrigin,
                Vector3.down,
                groundRayStartHeight + groundRayDistance,
                groundLayers,
                QueryTriggerInteraction.Ignore);

        if (hits != null && hits.Length > 0)
        {
            // 找最低的有效碰撞面，避免打到火堆、NPC、酒罐等較高物件。
            float lowest = float.PositiveInfinity;
            bool found = false;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null)
                    continue;

                float y = hit.point.y;

                if (y < lowest)
                {
                    lowest = y;
                    found = true;
                }
            }

            if (found)
                return lowest;
        }

        return intactBounds.min.y;
    }

    private void ForcePieceToGroundY(
        Transform piece,
        float targetGroundY)
    {
        if (!TryGetPieceBounds(piece, out Bounds b))
            return;

        float deltaY =
            targetGroundY - b.min.y;

        piece.position +=
            Vector3.up * deltaY;

        // 再算一次，做第二次誤差修正。
        if (TryGetPieceBounds(piece, out b))
        {
            deltaY =
                targetGroundY - b.min.y;

            piece.position +=
                Vector3.up * deltaY;
        }
    }

    private List<Transform> CollectVisiblePieceRoots(
        GameObject brokenRoot)
    {
        List<Transform> result =
            new List<Transform>();

        HashSet<Transform> seen =
            new HashSet<Transform>();

        Renderer[] renderers =
            brokenRoot.GetComponentsInChildren<Renderer>(true);

        foreach (Renderer renderer in renderers)
        {
            if (renderer == null)
                continue;

            Transform t = renderer.transform;

            // 往上找到 BrokenRoot 的直接子物件。
            // 這樣無論 Rigidbody 放在哪層，每個看得到的碎片都一定會被處理。
            while (t.parent != null
                   && t.parent != brokenRoot.transform)
            {
                t = t.parent;
            }

            if (t != brokenRoot.transform
                && seen.Add(t))
            {
                result.Add(t);
            }
        }

        return result;
    }

    private void FreezeAllRigidbodies(
        GameObject root)
    {
        Rigidbody[] rbs =
            root.GetComponentsInChildren<Rigidbody>(true);

        foreach (Rigidbody rb in rbs)
        {
            if (rb == null)
                continue;

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    private void DisableAllColliders(
        GameObject root,
        out Collider[] colliders,
        out bool[] states)
    {
        colliders =
            root.GetComponentsInChildren<Collider>(true);

        states =
            new bool[colliders.Length];

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider c = colliders[i];

            if (c == null)
                continue;

            states[i] = c.enabled;
            c.enabled = false;
        }
    }

    private void RestoreAllColliders(
        Collider[] colliders,
        bool[] states)
    {
        if (colliders == null || states == null)
            return;

        int count =
            Mathf.Min(
                colliders.Length,
                states.Length);

        for (int i = 0; i < count; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = states[i];
        }
    }

    private void ScaleBrokenPiecesToJar(
        GameObject brokenRoot,
        Bounds intactBounds)
    {
        Renderer[] shardRenderers =
            brokenRoot.GetComponentsInChildren<Renderer>(true);

        float largestShardSize = 0f;

        foreach (Renderer r in shardRenderers)
        {
            if (r == null)
                continue;

            float size =
                Mathf.Max(
                    r.bounds.size.x,
                    r.bounds.size.y,
                    r.bounds.size.z);

            largestShardSize =
                Mathf.Max(
                    largestShardSize,
                    size);
        }

        float jarSize =
            Mathf.Max(
                intactBounds.size.x,
                intactBounds.size.y,
                intactBounds.size.z);

        if (largestShardSize <= 0.0001f
            || jarSize <= 0.0001f)
        {
            return;
        }

        float desiredLargestShardSize =
            jarSize * largestShardToJarRatio;

        float scale =
            desiredLargestShardSize
            / largestShardSize
            * brokenScaleMultiplier;

        brokenRoot.transform.localScale *=
            scale;
    }

    private bool TryGetPieceBounds(
        Transform piece,
        out Bounds bounds)
    {
        bounds = default;

        if (piece == null)
            return false;

        Renderer[] renderers =
            piece.GetComponentsInChildren<Renderer>(true);

        bool found = false;

        foreach (Renderer r in renderers)
        {
            if (r == null)
                continue;

            if (!found)
            {
                bounds = r.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        return found;
    }

    private bool TryGetRendererBounds(
        GameObject root,
        out Bounds bounds)
    {
        bounds = default;

        if (root == null)
            return false;

        Renderer[] renderers =
            root.GetComponentsInChildren<Renderer>(true);

        bool found = false;

        foreach (Renderer r in renderers)
        {
            if (r == null)
                continue;

            if (!found)
            {
                bounds = r.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        return found;
    }

    private void PlayBreakSound(
        Vector3 position)
    {
        if (breakClip == null)
            return;

        GameObject audioObject =
            new GameObject(
                "WineJar_BreakSound");

        audioObject.transform.position =
            position;

        AudioSource source =
            audioObject.AddComponent<AudioSource>();

        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = spatialBlend;
        source.minDistance =
            Mathf.Max(
                0.1f,
                audioMinDistance);
        source.maxDistance =
            Mathf.Max(
                source.minDistance + 0.1f,
                audioMaxDistance);
        source.rolloffMode =
            AudioRolloffMode.Linear;
        source.volume = 1f;

        source.PlayOneShot(
            breakClip,
            Mathf.Clamp(
                breakVolume,
                0f,
                2f));

        Destroy(
            audioObject,
            Mathf.Max(
                0.5f,
                breakClip.length + 0.5f));
    }
}
