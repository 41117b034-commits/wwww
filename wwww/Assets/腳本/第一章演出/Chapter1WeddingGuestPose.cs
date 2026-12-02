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
    public Vector3 CupGrip => rightArm.position + (Forward * .15f + Right * .035f - Vector3.up * .17f) * Height;
    private Transform leftArm, leftElbow, leftHand, rightArm, rightElbow, rightHand;
    private Vector3 localForward = Vector3.forward;
    private float waveStart = float.NegativeInfinity;
    private float bowStart = float.NegativeInfinity;
    private float lower;
    private Vector3 restingPoint;
    private Vector3 cupBeforeLowering;
    private Transform hips;
    private FootStep plantedLeft, plantedRight;
    private Chapter1IncidentRig reactionRig;
    private FootStep leadingFoot, trailingFoot;
    private Vector3 stepDelta;
    private float stepPhase;
    private Chapter1PerformanceController wedding;
    private FootStep leftPace, rightPace;
    private Vector3 home, visit, paceStart, paceDelta, watchDirection;
    private bool returning, pacing, leadRight;
    private float wait, paceTime, paceDuration, pauseLength;
    public bool HasWeddingWalk => wedding;
    private Transform tableware;
    private Vector3 tableRest, tableFacing, tableHipsRest;
    private bool usesBothHands, atTable, feetAtTable;
    private float tableRadius, servingTime;
    private const float ServingSeconds = 3.4f;
    private TableHand tableLeft, tableRight;
    public bool HandlingTableware => atTable && servingTime > 0f && servingTime < ServingSeconds;

    private void Awake()
    {
        Animator animator = GetComponentInChildren<Animator>();
        Head = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Head, "Head");
        hips = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Hips, "Hips", "Pelvis");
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
        pauseLength = 1.6f + (slot * .41f) % 1.7f;
        var animator = GetComponentInChildren<Animator>();
        leftPace = new FootStep(animator, false);
        rightPace = new FootStep(animator, true);
    }

    public void VisitFeast(Transform dish, Vector3 facing, bool bothHands)
    {
        if (!wedding || !CanHoldCup || !leftHand || !hips) return;
        tableware = dish;
        tableRest = dish.position;
        tableFacing = facing;
        usesBothHands = bothHands;
        // The bowl is wider than it is tall; the narrow cup is taller than its diameter.
        Bounds bounds = dish.GetComponent<MeshFilter>().sharedMesh.bounds;
        Vector3 size = Vector3.Scale(bounds.size, dish.lossyScale);
        size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        tableRadius = .5f * (bothHands ? Mathf.Max(size.x, size.y, size.z) : Mathf.Min(size.x, size.y, size.z));
        Vector3 right = Vector3.Cross(Vector3.up, facing);
        visit = tableRest - facing * (.30f * Height) - right * (bothHands ? 0f : .095f * Height);
        var skins = GetComponentsInChildren<SkinnedMeshRenderer>();
        var detail = GetComponent<Chapter1WeddingCrowdDetail>();
        tableLeft = new TableHand(leftArm, leftElbow, leftHand, Forward, true, Height, skins, detail);
        tableRight = new TableHand(rightArm, rightElbow, rightHand, Forward, false, Height, skins, detail);
    }

    private void Update()
    {
        if (!wedding) return;
        if (wedding.IsPoliceSequenceStarted)
        {
            if (tableware) tableware.position = tableRest;
            atTable = false;
            wedding = null;
            pacing = false;
            return;
        }
        if (Cup || leadingFoot != null || wedding.HoldWeddingWalk(transform))
        {
            pacing = false;
            // Finish lowering a held vessel before turning to accept the player's gift.
            if (HandlingTableware)
                servingTime = Mathf.Min(ServingSeconds, Mathf.Max(servingTime, ServingSeconds - servingTime, 2.05f)
                    + Time.deltaTime * 2.5f);
            return;
        }
        float dt = Time.deltaTime;
        if (atTable)
        {
            if (servingTime < ServingSeconds && TurnTowards(tableFacing, dt))
                servingTime = Mathf.Min(ServingSeconds, servingTime + dt);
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
            paceDelta = Vector3.ClampMagnitude(remaining, Height * (tableware ? .44f : .64f));
            paceDuration = Mathf.Max(.48f, paceDelta.magnitude / (Height * .72f));
            leadRight = !leadRight;
            leftPace.Capture();
            rightPace.Capture();
            paceTime = 0f;
            pacing = true;
        }
        paceTime = Mathf.Min(1f, paceTime + dt / paceDuration);
        Vector3 next = paceStart + paceDelta * Mathf.SmoothStep(0f, 1f, paceTime);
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
            if (tableware)
            {
                atTable = true;
                tableHipsRest = hips.localPosition;
                return;
            }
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

    private void PoseAtTable()
    {
        float phase = Mathf.Min(servingTime, ServingSeconds - servingTime);
        float reach = Mathf.SmoothStep(0f, 1f, phase / .65f);
        float lift = Mathf.SmoothStep(0f, 1f, (phase - .65f) / .7f);
        if (!feetAtTable)
        {
            leftPace.Capture();
            rightPace.Capture();
            feetAtTable = true;
        }
        // Bend at the knees to meet the rim, then rise as the vessel comes towards the chest.
        hips.position = hips.parent.TransformPoint(tableHipsRest)
            + (tableFacing * .068f - Vector3.up * .135f) * (Height * reach * (1f - .78f * lift));
        leftPace.Place(Vector3.zero, 0f, tableFacing);
        rightPace.Place(Vector3.zero, 0f, tableFacing);
        Vector3 center = tableRest + (Vector3.up * .20f - tableFacing * .105f) * (Height * lift);
        tableware.position = center;
        Vector3 right = Vector3.Cross(Vector3.up, tableFacing);
        tableRight.Place(center + right * (.94f * tableRadius), tableFacing, right, reach);
        if (usesBothHands)
            tableLeft.Place(center - right * (.94f * tableRadius), tableFacing, -right, reach);
    }

    private sealed class TableHand
    {
        private readonly Transform arm, elbow, hand;
        private readonly Quaternion localFrame;
        private readonly Vector3 localContact;

        public TableHand(Transform arm, Transform elbow, Transform hand, Vector3 forward, bool left,
            float height, SkinnedMeshRenderer[] skins, Chapter1WeddingCrowdDetail detail)
        {
            this.arm = arm;
            this.elbow = elbow;
            this.hand = hand;
            foreach (var skin in skins)
            {
                if (!skin.sharedMesh) continue;
                int index = System.Array.IndexOf(skin.bones, hand);
                string meshName = detail ? detail.SourceName(skin) : skin.sharedMesh.name;
                if (!Chapter1DanceHandShape.TryGet(meshName, index, out var shape)) continue;
                localFrame = shape.frame;
                localContact = shape.relaxedContact;
                return;
            }
            Vector3 fingers = (hand.position - elbow.position).normalized;
            Vector3 normal = Vector3.Cross(fingers, forward) * (left ? -1f : 1f);
            localFrame = Quaternion.Inverse(hand.rotation) * Quaternion.LookRotation(fingers, normal);
            localContact = hand.InverseTransformPoint(hand.position + fingers * (.042f * height));
        }

        public void Place(Vector3 contact, Vector3 forward, Vector3 outside, float weight)
        {
            Vector3 fingers = (forward - outside * .28f + Vector3.up * .12f).normalized;
            Quaternion grip = Quaternion.LookRotation(fingers, -outside) * Quaternion.Inverse(localFrame);
            Quaternion rotation = Quaternion.Slerp(hand.rotation, grip, weight);
            Vector3 offset = rotation * Quaternion.Inverse(hand.rotation) * hand.TransformVector(localContact);
            Chapter1IncidentRig.Solve(arm, elbow, hand, Vector3.Lerp(hand.position, contact - offset, weight),
                outside * .65f - Vector3.up);
            hand.rotation = rotation;
        }
    }

    public void Beckon(float secondsIntoWave = 0f) => waveStart = Time.time - secondsIntoWave;
    public void Welcome(float secondsIntoBow = 0f) => bowStart = Time.time - secondsIntoBow;
    public void AcceptCup(Transform cup) => Cup = cup;
    public void FinishInvitation()
    {
        waveStart = float.NegativeInfinity;
        bowStart = float.NegativeInfinity;
        leadingFoot = trailingFoot = null;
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

        public void Place(Vector3 delta, float phase, Vector3 forward, float liftRatio = .27f)
        {
            if (!foot) return;
            float t = Mathf.Clamp01(phase);
            Vector3 point = start + delta * Mathf.SmoothStep(0f, 1f, t) + Vector3.up * (Mathf.Sin(Mathf.PI * t) * delta.magnitude * liftRatio);
            Chapter1IncidentRig.Solve(thigh, shin, foot, point, forward);
            foot.rotation = footRotation;
        }
    }

    public IEnumerator RestCupOn(Vector3 surface)
    {
        var animator = GetComponentInChildren<Animator>();
        plantedLeft = new FootStep(animator, false);
        plantedRight = new FootStep(animator, true);
        reactionRig = GetComponent<Chapter1IncidentRig>();
        cupBeforeLowering = Cup.position;
        restingPoint = surface;
        for (float t = 0f; t < 1.05f; t += Time.deltaTime)
        {
            lower = Mathf.SmoothStep(0f, 1f, t / 1.05f);
            yield return null;
        }
        lower = 1f;
        yield return null;
        if (Cup) Cup.position = surface;
        Cup = null;
        for (float t = 0f; t < .48f; t += Time.deltaTime)
        {
            lower = 1f - Mathf.SmoothStep(0f, 1f, t / .48f);
            yield return null;
        }
        lower = 0f;
        plantedLeft = plantedRight = null;
        reactionRig = null;
    }

    private void LateUpdate()
    {
        if (HandlingTableware) PoseAtTable();
        if (pacing)
        {
            leftPace.Place(paceDelta, (paceTime - (leadRight ? .45f : 0f)) / .55f, Forward, .115f);
            rightPace.Place(paceDelta, (paceTime - (leadRight ? 0f : .45f)) / .55f, Forward, .115f);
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
        float bow = (Time.time - bowStart) / 2.5f;
        if (bow >= 0f && bow < 1f && Head && leftArm && leftElbow && leftHand && rightArm && rightElbow && rightHand)
        {
            // Acknowledge the guest with a nod. The right hand rests by the sash
            // and the left hangs beside the skirt, each below its own shoulder.
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(bow * 4f, (1f - bow) * 3.5f));
            Vector3 across = Vector3.ProjectOnPlane(rightArm.position - leftArm.position, Vector3.up).normalized;
            Vector3 leftRest = leftArm.position + (Forward * .055f - across * .025f - Vector3.up * .29f) * Height;
            Vector3 rightRest = rightArm.position + (Forward * .125f - across * .03f - Vector3.up * .205f) * Height;
            Chapter1IncidentRig.Solve(leftArm, leftElbow, leftHand,
                Vector3.Lerp(leftHand.position, leftRest, weight), -across - Forward * .35f);
            Chapter1IncidentRig.Solve(rightArm, rightElbow, rightHand,
                Vector3.Lerp(rightHand.position, rightRest, weight), across - Vector3.up);
            Head.rotation = Quaternion.AngleAxis(7f * weight, across) * Head.rotation;
        }
        float phase = (Time.time - waveStart) / 2.1f;
        if (leftHand && phase >= 0f && phase < 1f)
        {
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(phase * 5f, (1f - phase) * 4f));
            float sweep = Mathf.Sin(phase * Mathf.PI * 5f);
            Vector3 palm = leftArm.position + (Forward * (.105f - .035f * sweep) - side * (.085f + .035f * sweep)
                + Vector3.up * .12f) * Height;
            Chapter1IncidentRig.Solve(leftArm, leftElbow, leftHand,
                Vector3.Lerp(leftHand.position, palm, weight), -side - Vector3.up * .3f);
        }
        bool settingDown = plantedLeft != null;
        if ((!Cup && !settingDown) || !rightHand) return;
        if (settingDown && hips)
        {
            // Bend through the knees to reach the wood, keeping both soles planted.
            hips.position -= Vector3.up * (.082f * Height * lower);
            plantedLeft.Place(Vector3.zero, 0f, Forward);
            plantedRight.Place(Vector3.zero, 0f, Forward);
        }
        // Cup origin is its base. Keep the open rim upright, with the palm beside it.
        Vector3 bottom = settingDown ? Vector3.Lerp(cupBeforeLowering, restingPoint, lower) : CupGrip;
        Vector3 palmOffset = (-Forward * .026f + side * .024f + Vector3.up * .040f) * Height;
        Vector3 wristTarget = bottom + palmOffset;
        Quaternion wristRotation = rightHand.rotation;
        if (reactionRig && reactionRig.Height > 0f)
        {
            Vector3 fingers = (Forward - side * .28f - Vector3.up * .14f).normalized;
            Quaternion grip = Quaternion.LookRotation(fingers, Vector3.ProjectOnPlane(-side, fingers))
                * Quaternion.Inverse(reactionRig.PalmFrame(false));
            float weight = Mathf.SmoothStep(0f, 1f, lower * 3f);
            wristRotation = Quaternion.Slerp(rightHand.rotation, grip, weight);
            Vector3 wristToPalm = wristRotation * Quaternion.Inverse(rightHand.rotation)
                * rightHand.TransformVector(reactionRig.PalmCenterLocal(false));
            Vector3 contact = bottom + (Vector3.up * .046f + side * .022f) * Height;
            wristTarget = Vector3.Lerp(wristTarget, contact - wristToPalm, weight);
        }
        Chapter1IncidentRig.Solve(rightArm, rightElbow, rightHand, wristTarget, side - Vector3.up);
        if (reactionRig) rightHand.rotation = wristRotation;
        if (Cup) Cup.SetPositionAndRotation(settingDown ? bottom : rightHand.position - palmOffset,
            Quaternion.LookRotation(Forward, Vector3.up));
    }

    private void SwingWalkingArm(Transform arm, Transform elbow, Transform hand, Vector3 outside, float swing, float weight)
    {
        if (!arm || !elbow || !hand) return;
        float length = Vector3.Distance(arm.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);
        Vector3 rest = arm.position + (Vector3.down * .90f + outside * .11f + Forward * (.11f + .16f * swing)) * length;
        Chapter1IncidentRig.Solve(arm, elbow, hand, Vector3.Lerp(hand.position, rest, weight), outside * .38f - Forward);
    }
}
