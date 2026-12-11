using System.Collections.Generic;
using UnityEngine;

// A local performance layer for the injury and forest ending. The shared rig
// restores its normal pose each frame; this layer bends existing bones only.
[DefaultExecutionOrder(4600)]
public sealed class Chapter3InjuryPose : MonoBehaviour
{
    public float InjuryWeight { get; private set; }
    public float SupportWeight { get; private set; }
    public float CarryWeight { get; private set; }
    public float DeathWeight { get; private set; }
    public bool BonesReady => prepared;
    internal Transform Stretcher => stretcher;
    public Vector3 SupportHandPosition => prepared ? hands[supportArm].position : transform.position;

    Chapter2Actor actor;
    Chapter1IncidentRig rig;
    Chapter2SpeechFace speechFace;
    MaterialPropertyBlock faceBlock;
    Transform bodyRoot, spine, supportPlayer;
    Camera supportView;
    Vector3 carryForward;
    readonly Transform[] thighs = new Transform[2], knees = new Transform[2], feet = new Transform[2];
    readonly Transform[] arms = new Transform[2], elbows = new Transform[2], hands = new Transform[2];
    readonly Vector3[] neutralAnkles = new Vector3[2], footTargets = new Vector3[2];
    readonly Quaternion[] soleRotations = new Quaternion[2];
    Transform[] posedBones;
    Vector3[] beforePositions;
    Quaternion[] beforeRotations;
    Transform[] deathBones;
    Vector3[] deathPositions, deathTargetPositions, beforeDeathPositions;
    Quaternion[] deathRotations, deathTargetRotations, beforeDeathRotations;
    Vector3 deathForward, deathStartHipLocal, deathTargetHipLocal;
    Vector3 previousPosition;
    float limpPhase, motionWeight, rightSupportBlend;
    Transform stretcher;
    float stretcherProgress;
    Vector3 stretcherOffset;
    Vector3[] carriedPositions;
    Quaternion[] carriedRotations;
    Vector3 carriedRootPosition;
    Quaternion carriedRootRotation;
    int supportArm;
    bool prepared, poseApplied, deathCaptured, deathApplied;

    public void Configure(Chapter2Actor source)
    {
        ResetPose();
        actor = source;
        rig = null;
        speechFace = source ? source.GetComponent<Chapter2SpeechFace>() : null;
        prepared = false;
        deathBones = null;
        deathPositions = deathTargetPositions = beforeDeathPositions = null;
        deathRotations = deathTargetRotations = beforeDeathRotations = null;
        previousPosition = source ? source.transform.position : transform.position;
    }

    public void SetInjured(float weight)
    {
        InjuryWeight = Mathf.Clamp01(weight);
        if (InjuryWeight <= 0f) ResetPose();
    }

    // Pass the player's controller root, rather than the camera. Positioning,
    // collision, movement restrictions and checkpoint choices belong to the flow.
    public void SetSupported(float weight, Transform player)
    {
        float next = Mathf.Clamp01(weight);
        bool chooseArm = SupportWeight <= 0f || supportPlayer != player;
        supportPlayer = player;
        var controller = player ? player.GetComponent<Chapter3Player>() : null;
        supportView = controller ? controller.view : null;
        if (chooseArm && player && actor && actor.Rig)
        {
            Vector3 right = Vector3.Cross(Vector3.up, actor.Rig.Forward);
            supportArm = Vector3.Dot(player.position - actor.transform.position, right) > 0f ? 1 : 0;
            rightSupportBlend = supportArm;
        }
        SupportWeight = next;
    }
    public void SetCarried(float weight,Transform player,Vector3 forward)
    {
        CarryWeight=Mathf.Clamp01(weight);supportPlayer=player;
        var controller=player?player.GetComponent<Chapter3Player>():null;
        supportView=controller?controller.view:null;
        carryForward=Vector3.ProjectOnPlane(forward,Vector3.up).normalized;
        if(carryForward.sqrMagnitude<.1f)carryForward=Vector3.forward;
        SupportWeight=0;
    }

    // The ending owns timing, camera, actor-root placement and collision. Do not
    // combine this with Actor.BeginFall: that rotates only Pelvis on this avatar
    // and bakes every body mesh, fighting the Hip/Waist injury performance.
    public void SetDying(float weight)
    {
        if (float.IsNaN(weight)) return;
        DeathWeight = Mathf.Clamp01(weight);
        if (DeathWeight <= 0f)
        {
            RestoreLastPose();
            deathCaptured = false;
            deathStartHipLocal = deathTargetHipLocal = Vector3.zero;
        }
        else if (actor) actor.speaking = false;
    }

    public void ResetPose()
    {
        RestoreLastPose();
        stretcher = null;
        if (actor) actor.OnStretcher = false;
        InjuryWeight = SupportWeight = CarryWeight = DeathWeight = 0f;
        deathCaptured = false;
        deathStartHipLocal = deathTargetHipLocal = Vector3.zero;
        supportPlayer = null;
        supportView = null;
        limpPhase = motionWeight = rightSupportBlend = 0f;
        supportArm = 0;
        previousPosition = actor ? actor.transform.position : transform.position;
    }

    void Update()
    {
        // This runs after Actor.Update and before the speech-face LateUpdate.
        // Keep lips and talking gestures quiet without disabling shared scripts
        // or changing fallen/seated state needed by a later F8 or checkpoint.
        if (DeathWeight <= 0f || !actor) return;
        actor.speaking = false;
        if (actor.Rig) actor.Rig.speakingWeight = 0f;
    }

    void LateUpdate()
    {
        if (!Prepare()) return;
        if (stretcher)
        {
            CapturePose();
            ApplyStretcherPose();
            return;
        }
        if(CarryWeight>0&&supportPlayer)actor.Face(actor.transform.position+carryForward);
        Vector3 movement = Vector3.ProjectOnPlane(actor.transform.position - previousPosition, Vector3.up);
        previousPosition = actor.transform.position;
        if (InjuryWeight <= 0f && DeathWeight <= 0f) { poseApplied = false; return; }
        if (DeathWeight > 0f)
        {
            CaptureDeathRestore();
            if (deathCaptured)
            {
                CapturePose();
                ApplyDeathPose();
                return;
            }
        }

        float height = rig.Height;
        float injury = DeathWeight > 0f ? 1f : InjuryWeight;
        float supported = DeathWeight > 0f ? 0f : SupportWeight;
        float seated = 1f - supported;
        Vector3 forward = rig.Forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        if (supported > 0f && supportPlayer)
        {
            // Path movement can turn the actor after lifting. Re-evaluate the
            // near arm in that final facing, but keep it through small turns or
            // player movement directly in front/behind the body.
            float side = Vector3.Dot(supportPlayer.position - actor.transform.position, right);
            float switchMargin = Mathf.Max(.10f, height * .075f);
            if (supportArm == 0 && side > switchMargin) supportArm = 1;
            else if (supportArm == 1 && side < -switchMargin) supportArm = 0;
            rightSupportBlend = Mathf.MoveTowards(rightSupportBlend, supportArm, Time.deltaTime * 4f);
        }
        float supportSide = Mathf.Lerp(-1f, 1f, rightSupportBlend);
        motionWeight = Mathf.MoveTowards(motionWeight,
            movement.sqrMagnitude > .000001f && (supported > .5f || CarryWeight > .5f) ? 1f : 0f, Time.deltaTime * 7f);
        // Distance, not elapsed time, advances the limp: waiting never slides feet.
        limpPhase += Mathf.Min(movement.magnitude, height * .15f) / Mathf.Max(.1f, height * .44f) * Mathf.PI * 2f;

        CapturePose();
        for (int i = 0; i < 2; i++)
        {
            Vector3 neutral = actor.transform.TransformPoint(neutralAnkles[i]);
            // Preserve the shared gait timing, but shorten the injured right leg's step.
            Vector3 standing = Vector3.Lerp(neutral, feet[i].position, i == 0 ? .66f : .25f);
            Vector3 side = right * (i == 0 ? -1f : 1f);
            Vector3 sitting = neutral + forward * height * (i == 0 ? .13f : .29f) + side * height * .035f;
            footTargets[i] = Vector3.Lerp(feet[i].position, Vector3.Lerp(sitting, standing, supported), injury);
            soleRotations[i] = feet[i].rotation;
        }

        float restingHipY = actor.GroundHeight + height * .20f;
        float standingHipY = rig.Hips.position.y - height * (.045f + .012f * motionWeight * Mathf.Max(0f, Mathf.Sin(limpPhase)));
        float wantedHipY = Mathf.Lerp(restingHipY, standingHipY, supported);
        // Pelvis and Waist are siblings on the source avatar. Moving their common
        // Hip bone lowers the torso and legs together, without moving the actor root.
        bodyRoot.position += Vector3.up * ((wantedHipY - rig.Hips.position.y) * injury)
            - forward * height * .035f * seated * injury;
        if (spine)
        {
            float breath = Mathf.Sin(Time.time * 2.1f) * .65f;
            spine.rotation = Quaternion.AngleAxis((Mathf.Lerp(27f, 13f, supported) + breath) * injury, right)
                * Quaternion.AngleAxis(Mathf.Lerp(7f, -supportSide * 10f, supported) * injury, forward)
                * spine.rotation;
        }
        for (int i = 0; i < 2; i++)
        {
            Vector3 side = right * (i == 0 ? -1f : 1f);
            Chapter1IncidentRig.Solve(thighs[i], knees[i], feet[i], footTargets[i], forward + side * .2f * seated);
            feet[i].rotation = soleRotations[i];
        }

        for (int i = 0; i < 2; i++)
        {
            Vector3 side = right * (i == 0 ? -1f : 1f);
            Vector3 originalForearm = hands[i].position - elbows[i].position;
            Quaternion originalWrist = hands[i].rotation;
            // One palm braces beside the body, the other holds the injured thigh.
            Vector3 resting = i == 0
                ? rig.Hips.position + side * height * .16f + forward * height * .07f
                : knees[i].position - forward * height * .045f + Vector3.up * height * .045f;
            if (i == 0) resting.y = actor.GroundHeight + height * .045f;
            Vector3 standing = rig.Hips.position + side * height * .10f + forward * height * .12f + Vector3.up * height * .10f;
            if (supportPlayer)
            {
                Vector3 playerRight = Vector3.ProjectOnPlane(supportPlayer.right, Vector3.up).normalized;
                float shoulderSide = Vector3.Dot(actor.transform.position - supportPlayer.position, playerRight) >= 0f ? 1f : -1f;
                Vector3 shoulder = supportView
                    ? supportView.transform.position - Vector3.up * .27f
                    : supportPlayer.position + Vector3.up * height * .78f;
                shoulder += playerRight * (shoulderSide * .16f);
                // Transfer the reach over a quarter-second rather than snapping
                // both arms when a large turn makes the other arm nearer.
                standing = Vector3.Lerp(standing, shoulder, i == 0 ? 1f - rightSupportBlend : rightSupportBlend);
            }
            Vector3 target = Vector3.Lerp(resting, standing, supported);
            float reach = (Vector3.Distance(arms[i].position, elbows[i].position)
                + Vector3.Distance(elbows[i].position, hands[i].position)) * .96f;
            target = arms[i].position + Vector3.ClampMagnitude(target - arms[i].position, reach);
            Chapter1IncidentRig.Solve(arms[i], elbows[i], hands[i], Vector3.Lerp(hands[i].position, target, injury), side - forward * .22f);
            // Preserve the avatar's authored wrist basis; its local axes differ
            // from Unity's axes and there is no need to duplicate the hand mesh.
            hands[i].rotation = Quaternion.FromToRotation(originalForearm, hands[i].position - elbows[i].position) * originalWrist;
        }
        if (rig.Head)
            rig.Head.rotation = Quaternion.AngleAxis(Mathf.Lerp(14f, 8f, supported) * injury, right) * rig.Head.rotation;
        if(CarryWeight>0&&supportPlayer&&DeathWeight<=0)ApplyCarriedPose();
        if (DeathWeight > 0f)
        {
            // Capture a wounded seated pose once, then make the entire collapse
            // depend only on DeathWeight. Breath, gait and late gestures cannot
            // make the body move again after the ending reaches weight one.
            for (int i = 0; i < deathBones.Length; i++)
            {
                deathPositions[i] = deathBones[i].localPosition;
                deathRotations[i] = deathBones[i].localRotation;
            }
            // Read facing in the ground plane; the final pose must not inherit
            // a tilted actor/model forward as its roll axis.
            Vector3 horizontal = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            if (horizontal.sqrMagnitude < .01f)
                horizontal = Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized;
            if (horizontal.sqrMagnitude < .01f) horizontal = Vector3.forward;
            deathForward = actor.transform.InverseTransformDirection(horizontal);
            BuildDeathTarget();
            deathCaptured = true;
            ApplyDeathPose();
        }
    }

    internal Vector3 ThighSupport(bool left)
    {
        int side = left ? 0 : 1;
        Vector3 outward = Vector3.Cross(Vector3.up, carryForward) * (left ? -1f : 1f);
        // Fingers wrap under the knee to its inner edge, visible from above.
        Vector3 offset = carryForward * .028f - outward * .052f - Vector3.up * .027f;
        // The exposed right knee sits farther back than the draped left knee.
        if (!left) offset -= carryForward * .021f + outward * .006f + Vector3.up * .005f;
        return Vector3.Lerp(thighs[side].position, knees[side].position, .94f) + offset * rig.Height;
    }

    void ApplyCarriedPose()
    {
        float weight = CarryWeight, height = rig.Height;
        Vector3 forward = carryForward, right = Vector3.Cross(Vector3.up, forward);
        // Use the rider's swept root as the back of the carrier, including during set-down.
        Vector3 carrier = actor.transform.position + forward * .50f;
        float floor = actor.GroundHeight;
        float eyeY = supportView ? supportView.transform.position.y : floor + height * .87f;
        float bob = motionWeight * Mathf.Sin(limpPhase * .5f) * .012f;
        float hipY = Mathf.Max(floor + height * .40f, eyeY - height * .32f) + bob;
        Vector3 hip = carrier - forward * (height * .175f) - right * (height * .015f);
        hip.y = hipY;

        // Align the measured torso as a unit. The imported pelvis and waist are siblings.
        Vector3 pivot = rig.Hips.position;
        Vector3 torso = (arms[0].position + arms[1].position) * .5f - pivot;
        Vector3 lean = Vector3.up + forward * .25f - right * .21f;
        Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(torso, lean), weight);
        bodyRoot.rotation = tilt * bodyRoot.rotation;
        bodyRoot.position += Vector3.Lerp(pivot, hip, weight) - rig.Hips.position;
        rig.Head.rotation = Quaternion.AngleAxis(-9f * weight, forward) * rig.Head.rotation;

        for (int side = 0; side < 2; side++)
        {
            float sign = side == 0 ? -1f : 1f;
            Vector3 outward = right * sign;
            Vector3 ankle = carrier - forward * (height * .04f) + outward * (height * .155f);
            ankle.y = Mathf.Max(floor + height * .09f, hipY - height * .24f);
            Quaternion sole = feet[side].rotation;
            float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.5f, 1f, weight));
            Chapter1IncidentRig.Solve(thighs[side], knees[side], feet[side],
                Vector3.Lerp(footTargets[side], ankle, lift), forward + outward * .52f + Vector3.up * .16f);
            feet[side].rotation = sole;

            // His forearms pass over the shoulders and his hands rest below the collarbones.
            Vector3 chest = carrier + forward * (height * .125f) + outward * (height * .073f);
            chest.y = hipY + height * (side == 0 ? .192f : .212f);
            RelaxHand(side, Vector3.Lerp(hands[side].position, chest, weight), outward * .75f + Vector3.up + forward * .4f);
        }
        RefreshFaceCut();
    }

    void CaptureDeathRestore()
    {
        if (deathBones == null)
        {
            // Only lightweight transform data; no cloned or baked meshes.
            deathBones = bodyRoot.GetComponentsInChildren<Transform>(true);
            deathPositions = new Vector3[deathBones.Length];
            deathRotations = new Quaternion[deathBones.Length];
            deathTargetPositions = new Vector3[deathBones.Length];
            deathTargetRotations = new Quaternion[deathBones.Length];
            beforeDeathPositions = new Vector3[deathBones.Length];
            beforeDeathRotations = new Quaternion[deathBones.Length];
        }
        for (int i = 0; i < deathBones.Length; i++)
        {
            beforeDeathPositions[i] = deathBones[i].localPosition;
            beforeDeathRotations[i] = deathBones[i].localRotation;
        }
        deathApplied = true;
    }

    void BuildDeathTarget()
    {
        Vector3 seatedHip = rig.Hips.position;
        deathStartHipLocal = actor.transform.InverseTransformPoint(seatedHip);
        // Start the final pose from this frame's shared-rig pose BEFORE injury,
        // not from the deep crouch. Rolling the crouch keeps its knees/feet up.
        for (int i = 0; i < deathBones.Length; i++)
            deathBones[i].SetLocalPositionAndRotation(beforeDeathPositions[i], beforeDeathRotations[i]);

        float height = rig.Height;
        Vector3 forward = Vector3.ProjectOnPlane(actor.transform.TransformDirection(deathForward), Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 headward = (-forward - right * .12f).normalized;
        Vector3 feetward = -headward;
        Vector3 across = Vector3.Cross(Vector3.up, feetward).normalized;
        Vector3 bodyUp = ((arms[0].position + arms[1].position) * .5f - rig.Hips.position).normalized;
        if (bodyUp.sqrMagnitude < .01f) bodyUp = Vector3.up;
        Vector3 bodyForward = Vector3.ProjectOnPlane(forward, bodyUp).normalized;
        if (bodyForward.sqrMagnitude < .01f) bodyForward = forward;
        Vector3 pivot = rig.Hips.position;
        // Lay the measured torso axis horizontally with the chest facing up.
        // Using the shared Hip ancestor carries both Pelvis and Waist, even on
        // the imported avatar whose bone local axes differ from Unity's axes.
        Quaternion lay = Quaternion.LookRotation(Vector3.up, headward)
            * Quaternion.Inverse(Quaternion.LookRotation(bodyForward, bodyUp));
        bodyRoot.position = pivot + lay * (bodyRoot.position - pivot);
        bodyRoot.rotation = lay * bodyRoot.rotation;

        Vector3 finalHip = seatedHip + headward * (height * .12f);
        finalHip.y = actor.GroundHeight + height * .075f;
        bodyRoot.position += finalHip - rig.Hips.position;

        // A side-lying shoulder span can prop the entire pelvis in mid-air.
        // Here the pelvis, chest and head each have a low support height; no
        // single lower shoulder is allowed to choose the whole body's height.
        if (spine && spine != bodyRoot && !rig.Hips.IsChildOf(spine)
            && arms[0].IsChildOf(spine) && arms[1].IsChildOf(spine))
        {
            float shoulderY = (arms[0].position.y + arms[1].position.y) * .5f;
            spine.position += Vector3.up * (actor.GroundHeight + height * .085f - shoulderY);
        }
        rig.Head.rotation = Quaternion.AngleAxis(12f, headward) * rig.Head.rotation;
        Vector3 restingHead = rig.Head.position;
        restingHead.y = actor.GroundHeight + height * .075f;
        rig.Head.position = restingHead;

        for (int i = 0; i < 2; i++)
        {
            Vector3 side = across * (i == 0 ? -1f : 1f);
            float legLength = Vector3.Distance(thighs[i].position, knees[i].position)
                + Vector3.Distance(knees[i].position, feet[i].position);
            Vector3 ankle = thighs[i].position + feetward * (legLength * (i == 0 ? .96f : .93f))
                + side * (height * (i == 0 ? .035f : .055f));
            ankle.y = actor.GroundHeight + height * .03f;
            Quaternion footRotation = feet[i].rotation;
            // Slightly unequal relaxed legs, with knee bends out along the
            // ground instead of lifted towards the sky.
            Chapter1IncidentRig.Solve(thighs[i], knees[i], feet[i], ankle, side + Vector3.up * .12f);
            feet[i].rotation = Quaternion.AngleAxis(i == 0 ? -16f : 18f, feetward) * footRotation;

            float armLength = Vector3.Distance(arms[i].position, elbows[i].position)
                + Vector3.Distance(elbows[i].position, hands[i].position);
            Vector3 wrist = arms[i].position + feetward * (armLength * (i == 0 ? .72f : .66f))
                + side * (armLength * (i == 0 ? .46f : .52f));
            wrist.y = actor.GroundHeight + height * .03f;
            RelaxHand(i, wrist, side + headward * .12f + Vector3.up * .05f);
        }

        deathTargetHipLocal = actor.transform.InverseTransformPoint(rig.Hips.position);
        for (int i = 0; i < deathBones.Length; i++)
        {
            deathTargetPositions[i] = deathBones[i].localPosition;
            deathTargetRotations[i] = deathBones[i].localRotation;
        }
    }

    void ApplyDeathPose()
    {
        float weight = Mathf.SmoothStep(0f, 1f, DeathWeight);
        for (int i = 0; i < deathBones.Length; i++)
            deathBones[i].SetLocalPositionAndRotation(
                Vector3.Lerp(deathPositions[i], deathTargetPositions[i], weight),
                Quaternion.Slerp(deathRotations[i], deathTargetRotations[i], weight));

        // Blending ancestor rotations can swing the Pelvis up in an arc even
        // though both endpoint poses are low. Keep its center on the straight
        // seated-to-lying path before applying local ground-contact guards.
        Vector3 hipTarget = actor.transform.TransformPoint(
            Vector3.Lerp(deathStartHipLocal, deathTargetHipLocal, weight));
        bodyRoot.position += hipTarget - rig.Hips.position;

        float height = rig.Height;
        Vector3 forward = Vector3.ProjectOnPlane(actor.transform.TransformDirection(deathForward), Vector3.up).normalized;
        float lift = Mathf.Max(0f, actor.GroundHeight + .012f - TorsoLowest(height));
        bodyRoot.position += Vector3.up * lift;
        // During the transition, correct distal contact locally. The settled
        // target already has relaxed limbs; these guards mainly prevent a foot
        // or palm from sweeping below the floor during quaternion blending.
        for (int i = 0; i < 2; i++)
        {
            Vector3 side = Vector3.Cross(Vector3.up, forward) * (i == 0 ? -1f : 1f);
            float footFloor = actor.GroundHeight + height * .025f;
            if (feet[i].position.y < footFloor)
            {
                Vector3 ankle = feet[i].position; ankle.y = footFloor;
                Quaternion footRotation = feet[i].rotation;
                Chapter1IncidentRig.Solve(thighs[i], knees[i], feet[i], ankle, side + Vector3.up * .12f);
                feet[i].rotation = footRotation;
            }
            float handFloor = actor.GroundHeight + height * .025f;
            if (hands[i].position.y < handFloor)
            {
                Vector3 wrist = hands[i].position; wrist.y = handFloor;
                RelaxHand(i, wrist, side + Vector3.up * .05f);
            }
        }
        RefreshFaceCut();
    }

    float TorsoLowest(float height)
    {
        float lowest = Mathf.Min(rig.Hips.position.y - height * .065f,
            rig.Head.position.y - height * .065f);
        for (int i = 0; i < 2; i++)
            lowest = Mathf.Min(lowest, arms[i].position.y - height * .045f);
        return lowest;
    }

    void RelaxHand(int side, Vector3 target, Vector3 bend)
    {
        Vector3 forearm = hands[side].position - elbows[side].position;
        Quaternion wrist = hands[side].rotation;
        float reach = (Vector3.Distance(arms[side].position, elbows[side].position)
            + Vector3.Distance(elbows[side].position, hands[side].position)) * .97f;
        target = arms[side].position + Vector3.ClampMagnitude(target - arms[side].position, reach);
        Chapter1IncidentRig.Solve(arms[side], elbows[side], hands[side], target, bend);
        hands[side].rotation = Quaternion.FromToRotation(forearm, hands[side].position - elbows[side].position) * wrist;
    }

    void RefreshFaceCut()
    {
        if (!speechFace || speechFace.surfaces == null) return;
        if (faceBlock == null) faceBlock = new MaterialPropertyBlock();
        // SpeechFace runs before this bone layer. Move its existing face mask
        // with the final resting head instead of leaving a standing-head cut.
        foreach (var surface in speechFace.surfaces)
        {
            if (surface == null || !surface.head || !surface.body) continue;
            surface.body.GetPropertyBlock(faceBlock);
            faceBlock.SetVector("_StoryCutOrigin", surface.head.TransformPoint(surface.origin));
            faceBlock.SetVector("_StoryCutRight", InverseAxis(surface.head.TransformVector(surface.right)));
            faceBlock.SetVector("_StoryCutUp", InverseAxis(surface.head.TransformVector(surface.up)));
            faceBlock.SetVector("_StoryCutForward", InverseAxis(surface.head.TransformVector(surface.forward)));
            faceBlock.SetFloat("_StoryCutEnabled", 1f);
            surface.body.SetPropertyBlock(faceBlock);
        }
    }

    static Vector3 InverseAxis(Vector3 axis) => axis / Mathf.Max(.00001f, axis.sqrMagnitude);

    bool Prepare()
    {
        if (prepared) return actor && rig;
        if (!actor) actor = GetComponent<Chapter2Actor>();
        if (!actor || !actor.Rig || !actor.Rig.animator || !actor.Rig.Hips || !actor.Rig.Head) return false;
        rig = actor.Rig;
        speechFace = actor.GetComponent<Chapter2SpeechFace>();
        var animator = rig.animator;
        spine = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Spine, "Spine", "Spine1", "Waist");
        thighs[0] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftUpperLeg, "L_Thigh", "LeftUpLeg");
        thighs[1] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightUpperLeg, "R_Thigh", "RightUpLeg");
        knees[0] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftLowerLeg, "L_Calf", "LeftLeg");
        knees[1] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightLowerLeg, "R_Calf", "RightLeg");
        feet[0] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftFoot, "L_Foot", "LeftFoot");
        feet[1] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightFoot, "R_Foot", "RightFoot");
        arms[0] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftUpperArm, "L_Upperarm", "LeftArm");
        arms[1] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightUpperArm, "R_Upperarm", "RightArm");
        elbows[0] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftLowerArm, "L_Forearm", "LeftForeArm");
        elbows[1] = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightLowerArm, "R_Forearm", "RightForeArm");
        hands[0] = rig.LeftHand;
        hands[1] = rig.RightHand;
        for (int i = 0; i < 2; i++)
            if (!thighs[i] || !knees[i] || !feet[i] || !arms[i] || !elbows[i] || !hands[i]) return false;
        bodyRoot = rig.Hips;
        while (bodyRoot && !rig.Head.IsChildOf(bodyRoot) && bodyRoot.parent
            && bodyRoot.parent != actor.transform && bodyRoot.parent != animator.transform)
            bodyRoot = bodyRoot.parent;
        // Never translate a scene/model root as a fallback for an unsupported rig.
        if (!bodyRoot || !rig.Head.IsChildOf(bodyRoot)) return false;

        var bones = new List<Transform> { bodyRoot };
        if (spine && !bones.Contains(spine)) bones.Add(spine);
        if (!bones.Contains(rig.Head)) bones.Add(rig.Head);
        for (int i = 0; i < 2; i++)
        {
            foreach (Transform bone in new[] { thighs[i], knees[i], feet[i], arms[i], elbows[i], hands[i] })
                if (!bones.Contains(bone)) bones.Add(bone);
            neutralAnkles[i] = actor.transform.InverseTransformPoint(feet[i].position);
        }
        posedBones = bones.ToArray();
        beforePositions = new Vector3[posedBones.Length];
        beforeRotations = new Quaternion[posedBones.Length];
        previousPosition = actor.transform.position;
        prepared = true;
        return true;
    }

    public void BeginStretcher(Transform cloth)
    {
        if (!Prepare() || !cloth) return;
        actor.OnStretcher = true;
        stretcher = cloth;
        stretcherProgress = 0;
        stretcherOffset = Vector3.zero;
        carriedPositions = new Vector3[posedBones.Length];
        carriedRotations = new Quaternion[posedBones.Length];
        for (int i = 0; i < posedBones.Length; i++)
        {
            carriedPositions[i] = posedBones[i].localPosition;
            carriedRotations[i] = posedBones[i].localRotation;
        }
        carriedRootPosition = bodyRoot.position;
        carriedRootRotation = bodyRoot.rotation;
    }

    public void SetStretcherTransfer(float level, Vector3 offset, float loadOnPlayer)
    {
        stretcherProgress = Mathf.Clamp01(level);
        stretcherOffset = offset;
        CarryWeight = Mathf.Clamp01(loadOnPlayer);
    }

    public Vector3 BearerContact(bool upper)
    {
        if (!prepared) return transform.position + Vector3.up;
        Vector3 pair = upper ? (arms[0].position + arms[1].position) * .5f : (knees[0].position + knees[1].position) * .5f;
        return Vector3.Lerp(rig.Hips.position, pair, upper ? .80f : .88f) - Vector3.up * (rig.Height * .054f);
    }

    void ApplyStretcherPose()
    {
        Vector3 up = stretcher.up, headward = stretcher.forward, across = -stretcher.right;
        // The authoring cube's upper face is at local Y = 0.5, including its scale.
        Vector3 surface = stretcher.TransformPoint(Vector3.up * .5f) + stretcherOffset;
        Vector3 torso = ((arms[0].position + arms[1].position) * .5f - rig.Hips.position).normalized;
        Quaternion lay = Quaternion.LookRotation(up, headward)
            * Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(rig.Forward, torso), torso));
        bodyRoot.rotation = lay * bodyRoot.rotation;
        float height = rig.Height;
        // Allow room for the tunic behind the pelvis. Settle the upper back
        // towards the linen with the head still following its own neck joint.
        bodyRoot.position += surface + up * (height * .158f) - rig.Hips.position;
        if (spine && spine != bodyRoot && !rig.Hips.IsChildOf(spine))
            spine.rotation = Quaternion.AngleAxis(8.5f, stretcher.right) * spine.rotation;
        for (int i = 0; i < 2; i++)
        {
            Vector3 side = across * (i == 0 ? -1 : 1);
            float leg = Vector3.Distance(thighs[i].position, knees[i].position) + Vector3.Distance(knees[i].position, feet[i].position);
            Vector3 ankle = thighs[i].position - headward * (leg * .99f) + side * (.015f * height);
            ankle += up * (height * .048f - Vector3.Dot(ankle - surface, up));
            Quaternion foot = feet[i].rotation;
            Chapter1IncidentRig.Solve(thighs[i], knees[i], feet[i], ankle, up + side * .12f);
            feet[i].rotation = foot;
            Vector3 wrist = rig.Hips.position + side * (height * .135f) - headward * (height * .045f);
            wrist += up * (height * .115f - Vector3.Dot(wrist - surface, up));
            RelaxHand(i, wrist, side + up * .22f);
        }
        Vector3 midpoint = (rig.Head.position + (feet[0].position + feet[1].position) * .5f) * .5f;
        // The head joint is at the base of the skull. Leave room for the crown
        // beyond it while keeping both heels over the foot end of the cloth.
        bodyRoot.position += headward * (Vector3.Dot(surface - midpoint, headward) - height * .05f);
        if (stretcherProgress < 1f)
        {
            for (int i = 1; i < posedBones.Length; i++)
                posedBones[i].SetLocalPositionAndRotation(
                    Vector3.Lerp(carriedPositions[i], posedBones[i].localPosition, stretcherProgress),
                    Quaternion.Slerp(carriedRotations[i], posedBones[i].localRotation, stretcherProgress));
            bodyRoot.SetPositionAndRotation(Vector3.Lerp(carriedRootPosition, bodyRoot.position, stretcherProgress),
                Quaternion.Slerp(carriedRootRotation, bodyRoot.rotation, stretcherProgress));
        }
        RefreshFaceCut();
    }

    void CapturePose()
    {
        for (int i = 0; i < posedBones.Length; i++)
        {
            beforePositions[i] = posedBones[i].localPosition;
            beforeRotations[i] = posedBones[i].localRotation;
        }
        poseApplied = true;
    }

    void RestoreLastPose()
    {
        bool restoreFace = deathApplied;
        if (deathApplied && deathBones != null)
        {
            for (int i = 0; i < deathBones.Length; i++)
                if (deathBones[i]) deathBones[i].SetLocalPositionAndRotation(beforeDeathPositions[i], beforeDeathRotations[i]);
            deathApplied = false;
        }
        if (poseApplied && posedBones != null)
            for (int i = 0; i < posedBones.Length; i++)
                if (posedBones[i]) posedBones[i].SetLocalPositionAndRotation(beforePositions[i], beforeRotations[i]);
        poseApplied = false;
        if (restoreFace) RefreshFaceCut();
    }

    void OnDisable() { ResetPose(); }
}
