using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR;

public sealed class Chapter2Axe : MonoBehaviour
{
    public Transform bladeTip;
    public Material cutWood;
    public Texture2D youthClothAtlas;
    public bool IsSwinging { get; private set; }
    public int Impacts { get; private set; }
    public float LastContactError { get; private set; }
    Transform scar;
    ParticleSystem chips;
    Transform homeParent;
    Vector3 homePosition;
    Quaternion homeRotation;
    public static readonly Vector3 GripFromTip = new Vector3(.245f, -.47f, 0);
    // With a neutral right controller, the haft leans forward and the edge faces slightly inward.
    static readonly Quaternion GripRotation = Quaternion.Euler(0, 82, 18);
    Vector3 localGrip;
    HandStroke rightStroke;
    bool hiddenForTracking;
    float nextMotionHit;
    RaycastHit cutMarkHit, swingTarget;
    enum TrackedSwing { Idle, ToBark, Returning }
    TrackedSwing trackedSwing;
    Pose swingStart;
    Quaternion barkRotation;
    float swingStarted, swingInputTime;
    [Header("斧頭與手部外觀")]
    public bool addImprovedVisuals = true;
    void Awake()
    {
        homeParent = transform.parent; homePosition = transform.localPosition; homeRotation = transform.localRotation;
        localGrip = transform.InverseTransformPoint(bladeTip.position) + GripFromTip;
        if (addImprovedVisuals && !GetComponent<Chapter2AxeVisuals>()) gameObject.AddComponent<Chapter2AxeVisuals>();
    }
    struct HandSample
    {
        public Vector3 grip, tip, head;
        public float time;
    }

    struct HandStroke
    {
        const float MinTipTravel = .13f, MinGripTravel = .045f, MinInwardTravel = .035f, ReturnTravel = .095f;
        HandSample last, start;
        Vector3 impactTip, impactHead, returnAxis, outward;
        float lastMotionTime;
        int movingSamples;
        bool sampled, waitingForReturn;

        // Use motion present both in tracking space and relative to the head.
        static float IndependentTravelAlong(Vector3 movement, Vector3 headMovement, Vector3 direction)
        {
            return Mathf.Min(Vector3.Dot(movement, direction), Vector3.Dot(movement - headMovement, direction));
        }
        static float IndependentTravel(Vector3 movement, Vector3 headMovement)
        {
            float length = movement.magnitude;
            return length < .00001f ? 0f : IndependentTravelAlong(movement, headMovement, movement / length);
        }

        void WaitForReturn(Vector3 tip, Vector3 head, Vector3 inward)
        {
            impactTip = tip; impactHead = head;
            returnAxis = (start.tip - tip).normalized;
            outward = -inward;
            waitingForReturn = true; movingSamples = 0;
        }

        bool FlickedTowardTree(HandSample previous, HandSample current, Vector3 forward)
        {
            float dt = current.time - previous.time, duration = current.time - start.time;
            if (duration < .03f) return false;
            Vector3 travel = current.tip - start.tip;
            float reach = IndependentTravelAlong(travel, current.head - start.head, forward);
            float step = IndependentTravelAlong(current.tip - previous.tip, current.head - previous.head, forward);
            if (reach >= .10f && reach >= .5f * travel.magnitude && reach >= .5f * duration && step >= .32f * dt)
                return true;

            // When the haft is already tipped forward a wrist flick carries the edge mostly down.
            // Measure its forward pitch about the grip independently of arm extension.
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 lever = (current.tip - current.grip).normalized;
            Vector3 turn = Vector3.Cross((start.tip - start.grip).normalized, lever);
            float pitch = Vector3.Dot(turn, right);
            float pitchStep = Vector3.Dot(Vector3.Cross((previous.tip - previous.grip).normalized, lever), right);
            return Vector3.Dot(lever, forward) > .1f && pitch >= .28f && pitch >= .70f * turn.magnitude &&
                pitch >= 1.3f * duration && pitchStep >= dt &&
                IndependentTravelAlong(current.grip - start.grip, current.head - start.head, forward) > -.05f;
        }

        public bool Sample(HandSample current, Transform origin, Collider trunk, RaycastHit mark, out RaycastHit contact, out float impactTime)
        {
            contact = default; impactTime = 0f;
            HandSample previous = last;
            last = current;
            float dt = current.time - previous.time;
            Vector3 step = current.tip - previous.tip, headStep = current.head - previous.head;
            if (!sampled || dt <= 0f || dt > .15f || step.magnitude > .07f + 5.5f * dt ||
                headStep.magnitude > .06f + 3f * dt || Vector3.Distance(current.grip, previous.grip) > .05f + 4f * dt)
            {
                sampled = true; movingSamples = 0; waitingForReturn = false;
                return false;
            }
            if (waitingForReturn)
            {
                Vector3 away = current.tip - impactTip;
                Vector3 headMovement = current.head - impactHead;
                if (IndependentTravelAlong(away, headMovement, returnAxis) >= ReturnTravel ||
                    IndependentTravelAlong(away, headMovement, outward) >= ReturnTravel)
                    waitingForReturn = false;
                return false;
            }
            float advance = IndependentTravel(step, headStep);
            if (advance < .18f * dt)
            {
                if (current.time - lastMotionTime > .09f) movingSamples = 0;
                return false;
            }
            Vector3 path = previous.tip - start.tip;
            if (movingSamples == 0 || previous.time - lastMotionTime > .09f || current.time - start.time > .50f ||
                Vector3.Dot(step, path) < -.2f * step.magnitude * path.magnitude)
            { start = previous; movingSamples = 0; }
            lastMotionTime = current.time;
            movingSamples++;
            // Two consecutive movements establish a stroke. At low frame rates
            // the second segment can already pass through the bark.
            if (!trunk || movingSamples < 2 || advance < .45f * dt) return false;

            if (mark.collider == trunk)
            {
                Vector3 toTree = Vector3.ProjectOnPlane(origin.InverseTransformPoint(mark.point) - current.head, Vector3.up);
                Vector3 forward = toTree.normalized;
                if (toTree.sqrMagnitude <= 1.45f * 1.45f && FlickedTowardTree(previous, current, forward))
                {
                    contact = mark;
                    impactTime = Time.time;
                    WaitForReturn(current.tip, current.head, forward);
                    return true;
                }
            }

            // Transform both ends with the same origin. Locomotion or a snap turn
            // cannot sweep a stationary controller through the tree.
            Vector3 from = origin.TransformPoint(previous.tip);
            Vector3 sweep = origin.TransformVector(step);
            float length = sweep.magnitude;
            if (length <= .00001f) return false;
            bool forwardHit = trunk.Raycast(new Ray(from, sweep / length), out var hit, length + .12f);
            Vector3 travel = current.tip - start.tip, headTravel = current.head - start.head;
            Vector3 inward = forwardHit
                ? -origin.InverseTransformDirection(Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized)
                : Vector3.zero;
            forwardHit = forwardHit && IndependentTravelAlong(step, headStep, inward) >= .18f * dt &&
                IndependentTravelAlong(travel, headTravel, inward) >= MinInwardTravel;
            float fraction = forwardHit ? Mathf.Clamp01(hit.distance / length) : 1f;
            if (!forwardHit)
            {
                // A rising edge can travel parallel to the bark. Probe across the bark
                // at this height so the mark lands on the actual trunk surface.
                if (IndependentTravelAlong(travel, headTravel, Vector3.up) < .12f ||
                    IndependentTravelAlong(step, headStep, Vector3.up) < .4f * dt ||
                    travel.y < .55f * travel.magnitude) return false;
                Vector3 tipWorld = from + sweep;
                Vector3 radial = Vector3.ProjectOnPlane(tipWorld - trunk.bounds.center, Vector3.up).normalized;
                const float probeOffset = .22f, barkTolerance = .12f;
                if (radial.sqrMagnitude < .5f ||
                    !trunk.Raycast(new Ray(tipWorld + radial * probeOffset, -radial), out hit, probeOffset + barkTolerance) ||
                    hit.distance < probeOffset - barkTolerance || Vector3.Dot(hit.normal, radial) < .45f) return false;
                inward = -origin.InverseTransformDirection(hit.normal);
                if (Vector3.Dot(travel, inward) < -.06f) return false;
            }
            Vector3 tip = previous.tip + fraction * step;
            Vector3 grip = Vector3.Lerp(previous.grip, current.grip, fraction);
            Vector3 head = previous.head + fraction * headStep;
            float elapsed = previous.time + dt * fraction - start.time;
            if (elapsed < .06f || IndependentTravel(tip - start.tip, head - start.head) < MinTipTravel ||
                IndependentTravel(grip - start.grip, head - start.head) < MinGripTravel ||
                (forwardHit && IndependentTravelAlong(tip - start.tip, head - start.head, inward) < MinInwardTravel)) return false;

            contact = hit;
            impactTime = Time.time - (1f - fraction) * Time.deltaTime;
            WaitForReturn(tip, head, inward);
            return true;
        }
    }

    public bool TrackHands(Chapter2Player player, Collider trunk, out RaycastHit contact, out float impactTime)
    {
        contact = default; impactTime = 0f;
        if (!player.TryGetTrackedHeadPosition(out var head) || !player.TryGetHandPose(XRNode.RightHand, out var hand))
        {
            ResetTrackedMotion();
            SetTrackingHidden(true);
            return false;
        }
        if (transform.parent != player.transform) transform.SetParent(player.transform, false);
        Quaternion rotation = hand.rotation * GripRotation;
        transform.SetLocalPositionAndRotation(hand.position - rotation * Vector3.Scale(localGrip, transform.localScale), rotation);
        SetTrackingHidden(false);
        if (Time.timeScale <= 0f)
        {
            ResetTrackedMotion();
            return false;
        }
        float now = Time.unscaledTime;
        var sample = new HandSample { grip = hand.position, head = head, time = now,
            tip = player.transform.InverseTransformPoint(bladeTip.position) };
        // Keep sampling the real hand through the animation so its return can rearm the next stroke.
        Collider availableTrunk = trackedSwing == TrackedSwing.Idle && now >= nextMotionHit ? trunk : null;
        bool swung = rightStroke.Sample(sample, player.transform, availableTrunk, cutMarkHit, out var target, out float inputTime);
        if (trackedSwing != TrackedSwing.Idle) return FollowThrough(trunk, out contact, out impactTime);
        if (!swung) return false;
        nextMotionHit = now + .38f;
        swingStart = new Pose(bladeTip.position, transform.rotation);
        swingTarget = target;
        barkRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, -target.normal), Vector3.up)
            * Quaternion.AngleAxis(22f, Vector3.forward);
        swingStarted = Time.time;
        swingInputTime = inputTime;
        trackedSwing = TrackedSwing.ToBark;
        return false;
    }

    bool FollowThrough(Collider trunk, out RaycastHit contact, out float impactTime)
    {
        contact = default; impactTime = 0f;
        if (trackedSwing == TrackedSwing.Returning)
        {
            float t = Mathf.SmoothStep(0f, 1f, (Time.time - swingStarted) / .16f);
            SetTipPose(Vector3.Lerp(swingTarget.point, bladeTip.position, t), Quaternion.Slerp(barkRotation, transform.rotation, t));
            if (t >= 1f) trackedSwing = TrackedSwing.Idle;
            return false;
        }
        if (!trunk || swingTarget.collider != trunk)
        {
            ResetTrackedMotion();
            return false;
        }
        float progress = Mathf.Clamp01((Time.time - swingStarted) / .10f);
        Vector3 tip = Vector3.Lerp(swingStart.position, swingTarget.point, progress);
        float lift = Mathf.Min(.07f, Vector3.Distance(swingStart.position, swingTarget.point) * .2f);
        tip.y += 4f * progress * (1f - progress) * lift;
        SetTipPose(tip, Quaternion.Slerp(swingStart.rotation, barkRotation, progress));
        if (progress < 1f) return false;

        contact = swingTarget; impactTime = swingInputTime;
        LastContactError = Vector3.Distance(bladeTip.position, contact.point);
        swingStarted = Time.time;
        trackedSwing = TrackedSwing.Returning;
        return true;
    }

    void SetTipPose(Vector3 point, Quaternion rotation)
    {
        transform.rotation = rotation;
        transform.position += point - bladeTip.position;
    }

    void ResetTrackedMotion()
    {
        rightStroke = default;
        trackedSwing = TrackedSwing.Idle;
        nextMotionHit = 0f;
    }

    void SetTrackingHidden(bool hidden)
    {
        if (hiddenForTracking == hidden) return;
        hiddenForTracking = hidden;
        RefreshTrackingVisibility();
    }

    internal void RefreshTrackingVisibility()
    {
        foreach (var part in GetComponentsInChildren<Renderer>(true))
            part.forceRenderingOff = hiddenForTracking;
    }

    public void RestoreDesktopGrip()
    {
        if (transform.parent != homeParent)
        {
            transform.SetParent(homeParent, false);
            transform.SetLocalPositionAndRotation(homePosition, homeRotation);
        }
        SetTrackingHidden(false);
        ResetTrackedMotion();
    }
    void OnDisable()
    {
        if (homeParent) RestoreDesktopGrip();
    }
    public void TrackedImpact(RaycastHit contact)
    {
        Impacts++;
        ShowImpact(contact);
    }
    public IEnumerator Swing(RaycastHit contact, Action impact)
    {
        IsSwinging = true;
        Vector3 start = transform.position;
        Quaternion startRotation = transform.rotation;
        Vector3 raised = start + transform.parent.up * .25f + transform.parent.right * .12f - transform.parent.forward * .13f;
        Quaternion raisedRotation = startRotation * Quaternion.Euler(-28, 0, -28);
        // The forged edge points along local -X. Its tip lands on the real trunk mesh.
        Quaternion hitRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, -contact.normal), Vector3.up);
        Vector3 localTip = transform.InverseTransformPoint(bladeTip.position);
        Vector3 hitPosition = contact.point - hitRotation * Vector3.Scale(localTip, transform.lossyScale);
        for (float t = 0; t < 1; t += Time.deltaTime / .22f) { transform.SetPositionAndRotation(Vector3.Lerp(start, raised, t), Quaternion.Slerp(startRotation, raisedRotation, t)); yield return null; }
        for (float t = 0; t < 1; t += Time.deltaTime / .20f) { float u = t * t; transform.SetPositionAndRotation(Vector3.Lerp(raised, hitPosition, u), Quaternion.Slerp(raisedRotation, hitRotation, u)); yield return null; }
        transform.SetPositionAndRotation(hitPosition, hitRotation); LastContactError = Vector3.Distance(bladeTip.position, contact.point); Impacts++;
        ShowImpact(contact); impact?.Invoke();
        yield return new WaitForSeconds(.1f);
        for (float t = 0; t < 1; t += Time.deltaTime / .28f)
        {
            transform.position = Vector3.Lerp(hitPosition, transform.parent.TransformPoint(homePosition), Mathf.SmoothStep(0, 1, t));
            transform.rotation = Quaternion.Slerp(hitRotation, transform.parent.rotation * homeRotation, t); yield return null;
        }
        transform.localPosition = homePosition; transform.localRotation = homeRotation; IsSwinging = false;
    }
    public void PlaceCutMark(RaycastHit hit)
    {
        cutMarkHit = hit;
        if (!scar)
        {
            scar = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            scar.name = "Fresh axe notch";
            var shape = scar.GetComponent<Collider>(); shape.enabled = false; Destroy(shape);
            scar.GetComponent<Renderer>().sharedMaterial = cutWood;
        }
        scar.SetParent(hit.collider.transform, true);
        scar.SetPositionAndRotation(hit.point + hit.normal * .012f,
            Quaternion.LookRotation(hit.normal, Vector3.up) * Quaternion.Euler(0, 0, -12));
        SizeCutMark();
    }

    void SizeCutMark()
    {
        float cuts = Mathf.Min(Impacts, 10);
        // Compensate for the authored tree's vertical scaling.
        var scale = scar.parent.lossyScale;
        scar.localScale = new Vector3((.20f + cuts * .025f) / scale.x,
            (.045f + cuts * .004f) / scale.y, .012f / scale.z);
    }

    void ShowImpact(RaycastHit hit)
    {
        if (!scar) PlaceCutMark(hit);
        else SizeCutMark();
        if (!chips)
        {
            var debris = new GameObject("Flying wood chips"); chips = debris.AddComponent<ParticleSystem>();
            var main = chips.main; main.playOnAwake = false; main.loop = false; main.startLifetime = .5f; main.startSpeed = 1.8f; main.startSize = .035f; main.gravityModifier = 1; main.maxParticles = 80; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = chips.emission; emission.enabled = false; var shape = chips.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 40; shape.radius = .07f;
            var renderer = chips.GetComponent<ParticleSystemRenderer>(); renderer.renderMode = ParticleSystemRenderMode.Mesh; renderer.mesh = scar.GetComponent<MeshFilter>().sharedMesh; renderer.sharedMaterial = cutWood;
        }
        chips.transform.SetPositionAndRotation(hit.point + hit.normal * .04f, Quaternion.LookRotation(hit.normal + Vector3.up * .5f)); chips.Emit(14);
    }
    void OnDestroy() { if (scar) Destroy(scar.gameObject); if (chips) Destroy(chips.gameObject); }
}
