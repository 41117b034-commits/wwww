using System;
using UnityEngine;
using UnityEngine.XR;

// Two loose stones pin a larger slab across the rear mouth. Each stays in the
// scene when moved. The existing terrain is the floor on both sides of the pile.
public sealed class Chapter4CaveExit
{
    readonly Chapter4Evacuation flow;
    readonly Chapter4RockShelter cave;
    readonly Chapter4Companion helper;
    readonly Transform frame;
    readonly BoxCollider seal;
    readonly Transform slab;
    readonly MeshCollider slabSurface;
    readonly Chapter4CaveFall fall;
    readonly Transform[] loose = new Transform[2];
    readonly Vector3[] deposit = new Vector3[2];
    readonly bool[] placed = new bool[2];
    readonly Quaternion[] rest = new Quaternion[2];
    readonly MeshFilter model;
    readonly Vector3 modelCenter, modelSize;
    int carried = -1;
    float settle, push;
    bool lowering;
    readonly LineRenderer placementRing;
    Quaternion dropRotation;
    bool working;
    Vector3 liftFrom;
    Vector3 throwArc;

    public bool Open { get; private set; }
    public bool FallInProgress => fall.Started && !fall.Settled;
    public bool Carrying => carried >= 0;
    public Transform HeldStone => Carrying ? loose[carried] : null;
    public float BlockedAt { get; }
    public float QueueEnd => BlockedAt - 2.5f;
    Chapter4Player Player => flow.chapter.player;

    public Chapter4CaveExit(Chapter4Evacuation owner, Chapter4RockShelter shelter,
        MeshFilter donor, Chapter4Companion mona)
    {
        flow = owner;
        cave = shelter;
        model = donor;
        helper = mona ? mona : throw new InvalidOperationException("Missing cave helper.");
        var trail = cave.escapeTrail;
        frame = new GameObject("後洞口 · 坍落的石堆").transform;
        frame.SetParent(cave.transform.parent, false);
        Vector3 along = Vector3.ProjectOnPlane(trail[4].position - trail[2].position, Vector3.up);
        frame.SetPositionAndRotation(trail[3].position, Quaternion.LookRotation(along));
        BlockedAt = flow.ProjectProgress(frame.position, flow.ApproachLength, flow.RouteLength);

        // Measure the FBX in its imported orientation once. The wrapper of each
        // stone then has a centred pivot, real metre dimensions and its own yaw.
        var correction = Quaternion.Euler(-90, 0, -114.323006f);
        var source = donor.sharedMesh.bounds;
        modelCenter = correction * source.center;
        var xAxis = correction * (Vector3.right * source.size.x);
        var yAxis = correction * (Vector3.up * source.size.y);
        var zAxis = correction * (Vector3.forward * source.size.z);
        modelSize = Abs(xAxis) + Abs(yAxis) + Abs(zAxis);

        Stone("左壁崩岩", -2.48f, .36f, 0, new Vector3(2.65f, 2.02f, 2.02f), -13);
        Stone("左壁斷石", -2.17f, .66f, 1.15f, new Vector3(1.96f, 1.42f, 1.63f), 19);
        var leftCrown = Stone("左壁石冠", -2.66f, .82f, 2.10f, new Vector3(1.52f, 1.05f, 1.26f), -28);
        Stone("左側碎塊", -1.79f, -.37f, 0, new Vector3(1.12f, .86f, .98f), 27);
        Stone("斜靠洞壁的碎岩", -3.08f, -.43f, .08f, new Vector3(2.1f, 1.68f, 1.62f), 42);
        Stone("左壁石腳", -1.74f, .95f, .06f, new Vector3(1.34f, 1.25f, 1.42f), -33);
        Stone("左壁石腳", -2.14f, -.89f, 0, new Vector3(.78f, .48f, .63f), 4);
        Stone("右壁崩岩", 2.60f, 1.15f, 0, new Vector3(2.68f, 2.24f, 1.9f), 9);
        Stone("右壁斷石", 2.34f, 1.36f, 1.35f, new Vector3(1.91f, 1.42f, 1.55f), -18);
        var rightCrown = Stone("右壁石冠", 2.76f, 1.46f, 2.34f, new Vector3(1.30f, .89f, 1.22f), 32);
        Stone("右側碎塊", 1.78f, 1.2f, 0, new Vector3(1.02f, .75f, 1.24f), -24);
        Stone("右壁石腳", 3.12f, .18f, .05f, new Vector3(1.87f, 1.84f, 1.43f), -37);
        Stone("右壁石腳", 1.85f, 1.82f, 0, new Vector3(1.40f, .88f, .90f), 14);
        Stone("牆腳碎石", -2.35f, -2.02f, 0, new Vector3(.57f, .30f, .52f), 36);
        Stone("牆腳碎石", -2.42f, -2.48f, 0, new Vector3(.36f, .23f, .34f), -17);

        slab = Stone("卡住通路的大石", 0, 0, 0, new Vector3(2.66f, 1.36f, 1.39f), -7);
        loose[0] = Stone("鬆動的扁石", -.43f, -.22f, 0, new Vector3(.53f, .34f, .43f), -21);
        loose[1] = Stone("鬆動的稜石", .33f, -.06f, 0, new Vector3(.46f, .40f, .48f), 38);
        Physics.SyncTransforms();
        slabSurface = slab.GetComponentInChildren<MeshCollider>();
        for (int i = 0; i < loose.Length; i++)
        {
            var stone = loose[i];
            float halfHeight = stone.GetComponentInChildren<Renderer>().bounds.extents.y;
            Vector3 spot = stone.position;
            if (!slabSurface.Raycast(new Ray(spot + Vector3.up * 3, Vector3.down), out var hit, 5))
                throw new InvalidOperationException("Loose stone has no support on the cave slab.");
            stone.position = new Vector3(spot.x, hit.point.y + halfHeight - .045f, spot.z);
            rest[i] = stone.rotation;
            deposit[i] = Ground(-1.83f - i * .13f, -1.55f - i * .78f) + Vector3.up * (halfHeight - .025f);
        }
        // Seal the seams between irregular meshes, including the sloping walls.
        var barrier = new GameObject("石堆通行邊界");
        barrier.transform.SetParent(frame, false);
        seal = barrier.AddComponent<BoxCollider>();
        seal.center = new Vector3(0, 2.1f, .47f);
        seal.size = new Vector3(8.8f, 5.8f, .4f);
        seal.enabled = false;
        placementRing = new GameObject("鬆石放置位置").AddComponent<LineRenderer>();
        placementRing.transform.SetParent(frame, false);
        placementRing.sharedMaterial = Canvas.GetDefaultCanvasMaterial();
        placementRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        placementRing.receiveShadows = false;
        placementRing.loop = true;
        placementRing.useWorldSpace = true;
        placementRing.widthMultiplier = .032f;
        placementRing.positionCount = 36;
        placementRing.enabled = false;
        fall = new Chapter4CaveFall(flow, frame, slab, loose, leftCrown, rightCrown);
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    Vector3 Ground(float x, float z)
    {
        Vector3 p = frame.TransformPoint(new Vector3(x, 0, z));
        if (flow.terrain.Raycast(new Ray(p + Vector3.up * 15, Vector3.down), out var hit, 30)) p.y = hit.point.y;
        return p;
    }

    Transform Stone(string name, float x, float z, float baseHeight, Vector3 size, float yaw)
    {
        var root = new GameObject(name).transform;
        root.SetParent(frame, false);
        root.localScale = new Vector3(size.x / modelSize.x, size.y / modelSize.y, size.z / modelSize.z);
        root.localRotation = Quaternion.Euler(0, yaw, 0);
        root.position = Ground(x, z) + Vector3.up * (baseHeight + size.y * .5f - .055f);
        var face = new GameObject("岩面", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        face.transform.SetParent(root, false);
        face.transform.localRotation = Quaternion.Euler(-90, 0, -114.323006f);
        face.transform.localPosition = -modelCenter;
        face.GetComponent<MeshFilter>().sharedMesh = model.sharedMesh;
        face.GetComponent<MeshRenderer>().sharedMaterials = model.GetComponent<MeshRenderer>().sharedMaterials;
        face.GetComponent<MeshCollider>().sharedMesh = model.sharedMesh;
        return root;
    }

    public bool Outside(Vector3 feet) => BeyondExit(feet, 1.95f);
    public bool PlayerCrossedMouth(Vector3 feet) => BeyondExit(feet, .70f);
    bool BeyondExit(Vector3 feet, float distance) => Open && cave.Sheltered(feet) &&
        frame.InverseTransformPoint(feet).z >= distance;

    int WithinReach()
    {
        var feet = Player.InteractionFeet;
        Vector3 local = frame.InverseTransformPoint(feet);
        if (local.z > .25f || local.z < -2.05f || Mathf.Abs(local.x) > 2.1f) return -1;
        Vector3 reach = feet + Vector3.up * 1.18f;
        if (Player.IsVR)
        {
            if (!Player.TryGetHandPose(XRNode.LeftHand, out var hand)) return -1;
            reach = hand.position;
        }
        int pick = -1;
        float nearest = 1.65f;
        for (int i = 0; i < loose.Length; i++)
        {
            if (placed[i]) continue;
            float distance = Vector3.Distance(reach, loose[i].position);
            if (distance < nearest) { nearest = distance; pick = i; }
        }
        return pick;
    }

    public string Objective => GetObjective(out _);
    public string GetObjective(out bool showActionHint)
    {
        showActionHint = false;
        if (Open) return "路通了，跟著族人走出洞口";
        if (!fall.Started) return "沿著岩窟走向後洞口";
        if (!fall.Settled) return "洞頂在震，當心落石";
        if (Carrying)
        {
            if (lowering) return throwArc == Vector3.zero ? "正在放下石頭" : "石頭正落向岩壁旁";
            if (Player.IsVR)
            {
                showActionHint = Player.TryGetHandPose(XRNode.LeftHand, out _);
                return CanPlace() ? "左手 X　放下石頭，或向前揮手丟出" : "左手向前揮　丟出石頭，也可到光圈按 X 放下";
            }
            showActionHint = CanPlace();
            return showActionHint ? "X　放下石頭" : "拿著石頭，走到岩壁旁並面向光圈";
        }
        if (placed[0] && placed[1])
        {
            if (helper.AssistTarget is Vector3 stance)
                showActionHint = Chapter4Evacuation.FlatDistance(Player.InteractionFeet, stance) < 1f ||
                    Chapter4Evacuation.FlatDistance(Player.transform.position, stance) < 1f;
            return showActionHint ? "往後退一步，讓莫那推開大石" : "等莫那推開大石";
        }
        showActionHint = WithinReach() >= 0;
        return showActionHint ? (Player.IsVR ? "左手 X　拿起石頭" : "X　拿起石頭") : "洞口被落石堵住了，靠近石堆幫莫那清路";
    }

    public void SetPaused(bool paused)
    {
        fall.SetPaused(paused);
        if (paused) Player.ResetStoneThrow();
    }

    public void Tick(bool inChamber, float dt)
    {
        if (!inChamber || Open) return;
        if (!fall.Settled)
        {
            var feet = Player.InteractionFeet;
            var local = frame.InverseTransformPoint(feet);
            bool nearDoor = local.z <= .5f && local.x * local.x + local.z * local.z <= 49f && cave.Sheltered(feet);
            fall.Tick(nearDoor, dt);
            seal.enabled = fall.SlabLanded;
            return;
        }
        if (Carrying) MoveLooseStone(dt);
        else if (Player.MoveStonePressed)
        {
            carried = WithinReach();
            if (Carrying)
            {
                liftFrom = HeldStone.position;
                HeldStone.GetComponentInChildren<MeshCollider>().enabled = false;
                settle = 0;
                dropRotation = HeldStone.rotation;
                lowering = false;
                throwArc = Vector3.zero;
                Player.ResetStoneThrow();
                if (Player.IsVR) Player.ReadStoneThrow(out _);
                ShowPlacementRing();
            }
        }
        MoveSlab(dt);
    }

    void MoveLooseStone(float dt)
    {
        var stone = HeldStone;
        if (!lowering)
        {
            if (!CarryPose(out Pose hand)) { Player.ResetStoneThrow(); return; }
            settle = Mathf.MoveTowards(settle, 1, dt / .18f);
            stone.SetPositionAndRotation(Vector3.Lerp(liftFrom, hand.position, settle),
                Quaternion.Slerp(dropRotation, hand.rotation, settle));
            bool ready = CanPlace();
            placementRing.startColor = placementRing.endColor = ready ? new Color(.45f, 1f, .62f) : new Color(1f, .77f, .26f);
            if (ready && Player.MoveStonePressed && settle >= 1)
                throwArc = Vector3.zero;
            else if (Player.IsVR && Player.ReadStoneThrow(out var direction))
                throwArc = direction * .32f + Vector3.up * .24f;
            else return;
            Player.ResetStoneThrow();
            liftFrom = stone.position;
            dropRotation = stone.rotation;
            lowering = true;
            settle = 0;
            placementRing.enabled = false;
        }
        settle = Mathf.MoveTowards(settle, 1, dt / (throwArc == Vector3.zero ? .38f : .55f));
        Vector3 position = Vector3.Lerp(liftFrom, deposit[carried], settle * settle)
            + throwArc * (4f * settle * (1f - settle));
        stone.SetPositionAndRotation(position, Quaternion.Slerp(dropRotation, rest[carried], settle));
        if (settle < 1) return;
        placed[carried] = true;
        stone.GetComponentInChildren<MeshCollider>().enabled = true;
        carried = -1;
    }

    bool CarryPose(out Pose pose)
    {
        if (Player.IsVR)
        {
            if (!Player.TryGetHandPose(XRNode.LeftHand, out pose)) return false;
            pose.position += pose.rotation * new Vector3(0, .04f, .095f);
            return true;
        }
        Transform eye = Player.view.transform;
        pose = new Pose(eye.TransformPoint(new Vector3(-.18f, -.34f, .54f)), eye.rotation);
        return true;
    }

    bool CanPlace()
    {
        if (!Carrying || lowering || !CarryPose(out Pose pose)) return false;
        Vector3 delta = pose.position - deposit[carried];
        return delta.x * delta.x + delta.z * delta.z <= .52f * .52f && delta.y >= -.18f && delta.y <= 1.55f;
    }

    void ShowPlacementRing()
    {
        Vector3 center = deposit[carried];
        for (int i = 0; i < placementRing.positionCount; i++)
        {
            float angle = i * (2 * Mathf.PI / placementRing.positionCount);
            Vector3 p = center + .46f * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            if (flow.terrain.Raycast(new Ray(p + Vector3.up * 2, Vector3.down), out var hit, 4)) p = hit.point;
            placementRing.SetPosition(i, p + Vector3.up * .055f);
        }
        placementRing.startColor = placementRing.endColor = new Color(1f, .77f, .26f);
        placementRing.enabled = true;
    }

    void MoveSlab(float dt)
    {
        if (helper.Progress < BlockedAt - 12f) return;
        float t = Mathf.SmoothStep(0, 1, push);
        Vector3 stance = Ground(-.66f + 2.28f * t, -1.19f - .36f * t);
        helper.AssistTarget = stance;
        if (Chapter4Evacuation.FlatDistance(helper.transform.position, stance) > .16f) return;
        if (!working)
        {
            helper.Pose.Set(Chapter4CompanionPose.State.PushingStone);
            working = true;
        }
        Vector3 contact = Ground(-.45f + 2.28f * t, -.73f - .36f * t) + Vector3.up * .78f;
        var reach = new Ray(contact - frame.forward * .44f, frame.forward);
        if (slabSurface.Raycast(reach, out var surface, 1.5f))
            contact = surface.point;
        helper.StoneContact = contact;
        if (!placed[0] || !placed[1]) return;
        push = Mathf.MoveTowards(push, 1, dt / 3.5f);
        PlaceSlab(push);
        if (push < 1) return;
        seal.enabled = false;
        Open = true;
        ReleaseHelper();
        Physics.SyncTransforms();
    }

    void PlaceSlab(float progress)
    {
        float t = Mathf.SmoothStep(0, 1, progress);
        float tip = Mathf.Sin(t * Mathf.PI);
        slab.position = Ground(2.28f * t, -.36f * t) + Vector3.up * (.625f + .095f * tip);
        slab.localRotation = Quaternion.Euler(4 * tip, -7 + 14 * t, -9 * tip);
    }

    void ReleaseHelper()
    {
        helper.AssistTarget = null;
        helper.StoneContact = null;
        if (helper.Pose.CurrentState == Chapter4CompanionPose.State.PushingStone)
            helper.Pose.Set(Chapter4CompanionPose.State.Normal);
        working = false;
    }

    // All gas retry checkpoints are on the approach, before anyone handles a stone.
    public void Reset()
    {
        ReleaseHelper();
        carried = -1;
        Open = false;
        push = settle = 0;
        throwArc = Vector3.zero;
        Player.ResetStoneThrow();
        lowering = false;
        placementRing.enabled = false;
        Array.Clear(placed, 0, placed.Length);
        fall.Reset();
        seal.enabled = false;
        Physics.SyncTransforms();
    }
}
