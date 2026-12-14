using UnityEngine;

// A scene-owned character, independent of the previous chapters' story scripts.
// Route progress is measured from actual CharacterController displacement.
[DefaultExecutionOrder(4500)]
[RequireComponent(typeof(CharacterController))]
public sealed class Chapter4Companion : MonoBehaviour
{
    public string actorId;
    public string displayName;
    public Transform model;
    public Mesh distantFace;
    public Vector3 speechOrigin, speechRight, speechUp, speechForward;
    public bool wounded;
    public float walkSpeed = 1.75f;
    public float Progress { get; private set; }
    public bool JoinedRoute { get; private set; }
    public bool Walking { get; private set; }
    public Vector3 StepDirection { get; private set; }
    public float StepDistance { get; private set; }
    public bool Fallen { get; private set; }
    public Vector3 Chest => transform.position + Vector3.up * (wounded ? 1.05f : 1.18f);
    float fallElapsed;
    public bool Speaking { get; set; }
    public float CoverCrouch { get; private set; }
    public Chapter1IncidentRig Rig { get; private set; }
    public CharacterController Motor { get; private set; }
    public Chapter4CompanionPose Pose { get; private set; }
    public bool MotionHeld { get; set; }
    public Chapter4CompanionRifle EscortRifle { get; internal set; }
    public bool OnForwardFlank => EscortRifle && actorId == "tado";
    public bool IndependentFollow { get; set; }
    public float RouteOffset { get; set; }
    public Chapter4Companion SupportPartner { get; set; }
    public Chapter4Companion SupportFollower { get; set; }
    public Vector3? AssistTarget { get; set; }
    public Vector3? StoneContact { get; set; }
    public bool IsPaused => owner && owner.chapter.WorldFrozen && (owner.chapter.IsPaused || !owner.FinishingEscape);
    public Chapter4SceneController RetreatChapter => owner ? owner.chapter : null;
    // A formation slot is an arrival area, not an exact point that can lie on
    // the edge of a roadside rock. Both route progress and physical distance
    // must agree before the party controller counts this character as arrived.
    public bool AtDestination => !Fallen && !MotionHeld && !AssistTarget.HasValue && (SupportPartner
        ? SupportPartner.AtDestination && Chapter4Evacuation.FlatDistance(transform.position, SupportTarget()) < .3f
        : JoinedRoute && Progress >= destination - .55f && Chapter4Evacuation.FlatDistance(transform.position, RouteTarget(destination)) < .9f);
    public float Destination => SupportPartner ? SupportPartner.Destination : destination;

    Chapter4Evacuation owner;
    Chapter4Companion ahead;
    float destination, releaseAt, travelClock;
    bool catchingUp;
    float runWeight;
    const float StartCatchUpGap = 8f, EndCatchUpGap = 4.5f;
    Vector3 previousPosition;
    readonly Collider[] laneHits = new Collider[24];
    SkinnedMeshRenderer face, faceBody;
    MaterialPropertyBlock speechProperties;
    Mesh closeFace;
    int jaw;
    float lastJaw = -1;
    static readonly float[] pairLanes = { 0, .35f, -.65f, .65f, -.9f };
    static readonly float[] singleLanes = { 0, .35f, -.35f, .65f, -.65f, .9f, -.9f, 1.2f, -1.2f };

    public void Initialize(Chapter4Evacuation flow, Chapter4Companion predecessor, int order)
    {
        owner = flow;
        walkSpeed = wounded ? 1.7f : 2.6f;
        ahead = predecessor;
        Motor = GetComponent<CharacterController>();
        var animator = model.GetComponentInChildren<Animator>();
        Rig = model.gameObject.AddComponent<Chapter1IncidentRig>();
        Rig.Initialize(animator, false, useBindFootHeading: true);
        Rig.batonVisible = false;
        // The shared rig supplies calibrated neutral bones. Chapter 4 owns its
        // escape gait; layering a crouch over the donor's walk looked stealthy.
        Rig.smoothLocomotion = false;
        Rig.walking = false;
        Rig.Face(flow.PointOnRoute(6) - flow.PointOnRoute(0));
        Rig.Ground(transform.position.y);
        Pose = gameObject.AddComponent<Chapter4CompanionPose>();
        Pose.Initialize(this, animator);
        previousPosition = transform.position;
        foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!skin.sharedMesh) continue;
            int index = skin.sharedMesh.GetBlendShapeIndex(Chapter2SpeechFace.Jaw);
            if (index < 0) continue;
            face = skin;
            faceBody = skin.transform.parent.GetComponent<SkinnedMeshRenderer>();
            speechProperties = new MaterialPropertyBlock();
            closeFace = skin.sharedMesh;
            jaw = index;
            break;
        }
        // Player and companions may share a narrow path without creating an
        // unwinnable body-block. Terrain, trees, rocks and props remain solid.
        foreach (var other in flow.cast)
            if (other && other != this) Physics.IgnoreCollision(Motor, other.GetComponent<CharacterController>());
    }

    public void FallWounded(bool hitByPolice)
    {
        if (Fallen) return;
        Fallen = true; fallElapsed = 0; MotionHeld = true; Speaking = false; AssistTarget = null;
        Pose.Set(Chapter4CompanionPose.State.SideFall, 0);
    }

    public void FollowTo(float distance, float delay)
    {
        destination = Mathf.Max(Progress, distance);
        releaseAt = travelClock + delay;
    }

    void Update()
    {
        if (!owner || !Rig) return;
        Pose.RestoreModelBase();
        if (EscortRifle) EscortRifle.Advance(Time.deltaTime);
        Walking = false;
        StepDistance = 0;
        UpdateFollowPace();
        if (Fallen)
        {
            if (!IsPaused) fallElapsed = Mathf.Min(1.15f, fallElapsed + Time.deltaTime);
            Pose.Set(Chapter4CompanionPose.State.SideFall, Mathf.SmoothStep(0, 1, fallElapsed / 1.15f));
            Rig.walking = false; Rig.speakingWeight = 0; Rig.frozen = true;
            return;
        }
        if (!IsPaused)
        {
            var pressure = owner.chapter.Retreat;
            bool nearBlast = pressure && pressure.IsTelegraphing && Chapter4Evacuation.FlatDistance(transform.position, pressure.ImpactPosition) < 12;
            CoverCrouch = Mathf.MoveTowards(CoverCrouch, nearBlast ? .65f : 0, Time.deltaTime * 4);
        }
        if (!IsPaused)
        {
            travelClock += Time.deltaTime;
            if (!MotionHeld)
            {
                if (AssistTarget.HasValue)
                {
                    StepToward(AssistTarget.Value, Time.deltaTime);
                    if (actorId == "mona" && owner.CaveExit != null && Progress >= owner.CaveExit.BlockedAt - 12)
                        Progress = owner.ProjectProgress(transform.position, Progress, Mathf.Min(owner.RouteLength, Progress + 1.5f));
                }
                else if ((owner.CurrentStage == Chapter4Evacuation.Stage.Following || owner.OpeningRush || IndependentFollow) && travelClock >= releaseAt)
                    Walk(Time.deltaTime);
            }
        }
        StepDirection = Vector3.ProjectOnPlane(transform.position - previousPosition, Vector3.up).normalized;
        StepDistance = IsPaused ? 0 : Chapter4Evacuation.FlatDistance(transform.position, previousPosition);
        Rig.walking = false;
        Rig.frozen = IsPaused;
        Rig.speakingWeight = Speaking && !IsPaused ? .6f : 0;
        Rig.Ground(transform.position.y);
        // Orders are called over the shoulder while retreating. Speech must not
        // turn an otherwise forward-facing body back toward the player.
        if (StoneContact.HasValue) Rig.Face(StoneContact.Value - transform.position);
        else if (SupportPartner && !AssistTarget.HasValue && !MotionHeld) Rig.Face(SupportPartner.Rig.Forward);
        previousPosition = transform.position;
        // This companion left the camp already wounded. If protected on the way,
        // their earlier injury can still stop them on the last climb.
        if (actorId == "wounded" && Progress >= 123 && !IsPaused) FallWounded(false);
    }

    public void UpdateSpeechMask()
    {
        if (faceBody && Rig && speechUp.sqrMagnitude > 0f)
            Chapter2SpeechFace.ApplyBodyCut(faceBody, Rig.Head, speechOrigin, speechRight, speechUp, speechForward, speechProperties);
    }

    void AnimateSpeech()
    {
        if (!face) return;
        if (distantFace && Rig.Head)
        {
            bool distant = face.sharedMesh == distantFace;
            float threshold = distant ? 2.75f : 3.5f;
            bool useDistant = (owner.chapter.player.view.transform.position - Rig.Head.position).sqrMagnitude > threshold * threshold;
            if (distant != useDistant)
            {
                var bounds = face.localBounds;
                face.sharedMesh = useDistant ? distantFace : closeFace;
                if (!face.updateWhenOffscreen) face.localBounds = bounds;
                jaw = face.sharedMesh.GetBlendShapeIndex(Chapter2SpeechFace.Jaw);
                lastJaw = -1;
            }
        }
        var voice = owner.chapter.Voice;
        float weight = !IsPaused && voice && voice.SpeakerRole == actorId ? voice.MouthWeight * 80 : 0;
        if (jaw >= 0 && weight != lastJaw)
        {
            face.SetBlendShapeWeight(jaw, weight);
            lastJaw = weight;
        }
    }

    void UpdateFollowPace()
    {
        if (Fallen || MotionHeld || AssistTarget.HasValue || StoneContact.HasValue || owner.PartyGathered ||
            owner.chapter.WorldFrozen || owner.chapter.gas.IsCollapsed || !owner.RequiredForArrival(this))
        {
            catchingUp = false;
            runWeight = 0f;
            return;
        }

        if (SupportPartner) catchingUp = SupportPartner.catchingUp;
        else
        {
            // Compare positions along the trail so a bend or a parallel path cannot send an actor backwards.
            float gap = owner.PlayerProgress - Progress;
            float room = Destination - Progress;
            catchingUp = gap > (catchingUp ? EndCatchUpGap : StartCatchUpGap) && room > (catchingUp ? .65f : 1.65f);
        }
        runWeight = Mathf.MoveTowards(runWeight, catchingUp ? 1f : 0f, Time.deltaTime * (catchingUp ? 4f : 2.5f));
    }

    void Walk(float deltaTime)
    {
        if (SupportPartner)
        {
            StepToward(SupportTarget(), deltaTime);
            Progress = Mathf.Max(Progress, owner.ProjectProgress(transform.position, Progress, Mathf.Min(Destination, Progress + 1.5f)));
            return;
        }
        if (SupportFollower && Chapter4Evacuation.FlatDistance(transform.position, SupportFollower.transform.position) > 1.12f) return;
        // At the first shelling everyone leaves their own camp position.
        // Do not make the whole cast wait for the wounded leader to join a queue.
        bool rushing = owner.OpeningRush;
        var leader = ahead;
        while (leader && leader.Fallen) leader = leader.ahead;
        if (!rushing && !OnForwardFlank && leader && (!leader.JoinedRoute || leader.Progress < .9f)) return;
        float limit = leader && !rushing && !OnForwardFlank ? Mathf.Min(destination, leader.Progress - 1.35f) : destination;
        if (JoinedRoute && Progress >= limit - .06f)
        {
            // Longitudinal progress can reach the endpoint before the leader's
            // lateral arrival slot. Finish that short physical step instead of
            // leaving the entire party waiting under pursuit fire forever.
            if (destination >= owner.RouteLength - 12 && limit >= destination - .06f &&
                Chapter4Evacuation.FlatDistance(transform.position, RouteTarget(destination)) > .25f)
                StepToward(RouteTarget(destination), deltaTime);
            return;
        }
        if (SupportFollower && JoinedRoute) SelectPairLane(limit);
        else if (JoinedRoute) SelectSingleLane(limit);
        if (!JoinedRoute)
        {
            // The player's initial pace may shorten the formation target while a
            // runner is still leaving camp. Join the lane abreast or ahead of
            // our feet, even when our assigned slot is already behind us.
            float abreast = owner.ProjectProgress(transform.position, 0, owner.RouteLength);
            float next = Mathf.Max(abreast, Mathf.Min(limit, abreast + 3));
            StepToward(RouteTarget(next), deltaTime, true);
            float joinedAt = owner.ProjectProgress(transform.position, 0, owner.RouteLength);
            if (Chapter4Evacuation.FlatDistance(transform.position, RouteTarget(joinedAt)) < .24f)
            {
                JoinedRoute = true;
                Progress = joinedAt;
            }
            return;
        }
        StepToward(RouteTarget(Mathf.Min(limit, Progress + .65f)), deltaTime);
        if (Walking) Progress = Mathf.Max(Progress, ProjectWalkedLane(Mathf.Min(destination, Progress + 1.5f)));
    }

    float ProjectWalkedLane(float end)
    {
        if (!EscortRifle || Mathf.Abs(RouteOffset) < .01f) return owner.ProjectProgress(transform.position, Progress, end);
        // At a bend the projection onto the middle of the trail can remain behind
        // someone already walking around its outside edge. Measure that person's lane.
        float best = float.PositiveInfinity, result = Progress, start = Progress;
        Vector3 a = RouteTarget(start);
        while (start < end)
        {
            float next = Mathf.Min(end, start + .25f);
            Vector3 b = RouteTarget(next), segment = Vector3.ProjectOnPlane(b - a, Vector3.up);
            float t = Mathf.Clamp01(Vector3.Dot(transform.position - a, segment) / Mathf.Max(.00001f, segment.sqrMagnitude));
            float error = Chapter4Evacuation.FlatDistance(transform.position, a + t * segment);
            if (error < best) { best = error; result = Mathf.Lerp(start,next,t); }
            a = b; start = next;
        }
        return result;
    }

    float LaneOffset(float distance, float offset)
    {
        if (!EscortRifle) return offset;
        // The two trails peel sharply away from the main path. Approach and leave
        // the narrow junction in single file, then reopen the flank gradually.
        float before = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(57, 64, distance));
        float after = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(92, 100, distance));
        // Ease the two outer walkers through the cleared gap without scraping
        // either rock wall or switching sides at the mouth.
        if (owner.CaveExit != null)
        {
            float fromMouth = Mathf.Abs(distance - owner.CaveExit.BlockedAt);
            float spread = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.5f, 6f, fromMouth));
            offset = Mathf.Lerp(Mathf.Clamp(offset, -.35f, .35f), offset, spread);
        }
        return offset * Mathf.Max(before, after);
    }

    void StepToward(Vector3 target, float deltaTime, bool enteringTrail = false)
    {
        Vector3 delta = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        if (delta.magnitude > .025f)
        {
            // A look back can be frozen halfway through when the player enters
            // the cave. From here the path owns facing until the party arrives.
            // Keep the helper aligned with her partner and the stone pusher braced.
            bool leaving = (owner.FinishingEscape || owner.PlayerInShelter) && !StoneContact.HasValue && !SupportPartner;
            bool faceLane = leaving || (enteringTrail && !(EscortRifle && EscortRifle.Turning));
            if (faceLane)
            {
                // Turn on the ground plane even when facing exactly backwards.
                Vector3 forward = Vector3.ProjectOnPlane(Rig.Forward, Vector3.up).normalized;
                float yaw = Vector3.SignedAngle(forward, delta, Vector3.up);
                float limit = 300f * deltaTime;
                Rig.Face(Quaternion.AngleAxis(Mathf.Clamp(yaw, -limit, limit), Vector3.up) * forward);
                if (Vector3.Dot(Rig.Forward, delta.normalized) < .75f) return;
            }
            float pace = walkSpeed * Pose.Pace;
            float jog = SupportPartner ? 3.7f : SupportFollower ? 3.2f : wounded ? 3.4f : 4.4f;
            float speed = Mathf.Lerp(pace, Mathf.Max(pace, jog), runWeight);
            float step = Mathf.Min(delta.magnitude, speed * deltaTime);
            Motor.Move(delta.normalized * step + Vector3.down * (2f * deltaTime));
            Vector3 moved = Vector3.ProjectOnPlane(transform.position - previousPosition, Vector3.up);
            Walking = moved.magnitude > .0005f;
            if (Walking && !faceLane && !(EscortRifle && EscortRifle.Turning)) Rig.Face(Vector3.RotateTowards(Rig.Forward, moved.normalized, 220 * Mathf.Deg2Rad * deltaTime, 0));
        }
    }

    public Vector3 RouteRight(float distance)
    {
        Vector3 forward = owner.PointOnRoute(distance + .5f) - owner.PointOnRoute(distance - .5f);
        return Vector3.Cross(Vector3.up, forward).normalized;
    }

    Vector3 SupportTarget() => SupportPartner.transform.position + RouteRight(SupportPartner.Progress) * .72f;

    void SelectPairLane(float limit)
    {
        // The authored centerline was walkable for a single person; a coupled
        // pair also needs space for the helper. Check both bodies ahead and
        // choose a nearby clear lane, then reach it with ordinary bounded Move.
        // Keep the current lane until obstructed to avoid left/right jitter.
        float near = Mathf.Min(limit, Progress + .35f), far = Mathf.Min(limit, Progress + 1.25f);
        if (PairFits(near, RouteOffset) && PairFits(far, RouteOffset)) return;
        foreach (float offset in pairLanes)
            if (PairFits(near, offset) && PairFits(far, offset)) { RouteOffset = offset; return; }
    }

    bool PairFits(float distance, float offset)
    {
        Vector3 point = owner.PointOnRoute(distance), right = RouteRight(distance);
        return BodyFits(point + right * offset) && BodyFits(point + right * (offset + .72f));
    }

    void SelectSingleLane(float limit)
    {
        float near = Mathf.Min(limit, Progress + .35f), far = Mathf.Min(limit, Progress + 1.25f);
        bool Fits(float distance, float offset) => BodyFits(owner.PointOnRoute(distance) + RouteRight(distance) * LaneOffset(distance, offset));
        if (Fits(near, RouteOffset) && Fits(far, RouteOffset)) return;
        foreach (float offset in singleLanes)
            if (Fits(near, offset) && Fits(far, offset)) { RouteOffset = offset; return; }
    }

    bool BodyFits(Vector3 feet)
    {
        float radius = Motor.radius + .05f;
        Vector3 center = feet + Motor.center + Vector3.up * .04f;
        Vector3 half = Vector3.up * (Motor.height * .5f - radius);
        int count = Physics.OverlapCapsuleNonAlloc(center - half, center + half, radius, laneHits, ~0, QueryTriggerInteraction.Ignore);
        if (count == laneHits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var hit = laneHits[i];
            if (hit == owner.terrain || hit.GetComponent<Chapter4Companion>()) continue;
            return false;
        }
        return true;
    }

    Vector3 RouteTarget(float distance)
    {
        Vector3 point = owner.PointOnRoute(distance);
        point += RouteRight(distance) * LaneOffset(distance, RouteOffset);
        // The first person approaches beside the signal point, leaving room
        // for a player who remains there to watch the party arrive.
        if (!ahead && destination >= owner.RouteLength - .05f)
        {
            Vector3 forward = owner.PointOnRoute(destination) - owner.PointOnRoute(destination - .7f);
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            point -= right * (.95f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(destination - 3, destination, distance)));
        }
        return point;
    }

    public sealed class Snapshot
    {
        public Vector3 position, forward;
        public float progress, destination, speed, offset, fallElapsed, runWeight;
        public bool catchingUp;
        public bool joined, held, independent, fallen;
        public Chapter4Companion partner, follower;
        public Chapter4CompanionPose.State pose;
        public float poseWeight, poseClock;
        public Chapter4CompanionPose.EscapeSnapshot escape;
    }

    public Snapshot Capture() => new Snapshot { position = transform.position, forward = Rig.Forward,
        progress = Progress, destination = destination, speed = walkSpeed, offset = RouteOffset,
        fallen = Fallen, fallElapsed = fallElapsed, catchingUp = catchingUp, runWeight = runWeight, joined = JoinedRoute, held = MotionHeld, independent = IndependentFollow, partner = SupportPartner, follower = SupportFollower,
        pose = Pose.CurrentState, poseWeight = Pose.Weight, poseClock = Pose.Clock, escape = Pose.CaptureEscape() };

    public void Restore(Snapshot saved)
    {
        Pose.RestoreModelBase();
        Motor.enabled = false; transform.position = saved.position; Motor.enabled = true;
        Progress = saved.progress; destination = saved.destination; walkSpeed = saved.speed; RouteOffset = saved.offset;
        Fallen = saved.fallen; fallElapsed = saved.fallElapsed; Rig.frozen = Fallen;
        JoinedRoute = saved.joined; MotionHeld = saved.held; SupportPartner = saved.partner; SupportFollower = saved.follower;
        IndependentFollow = saved.independent;
        catchingUp = saved.catchingUp; runWeight = saved.runWeight;
        AssistTarget = null; Walking = Speaking = false; StepDistance = CoverCrouch = 0; releaseAt = travelClock = 0;
        Rig.Face(saved.forward); Rig.Ground(transform.position.y); Rig.walking = false;
        Pose.Set(saved.pose, saved.poseWeight, saved.poseClock);
        Pose.RestoreEscape(saved.escape);
        previousPosition = transform.position;
    }

    void LateUpdate()
    {
        AnimateSpeech();
        // All limb posing belongs to Chapter4CompanionPose. A second injured
        // arm solve here folded the sleeve into the torso before the escape pose.
    }
}
