using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class Chapter1PerformanceController
{
    [Header("Wedding Confrontation")]
    [Min(.2f)] public float leaderApproachSeconds = .72f;
    [Min(1f)] public float leaderQuestionSeconds = 2.8f;
    [Min(0.1f)] public float weddingSpeakerCameraSeconds = 0.8f;
    private Vector3 weddingDramaCenter;
    private const string WeddingPoliceInsult = "這種野蠻婚禮，也敢辦得這麼熱鬧。";
    private const string WeddingGuestProtest = "我們只是辦婚禮，為什麼要這樣對我們？";
    private string weddingDramaBeat;
    [Tooltip("火堆旁的酒甕與竹杯，從婚宴開場就依器物底部貼地。")]
    public Transform[] incidentGroundWineProps;
    [SerializeField] private GameObject[] courtyardGroundCups;
    [SerializeField] private GameObject[] openWeddingWineJars;
    [SerializeField] private Material jarWineMaterial;
    private readonly Dictionary<Transform, Vector3[]> wineSupportVertices = new Dictionary<Transform, Vector3[]>();

    private Material weddingClay;
    [SerializeField] private Texture2D cupClayTile;

    private void FillWeddingCup(Transform cup, bool footed = false)
    {
        Chapter1CupWine.Fill(cup, jarWineMaterial, weddingClay, cupClayTile, footed);
    }

    private void GroundWeddingWineProps()
    {
        if (courtyardGroundCups != null)
            foreach (var cup in courtyardGroundCups)
                if (cup) { SetWineOnGround(cup.transform); FillWeddingCup(cup.transform); }
        if (ceremonyCup) FillWeddingCup(ceremonyCup.transform);
        if (incidentGroundWineProps != null)
            foreach (var prop in incidentGroundWineProps)
                if (prop) SetWineOnGround(prop);
    }

    private void SetWeddingDramaBeat(string beat)
    {
        weddingDramaBeat = beat;
        Debug.Log("[Wedding Confrontation] " + beat);
    }

    private Vector3 WeddingActorFloor(Transform actor)
    {
        Vector3 floor = actor.position;
        if (TryGetIncidentSurfaceY(floor, out float y)) floor.y = y;
        return floor;
    }

    private IEnumerator WeddingCameraTo(Vector3 position, Vector3 focus, float fov, float seconds)
    {
        if (incidentCameraView == null) yield break;
        RestoreIncidentShotOccluders();
        if (incidentCameraPoseLock == null)
            incidentCameraPoseLock = BeginCinematicCameraPoseLock(incidentCameraView);
        Vector3 start = incidentCameraView.position;
        Quaternion rotation = incidentCameraView.rotation;
        Quaternion destination = Quaternion.LookRotation(focus - position, Vector3.up);
        Camera camera = incidentCameraView.GetComponent<Camera>();
        float initialFov = camera != null ? camera.fieldOfView : fov;
        float duration = Mathf.Max(0.05f, seconds);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            SetCinematicCameraPose(incidentCameraView, incidentCameraPoseLock,
                Vector3.Lerp(start, position, t), Quaternion.Slerp(rotation, destination, t));
            if (camera != null && !incidentCameraPoseLock) camera.fieldOfView = Mathf.Lerp(initialFov, fov, t);
            yield return null;
        }
        SetCinematicCameraPose(incidentCameraView, incidentCameraPoseLock, position, destination);
        if (camera != null && !incidentCameraPoseLock) camera.fieldOfView = fov;
    }

    private void FrameWeddingOfficer(Chapter1IncidentRig officer)
    {
        Vector3 face = officer.Head.position;
        Vector3 right = Vector3.Cross(Vector3.up, officer.Forward);
        Vector3 eye = face + (officer.Forward * .64f + right * .10f + Vector3.up * .035f) * officer.Height;
        SetDoorwayCamera(eye, face - Vector3.up * (.078f * officer.Height), 50f);
    }

    private (Vector3 eye, Vector3 focus, float fov) WeddingConfrontationShot(
        Transform officer, Transform leader, Vector3 axis, float height, float close, float fall)
    {
        Vector3 nearSide = Vector3.Cross(Vector3.up, axis);
        Vector3 first = WeddingActorFloor(officer);
        Vector3 second = WeddingActorFloor(leader);
        Vector3 center = Vector3.Lerp(first, second, Mathf.Lerp(.53f, .62f, fall));
        Vector3 focus = center + Vector3.up * (Mathf.Lerp(.57f, .72f, close) - .31f * fall) * height;
        float fov = Mathf.Lerp(48f, 41f, close) + 6f * fall;
        Camera camera = incidentCameraView ? incidentCameraView.GetComponent<Camera>() : null;
        float aspect = camera ? camera.aspect : 1.6f;
        float span = Mathf.Abs(Vector3.Dot(second - first, axis)) + height * (.75f + fall * .56f);
        float widthDistance = span / (2f * Mathf.Tan(fov * .5f * Mathf.Deg2Rad) * aspect * .84f);
        float distance = Mathf.Max(widthDistance, height * (Mathf.Lerp(1.92f, 1.32f, close) + .58f * fall));
        Vector3 viewSide = (nearSide - axis * Mathf.Lerp(.12f, .46f, close)).normalized;
        Vector3 eye = center + viewSide * distance + Vector3.up * height * Mathf.Lerp(.96f, .78f, fall);
        return (eye, focus, fov);
    }

    private IEnumerator WeddingCupAndConfrontation()
    {
        yield return WeddingKickGroundWine();
        yield return WeddingLeaderConfrontation();
    }

    // Both the entrance and the kick use the same standing mark at the near side of the jar.
    private bool TryGetWeddingKickMark(float height, out Transform struck, out Bounds jar,
        out Vector3 approach, out Vector3 contact, out Vector3 mark)
    {
        struck = null;
        jar = default;
        approach = new Vector3(.30f, 0f, 1f).normalized;
        contact = mark = Vector3.zero;
        if (incidentGroundWineProps == null) return false;
        foreach (Transform prop in incidentGroundWineProps)
        {
            if (!prop || !prop.gameObject.activeInHierarchy || !TryGetVisibleBounds(prop, out Bounds bounds)) continue;
            if (struck && bounds.size.sqrMagnitude <= jar.size.sqrMagnitude) continue;
            struck = prop;
            jar = bounds;
        }
        if (!struck) return false;
        contact = WineBootContact(struck, jar, approach, height);
        mark = contact - approach * (.48f * height) - Vector3.Cross(Vector3.up, approach) * (.075f * height);
        return true;
    }

    private IEnumerator WeddingKickGroundWine()
    {
        if (!primaryPoliceActor) yield break;
        var rig = PrepareDoorwayRig(primaryPoliceActor, true);
        float height = rig.Height;
        if (!TryGetWeddingKickMark(height, out var struck, out var jar, out var approach,
            out var contact, out _)) yield break;
        rig.ClearInteractionPose();
        rig.walking = false;
        rig.batonVisible = true;
        rig.batonInLeftHand = false;
        Vector3 right = Vector3.Cross(Vector3.up, approach);
        // The guests stand east of the jars. Film from the open southwest side
        // so the front row cannot obscure either the officer's boot or the pottery.
        Vector3 shotAxis = (-right - approach * .82f).normalized;
        Vector3 standing = WeddingActorFloor(primaryPoliceActor);
        Vector3 propFloor = new Vector3(jar.center.x, contact.y - height * .12f, jar.center.z);
        Vector3 middle = Vector3.Lerp(standing, propFloor, .54f);
        const float fov = 46f;
        Camera camera = incidentCameraView ? incidentCameraView.GetComponent<Camera>() : null;
        float aspect = camera ? camera.aspect : 1.6f;
        float span = Mathf.Abs(Vector3.Dot(propFloor - standing, approach)) + height * .96f;
        float distance = Mathf.Max(height * 1.85f,
            span / (2f * Mathf.Tan(fov * .5f * Mathf.Deg2Rad) * Mathf.Max(.5f, aspect) * .82f));
        Vector3 eye = middle + shotAxis * distance + Vector3.up * (.70f * height);
        Vector3 focus = middle + Vector3.up * (.55f * height);
        SetWeddingDramaBeat("police-wine-ready");
        SetDoorwayCamera(eye, focus, fov);
        Quaternion from = primaryPoliceActor.rotation;
        Quaternion to = EntranceFacingRotation(primaryPoliceActor, primaryPoliceActor.position + approach);
        for (float elapsed = 0f; elapsed < .35f; elapsed += Time.deltaTime)
        {
            primaryPoliceActor.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / .35f));
            yield return null;
        }
        primaryPoliceActor.rotation = to;
        SetWeddingDramaBeat("police-wine-kick");
        rig.kickContact = contact;
        rig.kicking = true;
        bool hit = false;
        var falls = new List<Coroutine>(incidentGroundWineProps.Length);
        const float kickSeconds = 1.06f;
        var endOfFrame = new WaitForEndOfFrame();
        for (float elapsed = 0f; elapsed < kickSeconds; elapsed += Time.deltaTime)
        {
            float progress = Mathf.Clamp01(elapsed / kickSeconds);
            rig.kickProgress = hit ? progress : Mathf.Min(progress, .46f);
            yield return endOfFrame;
            if (hit || rig.kickProgress < .46f) continue;
            float gap = Vector3.Distance(rig.KickToePosition, contact);
            if (gap > height * .012f) continue;
            hit = true;
            SetWeddingDramaBeat("police-wine-contact");
            PlayPoliceEventClip(cupCrashClip);
            foreach (Transform prop in incidentGroundWineProps)
            {
                if (!prop || !prop.gameObject.activeInHierarchy || !TryGetVisibleBounds(prop, out Bounds bounds)) continue;
                Vector3 offset = Vector3.ProjectOnPlane(bounds.center - jar.center, Vector3.up);
                bool primary = prop == struck;
                // The large jar moves first; the smaller vessels respond as its
                // body tips through the cluster, according to their distance.
                Vector3 direction = primary ? approach : (offset.normalized + approach * .25f).normalized;
                float delay = primary ? 0f : Mathf.Clamp(offset.magnitude / height * .45f, .10f, .32f);
                falls.Add(StartCoroutine(ToppleGroundWine(prop, bounds, direction, delay, primary)));
            }
            Debug.Log("[Wedding Wine Kick] Single impact: " + falls.Count + " props; toe distance=" + gap.ToString("F3"));
        }
        rig.kicking = false;
        rig.kickProgress = 0f;
        if (!hit) Debug.LogError("[Wedding Wine Kick] Boot did not reach " + struck.name);
        foreach (var fall in falls) yield return fall;
        SetWeddingDramaBeat("police-wine-toppled");
        yield return new WaitForSeconds(.45f);
    }

    private static Vector3 WineBootContact(Transform prop, Bounds bounds, Vector3 approach, float height)
    {
        float radius = Mathf.Abs(approach.x) * bounds.extents.x + Mathf.Abs(approach.z) * bounds.extents.z;
        Vector3 contact = bounds.center - approach * radius;
        contact.y = bounds.min.y + height * .12f;
        Ray ray = new Ray(contact - approach * height, approach);
        float nearest = height + 2f * radius;
        bool foundSurface = false;
        // The grab collider is a box. Intersect the visible triangles so a boot
        // approaching a curved shoulder cannot stop in the box's empty corner.
        foreach (MeshFilter filter in prop.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = filter.sharedMesh;
            if (!mesh || !mesh.isReadable) continue;
            Vector3 origin = filter.transform.InverseTransformPoint(ray.origin);
            Vector3 direction = filter.transform.InverseTransformVector(approach);
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 ab = vertices[triangles[i + 1]] - a;
                Vector3 ac = vertices[triangles[i + 2]] - a;
                Vector3 cross = Vector3.Cross(direction, ac);
                float determinant = Vector3.Dot(ab, cross);
                if (Mathf.Abs(determinant) < 1e-11f) continue;
                Vector3 relative = origin - a;
                float u = Vector3.Dot(relative, cross) / determinant;
                if (u < 0f || u > 1f) continue;
                Vector3 other = Vector3.Cross(relative, ab);
                float v = Vector3.Dot(direction, other) / determinant;
                if (v < 0f || u + v > 1f) continue;
                float distance = Vector3.Dot(ac, other) / determinant;
                if (distance < 0f || distance >= nearest) continue;
                nearest = distance;
                foundSurface = true;
            }
        }
        if (foundSurface) return ray.GetPoint(nearest);
        Physics.SyncTransforms();
        foreach (Collider collider in prop.GetComponentsInChildren<Collider>())
        {
            if (collider.enabled && collider.Raycast(ray, out RaycastHit hit, nearest))
            {
                nearest = hit.distance;
                contact = hit.point;
            }
        }
        return contact;
    }

    private IEnumerator ToppleGroundWine(Transform prop, Bounds bounds, Vector3 direction, float delay, bool primary)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (prop.TryGetComponent(out Rigidbody body))
        {
            body.isKinematic = true;
            body.useGravity = false;
        }
        var jar = prop.GetComponent<Chapter1BreakableWineJar>();
        if (jar) jar.enabled = false; // This take owns the instant of ground impact.
        Vector3 start = prop.position;
        Quaternion rotation = prop.rotation;
        float radius = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z;
        Vector3 pivot = bounds.center + direction * radius * .58f;
        pivot.y = bounds.min.y;
        Vector3 axis = Vector3.Cross(Vector3.up, direction);
        float duration = primary ? .63f : .74f;
        bool rocks = jar && !primary;
        void Tilt(float t)
        {
            float angle;
            if (rocks)
            {
                // The neighbouring heavy jar catches its base and rocks back upright.
                angle = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * 27f;
            }
            else if (jar)
                angle = Mathf.Lerp(0f, 81f, .24f * t + .76f * t * t);
            else
                angle = t < .72f ? Mathf.Lerp(0f, 98f, Mathf.Pow(t / .72f, 1.36f))
                    : Mathf.Lerp(98f, 90f, Mathf.SmoothStep(0f, 1f, (t - .72f) / .28f));
            Quaternion turn = Quaternion.AngleAxis(angle, axis);
            float slide = rocks ? 0f : bounds.size.y * .23f * Mathf.SmoothStep(0f, 1f, t);
            prop.SetPositionAndRotation(pivot + turn * (start - pivot) + direction * slide, turn * rotation);
            SetWineOnGround(prop, t >= 1f);
        }
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            Tilt(elapsed / duration);
            yield return null;
        }
        Tilt(1f);
        if (jar)
        {
            jar.enabled = true;
            if (primary) yield return jar.BreakAtLanding(direction);
        }
    }

    private void SetWineOnGround(Transform prop, bool exact = true)
    {
        if (!wineSupportVertices.TryGetValue(prop, out Vector3[] points))
        {
            var support = new List<Vector3>();
            foreach (var filter in prop.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                Matrix4x4 toProp = prop.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (Vector3 vertex in BuildWineSupportEnvelope(mesh))
                    support.Add(toProp.MultiplyPoint3x4(vertex));
            }
            points = support.ToArray();
            wineSupportVertices[prop] = points;
        }

        Terrain terrain = FindTerrainSurface(prop.position, out _);
        if (!terrain || points.Length == 0)
        {
            if (TryGetVisibleBounds(prop, out Bounds bounds) && TryGetIncidentSurfaceY(bounds.center, out float ground))
                prop.position += Vector3.up * (ground - bounds.min.y);
            return;
        }

        Matrix4x4 toWorld = prop.localToWorldMatrix;
        Vector3 origin = terrain.transform.position;
        float clearance = float.PositiveInfinity;
        if (exact)
        {
            foreach (Vector3 local in points)
            {
                Vector3 world = toWorld.MultiplyPoint3x4(local);
                clearance = Mathf.Min(clearance, world.y - (terrain.SampleHeight(world) + origin.y));
            }
        }
        else
        {
            // Find the lowest point on the local slope in mesh space, then sample
            // the terrain there. During motion this needs one height lookup per prop.
            Vector3 uv = prop.position - origin;
            TerrainData data = terrain.terrainData;
            Vector3 normal = data.GetInterpolatedNormal(uv.x / data.size.x, uv.z / data.size.z);
            Vector3 localNormal = toWorld.transpose.MultiplyVector(normal);
            Vector3 lowest = points[0];
            float minimum = Vector3.Dot(lowest, localNormal);
            for (int i = 1; i < points.Length; i++)
            {
                float dot = Vector3.Dot(points[i], localNormal);
                if (dot >= minimum) continue;
                minimum = dot;
                lowest = points[i];
            }
            Vector3 contact = toWorld.MultiplyPoint3x4(lowest);
            clearance = contact.y - (terrain.SampleHeight(contact) + origin.y);
        }
        prop.position -= Vector3.up * clearance;
    }

    // The imported jars contain over a million vertices each. Keep the outer
    // points of a small grid along all three axes, once per prop, so each frame
    // grounds the curved surface without millions of terrain queries.
    private static IEnumerable<Vector3> BuildWineSupportEnvelope(Mesh mesh)
    {
        const int grid = 20;
        Vector3[] vertices = mesh.vertices;
        if (vertices.Length <= grid * grid * 6) return vertices;
        int[] minima = new int[grid * grid * 3];
        int[] maxima = new int[minima.Length];
        for (int i = 0; i < minima.Length; i++) minima[i] = maxima[i] = -1;
        Bounds bounds = mesh.bounds;
        Vector3 min = bounds.min, size = bounds.size;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 v = vertices[i];
            int x = Mathf.Clamp((int)((v.x - min.x) / Mathf.Max(size.x, 0.0001f) * grid), 0, grid - 1);
            int y = Mathf.Clamp((int)((v.y - min.y) / Mathf.Max(size.y, 0.0001f) * grid), 0, grid - 1);
            int z = Mathf.Clamp((int)((v.z - min.z) / Mathf.Max(size.z, 0.0001f) * grid), 0, grid - 1);
            for (int axis = 0; axis < 3; axis++)
            {
                int cell = axis * grid * grid + (axis == 0 ? y * grid + z : axis == 1 ? x * grid + z : x * grid + y);
                if (minima[cell] < 0 || v[axis] < vertices[minima[cell]][axis]) minima[cell] = i;
                if (maxima[cell] < 0 || v[axis] > vertices[maxima[cell]][axis]) maxima[cell] = i;
            }
        }
        var indices = new HashSet<int>();
        foreach (int i in minima) if (i >= 0) indices.Add(i);
        foreach (int i in maxima) if (i >= 0) indices.Add(i);
        var support = new List<Vector3>(indices.Count);
        foreach (int i in indices) support.Add(vertices[i]);
        return support;
    }

    private IEnumerator WeddingLeaderConfrontation()
    {
        Transform leader = groomActor != null ? groomActor : shovedVillagerActor;
        Transform officer = primaryPoliceActor;
        if (leader == null || officer == null)
        {
            Debug.LogError("[Wedding Confrontation] Leader or police actor is missing.");
            yield break;
        }
        shovedVillagerActor = leader;
        Chapter1IncidentRig leaderRig = PrepareDoorwayRig(leader, false);
        Chapter1IncidentRig officerRig = PrepareDoorwayRig(officer, true);
        float height = Mathf.Max(leaderRig.Height, officerRig.Height);
        leaderRig.smoothLocomotion = true;
        leaderRig.strideScale = 0.82f;
        leaderRig.frozen = false;
        leaderRig.speakingWeight = 0f;
        officerRig.pointTarget = null;
        officerRig.batonInLeftHand = true; // Right hand is free for the shove.
        Vector3 start = leader.position;
        Vector3 axis = Vector3.ProjectOnPlane(start - officer.position, Vector3.up).normalized;
        Vector3 destination = start - axis * (.20f * height);
        var approachShot = WeddingConfrontationShot(officer, leader, axis, height, 0f, 0f);
        yield return WeddingCameraTo(approachShot.eye, approachShot.focus, approachShot.fov, .75f);
        void Frame(float close, float fall)
        {
            var shot = WeddingConfrontationShot(officer, leader, axis, height, close, fall);
            SetDoorwayCamera(shot.eye, shot.focus, shot.fov);
        }
        SetWeddingDramaBeat("leader-approach");
        leaderRig.Face(-axis);
        leaderRig.walking = false;
        leaderRig.BeginQuestionStep(destination - start);
        float duration = Mathf.Max(.2f, leaderApproachSeconds);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float step = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            leaderRig.weddingStepProgress = step;
            PlaceDoorwayActor(leaderRig, Vector3.Lerp(start, destination, step));
            TurnDoorwayActor(officerRig, axis, 180f);
            Frame(step, 0f);
            yield return null;
        }
        PlaceDoorwayActor(leaderRig, destination);
        leaderRig.weddingStepProgress = 1f;
        officerRig.Face(axis);
        leaderRig.conversationTarget = officer;
        SetWeddingDramaBeat("leader-question");
        Frame(1f, 0f);
        float spokenSeconds = ShowCharacterLine(leader, "族人", WeddingGuestProtest, leaderQuestionSeconds);
        for (float elapsed = 0f; elapsed < spokenSeconds || (GameLanguageSettings.ChineseVoice&&ChineseSpeech.Busy); elapsed += Time.deltaTime)
        {
            leaderRig.weddingQuestionProgress = Mathf.Clamp01(elapsed / Mathf.Max(.1f, spokenSeconds));
            leaderRig.speakingWeight = Mathf.SmoothStep(0f, 1f, elapsed / .36f)
                * Mathf.SmoothStep(0f, 1f, (spokenSeconds - elapsed) / .42f);
            yield return null;
        }

        leaderRig.speakingWeight = 0f;
        leaderRig.weddingQuestionProgress = -1f;
        leaderRig.conversationTarget = null;
        officerRig.pushTarget = leaderRig;
        Vector3 officerStart = officer.position;
        Vector3 pushDirection = Vector3.ProjectOnPlane(leader.position - officer.position, Vector3.up).normalized;
        Vector3 officerContact = officerStart + pushDirection * height * .25f;
        SetWeddingDramaBeat("police-shove");
        for (float elapsed = 0f; elapsed < 0.34f; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / 0.34f);
            officerRig.pushWeight = t;
            PlaceDoorwayActor(officerRig, Vector3.Lerp(officerStart, officerContact, t));
            Frame(1f, 0f);
            yield return null;
        }
        officerRig.pushWeight = 1f;
        PlaceDoorwayActor(officerRig, officerContact);
        // Give the rig a frame to plant the palm before the groom reacts.
        yield return null;
        SetWeddingDramaBeat("shove-contact");
        Vector3 contactStart = leader.position;
        for (float elapsed = 0f; elapsed < .14f; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / .14f);
            leaderRig.stumbleWeight = .42f * t;
            PlaceDoorwayActor(leaderRig, contactStart + pushDirection * height * .035f * t);
            PlaceDoorwayActor(officerRig, officerContact + pushDirection * height * .05f * t);
            Frame(1f, 0f);
            yield return null;
        }
        Vector3 fallStart = leader.position;
        Vector3 landing = fallStart + pushDirection * height * .58f;
        Terrain terrain = FindTerrainSurface(landing, out float floor);
        leaderRig.BeginWeddingFall(terrain, terrain ? floor : WeddingActorFloor(leader).y);
        SetWeddingDramaBeat("leader-fall");
        const float fallSeconds = .92f;
        for (float elapsed = 0f; elapsed < fallSeconds; elapsed += Time.deltaTime)
        {
            float t = elapsed / fallSeconds;
            leaderRig.shoveFallProgress = t;
            leaderRig.stumbleWeight = .42f * (1f - Mathf.SmoothStep(0f, 1f, t / .35f));
            PlaceDoorwayActor(leaderRig, Vector3.Lerp(fallStart, landing, 1f - (1f - t) * (1f - t)));
            officerRig.pushWeight = 1f - Mathf.SmoothStep(0f, 1f, t / .35f);
            officerRig.shoveLookDown = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.22f, .95f, t));
            Frame(1f, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        PlaceDoorwayActor(leaderRig, landing);
        officerRig.pushWeight = 0f;
        officerRig.pushTarget = null;
        leaderRig.stumbleWeight = 0f;
        leaderRig.shoveFallProgress = 1f;
        Frame(1f, 1f);
        SetWeddingDramaBeat("leader-grounded");
        for (float elapsed = 0f; elapsed < 1.18f; elapsed += Time.deltaTime)
        {
            officerRig.shoveLookDown = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.60f, 1.18f, elapsed));
            yield return null;
        }
        officerRig.shoveLookDown = 0f;
        SetWeddingDramaBeat("confrontation-complete");
    }
}
