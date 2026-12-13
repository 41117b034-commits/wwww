using System;
using System.Collections.Generic;
using UnityEngine;

// Persistent rear pursuit is gameplay staging, not a claimed historical skirmish.
[DefaultExecutionOrder(10)]
public sealed partial class Chapter4RearGuard : MonoBehaviour
{
    public enum Phase { LeavingCamp, Pursued, FinalRetreat }
    public Chapter4SceneController Chapter { get; private set; }
    public Chapter4Rifle Gun { get; private set; }
    public const float AimRange = 80;
    RaycastHit[] rayHits = new RaycastHit[16];
    public Phase CurrentPhase { get; private set; }
    public IReadOnlyList<Chapter4Pursuer> Enemies => enemies;
    public float Clock { get; private set; }
    public int SuppressingShots { get; private set; }
    public int Hits { get; private set; }
    public int EscortDowns { get; private set; }
    public bool Frozen => !Chapter || Chapter.WorldFrozen || Chapter.evacuation.Orienting || Chapter.gas.IsCollapsed || Chapter.evacuation.PartyGathered || Chapter.evacuation.PlayerInShelter;
    public float NearestDistance
    {
        get { float distance = 999; foreach (var enemy in enemies) if (enemy.Engaged && !enemy.Down) distance = Mathf.Min(distance, Chapter4Evacuation.FlatDistance(enemy.transform.position, Chapter.player.transform.position)); return distance; }
    }
    public bool Assisting => Chapter.gas.BlocksPartyAdvance || Chapter.contact.CurrentState == Chapter4Contact.State.Rising;
    public float PartyAdvance => Mathf.Max(16, Chapter.evacuation.PlayerProgress + 9);
    public float PlayerLimit => Chapter.evacuation.RouteLength;
    public string Objective => CurrentPhase == Phase.LeavingCamp ? "毒氣侵入營地・跟著隊伍撤離" : "";
    public string Hint
    {
        get
        {
            if (NearSupply) return Chapter.player.IsVR ? "在木箱旁按左手 X 補充備彈與換彈" : "在木箱旁補充備彈";
            if (NearestDistance < 18) return Gun.UsesKnife ? "追兵已接近，跟著隊伍撤離" : "追兵就在後方！沿岩壁轉彎甩開；需要時可回身射擊爭取時間";
            return "";
        }
    }
    public bool NearSupply
    {
        get { if (!Gun || Gun.UsesKnife) return false; foreach (var box in supplies) if (Chapter4Evacuation.FlatDistance(Chapter.player.transform.position, box.position) <= 3) return true; return false; }
    }
    readonly List<Chapter4Pursuer> enemies = new List<Chapter4Pursuer>();
    readonly List<Transform> supplies = new List<Transform>();
    readonly List<Chapter4CompanionRifle> escorts = new List<Chapter4CompanionRifle>();
    int nextEscort;
    float nextReport = 6;
    Transform world;
    GameObject pursuerPrefab;
    LineRenderer tracer;
    Material tracerMaterial;
    float tracerClock;

    public void Initialize(Chapter4SceneController chapter)
    {
        Chapter = chapter;
        world = new GameObject("沿後方山路追趕的軍警").transform; world.SetParent(transform, false);
        var weapon = Resources.Load<Chapter4Rifle>("Chapter4Combat/PlayerRifle");
        pursuerPrefab = Resources.Load<GameObject>("Chapter4Combat/Pursuer");
        var supply = Resources.Load<GameObject>("Chapter4Combat/Supply");
        if (!weapon || !pursuerPrefab || !supply) throw new InvalidOperationException("Chapter4 combat prefabs are missing.");
        Gun = Instantiate(weapon); Gun.Initialize(this);
        foreach (string id in new[] { "tado", "bawan" })
        {
            var companion = Array.Find(chapter.evacuation.cast, member => member.actorId == id);
            if (!companion || !companion.isActiveAndEnabled || companion.wounded) continue;
            var escort = companion.gameObject.AddComponent<Chapter4CompanionRifle>();
            escort.Initialize(companion, this, pursuerPrefab.GetComponent<Chapter2Rifle>());
            companion.EscortRifle = escort;
            escorts.Add(escort);
        }
        // The original patrol starts behind the camp.
        for (int i = 0; i < 6; i++)
        {
            float start = -8 - i * 2.4f;
            CreatePursuer(1, PursuitPoint(start, 4.6f + i % 3 * .65f), start);
        }
        foreach (float distance in new[] { 3f, 110f })
        {
            var box = Instantiate(supply, world).transform; box.name = "備彈木箱";
            box.position = Ground(At(distance, distance == 3f ? 3.65f : 1.8f)); box.rotation = Quaternion.identity; box.gameObject.SetActive(true); supplies.Add(box);
        }
        var treeDistances = new[] { 14f, 31f, 55f, 62f, 98f };
        for (int i=0; i<treeDistances.Length; i++)
        {
            float side=i%2==0 ? -1 : 1;
            foreach(float edge in new[]{3.8f,-4.1f,4.9f,-5.2f,6f})
            {
                var point=At(treeDistances[i],side*edge);
                float y=TerrainHeight(point);
                if(float.IsNaN(y))continue;
                point.y=y;
                if(Physics.CheckCapsule(point+Vector3.up*.8f,point+Vector3.up*2.3f,.55f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                var tree=Chapter3NaturalCover.Tree(world,point,i,true);
                if(tree)Chapter3NaturalCover.Seat(tree,tree.GetComponent<MeshFilter>(),TerrainHeight);
                break;
            }
        }
        BuildSidePaths();
        tracerMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")); tracerMaterial.color = new Color(.67f, .65f, .53f);
        tracer = new GameObject("短促彈道").AddComponent<LineRenderer>(); tracer.transform.SetParent(world, false);
        tracer.sharedMaterial = tracerMaterial; tracer.positionCount = 2; tracer.startWidth = .012f; tracer.endWidth = .005f; tracer.enabled = false;
        chapter.presentation.EnsureCombatUI();
    }
    Chapter4Pursuer CreatePursuer(int group, Vector3 position, float progress)
    {
        int index = enemies.Count;
        var root = new GameObject((group == 1 ? "後方追兵 " : "岔路追兵 ") + (index + 1));
        root.transform.SetParent(world, false);
        var visual = Instantiate(pursuerPrefab, root.transform);
        visual.name = "日方軍警";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.SetActive(true);
        var enemy = root.AddComponent<Chapter4Pursuer>();
        enemy.actor = visual.GetComponent<Chapter2Actor>();
        enemy.rifle = visual.GetComponent<Chapter2Rifle>();
        enemy.Initialize(this, index, group, position, progress);
        foreach (var other in enemies) Physics.IgnoreCollision(enemy.GetComponent<CharacterController>(), other.GetComponent<CharacterController>());
        enemies.Add(enemy);
        return enemy;
    }
    Vector3 At(float d, float side)
    {
        var flow = Chapter.evacuation; var forward = flow.BasePoint(d + .5f) - flow.BasePoint(d - .5f);
        return flow.BasePoint(d) + Vector3.Cross(Vector3.up, forward).normalized * side;
    }
    public Vector3 PursuitPoint(float d, float side)
    {
        var flow = Chapter.evacuation;
        Vector3 forward = d < 0 ? flow.BasePoint(1) - flow.BasePoint(0) : flow.BasePoint(d + .5f) - flow.BasePoint(d - .5f);
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        Vector3 point = d < 0 ? flow.BasePoint(0) + forward * d : flow.BasePoint(d);
        return Ground(point + Vector3.Cross(Vector3.up, forward) * side);
    }
    Vector3 Ground(Vector3 point)
    {
        float y=TerrainHeight(point);
        if (!float.IsNaN(y)) point.y = y + .02f;
        return point;
    }
    float TerrainHeight(Vector3 point) => Chapter.evacuation.terrain.Raycast(
        new Ray(point + Vector3.up * 40, Vector3.down), out var hit, 80) ? hit.point.y : float.NaN;
    void Update()
    {
        if (!Chapter) return;
        float dt = Frozen ? 0 : Time.deltaTime;
        tracerClock = Mathf.Max(0, tracerClock - dt);
        Gun.Tick(dt);
        if (!Frozen) Clock += dt;
        foreach (var enemy in enemies)
        {
            enemy.Tick(dt, enemy.Group != 1 || Clock >= 6 + enemy.Index * 2);
        }
        if (!Frozen)
        {
            var flow = Chapter.evacuation;
            TickSidePaths(dt);
            if (!Assisting && Clock >= nextReport && escorts.Count > 0)
            {
                bool started = escorts[nextEscort].TryTurn();
                nextEscort = (nextEscort + 1) % escorts.Count;
                nextReport = Clock + (started ? 5.2f : .65f);
            }
            if (CurrentPhase == Phase.LeavingCamp && flow.PlayerProgress >= 28)
            {
                CurrentPhase = Phase.Pursued;
                Gun.Notice(Gun.UsesKnife ? "後方有追兵・跟著隊伍繼續走" : "後方有追兵・持續撤離，步槍可用來爭取距離", 5);
            }
            if (CurrentPhase == Phase.Pursued && flow.PlayerProgress >= 125)
            {
                CurrentPhase = Phase.FinalRetreat;
                Gun.Notice("隊伍已通過・沿山路撤離，別再逗留", 5);
            }
            if (!Chapter.player.IsVR && Chapter.player.InteractPressed && NearSupply) Gun.Refill();
        }
        tracer.enabled = tracerClock > 0 && !Frozen;
        Chapter.presentation.SetCombatStatus(Gun, !Frozen, Gun.Reserve < 10 && NearSupply);
    }
    public bool ClearEscortShot(Chapter4Companion shooter, Vector3 from, Vector3 to)
    {
        Vector3 path = to - from;
        Vector3 flat = Vector3.ProjectOnPlane(path, Vector3.up);
        bool Crosses(Vector3 feet, float radius, float height)
        {
            float along = Mathf.Clamp01(Vector3.Dot(feet - from, flat) / Mathf.Max(.001f, flat.sqrMagnitude));
            Vector3 near = from + path * along;
            return near.y >= feet.y + .10f && near.y <= feet.y + height &&
                Chapter4Evacuation.FlatDistance(near, feet) < radius;
        }
        if (Crosses(Chapter.player.transform.position, .38f, 1.85f)) return false;
        foreach (var other in Chapter.evacuation.Party)
            if (other != shooter && Crosses(other.transform.position, .32f, other.Fallen ? .46f : 1.82f)) return false;
        return ClearTerrain(from, to);
    }

    // Two retreat beats use the same fall performance as a player hit. Other
    // clear reports interrupt the pursuit while the group continues moving.
    internal void ResolveEscortReport(Chapter4Pursuer pursuer)
    {
        if (Frozen || !pursuer || pursuer.Down) return;
        float progress = Chapter.evacuation.PlayerProgress;
        bool hit = (EscortDowns == 0 && progress >= 14) || (EscortDowns == 1 && progress >= 79);
        if (hit)
        {
            pursuer.Hit();
            if (pursuer.Down) EscortDowns++;
        }
        else pursuer.Suppress(1.5f);
    }

    public bool ClearTerrain(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        int count = QueryHits(new Ray(from, delta), delta.magnitude);
        for (int i = 0; i < count; i++)
        {
            var collider = rayHits[i].collider;
            if (!collider.GetComponentInParent<Chapter4Pursuer>() && !collider.GetComponentInParent<Chapter4Companion>() &&
                !collider.GetComponentInParent<Chapter4Player>()) return false;
        }
        return true;
    }
    int QueryHits(Ray ray, float distance)
    {
        int count;
        while ((count = Physics.RaycastNonAlloc(ray, rayHits, distance, ~0, QueryTriggerInteraction.Ignore)) == rayHits.Length)
            Array.Resize(ref rayHits, rayHits.Length * 2);
        return count;
    }
    public bool TryGetAimHit(Ray ray, out RaycastHit closest)
    {
        int count = QueryHits(ray, AimRange);
        closest = default;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = rayHits[i];
            if (hit.distance >= nearest || hit.collider.GetComponentInParent<Chapter4Player>()) continue;
            nearest = hit.distance;
            closest = hit;
        }
        return nearest < float.PositiveInfinity;
    }
    internal string ResolveKnife()
    {
        var eye = Chapter.player.view.transform;
        Chapter4Pursuer nearest = null;
        float reach = 3.4f;
        foreach (var enemy in enemies)
        {
            if (enemy.Down || !enemy.Engaged) continue;
            Vector3 offset = enemy.AimPoint - eye.position;
            float distance = offset.magnitude;
            if (distance > reach || Vector3.Dot(eye.forward, offset.normalized) < .30f ||
                !ClearTerrain(eye.position, enemy.AimPoint)) continue;
            nearest = enemy;
            reach = distance;
        }
        if (!nearest) return "揮刀";
        nearest.Hit();
        Hits++;
        return "追兵停下了・跟上隊伍";
    }

    public string ResolveShot(Ray ray)
    {
        Physics.SyncTransforms();
        float length = AimRange; Chapter4Pursuer victim = null; bool friend = false;
        if (TryGetAimHit(ray, out var hit))
        {
            length = hit.distance; victim = hit.collider.GetComponentInParent<Chapter4Pursuer>();
            friend = hit.collider.GetComponentInParent<Chapter4Companion>();
        }
        DrawTracer(Gun.muzzle.position, ray.GetPoint(length));
        if (friend) return "同伴擋住射線・移開準星再射擊";
        if (victim && !victim.Down) { victim.Hit(); Hits++; }
        bool suppressed = false;
        foreach (var enemy in enemies)
        {
            if (enemy.Down || !enemy.Engaged) continue;
            float along = Vector3.Dot(enemy.AimPoint - ray.origin, ray.direction);
            // A near miss must actually reach the person. No suppression through rock or trees.
            if (along > 0 && along <= length + .45f && Vector3.Distance(enemy.AimPoint, ray.GetPoint(along)) <= 1.6f && ClearTerrain(ray.origin, enemy.AimPoint))
            { enemy.Suppress(8); suppressed = true; }
        }
        if (suppressed) SuppressingShots++;
        if (victim) return "命中追兵・趁現在繼續撤離";
        return suppressed ? "追兵暫停追趕！趁空檔拉開距離" : length < 80 ? "子彈落在掩體・繼續找路撤離" : "繼續撤離・需要時裝填";
    }
    // Wounds belong to actual enemy shots. Cover and interrupting the shooter can spare a companion.
    public Chapter4Companion FindCompanionTarget(Chapter4Pursuer shooter)
    {
        var flow = Chapter.evacuation;
        if (Frozen || Assisting || flow.PlayerInShelter) return null;
        bool exposed = flow.Action.Choice == Chapter4RetreatAction.RouteChoice.Exposed;
        bool chose = flow.Action.Choice != Chapter4RetreatAction.RouteChoice.Undecided;
        foreach (var person in flow.Party)
        {
            if (!person.JoinedRoute || person.Fallen || person.MotionHeld || flow.Inside(person)) continue;
            bool inBeat = person.actorId == "wounded" && person.Progress >= 20 ||
                chose && person.actorId == (exposed ? "bawan" : "tado") && person.Progress >= 79 ||
                exposed && person.actorId == "tado" && person.Progress >= 119;
            if (!inBeat || (shooter.AimPoint - person.Chest).sqrMagnitude > 46 * 46) continue;
            bool claimed = false;
            foreach (var other in enemies) if (other != shooter && other.AimingAt == person) { claimed = true; break; }
            if (!claimed && ClearTerrain(shooter.AimPoint, person.Chest)) return person;
        }
        return null;
    }
    public void EnemyReport(Chapter4Pursuer enemy, Vector3 target)
    {
        DrawTracer(enemy.rifle.muzzle ? enemy.rifle.muzzle.position : enemy.AimPoint, target);
    }
    void DrawTracer(Vector3 start, Vector3 end)
    {
        tracer.SetPosition(0, start); tracer.SetPosition(1, end); tracerClock = .07f;
    }
    [Serializable] public sealed class Snapshot
    {
        public Phase phase; public float clock, nextReport; public int suppressingShots, hits, escortDowns, nextEscort;
        public int usedSidePaths; public float gapTime, nextSideEntry;
        public Chapter4Rifle.Snapshot gun; public Chapter4Pursuer.Snapshot[] enemies;
        public Chapter4CompanionRifle.Snapshot[] escorts;
    }
    public Snapshot Capture()
    {
        var s = new Snapshot { phase = CurrentPhase, clock = Clock, suppressingShots = SuppressingShots, hits = Hits, escortDowns = EscortDowns, gun = Gun.Capture(), enemies = new Chapter4Pursuer.Snapshot[enemies.Count] };
        for (int i = 0; i < enemies.Count; i++) s.enemies[i] = enemies[i].Capture();
        s.usedSidePaths = usedSidePaths; s.gapTime = gapTime; s.nextSideEntry = nextSideEntry;
        s.nextEscort = nextEscort; s.nextReport = nextReport;
        s.escorts = escorts.ConvertAll(escort => escort.Capture()).ToArray();
        return s;
    }
    public void Restore(Snapshot s)
    {
        if (s == null) return;
        CurrentPhase = s.phase; Clock = s.clock; SuppressingShots = s.suppressingShots; Hits = s.hits; EscortDowns = s.escortDowns;
        Gun.Restore(s.gun);
        usedSidePaths = s.usedSidePaths; gapTime = s.gapTime; nextSideEntry = s.nextSideEntry;
        for (int i = enemies.Count - 1; i >= s.enemies.Length; i--)
        {
            var extra = enemies[i]; enemies.RemoveAt(i);
            extra.gameObject.SetActive(false); Destroy(extra.gameObject);
        }
        for (int i = 0; i < s.enemies.Length; i++)
        {
            var saved = s.enemies[i];
            if (i >= enemies.Count) CreatePursuer(2, saved.position, saved.progress);
            enemies[i].Restore(saved);
        }
        tracerClock = 0;
        nextEscort = s.nextEscort; nextReport = s.nextReport;
        for (int i = 0; i < escorts.Count; i++) escorts[i].Restore(s.escorts != null && i < s.escorts.Length ? s.escorts[i] : null);
    }
    void OnDestroy() { if (Gun) Destroy(Gun.gameObject); if (tracerMaterial) Destroy(tracerMaterial); }
}
