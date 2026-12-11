using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class Chapter1PerformanceController
{
    [Header("Silent Watch Continuation")]
    public Chapter1HutDoor incidentHutDoor;
    [Min(0.1f)] public float incidentDoorSwingSeconds = 0.85f;
    [Min(1f)] public float incidentEnterHutSeconds = 3.6f;
    [SerializeField] Texture2D watchWornBrideCloth;
    AudioSource hutInteriorAudio;
    readonly Dictionary<Renderer, bool> hutHiddenRenderers = new Dictionary<Renderer, bool>();
    [SerializeField] GameObject departureHut;
    bool doorwayWatchActive;
    float watchTensionVolume;
    Coroutine watchCrowdAdvance;

    IEnumerator DoorwayWatchRoutine()
    {
        if (incidentHutDoor == null)
            incidentHutDoor = FindFirstObjectByType<Chapter1HutDoor>();
        if (incidentHutDoor == null || incidentHutDoor.hinge == null)
        {
            Debug.LogError("[Doorway Watch] Missing authored hut door. Run Upgrade Watch Branch Door.");
            yield break;
        }
        doorwayWatchActive = true;
        cinematicStoryPlaying = true;
        SetPlayerControl(false);
        SetMission("你選擇沉默觀望。");
        if (tensionAmbience != null)
        {
            watchTensionVolume = tensionAmbience.volume;
            tensionAmbience.volume *= 0.3f;
        }
        PrepareHutInteriorAudio();
        watchCrowdAdvance = StartCoroutine(AdvanceWatchWitnesses());
        doorwayOfficer.frozen = doorwayVictim.frozen = false;
        doorwayOfficer.smoothLocomotion = doorwayVictim.smoothLocomotion = true;
        doorwayOfficer.pointTarget = doorwayVictim.pointTarget = null;
        doorwayOfficer.gripPartner = doorwayVictim.transform;
        doorwayVictim.gripPartner = doorwayOfficer.transform;
        doorwayVictim.resisting = true;
        Vector3 threshold = incidentHutDoor.Threshold;
        Vector3 insideOfficer = threshold - doorwayOut * doorwayHeight * 0.50f + doorwayRight * doorwayHeight * 0.18f;
        Vector3 insideVictim = threshold - doorwayOut * doorwayHeight * 0.35f - doorwayRight * doorwayHeight * 0.18f;

        SetWeddingDramaBeat("watch-door-opening");
        yield return SwingWatchDoor(1f);
        SetWeddingDramaBeat("watch-entering-hut");
        yield return MoveWatchPair(insideOfficer, insideVictim, incidentEnterHutSeconds, -doorwayOut);
        SetWeddingDramaBeat("watch-door-closing");
        yield return SwingWatchDoor(0f);
        // Hide only behind the fully closed, opaque door. No interior action is
        // staged, rendered, or shown from another camera.
        SetHutPairVisible(false);
        doorwayOfficer.batonVisible = false;
        doorwayOfficer.frozen = doorwayVictim.frozen = true;
        SetWeddingDramaBeat("watch-door-closed");
        float closedAt = Time.time;
        float hold = Mathf.Max(0.1f, hutInteriorHoldSeconds);
        float screamDelay = Mathf.Clamp(hutScreamDelaySeconds, 0f, Mathf.Max(0f, hold - 0.1f));
        bool screamed = false;
        while (Time.time - closedAt < hold)
        {
            if (!screamed && Time.time - closedAt >= screamDelay)
            {
                screamed = true;
                if (hutInteriorAudio.clip != null) hutInteriorAudio.Play();
                SetWeddingDramaBeat("watch-hut-scream");
            }
            yield return null;
        }
        hutInteriorAudio.Stop();
        if (dialogueUI != null) dialogueUI.HideInstant();
        Debug.Log($"[Doorway Watch] Closed-door hold: {Time.time - closedAt:F3} seconds.");
        // Restore the same positions behind the still-closed door before opening.
        ApplyWatchBrideCloth();
        SetHutPairVisible(true);
        doorwayOfficer.batonVisible = true;
        doorwayOfficer.frozen = doorwayVictim.frozen = false;
        doorwayOfficer.Face(doorwayOut);
        doorwayVictim.Face(doorwayOut);
        doorwayOfficer.gripWithLeft = false;
        doorwayVictim.gripWithLeft = true;
        doorwayOfficer.batonInLeftHand = true;
        SetWeddingDramaBeat("watch-door-reopening");
        yield return SwingWatchDoor(1f);
        SetWeddingDramaBeat("watch-dragging-out");
        Vector3 outsideOfficer = threshold + doorwayOut * doorwayHeight * 1.0f + doorwayRight * doorwayHeight * 0.19f;
        Vector3 outsideVictim = threshold + doorwayOut * doorwayHeight * 0.80f - doorwayRight * doorwayHeight * 0.19f;
        yield return MoveWatchPair(outsideOfficer, outsideVictim, Mathf.Max(3.2f, dragVictimBackOutSeconds), doorwayOut);
        doorwayOfficer.gripPartner = doorwayVictim.gripPartner = null;
        doorwayVictim.resisting = false;
        doorwayVictim.walking = false;
        doorwayVictim.BeginGuardingWeddingCloth();
        if (doorwayVictimFace) doorwayVictimFace.SetGuestDistress(.5f);
        SetWeddingDramaBeat("watch-woman-released");
        yield return new WaitForSeconds(0.9f);
        yield return WatchPoliceDeparture();
        morale -= 1;
        peopleInjured += 1;
        SaveChapterResult();
        chapterCompleted = true;
        cinematicStoryPlaying = false;
        SetMission("");
        SetWeddingDramaBeat("watch-complete");
        CleanupDoorwayWatch();
        // Keep the final composition intact until the configured chapter exit.
        // With automatic exit disabled it remains available for the next chapter.
        if (stopPlayModeAfterChapterEnding) StopChapterPlayMode();
    }

    void ApplyWatchBrideCloth()
    {
        if (!watchWornBrideCloth || !doorwayVictim) return;
        var block = new MaterialPropertyBlock();
        // The bride's body and face share this UV atlas, including display LODs.
        foreach (var skin in doorwayVictim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            skin.GetPropertyBlock(block);
            block.SetTexture("_BaseMap", watchWornBrideCloth);
            block.SetTexture("_MainTex", watchWornBrideCloth);
            skin.SetPropertyBlock(block);
        }
    }

    void PrepareHutInteriorAudio()
    {
        if (hutInteriorAudio == null)
        {
            var sound = new GameObject("Hut interior scream");
            sound.transform.SetParent(transform, false);
            hutInteriorAudio = sound.AddComponent<AudioSource>();
            var filter = sound.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 1700f;
        }
        hutInteriorAudio.transform.position = incidentHutDoor.Threshold - doorwayOut * doorwayHeight * 0.4f + Vector3.up * doorwayHeight * 0.65f;
        hutInteriorAudio.playOnAwake = false;
        hutInteriorAudio.loop = false;
        hutInteriorAudio.spatialBlend = 0.8f;
        hutInteriorAudio.rolloffMode = AudioRolloffMode.Linear;
        hutInteriorAudio.minDistance = doorwayHeight * 3f;
        hutInteriorAudio.maxDistance = doorwayHeight * 15f;
        hutInteriorAudio.volume = 0.9f;
        hutInteriorAudio.clip = GetHutCryClip();
        if (hutInteriorAudio.clip != null) hutInteriorAudio.clip.LoadAudioData();
    }

    IEnumerator SwingWatchDoor(float target)
    {
        float from = incidentHutDoor.OpenAmount;
        float seconds = Mathf.Max(0.1f, incidentDoorSwingSeconds);
        for (float elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
        {
            incidentHutDoor.SetOpen(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, elapsed / seconds)));
            yield return null;
        }
        incidentHutDoor.SetOpen(target);
    }

    IEnumerator MoveWatchPair(Vector3 officerEnd, Vector3 victimEnd, float seconds, Vector3 facing)
    {
        Vector3 officerStart = doorwayOfficer.transform.position, victimStart = doorwayVictim.transform.position;
        Quaternion officerFrom = doorwayOfficer.transform.rotation, victimFrom = doorwayVictim.transform.rotation;
        Vector3 towardBride = Vector3.ProjectOnPlane(doorwayVictim.transform.position - doorwayOfficer.transform.position, Vector3.up).normalized;
        doorwayOfficer.Face(facing * .55f + towardBride);
        doorwayVictim.Face((doorwayOut * .84f + doorwayRight * .45f).normalized);
        Quaternion officerTo = doorwayOfficer.transform.rotation, victimTo = doorwayVictim.transform.rotation;
        for (float elapsed = 0f; elapsed < 0.55f; elapsed += Time.deltaTime)
        {
            float blend = Mathf.SmoothStep(0f, 1f, elapsed / 0.55f);
            doorwayOfficer.transform.rotation = Quaternion.Slerp(officerFrom, officerTo, blend);
            doorwayVictim.transform.rotation = Quaternion.Slerp(victimFrom, victimTo, blend);
            yield return null;
        }
        doorwayOfficer.transform.rotation = officerTo; doorwayVictim.transform.rotation = victimTo;
        doorwayOfficer.walking = doorwayVictim.walking = true;
        doorwayOfficer.dragDirection = Vector3.ProjectOnPlane(officerEnd - officerStart, Vector3.up).normalized;
        doorwayVictim.dragDirection = Vector3.ProjectOnPlane(victimEnd - victimStart, Vector3.up).normalized;
        float length = Vector3.ProjectOnPlane(victimEnd - victimStart, Vector3.up).magnitude;
        for (float elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
        {
            DoorwayPullProgress(elapsed / seconds, length, out float lead, out float follow);
            PlaceWatchActor(doorwayOfficer, Vector3.Lerp(officerStart, officerEnd, lead));
            PlaceWatchActor(doorwayVictim, Vector3.Lerp(victimStart, victimEnd, follow));
            yield return null;
        }
        PlaceWatchActor(doorwayOfficer, officerEnd); PlaceWatchActor(doorwayVictim, victimEnd);
        doorwayOfficer.walking = doorwayVictim.walking = false;
        doorwayOfficer.dragDirection = doorwayVictim.dragDirection = Vector3.zero;
        doorwayVictim.braceWeight = 0f;
    }

    void PlaceWatchActor(Chapter1IncidentRig rig, Vector3 position)
    {
        PlaceDoorwayActor(rig, position);
        if (incidentHutDoor == null) return;
        Vector3 local = incidentHutDoor.transform.InverseTransformPoint(position);
        if (Mathf.Abs(local.x) < 5.1f && local.z > -2.8f && local.z < 9.8f)
        {
            float floor = incidentHutDoor.Threshold.y;
            if (TryGetIncidentSurfaceY(position, out float terrain)) floor = Mathf.Max(floor, terrain);
            rig.Ground(floor);
        }
    }

    void SetHutPairVisible(bool visible)
    {
        if (visible)
        {
            foreach (var saved in hutHiddenRenderers) if (saved.Key != null) saved.Key.enabled = saved.Value;
            hutHiddenRenderers.Clear();
            return;
        }
        foreach (Chapter1IncidentRig rig in new[] { doorwayOfficer, doorwayVictim })
            foreach (Renderer renderer in rig.GetComponentsInChildren<Renderer>(true))
                if (!hutHiddenRenderers.ContainsKey(renderer))
                {
                    hutHiddenRenderers.Add(renderer, renderer.enabled);
                    renderer.enabled = false;
                }
    }

    List<Chapter1IncidentRig> WatchWitnesses()
    {
        var actors = WeddingIncidentCast();
        var result = new List<Chapter1IncidentRig>();
        foreach (Transform actor in actors)
        {
            var rig = PrepareDoorwayRig(actor, false);
            if (rig.shoveFallProgress > 0f) continue;
            rig.walking = false; rig.frozen = false;
            rig.speakingWeight = rig.stumbleWeight = rig.pushWeight = 0f;
            rig.conversationTarget = null;
            result.Add(rig);
        }
        return result;
    }

    void TurnWatchWitnesses(List<Chapter1IncidentRig> crowd, Vector3 target)
    {
        foreach (var rig in crowd)
            rig.transform.rotation = Quaternion.RotateTowards(rig.transform.rotation,
                EntranceFacingRotation(rig.transform, target), 75f * Time.deltaTime);
    }

    Vector3 WatchFinalCameraGround()
    {
        return weddingDramaCenter + new Vector3(-1.75f, 0f, 1.6f) * doorwayHeight;
    }

    Vector3 WatchFireObstacleCenter()
    {
        Transform roast = FindTransformByName("烤豬");
        Renderer renderer = roast != null ? roast.GetComponent<Renderer>() : null;
        return renderer != null ? renderer.bounds.center : GetFireCenterPosition();
    }

    IEnumerator AdvanceWatchWitnesses()
    {
        // Four adults take a few steps out of the wedding group while the
        // camera watches the hut. Their complete movement runs in world space.
        // Everyone else keeps their established spot and turns to watch.
        var available = WatchWitnesses();
        available.Remove(doorwayVictim);
        available.RemoveAll(rig => rig.Height < doorwayHeight * 0.8f);
        Vector3 origin = WatchFinalCameraGround();
        Vector3[] slots = {
            origin + new Vector3(-0.85f, 0f, -0.58f) * doorwayHeight,
            origin + new Vector3(-0.85f, 0f, 0.58f) * doorwayHeight,
            origin + new Vector3(-1.35f, 0f, -0.90f) * doorwayHeight,
            origin + new Vector3(-1.35f, 0f, 0.90f) * doorwayHeight
        };
        var moving = new List<WeddingRetreatActor>();
        Vector3 fire = WatchFireObstacleCenter();
        var routes = new WeddingRetreatRoutes(this, fire, doorwayHeight);
        if (secondaryPoliceActor) routes.AvoidActor(secondaryPoliceActor.position);
        if (primaryPoliceActor && incidentHutDoor)
            routes.AvoidWalk(new List<Vector3> { primaryPoliceActor.position,
                incidentHutDoor.Threshold - doorwayOut * (.50f * doorwayHeight) + doorwayRight * (.18f * doorwayHeight) });
        foreach (Vector3 slot in slots)
        {
            Chapter1IncidentRig closest = null;
            float nearest = float.MaxValue;
            foreach (var rig in available)
            {
                float distance = Vector3.ProjectOnPlane(rig.transform.position - slot, Vector3.up).sqrMagnitude;
                if (distance < nearest) { nearest = distance; closest = rig; }
            }
            if (closest == null) break;
            available.Remove(closest);
            var path = BuildWeddingRetreatPath(closest.transform.position, slot, fire, doorwayHeight * 1.3f);
            path = routes.Follow(path);
            float length = WatchPathLength(path);
            float seconds = Mathf.Max(3f, length / (doorwayHeight * 0.60f));
            moving.Add(new WeddingRetreatActor { actor = closest.transform, rig = closest,
                path = path, length = length, duration = seconds, delay = moving.Count * 0.2f });
        }
        for (float elapsed = 0f; !UpdateWeddingCrowdRetreat(moving, elapsed, incidentDoorPosition, false); elapsed += Time.deltaTime)
            yield return null;
    }

    IEnumerator WatchPoliceDeparture()
    {
        if (watchCrowdAdvance != null) { yield return watchCrowdAdvance; watchCrowdAdvance = null; }
        var first = PrepareDoorwayRig(primaryPoliceActor, true);
        var second = PrepareDoorwayRig(secondaryPoliceActor, true);
        foreach (var rig in new[] { first, second })
        {
            rig.gripPartner = rig.gripTarget = rig.pointTarget = rig.conversationTarget = null;
            rig.speakingWeight = rig.pushWeight = 0f; rig.strike = false; rig.frozen = false;
        }
        first.BeginDepartureWalk(0.12f);
        second.BeginDepartureWalk(0.48f);
        var crowd = WatchWitnesses();
        Vector3 firstMark = WeddingStagePoint(-4.88f, 1.65f, doorwayHeight);
        Vector3 secondMark = WeddingStagePoint(-4.08f, 1.85f, doorwayHeight);
        // One officer clears the woman and passes north of the witnesses.
        // The guard comes around their southern flank. They meet beyond the last row.
        var firstPath = new List<Vector3> {
            first.transform.position,
            first.transform.position + (doorwayOut * .62f + doorwayRight * .06f) * doorwayHeight,
            WeddingStagePoint(-3.72f, 3.52f, doorwayHeight),
            WeddingStagePoint(-4.62f, 2.79f, doorwayHeight), firstMark
        };
        var secondPath = new List<Vector3> {
            second.transform.position, WeddingStagePoint(-4.52f, -3.36f, doorwayHeight),
            WeddingStagePoint(-4.79f, -2.32f, doorwayHeight),
            WeddingStagePoint(-4.34f, -.18f, doorwayHeight), secondMark
        };
        SetWeddingDramaBeat("watch-police-regroup");
        if (dialogueUI != null) dialogueUI.HideInstant();
        Vector3 focus = WeddingStagePoint(-5.02f, 1.17f, doorwayHeight);
        if (TryGetIncidentSurfaceY(focus, out float laneFloor)) focus.y = laneFloor;
        Coroutine closingNarration = null;
        yield return CutWeddingWitness(WatchFinalCameraGround(), focus + Vector3.up * (.61f * doorwayHeight), 68f,
            onCut: () => closingNarration = StartCoroutine(NarratePoliceDeparture(first, second)));
        float departureStarted = Time.time;
        yield return WalkWatchPaths(first, firstPath, second, secondPath, crowd, .64f);

        // Follow the lane around the house in single file. Both final marks are
        // behind its far wall from the witnesses, even when the viewer turns.
        firstMark = first.transform.position;
        secondMark = second.transform.position;
        var leaveFirst = WatchLaneBehindHut(firstMark);
        var leaveSecond = new List<Vector3> { secondMark };
        leaveSecond.AddRange(leaveFirst);
        SetWeddingDramaBeat("watch-police-departure");
        yield return WalkWatchPaths(first, leaveFirst, second, leaveSecond, crowd, .68f, GetFlatDistance(firstMark, secondMark));
        first.gameObject.SetActive(false);
        second.gameObject.SetActive(false);
        SetWeddingDramaBeat("watch-departure-tableau");
        float holdUntil = Mathf.Max(Time.time + .5f, departureStarted + minimumPoliceExitSeconds);
        yield return closingNarration;
        while (Time.time < holdUntil) yield return null;
    }

    IEnumerator NarratePoliceDeparture(Chapter1IncidentRig first, Chapter1IncidentRig second)
    {
        // If the player looks elsewhere throughout the walk, still play the closing line before leaving.
        while (chapterViewCamera && first.gameObject.activeSelf)
        {
            bool shotVisible = !fadeCanvas || fadeCanvas.alpha < 1f;
            if (shotVisible && (CanSeeDepartingOfficer(first) || CanSeeDepartingOfficer(second))) break;
            yield return null;
        }
        yield return PlayWeddingClosingNarration();
    }

    bool CanSeeDepartingOfficer(Chapter1IncidentRig officer)
    {
        if (!officer.Head || !officer.Hips) return false;
        Vector3 head = officer.Head.position;
        Vector3 upperBack = Vector3.Lerp(officer.Hips.position, head, .65f);
        if (Vector3.Dot(officer.Forward, upperBack - chapterViewCamera.transform.position) <= 0f) return false;

        bool Visible(Vector3 point, Camera.MonoOrStereoscopicEye eye)
        {
            Vector3 p = chapterViewCamera.WorldToViewportPoint(point, eye);
            if (p.z < chapterViewCamera.nearClipPlane || p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f) return false;
            Ray sight = chapterViewCamera.ViewportPointToRay(p, eye);
            return !Physics.Linecast(sight.origin, point, out RaycastHit hit, chapterViewCamera.cullingMask,
                       QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(officer.transform);
        }

        bool VisibleInEye(Camera.MonoOrStereoscopicEye eye) => Visible(upperBack, eye) || Visible(head, eye);
        return chapterViewCamera.stereoEnabled
            ? VisibleInEye(Camera.MonoOrStereoscopicEye.Left) || VisibleInEye(Camera.MonoOrStereoscopicEye.Right)
            : VisibleInEye(Camera.MonoOrStereoscopicEye.Mono);
    }

    List<Vector3> WatchLaneBehindHut(Vector3 start)
    {
        float h = doorwayHeight;
        var wall = departureHut ? departureHut.GetComponent<Renderer>() : null;
        Bounds bounds = wall ? wall.bounds : new Bounds(WeddingStagePoint(-7.42f, -1.32f, h),
            new Vector3(2.86f, 2.74f, 3.63f) * h);
        float east = bounds.max.x + .48f * h;
        float south = bounds.min.z - .55f * h;
        Vector3 Mark(float x, float z) => new Vector3(x, start.y, z);
        return new List<Vector3> {
            start, Mark(east, bounds.max.z + .18f * h),
            Mark(east, bounds.min.z + .44f * h),
            Mark(bounds.max.x + .21f * h, south + .18f * h),
            Mark(bounds.max.x - .32f * h, south),
            Mark(bounds.min.x + .29f * h, south),
            Mark(bounds.min.x - .43f * h, south + .41f * h),
            Mark(bounds.min.x - .48f * h, bounds.center.z - .69f * h)
        };
    }

    IEnumerator WalkWatchPaths(Chapter1IncidentRig first, List<Vector3> firstPath,
        Chapter1IncidentRig second, List<Vector3> secondPath, List<Chapter1IncidentRig> crowd, float speedInHeights, float trailingGap = 0f)
    {
        var routes = new WeddingRetreatRoutes(this, WatchFireObstacleCenter(), doorwayHeight);
        foreach (var witness in crowd)
            if (witness && witness.gameObject.activeInHierarchy) routes.AvoidActor(witness.transform.position);
        firstPath = routes.Follow(firstPath);
        secondPath = routes.Follow(secondPath);
        float a = WatchPathLength(firstPath), b = Mathf.Max(0f, WatchPathLength(secondPath) - trailingGap);
        // Finish the turn before travelling so the first steps do not slide
        // sideways while the officers are still facing the courtyard.
        Quaternion firstFrom = first.transform.rotation, secondFrom = second.transform.rotation;
        Quaternion firstFacing = EntranceFacingRotation(first.transform, firstPath[1]);
        Quaternion secondFacing = EntranceFacingRotation(second.transform, secondPath[1]);
        float turnSeconds = Mathf.Max(Quaternion.Angle(firstFrom, firstFacing),
            Quaternion.Angle(secondFrom, secondFacing)) / 130f;
        first.walking = second.walking = false;
        for (float elapsed = 0f; elapsed < turnSeconds; elapsed += Time.deltaTime)
        {
            float turn = Mathf.SmoothStep(0f, 1f, elapsed / turnSeconds);
            first.transform.rotation = Quaternion.Slerp(firstFrom, firstFacing, turn);
            second.transform.rotation = Quaternion.Slerp(secondFrom, secondFacing, turn);
            TurnWatchWitnesses(crowd, (first.transform.position + second.transform.position) * 0.5f);
            yield return null;
        }
        first.transform.rotation = firstFacing; second.transform.rotation = secondFacing;
        float duration = Mathf.Max(1f, Mathf.Max(a, b) / (doorwayHeight * speedInHeights));
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float progress = WatchWalkProgress(Mathf.Clamp01(elapsed / duration));
            SampleWatchPath(first, firstPath, a * progress);
            SampleWatchPath(second, secondPath, b * progress);
            TurnWatchWitnesses(crowd, (first.transform.position + second.transform.position) * 0.5f);
            yield return null;
        }
        SampleWatchPath(first, firstPath, a); SampleWatchPath(second, secondPath, b);
        first.walking = second.walking = false;
    }

    static float WatchWalkProgress(float t)
    {
        // Short acceleration/deceleration, constant speed through the shot.
        const float ramp = 0.08f;
        if (t < ramp) return t * t / (2f * ramp * (1f - ramp));
        if (t > 1f - ramp) return 1f - (1f - t) * (1f - t) / (2f * ramp * (1f - ramp));
        return (t - ramp * 0.5f) / (1f - ramp);
    }

    static float WatchPathLength(List<Vector3> path)
    {
        float length = 0f;
        for (int i = 1; i < path.Count; i++) length += Vector3.ProjectOnPlane(path[i] - path[i - 1], Vector3.up).magnitude;
        return length;
    }

    static Vector3 WatchPathPoint(List<Vector3> path, float distance, out Vector3 tangent)
    {
        tangent = Vector3.zero;
        for (int i = 1; i < path.Count; i++)
        {
            Vector3 segment = Vector3.ProjectOnPlane(path[i] - path[i - 1], Vector3.up);
            float length = segment.magnitude;
            if (length < .001f) continue;
            tangent = segment / length;
            if (distance <= length) return path[i - 1] + tangent * Mathf.Max(0f, distance);
            distance -= length;
        }
        return path[path.Count - 1];
    }

    void SampleWatchPath(Chapter1IncidentRig rig, List<Vector3> path, float distance)
    {
        Vector3 point = WatchPathPoint(path, distance, out var tangent);
        TurnDoorwayActor(rig, tangent, 130f);
        rig.walking = GetFlatDistance(point, rig.transform.position) > .0002f;
        PlaceWatchActor(rig, point);
    }

    void CleanupDoorwayWatch()
    {
        if (doorwayVictim != null) doorwayVictim.strugglingInPlace = false;
        if (doorwayVictim != null) doorwayVictim.StationaryGrip = null;
        if (doorwayOfficer != null) doorwayOfficer.StationaryGrip = null;
        if (hutInteriorAudio != null) hutInteriorAudio.Stop();
        if (watchCrowdAdvance != null) { StopCoroutine(watchCrowdAdvance); watchCrowdAdvance = null; }
        SetHutPairVisible(true);
        if (!doorwayWatchActive) return;
        foreach (var rig in new[] { doorwayOfficer, doorwayVictim })
            if (rig != null) { rig.walking = rig.frozen = false; rig.gripPartner = null; }
        if (doorwayOfficer != null) doorwayOfficer.batonVisible = true;
        if (tensionAmbience != null) tensionAmbience.volume = watchTensionVolume;
        doorwayWatchActive = false;
    }
}
