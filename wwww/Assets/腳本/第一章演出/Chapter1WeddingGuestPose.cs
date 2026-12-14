using System.Collections;
using UnityEngine;

// Layer the invitation and the cup hand over the wedding idle and the later crowd reaction.
[DefaultExecutionOrder(5100)]
public sealed class Chapter1WeddingGuestPose : MonoBehaviour
{
    public Transform Head { get; private set; }
    public float Height { get; private set; }
    public Transform Cup { get; private set; }
    public bool CanHoldCup => Head && rightArm && rightElbow && rightHand;
    public Vector3 Forward => transform.TransformDirection(localForward);
    public Vector3 Right => Vector3.Cross(Vector3.up, Forward);
    // The cup mesh has a bottom-centre pivot. These are the bottom and height of
    // the cylinder used to pose the elder's fingers, in his right palm's frame.
    private static readonly Vector3 CupBottomInPalm = new Vector3(-.055f, .03323828f, .052f);
    private const float CupHeightInPalm = .110f;
    private SkinnedMeshRenderer cupSkin;
    private Chapter1WeddingCrowdDetail cupDetail;
    private Quaternion cupPalmFrame;
    private int cupShape;
    private float cupReach, toastStart;
    private bool receivingToast;
    internal bool ShowingBridalToast => receivingToast && (!Cup || Time.time - toastStart < 3f);
    private Vector3 openPalmAtStart;
    private Vector3 ToastPalm
    {
        get
        {
            float lift = Cup ? Mathf.SmoothStep(0f, 1f, (Time.time - toastStart) / .68f) : 0f;
            return rightArm.position + Height * (hostRig.Forward * (.23f - .074f * lift)
                + Right * .026f + Vector3.up * (-.159f + .075f * lift));
        }
    }
    private Vector3 ToastCupOffset => (Right * .26f + Vector3.up * .47f) * HeldCupHeight;
    private Vector3 CupWrist => rightArm.position + (Forward * .128f + Right * .042f - Vector3.up * .146f) * Height;
    private Quaternion CupWristRotation => Quaternion.LookRotation(Forward, -Right) * Quaternion.Inverse(cupPalmFrame);
    public float HeldCupHeight => cupSkin ? rightHand.TransformVector(cupPalmFrame * Vector3.right * CupHeightInPalm).magnitude : Height * .095f;
    public Vector3 CupGrip => receivingToast ? ToastPalm - ToastCupOffset : cupSkin ? CupWrist + CupWristRotation * (Quaternion.Inverse(rightHand.rotation)
        * rightHand.TransformVector(cupPalmFrame * CupBottomInPalm))
        : rightArm.position + (Forward * .15f + Right * .035f - Vector3.up * .17f) * Height;
    private Transform leftArm, leftElbow, leftHand, rightArm, rightElbow, rightHand;
    private Vector3 localForward = Vector3.forward;
    private float waveStart = float.NegativeInfinity;
    private FootStep leadingFoot, trailingFoot;
    private Vector3 stepDelta;
    private float stepPhase;
    private Chapter1PerformanceController wedding;
    private FootStep leftPace, rightPace;
    private Vector3 home, visit, paceStart, paceDelta, watchDirection;
    private bool returning, pacing, leadRight;
    private float wait, paceTime, paceDuration, pauseLength, paceSpeed;
    public bool HasWeddingWalk => wedding;
    private Chapter1IncidentRig hostRig;
    private bool atFeast;
    private Vector3? servingMark;
    private bool wearsWeddingShawl;
    private Vector3 feastFacing;

    private void Awake()
    {
        Animator animator = GetComponentInChildren<Animator>();
        Head = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Head, "Head");
        Transform foot = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftFoot, "L_Foot", "LeftFoot");
        leftArm = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftUpperArm, "L_Upperarm", "LeftArm");
        leftElbow = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftLowerArm, "L_Forearm", "LeftForeArm");
        leftHand = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftHand, "L_Hand", "LeftHand");
        rightArm = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightUpperArm, "R_Upperarm", "RightArm");
        rightElbow = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightLowerArm, "R_Forearm", "RightForeArm");
        rightHand = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightHand, "R_Hand", "RightHand");
        Height = Head && foot ? Mathf.Max(.5f, (Head.position.y - foot.position.y) * 1.09f) : 1.7f;
    }

    public void Face(Vector3 direction)
    {
        direction = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
        if (direction.sqrMagnitude > .5f) localForward = transform.InverseTransformDirection(direction);
    }

    public void BeginWeddingWalk(Chapter1PerformanceController owner, Vector3 offset, Vector3 facing,
        Vector3 watching, int slot)
    {
        wedding = owner;
        home = transform.position;
        visit = home + offset;
        watchDirection = watching.normalized;
        Face(facing);
        wait = .23f + (slot * .53f) % 1.8f;
        paceSpeed = Mathf.Lerp(.64f, .77f, Mathf.Repeat(slot * .618f, 1f));
        pauseLength = 1.6f + (slot * .41f) % 1.7f;
        var animator = GetComponentInChildren<Animator>();
        leftPace = new FootStep(animator, false);
        rightPace = new FootStep(animator, true);
    }

    public void StandByFeast(Transform place, Vector3 facing, bool wearsShawl = false)
    {
        if (!wedding || !place) return;
        hostRig = GetComponent<Chapter1IncidentRig>();
        if (!hostRig) hostRig = gameObject.AddComponent<Chapter1IncidentRig>();
        hostRig.Initialize(GetComponentInChildren<Animator>(), false, useBindFootHeading: true);
        hostRig.smoothLocomotion = true;
        hostRig.strideScale = 1.08f;
        wearsWeddingShawl = wearsShawl;
        feastFacing = facing.normalized;
        // Leave room in front of the table for the guest offering her the cup.
        visit = place.position - feastFacing * ((wearsShawl ? .56f : .43f) * Height);
        Face(hostRig.Forward);
        wedding.GroundWeddingHost(hostRig);
    }

    // A guest may approach the bride from the groom's end of the table.
    // Let him use his normal walk to clear the space between that guest and the cup.
    internal bool MakeRoomForToast(Vector3 viewer, Vector3 bride)
    {
        if (!hostRig || servingMark.HasValue) return servingMark.HasValue;
        Vector3 sight = Vector3.ProjectOnPlane(bride - viewer, Vector3.up);
        float length = sight.magnitude;
        if (length < .01f) return false;
        sight /= length;
        Vector3 offset = Vector3.ProjectOnPlane(transform.position - viewer, Vector3.up);
        float along = Vector3.Dot(offset, sight);
        Vector3 side = Vector3.Cross(Vector3.up, sight);
        float across = Vector3.Dot(offset, side);
        float clearance = Height * .54f;
        if (along < -Height * .1f || along > length + Height * .12f || Mathf.Abs(across) >= clearance) return false;
        side *= across < 0f ? -1f : 1f;
        Vector3 step = side * (clearance - Mathf.Abs(across));
        // Walk along the table or towards its open side, keeping the player's standing space free.
        if (Vector3.Dot(step, feastFacing) > Height * .14f)
            step = -side * (clearance + Mathf.Abs(across));
        if (along > 0f) step += sight * Mathf.Min(.24f * Height, Mathf.Max(0f, length - along));
        // The hosts walk by script, outside CharacterController collision.
        // Keep the sidestep on the same side of the table as their marks.
        Vector3 mark = transform.position + step;
        mark -= feastFacing * Mathf.Max(0f, Vector3.Dot(mark - visit, feastFacing));
        servingMark = mark;
        atFeast = false;
        return true;
    }

    internal void EndToastVisit()
    {
        if (!servingMark.HasValue) return;
        servingMark = null;
        atFeast = false;
    }

    private void Update()
    {
        if (!wedding) return;
        if (wedding.IsPoliceSequenceStarted)
        {
            pacing = false;
            wedding = null;
            return;
        }
        if (hostRig) hostRig.walking = false;
        if (Cup || leadingFoot != null || wedding.HoldWeddingWalk(transform))
        {
            pacing = false;
            return;
        }
        float dt = Time.deltaTime;
        if (hostRig)
        {
            if (atFeast) return;
            Vector3 toFeast = Vector3.ProjectOnPlane((servingMark ?? visit) - transform.position, Vector3.up);
            if (toFeast.magnitude < .02f)
            {
                atFeast = TurnTowards(feastFacing, dt);
                return;
            }
            if (!TurnTowards(toFeast.normalized, dt)) return;
            Vector3 step = Vector3.ClampMagnitude(toFeast, .52f * Height * dt);
            if (wedding.GuestWouldApproachPlayer(transform.position, transform.position + step, Height)) return;
            transform.position += step;
            wedding.GroundWeddingHost(hostRig);
            hostRig.walking = true;
            return;
        }
        Vector3 remaining = Vector3.ProjectOnPlane((returning ? home : visit) - transform.position, Vector3.up);
        if (!pacing)
        {
            wait -= dt;
            Vector3 look = wait > .8f ? watchDirection : remaining.normalized;
            bool facingPath = TurnTowards(look, dt);
            if (wait > 0f || !facingPath || remaining.sqrMagnitude < .001f) return;
            paceStart = transform.position;
            paceDelta = Vector3.ClampMagnitude(remaining, Height * .64f);
            paceDuration = Mathf.Max(.48f, paceDelta.magnitude / (Height * paceSpeed));
            leadRight = !leadRight;
            leftPace.Capture();
            rightPace.Capture();
            paceTime = 0f;
            pacing = true;
        }
        paceTime = Mathf.Min(1f, paceTime + dt / paceDuration);
        Vector3 next = paceStart + paceDelta * Mathf.SmoothStep(0f, 1f, paceTime);
        float transfer = Mathf.Sin(paceTime * 2f * Mathf.PI) * Mathf.Sin(paceTime * Mathf.PI);
        next += Right * ((leadRight ? -.014f : .014f) * Height * transfer);
        next.y = transform.position.y;
        if (wedding.GuestWouldApproachPlayer(transform.position, next, Height))
        {
            pacing = false;
            wait = .38f;
            return;
        }
        transform.position = next;
        if (paceTime < 1f) return;
        pacing = false;
        if (Vector3.ProjectOnPlane((returning ? home : visit) - next, Vector3.up).sqrMagnitude < .001f)
        {
            returning = !returning;
            wait = pauseLength;
        }
    }

    private bool TurnTowards(Vector3 direction, float dt)
    {
        if (direction.sqrMagnitude < .1f) return true;
        float angle = Vector3.SignedAngle(Forward, direction, Vector3.up);
        float turn = Mathf.Clamp(angle, -168f * dt, 168f * dt);
        transform.Rotate(Vector3.up, turn, Space.World);
        return Mathf.Abs(angle - turn) < 3f;
    }

    public void Beckon(float secondsIntoWave = 0f) => waveStart = Time.time - secondsIntoWave;
    public void BeginCupReception()
    {
        receivingToast = wearsWeddingShawl && hostRig;
        if (receivingToast)
            openPalmAtStart = transform.InverseTransformVector(hostRig.PropPalmPosition(false) - rightArm.position);
        else if (TryGetComponent(out cupDetail))
            cupSkin = cupDetail.BeginCupGrip(rightHand, out cupPalmFrame, out cupShape);
        ReachForCup(0f);
    }

    public void ReachForCup(float progress)
    {
        cupReach = progress;
        if (cupSkin) cupSkin.SetBlendShapeWeight(cupShape, Mathf.SmoothStep(0f, 100f, Mathf.InverseLerp(.67f, 1f, progress)));
    }

    public void AcceptCup(Transform cup)
    {
        if (receivingToast)
        {
            if (cup)
            {
                toastStart = Time.time;
                cup.SetParent(rightHand, true);
            }
            else
            {
                if (Cup) Cup.SetParent(null, true);
                receivingToast = false;
            }
        }
        Cup = cup;
        ReachForCup(cup ? 1f : 0f);
        if (!cup && cupSkin)
        {
            cupSkin = null;
            cupDetail.EndCupGrip();
        }
    }
    public void FinishInvitation()
    {
        waveStart = float.NegativeInfinity;
        leadingFoot = trailingFoot = null;
        if (!Cup && cupSkin) AcceptCup(null);
    }

    public IEnumerator StepAside(Vector3 delta)
    {
        var animator = GetComponentInChildren<Animator>();
        bool rightLeads = Vector3.Dot(delta, Right) > 0f;
        leadingFoot = new FootStep(animator, rightLeads);
        trailingFoot = new FootStep(animator, !rightLeads);
        stepDelta = delta;
        Vector3 start = transform.position;
        for (float elapsed = 0f; elapsed < .95f; elapsed += Time.deltaTime)
        {
            stepPhase = elapsed / .95f;
            Vector3 position = start + delta * Mathf.SmoothStep(0f, 1f, stepPhase);
            position.y = transform.position.y;
            transform.position = position;
            yield return null;
        }
        transform.position = new Vector3(start.x + delta.x, transform.position.y, start.z + delta.z);
        leadingFoot = trailingFoot = null;
    }

    private sealed class FootStep
    {
        private readonly Transform thigh, shin, foot;
        private Vector3 start;
        private Quaternion footRotation;

        public FootStep(Animator animator, bool right)
        {
            thigh = Chapter1WeddingRigBones.Resolve(animator, right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg,
                right ? "R_Thigh" : "L_Thigh");
            shin = Chapter1WeddingRigBones.Resolve(animator, right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg,
                right ? "R_Calf" : "L_Calf");
            foot = Chapter1WeddingRigBones.Resolve(animator, right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot,
                right ? "R_Foot" : "L_Foot");
            Capture();
        }

        public void Capture()
        {
            if (foot) { start = foot.position; footRotation = foot.rotation; }
        }

        public void Place(Vector3 delta, float phase, Vector3 forward, float liftRatio = .27f, float walkingHeight = 0f)
        {
            if (!foot) return;
            float t = Mathf.Clamp01(phase);
            float swing = Mathf.Sin(Mathf.PI * t);
            float roll = walkingHeight > 0f ? 12f * Mathf.Sin(2f * Mathf.PI * t) * swing : 0f;
            float lift = swing * delta.magnitude * liftRatio + Chapter1IncidentRig.SoleLift(roll, walkingHeight);
            Vector3 point = start + delta * Mathf.SmoothStep(0f, 1f, t) + Vector3.up * lift;
            Chapter1IncidentRig.Solve(thigh, shin, foot, point, forward);
            foot.rotation = Quaternion.AngleAxis(roll, Vector3.Cross(Vector3.up, forward)) * footRotation;
        }
    }

    private void LateUpdate()
    {
        if (pacing)
        {
            float leading = Mathf.InverseLerp(.03f, .49f, paceTime);
            float trailing = Mathf.InverseLerp(.51f, .97f, paceTime);
            leftPace.Place(paceDelta, leadRight ? trailing : leading, Forward, .105f, Height);
            rightPace.Place(paceDelta, leadRight ? leading : trailing, Forward, .105f, Height);
            float swing = Mathf.Sin(2f * Mathf.PI * paceTime) * (leadRight ? 1f : -1f);
            float weight = Mathf.Sin(Mathf.PI * paceTime);
            SwingWalkingArm(leftArm, leftElbow, leftHand, -Right, swing, weight);
            SwingWalkingArm(rightArm, rightElbow, rightHand, Right, -swing, weight);
        }
        if (leadingFoot != null)
        {
            leadingFoot.Place(stepDelta, stepPhase / .55f, Forward);
            trailingFoot.Place(stepDelta, (stepPhase - .45f) / .55f, Forward);
        }
        Vector3 side = Right;
        float phase = (Time.time - waveStart) / 2.1f;
        if (wearsWeddingShawl && wedding && !wedding.IsPoliceSequenceStarted)
        {
            PoseBrideAtFeast(phase);
        }
        else if (leftHand && phase >= 0f && phase < 1f)
        {
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(phase * 5f, (1f - phase) * 4f));
            float sweep = Mathf.Sin(phase * Mathf.PI * 5f);
            Vector3 palm = leftArm.position + (Forward * (.105f - .035f * sweep) - side * (.085f + .035f * sweep)
                + Vector3.up * .12f) * Height;
            Chapter1IncidentRig.Solve(leftArm, leftElbow, leftHand,
                Vector3.Lerp(leftHand.position, palm, weight), -side - Vector3.up * .3f);
        }
        if (receivingToast)
        {
            float reach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(cupReach / .84f));
            Vector3 palm = Vector3.Lerp(rightArm.position + transform.TransformVector(openPalmAtStart), ToastPalm, reach);
            hostRig.ApplyPropGrip(false, palm, hostRig.Forward - side * .24f, -side,
                side * .70f - Vector3.up, Mathf.SmoothStep(0f, .82f, Mathf.InverseLerp(.70f, 1f, cupReach)));
            if (Cup) Cup.SetPositionAndRotation(hostRig.PropPalmPosition(false) - ToastCupOffset,
                Quaternion.LookRotation(hostRig.Forward, Vector3.up));
            return;
        }
        if (cupSkin && cupReach > 0f)
        {
            float reach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(cupReach / .78f));
            Quaternion wrist = Quaternion.Slerp(rightHand.rotation, CupWristRotation, reach);
            Chapter1IncidentRig.Solve(rightArm, rightElbow, rightHand,
                Vector3.Lerp(rightHand.position, CupWrist, reach), side - Vector3.up);
            rightHand.rotation = wrist;
            if (Cup) Cup.SetPositionAndRotation(rightHand.TransformPoint(cupPalmFrame * CupBottomInPalm),
                Quaternion.LookRotation(Forward, Vector3.up));
            return;
        }
        if (!Cup || !rightHand) return;
        Vector3 palmOffset = (-Forward * .026f + side * .024f + Vector3.up * .040f) * Height;
        Chapter1IncidentRig.Solve(rightArm, rightElbow, rightHand, CupGrip + palmOffset, side - Vector3.up);
        Cup.SetPositionAndRotation(rightHand.position - palmOffset, Quaternion.LookRotation(Forward, Vector3.up));
    }

    private void PoseBrideAtFeast(float phase)
    {
        if (!leftHand || !rightHand || !hostRig) return;
        Vector3 across = Vector3.ProjectOnPlane(rightArm.position - leftArm.position, Vector3.up).normalized;
        Vector3 forward = hostRig.Forward;
        float swing = hostRig.walking ? Vector3.Dot(leftHand.position - leftArm.position, forward) / Height : 0f;
        swing = Mathf.Clamp(swing, -.065f, .065f);
        Vector3 rest = leftArm.position + (-across * .076f + forward * (.065f + swing) - Vector3.up * .355f) * Height;
        Vector3 fingers = (Vector3.down - across * .10f + forward * .13f).normalized;
        Vector3 palmNormal = across;
        Vector3 elbowPole = -across * .38f - forward * .75f;
        if (phase >= 0f && phase < 1f)
        {
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(phase * 5f, (1f - phase) * 4f));
            float sweep = Mathf.Sin(phase * Mathf.PI * 5f);
            Vector3 raised = leftArm.position + (-across * (.13f + .024f * sweep) + forward * .13f + Vector3.up * .14f) * Height;
            rest = Vector3.Lerp(rest, raised, weight);
            // Rotate the fingers through the outside of the elbow as the palm turns to the guest.
            fingers = Quaternion.AngleAxis((160f + 12f * sweep) * weight, -forward) * fingers;
            palmNormal = Vector3.Slerp(across, forward, weight);
            elbowPole = Vector3.Lerp(elbowPole, -across - Vector3.up * .55f, weight);
        }
        hostRig.ApplyPropGrip(true, rest, fingers, palmNormal, elbowPole, 0f);
        if (receivingToast) return;
        Vector3 rightRest = rightArm.position + (across * .075f + forward * (.068f - swing) - Vector3.up * .355f) * Height;
        hostRig.ApplyPropGrip(false, rightRest, Vector3.down + forward * .14f, -across, across * .38f - forward * .75f, 0f);
    }

    private void SwingWalkingArm(Transform arm, Transform elbow, Transform hand, Vector3 outside, float swing, float weight)
    {
        if (!arm || !elbow || !hand) return;
        float length = Vector3.Distance(arm.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);
        Vector3 rest = arm.position + (Vector3.down * .90f + outside * .11f + Forward * (.11f + .16f * swing)) * length;
        Chapter1IncidentRig.Solve(arm, elbow, hand, Vector3.Lerp(hand.position, rest, weight), outside * .38f - Forward);
    }
}
