using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;
using static VillageUI;
using Cue = TutorialControllerGuide.Cue;

[DisallowMultipleComponent]
public sealed class VillageTutorial : MonoBehaviour
{
    [SerializeField] Button chapterButton;
    [SerializeField] Material wood, hoop;
    [SerializeField] AudioClip shot, reload;

    enum Step { Off, Walk, Look, Take, Put, Turn, Aim, Reload, Stow, Menu, Resume, Done }
    Step step, interrupted;
    public bool Active => step != Step.Off;

    readonly ChapterVRButtons hands = new ChapterVRButtons();
    readonly ChapterVRHandInput controller = new ChapterVRHandInput();
    MenuVistaPages pages;
    Canvas canvas;
    Camera view;
    Transform viewer, rig, tracking;
    Vector3 origin;
    Quaternion originalRotation;
    VillagePracticeProps props;
    AudioSource audioCue;
    RectTransform board, card;
    Text detail, heading;
    TutorialControllerGuide leftGuide, rightGuide;
    Image progress;
    Button pauseButton, skipButton;
    ChapterVRMenuPointer pointer;
    Chapter3AimView lens;
    Chapter3AimReticle reticle;
    Transform marker;
    bool vr, menuHeld, placing, hit, reloading, aiming, pressingControl;
    float pitch, yaw, nextTurn, dwell, zoom, reloadTime, fold, startZ, menuFov;
    float moveTime;
    Vector3 moveFrom;
    int started;
    const float StopZ = .49f, MotionSeconds = .57f, ReloadSeconds = 2.6f;

    internal void SetChapterAccess(bool unlocked)
    {
        chapterButton.interactable = unlocked;
        // A desktop-to-headset switch can disable the ray target of a locked button.
        chapterButton.targetGraphic.raycastTarget = unlocked;
        var label = chapterButton.GetComponentInChildren<TMP_Text>(true);
        label.text = unlocked ? "選擇章節" :
            "<color=#493424><line-height=12><size=14>選擇章節</size>\n<size=10>請先完成或跳過教學</size></line-height></color>";
    }

    public void Begin()
    {
        if (Active || !chapterButton.gameObject.activeInHierarchy) return;
        pages = GetComponent<MenuVistaPages>();
        canvas = GetComponentInParent<Canvas>();
        if (!canvas || !canvas.worldCamera || !pages.Current) return;
        view = canvas.worldCamera;
        viewer = view.transform;
        var xr = viewer.GetComponentInParent<XROrigin>();
        vr = xr != null;
        rig = vr ? xr.transform : viewer;
        tracking = vr ? xr.CameraFloorOffsetObject.transform : null;
        pointer = vr ? canvas.GetComponent<ChapterVRMenuPointer>() : null;
        originalRotation = rig.rotation;
        origin = rig.position;
        startZ = viewer.position.z;
        menuFov = view.fieldOfView;
        pitch = viewer.eulerAngles.x;
        yaw = viewer.eulerAngles.y;
        dwell = nextTurn = reloadTime = fold = 0;
        hit = reloading = placing = menuHeld = false;
        pages.Current.gameObject.SetActive(false);
        props = new VillagePracticeProps(wood, hoop);
        audioCue = props.Root.gameObject.AddComponent<AudioSource>();
        audioCue.playOnAwake = false;
        board = Box(canvas.transform, "山村練習", 0, 0, 1200, 800);
        leftGuide = TutorialControllerGuide.Create(board, true, vr);
        rightGuide = TutorialControllerGuide.Create(board, false, vr);
        Show(Step.Walk);
    }

    void DismissCard()
    {
        if (pointer && pauseButton) pointer.UnregisterContextButton(pauseButton);
        if (pointer && skipButton) pointer.UnregisterContextButton(skipButton);
        if (card) { card.gameObject.SetActive(false); Destroy(card.gameObject); }
    }

    void Show(Step next)
    {
        DismissCard();
        step = next;
        pressingControl = false;
        started = Time.frameCount;
        PlaceBoard();
        ShowControls();
        if (step == Step.Resume || step == Step.Done)
        {
            card = Panel(board, "教學提示", 0, 0, 1010, 416);
            if (step == Step.Resume)
            {
                Label(card, "已暫停", 0, 124, 850, 84, 54, Gold);
                Label(card, "跳過後可直接選章，也能從首頁重新練習。", 0, 22, 960, 87, 39, Paper);
                Action(card, "教學繼續", "X　繼續練習", -316, -105, 288, 96, ContinuePractice, true);
                Action(card, "教學返回", "A　回主選單", 0, -105, 288, 96, Close);
                Action(card, "跳過教學", "跳過教學", 316, -105, 288, 96, OpenChapters);
            }
            else
            {
                Label(card, "練習完成", 0, 123, 850, 84, 56, Gold);
                Label(card, vr ? "指向選項，用食指按手把前端的扳機確認。" : "可以選擇章節了。進入故事後，隨時都能暫停。", 0, 21, 968, 88, 38, Paper);
                Action(card, "再練一次", "再練一次", -215, -106, 380, 96, Restart);
                Action(card, "教學完成", "選擇章節", 215, -106, 380, 96, OpenChapters, true);
            }
            return;
        }

        card = Panel(board, "教學提示", 0, 0, 1020, 204);
        pauseButton = Action(card, "練習暫停", "暫停", -397, 48, 177, 74, Pause);
        skipButton = Action(card, "跳過教學", "跳過教學", 397, 48, 177, 74, OpenChapters);
        if (pointer)
        {
            pointer.RegisterPauseButton(pauseButton);
            pointer.RegisterContextButton(skipButton);
        }
        heading = Label(card, "", 0, 45, 590, 75, 48, Gold);
        heading.fontStyle = FontStyle.Bold;
        detail = Label(card, "", 0, -33, 972, 76, 38, Paper);
        switch (step)
        {
            case Step.Walk:
                SetHeading("走到木桶前");
                detail.text = vr ? "左搖桿向前推，身體留在原地。" : "按住 W，走向前方金圈裡的木桶。";
                ProgressBar();
                break;
            case Step.Look:
                SetHeading("低頭看木桶");
                detail.text = vr ? "轉動頭部，讓木桶在視野中央停一下。" : "按住滑鼠右鍵往下看，或按方向鍵 ↓。";
                break;
            case Step.Take:
                SetHeading("拿起木桶");
                detail.text = vr ? "看著木桶，按右手 A 拿起來。" : "看著木桶，按 A 拿起來。";
                break;
            case Step.Put:
                SetHeading("放下木桶");
                detail.text = vr ? "試著移動右手，再按右手 B 放進金圈。" : "按 B，把木桶放進旁邊的金圈。";
                break;
            case Step.Turn:
                SetHeading("轉身找練習靶");
                detail.text = vr ? "向左或向右推右搖桿，看向身後山坡。" : "按住滑鼠右鍵或用方向鍵，看向身後山坡。";
                break;
            case Step.Aim:
                AimPrompt();
                break;
            case Step.Reload:
                SetHeading(hit ? "命中！　換彈" : "再試一次　先換彈");
                detail.text = vr ? "按左手 X 換彈。" : "按 R 換彈。";
                ProgressBar();
                break;
            case Step.Stow:
                SetHeading("換彈完成");
                detail.text = vr ? "按左手 Y 收起練習靶。" : "按 Y 收起練習靶。";
                break;
            case Step.Menu:
                SetHeading("試試暫停和繼續");
                detail.text = vr ? "按左手選單鍵，或點左上角的暫停。" : "點左上角的暫停，或按 Esc。";
                break;
        }
    }

    void SetHeading(string title) => heading.text = $"<size=34>{(int)step} / {(int)Step.Menu}</size>　{title}";

    void ShowControls()
    {
        var (left, right) = step switch
        {
            Step.Walk => (Cue.Forward, Cue.Idle),
            Step.Take => (Cue.Idle, Cue.Primary),
            Step.Put when !placing => (Cue.Idle, Cue.Secondary),
            Step.Turn => (Cue.Idle, Cue.Turn),
            Step.Aim => (Cue.Idle, aiming ? Cue.Primary : Cue.Trigger),
            Step.Reload when !reloading => (Cue.Primary, Cue.Idle),
            Step.Stow when fold == 0 => (Cue.Secondary, Cue.Idle),
            Step.Menu => (Cue.Menu, Cue.Idle),
            Step.Resume => (Cue.Primary, Cue.Primary),
            Step.Done when vr => (Cue.Trigger, Cue.Trigger),
            _ => (Cue.Hidden, Cue.Hidden)
        };
        leftGuide.Display(left);
        rightGuide.Display(right);
    }

    void ProgressBar()
    {
        var track = Box(card, "進度", 0, -81, 847, 10);
        Fill(track, new Color(.26f, .36f, .31f));
        progress = Fill(Box(track, "已完成", 0, 0, 847, 10), Gold);
        var r = progress.rectTransform;
        r.pivot = r.anchorMax = r.anchorMin = new Vector2(0, .5f);
        r.anchoredPosition = Vector2.zero;
        SetProgress(0);
    }

    void SetProgress(float value) => progress.rectTransform.localScale = new Vector3(Mathf.Clamp01(value), 1, 1);

    // Instructions stay above the work area. Modal buttons hold still for the hand rays.
    void PlaceBoard()
    {
        bool modal = step == Step.Resume || step == Step.Done;
        float distance = 2.05f;
        // The foreground camera keeps the original FOV while the world is magnified.
        float halfHeight = distance * Mathf.Tan(menuFov * Mathf.Deg2Rad * .5f);
        float scale = vr ? .0021f : Mathf.Min(.00222f, halfHeight * view.aspect * .00174f);
        board.localScale = Vector3.one * (scale / canvas.transform.lossyScale.x);
        // Keep instructions close to eye level, with a clear gap above the centre of the view.
        float lift = modal ? 0 : vr ? distance * Mathf.Tan(10f * Mathf.Deg2Rad) : halfHeight * .52f;
        // Size to the narrower eye. Leave room at the edge for lens masking.
        float room = halfHeight * view.aspect / scale - 18f;
        if (vr)
        {
            float tangent = view.stereoEnabled ? Mathf.Min(EyeWidth(Camera.StereoscopicEye.Left),
                EyeWidth(Camera.StereoscopicEye.Right)) : 1f;
            room = (distance * tangent * .87f - .04f) / scale;
        }
        bool alongside = room >= 742f;
        float size = alongside ? Mathf.Min(1f, (room - 530f) / TutorialControllerGuide.Width) : .84f;
        float radius = TutorialControllerGuide.Width * .5f * size;
        float x = alongside ? 530f + radius : room - radius;
        float y = (alongside ? 102f : -122f) - TutorialControllerGuide.Height * .5f * size;
        if (modal)
        {
            // On narrow screens place the diagrams below the choices.
            if (!alongside && (vr || step == Step.Resume)) lift = 145f * scale;
            y = alongside ? 0 : -223f - TutorialControllerGuide.Height * .5f * size;
        }
        leftGuide.Place(x, y, size);
        rightGuide.Place(x, y, size);
        var position = viewer.position + viewer.forward * distance + viewer.up * lift;
        board.SetPositionAndRotation(position, viewer.rotation);
    }

    float EyeWidth(Camera.StereoscopicEye eye)
    {
        var projection = view.GetStereoProjectionMatrix(eye);
        return (1f - Mathf.Abs(projection.m02)) / Mathf.Max(.01f, Mathf.Abs(projection.m00));
    }

    void LateUpdate()
    {
        if (Active && viewer && step != Step.Resume && step != Step.Done) PlaceBoard();
    }

    void Pause()
    {
        if (!Active || step == Step.Resume || step == Step.Done) return;
        interrupted = step;
        ReleaseLens();
        audioCue.Pause();
        Show(Step.Resume);
    }

    void ContinuePractice()
    {
        if (step != Step.Resume) return;
        audioCue.UnPause();
        Show(interrupted == Step.Menu ? Step.Done : interrupted);
    }

    void Update()
    {
        if (!Active) return;
        if (!viewer || !rig || !canvas || canvas.worldCamera != view) { Close(); return; }
        var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool focus = vr && OpenXRUtility.IsSessionFocused;
        hands.Read(focus, left, right);
        if (vr && !focus) { ReleaseLens(); return; }
        var keys = Keyboard.current;
        bool menu = (left.TryGetFeatureValue(CommonUsages.menuButton, out bool l) && l) ||
                    (right.TryGetFeatureValue(CommonUsages.menuButton, out bool r) && r);
        bool toggle = menu && !menuHeld || keys?.escapeKey.wasPressedThisFrame == true;
        menuHeld = menu;
        if (Time.frameCount <= started || step == Step.Done) return;
        if (step == Step.Resume)
        {
            if (hands.XPressed || toggle || keys?.xKey.wasPressedThisFrame == true) ContinuePractice();
            else if (hands.APressed || keys?.aKey.wasPressedThisFrame == true) Close();
            return;
        }
        if (toggle) { Pause(); return; }

        // Keep the mouse click on the button. Zooming before release moves the UI hit area.
        if (!vr && step == Step.Aim && Mouse.current is Mouse mouse)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                var cursor = mouse.position.ReadValue();
                pressingControl = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)pauseButton.transform, cursor, view)
                    || RectTransformUtility.RectangleContainsScreenPoint((RectTransform)skipButton.transform, cursor, view);
            }
            if (pressingControl && mouse.leftButton.isPressed) return;
        }

        float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
        if (step <= Step.Aim) LookAround(right, keys, dt);
        switch (step)
        {
            case Step.Walk:
                left.TryGetFeatureValue(CommonUsages.primary2DAxis, out var walk);
                float speed = keys?.wKey.isPressed == true ? 1 : Mathf.InverseLerp(.2f, 1, walk.y);
                // The clear lane between the table and the visitor ends before the bucket.
                var pos = rig.position;
                pos.z += Mathf.Min(Mathf.Max(0, StopZ - viewer.position.z), speed * 1.08f * dt);
                rig.position = pos;
                SetProgress(Mathf.InverseLerp(startZ, StopZ, viewer.position.z));
                if (viewer.position.z >= StopZ - .01f) Show(Step.Look);
                break;
            case Step.Look:
                dwell = LookingAtBucket() ? dwell + dt : 0;
                if (dwell >= .25f) Show(Step.Take);
                break;
            case Step.Take:
                if (LookingAtBucket() && (hands.APressed || keys?.aKey.wasPressedThisFrame == true))
                {
                    moveFrom = props.Bucket.position;
                    moveTime = 0;
                    props.Ring.position = VillagePracticeProps.Landing + Vector3.up * .022f;
                    Show(Step.Put);
                }
                break;
            case Step.Put:
                MoveBucket(keys, dt);
                break;
            case Step.Turn:
                var direction = props.Mark - viewer.position;
                if (Vector3.Angle(viewer.forward, direction) < 18f)
                {
                    // Let the player release a held turn stick without passing the target.
                    nextTurn = float.PositiveInfinity;
                    Show(Step.Aim);
                }
                else if (Vector3.Angle(Vector3.ProjectOnPlane(viewer.forward, Vector3.up), Vector3.back) < 25f)
                {
                    leftGuide.Display(Cue.Hidden);
                    rightGuide.Display(Cue.Hidden);
                    detail.text = viewer.forward.y < direction.normalized.y ? "抬頭看向山坡上的金圈。" : "往下看，找到山坡上的金圈。";
                }
                else
                {
                    ShowControls();
                    detail.text = vr ? "向左或向右推右搖桿，看向身後山坡。" : "按住滑鼠右鍵或用方向鍵，看向身後山坡。";
                }
                break;
            case Step.Aim:
                PracticeAim(dt);
                break;
            case Step.Reload:
                PracticeReload(keys, dt);
                break;
            case Step.Stow:
                if (fold > 0 || hands.YPressed || keys?.yKey.wasPressedThisFrame == true)
                {
                    fold = Mathf.Min(1, fold + dt * 2);
                    ShowControls();
                    props.Target.localRotation = Quaternion.Euler(-88f * fold * fold, 0, 0);
                    if (fold >= 1) Show(Step.Menu);
                }
                break;
        }
    }

    void LookAround(InputDevice right, Keyboard keys, float dt)
    {
        if (vr)
        {
            if (step < Step.Turn || !right.TryGetFeatureValue(CommonUsages.primary2DAxis, out var axis)) return;
            if (Mathf.Abs(axis.x) < .4f) nextTurn = 0;
            if (Mathf.Abs(axis.x) > .75f && Time.unscaledTime >= nextTurn)
            {
                rig.RotateAround(viewer.position, Vector3.up, Mathf.Sign(axis.x) * 30);
                nextTurn = Time.unscaledTime + .35f;
            }
            return;
        }
        var mouse = Mouse.current;
        var delta = Vector2.zero;
        if (mouse != null && (step == Step.Aim ? mouse.leftButton.isPressed : mouse.rightButton.isPressed))
            delta = mouse.delta.ReadValue() * .13f;
        if (keys != null)
        {
            delta.x += (keys.rightArrowKey.ReadValue() - keys.leftArrowKey.ReadValue()) * 100f * dt;
            delta.y += (keys.upArrowKey.ReadValue() - keys.downArrowKey.ReadValue()) * 65f * dt;
        }
        if (delta == Vector2.zero) return;
        yaw += delta.x / (1 + zoom);
        if (step < Step.Turn) yaw = Mathf.Clamp(yaw, -28f, 28f);
        pitch = Mathf.Clamp(pitch - delta.y / (1 + zoom), -62f, 72f);
        viewer.rotation = Quaternion.Euler(pitch, yaw, 0);
    }

    bool LookingAtBucket() => Vector3.Angle(viewer.forward, props.Bucket.position + Vector3.up * .35f - viewer.position) < 21f;

    void MoveBucket(Keyboard keys, float dt)
    {
        moveTime = Mathf.Min(1, moveTime + dt / MotionSeconds);
        Vector3 end = VillagePracticeProps.Landing;
        if (!placing)
        {
            end = viewer.TransformPoint(.16f, -.11f, 1.03f) - Vector3.up * .3f;
            if (vr && controller.LocalPose(XRNode.RightHand, false, out var hand))
            {
                var palm = tracking.TransformPoint(hand.position);
                var offset = Vector3.ProjectOnPlane(palm - viewer.position, Vector3.up);
                if (offset.sqrMagnitude < .01f) offset = Vector3.forward;
                props.Bucket.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.LookRotation(offset), moveTime);
                end = palm + offset.normalized * .35f - Vector3.up * .46f;
            }
            end.y = Mathf.Max(.18f, end.y);
        }
        props.Bucket.position = Vector3.Lerp(moveFrom, end, Mathf.SmoothStep(0, 1, moveTime))
            + Vector3.up * (.075f * Mathf.Sin(Mathf.PI * moveTime));
        if (moveTime < 1) return;
        if (placing)
        {
            props.RaiseTarget();
            Show(Step.Turn);
        }
        else if (hands.BPressed || keys?.bKey.wasPressedThisFrame == true)
        {
            placing = true;
            ShowControls();
            moveTime = 0;
            moveFrom = props.Bucket.position;
        }
    }

    void AimPrompt()
    {
        SetHeading(aiming ? "射擊練習" : "開鏡練習");
        detail.text = aiming
            ? (vr ? "保持開鏡，按右手 A 射擊。" : "按住左鍵，再按滑鼠右鍵射擊。")
            : (vr ? "指向金圈，用右手食指按住手把前端的扳機。" : "按住滑鼠左鍵開鏡，移動滑鼠對準金圈。");
    }

    void PracticeAim(float dt)
    {
        var mouse = Mouse.current;
        var ray = new Ray(viewer.position, viewer.forward);
        bool held = mouse?.leftButton.isPressed == true;
        if (vr)
        {
            held = false;
            if (controller.LocalPose(XRNode.RightHand, true, out var pose))
            {
                ray = new Ray(tracking.TransformPoint(pose.position), tracking.rotation * pose.rotation * Vector3.forward);
                held = controller.TriggerDown(XRNode.RightHand, aiming) && !ChapterVRMenuPointer.OwnsRightTrigger;
            }
        }
        // Only the emblem on the tutorial stand can register a hit. No chapter combat state is involved.
        var plane = new Plane(Vector3.forward, props.Mark);
        bool onPlane = plane.Raycast(ray, out float depth) && depth < 35f;
        Vector3 point = ray.GetPoint(onPlane ? depth : 10f);
        bool onMark = onPlane && (point - props.Mark).sqrMagnitude <= .60f * .60f;
        if (aiming != held) { aiming = held; AimPrompt(); ShowControls(); }
        zoom = Mathf.MoveTowards(zoom, held ? 1 : 0, dt * 5);
        if (!marker)
        {
            marker = new GameObject("教學準星").transform;
            marker.SetParent(props.Root, false);
            reticle = Box(board, "準星", 0, 0, 120, 120).gameObject.AddComponent<Chapter3AimReticle>();
            reticle.raycastTarget = false;
            if (!view.TryGetComponent(out lens)) lens = view.gameObject.AddComponent<Chapter3AimView>();
        }
        bool visible = reticle.PlaceInWorld(marker, view, point);
        reticle.SetState(visible, Chapter3Weapons.Weapon.Rifle, zoom);
        lens.Show(view, vr, marker, canvas, null, point, zoom * .5f);
        if (!held || zoom < .5f || !(vr ? hands.APressed : mouse?.rightButton.wasPressedThisFrame == true)) return;
        hit = onMark && visible;
        if (shot) audioCue.PlayOneShot(shot, .32f);
        if (hit) props.ConfirmHit();
        ReleaseLens();
        Show(Step.Reload);
    }

    void ReleaseLens()
    {
        aiming = false;
        zoom = 0;
        if (lens) lens.Release();
        if (reticle) reticle.enabled = false;
    }

    void PracticeReload(Keyboard keys, float dt)
    {
        if (!reloading)
        {
            if (!(vr ? hands.XPressed : keys?.rKey.wasPressedThisFrame == true)) return;
            reloading = true;
            ShowControls();
            if (reload) audioCue.PlayOneShot(reload, .46f);
        }
        detail.text = "換彈中…";
        reloadTime += dt;
        SetProgress(reloadTime / ReloadSeconds);
        if (reloadTime < ReloadSeconds) return;
        reloadTime = 0;
        reloading = false;
        Show(hit ? Step.Stow : Step.Aim);
    }

    void Restart() { Close(); Begin(); }

    void OpenChapters()
    {
        if (!Active) return;
        Close();
        MenuPresentationController.UnlockChapters(this);
    }

    void Close()
    {
        if (!Active) return;
        step = Step.Off;
        ReleaseLens();
        DismissCard();
        if (rig) rig.SetPositionAndRotation(origin, originalRotation);
        // A player can physically turn around instead of using the stick. Face the
        // menu on return without writing to the tracked camera or changing eye height.
        if (vr && viewer && rig && canvas && canvas.worldCamera == view)
        {
            var forward = Vector3.ProjectOnPlane(viewer.forward, Vector3.up);
            if (forward.sqrMagnitude > .01f && Vector3.Angle(forward, canvas.transform.forward) > 20)
                rig.RotateAround(viewer.position, Vector3.up, Vector3.SignedAngle(forward, canvas.transform.forward, Vector3.up));
        }
        if (pages && pages.Current) pages.Current.gameObject.SetActive(true);
        if (board) { board.gameObject.SetActive(false); Destroy(board.gameObject); }
        leftGuide = rightGuide = null;
        props?.Dispose();
        props = null;
    }

    void OnDisable() => Close();
}
