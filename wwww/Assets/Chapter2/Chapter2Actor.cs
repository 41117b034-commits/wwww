using UnityEngine;

[DefaultExecutionOrder(4200)]
public sealed class Chapter2Actor : MonoBehaviour
{
    public static event System.Action<Chapter2Actor> RigReady;
    [Header("人物身分")]
    public string characterName;
    public string romanizedName;
    [TextArea] public string dialogueRole;
    public bool isChild;
    public string DisplayName => string.IsNullOrWhiteSpace(characterName) ? name : characterName;
    public bool police;
    [Header("持槍交談")]
    [Range(0, 1)] public float rifleConversationGesture = .2f;
    Chapter2Rifle carriedRifle;
    public bool seated;
    public bool fallen;
    public bool speaking;

    public void BeginSpeech(string text, float seconds, Chapter2AudioManager audio = null)
    {
        var face = Chapter1SpeechFaces.For(transform);
        if (face) face.BeginChapterLine(text, seconds, audio);
    }
    [Min(.1f)] public float seatedHipHeight = .54f;
    public Vector3 facing = Vector3.back;
    // Only the roaming guide follows terrain height; authored story actors keep zero.
    public float GroundHeight { get; set; }
    public Chapter1IncidentRig Rig { get; private set; }
    public float FallProgress { get; private set; }
    public float FallenLowestPoint { get; private set; }
    public float SeatWeight { get; private set; }
    internal bool OnStretcher { get; set; }
    float standStarted = -1, standDuration;
    Vector3 standOrigin, standForward;
    float sitStarted = -1, sitDuration;
    Vector3 seatOrigin, sitOrigin;
    float fallStarted;
    Vector3 fallDirection;
    SkinnedMeshRenderer[] skins;
    Mesh fallMesh;
    readonly System.Collections.Generic.List<Vector3> fallVertices = new System.Collections.Generic.List<Vector3>();
    float finalLift;
    bool fallSettled;
    float fallRootY;
    int fallGeometry;
    Vector3 floorAnchor;
    float floorSlopeX,floorSlopeZ;
    bool settleRig;
    Vector3 previous;
    Transform leftThigh, rightThigh, leftKnee, rightKnee, leftFoot, rightFoot;
    Transform fallLeftArm, fallRightArm, fallLeftElbow, fallRightElbow;
    Transform seatedRoot;
    void Start()
    {
        var animator = GetComponentInChildren<Animator>();
        Rig = gameObject.AddComponent<Chapter1IncidentRig>();
        // Adult council models use the same feet in the forest. On Tado's mesh
        // the vertex centroid is behind the ankle even when the toes point forward.
        bool useCouncilFeet = seated || (!isChild && TryGetComponent<Chapter2DayCouncilIdentity>(out _));
        Rig.Initialize(animator, police, useBindFootHeading: useCouncilFeet, maxSoleTilt: useCouncilFeet ? 15f : 90f);
        ChapterNpcBody.Ensure(transform, animator, Rig.Height);
        Rig.batonVisible = false;
        Rig.Face(facing); Rig.Ground(0);
        leftThigh = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftUpperLeg, "L_Thigh", "LeftUpLeg");
        rightThigh = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightUpperLeg, "R_Thigh", "RightUpLeg");
        leftKnee = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftLowerLeg, "L_Calf", "LeftLeg");
        rightKnee = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightLowerLeg, "R_Calf", "RightLeg");
        leftFoot = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftFoot, "L_Foot", "LeftFoot");
        rightFoot = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightFoot, "R_Foot", "RightFoot");
        fallLeftArm = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftUpperArm, "L_Upperarm", "LeftArm");
        fallRightArm = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightUpperArm, "R_Upperarm", "RightArm");
        fallLeftElbow = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftLowerArm, "L_Forearm", "LeftForeArm");
        fallRightElbow = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightLowerArm, "R_Forearm", "RightForeArm");
        // Some imported humanoids map Hips to Pelvis, while Waist is its sibling
        // under Hip. Lower their shared bone so the torso follows the seated legs.
        seatedRoot = Rig.Hips;
        while (seatedRoot && Rig.Head && !Rig.Head.IsChildOf(seatedRoot) &&
              seatedRoot.parent && seatedRoot.parent != transform && seatedRoot.parent != animator.transform)
            seatedRoot = seatedRoot.parent;
        carriedRifle = GetComponent<Chapter2Rifle>();
        previous = transform.position;
        seatOrigin = transform.position;
        skins = GetComponentsInChildren<SkinnedMeshRenderer>();
        RigReady?.Invoke(this);
    }
    void Update()
    {
        if (!Rig) return;
        if (standStarted >= 0)
        {
            float progress = Mathf.Clamp01((Time.time - standStarted) / standDuration);
            transform.position = standOrigin + standForward * ((isChild ? .30f : .46f) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.1f, .95f, progress)));
        }
        if (sitStarted >= 0) transform.position = Vector3.Lerp(sitOrigin, seatOrigin, Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.time - sitStarted) / sitDuration)));
        Vector3 delta = Vector3.ProjectOnPlane(transform.position - previous, Vector3.up);
        Rig.walking = !OnStretcher && standStarted < 0 && sitStarted < 0 && !fallen && delta.magnitude > 0.0005f;
        if (Rig.walking) Rig.Face(delta);
        float gesture = .65f;
        // Preserve normal gestures when aiming, lowering the rifle or not carrying one.
        if (police && carriedRifle && carriedRifle.isActiveAndEnabled && carriedRifle.weapon &&
           carriedRifle.naturalCarry && carriedRifle.aim < .05f && carriedRifle.lowered < .05f)
            gesture = Mathf.Clamp01(rifleConversationGesture);
        Rig.speakingWeight = speaking && !fallen ? gesture : 0;
        if (!fallen) Rig.Ground(GroundHeight);
        previous = transform.position;
    }
    void LateUpdate()
    {
        if (!Rig || !Rig.Hips) return;
        SeatWeight = seated ? 1 : 0;
        if (standStarted >= 0)
        {
            SeatWeight = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.time - standStarted) / standDuration));
            if (SeatWeight <= 0) { seated = false; standStarted = -1; }
        }
        if (sitStarted >= 0) { SeatWeight = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.time - sitStarted) / sitDuration)); if (SeatWeight >= 1) { seated = true; sitStarted = -1; } }
        if (SeatWeight > 0 && leftFoot && rightFoot)
        {
            Quaternion leftSole = leftFoot.rotation, rightSole = rightFoot.rotation;
            // Council stumps are 0.44 m high. Different donor rigs have different
            // pelvis heights; keep the seated pelvis above the seat surface.
            float seatDrop = Mathf.Max(0, Rig.Hips.position.y - seatedHipHeight);
            Vector3 l = SeatedAnkle(leftThigh, leftKnee, leftFoot, seatDrop);
            Vector3 r = SeatedAnkle(rightThigh, rightKnee, rightFoot, seatDrop);
            (seatedRoot ? seatedRoot : Rig.Hips).position += Vector3.down * (seatDrop * SeatWeight);
            Chapter1IncidentRig.Solve(leftThigh, leftKnee, leftFoot, l, Rig.Forward);
            Chapter1IncidentRig.Solve(rightThigh, rightKnee, rightFoot, r, Rig.Forward);
            // Leg IK rotates the calf; the planted soles must retain their grounded orientation.
            leftFoot.rotation = leftSole; rightFoot.rotation = rightSole;
        }
        if (fallen) PoseFall();
        if (speaking && Rig.Head) Rig.Head.rotation = Quaternion.AngleAxis(Mathf.Sin(Time.time * 2.1f) * 3, transform.right) * Rig.Head.rotation;
    }
    Vector3 SeatedAnkle(Transform thigh, Transform knee, Transform foot, float seatDrop)
    {
        if (!thigh || !knee) return foot.position;
        // A right angle at the knee gives a comfortable seated reach for each leg.
        // Preserve the standing ankle's lateral position and its height above the floor.
        float reachSquared = (thigh.position - knee.position).sqrMagnitude + (knee.position - foot.position).sqrMagnitude;
        Vector3 hipToAnkle = foot.position - (thigh.position - Vector3.up * seatDrop);
        Vector3 forward = Rig.Forward;
        float reach = Mathf.Sqrt(Mathf.Max(0, reachSquared - Vector3.ProjectOnPlane(hipToAnkle, forward).sqrMagnitude));
        return foot.position + forward * ((reach - Vector3.Dot(hipToAnkle, forward)) * SeatWeight);
    }
    public void Face(Vector3 point) { facing = point - transform.position; if (Rig) Rig.Face(facing); }
    internal void BendWithPlantedFeet(float drop)
    {
        if (drop <= 0 || !seatedRoot || !leftFoot || !rightFoot) return;
        var left = new Pose(leftFoot.position, leftFoot.rotation);
        var right = new Pose(rightFoot.position, rightFoot.rotation);
        Vector3 forward = Rig.Forward;
        Vector3 outward = Vector3.Cross(Vector3.up, forward) * .55f;
        seatedRoot.position -= (Vector3.up + forward * .16f) * drop;
        Chapter1IncidentRig.Solve(leftThigh, leftKnee, leftFoot, left.position, forward - outward);
        Chapter1IncidentRig.Solve(rightThigh, rightKnee, rightFoot, right.position, forward + outward);
        leftFoot.rotation = left.rotation; rightFoot.rotation = right.rotation;
    }
    public void StandFromSeat(float delay = 0, float duration = 1.25f)
    {
        if (!seated) return;
        sitStarted = -1; seatOrigin = transform.position;
        standStarted = Time.time + delay; standDuration = Mathf.Max(.1f, duration);
        standOrigin = transform.position; standForward = Rig.Forward;
    }
    public void SitBack(float duration = 1.1f)
    {
        standStarted = -1; sitOrigin = transform.position; sitStarted = Time.time; sitDuration = Mathf.Max(.1f, duration);
        seated = false;
    }
    public void BeginFall(Vector3 source, System.Func<Vector3,float> floor = null)
    {
        if (fallen) return;
        fallDirection = Vector3.ProjectOnPlane(transform.position - source, Vector3.up).normalized;
        if(fallDirection.sqrMagnitude<.01f)fallDirection=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
        fallen = true; speaking = false; fallStarted = Time.time;
        fallRootY = transform.position.y;
        floorAnchor=transform.position+fallDirection*.45f;
        floorAnchor.y=GroundHeight;
        settleRig=floor!=null;
        if(settleRig)
        {
            floorAnchor.y=floor(floorAnchor);
            const float reach=1f;
            floorSlopeX=(floor(floorAnchor+Vector3.right*reach)-floor(floorAnchor-Vector3.right*reach))/(2*reach);
            floorSlopeZ=(floor(floorAnchor+Vector3.forward*reach)-floor(floorAnchor-Vector3.forward*reach))/(2*reach);
        }
        Rig.pointTarget = null; Rig.conversationTarget = null;
        fallMesh = new Mesh();
    }
    void PoseFall()
    {
        int geometry = 0;
        foreach(var skin in skins)
            if(skin && skin.enabled && skin.gameObject.activeInHierarchy && skin.sharedMesh)
                geometry=unchecked(geometry*31+skin.sharedMesh.GetInstanceID());
        if(settleRig && fallSettled)
        {
            if(geometry!=fallGeometry)SeatFallenSkin(geometry);
            return;
        }
        var rootPosition = transform.position; rootPosition.y = fallRootY; transform.position = rootPosition;
        FallProgress = Mathf.Clamp01((Time.time - fallStarted) / 1.9f);
        float drop = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.1f, 1, FallProgress));
        Vector3 axis = Vector3.Cross(Vector3.up, fallDirection);
        float flinch = Mathf.Sin(Mathf.Clamp01(FallProgress / .24f) * Mathf.PI) * 10;
        Transform body = settleRig && seatedRoot ? seatedRoot : Rig.Hips;
        body.position += fallDirection * (.48f * drop) + Vector3.down * (.72f * drop);
        body.rotation = Quaternion.AngleAxis(90 * drop + flinch, axis) * body.rotation;
        // Bend knees during the collapse, then keep the whole skin above the floor.
        float bend = Mathf.Sin(drop * Mathf.PI);
        if (leftKnee) leftKnee.rotation = Quaternion.AngleAxis(-20 * bend, axis) * leftKnee.rotation;
        if (rightKnee) rightKnee.rotation = Quaternion.AngleAxis(-25 * bend, axis) * rightKnee.rotation;
        // Release the standing guard pose. An elbow left underneath the torso
        // otherwise props the entire rigid body up like a suspended plank.
        Vector3 side = Vector3.Cross(Vector3.up, fallDirection);
        RelaxFallenArm(fallLeftArm, fallLeftElbow, Rig.LeftHand, -side, drop);
        RelaxFallenArm(fallRightArm, fallRightElbow, Rig.RightHand, side, drop);
        if (fallSettled && geometry == fallGeometry) { transform.position += Vector3.up * finalLift; return; }
        SeatFallenSkin(geometry);
    }
    void SeatFallenSkin(int geometry)
    {
        if (!fallMesh) fallMesh = new Mesh();
        float low = float.PositiveInfinity;
        float clearance=float.PositiveInfinity;
        foreach (var skin in skins)
        {
            if(!skin || !skin.enabled || !skin.gameObject.activeInHierarchy || !skin.sharedMesh)continue;
            // The renderer matrix below supplies the imported actor's non-uniform scale.
            // Compensate when baking so a scaled officer is measured in world space only once.
            skin.BakeMesh(fallMesh, settleRig);
            fallMesh.GetVertices(fallVertices);
            var matrix = skin.transform.localToWorldMatrix;
            Vector4 plane=matrix.GetRow(1)-floorSlopeX*matrix.GetRow(0)-floorSlopeZ*matrix.GetRow(2);
            plane.w+=floorSlopeX*floorAnchor.x+floorSlopeZ*floorAnchor.z-floorAnchor.y;
            foreach (var v in fallVertices)
            {
                low = Mathf.Min(low, matrix.m10*v.x + matrix.m11*v.y + matrix.m12*v.z + matrix.m13);
                clearance=Mathf.Min(clearance,plane.x*v.x+plane.y*v.y+plane.z*v.z+plane.w);
            }
        }
        if (float.IsPositiveInfinity(low)) return;
        // Settle onto the floor in either direction. Up-only correction left
        // horizontal bodies hanging above it when their pose was too high.
        float correction = .025f - clearance;
        float lift = correction >= 0 ? correction : correction * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.7f, 1, FallProgress));
        // Translate the entire imported skeleton, including vertices weighted
        // to siblings of Hips. Moving Hips alone only partly moved those skins.
        transform.position += Vector3.up * lift;
        FallenLowestPoint = low + lift;
        if (FallProgress >= 1)
        {
            finalLift = lift; fallSettled = true; fallGeometry = geometry;
            if(settleRig)Rig.enabled=false;
        }
    }
    void RelaxFallenArm(Transform upper, Transform elbow, Transform hand, Vector3 side, float weight)
    {
        if (!upper || !elbow || !hand) return;
        Vector3 target = Rig.Hips.position + (fallDirection * .08f + side * .22f + Vector3.up * .04f) * Rig.Height;
        Chapter1IncidentRig.Solve(upper, elbow, hand, Vector3.Lerp(hand.position, target, weight), Vector3.up);
    }
    void OnDestroy() { if (fallMesh) Destroy(fallMesh); }
}
