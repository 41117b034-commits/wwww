using System;
using System.Collections.Generic;
using UnityEngine;

// Local evacuation progress; Chapter4Contact owns Obing's acknowledgement and
// reunion, while Chapter4Ending owns the final completion transaction.
public sealed class Chapter4Evacuation : MonoBehaviour
{
    public enum Stage { Opening, Scouting, ReadyToSignal, Following, Gathered }
    public enum BihuState { Unconfirmed, Rescued, Dead }
    [Serializable] public sealed class Leg
    {
        public string title;
        public int routeIndex;
    }
    public Chapter4SceneController chapter;
    public Chapter4Companion[] cast;
    public Leg[] legs;
    public Collider terrain;
    public Stage CurrentStage { get; private set; }
    const float OrientationSeconds = 6f;
    public bool Orienting => initialized && CurrentStage == Stage.Opening;
    bool foundTrail;
    public BihuState InheritedBihu { get; private set; }
    public int LegIndex { get; private set; }
    public int SignalCount { get; private set; }
    public bool PartyGathered => CurrentStage == Stage.Gathered;
    Chapter4RockShelter shelter;
    public bool PlayerInShelter => shelter && shelter.Sheltered(chapter.player.transform.position);
    public bool PlayerAtRefuge => CaveExit != null && CaveExit.PlayerCrossedMouth(chapter.player.InteractionFeet);
    public bool Inside(Chapter4Companion actor) => shelter && shelter.Sheltered(actor.transform.position);
    public int DepartedCount => party.Count;
    public int FallenCount => party.FindAll(a => a.Fallen).Count;
    public int InsideCount => party.FindAll(a => RequiredForArrival(a) &&
        (a.Progress >= ridgeProgress || CaveExit.Outside(a.transform.position))).Count;
    public string FallenNames => string.Join("、", party.FindAll(a => a.Fallen).ConvertAll(a => a.displayName.Split('·')[0]));
    public bool Regrouping => regrouping;
    public bool OpeningRush => initialized && party.Exists(actor => !actor.JoinedRoute);
    public Chapter4RetreatAction Action { get; private set; }
    Vector3 lastPlayerPosition;
    Chapter4RetreatAction.RouteChoice lastChoice;
    float lastProgress;
    bool hasProjection;
    public float PlayerProgress
    {
        get
        {
            if (!initialized) return 0;
            var position = chapter.player.transform.position;
            var choice = Action?.Choice ?? Chapter4RetreatAction.RouteChoice.Undecided;
            if (!hasProjection || !position.Equals(lastPlayerPosition) || choice != lastChoice)
            {
                lastPlayerPosition = position;
                lastChoice = choice;
                lastProgress = ProjectProgress(position, 0, RouteLength);
                hasProjection = true;
            }
            return lastProgress;
        }
    }
    public float RearProgress
    {
        get { float rear = RouteLength; foreach (var actor in party) if (RequiredForArrival(actor)) rear = Mathf.Min(rear, actor.Progress); return rear; }
    }
    public float AdvanceLimit => Mathf.Min(Action != null ? Action.PlayerLimit : RouteLength, Mathf.Max(18, RearProgress + 24));
    public bool BoundaryBlocked => Time.time - blockedAt < .7f;
    public int BlockedSteps { get; private set; }
    public bool ArrivalReady => PlayerAtRefuge && LegIndex == legs.Length - 1 && !chapter.gas.BlocksPartyAdvance &&
        (!chapter.contact || !chapter.contact.Responded || chapter.contact.Reunited);
    public bool FinishingEscape => chapter.ending && chapter.ending.HasStarted && !PartyGathered;
    public bool PartyOutOfSight
    {
        get
        {
            float rear = RearProgress;
            // The authored turn remains a fallback if the ridge cannot be sampled.
            if (rear >= ridgeProgress) return true;
            if (rear < CaveExit.BlockedAt + 8f) return false;

            // Looking away in VR must not end the walk. Only the hill between
            // the viewer and the departing survivors counts as an obstruction.
            Vector3 eye = chapter.player.view.transform.position;
            foreach (var actor in party)
            {
                if (!RequiredForArrival(actor)) continue;
                if (!Hidden(actor.Rig.Head.position + Vector3.up * .15f) ||
                    !Hidden(actor.Pose.LeftShoulder.position) || !Hidden(actor.Pose.RightShoulder.position))
                    return false;
            }
            return true;

            bool Hidden(Vector3 point)
            {
                Vector3 direction = point - eye;
                return terrain.Raycast(new Ray(eye, direction), out _, direction.magnitude);
            }
        }
    }
    public int ActivePartyCount => party.Count - FallenCount;
    public IReadOnlyList<Chapter4Companion> Party => party;
    public Vector3 ScoutTarget => PointOnRoute(LegEnd);
    public float LegEnd => lengths[legs[LegIndex].routeIndex];
    public float ApproachLength { get; private set; }
    public Chapter4CaveExit CaveExit { get; private set; }
    public float RouteLength => lengths[lengths.Length - 1];
    public float ScoutedDistance { get; private set; }
    public int RequiredPartyCount => party.FindAll(RequiredForArrival).Count;

    readonly List<Chapter4Companion> party = new List<Chapter4Companion>();
    Vector3[] route;
    float[] lengths;
    float ridgeProgress;
    float stageClock;
    float blockedAt = -100;
    bool initialized;
    bool regrouping;
    bool leavingCave;
    bool restedInCave;
    public void Begin()
    {
        if (!chapter || !terrain || cast == null || cast.Length == 0 || legs == null || legs.Length == 0)
            throw new InvalidOperationException("Fourth chapter evacuation references are incomplete.");
        shelter = FindFirstObjectByType<Chapter4RockShelter>();
        if (!shelter) throw new InvalidOperationException("Missing Chapter 4 cave chamber.");
        int chamberIndex = chapter.routeCheckpoints.Length - 1;
        if (shelter.escapeTrail != null && shelter.escapeTrail.Length > 0)
        {
            var fullRoute = new List<Transform>(chapter.routeCheckpoints);
            fullRoute.AddRange(shelter.escapeTrail);
            chapter.routeCheckpoints = fullRoute.ToArray();
            chapter.gatheringPoint = fullRoute[fullRoute.Count - 1];
            legs[legs.Length - 1].routeIndex = fullRoute.Count - 1;
        }
        route = Array.ConvertAll(chapter.routeCheckpoints, t => t.position);
        lengths = new float[route.Length];
        for (int i = 1; i < route.Length; i++)
            lengths[i] = lengths[i - 1] + Vector3.ProjectOnPlane(route[i] - route[i - 1], Vector3.up).magnitude;
        ApproachLength = lengths[chamberIndex];
        int ridgeIndex = Array.IndexOf(chapter.routeCheckpoints, shelter.ridgeTurn);
        ridgeProgress = ridgeIndex >= 0 ? lengths[ridgeIndex] : Mathf.Max(ApproachLength, RouteLength - 12);
        foreach (var leg in legs)
            if (leg.routeIndex < 1 || leg.routeIndex >= route.Length) throw new InvalidOperationException("Invalid scouting route index.");
        var previous = Chapter3ResultStore.Load();
        InheritedBihu = previous == null ? BihuState.Unconfirmed : previous.pihuSurvived ? BihuState.Rescued : BihuState.Dead;
        foreach (var actor in cast)
        {
            bool included = actor.actorId != "pihu" || InheritedBihu == BihuState.Rescued;
            actor.gameObject.SetActive(included);
            if (included) party.Add(actor);
        }
        for (int i = 0; i < party.Count; i++) party[i].Initialize(this, i > 0 ? party[i - 1] : null, i);
        chapter.presentation.EnsureStoryUI();
        chapter.player.Evacuation = this;
        chapter.player.SetInputEnabled(true);
        CurrentStage = Stage.Opening;
        initialized = true;
        var rock = Array.Find(FindObjectsByType<MeshFilter>(FindObjectsSortMode.None),
            m => m.name == "風化岩石" && m.sharedMesh && m.GetComponent<MeshRenderer>());
        if (!rock) throw new InvalidOperationException("Missing Chapter 4 weathered stone.");
        Action = new Chapter4RetreatAction(this, rock);
        CaveExit = new Chapter4CaveExit(this, shelter, rock, party.Find(a => a.actorId == "mona"));
        // The group shows the route while the player can freely look around or walk.
        for (int i = 0; i < party.Count; i++) party[i].FollowTo(Mathf.Max(1, 12 - i * 1.2f), i * .18f);
        Say("mona", "日本軍警從霧社追上山了，槍聲就在後頭！帶上傷患，跟我往山裡走！", 0);
        UpdateHUD();
    }

    void Update()
    {
        if (!initialized) return;
        bool paused = chapter.IsPaused || chapter.gas.IsCollapsed;
        CaveExit.SetPaused(paused);
        if (paused) return;
        if (chapter.ending && chapter.ending.HasStarted)
        {
            if (!PartyGathered)
            {
                foreach (var actor in party)
                    if (RequiredForArrival(actor) && !actor.AtDestination) return;
                CurrentStage = Stage.Gathered;
            }
            return;
        }
        float dt = Time.deltaTime;
        stageClock += dt;
        if (!PartyGathered) TrackScoutedTrail();
        if (Action != null && !PartyGathered) Action.Tick(dt);
        if (CurrentStage == Stage.Opening)
        {
            if (stageClock >= OrientationSeconds)
            {
                CurrentStage = Stage.Following;
                stageClock = 0;
                if (chapter.gas) chapter.gas.CaptureCheckpoint(0);
            }
        }
        else if (!PartyGathered)
        {
            CurrentStage = Stage.Following;
            if (!leavingCave && PlayerInShelter && PlayerProgress >= ApproachLength - 6)
            {
                leavingCave = true;
                Say("mona", "再往裡走一點。外頭的腳步聲遠了，先讓受傷的人坐下。", 5);
            }
            CaveExit.Tick(leavingCave, dt);
            if (leavingCave && !CaveExit.Open && !restedInCave && !chapter.Voice.Busy &&
                chapter.gas.Gumu.Progress > CaveExit.QueueEnd - 8 && !chapter.gas.Gumu.Walking &&
                Inside(chapter.gas.Lubi) && !chapter.gas.Lubi.Walking)
            {
                restedInCave = true;
                Say("lubi", "古慕，坐穩了再鬆手。我在你旁邊，你先慢慢把氣喘勻。", 8);
            }
            if (!leavingCave && chapter.player.InteractPressed) TrySignal();
            // Hold the front of the group in sight until the player reaches the rear opening.
            float target = leavingCave ? CaveExit.BlockedAt + 8 : Mathf.Min(RouteLength, Action.PartyLimit, Mathf.Max(Action.MinimumPartyAdvance, PlayerProgress + 1.5f));
            if (!CaveExit.Open) target = Mathf.Min(target, CaveExit.QueueEnd);
            for (int i = 0, slot = 0; i < party.Count; i++)
            {
                if (!RequiredForArrival(party[i])) continue;
                float position = Mathf.Max(0, target - slot * 1.45f);
                if (party[i].OnForwardFlank) position = leavingCave ? target - 1 : Mathf.Min(Action.PartyLimit, RouteLength - 1, PlayerProgress + 4.8f);
                if (!CaveExit.Open) position = Mathf.Min(position, CaveExit.QueueEnd);
                if (!party[i].IndependentFollow) party[i].FollowTo(position, 0);
                slot++;
            }
            if (LegIndex < legs.Length - 1 && PlayerProgress >= LegEnd && RearProgress >= LegEnd - 12 && !chapter.gas.BlocksPartyAdvance)
            {
                LegIndex++; stageClock = 0;
                chapter.gas.CaptureCheckpoint(PlayerProgress);
                RegroupDialogue(LegIndex);
            }
        }
        UpdateHUD();
    }

    void TrackScoutedTrail()
    {
        float projected = ProjectProgress(chapter.player.transform.position, Mathf.Max(0, ScoutedDistance - 2), Mathf.Min(RouteLength, ScoutedDistance + 4));
        Vector3 point = PointOnRoute(projected);
        if (chapter.player.IsGrounded && FlatDistance(point, chapter.player.transform.position) < 3.1f &&
            Mathf.Abs(point.y - chapter.player.transform.position.y) < 1.3f)
            ScoutedDistance = Mathf.Max(ScoutedDistance, projected);
    }

    public void TrySignal()
    {
        if (!initialized || chapter.WorldFrozen) return;
        if (Action == null || !Action.Signal()) return;
        CurrentStage = Stage.Following;
        if (chapter.contact) chapter.contact.NotifySignal(LegIndex);
        SignalCount++;
        stageClock = 0;
        if (!chapter.contact || chapter.contact.CurrentState != Chapter4Contact.State.Rising)
            Say("bawan", "看見你的示意了。傷患先走，大家沿著這條路跟上！", 5f);
        UpdateHUD();
    }

    bool AtScoutTarget() => chapter.player.IsGrounded && FlatDistance(chapter.player.transform.position, ScoutTarget) <= 2.6f &&
        Mathf.Abs(chapter.player.transform.position.y - ScoutTarget.y) <= 1.3f;

    public bool RequiredForArrival(Chapter4Companion actor) => !actor.Fallen && (!chapter.gas || !chapter.gas.ObingSeparated || actor.actorId != "obing" || chapter.contact && chapter.contact.Responded);

    public void LeaveAlongForestTrail()
    {
        int slot = 0;
        float spacing = Mathf.Min(1.45f, Mathf.Max(0f, RouteLength - ridgeProgress - .6f) /
            Mathf.Max(1, RequiredPartyCount - 1));
        foreach (var actor in party)
            if (RequiredForArrival(actor)) actor.FollowTo(RouteLength - spacing * slot++, 0);
    }

    public void Announce(string actorId, string text, float seconds) { Say(actorId, text, seconds); }

    public void RestoreCheckpoint(int leg, int signals, float scouted)
    {
        LegIndex = leg; SignalCount = signals; ScoutedDistance = scouted;
        CurrentStage = Stage.Following; stageClock = 0; regrouping = false;
        leavingCave = restedInCave = false;
        CaveExit.Reset();
        ClearSpeech();
        UpdateHUD();
    }

    void Say(string actorId, string text, float seconds)
    {
        var actor = Array.Find(cast, a => a.actorId == actorId);
        if (actor && !actor.Fallen) chapter.Voice.Enqueue(actorId, text, seconds);
    }

    void ClearSpeech()
    {
        chapter.Voice.Stop();
    }

    void RegroupDialogue(int leg)
    {
        regrouping = false;
        if (leg == 2)
            Say("tado", "前面那個彎很窄。看著前一個人的背，跟上來！", 0);
        else if (leg == 3)
            Say("lubi", "古慕，看見那個洞口了嗎？再靠過來一點，我陪你走進去。", 0);
    }

    // Enforce the active fire corridor for every desktop/XR/fixture Move.
    // Restrict displacement, never teleport the player back after crossing.
    public Vector3 ConstrainPlayerStep(Vector3 from, Vector3 displacement)
    {
        if (!initialized || PartyGathered) return displacement;
        Vector3 horizontal = Vector3.ProjectOnPlane(displacement, Vector3.up);
        if (horizontal.sqrMagnitude == 0) return displacement;
        float current = from.Equals(chapter.player.transform.position) ? PlayerProgress : ProjectProgress(from, 0, RouteLength);
        if (Allowed(from + horizontal, from, current)) return displacement;
        float low = 0, high = 1;
        for (int i = 0; i < 9; i++)
        {
            float mid = (low + high) * .5f;
            if (Allowed(from + horizontal * mid, from, current)) low = mid; else high = mid;
        }
        blockedAt = Time.time; BlockedSteps++;
        return horizontal * low + Vector3.up * displacement.y;
    }

    bool Allowed(Vector3 candidate, Vector3 from, float current)
    {
        float progress = ProjectProgress(candidate, 0, RouteLength);
        if (!CaveExit.Open && progress > CaveExit.BlockedAt && progress > current + .001f) return false;
        if (progress > AdvanceLimit && progress > current + .001f) return false;
        if (shelter && shelter.Sheltered(candidate)) return true;
        float distance = FlatDistance(candidate, PointOnRoute(progress));
        float oldDistance = FlatDistance(from, PointOnRoute(current));
        if (Action != null && Action.Rockfall && progress > Chapter4RetreatAction.ForkStart && progress < Chapter4RetreatAction.ForkEnd)
        {
            // The painted main road continues alongside the boulders and joins both detours.
            // Their solid rock meshes handle contact inside this shared walking area.
            float excess = Action.ForkEdgeDistance(candidate, progress);
            return excess <= 0 || excess < Action.ForkEdgeDistance(from, current);
        }
        bool camp = LegIndex == 0 && progress < 3 && FlatDistance(candidate, PointOnRoute(0)) < 12;
        return camp || distance <= 4.6f || distance < oldDistance;
    }

    void UpdateHUD()
    {
        string objective;
        bool showActionHint = false;
        if (Orienting && !foundTrail && PlayerProgress < 3f)
        {
            var eye = chapter.player.view.transform;
            var direction = Vector3.ProjectOnPlane(PointOnRoute(7) - eye.position, Vector3.up);
            float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(eye.forward, Vector3.up), direction, Vector3.up);
            objective = Mathf.Abs(angle) > 110 ? "往後看　找到隊伍" :
                angle < -45 ? "往左看　找到隊伍" : angle > 45 ? "往右看　找到隊伍" :
                chapter.player.IsVR ? "左搖桿往前推　跟上莫那" : "W A S D　跟上莫那";
            showActionHint = true;
        }
        else if (PartyGathered) objective = "族人已逃出岩窟";
        else if (PlayerAtRefuge) objective = "已逃出岩窟";
        else if (PlayerInShelter) objective = CaveExit.GetObjective(out showActionHint);
        else
        {
            foundTrail = true;
            objective = Action.Objective;
            showActionHint = Action.ShowForkButtons;
        }
        chapter.presentation.SetObjective(objective, showActionHint,
            !PartyGathered && !PlayerAtRefuge && !PlayerInShelter && Action.ShowForkButtons ? Action : null);
    }
    public Vector3 PointOnRoute(float distance) => Action == null ? BasePoint(distance) : Action.MapPoint(distance, BasePoint(distance));

    public Vector3 BasePoint(float distance)
    {
        distance = Mathf.Clamp(distance, 0, RouteLength);
        int i = 1;
        while (i < lengths.Length - 1 && lengths[i] < distance) i++;
        return Vector3.Lerp(route[i - 1], route[i], Mathf.InverseLerp(lengths[i - 1], lengths[i], distance));
    }

    public float ProjectProgress(Vector3 position, float from, float to)
    {
        float best = float.PositiveInfinity, result = from;
        for (int i = 1; i < route.Length; i++)
        {
            if (lengths[i] < from || lengths[i - 1] > to) continue;
            float start = lengths[i - 1], end = lengths[i];
            Vector3 a = route[i - 1], b = route[i];
            bool detour = Action != null && Action.Choice != Chapter4RetreatAction.RouteChoice.Undecided &&
                end > Chapter4RetreatAction.ForkStart && start < Chapter4RetreatAction.ForkEnd;
            Vector3 entry = detour ? Action.MapPoint(start, a) : a;
            Vector3 exit = detour ? Action.MapPoint(end, b) : b;
            float x = exit.x - entry.x, z = exit.z - entry.z;
            float span = x * x + z * z;
            float t = span < .00001f ? 0 : Mathf.Clamp01(((position.x - entry.x) * x + (position.z - entry.z) * z) / span);
            float progress = Mathf.Clamp(Mathf.Lerp(start, end, t), from, to);
            Vector3 point = Vector3.Lerp(a, b, Mathf.InverseLerp(start, end, progress));
            if (detour) point = Action.MapPoint(progress, point);
            x = position.x - point.x; z = position.z - point.z;
            float distance = x * x + z * z;
            if (distance < best) { best = distance; result = progress; }
        }
        return result;
    }

    public static float FlatDistance(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

    void OnDestroy()
    {
        Action?.Dispose();
    }
}
