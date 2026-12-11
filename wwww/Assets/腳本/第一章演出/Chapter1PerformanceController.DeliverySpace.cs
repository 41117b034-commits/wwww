using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public partial class Chapter1PerformanceController
{
    readonly Dictionary<Transform,float> guestStandingHeights = new Dictionary<Transform,float>();
    private Transform walkingConversationGuest;
    private bool brideServingViewReady;
    static readonly float[] RetreatAngles = { 0f, 30f, -30f, 60f, -60f, 90f, -90f };

    void PrepareGuestBodyColliders()
    {
        foreach (var target in wineDeliveryTargets) AddGuestBodyCollider(GetDeliveryActorRoot(target));
        foreach (var target in foodDeliveryTargets) AddGuestBodyCollider(GetDeliveryActorRoot(target));
        AddGuestBodyCollider(groomActor);
        AddGuestBodyCollider(weddingBride);
        foreach (var dancer in weddingCrowdDancers)
            if (dancer) EnsureWeddingBody(dancer.transform);
    }

    void AddGuestBodyCollider(Transform actor)
    {
        if (!actor || guestStandingHeights.ContainsKey(actor)) return;
        float height = GetVisibleRigHeight(actor);
        if (height < .5f) return;
        guestStandingHeights.Add(actor, height);
        ChapterNpcBody.Ensure(actor, actor.GetComponentInChildren<Animator>(), height);
    }

    void EnsureWeddingBody(Transform actor)
    {
        ChapterNpcBody.Ensure(actor, actor.GetComponentInChildren<Animator>(), GetVisibleRigHeight(actor));
    }

    void EndWeddingGuestMovement()
    {
        if (foodDeliveryTargets != null)
            foreach (var guest in foodDeliveryTargets)
                if (guest && guest.GetComponentInChildren<Chapter1WeddingFishPlate>() is Chapter1WeddingFishPlate plate)
                {
                    plate.gameObject.SetActive(false);
                    Destroy(plate.gameObject);
                }
        foreach (var guest in guestStandingHeights)
            if (guest.Key) RememberWeddingPlace(guest.Key);
    }

    IEnumerator HoldWeddingConversationPosition(Transform receiver, Chapter1WeddingFishPlate fishPlate, bool bridalToast)
    {
        var motor = characterController;
        Transform eye = GetPlayerViewTransform();
        Transform actor = GetDeliveryActorRoot(receiver);
        walkingConversationGuest = actor;
        brideServingViewReady = true;
        if (!motor || !motor.enabled || !eye || !actor) yield break;
        bool restoreInput = playerController && playerController.enabled;
        if (playerController is PCPlayerController player) restoreInput &= player.MovementInputEnabled;
        if (restoreInput) SetPlayerMovementInput(false);
        if (!guestStandingHeights.TryGetValue(actor, out float height)) height = GetVisibleRigHeight(actor);
        Transform head = Chapter1WeddingRigBones.Resolve(actor.GetComponentInChildren<Animator>(), HumanBodyBones.Head, "Head");
        var desktop = InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid ? null : playerController as PCPlayerController;
        Vector3 offset = Vector3.ProjectOnPlane(eye.position - actor.position, Vector3.up);
        Vector3 outward = offset.sqrMagnitude > .01f ? offset.normalized : -GetReceiverVisualForward(actor);
        float distance = Mathf.Max(offset.magnitude, 2f, (fishPlate ? .97f : .76f) * height);
        // Stand on the approach side when it is open. Beside a second guest,
        // use the nearest clear angle from which the speaker's face is visible.
        if (bridalToast && feastBowl && feastCup)
        {
            Vector3 open = Vector3.ProjectOnPlane(actor.position - (feastBowl.position + feastCup.position) * .5f, Vector3.up);
            // Meet on the open side of the banquet, away from the hanging cloth and her neighbour.
            if (open.sqrMagnitude > .01f && (Vector3.Dot(outward, open.normalized) < .45f || WeddingGuestBlocksView(eye.position, actor)))
            {
                outward = open.normalized;
                if (groomActor)
                {
                    Vector3 away = Vector3.ProjectOnPlane(actor.position - groomActor.position, Vector3.up).normalized;
                    outward = (outward + away * .55f).normalized;
                }
            }
            distance = Mathf.Clamp(distance, height * .78f, height * .98f);
        }
        foreach (float angle in RetreatAngles)
        {
            Vector3 bearing = Quaternion.AngleAxis(angle, Vector3.up) * outward;
            Vector3 spot = actor.position + bearing * distance;
            if (!WeddingGuestBlocksView(spot, actor) && TryGetIncidentSurfaceY(spot, out _))
            {
                outward = bearing;
                break;
            }
        }
        Vector3 standingPoint = actor.position + outward * distance;
        brideServingViewReady = !bridalToast;
        do
        {
            Vector3 toSpot = Vector3.ProjectOnPlane(standingPoint - eye.position, Vector3.up);
            if (toSpot.sqrMagnitude > .035f * .035f)
                RetreatFromWeddingGuest(eye, motor, toSpot.normalized, Mathf.Min(toSpot.magnitude, height * 1.6f * Mathf.Min(Time.deltaTime, .06f)));
            if (bridalToast)
            {
                Vector3 remaining = Vector3.ProjectOnPlane(standingPoint - eye.position, Vector3.up);
                brideServingViewReady = remaining.sqrMagnitude < height * height * .0225f;
            }
            if (desktop)
            {
                Vector3 focus = head ? head.position - Vector3.up * (.09f * height) : actor.position + Vector3.up * (.78f * height);
                if (bridalToast && head) focus -= Vector3.up * (.08f * height);
                if (fishPlate && head) focus = Vector3.Lerp(head.position, fishPlate.transform.position, .54f)
                    - Vector3.up * (.024f * height);
                Vector3 look = Vector3.RotateTowards(eye.forward, (focus - eye.position).normalized, 155f * Mathf.Deg2Rad * Time.deltaTime, 0f);
                float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(eye.forward, Vector3.up), Vector3.ProjectOnPlane(look, Vector3.up), Vector3.up);
                desktop.transform.Rotate(Vector3.up, yaw, Space.World);
                // Set the movement controller's own pitch so its first free frame keeps this view.
                desktop.SetInitialLookAt(eye.position + look);
            }
            yield return null;
        } while (physicalDeliveryAnimating || interactionAnimationRunning);
        walkingConversationGuest = null;
        if (restoreInput && !policeSequenceStarted && IsFreeExplorationActive()) SetPlayerMovementInput(true);
    }

    bool WeddingGuestBlocksView(Vector3 spot, Transform speaker)
    {
        Vector3 sight = Vector3.ProjectOnPlane(speaker.position - spot, Vector3.up);
        float length = sight.magnitude;
        if (length < .01f) return false;
        Vector3 direction = sight / length;
        foreach (var guest in guestStandingHeights)
        {
            if (guest.Key == speaker || !guest.Key || !guest.Key.gameObject.activeInHierarchy) continue;
            Vector3 delta = Vector3.ProjectOnPlane(guest.Key.position - spot, Vector3.up);
            // A shoulder beside the eye can fill the edge of the picture even
            // when the ray to the speaker's face passes the other guest.
            float nearClearance = guest.Value * .51f + characterController.radius;
            if (delta.sqrMagnitude < nearClearance * nearClearance) return true;
            float along = Vector3.Dot(delta, direction);
            if (along > length) continue;
            float clearance = guest.Value * .25f + characterController.radius;
            if ((delta - direction * Mathf.Max(0f, along)).sqrMagnitude < clearance * clearance) return true;
        }
        return false;
    }

    void RetreatFromWeddingGuest(Transform eye, CharacterController motor, Vector3 outward, float step)
    {
        if (step <= 0f) return;
        if (outward.sqrMagnitude < .01f) outward = Vector3.back;
        Vector3 start = motor.transform.position;
        foreach (float angle in RetreatAngles)
        {
            Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * outward;
            // Test the next footstep. A table at the far end of a retreat must
            // not prevent taking the first step or sliding sideways around it.
            Vector3 destination = eye.position + direction * step;
            if (!TryGetIncidentSurfaceY(destination, out float floor) ||
                floor < motor.bounds.min.y - motor.stepOffset - step * Mathf.Tan(motor.slopeLimit * Mathf.Deg2Rad)) continue;
            if (Physics.SphereCast(eye.position, .12f, direction, out RaycastHit headHit, step, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && !headHit.transform.IsChildOf(motor.transform)) continue;
            motor.Move(direction * step);
            Vector3 moved = Vector3.ProjectOnPlane(motor.transform.position - start, Vector3.up);
            if (Vector3.Dot(moved, direction) > step * .15f) break;
        }
        motor.Move(Vector3.down * (step + motor.skinWidth));
    }
}
