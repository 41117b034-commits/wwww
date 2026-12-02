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
        SetActiveIncludingParents(first);
        SetActiveIncludingParents(second);
        PreparePoliceProportions();
        var firstRig = first.GetComponent<Chapter1IncidentRig>();
        var secondRig = second.GetComponent<Chapter1IncidentRig>();
        weddingDramaCenter = danceCenter ? danceCenter.position : GetFireCenterPosition();
        if (TryGetIncidentSurfaceY(weddingDramaCenter, out float floor)) weddingDramaCenter.y = floor;
        float height = weddingDramaHeight = Mathf.Max(firstRig.Height, secondRig.Height);
        if (groomActor) shovedVillagerActor = groomActor;
        Vector3 ring = WatchFireObstacleCenter();
        if (TryGetIncidentSurfaceY(ring, out floor)) ring.y = floor;
        if (!TryGetWeddingKickMark(firstRig.Height, out _, out _, out var heading, out _, out var firstEnd))
        {
            firstEnd = weddingDramaCenter + new Vector3(-1.5f, 0f, -1.65f) * height;
            heading = Vector3.ProjectOnPlane(ring - firstEnd, Vector3.up).normalized;
        }
        Vector3 side = Vector3.Cross(Vector3.up, heading);
        Vector3 secondEnd = firstEnd + (-side * 1.34f + heading * .74f) * height;
        Vector3 firstStart = firstEnd - heading * (1.55f * height);
        Vector3 secondStart = secondEnd - heading * (1.76f * height);
        PlaceDoorwayActor(firstRig, firstStart);
        PlaceDoorwayActor(secondRig, secondStart);
        firstRig.Face(heading);
        secondRig.Face(heading);
        firstRig.smoothLocomotion = secondRig.smoothLocomotion = true;
        firstRig.batonVisible = secondRig.batonVisible = true;
        if (incidentHutDoor) incidentHutDoor.gameObject.SetActive(true);
        if (weddingPlayerSlotActive) SetWeddingPlayerSlotActive(false);
        LeaveElderCupAtStand();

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
        }
        (Vector3 eye, Vector3 focus) BehindOfficers()
        {
            Vector3 pair = (WeddingActorFloor(first) + WeddingActorFloor(second)) * .5f;
            Vector3 eye = pair + (-heading * 1.48f - side * .36f + Vector3.up * 1.40f) * height;
            Vector3 focus = Vector3.Lerp(pair, ring, .66f) + Vector3.up * (.57f * height);
            return (eye, focus);
        }
        var rear = BehindOfficers();
        SetDoorwayCamera(rear.eye, rear.focus, 57f);
        SetWeddingDramaBeat("police-entrance-short");
        var crowd = PlanWeddingCrowdRetreat(weddingDramaCenter, height, firstEnd, ring);
        const float walkSeconds = 3.1f;
        for (float elapsed = 0f; elapsed < walkSeconds + .25f; elapsed += Time.deltaTime)
        {
            firstRig.walking = elapsed < walkSeconds;
            secondRig.walking = elapsed > .25f;
            PlaceDoorwayActor(firstRig, Vector3.Lerp(firstStart, firstEnd, WatchWalkProgress(Mathf.Clamp01(elapsed / walkSeconds))));
            PlaceDoorwayActor(secondRig, Vector3.Lerp(secondStart, secondEnd, WatchWalkProgress(Mathf.Clamp01((elapsed - .25f) / walkSeconds))));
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
        rear = (orderEye, orderFocus);
        SetDoorwayCamera(orderEye, orderFocus, 57f);
        StartTensionAudioAndStopDrums();
        SetWeddingDramaBeat("police-order");
        yield return PlayPoliceVoicedLine("日警", "停止！立刻停止婚禮！", null, 2.6f, holdForCaption: true, speakerActor: first);

        SetWeddingDramaBeat("crowd-reaction");
        weddingEntranceDance = false;
        SetWeddingCrowdDancing(false);
        float retreatSeconds = 0f;
        for (int i = 0; i < crowd.Count; i++)
        {
            var guest = crowd[i];
            PrepareRetreatRig(guest);
            guest.recoilStart = guest.actor.position;
            float clearance = height * (1.12f + .095f * (i % 4));
            guest.path = BuildWeddingRetreatPath(guest.recoilStart, guest.gathered, ring, clearance);
            guest.length = WatchPathLength(guest.path);
            guest.duration = Mathf.Max(1.15f, guest.length / (height * .74f));
            retreatSeconds = Mathf.Max(retreatSeconds, guest.delay + guest.duration);
            if ((i % 3) == 2) yield return null;
        }
        var wide = WeddingRetreatWideShot(crowd, firstEnd, secondEnd, height);
        SetWeddingDramaBeat("crowd-retreat-wide");
        for (float elapsed = 0f; elapsed < retreatSeconds + .28f; elapsed += Time.deltaTime)
        {
            UpdateWeddingAlarm(crowd, elapsed, first.position);
            float blend = Mathf.SmoothStep(0f, 1f, elapsed / 1.55f);
            SetDoorwayCamera(Vector3.Lerp(rear.eye, wide.eye, blend), Vector3.Lerp(rear.focus, wide.focus, blend),
                Mathf.Lerp(57f, 50f, blend));
            yield return null;
        }
        foreach (var guest in crowd)
        {
            PlaceDoorwayActor(guest.rig, guest.gathered);
            guest.rig.walking = false;
            guest.rig.weddingStepDirection = Vector3.zero;
            guest.rig.weddingAlarm = 0f;
            guest.rig.Face(first.position - guest.actor.position);
        }
        CapturePoliceWitnessViewPose();
        SetWeddingDramaBeat("crowd-retreat-complete");
        firstRig.pointTarget = groomActor;
        secondRig.pointTarget = femaleVillagerActor;
        yield return new WaitForSeconds(.55f);
        yield return WeddingSpeakerShot(first, true);
        SetWeddingDramaBeat("police-insult");
        yield return PlayPoliceVoicedLine("日警", "這種野蠻婚禮，竟然還敢辦得這麼熱鬧？",
            policeInsultVoice, 4f, speakerActor: first);
        firstRig.pointTarget = secondRig.pointTarget = null;
        var leaderRig = groomActor ? PrepareDoorwayRig(groomActor, false) : null;
        if (leaderRig) { leaderRig.conversationTarget = first; leaderRig.speakingWeight = .8f; }
        yield return WeddingSpeakerShot(groomActor, false);
        SetWeddingDramaBeat("leader-reply");
        yield return PlayPoliceVoicedLine("新郎", "我們只是辦婚禮，沒有冒犯。",
            groomReplyVoice, 3.2f, groomReplyVolumeScale, speakerActor: groomActor);
        if (leaderRig) leaderRig.speakingWeight = 0f;
    }

    private float EntranceSoleOffset(Transform actor)
    {
        return TryGetIncidentSurfaceY(actor.position, out float y) ? actor.position.y - y : 0f;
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

    private void SetEntranceGroundPosition(Transform actor, Vector3 position, float soleOffset)
    {
        if (TryGetIncidentSurfaceY(position, out float y)) position.y = y + soleOffset;
        actor.position = position;
    }

    private sealed class WeddingRetreatActor
    {
        public Transform actor;
        public Chapter1IncidentRig rig;
        public List<Vector3> path;
        public Vector3 recoilStart, gathered;
        public float length, delay, duration, soleOffset;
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

    private List<WeddingRetreatActor> PlanWeddingCrowdRetreat(Vector3 center, float height, Vector3 officer, Vector3 fire)
    {
        var crowd = new List<WeddingRetreatActor>();
        var actors = new List<Transform>();
        AddWeddingRetreatActor(actors, groomActor);
        AddWeddingRetreatActor(actors, femaleVillagerActor);
        AddWeddingDeliveryGuests(actors, wineDeliveryTargets);
        AddWeddingDeliveryGuests(actors, foodDeliveryTargets);
        foreach (var dancer in weddingCrowdDancers)
            if (dancer) AddWeddingRetreatActor(actors, dancer.transform);

        // The reception guests are at distant tables before this cut. The twelve
        // dancers keep their actual circle and animation until the order is complete.
        Vector3 front = new Vector3(.90f, 0f, -.44f).normalized;
        Vector3 groomMark = officer + front * (.84f * height);
        var routes = new WeddingRetreatRoutes(this, fire, height);
        var lanes = new List<(Vector3 start, Vector3 end)>();
        int[] rowOrder = { 1, 0, 2 };
        for (int bank = 0; lanes.Count < actors.Count && bank < 3; bank++)
        for (int column = 0; column < 7 && lanes.Count < actors.Count; column++)
        foreach (int row in rowOrder)
        {
            int depth = row + bank * rowOrder.Length;
            float stagger = (depth % 2) * .19f + .028f * Mathf.Sin(column * 2.4f + row);
            Vector3 end = center + new Vector3(-.06f + column * .505f + stagger, 0f,
                -1.96f - depth * .48f + .043f * Mathf.Sin(column * 1.6f + row)) * height;
            // Across a row, the same officer is slightly left or right of each
            // person. The outside guests edge inward as they back away.
            float distance = .81f - .048f * column + .04f * Mathf.Cos(row * 1.7f + column);
            Vector3 start = end - new Vector3(distance, 0f, (depth - 1) * .14f - .05f) * height;
            // Keep the front row clear all the way past the groom's shoulders when he falls.
            float along = Mathf.Clamp(Vector3.Dot(end - groomMark, front), 0f, .90f * height);
            if (GetFlatDistance(end, groomMark + front * along) >= .51f * height && routes.OpenLane(start, end))
                lanes.Add((start, end));
            if (lanes.Count == actors.Count) break;
        }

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
                if (lanes.Count == 0) break;
                int index = 0;
                if (IsChildCharacter(actor.GetComponentInChildren<Animator>(true)))
                {
                    for (int n = 1; n < lanes.Count; n++)
                        if (lanes[n].end.z < lanes[index].end.z) index = n;
                }
                else if (dancing)
                {
                    for (int n = 1; n < lanes.Count; n++)
                        if (GetFlatDistance(actor.position, lanes[n].end) < GetFlatDistance(actor.position, lanes[index].end)) index = n;
                }
                member.gathered = lanes[index].end;
                start = lanes[index].start;
                if (!dancing)
                {
                    // Spectators flank the dance instead of filling the officers' entrance aisle.
                    Vector3 edge = Vector3.Lerp(officer, member.gathered, .73f);
                    for (int n = 0; n < 5; n++)
                    {
                        Vector3 spot = edge + Vector3.forward * ((1.05f - .22f * n) * height);
                        if (!routes.CanStand(spot) || crowd.Exists(other => other.rig &&
                            GetFlatDistance(other.actor.position, spot) < .48f * height)) continue;
                        start = spot;
                        break;
                    }
                }
                lanes.RemoveAt(index);
            }
            if (!dancing)
            {
                PrepareRetreatRig(member);
                PlaceDoorwayActor(member.rig, start);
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
        guest.rig.Initialize(animator, false, .35f);
        guest.rig.walking = false;
        guest.rig.smoothLocomotion = true;
        guest.rig.strideScale = .9f;
        if (actor.TryGetComponent(out Chapter1NpcGrounding grounding)) grounding.enabled = false;
    }

    private void UpdateWeddingAlarm(List<WeddingRetreatActor> crowd, float elapsed, Vector3 police)
    {
        foreach (var guest in crowd)
        {
            float t = Mathf.Clamp01((elapsed - guest.delay) / guest.duration);
            float travel = WatchWalkProgress(t);
            Vector3 position = WatchPathPoint(guest.path, travel * guest.length, out var direction);
            guest.rig.walking = t > 0f && t < 1f;
            guest.rig.weddingStepDirection = direction;
            PlaceDoorwayActor(guest.rig, position);
            TurnDoorwayActor(guest.rig, police - position, 160f);
            guest.rig.weddingAlarm = Mathf.SmoothStep(0f, 1f, elapsed / .26f)
                * (1f - Mathf.SmoothStep(.0f, 1f, t));
        }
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

    private void UpdateWeddingCrowdRetreat(List<WeddingRetreatActor> crowd, float elapsed, Vector3 threat)
    {
        foreach (WeddingRetreatActor member in crowd)
        {
            float progress = Mathf.Clamp01((elapsed - member.delay) / member.duration);
            float distance = Mathf.SmoothStep(0f, 1f, progress) * member.length;
            Vector3 position = member.path[member.path.Count - 1];
            Vector3 direction = Vector3.zero;
            for (int point = 1; point < member.path.Count; point++)
            {
                Vector3 segment = member.path[point] - member.path[point - 1];
                float length = segment.magnitude;
                if (distance <= length && length > 0.001f)
                {
                    position = member.path[point - 1] + segment * (distance / length);
                    direction = segment;
                    break;
                }
                distance -= length;
            }
            member.rig.walking = progress > 0f && progress < 1f && member.length > 0.05f;
            if (progress > 0f)
            {
                Vector3 look = progress < 0.94f && direction.sqrMagnitude > 0.001f
                    ? member.actor.position + direction : threat;
                member.actor.rotation = Quaternion.RotateTowards(member.actor.rotation,
                    EntranceFacingRotation(member.actor, look), 160f * Time.deltaTime);
                SetEntranceGroundPosition(member.actor, position, member.soleOffset);
            }
            if (TryGetIncidentSurfaceY(member.actor.position, out float floor)) member.rig.Ground(floor);
        }
    }
}
