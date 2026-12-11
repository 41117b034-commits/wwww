using System.Collections;
using UnityEngine;

public partial class Chapter1PerformanceController
{
    [Header("Doorway Incident")]
    public Vector3 incidentDoorPosition = new Vector3(3686f, -5826.4f, -63f);
    public Vector3 incidentDoorOutward = Vector3.back;
    [Min(0.1f)] public float incidentDoorDragSeconds = 5.5f;
    [Min(0.1f)] public float incidentKnockoutHoldSeconds = 3f;
    private const string DoorwayProtest = "放開我！";
    private const string WeddingClosingLine = "族人們望著警察的背影，卻無能為力。";
    private const float DoorwayReactionSeconds = .75f;
    bool doorwayStaged;
    Chapter1IncidentRig doorwayOfficer, doorwayVictim;
    Chapter2SpeechFace doorwayVictimFace;
    Vector3 doorwayPoliceRest, doorwayVictimRest, doorwayOut, doorwayRight;
    float doorwayHeight;
    Texture2D doorwayVignette;
    float doorwayVignetteAmount;
    Mesh doorwayHandMesh;
    GameObject doorwayFallenHand;

    void OnDestroy()
    {
        if (actionBadgeSprite)
        {
            Destroy(actionBadgeSprite.texture);
            Destroy(actionBadgeSprite);
        }
        if (doorwayHandMesh != null) Destroy(doorwayHandMesh);
        if (doorwayFallenHand != null) Destroy(doorwayFallenHand);
        if (doorwayVignette != null) Destroy(doorwayVignette);
    }

    void CreateDoorwayFallenHand(Vector3 cameraPosition, Vector3 bodyForward)
    {
        if (doorwayFallenHand || (weddingTracking && weddingTracking.HasHeadset)) return;
        Vector3 forward = Vector3.ProjectOnPlane(bodyForward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = -doorwayOut;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 center = cameraPosition + (forward * .22f - right * .18f) * doorwayHeight;
        if (TryGetIncidentSurfaceY(center, out float floor)) center.y = floor + doorwayHeight * .025f;

        var hands = GetPlayerHandsRoot();
        SkinnedMeshRenderer source = null;
        if (hands)
            foreach (var candidate in hands.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (candidate.name.ToLowerInvariant().Contains("hand.l")) { source = candidate; break; }
        if (!source)
        {
            if (!cupHandMesh || !cupHandSkin) return;
            doorwayFallenHand = new GameObject("Player fallen left hand", typeof(MeshFilter), typeof(MeshRenderer));
            doorwayFallenHand.GetComponent<MeshFilter>().sharedMesh = cupHandMesh;
            doorwayFallenHand.GetComponent<MeshRenderer>().sharedMaterial = cupHandSkin;
            doorwayFallenHand.transform.localScale = new Vector3(-1f, 1f, 1f) * (doorwayHeight / 1.75f);
            doorwayFallenHand.transform.SetPositionAndRotation(center, Quaternion.LookRotation(forward + right * .30f));
            return;
        }
        doorwayHandMesh = new Mesh { name = "Incident fallen left hand" }; source.BakeMesh(doorwayHandMesh);
        Bounds bounds = doorwayHandMesh.bounds; Vector3 size = bounds.size;
        Vector3 longAxis = size.x > size.y ? (size.x > size.z ? Vector3.right : Vector3.forward) : (size.y > size.z ? Vector3.up : Vector3.forward);
        Vector3 thinAxis = size.x < size.y ? (size.x < size.z ? Vector3.right : Vector3.forward) : (size.y < size.z ? Vector3.up : Vector3.forward);
        if (longAxis == thinAxis) return;
        float length = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        foreach (var bone in source.bones)
        {
            if (bone == null) continue; string name = bone.name.ToLowerInvariant();
            if (name.Contains("wrist") || name == "hand.l")
            { if (Vector3.Dot(bounds.center - source.transform.InverseTransformPoint(bone.position), longAxis) < 0) longAxis = -longAxis; break; }
        }
        Quaternion rotation = Quaternion.LookRotation((right * 0.75f + forward).normalized, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(-longAxis, thinAxis));
        float scale = doorwayHeight * 0.36f / Mathf.Max(0.001f, length);
        doorwayFallenHand = new GameObject("Player fallen left hand");
        doorwayFallenHand.AddComponent<MeshFilter>().sharedMesh = doorwayHandMesh;
        doorwayFallenHand.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
        doorwayFallenHand.transform.localScale = Vector3.one * scale;
        doorwayFallenHand.transform.SetPositionAndRotation(center - rotation * (bounds.center * scale), rotation);
    }

    Chapter1IncidentRig PrepareDoorwayRig(Transform actor, bool isPolice)
    {
        var rig = actor.GetComponent<Chapter1IncidentRig>();
        if (rig == null) rig = actor.gameObject.AddComponent<Chapter1IncidentRig>();
        rig.Initialize(actor.GetComponentInChildren<Animator>(true), isPolice, useBindFootHeading: true);
        return rig;
    }
    void PreparePoliceProportions()
    {
        float height = Mathf.Max(GetVisibleRigHeight(femaleVillagerActor), GetVisibleRigHeight(groomActor)) * 1.04f;
        foreach (Transform actor in new[] { primaryPoliceActor, secondaryPoliceActor })
        {
            if (actor == null) continue;
            actor.rotation = Quaternion.Euler(0, actor.eulerAngles.y, 0);
            Vector3 scale = actor.lossyScale;
            actor.localScale = Vector3.Scale(actor.localScale, new Vector3(scale.y / scale.x, 1f, scale.y / scale.z));
            if (weddingElder && normalizeWeddingNpcProportions
                && Chapter1PlayerScale.TryGetStandingHeight(actor.GetComponentInChildren<Animator>(), out float stature))
                actor.localScale *= Chapter1PlayerScale.OfficerStature * Chapter1PlayerScale.UnitsPerMetre / stature;
            else
            {
                float current = GetVisibleRigHeight(actor);
                if (current > 0.1f) actor.localScale *= height / current;
            }
            incidentPoliceScaleAdjusted.Add(actor);
            PrepareDoorwayRig(actor, true);
        }
    }
    void PlaceDoorwayActor(Chapter1IncidentRig rig, Vector3 position)
    {
        rig.transform.position = position;
        if (TryGetIncidentSurfaceY(position, out float ground)) rig.Ground(ground);
    }
    void SetDoorwayCamera(Vector3 position, Vector3 focus, float fov, float roll = 0)
    {
        if (incidentCameraView == null) return;
        Camera camera = incidentCameraView.GetComponent<Camera>();
        if (camera != null && !incidentCameraPoseLock) { camera.fieldOfView = fov; camera.rect = new Rect(0, 0, 1, 1); }
        SetCinematicCameraPose(incidentCameraView, incidentCameraPoseLock, position,
            Quaternion.LookRotation(focus - position, Vector3.up) * Quaternion.Euler(0, 0, roll));
    }
    void TurnDoorwayActor(Chapter1IncidentRig rig, Vector3 direction, float degreesPerSecond)
    {
        Quaternion from = rig.transform.rotation;
        rig.Face(direction);
        rig.transform.rotation = Quaternion.RotateTowards(from, rig.transform.rotation,
            degreesPerSecond * Time.deltaTime);
    }

    IEnumerator DoorwayIncidentRoutine()
    {
        if (incidentHutDoor != null) incidentHutDoor.SetOpen(0f);
        Transform officer = primaryPoliceActor != null ? primaryPoliceActor : secondaryPoliceActor;
        if (officer == null || femaleVillagerActor == null) { Debug.LogError("[Doorway] Missing incident actors."); yield break; }
        StopIncidentActorMotions(true);
        RestoreIncidentShotOccluders();
        doorwayOfficer = PrepareDoorwayRig(officer, true);
        doorwayVictim = PrepareDoorwayRig(femaleVillagerActor, false);
        doorwayOfficer.ClearInteractionPose();
        doorwayVictim.ClearInteractionPose();
        doorwayOfficer.smoothLocomotion = doorwayVictim.smoothLocomotion = true;
        doorwayHeight = Mathf.Max(doorwayOfficer.Height, doorwayVictim.Height);
        doorwayOut = Vector3.ProjectOnPlane(incidentDoorOutward, Vector3.up).normalized;
        doorwayRight = Vector3.Cross(Vector3.up, -doorwayOut).normalized;
        Vector3 door = incidentDoorPosition;
        if (TryGetIncidentSurfaceY(door, out float floor)) door.y = floor;
        doorwayPoliceRest = door + doorwayOut * doorwayHeight * 0.16f;
        doorwayVictimRest = doorwayPoliceRest - doorwayRight * doorwayHeight * .45f + doorwayOut * doorwayHeight * .12f;
        doorwayOfficer.batonVisible = true;
        doorwayOfficer.batonInLeftHand = true;
        // The officer approaches from the bride's left. Keep the near wrist
        // throughout the escort so her arm never crosses her chest.
        doorwayOfficer.gripWithLeft = false;
        doorwayVictim.gripWithLeft = true;
        doorwayOfficer.frozen = doorwayVictim.frozen = false;
        doorwayStaged = true;
        incidentCameraView = GetPlayerViewTransform();
        if (incidentCameraPoseLock == null) incidentCameraPoseLock = BeginCinematicCameraPoseLock(incidentCameraView);

        // Keep both roots where the shove and the crowd retreat actually ended.
        // The approach stops within reach of the bride before either wrist moves.
        Vector3 brideStart = WeddingActorFloor(femaleVillagerActor);
        Vector3 officerAtBride = brideStart + (doorwayPoliceRest - doorwayVictimRest);
        // Stay outside the front row, then turn in from the open side of the bride.
        Vector3 aisle = brideStart - (doorwayRight * .28f + doorwayOut * 1.28f) * doorwayHeight;
        var path = BuildWeddingRetreatPath(officer.position, aisle, WatchFireObstacleCenter(), doorwayHeight * 1.2f);
        path.Add(officerAtBride);
        var routes = new WeddingRetreatRoutes(this, WatchFireObstacleCenter(), doorwayHeight);
        foreach (var witness in WeddingIncidentCast())
            if (witness != femaleVillagerActor) routes.AvoidActor(witness.position);
        if (secondaryPoliceActor) routes.AvoidActor(secondaryPoliceActor.position);
        path = routes.Follow(path);
        officerAtBride = path[path.Count - 1];
        float distance = WatchPathLength(path);
        float runSeconds = Mathf.Max(0.95f, distance / (doorwayHeight * 1.38f));
        SetWeddingDramaBeat("police-run-to-bride");
        Vector3 firstStep = path.Find(point =>
            Vector3.ProjectOnPlane(point - officer.position, Vector3.up).sqrMagnitude > 0.01f);
        Quaternion turnFrom = officer.rotation;
        Quaternion turnTo = EntranceFacingRotation(officer, firstStep);
        float turnSeconds = Quaternion.Angle(turnFrom, turnTo) / 220f;
        for (float elapsed = 0f; elapsed < turnSeconds; elapsed += Time.deltaTime)
        {
            officer.rotation = Quaternion.Slerp(turnFrom, turnTo, Mathf.SmoothStep(0f, 1f, elapsed / turnSeconds));
            yield return null;
        }
        officer.rotation = turnTo;
        doorwayOfficer.strideScale = 1.58f;
        doorwayOfficer.running = doorwayOfficer.walking = true;
        for (float elapsed = 0f; elapsed < runSeconds; elapsed += Time.deltaTime)
        {
            float t = WatchWalkProgress(elapsed / runSeconds);
            SampleWatchPath(doorwayOfficer, path, distance * t);
            Vector3 brideFacing = officer.position - femaleVillagerActor.position + doorwayOut * (doorwayHeight * 0.44f * t);
            TurnDoorwayActor(doorwayVictim, brideFacing, 120f);
            yield return null;
        }
        PlaceDoorwayActor(doorwayOfficer, officerAtBride);
        doorwayOfficer.running = doorwayOfficer.walking = false;
        doorwayOfficer.strideScale = 1f;
        doorwayOfficer.partnerGripWeight = doorwayVictim.partnerGripWeight = 0f;
        doorwayOfficer.gripPartner = femaleVillagerActor;
        doorwayVictim.gripPartner = officer;
        SetWeddingDramaBeat("police-takes-wrist");
        Vector3 pickup = (officerAtBride + brideStart) * 0.5f;
        if (TryGetIncidentSurfaceY(pickup, out float pickupFloor)) pickup.y = pickupFloor;
        const float reachSeconds = 0.75f;
        for (float elapsed = 0f; elapsed < reachSeconds; elapsed += Time.deltaTime)
        {
            TurnDoorwayActor(doorwayOfficer, brideStart - officerAtBride, 170f);
            TurnDoorwayActor(doorwayVictim, officerAtBride - brideStart + doorwayOut * (doorwayHeight * 0.44f), 120f);
            doorwayOfficer.partnerGripWeight = doorwayVictim.partnerGripWeight =
                Mathf.SmoothStep(0f, 1f, elapsed / reachSeconds);
            yield return null;
        }
        doorwayOfficer.partnerGripWeight = doorwayVictim.partnerGripWeight = 1f;
        doorwayVictim.resisting = true;
        doorwayVictimFace = Chapter1SpeechFaces.For(femaleVillagerActor);
        if (doorwayVictimFace) doorwayVictimFace.SetGuestDistress(.96f);
        yield return new WaitForSeconds(0.25f);

        SetWeddingDramaBeat("doorway-drag");
        Vector3 halfWidth = Vector3.ProjectOnPlane(officerAtBride - brideStart, Vector3.up) * .5f;
        Vector3 arrival = (doorwayPoliceRest + doorwayVictimRest) * .5f;
        Vector3 dragView = brideStart + (doorwayRight * 1.07f + doorwayOut * 1.12f) * doorwayHeight;
        Vector3 firstFocus = pickup + (Vector3.up * .62f - doorwayOut * .42f) * doorwayHeight;
        yield return CutWeddingWitness(dragView, firstFocus, 66f);
        // Enclose the wood rack, roast and stones, plus both bodies at their held-wrist spacing.
        Transform roast = FindTransformByName("烤豬");
        Vector3 fire = WatchFireObstacleCenter();
        float fireRadius = 1.2f * doorwayHeight;
        if (roast && TryGetVisibleBounds(roast, out Bounds fireBounds))
        {
            foreach (var collider in roast.GetComponentsInChildren<Collider>())
                if (collider.enabled && !collider.isTrigger) fireBounds.Encapsulate(collider.bounds);
            fire = fireBounds.center;
            fireRadius = new Vector2(fireBounds.extents.x, fireBounds.extents.z).magnitude;
        }
        Vector3 besideJars = WeddingStagePoint(-2.37f, -1.67f, doorwayHeight);
        var escort = BuildWeddingRetreatPath(besideJars, arrival, fire,
            fireRadius + halfWidth.magnitude + .30f * doorwayHeight);
        escort.Insert(0, pickup);
        escort = routes.Follow(escort, halfWidth);
        arrival = escort[escort.Count - 1];
        doorwayPoliceRest = arrival + halfWidth;
        doorwayVictimRest = arrival - halfWidth;
        float escortLength = WatchPathLength(escort);
        bool atDoorView = false;
        float dragSeconds = Mathf.Max(incidentDoorDragSeconds, escortLength / (doorwayHeight * 0.49f));
        doorwayOfficer.walking = doorwayVictim.walking = true;
        doorwayVictim.strideScale = 1.04f;
        for (float elapsed = 0f; elapsed < dragSeconds; elapsed += Time.deltaTime)
        {
            DoorwayPullProgress(elapsed / dragSeconds, escortLength, out float t, out float follow);
            Vector3 pair = WatchPathPoint(escort, escortLength * t, out var tangent);
            Vector3 bridePoint = WatchPathPoint(escort, escortLength * follow, out var brideTangent);
            PlaceWatchActor(doorwayOfficer, pair + halfWidth);
            PlaceWatchActor(doorwayVictim, bridePoint - halfWidth);
            doorwayOfficer.dragDirection = tangent;
            doorwayVictim.dragDirection = brideTangent;
            Vector3 towardBride = Vector3.ProjectOnPlane(femaleVillagerActor.position - officer.position, Vector3.up).normalized;
            TurnDoorwayActor(doorwayOfficer, tangent * .55f + towardBride, 140f);
            // She turns back toward the witnesses and sets her feet against the pull.
            TurnDoorwayActor(doorwayVictim, doorwayOut * .95f + doorwayRight * .60f, 115f);
            if (!atDoorView && t >= .65f)
            {
                // Once the pair clears the fire, watch them approach from beside the doorway.
                atDoorView = true;
                Vector3 porch = door + (doorwayOut * .47f - doorwayRight * 1.56f) * doorwayHeight;
                Vector3 eye = DoorwayEyeAt(porch, .91f);
                Vector3 arriving = DoorwayEyeAt(arrival, .60f) - eye;
                Vector3 approaching = DoorwayEyeAt(pair, .62f) - eye;
                Vector3 look = Vector3.Slerp(approaching.normalized, arriving.normalized, .65f);
                yield return CutWeddingWitness(porch, eye + look * doorwayHeight, 72f);
            }
            yield return null;
        }
        PlaceWatchActor(doorwayOfficer, doorwayPoliceRest);
        PlaceWatchActor(doorwayVictim, doorwayVictimRest);
        doorwayOfficer.walking = doorwayVictim.walking = false;
        doorwayOfficer.dragDirection = doorwayVictim.dragDirection = Vector3.zero;
        doorwayVictim.braceWeight = 0f;
        Quaternion policeTurnFrom = officer.rotation, victimTurnFrom = femaleVillagerActor.rotation;
        doorwayOfficer.Face(doorwayOut + doorwayRight * 0.15f);
        doorwayVictim.Face(doorwayRight * 0.50f + doorwayOut * .86f);
        Quaternion policeTurnTo = officer.rotation, victimTurnTo = femaleVillagerActor.rotation;
        for (float t = 0; t < 0.65f; t += Time.deltaTime)
        {
            float blend = Mathf.SmoothStep(0, 1, t / 0.65f);
            officer.rotation = Quaternion.Slerp(policeTurnFrom, policeTurnTo, blend);
            femaleVillagerActor.rotation = Quaternion.Slerp(victimTurnFrom, victimTurnTo, blend);
            yield return null;
        }
        officer.rotation = policeTurnTo; femaleVillagerActor.rotation = victimTurnTo;
        doorwayVictim.strugglingInPlace = true;
        doorwayOfficer.AnchorPartnerGrip();
        yield return PlayPoliceVoicedLine("新娘", DoorwayProtest, femaleResistVoice, 2.2f,
            holdForCaption: true, speakerActor: doorwayVictim.transform);
        if (dialogueUI != null) dialogueUI.HideInstant();
        if (Chapter1StorySubtitleBridge.Instance) Chapter1StorySubtitleBridge.Instance.HideImmediate();
        fallbackLine = fallbackSpeaker = "";
        fallbackLineUntil = 0f;
        // Keep her resistance and the held wrist visible for a beat before accepting input.
        yield return new WaitForSeconds(DoorwayReactionSeconds);
        ShowConflictChoice();
        SetWeddingDramaBeat("doorway-choice");
        Debug.Log("[Doorway] Choice ready; both actors held at the entrance.");
    }

    // The lead keeps walking. Her weight stays on one foot first, then her body
    // catches up within the same short step. Both roots finish on their marks.
    void DoorwayPullProgress(float time, float length, out float lead, out float follow)
    {
        lead = WatchWalkProgress(Mathf.Clamp01(time));
        int steps = Mathf.Max(1, Mathf.RoundToInt(length / Mathf.Max(.01f, doorwayHeight * .25f)));
        float distance = lead * steps;
        int step = Mathf.Min(steps - 1, Mathf.FloorToInt(distance));
        float phase = distance - step;
        float plant = (step & 1) == 0 ? .24f : .16f;
        float recovery = Mathf.InverseLerp(plant, .98f, phase);
        follow = (step + Mathf.SmoothStep(0f, 1f, recovery)) / steps;
        float settling = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distance * 4f))
            * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((steps - distance) * 4f));
        doorwayVictim.braceWeight = settling * (.5f + .5f * Mathf.Cos((phase - plant) * Mathf.PI * 2f));
    }

    IEnumerator PlayWeddingClosingNarration()
    {
        var voice = GameLanguageSettings.ChineseVoice ? null : Resources.Load<AudioClip>("Chapter1Voice/15_closing_tegu");
        yield return PlayPoliceVoicedLine("旁白", WeddingClosingLine, voice, 4.2f, holdForCaption: true);
    }
    IEnumerator ResolveDoorwayChoice(ConflictChoice choice)
    {
        if (choiceUI != null) choiceUI.Hide();
        if (dialogueUI != null) dialogueUI.HideInstant();
        if (choice == ConflictChoice.Watch)
        {
            doorwayVictim.strugglingInPlace = false;
            doorwayOfficer.StationaryGrip = doorwayVictim.StationaryGrip = null;
            yield return DoorwayWatchRoutine();
            yield break;
        }

        yield return ApproachAndHelpBride();
        yield return DoorwayOfficerInterrupts();
    }

    Vector3 DoorwayEyeAt(Vector3 position, float relativeHeight)
    {
        if (TryGetIncidentSurfaceY(position, out float floor)) position.y = floor;
        position.y += doorwayHeight * relativeHeight;
        return position;
    }

    IEnumerator ApproachAndHelpBride()
    {
        SetWeddingDramaBeat("intervene-approach");
        Coroutine call = StartCoroutine(PlayPoliceVoicedLine("你", "住手！放開她！", playerInterveneVoice, 1.8f));
        // Step in on the courtyard side, facing her offered wrist. The officer
        // can step straight out from the doorway without crossing her position.
        Vector3 towardPlayer = (doorwayOut * .85f + doorwayRight * .40f).normalized;
        Vector3 forward = -towardPlayer;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        // Approach her free side so the joined hands lie in reach of both shoulders.
        Vector3 near = DoorwayEyeAt(OfferedWrist()
            + (towardPlayer * .22f - right * .105f) * doorwayHeight, .85f);
        Transform wrist = doorwayVictim.gripWithLeft ? doorwayVictim.RightHand : doorwayVictim.LeftHand;
        Camera camera = incidentCameraView.GetComponent<Camera>();
        yield return CutWeddingWitness(near, Vector3.Lerp(wrist.position, doorwayVictim.Head.position, .42f), 65f, .85f);
        yield return call;

        SetWeddingDramaBeat("intervene-reach");
        Quaternion brideFrom = doorwayVictim.transform.rotation;
        doorwayVictim.Face(towardPlayer);
        Quaternion brideTo = doorwayVictim.transform.rotation;
        doorwayVictim.transform.rotation = brideFrom;
        Vector3 wristStart = wrist.position;
        Transform offeredWrist = new GameObject("Bride offered wrist").transform;
        offeredWrist.SetParent(transform, false);
        offeredWrist.position = wristStart;
        doorwayVictim.gripTarget = offeredWrist;
        doorwayVictim.gripTargetOnFreeHand = true;

        Chapter1HelpingHand hand = null;
        if (cupHandMesh && cupHandSkin && camera && !(weddingTracking && weddingTracking.HasHeadset))
        {
            var obj = new GameObject("Player helping right hand", typeof(MeshFilter), typeof(MeshRenderer));
            obj.GetComponent<MeshFilter>().sharedMesh = cupHandMesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial = cupHandSkin;
            obj.transform.SetParent(transform, true);
            obj.transform.localScale = Vector3.one * (doorwayHeight / 1.75f);
            hand = obj.AddComponent<Chapter1HelpingHand>();
            hand.Configure(near, forward, wrist, doorwayHeight);
        }

        Vector3 OfferedWrist()
        {
            Vector3 rest = doorwayVictim.OfferedWristPosition(towardPlayer);
            if (!weddingTracking || !weddingTracking.TryRightPalm(out var palm)) return rest;
            // Follow a nearby helping hand within her natural reach. With the
            // controller at the player's side she simply holds out her wrist.
            Vector3 toPalm = palm - rest;
            float nearHand = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.09f, .23f, toPalm.magnitude / doorwayHeight));
            return rest + Vector3.ClampMagnitude(toPalm, .09f * doorwayHeight) * nearHand;
        }
        const float reachSeconds = .95f;
        for (float time = 0; time < reachSeconds; time += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, time / reachSeconds);
            doorwayVictim.transform.rotation = Quaternion.Slerp(brideFrom, brideTo, .36f * t);
            offeredWrist.position = Vector3.Lerp(wristStart, OfferedWrist(), t);
            if (hand) hand.reach = t;
            yield return null;
        }
        doorwayVictim.transform.rotation = Quaternion.Slerp(brideFrom, brideTo, .36f);
        offeredWrist.position = OfferedWrist();
        if (hand) hand.reach = 1f;

        // Her other wrist remains caught until the player has made contact.
        // She then turns and takes two steps away from the door with the player.
        SetWeddingDramaBeat("intervene-pull");
        doorwayOfficer.StationaryGrip = doorwayVictim.StationaryGrip = null;
        doorwayOfficer.gripPartner = doorwayVictim.gripPartner = null;
        doorwayVictim.strugglingInPlace = doorwayVictim.resisting = false;
        if (doorwayVictimFace) doorwayVictimFace.SetGuestDistress(0f);
        doorwayVictim.walking = true;
        Vector3 brideStart = doorwayVictim.transform.position;
        Vector3 pull = (doorwayOut * .29f - doorwayRight * .28f) * doorwayHeight;
        brideFrom = doorwayVictim.transform.rotation;
        const float pullSeconds = 1.45f;
        for (float time = 0; ; time += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / pullSeconds));
            doorwayVictim.transform.rotation = Quaternion.Slerp(brideFrom, brideTo, t);
            PlaceDoorwayActor(doorwayVictim, brideStart + pull * t);
            offeredWrist.position = OfferedWrist();
            Vector3 eye = DoorwayEyeAt(near + pull * t, .85f);
            if (hand) hand.eye = eye;
            MoveInterveningPlayer(eye, Quaternion.LookRotation(Vector3.Lerp(wrist.position, doorwayVictim.Head.position, .42f) - eye));
            if (t >= 1f) break;
            yield return null;
        }
        doorwayVictim.walking = false;
        for (float time = 0; time < .45f; time += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, time / .45f);
            if (hand) hand.reach = 1f - t;
            offeredWrist.position += Vector3.down * doorwayHeight * (.24f * Time.deltaTime);
            yield return null;
        }
        doorwayVictim.gripTarget = null;
        doorwayVictim.gripTargetOnFreeHand = false;
        Destroy(offeredWrist.gameObject);
        if (hand) { hand.gameObject.SetActive(false); Destroy(hand.gameObject); }
    }

    void MoveInterveningPlayer(Vector3 eye, Quaternion facing)
    {
        if (incidentCameraPoseLock) incidentCameraPoseLock.MoveWitness(eye, facing);
        else SetCinematicCameraPose(incidentCameraView, null, eye, facing);
    }

    IEnumerator DoorwayOfficerInterrupts()
    {
        SetWeddingDramaBeat("intervene-officer-turn");
        var hitSound = Resources.Load<AudioClip>("Chapter1PlayerHitImpact");
        var landingSound = Resources.Load<AudioClip>("Chapter1PlayerLandingImpact");
        // Once she is out of the way, face the officer across the open courtyard.
        Vector3 courtyard = doorwayOfficer.transform.position + (doorwayOut + doorwayRight * .10f) * doorwayHeight;
        yield return CutWeddingWitness(courtyard, doorwayOfficer.Head.position - Vector3.up * (.05f * doorwayHeight), 66f, .85f);
        Pose body = incidentCameraPoseLock ? incidentCameraPoseLock.WitnessPose
            : new Pose(incidentCameraView.position, incidentCameraView.rotation);
        Vector3 eye = body.position;
        Vector3 officerStart = doorwayOfficer.transform.position;
        Vector3 towardPlayer = Vector3.ProjectOnPlane(eye - officerStart, Vector3.up).normalized;
        Vector3 officerEnd = eye - towardPlayer * doorwayHeight * .86f;
        Quaternion from = doorwayOfficer.transform.rotation;
        doorwayOfficer.frozen = false;
        doorwayOfficer.Face(towardPlayer);
        Quaternion facing = doorwayOfficer.transform.rotation;
        doorwayOfficer.transform.rotation = from;
        Quaternion cameraFrom = body.rotation;
        Camera camera = incidentCameraView.GetComponent<Camera>();
        float seconds = Mathf.Max(1.2f, policeApproachPlayerSeconds);
        doorwayOfficer.walking = true;
        for (float time = 0; ; time += Time.deltaTime)
        {
            float t = Mathf.Clamp01(time / seconds);
            doorwayOfficer.transform.rotation = Quaternion.Slerp(from, facing, Mathf.SmoothStep(0, 1, t / .48f));
            PlaceDoorwayActor(doorwayOfficer, Vector3.Lerp(officerStart, officerEnd, Mathf.SmoothStep(0f, 1f, t)));
            Vector3 focus = doorwayOfficer.Head.position + Vector3.up * doorwayHeight * .07f;
            if (camera && !incidentCameraPoseLock) camera.fieldOfView = Mathf.Lerp(60f, 66f, t);
            Quaternion look = Quaternion.LookRotation(focus - eye);
            MoveInterveningPlayer(eye, Quaternion.Slerp(cameraFrom, look, Mathf.SmoothStep(0f, 1f, t / .72f)));
            if (t >= 1f) break;
            yield return null;
        }
        doorwayOfficer.walking = false;
        SetWeddingDramaBeat("intervene-baton");
        doorwayOfficer.strike = true;
        doorwayOfficer.strikeProgress = 0;
        const float swingSeconds = 1.25f;
        for (float time = 0; time < swingSeconds * .72f; time += Time.deltaTime)
        {
            float progress = time / swingSeconds;
            doorwayOfficer.strikeProgress = progress;
            float step = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.42f, .72f, progress));
            PlaceDoorwayActor(doorwayOfficer, officerEnd + towardPlayer * doorwayHeight * (.26f * step));
            Vector3 focus = doorwayOfficer.Head.position + Vector3.up * doorwayHeight * Mathf.Lerp(.07f, -.04f, step);
            MoveInterveningPlayer(eye, Quaternion.LookRotation(focus - eye));
            yield return null;
        }
        doorwayOfficer.strikeProgress = .72f;
        PlaceDoorwayActor(doorwayOfficer, officerEnd + towardPlayer * doorwayHeight * .26f);
        PlayPoliceEventClip(hitSound);
        SetWeddingDramaBeat("intervene-impact");
        yield return null;

        Vector3 down = DoorwayEyeAt(eye + towardPlayer * doorwayHeight * .28f, .12f);
        Vector3 focusDown = Vector3.Lerp(doorwayOfficer.Head.position, doorwayVictim.Head.position, .45f)
            - Vector3.up * doorwayHeight * .26f;
        bool headset = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid;
        Quaternion upright = incidentCameraPoseLock ? incidentCameraPoseLock.WitnessPose.rotation : incidentCameraView.rotation;
        Quaternion downRotation = Quaternion.LookRotation(focusDown - down)
            * Quaternion.Euler(0f, 0f, headset ? 0f : 13f);
        const float fallSeconds = 1.05f;
        for (float time = 0; ; time += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / fallSeconds));
            doorwayOfficer.strikeProgress = Mathf.Min(1f, .72f + time / swingSeconds);
            doorwayVignetteAmount = t * .92f;
            MoveInterveningPlayer(Vector3.Lerp(eye, down, t), Quaternion.Slerp(upright, downRotation, t));
            if (t >= 1f) break;
            yield return null;
        }
        doorwayOfficer.strike = false;
        PlayPoliceEventClip(landingSound);
        CreateDoorwayFallenHand(down, upright * Vector3.forward);
        knockoutCameraPosition = down;
        knockoutCameraRotation = downRotation;
        playerKnockedOut = true;
        knockoutDizzyVisible = false;
        SetWeddingDramaBeat("intervene-knockout");
        if (dialogueUI != null) dialogueUI.HideInstant();
        float holdUntil = Time.unscaledTime + incidentKnockoutHoldSeconds;
        yield return new WaitForSecondsRealtime(Mathf.Min(.55f, incidentKnockoutHoldSeconds));
        yield return PlayWeddingClosingNarration();
        while (Time.unscaledTime < holdUntil) yield return null;
        chapterCompleted = true;
        cinematicStoryPlaying = false;
        SaveChapterResult();
        StopChapterPlayMode();
    }
    void DrawDoorwayHud()
    {
        if (doorwayVignetteAmount > 0)
        {
            if (doorwayVignette == null)
            {
                doorwayVignette = new Texture2D(128, 128, TextureFormat.RGBA32, false); doorwayVignette.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
                    { float r = new Vector2((x - 63.5f) / 63.5f, (y - 63.5f) / 63.5f).magnitude; doorwayVignette.SetPixel(x, y, new Color(0, 0, 0, Mathf.SmoothStep(0, 0.94f, Mathf.InverseLerp(0.42f, 1.32f, r)))); }
                doorwayVignette.Apply();
            }
            Color previous = GUI.color; GUI.color = new Color(1, 1, 1, doorwayVignetteAmount); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), doorwayVignette); GUI.color = previous;
        }
        if (!waitingForChoice && showFallbackHud && dialogueUI == null && GameLanguageSettings.SubtitlesEnabled)
        {
            EnsureHudStyles();
            DrawFallbackDialogue();
        }
        if (!waitingForChoice || choiceUI) return;
        EnsureHudStyles();
        float scale = Mathf.Clamp(Screen.height / 900f, 0.6f, 1.5f);
        // Older scenes without a canvas choice panel use the same empty side of the shot.
        var titleStyle = new GUIStyle(hudTitleStyle)
        {
            fontSize = Mathf.RoundToInt(30 * scale),
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            wordWrap = false
        };
        var buttonStyle = new GUIStyle(hudButtonStyle)
        {
            fontSize = Mathf.RoundToInt(24 * scale),
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false
        };

        float boxWidth = Mathf.Min(Screen.width * 0.33f, 330f * scale);
        float boxHeight = 238f * scale;
        Rect box = new Rect(
            Screen.width * 0.035f,
            (Screen.height - boxHeight) * 0.5f,
            boxWidth,
            boxHeight);

        GUI.Box(box, GUIContent.none, hudBoxStyle);

        GUI.Label(
            new Rect(
                box.x + 24 * scale,
                box.y + 18 * scale,
                box.width - 48 * scale,
                46 * scale),
            "你要怎麼做？",
            titleStyle);

        if (GUI.Button(
            new Rect(
                box.x + 26 * scale,
                box.y + 78 * scale,
                box.width - 52 * scale,
                58 * scale),
            InterveneChoiceLabel,
            buttonStyle))
        {
            PlayChapterUiClick();
            ChooseIntervene();
        }

        if (GUI.Button(
            new Rect(
                box.x + 26 * scale,
                box.y + 152 * scale,
                box.width - 52 * scale,
                58 * scale),
            WatchChoiceLabel,
            buttonStyle))
        {
            PlayChapterUiClick();
            ChooseWatch();
        }
    }
}

[DefaultExecutionOrder(4500)]
public sealed class Chapter1HelpingHand : MonoBehaviour
{
    public float reach;
    public Vector3 eye;
    private Vector3 facing;
    private Transform wrist;
    private float height;

    public void Configure(Vector3 bodyEye, Vector3 forward, Transform targetWrist, float actorHeight)
    {
        eye = bodyEye;
        facing = forward.normalized;
        wrist = targetWrist;
        height = actorHeight;
    }

    // Pose the authored hand and forearm as one rigid piece. The elbow folds
    // to meet the wrist while the shoulder travels with the player's body.
    void LateUpdate()
    {
        if (!wrist) return;
        Vector3 right = Vector3.Cross(Vector3.up, facing);
        Vector3 shoulder = eye + (right * .105f - Vector3.up * .15f - facing * .035f) * height;
        Vector3 restingPalm = shoulder + (right * .04f - Vector3.up * .23f + facing * .13f) * height;
        Vector3 span = Vector3.Lerp(restingPalm, wrist.position, reach) - shoulder;
        float upper = height * .195f, forearm = height * .17f;
        float distance = Mathf.Clamp(span.magnitude, upper - forearm + .001f * height, (upper + forearm) * .995f);
        Vector3 axis = span.normalized;
        float along = (upper * upper - forearm * forearm + distance * distance) / (2f * distance);
        Vector3 bend = Vector3.ProjectOnPlane(right * .6f - Vector3.up - facing * .15f, axis).normalized;
        Vector3 elbow = shoulder + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        Vector3 palm = shoulder + axis * distance;
        transform.SetPositionAndRotation(palm, Quaternion.LookRotation(palm - elbow, Vector3.up));
    }
}
