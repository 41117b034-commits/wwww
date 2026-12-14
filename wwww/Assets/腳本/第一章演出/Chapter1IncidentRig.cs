using System.Collections.Generic;
using UnityEngine;

// Work in world-space limb planes: the imported police avatar faces -X and its
// bone axes are not the axes of the prefab. Never add Euler rotations to them.
[DefaultExecutionOrder(4000)]
public sealed class Chapter1IncidentRig : MonoBehaviour
{
    public Animator animator;
    public bool police;
    public bool walking;
    public bool running;
    public float partnerGripWeight = 1f;
    public bool frozen;
    public float strideScale = 1f;
    public float Height { get; private set; }
    public Vector3 Forward => transform.TransformDirection(localForward).normalized;
    public Transform LeftHand => leftHand;
    public Transform RightHand => rightHand;
    // Read-only bridge for chapter-specific palm calibration. The shared
    // first/second-chapter animation and its cached pose remain unchanged.
    public Quaternion PalmFrame(bool left) => left ? leftPalmBasis : rightPalmBasis;
    public Vector3 PalmCenterLocal(bool left) => left ? leftPalmCenter : rightPalmCenter;
    // Read-only provenance for bone-compatible display LODs. Pose ownership
    // and the original grip mesh remain with this rig.
    public bool TryGetGripMeshes(SkinnedMeshRenderer renderer, out Mesh original, out Mesh posed)
    {
        foreach (var grip in gripMeshes) if (grip.renderer == renderer) { original = grip.original; posed = grip.posed; return true; }
        original = posed = null; return false;
    }
    public Transform Head => head;
    public Transform Hips => hips;
    Transform hips, head, leftThigh, rightThigh, leftCalf, rightCalf, leftFoot, rightFoot;
    Transform leftArm, rightArm, leftElbow, rightElbow, leftHand, rightHand;
    Transform[] bones;
    Vector3[] positions;
    Quaternion[] rotations;
    Vector3 localForward, leftAnkle, rightAnkle, previousPosition;
    Quaternion leftFootRotation, rightFootRotation;
    Vector3 leftShoulderRest, rightShoulderRest;
    Quaternion leftPalmBasis, rightPalmBasis;
    Vector3 leftPalmCenter, rightPalmCenter, rightToeLocal;
    float leftPalmLength, rightPalmLength;
    readonly Dictionary<Transform, List<Vector3>> limbVertices = new Dictionary<Transform, List<Vector3>>();
    readonly Dictionary<Transform, Quaternion> meshBases = new Dictionary<Transform, Quaternion>();
    sealed class GripMesh
    {
        public SkinnedMeshRenderer renderer;
        public Mesh original, posed;
        public bool shared;
        public int left, right;
    }
    // Blend shape weights are per renderer. The vertex deltas can be shared
    // by officers with the same source skin, bone slots and calibrated grip.
    enum GripLimb : byte { Other, LeftHand, RightHand, LeftFoot, RightFoot }
    sealed class GripShape
    {
        public Mesh source, posed;
        public int leftShoe, rightShoe, leftGrip, rightGrip;
        public Vector3 leftShift, rightShift;
        public Quaternion leftPalm, rightPalm;
        public float leftLength, rightLength;
    }
    sealed class CastGeometry
    {
        public readonly List<GripShape> grips = new List<GripShape>();
        public readonly List<SoleCalibration> soles = new List<SoleCalibration>();
        public readonly Dictionary<(Mesh,int,int,int,int),List<Vector3>[]> limbs = new Dictionary<(Mesh,int,int,int,int),List<Vector3>[]>();
    }
    static readonly Dictionary<int,CastGeometry> castGeometry = new Dictionary<int,CastGeometry>();
    public static void ShareCastGeometry(UnityEngine.SceneManagement.Scene scene)
    {
        if (castGeometry.ContainsKey(scene.handle)) return;
        if (castGeometry.Count == 0) UnityEngine.SceneManagement.SceneManager.sceneUnloaded += ReleaseCastGeometry;
        castGeometry.Add(scene.handle,new CastGeometry());
    }
    static void ReleaseCastGeometry(UnityEngine.SceneManagement.Scene scene)
    {
        if (!castGeometry.TryGetValue(scene.handle, out var data)) return;
        foreach (var shape in data.grips) if (shape.posed) Destroy(shape.posed);
        castGeometry.Remove(scene.handle);
        if (castGeometry.Count == 0) UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= ReleaseCastGeometry;
    }
    readonly List<GripMesh> gripMeshes = new List<GripMesh>();
    float phase, ankleClearance;
    bool ready;
    Vector3[] blendPositions;
    Quaternion[] blendRotations;
    float poseBlendSeconds, poseBlendElapsed;
    public Transform gripTarget;
    public bool gripTargetOnFreeHand;
    public bool gripWithLeft = true;
    public bool resisting;
    public bool strugglingInPlace;
    public Vector3 dragDirection;
    Vector3 resistanceTravel;
    struct FootPlant
    {
        internal Vector3 point;
        internal bool valid, supporting;
    }
    FootPlant leftPlant, rightPlant, walkLeftPlant, walkRightPlant;
    float resistanceBlend;
    float ResistanceWeight => Mathf.SmoothStep(0f, 1f, resistanceBlend);
    public float braceWeight;
    public bool GuardingWeddingCloth { get; private set; }
    Transform[] releasedArmBones;
    Quaternion[] releasedArmRotations;
    float releasedAt;
    private bool departureWalk;
    public bool strike;
    public float strikeProgress;
    public bool kicking;
    public float kickProgress;
    public Vector3 kickContact;
    public Vector3 KickFootPosition => rightFoot != null ? rightFoot.position : transform.position;
    public Vector3 KickToePosition => rightFoot != null ? rightFoot.TransformPoint(rightToeLocal) : KickFootPosition;
    GameObject baton;
    Material batonMaterial;
    public bool batonVisible;
    public bool batonInLeftHand;
    public Transform gripPartner;
    int posedFrame = -1;
    public Vector3? StationaryGrip { get; set; }
    public float pointProgress;
    public Transform pointTarget;
    public Transform conversationTarget;
    [Range(0f, 1f)] public float speakingWeight;
    public Chapter1IncidentRig pushTarget;
    [Range(0f, 1f)] public float pushWeight;
    public float shoveLookDown;
    public float weddingQuestionProgress = -1f;
    public float weddingStepProgress = -1f;
    Vector3 questionLeftAnkle, questionRightAnkle, questionStep;
    float questionStartY;
    public float shoveFallProgress;
    public Vector3 ShoveChest => Vector3.Lerp(hips.position, head.position, .66f)
        + (Forward * .078f - Vector3.Cross(Vector3.up, Forward) * .064f) * Height;
    Terrain fallTerrain;
    float fallFloorY;
    Vector3 fallLeftAnkle, fallRightAnkle;
    bool fallSettled;
    [Range(0f, 1f)] public float stumbleWeight;
    [Range(0f, 1f)] public float stumbleProgress;
    public bool smoothLocomotion = true;
    float strideVariation = 1f;
    Transform walkingSpine;
    public float weddingAlarm;
    float locomotionWeight;
    // Fore/aft ankle reach in half a stance. An unencumbered officer can take
    // a longer step than the bride and her escort moving side by side.
    float WalkReach => Height * strideScale * (gripPartner || resisting ? .115f :
        (running ? .245f : police ? .211f : .196f) * strideVariation);
    Vector3 pushRearAnkle;
    bool pushing;

    public void Initialize(Animator source, bool isPolice, float blendSeconds = 0f, bool useBindFootHeading = false, float maxSoleTilt = 90f)
    {
        if (ready) return;
        animator = source; police = isPolice;
        if (animator == null) return;
        animator.Update(0f);
        hips = B(HumanBodyBones.Hips); head = B(HumanBodyBones.Head);
        leftThigh = B(HumanBodyBones.LeftUpperLeg); rightThigh = B(HumanBodyBones.RightUpperLeg);
        leftCalf = B(HumanBodyBones.LeftLowerLeg); rightCalf = B(HumanBodyBones.RightLowerLeg);
        leftFoot = B(HumanBodyBones.LeftFoot); rightFoot = B(HumanBodyBones.RightFoot);
        leftArm = B(HumanBodyBones.LeftUpperArm); rightArm = B(HumanBodyBones.RightUpperArm);
        leftElbow = B(HumanBodyBones.LeftLowerArm); rightElbow = B(HumanBodyBones.RightLowerArm);
        leftHand = B(HumanBodyBones.LeftHand); rightHand = B(HumanBodyBones.RightHand);
        if (hips == null || head == null || leftFoot == null || rightFoot == null
            || leftThigh == null || rightThigh == null || leftCalf == null || rightCalf == null
            || leftArm == null || rightArm == null || leftElbow == null || rightElbow == null
            || leftHand == null || rightHand == null) return;
        bones = animator.GetComponentsInChildren<Transform>(true);
        if (blendSeconds > 0f)
        {
            poseBlendSeconds = blendSeconds; poseBlendElapsed = 0f;
            blendPositions = new Vector3[bones.Length]; blendRotations = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) { blendPositions[i] = bones[i].localPosition; blendRotations[i] = bones[i].localRotation; }
        }
        Height = (head.position.y - Mathf.Min(leftFoot.position.y, rightFoot.position.y)) * 1.09f;
        Vector3 forward = police ? -transform.right : Vector3.Cross(rightArm.position - leftArm.position, Vector3.up).normalized;
        localForward = transform.InverseTransformDirection(forward);
        CacheLimbGeometry(forward, useBindFootHeading, maxSoleTilt);
        animator.enabled = false;
        var old = GetComponent<Chapter1PoliceRunAnimator>(); if (old != null) old.enabled = false;
        var resistance = GetComponent<Chapter1VictimResistanceMotion>(); if (resistance != null) resistance.StopResistance();
        var incidentMotion = GetComponent<Chapter1PoliceIncidentMotion>(); if (incidentMotion != null) incidentMotion.StopMotion(true);
        var grounder = GetComponent<Chapter1NpcGrounding>(); if (grounder != null) grounder.enabled = false;

        // Level pelvis height against the shorter leg, preserving the source rig's
        // joint translations and lengths. This removes the asymmetric bent stance.
        float lengthL = Vector3.Distance(leftThigh.position, leftCalf.position) + Vector3.Distance(leftCalf.position, leftFoot.position);
        float lengthR = Vector3.Distance(rightThigh.position, rightCalf.position) + Vector3.Distance(rightCalf.position, rightFoot.position);
        if (police)
        {
            // The supplied police skeleton has unequal calf segments. Calibrate
            // both sides to their mean length once, before solving the gait.
            float upperL = Vector3.Distance(leftThigh.position, leftCalf.position), upperR = Vector3.Distance(rightThigh.position, rightCalf.position);
            float lowerL = Vector3.Distance(leftCalf.position, leftFoot.position), lowerR = Vector3.Distance(rightCalf.position, rightFoot.position);
            leftCalf.localPosition *= (upperL + upperR) * 0.5f / upperL;
            rightCalf.localPosition *= (upperL + upperR) * 0.5f / upperR;
            leftFoot.localPosition *= (lowerL + lowerR) * 0.5f / lowerL;
            rightFoot.localPosition *= (lowerL + lowerR) * 0.5f / lowerR;
            lengthL = lengthR = (upperL + upperR + lowerL + lowerR) * 0.5f;
            // The idle pose also rolls the pelvis. Equal calf lengths alone do
            // not level the two hip sockets, so one leg still reaches sooner.
            Vector3 hipSpan = rightThigh.position - leftThigh.position;
            Vector3 levelSpan = Vector3.ProjectOnPlane(hipSpan, Vector3.up);
            if (levelSpan.sqrMagnitude > 0.0001f)
                hips.rotation = Quaternion.FromToRotation(hipSpan, levelSpan) * hips.rotation;
        }
        float footY = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
        float desiredHip = footY + Mathf.Min(lengthL, lengthR) * 0.99f;
        hips.position += Vector3.up * (desiredHip - (leftThigh.position.y + rightThigh.position.y) * 0.5f);
        Vector3 l = leftThigh.position; l.y = footY;
        Vector3 r = rightThigh.position; r.y = footY;
        Solve(leftThigh, leftCalf, leftFoot, l, forward);
        Solve(rightThigh, rightCalf, rightFoot, r, forward);
        FlattenFoot(leftFoot, B(HumanBodyBones.LeftToes), forward);
        FlattenFoot(rightFoot, B(HumanBodyBones.RightToes), forward);
        LevelMeshFoot(leftFoot, forward);
        LevelMeshFoot(rightFoot, forward);
        RelaxArm(leftArm, leftElbow, leftHand, forward);
        RelaxArm(rightArm, rightElbow, rightHand, forward);
        leftAnkle = transform.InverseTransformPoint(leftFoot.position);
        rightAnkle = transform.InverseTransformPoint(rightFoot.position);
        leftFootRotation = Quaternion.Inverse(transform.rotation) * leftFoot.rotation;
        rightFootRotation = Quaternion.Inverse(transform.rotation) * rightFoot.rotation;
        leftShoulderRest = transform.InverseTransformPoint(leftArm.position);
        rightShoulderRest = transform.InverseTransformPoint(rightArm.position);
        leftPalmBasis = PalmBasis(true);
        rightPalmBasis = PalmBasis(false);
        leftPalmLength = MeasurePalmLength(true);
        rightPalmLength = MeasurePalmLength(false);
        float leftSole = MeshSoleOffset(leftFoot), rightSole = MeshSoleOffset(rightFoot);
        // Keep each sole on the same plane even if the generated foot meshes
        // have different distances from their ankle pivots.
        if (police)
        {
            // The generated ankle pivots also differ relative to the shoe soles.
            // Balance the shoe skin offsets, keeping both ankle targets level;
            // raising just one ankle creates a permanently bent, limping leg.
            ankleClearance = (leftSole + rightSole) * 0.5f + 0.02f;
            BuildPoliceGripMeshes(leftSole, rightSole);
        }
        else
        {
            leftAnkle += transform.InverseTransformVector(Vector3.up * (leftSole - Mathf.Min(leftSole, rightSole)));
            rightAnkle += transform.InverseTransformVector(Vector3.up * (rightSole - Mathf.Min(leftSole, rightSole)));
            ankleClearance = Mathf.Min(leftSole, rightSole) + 0.02f;
        }
        bones = animator.GetComponentsInChildren<Transform>(true);
        positions = new Vector3[bones.Length]; rotations = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++) { positions[i] = bones[i].localPosition; rotations[i] = bones[i].localRotation; }
        walkingSpine = B(HumanBodyBones.Spine);
        float individuality = Mathf.Repeat(transform.GetSiblingIndex() * .618f + transform.position.x * .119f + transform.position.z * .071f, 1f);
        strideVariation = Mathf.Lerp(.94f, 1.06f, individuality);
        phase = individuality * Mathf.PI * 2f;
        headForward = head.InverseTransformDirection(Forward);
        previousPosition = transform.position; ready = true;
    }
    Transform B(HumanBodyBones b)
    {
        if (animator.isHuman) return animator.GetBoneTransform(b);
        switch (b)
        {
            case HumanBodyBones.Hips: return Chapter1WeddingRigBones.Resolve(animator, b, "Hips", "Pelvis");
            case HumanBodyBones.Head: return Chapter1WeddingRigBones.Resolve(animator, b, "Head");
            case HumanBodyBones.Spine: return Chapter1WeddingRigBones.Resolve(animator, b, "Spine", "Spine1");
            case HumanBodyBones.LeftUpperLeg: return Chapter1WeddingRigBones.Resolve(animator, b, "L_Thigh", "LeftUpLeg");
            case HumanBodyBones.RightUpperLeg: return Chapter1WeddingRigBones.Resolve(animator, b, "R_Thigh", "RightUpLeg");
            case HumanBodyBones.LeftLowerLeg: return Chapter1WeddingRigBones.Resolve(animator, b, "L_Calf", "LeftLeg");
            case HumanBodyBones.RightLowerLeg: return Chapter1WeddingRigBones.Resolve(animator, b, "R_Calf", "RightLeg");
            case HumanBodyBones.LeftFoot: return Chapter1WeddingRigBones.Resolve(animator, b, "L_Foot", "LeftFoot");
            case HumanBodyBones.RightFoot: return Chapter1WeddingRigBones.Resolve(animator, b, "R_Foot", "RightFoot");
            case HumanBodyBones.LeftToes: return Chapter1WeddingRigBones.Resolve(animator, b, "L_Toe0", "LeftToeBase", "L_Toe");
            case HumanBodyBones.RightToes: return Chapter1WeddingRigBones.Resolve(animator, b, "R_Toe0", "RightToeBase", "R_Toe");
            case HumanBodyBones.LeftUpperArm: return Chapter1WeddingRigBones.Resolve(animator, b, "L_Upperarm", "LeftArm");
            case HumanBodyBones.RightUpperArm: return Chapter1WeddingRigBones.Resolve(animator, b, "R_Upperarm", "RightArm");
            case HumanBodyBones.LeftLowerArm: return Chapter1WeddingRigBones.Resolve(animator, b, "L_Forearm", "LeftForeArm");
            case HumanBodyBones.RightLowerArm: return Chapter1WeddingRigBones.Resolve(animator, b, "R_Forearm", "RightForeArm");
            case HumanBodyBones.LeftHand: return Chapter1WeddingRigBones.Resolve(animator, b, "L_Hand", "LeftHand");
            case HumanBodyBones.RightHand: return Chapter1WeddingRigBones.Resolve(animator, b, "R_Hand", "RightHand");
            default: return null;
        }
    }
    static void FlattenFoot(Transform foot, Transform toes, Vector3 forward)
    {
        if (toes == null) return;
        Vector3 direction = toes.position - foot.position;
        if (direction.sqrMagnitude > 0.0001f) foot.rotation = Quaternion.FromToRotation(direction, forward) * foot.rotation;
    }
    void RelaxArm(Transform arm, Transform elbow, Transform hand, Vector3 forward)
    {
        if (arm == null || elbow == null || hand == null) return;
        float length = Vector3.Distance(arm.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);
        Solve(arm, elbow, hand, arm.position + Vector3.down * length * 0.94f + forward * length * 0.12f, -forward);
    }
    public void Face(Vector3 direction)
    {
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (direction.sqrMagnitude <= .001f) return;
        Quaternion facing = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(localForward, Vector3.up));
        if (!transform.rotation.Equals(facing)) transform.rotation = facing;
    }
    public void Ground(float groundY)
    {
        if (!ready) return;
        float localFootY = Mathf.Min(transform.TransformPoint(leftAnkle).y, transform.TransformPoint(rightAnkle).y) - transform.position.y;
        var p = transform.position;
        float height = groundY + ankleClearance - localFootY;
        if (Mathf.Abs(p.y-height) > .00001f) {p.y=height;transform.position=p;}
    }
    public Vector3 OfferedWristPosition(Vector3 towardHelper)
    {
        bool left = !gripWithLeft;
        Vector3 shoulder = transform.TransformPoint(left ? leftShoulderRest : rightShoulderRest);
        Vector3 outside = Vector3.Cross(Vector3.up, Forward).normalized * (left ? -1f : 1f);
        // Keep the wrist below the free sleeve and on its own side of the body
        // as the woman turns. Reaching across her chest would pierce the cape.
        Vector3 reach = towardHelper - outside * Mathf.Min(0f, Vector3.Dot(towardHelper, outside));
        return shoulder + (reach * .16f + outside * .065f - Vector3.up * .245f) * Height;
    }

    public void AnchorPartnerGrip()
    {
        var partner = gripPartner != null ? gripPartner.GetComponent<Chapter1IncidentRig>() : null;
        if (partner == null) return;
        // Hold the centre of the action during the choice and the player's
        // approach. Both hands still follow the bride's pull around this point.
        StationaryGrip = partner.StationaryGrip = RestingGripPoint(partner);
    }
    Vector3 RestingGripPoint(Chapter1IncidentRig partner)
    {
        Vector3 shoulder = transform.TransformPoint(gripWithLeft ? leftShoulderRest : rightShoulderRest);
        Vector3 other = partner.transform.TransformPoint(partner.gripWithLeft ? partner.leftShoulderRest : partner.rightShoulderRest);
        Chapter1IncidentRig bride = police ? partner : this;
        return (shoulder + other) * .5f + (bride.Forward * .09f - Vector3.up * .175f) * Mathf.Min(Height, partner.Height);
    }
    Vector3 PartnerGripPoint(Chapter1IncidentRig partner)
    {
        Vector3 centre = StationaryGrip ?? RestingGripPoint(partner);
        Chapter1IncidentRig bride = police ? partner : this;
        if (!bride.resisting) return centre;
        // Use the same scene clock and root frames on both rigs. Reading the
        // other wrist here would put one hand a rendered frame behind the other.
        float pull = bride.WristPull;
        float pressure = Mathf.Lerp(.75f, 1f, bride.braceWeight);
        Transform officer = police ? transform : partner.transform;
        Vector3 inward = Vector3.ProjectOnPlane(bride.transform.position - officer.position, Vector3.up).normalized;
        return centre + (inward * (.077f * pull - .032f)
            + Vector3.up * (.058f - .107f * pull)
            + bride.Forward * (.027f * Mathf.Sin(bride.StrugglePhase + .7f))) * (bride.Height * pressure);
    }
    Quaternion PalmBasis(bool left)
    {
        Transform hand = left ? leftHand : rightHand;
        Transform middle = B(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        Transform index = B(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        Transform little = B(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
        if (middle == null || index == null || little == null)
        {
            // These Tripo avatars end at Hand and Foot: no finger or toe bones.
            // Recover the palm direction from vertices bound to the wrist.
            Vector3 center = left ? leftPalmCenter : rightPalmCenter;
            Vector3 meshFingers = center.sqrMagnitude > 0.00001f ? center.normalized : Vector3.up;
            Vector3 bodyForward = meshBases.TryGetValue(hand, out Quaternion basis) ? basis * Vector3.forward : Vector3.forward;
            // The minimum-variance axis is a plane normal with two possible
            // signs. Use the anatomical palm side, not the back of the hand:
            // palms face inward in an A pose and downward in a T pose.
            Vector3 reference = Vector3.Cross(meshFingers, bodyForward) * (left ? -1f : 1f);
            Vector3 axis = Vector3.ProjectOnPlane(reference, meshFingers).normalized;
            if (axis.sqrMagnitude < 0.001f) axis = Vector3.ProjectOnPlane(Vector3.right, meshFingers).normalized;
            Vector3 other = Vector3.Cross(meshFingers, axis).normalized;
            float xx = 0f, xy = 0f, yy = 0f;
            foreach (var point in limbVertices[hand])
            {
                Vector3 d = point - center; float x = Vector3.Dot(d, axis), y = Vector3.Dot(d, other);
                xx += x * x; xy += x * y; yy += y * y;
            }
            float angle = 0.5f * Mathf.Atan2(2f * xy, xx - yy);
            Vector3 meshNormal = -axis * Mathf.Sin(angle) + other * Mathf.Cos(angle);
            if (Vector3.Dot(meshNormal, reference) < 0f) meshNormal = -meshNormal;
            return Quaternion.LookRotation(meshFingers, meshNormal);
        }
        Vector3 fingers = hand.InverseTransformDirection(middle.position - hand.position).normalized;
        Vector3 across = hand.InverseTransformDirection(index.position - little.position);
        Vector3 normal = Vector3.Cross(across, fingers).normalized * (left ? 1f : -1f);
        return Quaternion.LookRotation(fingers, normal);
    }
    void OrientHand(bool left, Vector3 fingers, Vector3 palmNormal)
    {
        if (fingers.sqrMagnitude < 0.0001f) return;
        palmNormal = Vector3.ProjectOnPlane(palmNormal, fingers).normalized;
        if (palmNormal.sqrMagnitude < 0.001f) palmNormal = Vector3.ProjectOnPlane(Forward, fingers).normalized;
        Transform hand = left ? leftHand : rightHand;
        hand.rotation = Quaternion.LookRotation(fingers, palmNormal) * Quaternion.Inverse(left ? leftPalmBasis : rightPalmBasis);
    }
    void CurlHand(bool left, float amount)
    {
        if (!animator.isHuman) return;
        HumanBodyBones first = left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal;
        HumanBodyBones end = left ? HumanBodyBones.LeftLittleDistal : HumanBodyBones.RightLittleDistal;
        for (int id = (int)first; id <= (int)end; id++)
        {
            var finger = B((HumanBodyBones)id);
            if (finger == null || finger.childCount == 0) continue;
            Vector3 axis = Vector3.Cross(finger.GetChild(0).position - finger.position,
                (left ? leftHand : rightHand).TransformDirection((left ? leftPalmBasis : rightPalmBasis) * Vector3.up));
            if (axis.sqrMagnitude > 0.0001f)
                finger.rotation = Quaternion.AngleAxis(55f * amount, axis.normalized) * finger.rotation;
        }
    }
    void CacheLimbGeometry(Vector3 forward, bool useBindFootHeading, float maxSoleTilt)
    {
        var limbs = new[] { leftHand, rightHand, leftFoot, rightFoot };
        foreach (var bone in limbs) limbVertices[bone] = new List<Vector3>();
        castGeometry.TryGetValue(gameObject.scene.handle,out var shared);
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh mesh = renderer.sharedMesh;
            if (mesh == null || !mesh.isReadable || mesh.GetBlendShapeIndex(Chapter2SpeechFace.Jaw) >= 0) continue;
            Matrix4x4[] bindposes = mesh.bindposes;
            Transform[] rigBones = renderer.bones;
            Vector3 sourceForward = renderer.transform.InverseTransformDirection(forward);
            Vector3 sourceUp = renderer.transform.InverseTransformDirection(Vector3.up);
            int leftShoulder = System.Array.IndexOf(rigBones, leftArm), rightShoulder = System.Array.IndexOf(rigBones, rightArm);
            int sourceHead = System.Array.IndexOf(rigBones, head), sourceHips = System.Array.IndexOf(rigBones, hips);
            if (leftShoulder >= 0 && rightShoulder >= 0 && sourceHead >= 0 && sourceHips >= 0)
            {
                Vector3 span = bindposes[rightShoulder].inverse.MultiplyPoint3x4(Vector3.zero) - bindposes[leftShoulder].inverse.MultiplyPoint3x4(Vector3.zero);
                sourceUp = (bindposes[sourceHead].inverse.MultiplyPoint3x4(Vector3.zero) - bindposes[sourceHips].inverse.MultiplyPoint3x4(Vector3.zero)).normalized;
                sourceForward = Vector3.Cross(span, sourceUp).normalized;
            }
            var slots = new Dictionary<int, int>();
            for (int i = 0; i < rigBones.Length && i < bindposes.Length; i++)
            {
                Transform bone = rigBones[i];
                if (bone == null || !limbVertices.ContainsKey(bone)) continue;
                slots[i] = System.Array.IndexOf(limbs,bone);
                Vector3 bindForward = bindposes[i].MultiplyVector(sourceForward).normalized;
                Vector3 bindUp = bindposes[i].MultiplyVector(sourceUp).normalized;
                meshBases[bone] = Quaternion.LookRotation(bindForward, bindUp);
            }
            var key = (mesh,System.Array.IndexOf(rigBones,leftHand),System.Array.IndexOf(rigBones,rightHand),
                System.Array.IndexOf(rigBones,leftFoot),System.Array.IndexOf(rigBones,rightFoot));
            int mapped = (key.Item2>=0?1:0)+(key.Item3>=0?1:0)+(key.Item4>=0?1:0)+(key.Item5>=0?1:0);
            // Multiple slots can refer to the same limb on nonstandard skins.
            // Parse those independently instead of identifying them by first slot.
            bool reusable = shared != null && slots.Count == mapped;
            List<Vector3>[] samples;
            if (!reusable || !shared.limbs.TryGetValue(key,out samples))
            {
                samples = new[]{new List<Vector3>(),new List<Vector3>(),new List<Vector3>(),new List<Vector3>()};
                Vector3[] vertices = mesh.vertices;
                BoneWeight[] weights = mesh.boneWeights;
                for (int i = 0; i < vertices.Length && i < weights.Length; i++)
                {
                    BoneWeight w = weights[i];
                    int slot = w.boneIndex0; float strength = w.weight0;
                    if (w.weight1 > strength) { slot = w.boneIndex1; strength = w.weight1; }
                    if (w.weight2 > strength) { slot = w.boneIndex2; strength = w.weight2; }
                    if (w.weight3 > strength) { slot = w.boneIndex3; strength = w.weight3; }
                    if (strength > 0.45f && slots.TryGetValue(slot, out int limb))
                        samples[limb].Add(bindposes[slot].MultiplyPoint3x4(vertices[i]));
                }
                if (reusable) shared.limbs.Add(key,samples);
            }
            for (int i=0;i<limbs.Length;i++) limbVertices[limbs[i]].AddRange(samples[i]);
        }
        foreach (bool left in new[] { true, false })
        {
            Transform hand = left ? leftHand : rightHand;
            Vector3 center = Vector3.zero;
            foreach (var vertex in limbVertices[hand]) center += vertex;
            if (limbVertices[hand].Count > 0) center /= limbVertices[hand].Count;
            if (left) leftPalmCenter = center; else rightPalmCenter = center;
        }
        CalibrateFootGeometry(leftFoot, useBindFootHeading, maxSoleTilt);
        CalibrateFootGeometry(rightFoot, useBindFootHeading, maxSoleTilt);
        if (meshBases.TryGetValue(rightFoot, out Quaternion footBasis))
        {
            Vector3 localForwardAxis = footBasis * Vector3.forward;
            float furthest = float.NegativeInfinity;
            foreach (var vertex in limbVertices[rightFoot])
            {
                float projection = Vector3.Dot(vertex, localForwardAxis);
                if (projection > furthest) { furthest = projection; rightToeLocal = vertex; }
            }
            // Centre the toe across its width, rather than using a corner of
            // the shoe as the point that contacts a jar.
            rightToeLocal = localForwardAxis * Mathf.Max(0f, furthest);
        }
        else rightToeLocal = rightFoot.InverseTransformVector(forward * Height * 0.055f);
    }
    // Identical imported shoes occur on multiple cast members and checkpoint
    // respawns. Keep only mesh-space values, never scene actors or transforms.
    sealed class SoleCalibration
    {
        public List<Vector3> vertices;
        public Quaternion bind, level;
        public float tilt;
        public bool useHeading;
        public bool Matches(List<Vector3> points, Quaternion basis, float limit, bool heading)
        {
            if (points.Count != vertices.Count || !basis.Equals(bind) || limit != tilt || heading != useHeading) return false;
            for (int i = 0; i < points.Count; i++) if (!points[i].Equals(vertices[i])) return false;
            return true;
        }
    }
    void CalibrateFootGeometry(Transform foot, bool useBindFootHeading, float maxSoleTilt)
    {
        var points = limbVertices[foot];
        if (points.Count < 30 || !meshBases.TryGetValue(foot, out Quaternion reference)) return;
        castGeometry.TryGetValue(gameObject.scene.handle,out var data);
        if (data != null) foreach (var previous in data.soles)
            if (previous.Matches(points, reference, maxSoleTilt, useBindFootHeading))
            { meshBases[foot] = previous.level; return; }
        // Bind axes describe the skeleton, not the generated shoe. In these
        // meshes the woman's toes point sideways and the left police shoe is
        // pitched down. Find the broad supporting sole, then its heel-to-toe
        // axis, once at setup; never guess these from the animated root yaw.
        Vector3 center = Vector3.zero, min = points[0], max = points[0];
        foreach (var p in points) { center += p; min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        center /= points.Count;
        float band = (max - min).magnitude * 0.015f;
        int step = Mathf.Max(1, points.Count / 1200), bestScore = -1;
        float bestPitch = 0f, bestRoll = 0f;
        Vector3 bindUp = reference * Vector3.up;
        Vector3 soleUp = bindUp;
        float minimumUp = Mathf.Cos(maxSoleTilt * Mathf.Deg2Rad);
        for (int pass = 0; pass < 2; pass++)
        {
            float pitchMin = pass == 0 ? -65f : bestPitch - 4f, pitchMax = pass == 0 ? 65f : bestPitch + 4f;
            float rollMin = pass == 0 ? -35f : bestRoll - 4f, rollMax = pass == 0 ? 35f : bestRoll + 4f;
            float increment = pass == 0 ? 5f : 1f;
            for (float pitch = pitchMin; pitch <= pitchMax; pitch += increment)
                for (float roll = rollMin; roll <= rollMax; roll += increment)
                {
                    Vector3 normal = reference * (Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(roll, Vector3.forward) * Vector3.up);
                    // A dense edge of a bare foot can outscore its sole on the council scans.
                    if (Vector3.Dot(normal, bindUp) < minimumUp) continue;
                    float bottom = float.PositiveInfinity;
                    for (int i = 0; i < points.Count; i += step) bottom = Mathf.Min(bottom, Vector3.Dot(points[i], normal));
                    int score = 0;
                    for (int i = 0; i < points.Count; i += step) if (Vector3.Dot(points[i], normal) < bottom + band) score++;
                    if (score <= bestScore) continue;
                    bestScore = score; bestPitch = pitch; bestRoll = roll; soleUp = normal;
                }
        }
        Vector3 toe = Vector3.ProjectOnPlane(center, soleUp).normalized;
        if (toe.sqrMagnitude < 0.01f) toe = Vector3.ProjectOnPlane(reference * Vector3.forward, soleUp).normalized;
        // Power iteration of the covariance in the sole plane gives the long
        // axis without treating the boot's tall ankle cuff as its toe direction.
        for (int iteration = 0; iteration < 10; iteration++)
        {
            Vector3 next = Vector3.zero;
            for (int i = 0; i < points.Count; i += step)
            {
                Vector3 d = Vector3.ProjectOnPlane(points[i] - center, soleUp);
                next += d * Vector3.Dot(d, toe);
            }
            if (next.sqrMagnitude < 1e-12f) break;
            toe = next.normalized;
        }
        // A sole's long axis has two possible signs. On the retreat models
        // the ankle can sit ahead of the shoe's vertex centroid.
        Vector3 heading = reference * Vector3.forward;
        Vector3 toeSide = useBindFootHeading && Mathf.Abs(Vector3.Dot(toe, heading)) > .25f ? heading : center;
        if (Vector3.Dot(toe, toeSide) < 0f) toe = -toe;
        meshBases[foot] = Quaternion.LookRotation(toe, soleUp);
        if (data != null)
            data.soles.Add(new SoleCalibration {vertices=points, bind=reference, level=meshBases[foot], tilt=maxSoleTilt, useHeading=useBindFootHeading});
    }
    void LevelMeshFoot(Transform foot, Vector3 forward)
    {
        if (meshBases.TryGetValue(foot, out Quaternion basis))
            foot.rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Inverse(basis);
    }
    float MeshSoleOffset(Transform foot)
    {
        float minimum = 0f;
        foreach (var vertex in limbVertices[foot]) minimum = Mathf.Min(minimum, foot.TransformVector(vertex).y);
        return minimum < 0f ? -minimum : Height * 0.025f;
    }
    float MeasurePalmLength(bool left)
    {
        Transform hand = left ? leftHand : rightHand;
        Vector3 fingers = (left ? leftPalmBasis : rightPalmBasis) * Vector3.forward;
        float length = 0f;
        foreach (var point in limbVertices[hand]) length = Mathf.Max(length, Vector3.Dot(point, fingers));
        return length;
    }
    Vector3 ClosedPalmCenter(bool left)
    {
        Quaternion basis = left ? leftPalmBasis : rightPalmBasis;
        return basis * (new Vector3(0f, 0.16f, 0.43f) * (left ? leftPalmLength : rightPalmLength));
    }
    void BuildPoliceGripMeshes(float leftSole, float rightSole)
    {
        foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh original = renderer.sharedMesh;
            if (original == null || !original.isReadable || original.GetBlendShapeIndex(Chapter2SpeechFace.Jaw) >= 0) continue;
            var bindposes = original.bindposes;
            var rigBones = renderer.bones;
            int leftShoe=-1, rightShoe=-1, leftGrip=-1, rightGrip=-1;
            float mean = (leftSole + rightSole) * .5f;
            var roles = new GripLimb[Mathf.Min(rigBones.Length,bindposes.Length)];
            var shoeOffsets = new Vector3[roles.Length];
            bool duplicates=false;
            for (int slot=0;slot<roles.Length;slot++)
            {
                var bone=rigBones[slot];
                if (bone==leftHand) {duplicates|=leftGrip>=0;leftGrip=slot;roles[slot]=GripLimb.LeftHand;}
                else if (bone==rightHand) {duplicates|=rightGrip>=0;rightGrip=slot;roles[slot]=GripLimb.RightHand;}
                else if (bone==leftFoot || bone==rightFoot)
                {
                    bool left=bone==leftFoot;
                    if (left) {duplicates|=leftShoe>=0;leftShoe=slot;roles[slot]=GripLimb.LeftFoot;}
                    else {duplicates|=rightShoe>=0;rightShoe=slot;roles[slot]=GripLimb.RightFoot;}
                    var shift = bone.InverseTransformVector(Vector3.up * ((left?leftSole:rightSole)-mean));
                    shoeOffsets[slot]=bindposes[slot].inverse.MultiplyVector(shift);
                }
            }
            Vector3 leftShift=leftShoe>=0?shoeOffsets[leftShoe]:Vector3.zero, rightShift=rightShoe>=0?shoeOffsets[rightShoe]:Vector3.zero;
            castGeometry.TryGetValue(gameObject.scene.handle,out var data);
            var shapes = duplicates ? null : data?.grips;
            GripShape match = null;
            if (shapes != null) foreach (var shape in shapes)
                if (shape.source == original && shape.leftGrip == leftGrip && shape.rightGrip == rightGrip &&
                    shape.leftShoe == leftShoe && shape.rightShoe == rightShoe && shape.leftShift == leftShift &&
                    shape.rightShift == rightShift && shape.leftPalm == leftPalmBasis && shape.rightPalm == rightPalmBasis &&
                    Mathf.Approximately(shape.leftLength, leftPalmLength) && Mathf.Approximately(shape.rightLength, rightPalmLength))
                { match = shape; break; }
            if (match != null)
            {
                BindGrip(renderer,original,match.posed,true);
                continue;
            }
            var vertices = original.vertices;
            var normals = original.normals;
            var weights = original.boneWeights;
            var leftDelta = new Vector3[vertices.Length];
            var rightDelta = new Vector3[vertices.Length];
            var leftNormals = new Vector3[vertices.Length];
            var rightNormals = new Vector3[vertices.Length];
            var soleDelta = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length && i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                for (int influence = 0; influence < 4; influence++)
                {
                    int slot = influence == 0 ? w.boneIndex0 : influence == 1 ? w.boneIndex1 : influence == 2 ? w.boneIndex2 : w.boneIndex3;
                    float weight = influence == 0 ? w.weight0 : influence == 1 ? w.weight1 : influence == 2 ? w.weight2 : w.weight3;
                    if (weight <= 0f || slot >= roles.Length) continue;
                    GripLimb role=roles[slot];
                    if (role==GripLimb.LeftFoot || role==GripLimb.RightFoot) soleDelta[i]+=shoeOffsets[slot]*weight;
                    if (role!=GripLimb.LeftHand && role!=GripLimb.RightHand) continue;
                    bool left=role==GripLimb.LeftHand;
                    Quaternion basis = left ? leftPalmBasis : rightPalmBasis;
                    Vector3 fingers = basis * Vector3.forward, normal = basis * Vector3.up;
                    Vector3 point = bindposes[slot].MultiplyPoint3x4(vertices[i]);
                    float length = left ? leftPalmLength : rightPalmLength, knuckle = length * 0.43f;
                    float along = Vector3.Dot(point, fingers);
                    if (along <= knuckle || length < 0.0001f) continue;
                    float radius = length * 0.16f;
                    float curl = Mathf.Min((along - knuckle) / radius, Mathf.PI * 1.03f);
                    Vector3 delta = fingers * (knuckle + Mathf.Sin(curl) * radius - along)
                        + normal * (1f - Mathf.Cos(curl)) * radius;
                    Vector3 meshDelta = bindposes[slot].inverse.MultiplyVector(delta) * weight;
                    if (left) leftDelta[i] += meshDelta; else rightDelta[i] += meshDelta;
                    if (i < normals.Length)
                    {
                        Vector3 localNormal = bindposes[slot].inverse.transpose.MultiplyVector(normals[i]).normalized;
                        Quaternion turn = Quaternion.AngleAxis(curl * Mathf.Rad2Deg, Vector3.Cross(fingers, normal));
                        Vector3 normalDelta = (bindposes[slot].transpose.MultiplyVector(turn * localNormal).normalized - normals[i]) * weight;
                        if (left) leftNormals[i] += normalDelta; else rightNormals[i] += normalDelta;
                    }
                }
            }
            var posed = Instantiate(original); posed.name = original.name + " incident grip";
            posed.AddBlendShapeFrame("Incident left grip", 100f, leftDelta, leftNormals, null);
            posed.AddBlendShapeFrame("Incident right grip", 100f, rightDelta, rightNormals, null);
            posed.AddBlendShapeFrame("Incident level soles", 100f, soleDelta, null, null);
            if (shapes != null) shapes.Add(new GripShape {source=original, posed=posed,
                leftShoe=leftShoe, rightShoe=rightShoe, leftGrip=leftGrip, rightGrip=rightGrip,
                leftShift=leftShift, rightShift=rightShift, leftPalm=leftPalmBasis, rightPalm=rightPalmBasis,
                leftLength=leftPalmLength, rightLength=rightPalmLength});
            BindGrip(renderer,original,posed,shapes!=null);
        }
    }
    void BindGrip(SkinnedMeshRenderer renderer, Mesh original, Mesh posed, bool shared)
    {
        int left = original.blendShapeCount;
        renderer.sharedMesh = posed;
        renderer.SetBlendShapeWeight(left+2,100f);
        gripMeshes.Add(new GripMesh {renderer=renderer, original=original, posed=posed, left=left, right=left+1, shared=shared});
    }
    public void ClearInteractionPose()
    {
        gripPartner = gripTarget = pointTarget = conversationTarget = null;
        gripTargetOnFreeHand = false;
        StationaryGrip = null;
        running = false;
        partnerGripWeight = 1f;
        speakingWeight = pushWeight = stumbleWeight = shoveLookDown = 0f;
        weddingAlarm = 0f;
        weddingQuestionProgress = weddingStepProgress = -1f;
        shoveFallProgress = 0f;
        fallSettled = false;
        pushTarget = null;
        resisting = strugglingInPlace = strike = kicking = false;
        dragDirection = Vector3.zero;
        resistanceTravel = Vector3.zero;
        leftPlant = rightPlant = default;
        resistanceBlend = 0f;
        braceWeight = 0f;
        GuardingWeddingCloth = false;
    }
    Transform watchedGuest;
    Vector3 headForward;
    Quaternion witnessTurn = Quaternion.identity, fallenHead;

    internal void WatchGuest(Transform target)
    {
        if (!ready) return;
        if (fallSettled && !watchedGuest) fallenHead = head.rotation;
        watchedGuest = target;
        witnessTurn = Quaternion.identity;
    }

    // The head follows first. The shoulders catch up without displacing feet
    // or changing the pose of the groom already lying on the ground.
    void FollowWeddingGuest(bool grounded)
    {
        Vector3 direction = watchedGuest.position - head.position;
        if (direction.sqrMagnitude < .001f) return;
        if (!grounded)
        {
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(Forward, Vector3.up), flat, Vector3.up);
            float step = (108f + 16f * Mathf.Sin(phase)) * Time.deltaTime;
            transform.rotation = Quaternion.AngleAxis(Mathf.Clamp(yaw, -step, step), Vector3.up) * transform.rotation;
        }
        Quaternion rest = grounded ? fallenHead : head.rotation;
        Quaternion look = Quaternion.FromToRotation(rest * headForward, watchedGuest.position - head.position);
        look = Quaternion.RotateTowards(Quaternion.identity, look, grounded ? 43f : 35f);
        witnessTurn = Quaternion.RotateTowards(witnessTurn, look, 210f * Time.deltaTime);
        head.rotation = witnessTurn * rest;
    }

    void LateUpdate()
    {
        if (!ready) return;
        if (fallSettled && shoveFallProgress >= 1f)
        {
            if (watchedGuest) FollowWeddingGuest(true);
            return;
        }
        for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i] != transform) bones[i].SetLocalPositionAndRotation(positions[i], rotations[i]);
        Vector3 travelThisFrame = Vector3.ProjectOnPlane(transform.position - previousPosition, Vector3.up);
        float distance = travelThisFrame.magnitude;
        if (distance > Height * .5f || !walking || frozen) walkLeftPlant = walkRightPlant = default;
        previousPosition = transform.position;
        locomotionWeight = smoothLocomotion
            ? Mathf.MoveTowards(locomotionWeight, walking && !frozen ? 1f : 0f, Time.deltaTime * 6f)
            : (walking && !frozen ? 1f : 0f);
        resistanceBlend = Mathf.MoveTowards(resistanceBlend, resisting && !frozen ? 1f : 0f, Time.deltaTime * 4f);
        Vector3 right = Vector3.Cross(Vector3.up, Forward);
        if (pushTarget != null && !pushing)
        {
            pushRearAnkle = transform.TransformPoint(leftAnkle);
            pushing = true;
        }
        if (pushTarget == null) pushing = false;
        if (pushWeight > 0f)
        {
            Transform spine = B(HumanBodyBones.Spine);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(13f * pushWeight, right) * spine.rotation;
        }
        if (shoveLookDown > 0f) head.rotation = Quaternion.AngleAxis(26f * shoveLookDown, right) * head.rotation;
        if (weddingAlarm > 0f)
        {
            hips.position -= Vector3.up * Height * .036f * weddingAlarm;
            hips.rotation = Quaternion.AngleAxis(-8f * weddingAlarm, right) * hips.rotation;
            head.rotation = Quaternion.AngleAxis(5f * weddingAlarm, right) * head.rotation;
        }
        if (stumbleWeight > 0f)
        {
            hips.position -= Vector3.up * Height * 0.075f * stumbleWeight;
            hips.rotation = Quaternion.AngleAxis(-20f * stumbleWeight, right) * hips.rotation;
            Transform spine = B(HumanBodyBones.Spine);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(-9f * stumbleWeight, right) * spine.rotation;
            head.rotation = Quaternion.AngleAxis(8f * stumbleWeight, right) * head.rotation;
        }
        // During the 60% stance phase the foot travels exactly opposite to the
        // actor's displacement. Match phase advance to the authored stride.
        if (!frozen)
        {
            float stridePhase = walking ? Mathf.Min(distance, Height * .2f)
                / Mathf.Max(.1f, 2f * WalkReach / .6f) * Mathf.PI * 2f : 0f;
            float recoveryPhase = resisting ? Time.deltaTime * (5.4f + .45f * Mathf.Sin(Time.time * 1.31f))
                * (1f - locomotionWeight) : 0f;
            phase += Mathf.Max(stridePhase, recoveryPhase);
            if (resisting && dragDirection.sqrMagnitude > .01f)
                resistanceTravel = resistanceTravel.sqrMagnitude > .01f
                    ? Vector3.Slerp(resistanceTravel, dragDirection, 1f - Mathf.Exp(-12f * Time.deltaTime))
                    : dragDirection;
        }
        if (running && locomotionWeight > 0f)
        {
            float effort = locomotionWeight;
            hips.position += Vector3.up * Height * (0.010f * Mathf.Cos(phase * 2f) - 0.017f) * effort;
            Transform spine = B(HumanBodyBones.Spine);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(12f * effort, right) * spine.rotation;
        }
        bool marching = police && !running && !gripPartner && (walking || locomotionWeight > 0f);
        bool freeStride = !gripPartner && !resisting && !kicking && stumbleWeight <= 0f;
        if (freeStride && !frozen && locomotionWeight > 0f)
        {
            // The pelvis passes over the supporting leg before the shoulders follow.
            float support = Mathf.Sin(phase - .22f) * locomotionWeight;
            float twist = Mathf.Cos(phase - .12f) * locomotionWeight;
            float dip = (.025f + .010f * Mathf.Cos(2f * phase - .34f)) * locomotionWeight;
            hips.position += (right * (-.014f * support) - Vector3.up * dip) * Height;
            hips.rotation = Quaternion.AngleAxis(4.6f * twist, Vector3.up)
                * Quaternion.AngleAxis(2.1f * support, Forward) * hips.rotation;
            if (walkingSpine) walkingSpine.rotation = Quaternion.AngleAxis(-8f * twist, Vector3.up)
                * Quaternion.AngleAxis(-3f * support, Forward) * walkingSpine.rotation;
            head.rotation = Quaternion.AngleAxis(3f * twist, Vector3.up) * head.rotation;
        }
        if (weddingStepProgress >= 0f)
            hips.position -= Vector3.up * (Height * .035f * weddingStepProgress);
        if (kicking)
        {
            float effort = Mathf.Sin(Mathf.PI * kickProgress);
            hips.position += (-right * Height * 0.025f - Vector3.up * Height * 0.025f) * effort;
            var spine = B(HumanBodyBones.Spine);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(-5f * effort, right) * spine.rotation;
        }
        if (resistanceBlend > 0f && !frozen)
        {
            float brace = .42f * WristPull + .58f * braceWeight;
            Vector3 away = gripPartner ? Vector3.ProjectOnPlane(transform.position - gripPartner.position, Vector3.up).normalized : -Forward;
            hips.position += (away * (.014f + .035f * brace) - Vector3.up * (.048f + .034f * brace)
                - right * .018f * Mathf.Sin(phase)) * (Height * ResistanceWeight);
        }
        ApplyLeg(leftThigh, leftCalf, leftFoot, leftAnkle, leftFootRotation, phase);
        ApplyLeg(rightThigh, rightCalf, rightFoot, rightAnkle, rightFootRotation, phase + Mathf.PI);
        if (locomotionWeight > 0f)
        {
            float swing = Mathf.Cos(phase - .18f) * locomotionWeight;
            float arc = (running ? 24f : 18f) * Mathf.Min(strideScale, 1.2f);
            leftArm.rotation = Quaternion.AngleAxis(swing * arc, right) * leftArm.rotation;
            rightArm.rotation = Quaternion.AngleAxis(-swing * arc, right) * rightArm.rotation;
            if (freeStride)
            {
                float elbow = Mathf.Cos(phase - .49f);
                leftElbow.rotation = Quaternion.AngleAxis(-(6f - 5f * elbow) * locomotionWeight, right) * leftElbow.rotation;
                rightElbow.rotation = Quaternion.AngleAxis(-(6f + 5f * elbow) * locomotionWeight, right) * rightElbow.rotation;
            }
        }
        if (resisting)
        {
            float effort = WristPull;
            float brace = .55f * effort + .45f * braceWeight;
            var spine = B(HumanBodyBones.Spine);
            float heldSide = gripWithLeft ? -1f : 1f;
            if (spine != null) spine.rotation = Quaternion.AngleAxis(-heldSide * (6f + 11f * brace), Vector3.up)
                * Quaternion.AngleAxis(-7f - 9f * brace, right)
                * Quaternion.AngleAxis(heldSide * (4f + 6f * brace), Forward) * spine.rotation;
            head.rotation = Quaternion.AngleAxis(heldSide * (6f + 9f * effort), Vector3.up)
                * Quaternion.AngleAxis(5f + 10f * brace, right) * head.rotation;
            Transform freeArm = gripWithLeft ? rightArm : leftArm, freeElbow = gripWithLeft ? rightElbow : leftElbow, freeHand = gripWithLeft ? rightHand : leftHand;
            Vector3 freeSide = gripWithLeft ? right : -right;
            // Open the free hand in front of its own shoulder and draw it back
            // below the shawl. The opposite wrist stays in the officer's palm.
            float push = Mathf.SmoothStep(0f, 1f, .5f + .5f * Mathf.Sin(StrugglePhase + 1.1f));
            Vector3 reach = freeArm.position + (Forward * Mathf.Lerp(.135f, .26f, push)
                + freeSide * Mathf.Lerp(.08f, .025f, push) - Vector3.up * Mathf.Lerp(.19f, .027f, push)) * Height;
            Solve(freeArm, freeElbow, freeHand, reach, Vector3.down + freeSide * .9f);
            Vector3 forearm = (freeHand.position - freeElbow.position).normalized;
            Vector3 fingers = Vector3.RotateTowards(forearm, Vector3.up, 22f * push * Mathf.Deg2Rad, 0f);
            OrientHand(!gripWithLeft, fingers, Forward - freeSide * .55f);
        }
        if (gripTarget != null)
        {
            bool left = gripTargetOnFreeHand ? !gripWithLeft : gripWithLeft;
            Transform arm = left ? leftArm : rightArm, elbow = left ? leftElbow : rightElbow, hand = left ? leftHand : rightHand;
            Vector3 pole = gripTargetOnFreeHand
                ? Vector3.down * 1.5f + (left ? -right : right) * .85f
                : -Forward + Vector3.down * .4f;
            Solve(arm, elbow, hand, gripTarget.position, pole);
        }
        if (pointTarget != null)
        {
            Vector3 dir = Vector3.ProjectOnPlane(pointTarget.position - transform.position, Vector3.up).normalized;
            bool pointingBaton = police && batonVisible;
            Vector3 reach = pointingBaton ? dir * .30f - Vector3.up * .055f + right * .025f
                : dir * .16f - Vector3.up * .24f;
            Vector3 pole = pointingBaton ? Vector3.down + right * .4f : Vector3.down;
            Solve(rightArm, rightElbow, rightHand,
                Vector3.Lerp(rightHand.position, rightArm.position + reach * Height, pointProgress), pole);
        }
        if (police && batonVisible && !strike && pointTarget == null)
        {
            // Separate the held baton from the dark trouser silhouette.
            Vector3 side = batonInLeftHand ? -right : right;
            Transform arm = batonInLeftHand ? leftArm : rightArm, elbow = batonInLeftHand ? leftElbow : rightElbow, hand = batonInLeftHand ? leftHand : rightHand;
            Vector3 hold = arm.position - Vector3.up * Height * 0.30f + side * Height * 0.09f + Forward * Height * 0.055f;
            if (departureWalk || marching)
            {
                float handSwing = Mathf.Cos(phase - .18f + (batonInLeftHand ? 0f : Mathf.PI));
                hold = arm.position - Vector3.up * Height * .29f + side * Height * .082f
                    + Forward * Height * (.017f - handSwing * .066f * locomotionWeight);
            }
            Solve(arm, elbow, hand, hold, -Forward + side * 0.4f);
        }
        if (police && (departureWalk || marching) && gripPartner == null && !strike && pointTarget == null)
        {
            // Solve the free arm too: the imported idle pose places its wrist
            // against the hip even when the shoulder is swung for locomotion.
            bool left = !batonInLeftHand;
            Transform arm = left ? leftArm : rightArm, elbow = left ? leftElbow : rightElbow, hand = left ? leftHand : rightHand;
            Vector3 side = left ? -right : right;
            float length = Vector3.Distance(arm.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);
            float swing = Mathf.Cos(phase - .18f + (left ? 0f : Mathf.PI)) * locomotionWeight;
            Vector3 target = arm.position - Vector3.up * length * .88f + side * Height * .078f
                + Forward * Height * (.025f - swing * .102f);
            Solve(arm, elbow, hand, target, -Forward + side * 0.65f);
        }
        if (strike)
        {
            Transform arm = batonInLeftHand ? leftArm : rightArm, elbow = batonInLeftHand ? leftElbow : rightElbow, hand = batonInLeftHand ? leftHand : rightHand;
            Vector3 raised = arm.position + Vector3.up * Height * 0.27f - Forward * Height * 0.12f;
            Vector3 hit = arm.position + Forward * Height * 0.34f - Vector3.up * Height * 0.06f;
            Vector3 target = strikeProgress < 0.42f ? Vector3.Lerp(hand.position, raised, Mathf.SmoothStep(0, 1, strikeProgress / 0.42f)) :
                Vector3.Lerp(raised, hit, Mathf.SmoothStep(0, 1, (strikeProgress - 0.42f) / 0.30f));
            Solve(arm, elbow, hand, target, (batonInLeftHand ? -right : right) + Vector3.up * 0.3f);
        }
        if (weddingAlarm > 0f)
        {
            Vector3 guard = Forward * .17f - Vector3.up * .14f;
            Solve(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position,
                leftArm.position + (guard + right * .035f) * Height, weddingAlarm), -right - Vector3.up);
            Solve(rightArm, rightElbow, rightHand, Vector3.Lerp(rightHand.position,
                rightArm.position + (guard - right * .04f + Vector3.up * .05f) * Height, weddingAlarm), right - Vector3.up);
        }
        if (conversationTarget != null && speakingWeight > 0f && stumbleWeight <= 0f && gripPartner == null && !resisting && !strike && !kicking)
        {
            float beat = Mathf.Sin(Time.time * 2.7f);
            Vector3 gesture = rightArm.position + Forward * Height * (0.24f + beat * 0.018f)
                + right * Height * 0.055f - Vector3.up * Height * 0.075f;
            if (weddingQuestionProgress >= 0f)
            {
                float appeal = Mathf.Sin(Mathf.PI * weddingQuestionProgress);
                gesture = rightArm.position + (Forward * (.13f + .14f * appeal) + right * .045f
                    - Vector3.up * (.20f - .12f * appeal)) * Height;
                Vector3 open = leftArm.position + (Forward * .13f - right * .08f - Vector3.up * .21f) * Height;
                Solve(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position, open, appeal * speakingWeight), -right - Vector3.up);
            }
            Solve(rightArm, rightElbow, rightHand, Vector3.Lerp(rightHand.position, gesture, speakingWeight), Vector3.down);
            Transform spine = B(HumanBodyBones.Spine);
            if (spine != null) spine.rotation = Quaternion.AngleAxis((2f + beat) * speakingWeight, right) * spine.rotation;
            head.rotation = Quaternion.AngleAxis(beat * 2f * speakingWeight, right) * head.rotation;
        }
        if (stumbleWeight > 0f)
        {
            Vector3 leftCatch = leftArm.position - right * Height * 0.27f
                + Forward * Height * 0.07f - Vector3.up * Height * 0.12f;
            Vector3 rightCatch = rightArm.position + right * Height * 0.30f
                + Forward * Height * 0.08f - Vector3.up * Height * 0.10f;
            Solve(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position, leftCatch, stumbleWeight), -Forward);
            Solve(rightArm, rightElbow, rightHand, Vector3.Lerp(rightHand.position, rightCatch, stumbleWeight), -Forward);
        }
        if (blendRotations != null)
        {
            poseBlendElapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, poseBlendElapsed / poseBlendSeconds);
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i] != transform)
                {
                    bones[i].localPosition = Vector3.Lerp(blendPositions[i], bones[i].localPosition, blend);
                    bones[i].localRotation = Quaternion.Slerp(blendRotations[i], bones[i].localRotation, blend);
                }
            if (blend >= 1f) { blendRotations = null; blendPositions = null; }
        }
        // The source wrists retain the pose used when the rig was initialized.
        // Align free hands with the forearms and face the palms toward the
        // thighs, including the woman after release and both departing police.
        foreach (bool left in new[] { true, false })
        {
            bool held = gripPartner != null && gripWithLeft == left;
            bool protecting = resisting && gripWithLeft != left;
            bool batonHand = police && batonVisible && batonInLeftHand == left;
            if (held || protecting || batonHand) continue;
            Transform hand = left ? leftHand : rightHand, elbow = left ? leftElbow : rightElbow;
            OrientHand(left, hand.position - elbow.position, left ? right : -right);
        }
        if (weddingQuestionProgress >= 0f && speakingWeight > 0f)
        {
            Quaternion rest = rightHand.rotation;
            OrientHand(false, Forward + right * .12f, Vector3.up);
            rightHand.rotation = Quaternion.Slerp(rest, rightHand.rotation, speakingWeight * .87f);
        }
        if (pushTarget && pushTarget.Head && pushWeight > 0f)
        {
            Quaternion rest = rightHand.rotation;
            OrientHand(false, Vector3.up + right * .22f, Forward);
            Quaternion press = rightHand.rotation;
            Vector3 wrist = pushTarget.ShoveChest - rightHand.TransformVector(rightPalmCenter);
            Solve(rightArm, rightElbow, rightHand, Vector3.Lerp(rightHand.position, wrist, pushWeight), right * .45f + Vector3.down);
            rightHand.rotation = Quaternion.Slerp(rest, press, pushWeight);
        }
        if (GuardingWeddingCloth) PoseReleasedBride(right);
        if (shoveFallProgress > 0f) PoseWeddingFall(right);
        if (watchedGuest && shoveFallProgress <= 0f) FollowWeddingGuest(false);
        UpdateBaton();
        foreach (var mesh in gripMeshes)
        {
            mesh.renderer.SetBlendShapeWeight(mesh.left, batonVisible && batonInLeftHand ? 100f : gripPartner != null && gripWithLeft ? 75f * partnerGripWeight : 0f);
            mesh.renderer.SetBlendShapeWeight(mesh.right, batonVisible && !batonInLeftHand ? 100f : gripPartner != null && !gripWithLeft ? 75f * partnerGripWeight : 0f);
        }
        CompletePartnerGrip();
    }

    void CompletePartnerGrip()
    {
        posedFrame = Time.frameCount;
        if (!gripPartner) return;
        if (!gripPartner.TryGetComponent(out Chapter1IncidentRig partner) || partner.gripPartner != transform)
        {
            PoseGripHand(gripPartner.position + Vector3.up * Height * .6f);
            return;
        }
        // Wait for the second LateUpdate so the two shoulders already include
        // this frame's lean and recoil, whichever actor Unity updated first.
        if (partner.posedFrame != posedFrame) return;
        Chapter1IncidentRig bride = police ? partner : this;
        Chapter1IncidentRig officer = police ? this : partner;
        Vector3 joint = bride.PartnerGripPoint(officer);
        Vector3 shoulder = (bride.gripWithLeft ? bride.leftArm : bride.rightArm).position;
        Vector3 officerShoulder = (officer.gripWithLeft ? officer.leftArm : officer.rightArm).position;
        Vector3 span = officerShoulder - shoulder;
        float shoulderGap = span.magnitude;
        if (shoulderGap > .001f)
        {
            // Intersect both arm-reach spheres. Leave elbow flexion for the
            // pull and for the offset from the officer's wrist into his palm.
            Vector3 axis = span / shoulderGap;
            float near = bride.GripArmLength() * .966f, far = officer.GripArmLength() * .945f;
            float minAlong = Mathf.Min(near, Mathf.Max(-near, shoulderGap - far));
            float maxAlong = Mathf.Min(near, shoulderGap + far);
            float along = Mathf.Clamp(Vector3.Dot(joint - shoulder, axis), minAlong, maxAlong);
            float radial = Mathf.Sqrt(Mathf.Max(0f, Mathf.Min(near * near - along * along,
                far * far - (shoulderGap - along) * (shoulderGap - along))));
            joint = shoulder + axis * along + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(joint - shoulder, axis), radial);
        }
        bride.PoseGripHand(joint);
        officer.PoseGripHand(joint);
    }

    float GripArmLength()
    {
        Transform arm = gripWithLeft ? leftArm : rightArm, elbow = gripWithLeft ? leftElbow : rightElbow;
        return Vector3.Distance(arm.position, elbow.position) + Vector3.Distance(elbow.position, (gripWithLeft ? leftHand : rightHand).position);
    }

    void PoseGripHand(Vector3 grip)
    {
        Transform arm = gripWithLeft ? leftArm : rightArm, elbow = gripWithLeft ? leftElbow : rightElbow, hand = gripWithLeft ? leftHand : rightHand;
        Quaternion restRotation = hand.rotation;
        Vector3 rest = hand.position;
        Vector3 side = Vector3.Cross(Vector3.up, Forward) * (gripWithLeft ? -1f : 1f);
        Vector3 pole = Vector3.down + side * .65f - Forward * .12f;
        Solve(arm, elbow, hand, Vector3.Lerp(rest, grip, partnerGripWeight), pole);
        OrientHand(gripWithLeft, hand.position - elbow.position, Vector3.down - side * .45f);
        if (police)
        {
            Quaternion palm = hand.rotation;
            Vector3 wrist = grip - hand.TransformVector(ClosedPalmCenter(gripWithLeft));
            Solve(arm, elbow, hand, Vector3.Lerp(rest, wrist, partnerGripWeight), pole);
            hand.rotation = palm;
            CurlHand(gripWithLeft, .7f * partnerGripWeight);
        }
        if (partnerGripWeight < 1f) hand.rotation = Quaternion.Slerp(restRotation, hand.rotation, partnerGripWeight);
    }
    public void BeginGuardingWeddingCloth()
    {
        if (!ready || GuardingWeddingCloth) return;
        releasedArmBones = new[] { rightArm, rightElbow, rightHand, leftArm, leftElbow, leftHand };
        releasedArmRotations = new Quaternion[releasedArmBones.Length];
        for (int i = 0; i < releasedArmBones.Length; i++)
            releasedArmRotations[i] = releasedArmBones[i].localRotation;
        releasedAt = Time.time;
        GuardingWeddingCloth = true;
    }

    void PoseReleasedBride(Vector3 right)
    {
        float settle = Mathf.SmoothStep(0f, 1f, (Time.time - releasedAt) / .42f);
        head.rotation = Quaternion.AngleAxis(8f * settle, right) * head.rotation;
        Vector3 shoulders = (leftArm.position + rightArm.position) * .5f;
        // The draped front of her shawl projects beyond the belt. Rest the palm
        // on that outer plane, with the elbow below the near sleeve.
        Vector3 shawl = shoulders + (Forward * .174f + right * .018f - Vector3.up * .17f) * Height;
        ApplyPropGrip(false, shawl, -right + Vector3.up * .18f, -Forward,
            right * .93f + Vector3.down * 1.25f, 0f);
        // Her skirt flares below the hips. Set the entire other hand outside it,
        // fingers down and palm toward the thigh.
        Vector3 skirtSide = leftArm.position + (-right * .096f + Forward * .055f - Vector3.up * .302f) * Height;
        ApplyPropGrip(true, skirtSide, Vector3.down - right * .12f + Forward * .14f,
            right, -right - Forward * .30f, 0f);
        if (settle < 1f)
            for (int i = 0; i < releasedArmBones.Length; i++)
                releasedArmBones[i].localRotation = Quaternion.Slerp(
                    releasedArmRotations[i], releasedArmBones[i].localRotation, settle);
    }

    public void BeginQuestionStep(Vector3 displacement)
    {
        questionLeftAnkle = leftFoot.position;
        questionRightAnkle = rightFoot.position;
        questionStartY = transform.position.y;
        questionStep = displacement;
        weddingStepProgress = 0f;
    }

    public void BeginWeddingFall(Terrain terrain, float groundY)
    {
        if (!ready) return;
        weddingStepProgress = -1f;
        fallTerrain = terrain;
        fallFloorY = groundY;
        fallLeftAnkle = leftFoot.position;
        fallRightAnkle = rightFoot.position;
        fallSettled = false;
    }

    float WeddingFallGround(Vector3 point) => fallTerrain
        ? fallTerrain.SampleHeight(point) + fallTerrain.transform.position.y : fallFloorY;

    void PoseWeddingFall(Vector3 right)
    {
        float t = shoveFallProgress;
        float drop = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.03f, .75f, t));
        float tip = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, .92f, t));
        Vector3 pelvis = hips.position;
        // The wrapped hip and outer thigh reach below the pelvis on this
        // three-quarter landing. Give the garment room while the feet stay planted.
        pelvis.y = Mathf.Lerp(pelvis.y, WeddingFallGround(pelvis) + .193f * Height, drop);
        hips.position = pelvis;
        hips.rotation = Quaternion.AngleAxis(-22f * tip, Forward) * Quaternion.AngleAxis(-79f * tip, right) * hips.rotation;
        head.rotation = Quaternion.AngleAxis(10f * tip, right) * head.rotation;
        float legs = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .9f, t));
        SetFallingFoot(leftThigh, leftCalf, leftFoot, fallLeftAnkle, pelvis + (Forward * .28f - right * .11f) * Height, legs, leftFootRotation);
        SetFallingFoot(rightThigh, rightCalf, rightFoot, fallRightAnkle, pelvis + (Forward * .42f + right * .12f) * Height, legs, rightFootRotation);

        float brace = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.23f, .88f, t));
        Vector3 support = pelvis - (Forward * .17f + right * .24f) * Height;
        support.y = WeddingFallGround(support) + Height * .061f;
        Solve(leftArm, leftElbow, leftHand, Vector3.Lerp(leftHand.position, support, brace), -right - Forward);
        Quaternion free = leftHand.rotation;
        OrientHand(true, -right - Forward * .25f, Vector3.down);
        leftHand.rotation = Quaternion.Slerp(free, leftHand.rotation, brace);
        Vector3 guard = Vector3.Lerp(pelvis, head.position, .62f) + (right * .06f + Vector3.up * .10f) * Height;
        Solve(rightArm, rightElbow, rightHand, Vector3.Lerp(rightHand.position, guard, tip), right + Vector3.up);
        fallSettled = t >= 1f;
    }

    void SetFallingFoot(Transform thigh, Transform calf, Transform foot, Vector3 planted, Vector3 end, float t, Quaternion rotation)
    {
        // The folded right shin rests on its side on the sloping courtyard.
        float shinClearance = foot == rightFoot ? .026f * Height : 0f;
        end.y = WeddingFallGround(end) + ankleClearance + shinClearance;
        Vector3 ankle = Vector3.Lerp(planted, end, t);
        Solve(thigh, calf, foot, ankle, Forward + Vector3.up * t);
        foot.rotation = transform.rotation * rotation;
    }

    void ApplyLeg(Transform thigh, Transform calf, Transform foot, Vector3 ankle, Quaternion rotation, float p)
    {
        Vector3 target = transform.TransformPoint(ankle);
        Quaternion footRotation = transform.rotation * rotation;
        Vector3 kneeDirection = Forward;
        if (pushing && pushWeight > 0f)
        {
            if (foot == leftFoot) target = Vector3.Lerp(target, pushRearAnkle, pushWeight);
            else target += Forward * Height * 0.10f * pushWeight
                + Vector3.up * Height * 0.025f * Mathf.Sin(pushWeight * Mathf.PI);
        }
        ref FootPlant plant = ref (foot == leftFoot ? ref leftPlant : ref rightPlant);
        bool weightBearing = resisting && walking && !frozen && dragDirection.sqrMagnitude > .01f;
        if (!weightBearing) plant = default;
        if (resistanceBlend > 0f && !frozen)
        {
            float cycle = Mathf.Repeat(p / (2f * Mathf.PI), 1f);
            float swing = Mathf.InverseLerp(.60f, 1f, cycle);
            float lift = Mathf.Pow(Mathf.Sin(swing * Mathf.PI), 2f);
            float recovery = RecoveryStepWeight;
            Vector3 travel = resistanceTravel.sqrMagnitude > .01f ? resistanceTravel : Forward;
            Vector3 side = Vector3.Cross(Vector3.up, Forward) * (foot == leftFoot ? -1f : 1f);
            // The pair can travel almost sideways. Keep each foot on its side
            // of the body while the other leg accepts her weight.
            float stride = WalkFootOffset(p) * .115f * strideScale * locomotionWeight;
            float sideTravel = Vector3.Dot(travel, side);
            float sideStep = Mathf.Clamp(sideTravel * stride, -.012f, .050f);
            kneeDirection += side * (.16f * ResistanceWeight);
            target += ((travel - side * sideTravel) * stride
                + side * (.037f + .014f * recovery + sideStep)
                + ((-Forward * .080f + side * .026f) * recovery + Vector3.up * Mathf.Lerp(.060f, .084f, recovery)) * lift)
                * (Height * ResistanceWeight);
            if (weightBearing)
            {
                bool supporting = cycle < .6f;
                if (supporting && !plant.supporting) { plant.point = target; plant.valid = true; }
                if (plant.valid)
                {
                    // Retain the ground contact through the weight shift, then
                    // ease out of it as the toes leave the ground for the next step.
                    Vector3 hold = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(plant.point - target, Vector3.up), Height * .10f);
                    float inward = Vector3.Dot(hold, side);
                    if (inward < -Height * .024f) hold -= side * (inward + Height * .024f);
                    target += hold * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(swing * 2.8f)));
                }
                plant.supporting = supporting;
            }
            footRotation = Quaternion.AngleAxis(-10f * lift * ResistanceWeight, Vector3.Cross(Vector3.up, Forward)) * footRotation;
        }
        else if (locomotionWeight > 0f)
        {
            float cycle = Mathf.Repeat(p / (2f * Mathf.PI), 1f);
            float offset = WalkFootOffset(p) * WalkReach;
            float liftHeight = running ? .082f : .049f;
            float lift = cycle < 0.6f ? 0f : Mathf.Pow(Mathf.Sin((cycle - 0.6f) / 0.4f * Mathf.PI), 2f) * Height * liftHeight;
            Vector3 travel = gripPartner && dragDirection.sqrMagnitude > .01f ? dragDirection : Forward;
            target += (travel * offset + Vector3.up * lift) * locomotionWeight;
            // Keep the loaded foot in place while the root rounds a corner.
            if (!gripPartner && walking && !frozen)
            {
                ref FootPlant support = ref (foot == leftFoot ? ref walkLeftPlant : ref walkRightPlant);
                bool planted = cycle < .6f;
                if (planted && !support.supporting) { support.point = target; support.valid = true; }
                if (support.valid)
                {
                    float hold = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.6f, .75f, cycle));
                    target += Vector3.ClampMagnitude(Vector3.ProjectOnPlane(support.point - target, Vector3.up), Height * .065f) * hold;
                    if (hold <= 0f) support.valid = false;
                }
                support.supporting = planted;
            }
        }
        if (weddingStepProgress >= 0f)
        {
            // One step out of the front row. His right sole stays planted while he speaks.
            target = foot == rightFoot ? questionRightAnkle
                : questionLeftAnkle + questionStep * (1.6f * weddingStepProgress)
                    + Vector3.up * (transform.position.y - questionStartY
                        + Height * .052f * Mathf.Sin(Mathf.PI * weddingStepProgress));
        }
        if (kicking && foot == rightFoot)
        {
            Vector3 rest = target;
            // A low forward kick: keep the knee in the forward plane and let
            // the ankle extend slightly instead of holding a rigid flat boot.
            float extension = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.46f, kickProgress))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, kickProgress)));
            footRotation = Quaternion.AngleAxis(10f * extension, Vector3.Cross(Vector3.up, Forward)) * footRotation;
            Vector3 windup = rest - Forward * Height * 0.015f + Vector3.up * Height * 0.105f;
            Vector3 toeOffset = footRotation * Vector3.Scale(rightToeLocal, foot.lossyScale);
            Vector3 contact = kickContact - toeOffset;
            if (kickProgress < 0.32f) target = Vector3.Lerp(rest, windup, Mathf.SmoothStep(0, 1, kickProgress / 0.32f));
            else if (kickProgress < 0.46f) target = Vector3.Lerp(windup, contact, Mathf.SmoothStep(0, 1, (kickProgress - 0.32f) / 0.14f));
            else
            {
                Vector3 followThrough = contact + (Forward * .035f + Vector3.up * .025f) * Height;
                if (kickProgress < .59f)
                    target = Vector3.Lerp(contact, followThrough, Mathf.SmoothStep(0f, 1f, (kickProgress - .46f) / .13f));
                else
                {
                    float t = Mathf.SmoothStep(0f, 1f, (kickProgress - .59f) / .41f);
                    target = Vector3.Lerp(followThrough, rest, t) + Vector3.up * Height * .035f * Mathf.Sin(Mathf.PI * t);
                }
            }
        }
        if (stumbleWeight > 0f)
        {
            // Two uneven backward recovery steps, with the planted foot opposing
            // root travel and the other foot lifting over the ground.
            float cycle = Mathf.Repeat(stumbleProgress * 2f + (foot == rightFoot ? 0.5f : 0f), 1f);
            float stride = Height * 0.12f;
            float offset = cycle < 0.6f ? Mathf.Lerp(-stride, stride, cycle / 0.6f)
                : Mathf.Lerp(stride, -stride, Mathf.SmoothStep(0, 1, (cycle - 0.6f) / 0.4f));
            float lift = cycle < 0.6f ? 0f : Mathf.Sin((cycle - 0.6f) / 0.4f * Mathf.PI) * Height * 0.075f;
            target += (Forward * offset + Vector3.up * lift) * stumbleWeight;
        }
        if (locomotionWeight > 0f && !kicking && !gripPartner && !resisting && stumbleWeight <= 0f)
        {
            float cycle = Mathf.Repeat(p / (2f * Mathf.PI), 1f);
            float roll = SoleRoll(cycle, .6f) * locomotionWeight;
            target.y += SoleLift(roll, Height);
            footRotation = Quaternion.AngleAxis(roll, Vector3.Cross(Vector3.up, Forward)) * footRotation;
        }
        Solve(thigh, calf, foot, target, kneeDirection);
        foot.rotation = footRotation;
    }

    // Rock over the heel or forefoot instead of rotating a planted sole through the ground.
    internal static float SoleLift(float degrees, float height) =>
        height * (degrees > 0f ? .074f : .034f) * Mathf.Sin(Mathf.Abs(degrees) * Mathf.Deg2Rad);

    internal static float SoleRoll(float cycle, float stance)
    {
        if (cycle >= stance) return Mathf.SmoothStep(12f, -7f, (cycle - stance) / (1f - stance));
        float planted = cycle / stance;
        return Mathf.SmoothStep(-7f, 0f, planted / .23f)
            + Mathf.SmoothStep(0f, 12f, Mathf.InverseLerp(.69f, 1f, planted));
    }
    float RecoveryStepWeight => strugglingInPlace ? 1f : Mathf.Lerp(1f, .32f + .48f * braceWeight, locomotionWeight);
    float StrugglePhase => Time.time * 4.15f + .46f * Mathf.Sin(Time.time * 1.6f);
    float WristPull => frozen ? .5f : Mathf.SmoothStep(0f, 1f, .5f + .5f * Mathf.Sin(StrugglePhase));

    internal static float WalkFootOffset(float p)
    {
        float cycle = Mathf.Repeat(p / (2f * Mathf.PI), 1f);
        if (cycle < 0.6f) return Mathf.Lerp(1f, -1f, cycle / 0.6f);
        float t = (cycle - 0.6f) / 0.4f;
        // Match the stance velocity at toe-off and landing; SmoothStep used
        // zero endpoint velocity and caused a hitch at both boundaries.
        float tangent = -2f * 0.4f / 0.6f;
        return -(2f * t * t * t - 3f * t * t + 1f) + (t * t * t - 2f * t * t + t) * tangent
            + (-2f * t * t * t + 3f * t * t) + (t * t * t - t * t) * tangent;
    }
    public void BeginDepartureWalk(float cycleOffset)
    {
        departureWalk = true;
        smoothLocomotion = true;
        strideScale = 1.22f;
        phase = cycleOffset * Mathf.PI * 2f;
        previousPosition = transform.position;
    }
    public static void Solve(Transform a, Transform b, Transform c, Vector3 target, Vector3 bend)
    {
        if (a == null || b == null || c == null) return;
        float l1 = Vector3.Distance(a.position, b.position), l2 = Vector3.Distance(b.position, c.position);
        Vector3 delta = target - a.position; float raw = delta.magnitude;
        if (raw < 0.0001f) return;
        Vector3 dir = delta / raw; float d = Mathf.Clamp(raw, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
        float x = (l1 * l1 + d * d - l2 * l2) / (2f * d), y = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
        bend = Vector3.ProjectOnPlane(bend, dir).normalized;
        if (bend.sqrMagnitude < 0.01f) bend = Vector3.ProjectOnPlane(Vector3.right, dir).normalized;
        Vector3 elbow = a.position + dir * x + bend * y;
        a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
        Vector3 reachable = a.position + dir * d;
        b.rotation = Quaternion.FromToRotation(c.position - b.position, reachable - b.position) * b.rotation;
    }
    void UpdateBaton()
    {
        if (!police) return;
        if (baton == null && batonVisible)
        {
            baton = GameObject.CreatePrimitive(PrimitiveType.Cylinder); baton.name = "Incident_Baton";
            var collider = baton.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
            batonMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            batonMaterial.color = new Color(0.24f, 0.115f, 0.047f);
            batonMaterial.SetFloat("_Smoothness", 0.18f);
            baton.GetComponent<Renderer>().sharedMaterial = batonMaterial;
            baton.transform.localScale = new Vector3(Height * 0.018f, Height * 0.17f, Height * 0.018f);
            baton.transform.SetParent(transform, true);
        }
        if (baton == null) return;
        baton.SetActive(batonVisible); baton.GetComponent<Renderer>().enabled = batonVisible; if (!batonVisible) return;
        Vector3 side = Vector3.Cross(Vector3.up, Forward) * (batonInLeftHand ? -1f : 1f);
        Vector3 direction = strike ? Vector3.Slerp(Vector3.up, Forward, Mathf.SmoothStep(0, 1, (strikeProgress - 0.42f) / 0.30f)) : (Vector3.down + Forward * 0.25f + side * 0.55f).normalized;
        if (departureWalk && !strike)
            direction = (Vector3.down + side * .22f + Forward * (-.18f - WalkFootOffset(phase + (batonInLeftHand ? 0f : Mathf.PI)) * .16f * locomotionWeight)).normalized;
        if (pointTarget != null)
        {
            Vector3 chest = pointTarget.position + Vector3.up * (.71f * Height);
            direction = Vector3.Slerp(direction, (chest - rightHand.position).normalized, pointProgress);
        }
        Transform batonHand = batonInLeftHand ? leftHand : rightHand;
        // The wrist pivot is behind the palm. Put the handle through the palm,
        // orient the knuckles to it, then close the fingers around the wood.
        Transform elbow = batonInLeftHand ? leftElbow : rightElbow;
        Vector3 forearm = (batonHand.position - elbow.position).normalized;
        Vector3 fingers = Vector3.ProjectOnPlane(forearm, direction).normalized;
        if (fingers.sqrMagnitude < 0.01f) fingers = Forward;
        // Choose the wrist direction nearest the forearm. The old fixed cross
        // product turned the hanging fist back toward the elbow, especially
        // with the baton in the left hand. Limit wrist deviation and let the
        // baton angle follow the resulting grip.
        fingers = Vector3.RotateTowards(forearm, fingers, (pointTarget != null ? 35f : 50f) * Mathf.Deg2Rad, 0f).normalized;
        if (pointTarget)
            fingers = Vector3.ProjectOnPlane(Vector3.Lerp(fingers, side - Vector3.up * .55f, pointProgress), direction).normalized;
        else
            direction = Vector3.ProjectOnPlane(direction, fingers).normalized;
        OrientHand(batonInLeftHand, fingers, Vector3.Cross(fingers, direction) * (batonInLeftHand ? -1f : 1f));
        CurlHand(batonInLeftHand, 1f);
        Vector3 palm = batonHand.TransformPoint(ClosedPalmCenter(batonInLeftHand));
        baton.transform.SetPositionAndRotation(palm + direction * Height * 0.13f, Quaternion.FromToRotation(Vector3.up, direction));
    }
    // Use the calibrated palm for contact with props or the surface of clothing.
    public bool ApplyPropGrip(bool left, Vector3 palmPoint, Vector3 fingers,
        Vector3 palmNormal, Vector3 elbowPole, float closure = 1f)
    {
        if (!ready) return false;
        Transform upper = left ? leftArm : rightArm, elbow = left ? leftElbow : rightElbow, hand = left ? leftHand : rightHand;
        if (!upper || !elbow || !hand) return false;
        OrientHand(left, fingers, palmNormal);
        Quaternion desiredRotation = hand.rotation;
        Vector3 palm = police ? ClosedPalmCenter(left) : PalmCenterLocal(left);
        // Move the wrist so the calibrated palm (rather than the wrist pivot) meets the prop.
        Solve(upper, elbow, hand, palmPoint - hand.TransformVector(palm), elbowPole);
        hand.rotation = desiredRotation;
        if (closure > 0f) CurlHand(left, Mathf.Clamp01(closure));
        foreach (var grip in gripMeshes)
            if (grip.renderer) grip.renderer.SetBlendShapeWeight(left ? grip.left : grip.right, Mathf.Clamp01(closure) * 100f);
        return true;
    }
    public Vector3 PropPalmPosition(bool left)
    {
        Transform hand = left ? leftHand : rightHand;
        if (!hand) return transform.position;
        return hand.TransformPoint(police ? ClosedPalmCenter(left) : PalmCenterLocal(left));
    }
    void OnDestroy()
    {
        if (baton != null) Destroy(baton); if (batonMaterial != null) Destroy(batonMaterial);
        foreach (var mesh in gripMeshes)
        {
            if (mesh.renderer != null && mesh.renderer.sharedMesh == mesh.posed) mesh.renderer.sharedMesh = mesh.original;
            if (!mesh.shared && mesh.posed != null) Destroy(mesh.posed);
        }
    }
}
