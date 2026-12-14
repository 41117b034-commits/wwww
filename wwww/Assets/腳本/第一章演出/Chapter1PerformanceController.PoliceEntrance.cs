using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class Chapter1PerformanceController
{
    private void CancelOpeningForPoliceIncident()
    {
        foreach (Chapter1EyeOpening opening in Object.FindObjectsByType<Chapter1EyeOpening>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (opening.chapterController == null || opening.chapterController == this)
                opening.FinishForPoliceIncident();
        }
    }

    private bool weddingEntranceDance;
    public bool WeddingDanceHasStopped => policeSequenceStarted && !weddingEntranceDance;

    private Vector3 WeddingStagePoint(float x, float z, float height)
    {
        return weddingDramaCenter + new Vector3(x, 0f, z) * height;
    }

    private Vector3 WeddingGuestViewGround(float height) => WeddingStagePoint(-3.70f, -1.32f, height);

    private void SetWeddingWitness(Vector3 spot, Vector3 focus, float height, float fieldOfView, float eyeHeight = .91f)
    {
        if (!incidentCameraPoseLock) return;
        if (TryGetIncidentSurfaceY(spot, out float floor)) spot.y = floor;
        incidentCameraPoseLock.Witness(spot + Vector3.up * (eyeHeight * height), focus);
        var camera = incidentCameraView.GetComponent<Camera>();
        if (camera && !UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid)
            camera.fieldOfView = fieldOfView;
    }

    private IEnumerator CutWeddingWitness(Vector3 spot, Vector3 focus, float fieldOfView, float eyeHeight = .91f,
        System.Action onCut = null)
    {
        if (!incidentCameraPoseLock)
        {
            onCut?.Invoke();
            yield break;
        }
        yield return Fade(0f, 1f, .16f);
        yield return null;
        SetWeddingWitness(spot, focus, doorwayHeight, fieldOfView, eyeHeight);
        onCut?.Invoke();
        yield return Fade(1f, 0f, .23f);
    }

    private IEnumerator StableWeddingPoliceEntrance()
    {
        Transform first = primaryPoliceActor, second = secondaryPoliceActor;
        if (!first || !second)
        {
            weddingEntranceDance = false;
            SetWeddingCrowdDancing(false);
            StartTensionAudioAndStopDrums();
            if (incidentHutDoor) incidentHutDoor.gameObject.SetActive(true);
            yield return AnimatePoliceEntranceFallback();
            yield break;
        }
        yield return Fade(fadeCanvas ? fadeCanvas.alpha : 0f, 1f, .16f);
        yield return null;
        SetActiveIncludingParents(first);
        SetActiveIncludingParents(second);
        PreparePoliceProportions();
        EnsureWeddingBody(first);
        EnsureWeddingBody(second);
        var firstRig = first.GetComponent<Chapter1IncidentRig>();
        var secondRig = second.GetComponent<Chapter1IncidentRig>();
        weddingDramaCenter = danceCenter ? danceCenter.position : GetFireCenterPosition();
        if (TryGetIncidentSurfaceY(weddingDramaCenter, out float floor)) weddingDramaCenter.y = floor;
        float height = Mathf.Max(firstRig.Height, secondRig.Height);
        if (groomActor) shovedVillagerActor = groomActor;
        Vector3 ring = WatchFireObstacleCenter();
        if (TryGetIncidentSurfaceY(ring, out floor)) ring.y = floor;
        if (!TryGetWeddingKickMark(firstRig.Height, out _, out _, out var heading, out _, out var firstEnd))
        {
            firstEnd = weddingDramaCenter + new Vector3(-1.5f, 0f, -1.65f) * height;
            heading = Vector3.ProjectOnPlane(ring - firstEnd, Vector3.up).normalized;
        }
        Vector3 side = Vector3.Cross(Vector3.up, heading);
        Vector3 secondEnd = firstEnd + (-side * 1.25f + heading * .32f) * height;
        // After the order he steps back to watch the path, leaving the kick and escort in view.
        Vector3 guardMark = firstEnd - (side * .78f + heading * 2.18f) * height;
        Vector3 firstStart = firstEnd - heading * (1.55f * height);
        Vector3 secondStart = secondEnd - heading * (1.76f * height);
        var routes = new WeddingRetreatRoutes(this, ring, height);
        firstStart = routes.ClearStart(firstStart);
        secondStart = routes.ClearStart(secondStart);
        var firstPath = routes.Follow(new List<Vector3> { firstStart, firstEnd });
        var secondPath = routes.Follow(new List<Vector3> { secondStart, secondEnd });
        firstEnd = firstPath[firstPath.Count - 1];
        secondEnd = secondPath[secondPath.Count - 1];
        float firstLength = WatchPathLength(firstPath), secondLength = WatchPathLength(secondPath);
        PlaceDoorwayActor(firstRig, firstStart);
        PlaceDoorwayActor(secondRig, secondStart);
        firstRig.Face(heading);
        secondRig.Face(heading);
        firstRig.smoothLocomotion = secondRig.smoothLocomotion = true;
        firstRig.batonVisible = secondRig.batonVisible = true;
        if (incidentHutDoor) incidentHutDoor.gameObject.SetActive(true);
        LeaveElderCupAtStand();
        LeaveBrideCupAtFeast();

        var entranceLanes = new WeddingRetreatRoutes(this, ring, height);
        entranceLanes.AvoidWalk(firstPath);
        entranceLanes.AvoidWalk(secondPath);
        var guardPath = routes.Follow(new List<Vector3> { secondEnd, guardMark });
        var guestRoutes = new WeddingRetreatRoutes(this, ring, height);
        guestRoutes.AvoidActor(firstEnd);
        guestRoutes.AvoidWalk(guardPath);
        var crowd = PlanWeddingCrowdRetreat(weddingDramaCenter, height, firstEnd, ring, entranceLanes, guestRoutes);
        incidentCameraView = GetPlayerViewTransform();
        if (incidentCameraView)
        {
            incidentCameraTrackedPoseDrivers = DisableCameraTrackedPoseDrivers(incidentCameraView);
            incidentCameraPoseLock = BeginCinematicCameraPoseLock(incidentCameraView);
            incidentHiddenHandRenderers = HidePlayerHandRenderers(out incidentHiddenHandRendererStates);
            witnessZoomCamera = incidentCameraView.GetComponent<Camera>();
            if (witnessZoomCamera)
            {
                witnessOriginalFieldOfView = witnessZoomCamera.fieldOfView;
                witnessZoomApplied = true;
            }
            Vector3 focus = Vector3.Lerp(firstEnd, secondEnd, .22f);
            if (TryGetIncidentSurfaceY(focus, out float focusFloor)) focus.y = focusFloor;
            SetWeddingWitness(WeddingGuestViewGround(height), focus + Vector3.up * (.66f * height), height, 68f);
        }
        (Vector3 eye, Vector3 focus) BehindOfficers()
        {
            Vector3 pair = (WeddingActorFloor(first) + WeddingActorFloor(second)) * .5f;
            Vector3 eye = pair + (-heading * 1.48f - side * .36f + Vector3.up * 1.40f) * height;
            Vector3 focus = Vector3.Lerp(pair, ring, .66f) + Vector3.up * (.57f * height);
            return (eye, focus);
        }
        // At the cut away from the banquet, release the serving pose before the
        // bride needs her hands for the incident. The plate also drives both wrists.
        if (femaleVillagerActor)
            foreach (var dish in femaleVillagerActor.GetComponentsInChildren<Chapter1WeddingFishPlate>(true))
            {
                dish.gameObject.SetActive(false);
                Destroy(dish.gameObject);
            }
        var rear = BehindOfficers();
        SetDoorwayCamera(rear.eye, rear.focus, 57f);
        if (weddingPlayerSlotActive) SetWeddingPlayerSlotActive(false);
        yield return Fade(1f, 0f, .23f);
        SetWeddingDramaBeat("police-entrance-short");
        float walkSeconds = Mathf.Max(3.1f, Mathf.Max(firstLength, secondLength) / (.60f * height));
        for (float elapsed = 0f; elapsed < walkSeconds + .25f; elapsed += Time.deltaTime)
        {
            firstRig.walking = elapsed < walkSeconds;
            secondRig.walking = elapsed > .25f;
            SampleWatchPath(firstRig, firstPath, firstLength * WatchWalkProgress(Mathf.Clamp01(elapsed / walkSeconds)));
            SampleWatchPath(secondRig, secondPath, secondLength * WatchWalkProgress(Mathf.Clamp01((elapsed - .25f) / walkSeconds)));
            rear = BehindOfficers();
            SetDoorwayCamera(rear.eye, rear.focus, 57f);
            yield return null;
        }
        PlaceDoorwayActor(firstRig, firstEnd);
        PlaceDoorwayActor(secondRig, secondEnd);
        firstRig.walking = secondRig.walking = false;
        Transform audience = null;
        Vector3 nearEdge = ring + side * weddingCircleRadius;
        float nearest = float.PositiveInfinity;
        foreach (var dancer in weddingCrowdDancers)
        {
            if (!dancer || !dancer.IsActivelyDancing) continue;
            float distance = GetFlatDistance(dancer.transform.position, nearEdge);
            if (distance >= nearest) continue;
            nearest = distance;
            audience = dancer.transform;
        }
        if (!audience) audience = groomActor ? groomActor : danceCenter;
        firstRig.pointTarget = secondRig.pointTarget = audience;
        SetWeddingDramaBeat("police-points");
        Vector3 pairAtRest = (WeddingActorFloor(first) + WeddingActorFloor(second)) * .5f;
        Vector3 orderEye = pairAtRest + (side * 1.58f - heading * 1.62f + Vector3.up * 1.34f) * height;
        Vector3 orderFocus = Vector3.Lerp(pairAtRest, ring, .54f) + Vector3.up * (.59f * height);
        for (float elapsed = 0f; elapsed < .82f; elapsed += Time.deltaTime)
        {
            firstRig.pointProgress = Mathf.SmoothStep(0f, 1f, elapsed / .50f);
            secondRig.pointProgress = Mathf.SmoothStep(0f, 1f, (elapsed - .10f) / .46f);
            TurnDoorwayActor(firstRig, ring - first.position, 120f);
            TurnDoorwayActor(secondRig, ring - second.position, 120f);
            float reveal = Mathf.SmoothStep(0f, 1f, elapsed / .82f);
            SetDoorwayCamera(Vector3.Lerp(rear.eye, orderEye, reveal), Vector3.Lerp(rear.focus, orderFocus, reveal), 57f);
            yield return null;
        }
        firstRig.pointProgress = secondRig.pointProgress = 1f;
        firstRig.Face(ring - first.position);
        FrameWeddingOfficer(firstRig);
        StartTensionAudioAndStopDrums();
        SetWeddingDramaBeat("police-order");
        yield return PlayPoliceVoicedLine("日警", "停止！立刻停止婚禮！", null, 2.6f, holdForCaption: true, speakerActor: first);

        SetWeddingDramaBeat("crowd-reaction");
        weddingEntranceDance = false;
        SetWeddingCrowdDancing(false);
        for (int i = 0; i < crowd.Count; i++)
        {
            var guest = crowd[i];
            PrepareRetreatRig(guest);
            PlanGatherWalk(guest, crowd, guestRoutes, ring, height, i);
            if ((i % 3) == 2) yield return null;
        }
        var wide = WeddingRetreatWideShot(crowd, firstEnd, secondEnd, height);
        SetDoorwayCamera(wide.eye, wide.focus, 50f);
        SetWeddingDramaBeat("crowd-retreat-wide");
        float guardLength = WatchPathLength(guardPath);
        float guardDuration = guardLength / (.74f * height);
        float guardTime = 0f;
        secondRig.pointTarget = null;
        secondRig.pointProgress = 0f;
        for (float elapsed = 0f; ; elapsed += Time.deltaTime)
        {
            bool gathered = UpdateWeddingCrowdRetreat(crowd, elapsed, first.position, guestRoutes, ring, height);
            if (guardTime < guardDuration)
            {
                WatchPathPoint(guardPath, guardLength * WatchWalkProgress(guardTime / guardDuration), out var guardTravel);
                TurnDoorwayActor(secondRig, guardTravel, 190f);
                secondRig.walking = Vector3.Angle(secondRig.Forward, guardTravel) < 6f;
                if (secondRig.walking)
                {
                    guardTime = Mathf.Min(guardTime + Time.deltaTime, guardDuration);
                    SampleWatchPath(secondRig, guardPath, guardLength * WatchWalkProgress(guardTime / guardDuration));
                }
            }
            else
            {
                secondRig.walking = false;
                TurnDoorwayActor(secondRig, ring - second.position, 180f);
                if (gathered) break;
            }
            yield return null;
        }
        CapturePoliceWitnessViewPose();
        SetWeddingDramaBeat("crowd-retreat-complete");
        firstRig.pointTarget = groomActor;
        secondRig.pointTarget = femaleVillagerActor;
        Vector3 listeners = groomActor ? groomActor.position : ring;
        for (float elapsed = 0f; elapsed < weddingSpeakerCameraSeconds; elapsed += Time.deltaTime)
        {
            TurnDoorwayActor(firstRig, listeners - first.position, 200f);
            TurnDoorwayActor(secondRig, listeners - second.position, 200f);
            yield return null;
        }
        firstRig.Face(listeners - first.position);
        FrameWeddingOfficer(firstRig);
        SetWeddingDramaBeat("police-insult");
        yield return PlayPoliceVoicedLine("日警", WeddingPoliceInsult, null, 2.7f, speakerActor: first);
        firstRig.pointTarget = secondRig.pointTarget = null;
    }

    private Quaternion EntranceFacingRotation(Transform actor, Vector3 targetPosition)
    {
        Vector3 direction = Vector3.ProjectOnPlane(targetPosition - actor.position, Vector3.up);
        if (direction.sqrMagnitude < 0.001f) return actor.rotation;
        // The authored police meshes face local -X. Use their mesh axis rather
        // than the mirrored humanoid shoulders, which change during retargeting.
        if (actor == primaryPoliceActor || actor == secondaryPoliceActor)
            return Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0f, 90f, 0f);
        Vector3 forward = actor.forward;
        Chapter1IncidentRig rig = actor.GetComponent<Chapter1IncidentRig>();
        if (rig != null && rig.Height > 0f)
            forward = rig.Forward;
        Animator animator = actor.GetComponentInChildren<Animator>(true);
        if ((rig == null || rig.Height <= 0f) && animator != null && animator.isHuman)
        {
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (left != null && right != null)
                forward = Vector3.Cross(right.position - left.position, Vector3.up);
        }
        forward = Vector3.ProjectOnPlane(forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f || direction.sqrMagnitude < 0.001f) return actor.rotation;
        return Quaternion.AngleAxis(Vector3.SignedAngle(forward, direction, Vector3.up),
            Vector3.up) * actor.rotation;
    }

    private sealed class WeddingRetreatActor
    {
        public Transform actor;
        public Chapter1IncidentRig rig;
        public List<Vector3> path;
        public Vector3 gathered, routePoint, nextPosition;
        public float length, delay, duration, walkTime;
    }

    private (Vector3 eye, Vector3 focus) WeddingRetreatWideShot(List<WeddingRetreatActor> crowd,
        Vector3 firstOfficer, Vector3 secondOfficer, float height)
    {
        // Measure the projected head and sole of every performer, allowing room
        // for shoulders. The front row is considerably nearer than the officers.
        var points = new List<Vector3>((crowd.Count + 2) * 4);
        void Include(Vector3 place, float stature)
        {
            if (TryGetIncidentSurfaceY(place, out float floor)) place.y = floor;
            Vector3 side = Vector3.right * (.21f * stature);
            Vector3 top = place + Vector3.up * (1.045f * stature);
            points.Add(place - side); points.Add(place + side);
            points.Add(top - side); points.Add(top + side);
        }
        Include(firstOfficer, height);
        Include(secondOfficer, height);
        foreach (var member in crowd) Include(member.gathered, Mathf.Max(.62f * height, member.rig.Height));
        Bounds extents = new Bounds(points[0], Vector3.zero);
        foreach (Vector3 point in points) extents.Encapsulate(point);
        Vector3 focus = extents.center;
        Vector3 look = new Vector3(0f, -.30f, 1f).normalized;
        Vector3 up = Vector3.Cross(look, Vector3.right);
        Camera camera = incidentCameraView ? incidentCameraView.GetComponent<Camera>() : null;
        float tanY = Mathf.Tan(25f * Mathf.Deg2Rad);
        float tanX = tanY * (camera ? camera.aspect : 1.6f);
        float distance = height * 2.5f;
        foreach (Vector3 point in points)
        {
            Vector3 delta = point - focus;
            float depth = Vector3.Dot(delta, look);
            distance = Mathf.Max(distance, Mathf.Abs(delta.x) / (.86f * tanX) - depth);
            distance = Mathf.Max(distance, Mathf.Abs(Vector3.Dot(delta, up)) / (.82f * tanY) - depth);
        }
        Vector3 eye = focus - look * distance;
        if (TryGetIncidentSurfaceY(eye, out float eyeFloor) && eye.y < eyeFloor + height * .5f)
            eye -= look * ((eyeFloor + height * .5f - eye.y) / -look.y);
        return (eye, focus);
    }

    private List<WeddingRetreatActor> PlanWeddingCrowdRetreat(Vector3 center, float height, Vector3 officer,
        Vector3 fire, WeddingRetreatRoutes entranceLanes, WeddingRetreatRoutes routes)
    {
        var crowd = new List<WeddingRetreatActor>();
        var actors = WeddingIncidentCast();

        // The reception guests are at distant tables before this cut. The twelve
        // dancers keep their actual circle and animation until the order is complete.
        Vector3 front = new Vector3(.90f, 0f, -.44f).normalized;
        Vector3 groomMark = officer + front * (.84f * height);
        // Fill adjacent, staggered rows on the open side of the feast table.
        // Check the actual standing mark, not a hypothetical straight approach
        // from behind the furniture. Keep the groom's fall and escort aisle free.
        var lanes = new List<(Vector3 start, Vector3 end)>();
        for (int column = 0; lanes.Count < actors.Count && column < 12; column++)
        for (int row = 0; row < 4; row++)
        {
            float stagger = (row % 2) * .19f + .024f * Mathf.Sin(column * 2.4f + row);
            Vector3 end = center + new Vector3(-.08f + column * .49f + stagger, 0f,
                -4.30f + row * .47f + .027f * Mathf.Sin(column * 1.6f + row)) * height;
            float along = Mathf.Clamp(Vector3.Dot(end - groomMark, front), 0f, .90f * height);
            if (GetFlatDistance(end, groomMark + front * along) < .51f * height || !routes.OpenLane(end, end)) continue;
            Vector3 start = end - new Vector3(.68f, 0f, (row - 1) * .14f - .05f) * height;
            lanes.Add((start, end));
        }

        // Two reception guests flank the player for the entrance, then walk to
        // their reserved positions in the same rows as the rest of the guests.
        Vector3 viewer = WeddingGuestViewGround(height);
        Vector3 towardOrder = Vector3.ProjectOnPlane(officer - viewer, Vector3.up).normalized;
        Vector3 acrossOrder = Vector3.Cross(Vector3.up, towardOrder);
        int besideViewer = 0;
        for (int i = 0; i < actors.Count; i++)
        {
            Transform actor = actors[i];
            bool dancing = actor.TryGetComponent(out Chapter1CircleDancer dancer) && dancer.IsActivelyDancing;
            var member = new WeddingRetreatActor { actor = actor, delay = .07f + (i % 5) * .075f };
            Vector3 start;
            if (actor == groomActor)
            {
                member.gathered = groomMark;
                start = groomMark - front * (.24f * height);
            }
            else
            {
                if (lanes.Count == 0)
                {
                    // Keep late additions to the cast in the plan as well.
                    Vector3 overflow = center + new Vector3(-.08f + (i % 5) * .49f, 0f, -4.83f - (i / 5) * .47f) * height;
                    lanes.Add((actor.position, routes.ClearStart(overflow)));
                }
                int index = 0;
                Vector3? brideMark = null;
                if (actor == femaleVillagerActor)
                {
                    // The number of rows depends on the open ground beside the jars.
                    // Put the wrist pickup ahead of the actual front row, including the children.
                    float frontZ = lanes[0].end.z;
                    foreach (var lane in lanes) frontZ = Mathf.Min(frontZ, lane.end.z);
                    float best = float.PositiveInfinity;
                    for (int n = 0; n < lanes.Count; n++)
                    {
                        Vector3 end = lanes[n].end;
                        Vector3 aisle = new Vector3(end.x - height * .57f, end.y, frontZ - height * .59f);
                        float score = end.x - center.x + .30f * (end.z - frontZ);
                        if (score >= best || !routes.OpenLane(end, aisle)) continue;
                        best = score;
                        index = n;
                        brideMark = aisle;
                    }
                }
                else if (IsChildCharacter(actor.GetComponentInChildren<Animator>(true)))
                {
                    for (int n = 1; n < lanes.Count; n++)
                        if (lanes[n].end.z < lanes[index].end.z) index = n;
                }
                else if (dancing)
                {
                    for (int n = 1; n < lanes.Count; n++)
                        if (GetFlatDistance(actor.position, lanes[n].end) < GetFlatDistance(actor.position, lanes[index].end)) index = n;
                }
                member.gathered = brideMark ?? lanes[index].end;
                start = lanes[index].start;
                if (!dancing)
                {
                    // Spectators flank the dance instead of filling the officers' entrance aisle.
                    Vector3 edge = Vector3.Lerp(officer, member.gathered, .73f);
                    for (int n = 0; n < 5; n++)
                    {
                        Vector3 spot = edge + Vector3.forward * ((1.05f - .22f * n) * height);
                        if (!entranceLanes.CanStand(spot) || crowd.Exists(other => other.rig &&
                            GetFlatDistance(other.actor.position, spot) < .48f * height)) continue;
                        start = spot;
                        break;
                    }
                }
                if (!dancing && actor != femaleVillagerActor && besideViewer < 2)
                {
                    float flank = besideViewer++ == 0 ? -1f : 1f;
                    start = viewer + (.64f * towardOrder + flank * .70f * acrossOrder) * height;
                }
                if (!brideMark.HasValue) lanes.RemoveAt(index);
            }
            if (!dancing)
            {
                PrepareRetreatRig(member);
                PlaceDoorwayActor(member.rig, entranceLanes.ClearStart(start));
                member.rig.Face((actor == groomActor ? officer : fire) - start);
            }
            crowd.Add(member);
        }
        return crowd;
    }

    private void PrepareRetreatRig(WeddingRetreatActor guest)
    {
        if (guest.rig) return;
        Transform actor = guest.actor;
        if (actor.TryGetComponent(out Chapter1CircleDancer dancer))
        {
            dancer.SetCanCircleDance(false);
            dancer.enabled = false;
        }
        DisableDeliveryNpcBehaviour<Chapter1HandHoldIK>(actor);
        DisableDeliveryNpcBehaviour<Chapter1FaceFire>(actor);
        DisableDeliveryNpcBehaviour<Chapter1WeddingFaceCenter>(actor);
        DisableDeliveryNpcBehaviour<Chapter1WeddingLimbDance>(actor);
        DisableDeliveryNpcBehaviour<NPCNaturalLookAt>(actor);
        DetachActorFromDancePivot(actor);
        var animator = actor.GetComponentInChildren<Animator>(true);
        if (animator) animator.applyRootMotion = false;
        if (!actor.TryGetComponent(out guest.rig)) guest.rig = actor.gameObject.AddComponent<Chapter1IncidentRig>();
        guest.rig.Initialize(animator, false, .35f, useBindFootHeading: true);
        guest.rig.walking = false;
        guest.rig.smoothLocomotion = true;
        guest.rig.strideScale = .9f;
        if (actor.TryGetComponent(out Chapter1NpcGrounding grounding)) grounding.enabled = false;
    }

    private List<Transform> WeddingIncidentCast()
    {
        var actors = new List<Transform>();
        AddWeddingRetreatActor(actors, groomActor);
        AddWeddingRetreatActor(actors, femaleVillagerActor);
        AddWeddingDeliveryGuests(actors, wineDeliveryTargets);
        AddWeddingDeliveryGuests(actors, foodDeliveryTargets);
        foreach (Transform guest in guestStandingHeights.Keys) AddWeddingRetreatActor(actors, guest);
        foreach (var dancer in weddingCrowdDancers)
            if (dancer) AddWeddingRetreatActor(actors, dancer.transform);
        return actors;
    }

    private void AddWeddingDeliveryGuests(List<Transform> actors, Transform[] targets)
    {
        if (targets == null) return;
        foreach (Transform target in targets)
            AddWeddingRetreatActor(actors, GetDeliveryActorRoot(target));
    }

    private void AddWeddingRetreatActor(List<Transform> actors, Transform actor)
    {
        if (actor == null || !actor.gameObject.activeInHierarchy
            || actor == primaryPoliceActor || actor == secondaryPoliceActor) return;
        foreach (Transform existing in actors)
            if (actor == existing || actor.IsChildOf(existing) || existing.IsChildOf(actor)) return;
        actors.Add(actor);
    }

    private static List<Vector3> BuildWeddingRetreatPath(Vector3 start, Vector3 end, Vector3 center, float clearance)
    {
        end.y = start.y;
        center.y = start.y;
        var path = new List<Vector3> { start };
        Vector3 segment = end - start;
        float along = segment.sqrMagnitude > 0.001f
            ? Mathf.Clamp01(Vector3.Dot(center - start, segment) / segment.sqrMagnitude) : 0f;
        // Tangents meet the protective arc without taking the actors back out to
        // their starting radius. The small margin covers the chords between waypoints.
        const float arcStep = 9f;
        float radius = clearance / Mathf.Cos(arcStep * .5f * Mathf.Deg2Rad);
        if (Vector3.Distance(start + segment * along, center) < radius)
        {
            Vector3 from = start - center, to = end - center;
            if (from.sqrMagnitude < .001f) from = -to.normalized * .01f;
            float angle = Vector3.SignedAngle(from, to, Vector3.up);
            float sign = Mathf.Sign(angle);
            float tangentFrom = Mathf.Acos(Mathf.Clamp01(radius / Mathf.Max(.01f, from.magnitude))) * Mathf.Rad2Deg;
            float tangentTo = Mathf.Acos(Mathf.Clamp01(radius / Mathf.Max(.01f, to.magnitude))) * Mathf.Rad2Deg;
            float sweep = Mathf.Max(0f, Mathf.Abs(angle) - tangentFrom - tangentTo);
            int steps = Mathf.Max(1, Mathf.CeilToInt(sweep / arcStep));
            for (int i = 0; i <= steps; i++)
            {
                float bearing = sign * (tangentFrom + sweep * i / steps);
                path.Add(center + Quaternion.AngleAxis(bearing, Vector3.up) * from.normalized * radius);
            }
        }
        path.Add(end);
        return path;
    }

    private void PlanGatherWalk(WeddingRetreatActor guest, List<WeddingRetreatActor> crowd,
        WeddingRetreatRoutes routes, Vector3 ring, float height, int index)
    {
        Vector3 actual = guest.actor.position;
        Vector3 start = routes.ClearStart(actual);
        float clearance = height * (1.12f + .095f * (index % 4));
        var marks = BuildWeddingRetreatPath(start, guest.gathered, ring, clearance);
        if (!routes.TryGather(marks, out guest.path))
        {
            // A blocked mark must not leave its guest at the dance circle.
            // Try a free place alongside someone in the same group.
            foreach (var nearby in crowd)
            {
                if (nearby == guest || nearby.actor == groomActor || nearby.actor == femaleVillagerActor) continue;
                bool found = false;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 spot = nearby.gathered + Quaternion.AngleAxis(45f * k, Vector3.up) * Vector3.right * (.50f * height);
                    if (!routes.OpenLane(spot, spot) ||
                        crowd.Exists(other => other != guest && GetFlatDistance(other.gathered, spot) < .44f * height)) continue;
                    if (!routes.TryGather(new List<Vector3> { start, spot }, out var alternative)) continue;
                    guest.gathered = spot;
                    guest.path = alternative;
                    found = true;
                    break;
                }
                if (found) break;
            }
        }
        // A dancer may stop within a few centimetres of the roast collider.
        // Walk the first step out to the safe sweep radius instead of snapping.
        if (GetFlatDistance(start, actual) > .001f) guest.path.Insert(0, actual);
        guest.length = WatchPathLength(guest.path);
        guest.routePoint = actual;
        guest.walkTime = 0f;
        guest.duration = Mathf.Max(guest.duration > 0f ? .32f : 1.15f, guest.length / (height * .74f));
    }

    // If the inside of a row filled out of order, the nearer neighbour can
    // step into the open space. Exchange destinations only, never transforms.
    private void MakeRoomInRow(WeddingRetreatActor guest, List<WeddingRetreatActor> crowd,
        WeddingRetreatRoutes routes, Vector3 ring, float height)
    {
        if (guest.actor == groomActor || guest.actor == femaleVillagerActor) return;
        int neighbour = -1;
        float best = GetFlatDistance(guest.actor.position, guest.gathered) - .015f * height;
        for (int i = 0; i < crowd.Count; i++)
        {
            var other = crowd[i];
            if (other == guest || other.actor == groomActor || other.actor == femaleVillagerActor ||
                other.walkTime < other.duration || GetFlatDistance(other.actor.position, guest.actor.position) > .70f * height) continue;
            // Prefer two short walks over a guest trying to squeeze diagonally
            // through a closed row. Both walks must be shorter than the blocked one.
            float longest = Mathf.Max(GetFlatDistance(guest.actor.position, other.gathered),
                GetFlatDistance(other.actor.position, guest.gathered));
            if (longest >= best || !routes.OpenLane(guest.actor.position, other.gathered) ||
                !routes.OpenLane(other.actor.position, guest.gathered)) continue;
            neighbour = i;
            best = longest;
        }
        if (neighbour < 0) return;
        var closer = crowd[neighbour];
        (guest.gathered, closer.gathered) = (closer.gathered, guest.gathered);
        PlanGatherWalk(closer, crowd, routes, ring, height, neighbour);
    }

    private bool UpdateWeddingCrowdRetreat(List<WeddingRetreatActor> crowd, float elapsed, Vector3 focus,
        WeddingRetreatRoutes routes, Vector3 ring, float height)
    {
        bool settled = true;
        for (int i = 0; i < crowd.Count; i++)
        {
            var guest = crowd[i];
            var rig = guest.rig;
            guest.nextPosition = guest.actor.position;
            rig.walking = false;
            rig.weddingAlarm = Mathf.SmoothStep(0f, 1f, elapsed / .26f) * (1f - Mathf.SmoothStep(0f, 1f, elapsed / 2f))
                * (1f - Mathf.SmoothStep(0f, 1f, guest.walkTime / guest.duration));
            if (elapsed < guest.delay)
            {
                settled = false;
                continue;
            }
            if (guest.walkTime >= guest.duration)
            {
                if (GetFlatDistance(guest.actor.position, guest.gathered) > .025f * height)
                {
                    settled = false;
                    MakeRoomInRow(guest, crowd, routes, ring, height);
                    PlanGatherWalk(guest, crowd, routes, ring, height, i);
                    continue;
                }
                Vector3 look = Vector3.ProjectOnPlane(focus - guest.actor.position, Vector3.up);
                TurnDoorwayActor(rig, look, 180f);
                if (Vector3.Angle(rig.Forward, look) > 1f) settled = false;
                continue;
            }
            settled = false;
            float nextTime = Mathf.Min(guest.walkTime + Time.deltaTime, guest.duration);
            Vector3 next = WatchPathPoint(guest.path, WatchWalkProgress(nextTime / guest.duration) * guest.length, out var tangent);
            Vector3 step = Vector3.ProjectOnPlane(next - guest.routePoint, Vector3.up);
            // At the first and last eased frames the root can move less than a world-space float.
            Vector3 facing = step.sqrMagnitude > .0001f ? step.normalized : tangent;
            TurnDoorwayActor(rig, facing, 210f);
            if (Vector3.Angle(rig.Forward, facing) > 6f) continue;
            guest.walkTime = nextTime;
            guest.routePoint = next;
            next.y = guest.actor.position.y;
            guest.nextPosition = Vector3.MoveTowards(guest.actor.position, next, 1.12f * height * Time.deltaTime);
            rig.walking = GetFlatDistance(guest.actor.position, guest.nextPosition) > .001f;
        }
        if (!settled) SeparateGatheringGuests(crowd, routes, height);
        return settled;
    }

    // Reserve shoulder room for the next step before applying any root motion.
    // Someone already standing in the group keeps their mark. Passing guests
    // share the correction and go around each other on their respective right.
    private void SeparateGatheringGuests(List<WeddingRetreatActor> crowd, WeddingRetreatRoutes routes, float height)
    {
        float spacing = .34f * height;
        float step = 1.18f * height * Time.deltaTime;
        bool Yield(WeddingRetreatActor guest, Vector3 adjustment)
        {
            if (!guest.rig.walking) return false;
            Vector3 from = guest.actor.position;
            Vector3 to = Vector3.MoveTowards(from, guest.nextPosition + adjustment, step);
            if (!routes.OpenLane(from, to)) return false;
            guest.nextPosition = to;
            return true;
        }
        for (int pass = 0; pass < 3; ++pass)
        for (int i = 0; i < crowd.Count; ++i)
        for (int j = i + 1; j < crowd.Count; ++j)
        {
            var a = crowd[i];
            var b = crowd[j];
            if (!a.rig.walking && !b.rig.walking) continue;
            Vector3 offset = Vector3.ProjectOnPlane(a.nextPosition - b.nextPosition, Vector3.up);
            if (offset.sqrMagnitude >= spacing * spacing) continue;
            Vector3 before = Vector3.ProjectOnPlane(a.actor.position - b.actor.position, Vector3.up);
            Vector3 normal = Vector3.RotateTowards(before.normalized, offset.normalized, step / spacing * 2f, 0f);
            Vector3 correction = normal * spacing - offset;
            if (pass == 0 && Vector3.Dot(before, offset) < before.sqrMagnitude)
                correction += Vector3.Cross(normal, Vector3.up) * Mathf.Min(step * .68f, correction.magnitude);
            bool shared = a.rig.walking && b.rig.walking;
            bool moved = Yield(a, shared ? correction * .5f : correction);
            if (!Yield(b, moved ? -correction * .5f : -correction) && moved && shared)
                Yield(a, correction * .5f);
        }
        foreach (var guest in crowd)
            if (guest.rig.walking) PlaceDoorwayActor(guest.rig, guest.nextPosition);
    }
}
