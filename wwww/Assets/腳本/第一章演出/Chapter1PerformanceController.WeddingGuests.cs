using System.Collections;
using UnityEngine;
using UnityEngine.XR;

public partial class Chapter1PerformanceController
{
    [Header("第一杯喜酒")]
    [SerializeField] private Transform weddingElder;
    [SerializeField] private Transform weddingBride;
    [SerializeField] private Avatar weddingBrideAvatar;
    [SerializeField] private GameObject weddingFeastModel;
    [SerializeField] private GameObject weddingFeastDishes;
    [SerializeField] private GameObject bambooCupModel;
    [SerializeField] private GameObject cupStandModel;
    [SerializeField] private Material cupStandMaterial;
    [SerializeField] private Mesh cupHandMesh;
    [SerializeField] private Mesh fishHandMesh;
    [SerializeField] private Chapter1WeddingFishPlate weddingFishPlateModel;
    [SerializeField] private Material cupHandSkin;
    [SerializeField] private Material carrySleeveFabric;
    private GameObject playerCarryHand;
    private const float PlayerCupHeight = .19f;
    private const float CupGripHeight = PlayerCupHeight * .46f;

    private const string ElderName = "木屋旁的長輩";
    private const string GroomRequest = "你來啦！今天是我們的婚禮，能幫我給客人送酒、分烤魚嗎？";
    private const string ElderInvitation = "謝謝你。這裡給你留個位子，等一下來跟我們跳。";
    private const string BrideToast = "這杯我想和新郎一起喝。謝謝你跑這一趟！";
    private const string ChildFish = "好香！我把烤魚分一半給妹妹。";

    private string WeddingReceiverLabel(Transform receiver, bool wine)
    {
        if (receiver)
        {
            if (receiver == weddingBride) return "新娘";
            if (receiver == weddingElder) return "長輩";
            if (receiver == groomActor) return "新郎";
            if (receiver.name.Contains("小孩")) return "孩子";
        }
        return wine ? "賓客" : "族人";
    }

    private Chapter1WeddingGuestPose groomPose, elderPose, bridePose;
    private Transform feastBowl, feastCup;
    private BoxCollider feastTable;
    private Vector3 cupRestPoint;
    private float greetingUntil;
    private bool weddingPrimaryPressed, weddingReturnPressed;
    private bool FirstCupPending => weddingElder && !deliveredWineTargets.Contains(weddingElder.GetInstanceID());
    private bool WeddingActionPlaying => interactionAnimationRunning || physicalDeliveryAnimating || danceRoutineRunning;
    private bool WeddingGuidanceQuiet => WeddingActionPlaying || policeSequenceStarted;

    private enum WeddingAction { None, TakeWine, TakeFood, GiveWine, GiveFood, JoinDance }

    [Tooltip("從舞圈外緣或任何一位舞者起算的水平加入距離。")]
    [SerializeField, Min(.5f)] private float danceJoinReach = 16f;

    private bool IsWithinWeddingCircle()
    {
        Vector3 player = GetCurrentPlayerPosition();
        Vector3 center = danceCenter ? danceCenter.position : GetFireCenterPosition();
        if (GetFlatDistance(player, center) <= weddingCircleRadius + danceJoinReach) return true;
        foreach (var dancer in weddingCrowdDancers)
            if (dancer && dancer.IsActivelyDancing && GetFlatDistance(player, dancer.transform.position) <= danceJoinReach)
                return true;
        return false;
    }

    // Both the key press and the heading use the distance to the accessible surface of the prop.
    private WeddingAction NearbyWeddingAction()
    {
        if (!IsFreeExplorationActive() || physicalDeliveryAnimating || interactionAnimationRunning || danceRoutineRunning)
            return WeddingAction.None;
        Vector3 player = GetCurrentPlayerPosition();
        if (carriedWeddingItem != WeddingCarryItem.None)
        {
            bool wine = carriedWeddingItem == WeddingCarryItem.Wine;
            Transform receiver = GetDesignatedPhysicalDeliveryTarget(wine);
            if (receiver && GetFlatDistance(player, receiver.position) <= Mathf.Max(.5f, physicalDeliveryRange))
                return wine ? WeddingAction.GiveWine : WeddingAction.GiveFood;
            return WeddingAction.None;
        }
        if (AreWineAndFoodTasksComplete()) return CanUseDanceInteraction() ? WeddingAction.JoinDance : WeddingAction.None;
        if (!weddingPickupPropsReady) return WeddingAction.None;
        float wineDistance = deliveredWineCount < Mathf.Max(1, wineTargetCount)
            ? GetPhysicalPickupDistance(ResolvePhysicalPickupPoint(true), player) : float.PositiveInfinity;
        float foodDistance = sharedFoodCount < Mathf.Max(1, foodTargetCount)
            ? GetPhysicalPickupDistance(ResolvePhysicalPickupPoint(false), player) : float.PositiveInfinity;
        if (Mathf.Min(wineDistance, foodDistance) > Mathf.Max(.5f, physicalPickupRange)) return WeddingAction.None;
        return wineDistance <= foodDistance ? WeddingAction.TakeWine : WeddingAction.TakeFood;
    }

    private void StageWeddingHosts()
    {
        Transform view = GetPlayerViewTransform();
        if (!weddingElder || !groomActor || !view || groomPose) return;
        // Place the player on the same terrain the walking controller will use,
        // before framing the couple and fading up from black.
        if (playerRoot)
            playerRoot.position = GetSafeGuidedRootPosition(playerRoot, playerRoot.position, playerRoot.position);
        Animator groomAnimator = groomActor.GetComponentInChildren<Animator>();
        Animator elderAnimator = weddingElder.GetComponentInChildren<Animator>();
        if (!groomAnimator || !elderAnimator) return;

        if (!elderAnimator.runtimeAnimatorController) elderAnimator.runtimeAnimatorController = groomAnimator.runtimeAnimatorController;
        PlayAnimatorStateIfAvailable(groomActor, deliveryTargetIdleStateName);
        PlayAnimatorStateIfAvailable(weddingElder, deliveryTargetIdleStateName);
        groomAnimator.Update(0f);
        elderAnimator.Update(0f);
        groomPose = groomActor.gameObject.AddComponent<Chapter1WeddingGuestPose>();
        elderPose = weddingElder.gameObject.AddComponent<Chapter1WeddingGuestPose>();

        // Use the authored entrance direction even if the headset is turned during loading.
        Transform entrance = playerRoot ? playerRoot : view;
        Vector3 ahead = Vector3.ProjectOnPlane(entrance.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, ahead);
        Vector3 place = entrance.position + (ahead * 1.55f - right * .055f) * groomPose.Height;
        place.y = groomActor.position.y;
        groomActor.position = place;
        groomActor.rotation = GetReceiverRotationFacingPosition(groomActor, view.position);
        var look = groomActor.GetComponent<NPCNaturalLookAt>();
        if (look) look.enabled = false;
        EnsureDeliveryTargetGrounding(groomActor, new[] { groomAnimator });
        groomPose.Face(view.position - groomActor.position);
        if (weddingBride) StageBrideAndFeast(view, ahead, right);

        weddingElder.rotation = GetReceiverRotationFacingPosition(weddingElder, view.position);
        elderPose.Face(view.position - weddingElder.position);
        PrepareGuestBodyColliders();
        StageWeddingGuestWalks(ahead, right);
        if (feastBowl && feastCup && bridePose)
        {
            // Keep the two paths in the same order as the couple at the entrance.
            bool groomTakesBowl = Vector3.Dot(groomActor.position - weddingBride.position,
                feastBowl.position - feastCup.position) > 0f;
            Vector3 facing = Quaternion.AngleAxis(-16f, Vector3.up) * ahead;
            groomPose.StandByFeast(groomTakesBowl ? feastBowl : feastCup, facing);
            bridePose.StandByFeast(groomTakesBowl ? feastCup : feastBowl, facing, wearsShawl: true);
        }
        RememberWeddingPlace(weddingElder);
        if (!cupStandModel) return;
        float height = elderPose.Height;
        GameObject stand = CreateWeddingProp(cupStandModel, cupStandMaterial, "WeddingCupTable", height * .49f);
        Vector3 courtyard = Vector3.ProjectOnPlane(GetFireCenterPosition() - weddingElder.position, Vector3.up).normalized;
        Vector3 towardStand = Quaternion.AngleAxis(42f, Vector3.up) * courtyard;
        Vector3 basePoint = weddingElder.position + towardStand * (.36f * height);
        if (TryGetIncidentSurfaceY(basePoint, out float floor)) basePoint.y = floor;
        stand.transform.SetPositionAndRotation(basePoint, Quaternion.LookRotation(towardStand));
        // The middle board has a flat top. Dancers and ground probes should only encounter the floor.
        cupRestPoint = basePoint + Vector3.up * (height * .49f);
    }

    private void StageWeddingGuestWalks(Vector3 ahead, Vector3 right)
    {
        int slot = 0;
        Vector3 center = GetFireCenterPosition();
        foreach (var guest in guestStandingHeights)
        {
            Transform actor = guest.Key;
            bool host = actor == groomActor || actor == weddingBride;
            Vector3 inward = Vector3.ProjectOnPlane(center - actor.position, Vector3.up).normalized;
            Vector3 direction;
            if (host) direction = -ahead + (actor == groomActor ? -right : right) * .32f;
            else if (actor == weddingElder) direction = Quaternion.AngleAxis(-50f, Vector3.up) * inward;
            else
            {
                direction = Vector3.Cross(Vector3.up, inward);
                // Walk away from the closest guest. The two food and wine pockets
                // share a stretch of path outside the dance circle.
                float closest = float.PositiveInfinity;
                foreach (var other in guestStandingHeights)
                {
                    if (other.Key == actor) continue;
                    Vector3 separation = Vector3.ProjectOnPlane(actor.position - other.Key.position, Vector3.up);
                    if (separation.sqrMagnitude >= closest) continue;
                    closest = separation.sqrMagnitude;
                    direction = Vector3.Cross(Vector3.up, inward);
                    if (Vector3.Dot(direction, separation) < 0f) direction = -direction;
                }
            }
            var pose = actor.GetComponent<Chapter1WeddingGuestPose>();
            if (!pose) pose = actor.gameObject.AddComponent<Chapter1WeddingGuestPose>();
            Chapter1WeddingCrowdDetail.Stage(actor, actor.GetComponentInChildren<Animator>());
            Vector3 facing = host || actor == weddingElder ? pose.Forward : GetReceiverVisualForward(actor);
            float range = host ? .64f : actor == weddingElder ? .22f : .44f;
            Vector3 offset = direction.normalized * guest.Value * range;
            pose.BeginWeddingWalk(this, offset, facing, host ? facing : inward, slot++);
            var look = actor.GetComponent<NPCNaturalLookAt>();
            if (look) look.enabled = false;
        }
    }

    internal void GroundWeddingHost(Chapter1IncidentRig rig)
    {
        if (TryGetIncidentSurfaceY(rig.transform.position, out float floor)) rig.Ground(floor);
    }

    internal bool HoldWeddingWalk(Transform actor)
    {
        if ((actor == groomActor || actor == weddingBride) && (!IsFreeExplorationActive() || Time.time < greetingUntil))
            return true;
        if (danceRoutineRunning) return true;
        if (actor == groomActor && groomPose && weddingBride)
        {
            bool approachingBride = carriedWeddingItem == WeddingCarryItem.Wine && activeDeliveryTarget == weddingBride
                && GetFlatDistance(GetCurrentPlayerPosition(), weddingBride.position) < physicalDeliveryRange * 1.8f;
            if (approachingBride || ((physicalDeliveryAnimating || interactionAnimationRunning) && walkingConversationGuest == weddingBride))
            {
                var eye = GetPlayerViewTransform();
                return !eye || !groomPose.MakeRoomForToast(eye.position, weddingBride.position);
            }
            groomPose.EndToastVisit();
        }
        if (physicalDeliveryAnimating || interactionAnimationRunning)
            return !walkingConversationGuest || actor == walkingConversationGuest;
        if (carriedWeddingItem == WeddingCarryItem.None || actor != activeDeliveryTarget) return false;
        return GetFlatDistance(actor.position, GetCurrentPlayerPosition()) < physicalDeliveryRange + 1f;
    }

    internal bool GuestWouldApproachPlayer(Vector3 from, Vector3 to, float height)
    {
        Vector3 player = GetCurrentPlayerPosition();
        float next = GetFlatDistance(to, player);
        return next < height * .56f && next < GetFlatDistance(from, player);
    }

    private void StageBrideAndFeast(Transform view, Vector3 ahead, Vector3 right)
    {
        Animator animator = weddingBride.GetComponentInChildren<Animator>();
        if (!animator) return;
        if (weddingBrideAvatar) animator.avatar = weddingBrideAvatar;
        // Character imports use different units. Match the couple by their rig heights.
        Animator groomAnimator = groomActor.GetComponentInChildren<Animator>();
        if (!(normalizeWeddingNpcProportions && MatchForestStature(weddingBride, animator, false))
            && TryGetAnimatorRigHeight(animator, out float brideHeight) && brideHeight > .01f
            && TryGetAnimatorRigHeight(groomAnimator, out float groomHeight))
            weddingBride.localScale *= .95f * groomHeight / brideHeight;
        animator.applyRootMotion = false;
        animator.runtimeAnimatorController = groomAnimator.runtimeAnimatorController;
        PlayAnimatorStateIfAvailable(weddingBride, deliveryTargetIdleStateName);
        animator.Update(0f);
        float height = groomPose.Height;
        weddingBride.position = groomActor.position + (right * .52f + ahead * .055f) * height;
        weddingBride.rotation = GetReceiverRotationFacingPosition(weddingBride, view.position);
        EnsureDeliveryTargetGrounding(weddingBride, new[] { animator });
        bridePose = weddingBride.gameObject.AddComponent<Chapter1WeddingGuestPose>();
        bridePose.Face(view.position - weddingBride.position);
        // The delivery system restores each receiver before the dance and the incident.
        // Keep the bride at her staged entrance mark, at the height set for this couple.
        RememberWeddingPlace(weddingBride);
        PrepareCoupleNames();
        if (!InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid && playerController is PCPlayerController desktop
            && groomPose.Head && bridePose.Head)
            desktop.SetInitialLookAt((groomPose.Head.position + bridePose.Head.position) * .5f - Vector3.up * (.15f * height));

        if (!weddingFeastModel) return;
        Vector3 spot = groomActor.position + (right * 1.13f + ahead * .82f) * height;
        if (TryGetIncidentSurfaceY(spot, out float floor)) spot.y = floor;
        Transform feast = Instantiate(weddingFeastModel, spot,
            Quaternion.LookRotation(Quaternion.AngleAxis(-16f, Vector3.up) * ahead)
            * weddingFeastModel.transform.localRotation).transform;
        feast.localScale *= height / 1.7f;
        // The imported mesh also contains the tall canopy. Fit only the
        // bamboo table, in its rotated frame, down through the sloped ground.
        feastTable = feast.gameObject.AddComponent<BoxCollider>();
        feastTable.center = new Vector3(0f, .225f, 0f);
        feastTable.size = new Vector3(2.24f, 1.17f, .69f);
        if (weddingTracking) weddingTracking.FeastTable = feastTable;
        if (weddingFeastDishes) Instantiate(weddingFeastDishes, feast, false);
        feastBowl = feast.Find("FeastBowl");
        feastCup = feast.Find("FeastCup");
        FillWeddingCup(feastCup, true);
        FillWeddingCup(feast.Find("FeastGuestCup1"), true);
        FillWeddingCup(feast.Find("FeastGuestCup2"), true);
    }

    private GameObject CreatePlayerCup()
    {
        Renderer reference = ceremonyCup ? ceremonyCup.GetComponentInChildren<Renderer>() : null;
        GameObject cup = CreateWeddingProp(bambooCupModel, reference ? reference.sharedMaterial : null, "WeddingBambooCup", PlayerCupHeight);
        FillWeddingCup(cup.transform);
        Mesh hand = weddingTracking && weddingTracking.HasHeadset ? weddingTracking.CupGrip(cupHandMesh) : cupHandMesh;
        AttachCarryHand(cup.transform, hand, "握竹杯的右手", Vector3.up * CupGripHeight);
        return cup;
    }

    private GameObject CreatePlayerFish()
    {
        var grip = new GameObject("Chapter1_Food_PhysicalCarry");
        Transform fish = Instantiate(foodCarryTemplate, grip.transform, false).transform;
        fish.gameObject.SetActive(true);
        PrepareHeldProp(fish.gameObject);
        // The imported fish is 0.987 units long. The exposed end of its skewer
        // runs diagonally through this point in the model's local coordinates.
        Vector3 shaft = new Vector3(.034f, -.399f, -.205f);
        fish.localScale = Vector3.one * .39f;
        fish.localRotation = Quaternion.Euler(-22f, -32f, 7f);
        Vector3 palm = Quaternion.Euler(0f, 32f, 0f) * new Vector3(-.004f, 0f, -.025f);
        fish.localPosition = palm - fish.localRotation * Vector3.Scale(shaft, fish.localScale);
        AttachCarryHand(grip.transform, fishHandMesh, "握烤魚竹籤的右手", Vector3.zero);
        return grip;
    }

    private Chapter1WeddingFishPlate PrepareFishPlate(Transform receiver)
    {
        if (!weddingFishPlateModel || !guestStandingHeights.TryGetValue(receiver, out float height)) return null;
        var animator = receiver.GetComponentInChildren<Animator>();
        if (!animator) return null;
        var plate = Instantiate(weddingFishPlateModel);
        plate.name = "WeddingFishPlate";
        plate.RightHandHoldsCup = receiver == weddingBride && bridePose && bridePose.Cup;
        if (plate.Prepare(animator, height))
        {
            plate.transform.SetParent(receiver, true);
            return plate;
        }
        Destroy(plate.gameObject);
        return null;
    }

    private IEnumerator ServeFishOnPlate(Transform grip, Chapter1WeddingFishPlate plate)
    {
        Transform eye = GetPlayerViewTransform();
        Transform fish = grip.GetChild(0);
        // Let the guest turn and bring the dish into view while the player still holds the skewer.
        for (float elapsed = 0f; elapsed < .60f; elapsed += Time.deltaTime)
        {
            if (eye) PositionWeddingGrip(eye, Vector3.zero);
            yield return null;
        }
        bool trackedHand = weddingTracking && weddingTracking.HasHeadset;
        if (trackedHand)
        {
            weddingTracking.Release(grip);
            playerCarryHand.SetActive(false);
        }
        Vector3 start = fish.position;
        Quaternion rotation = fish.rotation;
        Vector3 skewer = fish.InverseTransformPoint(grip.position);
        fish.SetParent(plate.FishRest, true);
        Vector3 initialScale = fish.localScale;
        Vector3 handRelease = grip.position;
        Quaternion handRotation = grip.rotation;
        for (float elapsed = 0f; elapsed < .86f; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / .86f);
            fish.SetPositionAndRotation(Vector3.Lerp(start, plate.FishRest.position, t)
                + Vector3.up * (.06f * plate.transform.lossyScale.y * Mathf.Sin(Mathf.PI * t)),
                Quaternion.Slerp(rotation, plate.FishRest.rotation, t));
            fish.localScale = Vector3.Lerp(initialScale, Vector3.one, t);
            if (!trackedHand && t < .84f)
            {
                handRelease = fish.TransformPoint(skewer);
                grip.SetPositionAndRotation(handRelease, fish.rotation * Quaternion.Inverse(rotation) * handRotation);
            }
            else if (!trackedHand && eye)
            {
                float withdraw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.84f, 1f, t));
                Vector3 rest = eye.position + (eye.forward * .65f + eye.right * .68f - eye.up * .6f) * Chapter1PlayerScale.UnitsPerMetre;
                grip.position = Vector3.Lerp(handRelease, rest, withdraw);
            }
            yield return null;
        }
        fish.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        fish.localScale = Vector3.one;
    }

    private void AttachCarryHand(Transform prop, Mesh handMesh, string handName, Vector3 grip)
    {
        if (!handMesh || !cupHandSkin) return;
        prop.localScale = Vector3.one * Chapter1PlayerScale.UnitsPerMetre;
        playerCarryHand = new GameObject(handName, typeof(MeshFilter), typeof(MeshRenderer));
        Transform hand = playerCarryHand.transform;
        hand.SetParent(prop, false);
        hand.localPosition = grip;
        // Both props have a vertical grip. Turn the wrist back toward the
        // shoulder so the woven forearm sits in view behind the fingers.
        hand.localRotation = Quaternion.Euler(0f, 32f, 0f);
        playerCarryHand.GetComponent<MeshFilter>().sharedMesh = handMesh;
        playerCarryHand.GetComponent<MeshRenderer>().sharedMaterial = cupHandSkin;
        Chapter3RifleSleeve.AttachCuff(hand, false, handMesh, carrySleeveFabric);
    }

    private void PositionWeddingGrip(Transform view, Vector3 localGrip)
    {
        if (weddingTracking && weddingTracking.HasHeadset)
        {
            weddingTracking.Hold(physicalCarriedProp.transform, playerCarryHand.transform, carriedWeddingItem == WeddingCarryItem.Wine);
            return;
        }
        if (weddingTracking) weddingTracking.Release(physicalCarriedProp.transform);
        float scale = Chapter1PlayerScale.UnitsPerMetre;
        Vector3 grip = view.position + (view.forward * .62f + view.right * .26f - view.up * .23f) * scale;
        Quaternion rotation = Quaternion.Euler(0f, view.eulerAngles.y, 0f);
        grip += Chapter1PlayerScale.TableCorrection(feastTable, view.position, grip, .105f);
        physicalCarriedProp.transform.SetPositionAndRotation(grip - rotation * (localGrip * scale), rotation);
    }

    private GameObject CreateWeddingProp(GameObject model, Material finish, string propName, float height)
    {
        GameObject root = new GameObject(propName);
        Transform visual = Instantiate(model, root.transform, false).transform;
        Renderer[] parts = visual.GetComponentsInChildren<Renderer>();
        Bounds bounds = parts[0].bounds;
        foreach (Renderer part in parts)
        {
            bounds.Encapsulate(part.bounds);
            if (finish) part.sharedMaterial = finish;
        }
        float scale = height / Mathf.Max(.001f, bounds.size.y);
        Vector3 bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        visual.localPosition = (visual.position - bottom) * scale;
        visual.localScale *= scale;
        return root;
    }

    private void InvitePlayerToHelp()
    {
        greetingUntil = Time.time + ShowLine("新郎", GroomRequest, 4.4f);
        if (groomPose) groomPose.Beckon();
        if (bridePose) bridePose.Beckon();
    }

    private IEnumerator MakeRoomForPlayer()
    {
        yield return new WaitForSeconds(receiverDialoguePanSeconds + .2f);
        elderPose.Beckon();
        yield return StepBesideCupStand();
    }

    private IEnumerator StepBesideCupStand()
    {
        Vector3 remaining = Vector3.ProjectOnPlane(cupRestPoint - weddingElder.position, Vector3.up);
        float distance = remaining.magnitude - elderPose.Height * .22f;
        if (!cupStandModel || distance < elderPose.Height * .008f) yield break;
        yield return elderPose.StepAside(remaining.normalized * distance);
        RememberWeddingPlace(weddingElder);
    }

    private void RememberWeddingPlace(Transform actor)
    {
        if (deliveryNpcAuthoredTransforms.TryGetValue(actor.GetInstanceID(), out var place))
        {
            place.worldPosition = actor.position;
            place.worldRotation = actor.rotation;
            place.localScale = actor.localScale;
        }
    }

    private void LeaveBrideCupAtFeast()
    {
        if (!bridePose || !bridePose.Cup) return;
        Transform cup = bridePose.Cup;
        bridePose.AcceptCup(null);
        if (feastCup && TryGetVisibleBounds(feastCup, out Bounds rest))
        {
            cup.SetPositionAndRotation(new Vector3(rest.center.x, rest.min.y, rest.center.z), Quaternion.identity);
            feastCup.gameObject.SetActive(false);
        }
        else Destroy(cup.gameObject);
    }

    private void LeaveElderCupAtStand()
    {
        if (!elderPose || !elderPose.Cup || !cupStandModel) return;
        elderPose.Cup.position = cupRestPoint;
        elderPose.AcceptCup(null);
    }

}
