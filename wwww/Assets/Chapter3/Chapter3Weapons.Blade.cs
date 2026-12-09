using UnityEngine;
using UnityEngine.XR;

public sealed partial class Chapter3Weapons
{
    const float BladeRadius = .065f;
    Collider[] bladeOverlaps = new Collider[24];
    Pose previousGrip;
    Vector3 previousRigPosition;
    Quaternion previousRigRotation;
    int bladeFrame = -1;
    float bladeSampleTime, contactTime, windowEnd = -1;
    Ray assistRay;
    Component lastContact, bufferedContact;
    InputDevice bladeDevice;
    TrackingOriginModeFlags bladeOrigin;

    void ResetBladeTracking()
    {
        bladeFrame = -1;
        windowEnd = -1;
        lastContact = bufferedContact = null;
        if (combat && combat.player) combat.player.ResetKnifeMotion();
    }

    void TrackBlade(Pose hand)
    {
        var player = combat.player;
        Transform rig = player.transform;
        var device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var origin = device.subsystem?.GetTrackingOriginMode() ?? TrackingOriginModeFlags.Unknown;
        float now = Time.unscaledTime;
        bool continuous = bladeFrame == Time.frameCount - 1 && now - bladeSampleTime <= .28f &&
            device == bladeDevice && origin == bladeOrigin &&
            (rig.position - previousRigPosition).sqrMagnitude < .25f && Quaternion.Angle(rig.rotation, previousRigRotation) < 20f;
        Pose local = new Pose(rig.InverseTransformPoint(hand.position), Quaternion.Inverse(rig.rotation) * hand.rotation);
        continuous &= (local.position - previousGrip.position).sqrMagnitude < .49f;
        if (!continuous)
        {
            ResetBladeTracking();
            queuedAttack = false;
            queuedKnifePose = null;
        }
        Vector3 scale = knife.lossyScale;
        Vector3 heel = ChapterHuntingKnife.TrackedRotation * Vector3.Scale(scale, ChapterHuntingKnife.BladeBase - KnifeGrip);
        Vector3 tip = ChapterHuntingKnife.TrackedRotation * Vector3.Scale(scale, ChapterHuntingKnife.BladeTip - KnifeGrip);
        if (continuous)
        {
            // Express the last grip in the current rig so locomotion never sweeps the blade.
            var from = new Pose(rig.TransformPoint(previousGrip.position), rig.rotation * previousGrip.rotation);
            float travel = Vector3.Distance(from.position, hand.position) +
                Quaternion.Angle(from.rotation, hand.rotation) * Mathf.Deg2Rad * tip.magnitude;
            if (travel > .002f)
            {
                Physics.SyncTransforms();
                int steps = Mathf.Max(1, Mathf.CeilToInt(travel / BladeRadius));
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    Vector3 grip = Vector3.Lerp(from.position, hand.position, t);
                    Quaternion rotation = Quaternion.Slerp(from.rotation, hand.rotation, t);
                    var contact = BladeContactAt(grip + rotation * heel, grip + rotation * tip);
                    if (!contact) continue;
                    lastContact = contact;
                    contactTime = now;
                    if (queuedAttack && !bufferedContact) bufferedContact = contact;
                    break;
                }
            }
        }
        bladeDevice = device; bladeOrigin = origin;
        previousGrip = local; previousRigPosition = rig.position; previousRigRotation = rig.rotation;
        bladeFrame = Time.frameCount; bladeSampleTime = now;
        if (lastContact && now - contactTime > .14f) lastContact = null;
        if (player.ReadBladeSwing(tip, lastContact)) RequestAttackAt(hand);
        if (windowEnd < 0) return;
        if (lastContact) ApplyBladeContact(lastContact, hand.position);
        if (windowEnd >= 0 && Time.time > windowEnd)
        {
            windowEnd = -1;
            ResolveKnifeAssist(assistRay, true);
        }
    }

    Component BladeContactAt(Vector3 heel, Vector3 tip)
    {
        int count;
        while ((count = Physics.OverlapCapsuleNonAlloc(heel, tip, BladeRadius, bladeOverlaps, ~0,
                   QueryTriggerInteraction.Collide)) == bladeOverlaps.Length)
            System.Array.Resize(ref bladeOverlaps, bladeOverlaps.Length * 2);
        Component result = null;
        float best = float.PositiveInfinity;
        Vector3 axis = tip - heel;
        for (int i = 0; i < count; i++)
        {
            var shape = bladeOverlaps[i];
            var companionZone = shape.GetComponent<Chapter3CompanionHitZone>();
            if (shape.isTrigger && !companionZone) continue;
            Component actor = shape.GetComponentInParent<Chapter3Enemy>();
            if (actor is Chapter3Enemy enemy && (enemy.Defeated || !combat.Enemies.Contains(enemy))) continue;
            if (!actor)
            {
                var friend = shape.GetComponentInParent<Chapter3CompanionReaction>();
                if (friend && (!friend.HasPoseHitZones || companionZone)) actor = friend;
            }
            if (!actor && combat.SchoolEncounter)
            {
                var teacher = shape.GetComponentInParent<Chapter3SchoolCrowdActor>();
                var campus = combat.SchoolEncounter.CampusAmbient;
                if (teacher && campus && campus.IsLivingSupportTeacher(teacher)) actor = teacher;
            }
            if (!actor) continue;
            float t = Mathf.Clamp01(Vector3.Dot(shape.bounds.center - heel, axis) / axis.sqrMagnitude);
            var point = shape.ClosestPoint(heel + t * axis);
            float distance = (point - heel).sqrMagnitude;
            if (distance >= best || BlockedBlade(heel, point, actor.transform) ||
                BlockedBlade(combat.player.view.transform.position, point, actor.transform)) continue;
            result = actor;
            best = distance;
        }
        return result;
    }

    bool BlockedBlade(Vector3 from, Vector3 to, Transform actor)
    {
        Vector3 delta = to - from;
        return delta.sqrMagnitude > .000001f && combat.Trace(from, delta.normalized, delta.magnitude, out var hit) &&
            !hit.collider.transform.IsChildOf(actor);
    }

    void BeginBladeContact(Ray ray)
    {
        assistRay = ray;
        windowEnd = Time.time + .38f;
        var contact = bufferedContact ? bufferedContact : lastContact;
        bufferedContact = null;
        if (contact) ApplyBladeContact(contact, ray.origin);
    }

    void ApplyBladeContact(Component contact, Vector3 grip)
    {
        if (!contact.gameObject.activeInHierarchy) return;
        if (contact is Chapter3Enemy enemy && !enemy.Defeated)
        {
            int health = enemy.Health;
            enemy.Hit(60, grip);
            if (enemy.Health == health) return;
            Notice("獵刀命中");
        }
        else if (contact is Chapter3CompanionReaction companion) companion.KnifeHit();
        else if (contact is Chapter3SchoolCrowdActor teacher && combat.SchoolEncounter &&
                 combat.SchoolEncounter.CampusAmbient.HitSupportTeacher(teacher, 60, grip, out bool down))
            Notice(down ? "獵刀命中，交戰教師倒下" : "獵刀命中交戰教師");
        else return;
        lastContact = null;
        windowEnd = -1;
    }
}
