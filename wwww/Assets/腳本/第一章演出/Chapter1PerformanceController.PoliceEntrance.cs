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

    // The cut from the wedding to the entrance establishes the guests together
    // in the courtyard. Every visible reaction then plays in one continuous shot.
    private IEnumerator StableWeddingPoliceEntrance()
    {
        Transform first = primaryPoliceActor;
        Transform second = secondaryPoliceActor;
        if (first == null || second == null)
        {
            if (incidentHutDoor != null) incidentHutDoor.gameObject.SetActive(true);
            yield return AnimatePoliceEntranceFallback();
            yield break;
        }

        SetActiveIncludingParents(first);
        SetActiveIncludingParents(second);
        PreparePoliceProportions();
        Chapter1IncidentRig firstRig = first.GetComponent<Chapter1IncidentRig>();
        Chapter1IncidentRig secondRig = second.GetComponent<Chapter1IncidentRig>();
        PlayAnimatorStateIfAvailable(first, policeIdleStateName);
        PlayAnimatorStateIfAvailable(second, policeIdleStateName);
        Animator firstAnimator = first.GetComponentInChildren<Animator>(true);
        Animator secondAnimator = second.GetComponentInChildren<Animator>(true);
        if (firstAnimator != null) { firstAnimator.applyRootMotion = false; firstAnimator.Update(0f); }
        if (secondAnimator != null) { secondAnimator.applyRootMotion = false; secondAnimator.Update(0f); }

        // Let the shared dance-to-idle grounding pass finish before blocking actors.
        yield return new WaitForEndOfFrame();
        yield return null;
        if (elderPose && elderPose.Cup)
        {
            // A skip can interrupt the side step while the guest still faces the player.
            // Finish it before the retreat records its starting positions.
            var facingLock = weddingElder.GetComponent<Chapter1ReceiverFacingLock>();
            if (facingLock) facingLock.enabled = false;
            yield return StepBesideCupStand();
        }
        Vector3 center = danceCenter != null ? danceCenter.position : GetFireCenterPosition();
        float height = Mathf.Max(GetActorStandingHeight(groomActor),
            Mathf.Max(GetActorStandingHeight(first), GetActorStandingHeight(second)));
        height = Mathf.Max(1.7f, height);
        if (TryGetIncidentSurfaceY(center, out float floor)) center.y = floor;

        Vector3 firstEnd = center + new Vector3(-1.5f, 0f, -1.65f) * height;
        Vector3 secondEnd = center + new Vector3(-2.65f, 0f, -0.15f) * height;
        Vector3 firstStart = firstEnd + new Vector3(-1.2f, 0f, -0.5f) * height;
        Vector3 secondStart = secondEnd + new Vector3(-1.3f, 0f, -0.5f) * height;
        weddingDramaCenter = center;
        weddingDramaHeight = height;
        // The visible central leader is the same actor who answers and steps up.
        if (groomActor != null) shovedVillagerActor = groomActor;

        first.position = firstStart;
        second.position = secondStart;
        first.rotation = EntranceFacingRotation(first, firstEnd);
        second.rotation = EntranceFacingRotation(second, secondEnd);
        EnsureCinematicActorGrounding(first, true);
        EnsureCinematicActorGrounding(second, true);
        Chapter1NpcGrounding firstGrounding = first.GetComponent<Chapter1NpcGrounding>();
        Chapter1NpcGrounding secondGrounding = second.GetComponent<Chapter1NpcGrounding>();
        // Ground the incident rig against its calibrated soles throughout the walk.
        if (firstGrounding != null) firstGrounding.enabled = false;
        if (secondGrounding != null) secondGrounding.enabled = false;
        firstStart = first.position;
        secondStart = second.position;

        incidentCameraView = GetPlayerViewTransform();
        if (incidentCameraView != null)
        {
            incidentCameraTrackedPoseDrivers = DisableCameraTrackedPoseDrivers(incidentCameraView);
            incidentCameraPoseLock = BeginCinematicCameraPoseLock(incidentCameraView);
            incidentHiddenHandRenderers = HidePlayerHandRenderers(out incidentHiddenHandRendererStates);
            Camera camera = incidentCameraView.GetComponent<Camera>();
            if (camera != null)
            {
                witnessZoomCamera = camera;
                witnessOriginalFieldOfView = camera.fieldOfView;
                witnessZoomApplied = true;
                camera.rect = new Rect(0f, 0f, 1f, 1f);
            }
        }

        if (elderPose && elderPose.Cup)
        {
            PrepareDoorwayRig(weddingElder, false);
            yield return ElderSetsDownCup();
        }
        yield return Fade(0f, 1f, .22f);
        if (incidentHutDoor != null) incidentHutDoor.gameObject.SetActive(true);
        var crowd = new List<WeddingRetreatActor>();
        yield return PrepareWeddingCrowdRetreat(crowd, center, height, firstStart);
        var (widePosition, wideFocus) = WeddingRetreatWideShot(crowd, firstEnd, secondEnd, height);
        Vector3 entranceFocus = Vector3.Lerp((firstStart + secondStart) * .5f, wideFocus, .52f);
        entranceFocus.y = center.y + height * .57f;
        Vector3 entrancePosition = entranceFocus + new Vector3(.60f, 1.05f, -4.50f) * height;
        SetDoorwayCamera(entrancePosition, entranceFocus, 48f);
        yield return Fade(1f, 0f, .32f);
        SetWeddingDramaBeat("police-entrance-short");
        firstRig.walking = secondRig.walking = true;
        firstRig.smoothLocomotion = secondRig.smoothLocomotion = true;
        float elapsed = 0f;
        const float walkSeconds = 4.6f;
        float retreatSeconds = walkSeconds + 0.35f;
        foreach (WeddingRetreatActor member in crowd)
            retreatSeconds = Mathf.Max(retreatSeconds, member.delay + member.duration + .45f);
        bool reacted = false;
        bool wideShot = false;
        while (elapsed < retreatSeconds)
        {
            elapsed += Time.deltaTime;
            PlaceDoorwayActor(firstRig, Vector3.Lerp(firstStart, firstEnd,
                WatchWalkProgress(Mathf.Clamp01(elapsed / walkSeconds))));
            PlaceDoorwayActor(secondRig, Vector3.Lerp(secondStart, secondEnd,
                WatchWalkProgress(Mathf.Clamp01((elapsed - .35f) / walkSeconds))));
            firstRig.walking = elapsed < walkSeconds;
            secondRig.walking = elapsed > .35f && elapsed < walkSeconds + .35f;
            if (!reacted && elapsed >= .45f) { reacted = true; SetWeddingDramaBeat("crowd-reaction"); }
            if (!wideShot && elapsed >= 1.35f) { wideShot = true; SetWeddingDramaBeat("crowd-retreat-wide"); }
            UpdateWeddingAlarm(crowd, elapsed, first.position);
            float reveal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.30f, 3.55f, elapsed));
            SetDoorwayCamera(Vector3.Lerp(entrancePosition, widePosition, reveal),
                Vector3.Lerp(entranceFocus, wideFocus, reveal), Mathf.Lerp(48f, 50f, reveal));
            yield return null;
        }
        foreach (WeddingRetreatActor member in crowd)
        {
            member.rig.walking = false;
            member.rig.weddingStepDirection = Vector3.zero;
            member.rig.weddingAlarm = 0f;
        }
        CapturePoliceWitnessViewPose();
        SetWeddingDramaBeat("crowd-retreat-complete");
        firstRig.walking = secondRig.walking = false;
        ResetPoliceAnimatorSpeed(first);
        ResetPoliceAnimatorSpeed(second);
        PlayAnimatorStateIfAvailable(first, policeIdleStateName);
        PlayAnimatorStateIfAvailable(second, policeIdleStateName);
        if (firstAnimator != null) firstAnimator.Update(0f);
        if (secondAnimator != null) secondAnimator.Update(0f);
        EnsureCinematicActorGrounding(first, true);
        EnsureCinematicActorGrounding(second, true);

        Transform firstTarget = groomActor != null ? groomActor : (danceCenter != null ? danceCenter : transform);
        Transform secondTarget = femaleVillagerActor != null ? femaleVillagerActor : firstTarget;
        Quaternion firstFrom = first.rotation;
        Quaternion secondFrom = second.rotation;
        Quaternion firstTo = EntranceFacingRotation(first, firstTarget.position);
        Quaternion secondTo = EntranceFacingRotation(second, secondTarget.position);
        elapsed = 0f;
        while (elapsed < 0.55f)
        {
            elapsed += Time.deltaTime;
            float turn = Mathf.SmoothStep(0f, 1f, elapsed / 0.55f);
            first.rotation = Quaternion.Slerp(firstFrom, firstTo, turn);
            second.rotation = Quaternion.Slerp(secondFrom, secondTo, turn);
            yield return null;
        }

        firstRig.pointTarget=firstTarget; secondRig.pointTarget=secondTarget;
        firstRig.batonVisible=secondRig.batonVisible=true;
        elapsed = 0f;
        while (elapsed < 1.6f)
        {
            elapsed += Time.deltaTime;
            firstRig.pointProgress=Mathf.Clamp01(elapsed/1.3f);
            secondRig.pointProgress=Mathf.Clamp01((elapsed-0.2f)/1.4f);
            yield return null;
        }
        firstRig.pointProgress=secondRig.pointProgress=1f;
        yield return WeddingSpeakerShot(first, true);
        SetWeddingDramaBeat("police-order");
        yield return PlayPoliceVoicedLine("日警", "停止！婚禮立刻停止！", null, 2.6f, speakerActor: first);
        SetWeddingDramaBeat("police-insult");
        yield return PlayPoliceVoicedLine("日警", "這種野蠻婚禮，竟然還敢辦得這麼熱鬧？",
            policeInsultVoice, 4f, speakerActor: first);
        firstRig.pointTarget=secondRig.pointTarget=null;
        Chapter1IncidentRig leaderRig = groomActor != null ? PrepareDoorwayRig(groomActor, false) : null;
        if (leaderRig != null) { leaderRig.conversationTarget=first; leaderRig.speakingWeight=0.8f; }
        yield return WeddingSpeakerShot(groomActor, false);
        SetWeddingDramaBeat("leader-reply");
        yield return PlayPoliceVoicedLine("新郎", "我們只是辦婚禮，沒有冒犯。",
            groomReplyVoice, 3.2f, groomReplyVolumeScale, speakerActor: groomActor);
        if (leaderRig != null) leaderRig.speakingWeight=0f;
        firstRig.pointTarget=secondRig.pointTarget=null;
        // Keep the same pose lock alive for the existing subsequent story shots.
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

    private IEnumerator PrepareWeddingCrowdRetreat(List<WeddingRetreatActor> crowd,
        Vector3 center, float height, Vector3 policeStart)
    {
        var actors = new List<Transform>();
        AddWeddingRetreatActor(actors, groomActor);
        AddWeddingRetreatActor(actors, femaleVillagerActor);
        AddWeddingDeliveryGuests(actors, wineDeliveryTargets);
        AddWeddingDeliveryGuests(actors, foodDeliveryTargets);
        foreach (var dancer in weddingCrowdDancers)
            if (dancer) AddWeddingRetreatActor(actors, dancer.transform);

        // The north guest starts beyond the event hut and several dancers start
        // inside the rectangular collision of the round fire pit. Establish the
        // listening party during the cut, then take every visible step on open ground.
        var routes = new WeddingRetreatRoutes(this, WatchFireObstacleCenter(), height);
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
            if (routes.OpenLane(start, end)) lanes.Add((start, end));
            if (lanes.Count == actors.Count) break;
        }

        for (int i = 0; i < actors.Count; i++)
        {
            Transform actor = actors[i];
            if (actor.TryGetComponent(out Chapter1CircleDancer dancer))
            {
                dancer.SetCanCircleDance(false);
                dancer.enabled = false;
            }
            foreach (Behaviour component in actor.GetComponentsInChildren<Behaviour>(true))
            {
                string type = component.GetType().Name;
                if (type == "Chapter1HandHoldIK" || type == "Chapter1FaceFire"
                    || type == "Chapter1WeddingFaceCenter" || type == "Chapter1WeddingLimbDance"
                    || type == "NPCNaturalLookAt") component.enabled = false;
            }
            DetachActorFromDancePivot(actor);
            var animator = actor.GetComponentInChildren<Animator>(true);
            if (animator) { animator.applyRootMotion = false; animator.speed = 1f; }
            if (!actor.TryGetComponent(out Chapter1IncidentRig rig)) rig = actor.gameObject.AddComponent<Chapter1IncidentRig>();
            rig.Initialize(animator, false, .45f);
            rig.smoothLocomotion = true;
            rig.strideScale = .76f;
            if (actor.TryGetComponent(out Chapter1NpcGrounding grounding)) grounding.enabled = false;

            if (lanes.Count == 0)
            {
                Debug.LogWarning("[Wedding] No remaining clear entrance lane for " + actor.name);
                continue;
            }
            int index = 0;
            if (IsChildCharacter(animator))
            {
                // Stagger the children in the nearest row, in front of adult shoulders.
                for (int s = 1; s < lanes.Count; s++)
                    if (lanes[s].end.z < lanes[index].end.z) index = s;
            }
            var lane = lanes[index];
            lanes.RemoveAt(index);
            PlaceDoorwayActor(rig, lane.start);
            Vector3 listen = Vector3.ProjectOnPlane(policeStart - lane.start, Vector3.up);
            rig.Face(Quaternion.AngleAxis(16f + 25f * Mathf.Sin(i * 2.05f), Vector3.up) * listen);
            crowd.Add(new WeddingRetreatActor {
                actor = actor, rig = rig, recoilStart = lane.start, gathered = lane.end,
                delay = .44f + (i % 5) * .062f, duration = 2.45f + .10f * (i % 4)
            });
            if ((i % 2) == 1) yield return null;
        }
    }

    private void UpdateWeddingAlarm(List<WeddingRetreatActor> crowd, float elapsed, Vector3 police)
    {
        foreach (WeddingRetreatActor guest in crowd)
        {
            float t = elapsed - guest.delay;
            if (t < 0f) continue;
            float travel = Mathf.InverseLerp(.17f, guest.duration, t);
            // A quick recoil, then a slower settling step, both along the same
            // clear lane. The derivative stays continuous at the change of pace.
            float step = .42f * Mathf.SmoothStep(0f, 1f, travel / .44f)
                + .58f * Mathf.SmoothStep(0f, 1f, travel);
            Vector3 position = Vector3.Lerp(guest.recoilStart, guest.gathered, step);
            Vector3 delta = Vector3.ProjectOnPlane(position - guest.actor.position, Vector3.up);
            guest.rig.walking = delta.sqrMagnitude > .000001f;
            if (guest.rig.walking)
            {
                guest.rig.weddingStepDirection = delta.normalized;
                PlaceDoorwayActor(guest.rig, position);
            }
            guest.actor.rotation = Quaternion.RotateTowards(guest.actor.rotation,
                EntranceFacingRotation(guest.actor, police), 150f * Time.deltaTime);
            float flinch = Mathf.SmoothStep(0f, 1f, t / .25f)
                * Mathf.Lerp(1f, .48f, Mathf.SmoothStep(0f, 1f, (t - .46f) / .85f));
            guest.rig.weddingAlarm = flinch * (1f - Mathf.SmoothStep(0f, 1f, (travel - .82f) / .18f));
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
        if (Vector3.Distance(start + segment * along, center) < clearance)
        {
            Vector3 from = start - center, to = end - center;
            float angle = Vector3.SignedAngle(from, to, Vector3.up);
            float radius = Mathf.Max(clearance * 1.08f, Mathf.Min(from.magnitude, to.magnitude));
            int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(angle) / 12f));
            for (int step = 0; step <= steps; step++)
                path.Add(center + Quaternion.AngleAxis(angle * step / steps, Vector3.up) * from.normalized * radius);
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
