using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public sealed partial class Chapter3Weapons : MonoBehaviour
{
    public enum Weapon { Knife, Rifle }
    public Chapter3Combat combat;
    public Transform knife, rifle, rightHand, leftHand, bolt, muzzle;
    public Transform cartridge, spentCase;
    [Header("第一人稱外觀")]
    public Material sleeveFabric, rifleWood, rifleSteel;
    public GameObject flash;
    public AudioSource audioSource;
    public AudioClip shotClip;
    [Header("裝彈音效")]
    [Tooltip("拖入完整裝彈音檔，建議長度約 2.6 秒。")]
    public AudioClip reloadClip;
    [Range(0f, 1f)] public float reloadVolume = .7f;
    AudioSource reloadAudioSource;
    GameObject vrReloadPrompt;
    public Weapon Selected { get; private set; } = Weapon.Rifle;
    public bool Loaded { get; private set; } = true;
    public bool Reloading { get; private set; }
    public bool Aiming { get; private set; }
    public bool Ready => combat && combat.Fighting && !Reloading && Time.time >= busyUntil &&
        !(combat.SchoolEncounter && combat.SchoolEncounter.Rescue && combat.SchoolEncounter.Rescue.Supporting);
    public int Reserve { get; private set; } = 8;
    public bool CanRefill => combat && combat.Fighting && Selected == Weapon.Rifle && !Reloading && Reserve < 8;
    public int Shots { get; private set; }
    public int Slashes { get; private set; }
    public int Reloads { get; private set; }
    public string Feedback { get; private set; }
    public float ReloadProgress { get; private set; }
    float busyUntil, firedAt = -10, swingAt = -10, feedbackUntil, aimWeight;
    const float InputBufferSeconds = .25f;
    const float ReloadSeconds = 2.6f;
    // Centre of the space enclosed by the fingers in the baked hand mesh.
    // The left hand uses the same mesh on a mirrored transform.
    static readonly Vector3 PalmGrip = ChapterHuntingKnife.PalmGrip;
    static readonly Vector3 KnifeGrip = ChapterHuntingKnife.Grip;
    static readonly Vector3 RifleGrip = new Vector3(-.012f, -.055f, -.36f);
    static readonly Vector3 RifleSupportGrip = new Vector3(-.008f, -.013f, .10f);
    static readonly Quaternion KnifePalmRotation = ChapterHuntingKnife.PalmRotation;
    static readonly Quaternion RiflePalmRotation = Quaternion.AngleAxis(68, Vector3.forward) * Quaternion.Euler(-75, 0, 0);
    static readonly Quaternion LeftPalmRotation = Quaternion.AngleAxis(-35, Vector3.forward) * Quaternion.Euler(-90, 0, 0);
    const float RifleRange = 65f, KnifeRange = 3.4f, KnifeHalfAngle = 55f;
    float reloadEndsAt;
    bool queuedAttack, queuedReload;
    Pose? queuedKnifePose;
    public bool AttackQueued => queuedAttack;
    public bool ReloadQueued => queuedReload;
    Vector3 boltHome;
    bool initialized;
    Chapter3AimView aimView;
    internal float ScopeZoom => aimView ? aimView.Zoom : 1f;
    Quaternion scopedDirection;
    int scopedFrame = -1;
    Chapter3RifleSleeve rightSleeve, leftSleeve;
    Vector3 lastAimPoint;
    void Awake() { Initialize(); }
    void Initialize()
    {
        if (initialized) return;
        initialized = true;
        ChapterHuntingKnife.ReplaceArt(knife);
        if (bolt) boltHome = bolt.localPosition;
        if (rifle && rifleWood && rifleSteel)
        {
            // Only the held copy gets these finishes. The stock and moving parts
            // keep their grain in model space as the player turns the weapon.
            foreach (var part in rifle.GetComponentsInChildren<MeshRenderer>(true))
            {
                var original = part.sharedMaterial;
                if (!original) continue;
                bool wood = original.name == "Aged cedar boards";
                if (!wood && original.name != "Rifle dark steel") continue;
                part.sharedMaterial = wood ? rifleWood : rifleSteel;
                var props = new MaterialPropertyBlock();
                props.SetMatrix("_PartToRifle", rifle.worldToLocalMatrix * part.localToWorldMatrix);
                var filter = part.GetComponent<MeshFilter>();
                if (filter && filter.sharedMesh && filter.sharedMesh.name == "Cylinder") props.SetFloat("_RoundCap", 1);
                part.SetPropertyBlock(props);
            }
        }
        if (reloadClip && !reloadAudioSource)
        {
            reloadAudioSource = gameObject.AddComponent<AudioSource>();
            reloadAudioSource.playOnAwake = false;
            reloadAudioSource.spatialBlend = 0f;
        }
    }
    public void ResetEquipment()
    {
        Initialize(); StopReloadAudio(); StopAllCoroutines(); ClearInputBuffer(); Loaded = true; Reserve = 8; Reloading = false; Aiming = false; aimWeight = 0;
        // Debug jumps choose a rifle only when no story choice has been made.
        if (combat.flow && !combat.flow.CarriedWeapon.HasValue) combat.flow.Carry(Weapon.Rifle);
        Selected = combat.flow ? combat.flow.CarriedWeapon ?? Weapon.Rifle : Weapon.Rifle; busyUntil = 0; firedAt = swingAt = -10; Feedback = ""; ReloadProgress = 0;
        Shots = Slashes = Reloads = 0; gameObject.SetActive(true); if (flash) flash.SetActive(false);
        if (bolt) bolt.localPosition = boltHome;
        if (cartridge) cartridge.gameObject.SetActive(false); if (spentCase) spentCase.gameObject.SetActive(false);
        Present();
    }
    public void Suspend()
    { StopReloadAudio(); StopAllCoroutines(); ClearInputBuffer(); Reloading = Aiming = false; if (flash) flash.SetActive(false); if (cartridge) cartridge.gameObject.SetActive(false); if (spentCase) spentCase.gameObject.SetActive(false); gameObject.SetActive(false); }
    void Update()
    {
        if (!combat || !combat.Fighting || !combat.player.ControlsFocused || Time.timeScale <= 0 || Supporting()) { ClearInputBuffer(); Aiming = false; return; }
        AdvanceReload();
        if (combat.SchoolEncounter && combat.SchoolEncounter.RetreatInputActive)
        { ClearInputBuffer(); Aiming = false; return; }
        var player = combat.player;
        var k = Keyboard.current; var m = Mouse.current;
        if (k?.escapeKey.wasPressedThisFrame == true) { ClearInputBuffer(); Cursor.lockState = CursorLockMode.None; Cursor.visible = true; return; }
        bool captured = Cursor.lockState == CursorLockMode.Locked;
        if (k?.digit1Key.wasPressedThisFrame == true) Select(Weapon.Knife);
        if (k?.digit2Key.wasPressedThisFrame == true) Select(Weapon.Rifle);
        Pose rightHandPose = default;
        bool rightTracked = !player.IsVR || player.TryGetHandPose(XRNode.RightHand, out rightHandPose);
        Aiming = rightTracked && Selected == Weapon.Rifle && !Reloading && (player.IsVR ? player.RifleAimHeld && !HandNeededForInteraction() : m?.leftButton.isPressed == true);
        if (player.IsVR ? player.LeftXPressed : k?.rKey.wasPressedThisFrame == true) RequestReload();
        if (player.IsVR)
        {
            if (!rightTracked || HandNeededForInteraction())
            {
                queuedAttack = false;
                queuedKnifePose = null;
                ResetBladeTracking();
            }
            else if (Selected == Weapon.Knife)
            {
                TrackBlade(rightHandPose);
            }
            else if (player.RifleFirePressed) RequestAttack();
        }
        else if ((Selected == Weapon.Rifle ? m?.rightButton : m?.leftButton)?.wasPressedThisFrame == true)
        {
            if (!captured) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            RequestAttack();
        }
        if (queuedReload && Ready) { queuedReload = false; Reload(); }
        if (AttackQueued && Ready)
        {
            queuedAttack = false;
            PerformAttack(queuedKnifePose);
            queuedKnifePose = null;
        }
        // Holding the knife trigger keeps swinging at its normal animation
        // cadence; rifles remain one shot per deliberate trigger pull.
        if (!player.IsVR && captured && Selected == Weapon.Knife && m?.leftButton.isPressed == true && Ready) Attack();
    }
    bool Supporting() => combat && combat.SchoolEncounter && combat.SchoolEncounter.Rescue && combat.SchoolEncounter.Rescue.Supporting;
    bool HandNeededForInteraction()
    {
        var school = combat.SchoolEncounter;
        return school && combat.player.RightAHeld &&
            (school.CanMoveBolt || school.CanAskBawan || (school.Rescue && school.Rescue.CanLift));
    }
    public bool RequestAttack() => RequestAttackAt(null);
    bool RequestAttackAt(Pose? gesturePose)
    {
        AdvanceReload();
        if (Ready) { queuedAttack = false; queuedKnifePose = null; return PerformAttack(gesturePose); }
        if (!combat || !combat.Fighting || Supporting()) return false;
        float remaining = Reloading ? reloadEndsAt - Time.time : busyUntil - Time.time;
        if (remaining > 0 && remaining <= InputBufferSeconds)
        { queuedAttack = true; queuedKnifePose = gesturePose; bufferedContact = gesturePose.HasValue ? lastContact : null; Notice("已準備攻擊，動作完成後接續。", 1); return true; }
        NoticeNotReady(); return false;
    }
    public bool RequestReload()
    {
        AdvanceReload();
        if (Ready) return Reload();
        if (!combat || !combat.Fighting || Supporting() || Reloading || Selected != Weapon.Rifle || Loaded || Reserve <= 0) return false;
        // R immediately after a shot waits only for the current recoil.
        queuedReload = true; Notice("已準備裝填，槍械復位後開始。", 1); return true;
    }
    // Once a late press is accepted, retain it until that action completes.
    // Expiring it on a later frame dropped clicks when the crowded campus
    // skipped across the entire buffer window. All interruption paths cancel it.
    void ClearInputBuffer()
    {
        queuedAttack = queuedReload = false;
        queuedKnifePose = null;
        ResetBladeTracking();
    }
    void OnApplicationFocus(bool focus) { if (!focus) ClearInputBuffer(); }
    void OnDisable()
    {
        ClearInputBuffer(); StopReloadAudio();
        scopedFrame = -1;
        aimWeight = 0;
        if (aimView) aimView.Release();
        if (vrReloadPrompt) vrReloadPrompt.SetActive(false);
        if (combat && combat.crosshair) combat.crosshair.enabled = false;
    }
    void PlayReloadAudio()
    {
        if (!reloadClip || !reloadAudioSource) return;
        if (audioSource) reloadAudioSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
        reloadAudioSource.clip = reloadClip;
        reloadAudioSource.volume = Mathf.Clamp01(reloadVolume);
        reloadAudioSource.Play();
    }
    void StopReloadAudio()
    {
        if (reloadAudioSource) reloadAudioSource.Stop();
    }
    public bool Select(Weapon weapon)
    {
        if (!Ready) return false;
        if (combat.flow && combat.flow.CarriedWeapon.HasValue && weapon != combat.flow.CarriedWeapon.Value)
        { Notice("只能持有一種武器，你沒有攜帶這把武器。", 3); return false; }
        ClearInputBuffer(); Selected = weapon; Aiming = false; busyUntil = Time.time + .22f; return true;
    }
    public bool Attack() => PerformAttack(null);
    bool PerformAttack(Pose? gesturePose)
    {
        if (!Ready) { NoticeNotReady(); return false; }
        var player = combat.player;
        Ray ray = new Ray(player.view.transform.position, player.view.transform.forward);
        if (player.IsVR)
        {
            if (!player.TryGetHandPose(XRNode.RightHand, out var hand) || HandNeededForInteraction()) return false;
            ray = HandRay(gesturePose ?? hand);
        }
        if (Selected == Weapon.Knife)
        {
            Slashes++; swingAt = Time.time; busyUntil = Time.time + .68f;
            if (player.IsVR) BeginBladeContact(ray);
            else StartCoroutine(DesktopSlash());
            return true;
        }
        if (!Loaded)
        {
            string message = ReloadFeedback("空膛");
            if (Reserve <= 0)
            {
                bool onForestPath = combat.SchoolEncounter && combat.SchoolEncounter.Rescue && combat.SchoolEncounter.Rescue.Active;
                message = onForestPath ? "備彈用盡。" : combat.player.IsVR
                    ? "備彈用盡，靠近補給箱按左手 Y 補充備彈。" : "備彈用盡，到補給箱補充備彈。";
            }
            Notice(message); busyUntil = Time.time + .25f; return false;
        }
        // Bone-following hit zones and moved cover must be in the same physics
        // pose as the most recently rendered frame, even between fixed steps.
        Physics.SyncTransforms();
        bool traced = combat.Trace(ray.origin, ray.direction, RifleRange, out RaycastHit hit);
        // A loaded trigger pull always produces the shot/recoil/ammo response.
        // Protected people still block the bullet and take no player damage;
        // they no longer silently cancel the weapon before its firing effects.
        Loaded = false; Shots++; firedAt = Time.time; busyUntil = Time.time + .48f;
        Notice(ReloadFeedback("已射出一發"));
        if (audioSource && shotClip) audioSource.PlayOneShot(shotClip, .65f);
        if (traced && hit.collider.GetComponentInParent<Chapter3CompanionReaction>())
        {
            hit.collider.GetComponentInParent<Chapter3CompanionReaction>().WarnAgainstAttack();
            Notice(ReloadFeedback("同伴擋住射線，未擊中警察。移開準星"), 3); return true;
        }
        // The authored support teachers retain their crowd/bystander identity.
        // Resolve that specific encounter before the general crowd protection.
        if (traced && combat.SchoolEncounter)
        {
            var campus = combat.SchoolEncounter.CampusAmbient;
            var teacher = hit.collider.GetComponentInParent<Chapter3SchoolCrowdActor>();
            if (campus && campus.HitSupportTeacher(teacher, 100, ray.origin, out bool teacherDown))
            { Notice(teacherDown ? "命中，交戰教師倒下" : "命中交戰教師"); return true; }
        }
        if (traced && hit.collider.GetComponentInParent<Chapter3Bystander>())
        { Notice(ReloadFeedback("人群擋住射線，未擊中警察。移開準星"), 3); return true; }
        if (traced)
        {
            var enemy = hit.collider.GetComponentInParent<Chapter3Enemy>();
            if (enemy)
            {
                var zone = hit.collider.GetComponent<Chapter3EnemyHitZone>();
                if (zone) enemy.HitByRifle(zone, ray.origin);
                else enemy.Hit(100, ray.origin);
                Notice(enemy.Defeated ? "命中，警察倒下" : "命中腿部，警察受傷蹲低");
            }
            else Notice("子彈被掩體擋住，未擊中警察。移出掩體邊緣再瞄準。", 3);
        }
        return true;
    }
    Ray HandRay(Pose hand)
    {
        var direction = Selected == Weapon.Rifle ? RifleDirection(hand) : hand.rotation;
        return new Ray(hand.position, direction * Vector3.forward);
    }
    Quaternion RifleDirection(Pose hand)
    {
        var player = combat.player;
        Quaternion raw = player.RightPointerRotation(hand.rotation);
        if (!Aiming) { scopedFrame = -1; return raw; }
        Quaternion rig = player.transform.rotation;
        Quaternion target = Quaternion.Inverse(rig) * raw;
        if (scopedFrame < 0 || scopedFrame < Time.frameCount - 1) scopedDirection = target;
        else if (scopedFrame != Time.frameCount)
        {
            float error = Quaternion.Angle(scopedDirection, target);
            float smoothing = Mathf.Lerp(.11f, .022f, Mathf.InverseLerp(3f, 15f, error));
            float step = Mathf.Max(0, error - .35f) * (1 - Mathf.Exp(-Time.unscaledDeltaTime / smoothing));
            scopedDirection = Quaternion.RotateTowards(scopedDirection, target, step);
        }
        scopedFrame = Time.frameCount;
        return rig * scopedDirection;
    }
    IEnumerator DesktopSlash()
    {
        yield return new WaitForSeconds(.22f);
        if (!combat.Fighting) yield break;
        var view = combat.player.view.transform;
        ResolveKnifeAssist(new Ray(view.position, view.forward), false);
    }

    void ResolveKnifeAssist(Ray ray, bool tracked)
    {
        Physics.SyncTransforms();
        // Retain the existing forgiving reach after a tracked stroke has had
        // time to make physical contact, or at the desktop animation cue.
        Chapter3Enemy victim = null; float nearest = KnifeRange;
        foreach (var enemy in combat.Enemies)
        {
            if (!enemy || enemy.Defeated) continue;
            Vector3 to = enemy.AimPoint - ray.origin; float d = to.magnitude;
            if (d > nearest || Vector3.Angle(ray.direction, to) > KnifeHalfAngle) continue;
            if ((!tracked || !BlockedBlade(combat.player.view.transform.position,enemy.AimPoint,enemy.transform)) &&
                combat.Trace(ray.origin, to.normalized, d + .1f, out var hit) && hit.collider.GetComponentInParent<Chapter3Enemy>() == enemy)
            { victim = enemy; nearest = d; }
        }
        var campus = combat.SchoolEncounter ? combat.SchoolEncounter.CampusAmbient : null;
        Chapter3SchoolCrowdActor teacherVictim = null;
        if (campus) for (int i = 0; i < Chapter3SchoolAmbient.RequiredTeacherSupportCount; i++)
            {
                var teacher = campus.SupportTeacher(i); if (!campus.IsLivingSupportTeacher(teacher)) continue;
                Vector3 to = teacher.NeckPoint - Vector3.up * .22f - ray.origin; float d = to.magnitude;
                if (d > nearest || Vector3.Angle(ray.direction, to) > KnifeHalfAngle) continue;
                if ((!tracked || !BlockedBlade(combat.player.view.transform.position,ray.origin+to,teacher.transform)) &&
                    combat.Trace(ray.origin, to.normalized, d + .1f, out var hit) && hit.collider.GetComponentInParent<Chapter3SchoolCrowdActor>() == teacher)
                { teacherVictim = teacher; nearest = d; }
            }
        Chapter3CompanionReaction friend = null;
        foreach (var companion in combat.Companions)
        {
            if (!companion) continue;
            Vector3 to = companion.AimPoint - ray.origin; float d = to.magnitude;
            if (d > nearest || Vector3.Angle(ray.direction, to) > KnifeHalfAngle) continue;
            if ((!tracked || !BlockedBlade(combat.player.view.transform.position,companion.AimPoint,companion.transform)) &&
                combat.Trace(ray.origin, to.normalized, d + .1f, out var hit) && hit.collider.GetComponentInParent<Chapter3CompanionReaction>() == companion)
            { friend = companion; nearest = d; }
        }
        if (friend) { friend.KnifeHit(); }
        else if (teacherVictim)
        {
            bool hit = campus.HitSupportTeacher(teacherVictim, 60, ray.origin, out bool teacherDown);
            Notice(hit ? (teacherDown ? "獵刀命中，交戰教師倒下" : "獵刀命中交戰教師") : "沒有擊中，靠近再揮刀。");
        }
        else if (victim) { victim.Hit(60, ray.origin); Notice("獵刀命中"); } else Notice("沒有擊中，靠近再揮刀。");
    }
    void NoticeNotReady()
    {
        if (!combat || !combat.Fighting) return;
        if (combat.SchoolEncounter && combat.SchoolEncounter.Rescue && combat.SchoolEncounter.Rescue.Supporting)
            Notice("正在扶行，放下比胡後才能使用武器。");
        else if (Reloading) Notice(combat.player.IsVR ? "正在裝填，完成後再按右手 A 射擊。" : "正在裝填，完成後才能再次射擊。");
        else Notice(Selected == Weapon.Rifle ? "槍械復位中，稍後再操作。" : "正在揮刀，稍後再操作。", 1);
    }
    public bool Reload()
    {
        if (!Ready) { NoticeNotReady(); return false; }
        if (Selected != Weapon.Rifle || Loaded || Reserve <= 0) return false;
        Reloading = true; Aiming = false; ReloadProgress = 0; reloadEndsAt = Time.time + ReloadSeconds; PlayReloadAudio(); return true;
    }
    void AdvanceReload()
    {
        if (!Reloading) return;
        ReloadProgress = Mathf.Clamp01(1 - (reloadEndsAt - Time.time) / ReloadSeconds);
        if (Time.time < reloadEndsAt) return;
        // Commit before reading this frame's input, using the same clock as
        // recoil and buffering. Coroutine resumption used to add another frame.
        if (combat.Fighting) { Reserve--; Loaded = true; Reloads++; Notice("已裝入一發"); }
        StopReloadAudio(); Reloading = false; ReloadProgress = 0; if (bolt) bolt.localPosition = boltHome;
    }
    public bool Refill()
    { if (!CanRefill) return false; Reserve = 8; Notice(ReloadFeedback("取得備用彈藥")); return true; }
    string ReloadFeedback(string message) => message + (combat.player.IsVR ? "。" : "，裝填。");
    public string Controls
    {
        get
        {
            if (!combat.player.IsVR) return Selected == Weapon.Knife ? "獵刀已攜帶" : "步槍已攜帶";
            if (!combat.player.TryGetHandPose(XRNode.RightHand, out _)) return "等待右手手把恢復追蹤";
            return Selected == Weapon.Knife ? "揮動右手手把出刀 · B 蹲下／起身" : "按住右手扳機開鏡 · 右手 A 射擊 · X 換彈 · B 蹲下／起身";
        }
    }
    void Notice(string text, float seconds = 1.6f) { Feedback = text; feedbackUntil = Time.time + seconds; }
    void LateUpdate() { Present(); }
    // Also called on the combat transition, before its first rendered frame.
    public void Present()
    {
        if (!combat || !gameObject.activeInHierarchy) return;
        var player = combat.player;
        bool vr = player.IsVR;
        Transform parent = vr ? player.transform : player.view.transform;
        if (transform.parent != parent) transform.SetParent(parent, false);
        Pose hand = default;
        bool rightTracked = !vr || player.TryGetHandPose(XRNode.RightHand, out hand);
        bool showReloadPrompt = vr && Selected == Weapon.Rifle && !Loaded && Reserve > 0 &&
            combat.Fighting && (Reloading || !combat.SchoolEncounter || !combat.SchoolEncounter.RetreatInputActive);
        if (showReloadPrompt && !vrReloadPrompt)
        {
            vrReloadPrompt = combat.ui.CreateRifleReloadPrompt(combat.hud.transform);
            if (aimView) aimView.Include(vrReloadPrompt.transform);
        }
        if (vrReloadPrompt && vrReloadPrompt.activeSelf != showReloadPrompt)
            vrReloadPrompt.SetActive(showReloadPrompt);
        if (Time.time > feedbackUntil) Feedback = "";
        bool canPoint = rightTracked && player.ControlsFocused && combat.Fighting && !Supporting() &&
            !(combat.SchoolEncounter && combat.SchoolEncounter.RetreatInputActive) && !(vr && HandNeededForInteraction());
        if (!vr || !canPoint || !Aiming) scopedFrame = -1;
        bool showReticle = canPoint && (Selected == Weapon.Knife || Loaded);
        bool canAim = canPoint && Selected == Weapon.Rifle && !Reloading;
        if (vr && canPoint)
        {
            Ray ray = HandRay(hand);
            float range = Selected == Weapon.Knife ? KnifeRange : RifleRange;
            Vector3 point = combat.Trace(ray.origin, ray.direction, range, out var hit) ? hit.point : ray.GetPoint(range);
            lastAimPoint = point;
            bool inFront = Vector3.Dot(point - player.view.transform.position, player.view.transform.forward) > player.view.nearClipPlane;
            canAim &= inFront;
            if (showReticle) showReticle = combat.crosshair.PlaceInWorld(transform, player.view, point);
        }
        else if (!vr) combat.crosshair.RestoreHud();
        if (!vr) lastAimPoint = player.view.transform.position + player.view.transform.forward * RifleRange;
        aimWeight = canAim ? Mathf.MoveTowards(aimWeight, Aiming ? 1 : 0, Time.deltaTime / (Aiming ? .50f : .375f)) : 0;
        float focus = Mathf.SmoothStep(0, 1, aimWeight);
        combat.crosshair.SetState(showReticle, Selected, focus);
        if (!aimView && focus > 0) aimView = player.view.gameObject.AddComponent<Chapter3AimView>();
        if (aimView) aimView.Show(combat, lastAimPoint, focus);
        knife.gameObject.SetActive(rightTracked && Selected == Weapon.Knife);
        rifle.gameObject.SetActive(rightTracked && Selected == Weapon.Rifle);
        float swing = Mathf.Clamp01((Time.time - swingAt) / .58f);
        float arc = Mathf.Sin(swing * Mathf.PI);
        float recoil = Mathf.Max(0, 1 - (Time.time - firedAt) / .25f);
        float reloadTilt = Reloading ? Mathf.Sin(ReloadProgress * Mathf.PI) : 0;
        Quaternion rifleMotion = Quaternion.Euler(-recoil * 3, -reloadTilt * 13, reloadTilt * 18);
        if (vr)
        {
            if (rightHand) rightHand.gameObject.SetActive(rightTracked);
            if (rightTracked)
            {
                bool blade = Selected == Weapon.Knife;
                // The imported blade points along local Y; the controller points along Z.
                var rotation = blade ? hand.rotation * ChapterHuntingKnife.TrackedRotation : (canPoint ? RifleDirection(hand) : player.RightPointerRotation(hand.rotation)) * rifleMotion;
                PlaceGrip(blade ? knife : rifle, blade ? KnifeGrip : RifleGrip, hand.position, rotation);
                if (rightHand)
                {
                    var palm = blade ? KnifePalmRotation : RiflePalmRotation;
                    PlaceGrip(rightHand, PalmGrip, hand.position, hand.rotation * palm);
                }
            }
            if (leftHand)
            {
                Pose support = default;
                bool visible = Selected == Weapon.Rifle && player.TryGetHandPose(XRNode.LeftHand, out support);
                leftHand.gameObject.SetActive(visible);
                if (visible)
                {
                    var contact = support.position;
                    var orientation = support.rotation * LeftPalmRotation;
                    if (rightTracked)
                    {
                        var grip = rifle.TransformPoint(RifleSupportGrip);
                        float distance = Vector3.Distance(contact, grip);
                        float assist = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.07f, .17f, distance));
                        contact = Vector3.Lerp(contact, grip, assist);
                        orientation = Quaternion.Slerp(orientation, rifle.rotation * LeftPalmRotation, assist);
                    }
                    PlaceGrip(leftHand, PalmGrip, contact, orientation);
                }
            }
        }
        else
        {
            knife.localPosition = new Vector3(.25f - arc * .48f, -.17f + arc * .10f, .60f + arc * .12f);
            knife.localRotation = Quaternion.Euler(-12 + arc * 38, -15 - arc * 32, -20 + arc * 104);
            rifle.localPosition = Vector3.Lerp(new Vector3(.22f, -.22f, .85f), new Vector3(.16f, -.16f, .84f), focus)
                + new Vector3(0, -reloadTilt * .08f, -recoil * .065f);
            rifle.localRotation = rifleMotion;
        }
        if (flash) flash.SetActive(Time.time - firedAt < .055f);
        if (bolt)
        {
            float open = Reloading ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.08f, .26f, ReloadProgress)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, .94f, ReloadProgress))) : 0;
            bolt.localPosition = boltHome + Vector3.back * (open * .10f);
        }
        if (cartridge)
        {
            cartridge.gameObject.SetActive(Reloading && ReloadProgress > .36f && ReloadProgress < .74f);
            cartridge.localPosition = Vector3.Lerp(new Vector3(.09f, .14f, -.30f), new Vector3(0, .065f, -.24f), Mathf.InverseLerp(.36f, .70f, ReloadProgress));
        }
        if (spentCase)
        {
            float t = Mathf.InverseLerp(.22f, .38f, ReloadProgress);
            spentCase.gameObject.SetActive(Reloading && ReloadProgress > .22f && ReloadProgress < .38f);
            spentCase.localPosition = new Vector3(.04f + t * .4f, .08f + Mathf.Sin(t * Mathf.PI) * .12f - t * .15f, -.28f); spentCase.localRotation = Quaternion.Euler(t * 180, t * 90, 0);
        }
        UpdateSleeve(ref rightSleeve, rightHand, false, vr && rightTracked);
        UpdateSleeve(ref leftSleeve, leftHand, true, vr && Selected == Weapon.Rifle);
        if (vr) return;
        if (rightHand)
        {
            rightHand.gameObject.SetActive(true);
            bool holdingKnife = Selected == Weapon.Knife;
            Vector3 grip = holdingKnife ? knife.TransformPoint(KnifeGrip) : rifle.TransformPoint(RifleGrip);
            if (Reloading && bolt) grip = Vector3.Lerp(grip, bolt.TransformPoint(new Vector3(.09f, .059f, -.285f)), reloadTilt);
            Quaternion handPose = holdingKnife ? knife.rotation : rifle.rotation * Quaternion.AngleAxis(68f * (1 - reloadTilt), Vector3.forward) * Quaternion.Euler(-75, 0, 0);
            PlaceGrip(rightHand, PalmGrip, grip, handPose);
        }
        if (leftHand)
        {
            leftHand.gameObject.SetActive(Selected == Weapon.Rifle);
            if (Selected == Weapon.Rifle)
                PlaceGrip(leftHand, PalmGrip, rifle.TransformPoint(RifleSupportGrip), rifle.rotation * LeftPalmRotation);
        }
    }
    void UpdateSleeve(ref Chapter3RifleSleeve sleeve, Transform hand, bool left, bool visible)
    {
        Chapter3RifleSleeve.Show(ref sleeve, hand, left, sleeveFabric, combat.player.transform, combat.player.view.transform, visible);
    }
    static void PlaceGrip(Transform model, Vector3 localGrip, Vector3 contact, Quaternion rotation)
    {
        model.rotation = rotation;
        model.position += contact - model.TransformPoint(localGrip);
    }
}
