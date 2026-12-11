using System;
using UnityEngine;
using UnityEngine.XR;

// Chapter-owned equipment. The prefab reuses the project's existing rifle and hands.
public sealed class Chapter4Rifle : MonoBehaviour
{
    public Transform rifle, rightHand, leftHand, bolt, muzzle, cartridge, spentCase;
    public GameObject flash;
    public AudioSource audioSource;
    public AudioClip shotClip;
    public Material sleeveFabric;
    public bool Loaded { get; private set; } = true;
    public bool Reloading => reloadClock > 0;
    public int Reserve { get; private set; } = 10;
    public int Shots { get; private set; }
    public int Slashes { get; private set; }
    public bool UsesKnife { get; private set; }
    public int Reloads { get; private set; }
    public string Feedback { get; private set; } = "跟著隊伍撤離・必要時回身射擊";
    public bool Aiming { get; private set; }
    bool CanUse => owner && !owner.Frozen && owner.Chapter.player.canMove &&
        !owner.Chapter.evacuation.CaveExit.Carrying && !Reloading;
    public bool Ready => CanUse && busy <= 0;
    public Ray AimRay { get; private set; }
    Chapter4RearGuard owner;
    Transform knife;
    Chapter3RifleSleeve rightSleeve, leftSleeve;
    Chapter3AimView aimView;
    Chapter3Player.ControllerSwing knifeMotion;
    UnityEngine.XR.InputDevice sampledHand;
    float swingClock;
    float busy, reloadClock, recoil, aim, feedbackClock = 5;
    Vector3 boltHome;
    bool pausedAudio;
    const float ReloadSeconds = 2.2f;
    static readonly Vector3 Grip = new Vector3(.015f, -.055f, -.30f);
    static readonly Quaternion RightPalm = Quaternion.Euler(-30, 0, 0);
    static readonly Quaternion LeftPalm = Quaternion.Euler(-18, 0, 75);

    public void Initialize(Chapter4RearGuard combat)
    {
        owner = combat; boltHome = bolt ? bolt.localPosition : Vector3.zero;
        UsesKnife = MenuPresentationController.TakeChapter4Weapon() == Chapter3Weapons.Weapon.Knife;
        if (UsesKnife)
        {
            knife = ChapterHuntingKnife.Create(transform);
            rifle.gameObject.SetActive(false);
            Loaded = false;
            Reserve = 0;
            Feedback = "帶著獵刀，跟隊伍撤離";
        }
        transform.SetParent(owner.Chapter.player.view.transform, false);
        transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity;
        gameObject.SetActive(true); if (flash) flash.SetActive(false);
    }
    public void Tick(float dt)
    {
        if (!owner) return;
        bool frozen = owner.Frozen;
        if (pausedAudio != frozen) { pausedAudio = frozen; if (frozen) audioSource.Pause(); else audioSource.UnPause(); }
        if (frozen || owner.Chapter.evacuation.CaveExit.Carrying) { Aiming = false; knifeMotion = default; return; }
        var p = owner.Chapter.player;
        busy = Mathf.Max(0, busy - dt); recoil = Mathf.Max(0, recoil - dt);
        feedbackClock -= dt; if (feedbackClock <= 0) Feedback = "";
        if (UsesKnife)
        {
            swingClock = Mathf.Max(0, swingClock - dt);
            if (p.IsVR)
            {
                var hand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                if (hand != sampledHand) { sampledHand = hand; knifeMotion = default; }
                if (p.AcceptsWeaponMotion && knifeMotion.Read(InputDevices.GetDeviceAtXRNode(XRNode.Head), hand)) Slash();
                if (!p.AcceptsWeaponMotion) knifeMotion = default;
            }
            else if (p.KnifePressed) Slash();
            return;
        }
        if (Reloading)
        {
            reloadClock = Mathf.Max(0, reloadClock - dt);
            if (!Reloading) { Reserve--; Loaded = true; Reloads++; Notice("已裝入一發"); }
        }
        Aiming = p.AimHeld && !Reloading;
        if (p.ReloadPressed)
        {
            if (p.IsVR && owner.NearSupply) Refill();
            Reload();
        }
        if (p.FirePressed && (!p.IsVR || (!p.ChoseThisFrame && owner.Chapter.evacuation.Action?.ShowForkButtons != true))) Fire();
    }
    bool TrackGrip()
    {
        var p = owner.Chapter.player;
        var camera = p.view.transform;
        AimRay = new Ray(camera.position, camera.forward);
        if (!p.IsVR)
        {
            if (transform.parent != camera) transform.SetParent(camera, false);
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            return true;
        }
        if (!p.TryGetHandPose(XRNode.RightHand, out var hand)) return false;
        if (transform.parent != p.transform) transform.SetParent(p.transform, false);
        transform.SetPositionAndRotation(hand.position, hand.rotation);
        AimRay = new Ray(hand.position, transform.forward);
        return true;
    }
    public bool Fire()
    {
        if (UsesKnife || !Ready || !TrackGrip()) return false;
        if (!Loaded) { Notice(Reserve > 0 ? "空膛・請裝填" : "彈藥用盡・到備彈木箱補充"); return false; }
        Loaded = false; Shots++; recoil = .24f; busy = .42f;
        audioSource.PlayOneShot(shotClip, .65f);
        Notice(owner.ResolveShot(AimRay), 2.2f);
        return true;
    }
    public bool Slash()
    {
        if (!UsesKnife || !Ready || !TrackGrip()) return false;
        Slashes++;
        swingClock = busy = .58f;
        Notice(owner.ResolveKnife(), 1.2f);
        return true;
    }
    public bool Reload()
    {
        if (UsesKnife || !CanUse || Loaded || Reserve <= 0) return false;
        reloadClock = ReloadSeconds; Aiming = false; Notice("正在裝填……", ReloadSeconds); return true;
    }
    public bool Refill()
    {
        if (UsesKnife || !owner || owner.Frozen || Reserve >= 10) return false;
        Reserve = 10; Notice("已補充備彈・空膛時可裝填", 3); return true;
    }
    public void Notice(string text, float seconds = 1.6f) { Feedback = text; feedbackClock = seconds; }
    void LateUpdate()
    {
        if (!owner || !rifle) return;
        PresentHands();
        var player = owner.Chapter.player;
        Chapter3RifleSleeve.Show(ref rightSleeve, rightHand, false, sleeveFabric, player.transform, player.view.transform, true);
        Chapter3RifleSleeve.Show(ref leftSleeve, leftHand, true, sleeveFabric, player.transform, player.view.transform, true);
    }

    void PresentHands()
    {
        var p = owner.Chapter.player;
        bool visible = !owner.Chapter.ending.HasStarted && !owner.Chapter.gas.IsCollapsed;
        bool rightTracked = TrackGrip();
        bool leftTracked = p.TryGetHandPose(XRNode.LeftHand, out var leftPose);
        Transform stone = owner.Chapter.evacuation.CaveExit?.HeldStone;
        owner.Chapter.presentation.SetAim(owner, AimRay, !UsesKnife && rightTracked && CanUse);
        if (p.IsVR && !UsesKnife && rightTracked && visible && CanUse && !stone)
        {
            aim = Mathf.MoveTowards(aim, Aiming ? 1 : 0, Time.deltaTime / (Aiming ? .50f : .375f));
            var ui = owner.Chapter.presentation;
            var marker = ui.AimMarker;
            if (aim > 0)
            {
                if (!aimView && !p.view.TryGetComponent(out aimView)) aimView = p.view.gameObject.AddComponent<Chapter3AimView>();
                Vector3 focus = marker && marker.gameObject.activeSelf ? marker.position :
                    p.view.transform.position + p.view.transform.forward * Chapter4RearGuard.AimRange;
                aimView.Show(p.view, true, transform, ui.canvas, marker, focus, Mathf.SmoothStep(0, 1, aim));
            }
            else if (aimView) aimView.Release();
        }
        else if (aimView) { aimView.Release(); if (p.IsVR) aim = 0; }
        rifle.gameObject.SetActive(!UsesKnife && visible && rightTracked && !stone);
        if (knife) knife.gameObject.SetActive(visible && rightTracked && !stone);
        rightHand.gameObject.SetActive(visible && rightTracked);
        leftHand.gameObject.SetActive(visible && (p.IsVR ? leftTracked : !UsesKnife || stone));
        if (!visible) return;
        if (p.IsVR)
        {
            // Each rigid palm follows its own controller, including inside the
            // shelter where the combat simulation is paused.
            if (rightTracked) rightHand.SetPositionAndRotation(transform.position, transform.rotation * RightPalm);
            if (leftTracked) leftHand.SetPositionAndRotation(leftPose.position, leftPose.rotation * LeftPalm);
        }
        if (stone)
        {
            if (p.IsVR) return;
            var facing = Quaternion.Euler(0, p.view.transform.eulerAngles.y, 0);
            var side = facing * Vector3.right * .18f;
            var underside = stone.position - Vector3.up * .075f - facing * Vector3.forward * .045f;
            var chest = p.view.transform.position - Vector3.up * .35f;
            underside = chest + Vector3.ClampMagnitude(underside - chest, .65f);
            rightHand.SetPositionAndRotation(underside + side, facing * Quaternion.Euler(-64, -12, -25));
            leftHand.SetPositionAndRotation(underside - side, facing * Quaternion.Euler(-64, 12, 65));
            return;
        }
        if (UsesKnife)
        {
            if (knife && rightTracked) PoseKnife(p.IsVR);
            return;
        }
        float dt = owner.Frozen ? 0 : Time.deltaTime;
        if (!p.IsVR)
        {
            aim = Mathf.MoveTowards(aim, Aiming ? 1 : 0, dt * 6);
            p.view.fieldOfView = Mathf.Lerp(60, 46, aim);
        }
        float progress = Reloading ? 1 - reloadClock / ReloadSeconds : 0;
        float tilt = Mathf.Sin(progress * Mathf.PI), kick = recoil / .24f;
        rifle.localRotation = Quaternion.Euler(-kick * 3, -tilt * 13, tilt * 18);
        rifle.localPosition = p.IsVR ? -(rifle.localRotation * Vector3.Scale(Grip, rifle.localScale)) :
            Vector3.Lerp(new Vector3(.27f, -.32f, .85f), new Vector3(0, -.115f, .95f), aim) +
            new Vector3(0, -tilt * .08f, -kick * .065f);
        if (flash) flash.SetActive(recoil > .185f && !owner.Frozen);
        if (bolt)
        {
            float open = Reloading ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.08f, .26f, progress)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, .94f, progress))) : 0;
            bolt.localPosition = boltHome + Vector3.back * (open * .10f);
        }
        if (cartridge)
        {
            cartridge.gameObject.SetActive(Reloading && progress > .36f && progress < .74f);
            cartridge.localPosition = Vector3.Lerp(new Vector3(.09f, .14f, -.30f), new Vector3(0, .065f, -.24f), Mathf.InverseLerp(.36f, .70f, progress));
        }
        if (spentCase)
        {
            float t = Mathf.InverseLerp(.22f, .38f, progress);
            spentCase.gameObject.SetActive(Reloading && progress > .22f && progress < .38f);
            spentCase.localPosition = new Vector3(.04f + t * .4f, .08f + Mathf.Sin(t * Mathf.PI) * .12f - t * .15f, -.28f);
        }
        if (p.IsVR) return;
        Vector3 grip = rifle.TransformPoint(Grip);
        rightHand.SetPositionAndRotation(Vector3.Lerp(grip, rifle.TransformPoint(new Vector3(.085f, .06f, -.26f)), tilt), rifle.rotation * RightPalm);
        leftHand.SetPositionAndRotation(rifle.TransformPoint(new Vector3(0, -.045f, .14f)), rifle.rotation * LeftPalm);
    }
    void PoseKnife(bool tracked)
    {
        if (tracked)
        {
            knife.localRotation = Quaternion.Euler(90, 0, 0);
            knife.localPosition = -(knife.localRotation * ChapterHuntingKnife.Grip);
        }
        else
        {
            float arc = Mathf.Sin(Mathf.PI * swingClock / .58f);
            knife.localPosition = new Vector3(.25f - arc * .48f, -.17f + arc * .10f, .60f + arc * .12f);
            knife.localRotation = Quaternion.Euler(-12 + arc * 38, -15 - arc * 32, -20 + arc * 104);
        }
        rightHand.rotation = tracked ? transform.rotation * ChapterHuntingKnife.PalmRotation : knife.rotation;
        rightHand.position += knife.TransformPoint(ChapterHuntingKnife.Grip) - rightHand.TransformPoint(ChapterHuntingKnife.PalmGrip);
    }

    void OnDisable() { if (aimView) aimView.Release(); }
    [Serializable] public sealed class Snapshot { public bool loaded; public int reserve, shots, reloads, slashes; public float reload, busy; }
    public Snapshot Capture() => new Snapshot { loaded = Loaded, reserve = Reserve, shots = Shots, reloads = Reloads, slashes = Slashes, reload = reloadClock, busy = busy };
    public void Restore(Snapshot s)
    {
        if (s == null) return;
        Loaded = s.loaded; Reserve = s.reserve; Shots = s.shots; Reloads = s.reloads;
        Slashes = s.slashes; swingClock = 0; knifeMotion = default;
        reloadClock = s.reload; busy = s.busy; recoil = aim = 0; Aiming = false;
        audioSource.Stop(); Notice("回到接應處・沿路撤離", 4);
    }
}
