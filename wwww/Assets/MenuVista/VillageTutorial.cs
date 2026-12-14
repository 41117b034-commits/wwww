using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using Keyboard = UnityEngine.InputSystem.Keyboard;
using static VillageUI;

// Practice on the menu deck, using the same tracked origin, hand models and ray targets as the menu.
[DisallowMultipleComponent]
public sealed class VillageTutorial : MonoBehaviour
{
    const string Seen = "Wushe.VillagePractice.v1";
    enum Step { Off, Walk, Turn, Aim, Take, Put, LeftX, LeftY, Menu, Resume, Done }
    Step step, interrupted;
    float litUntil;
    Image secondLight;
    readonly ChapterVRButtons hands = new ChapterVRButtons();
    MenuVistaPages pages;
    Canvas canvas;
    Transform viewer, rig;
    Vector3 origin, forward;
    Quaternion originalRotation;
    RectTransform board, card;
    Button replay;
    Text detail;
    Image progress;
    GameObject ring;
    Material glow;
    bool vr, menuHeld, neutral;
    float walked;
    int destination, started;
    public bool Active => step != Step.Off;

    internal void AddHomeButton(RectTransform home)
    {
        if (replay) return;
        var rows = new System.Collections.Generic.List<Button>();
        foreach (var b in home.GetComponentsInChildren<Button>())
        {
            var label = b.GetComponentInChildren<TMP_Text>();
            if (label && (label.text.Trim() == "新遊戲" || label.text.Trim() == "選擇章節" ||
                label.text.Trim() == "設定" || label.text.Trim() == "退出")) rows.Add(b);
        }
        if (rows.Count != 4) return;
        rows.Sort((a,b) => b.transform.localPosition.y.CompareTo(a.transform.localPosition.y));
        replay = Instantiate(rows[0], rows[0].transform.parent);
        replay.name = "新手教學";
        replay.GetComponentInChildren<TMP_Text>().text = replay.name;
        replay.onClick = new Button.ButtonClickedEvent();
        replay.onClick.AddListener(() => Begin(-1));
        rows.Insert(1, replay);
        for (int i = 0; i < rows.Count; ++i)
        {
            var r = (RectTransform)rows[i].transform;
            r.localScale *= .85f;
            r.anchoredPosition = new Vector2(0, 18f - 15.45f * i);
        }
    }

    internal bool Offer(int chapter) => Active || (PlayerPrefs.GetInt(Seen) == 0 && Begin(chapter));

    bool Begin(int chapter)
    {
        if (Active) return false;
        pages = GetComponent<MenuVistaPages>();
        canvas = GetComponentInParent<Canvas>();
        if (!pages.Current || !canvas || !canvas.worldCamera) return false;
        viewer = canvas.worldCamera.transform;
        var xr = viewer.GetComponentInParent<XROrigin>();
        vr = xr != null;
        rig = vr ? xr.transform : viewer;
        originalRotation = rig.rotation;
        origin = rig.position;
        forward = Vector3.ProjectOnPlane(canvas.transform.forward, Vector3.up).normalized;
        destination = chapter;
        pages.Current.gameObject.SetActive(false);
        walked = 0;
        board = Box(canvas.transform, "山村練習", 0, 0, 1300, 900);
        board.localScale = Vector3.one * (.00232f / canvas.transform.lossyScale.x);
        Show(Step.Walk);
        return true;
    }

    void MakeRing()
    {
        ring = new GameObject("木臺上的金圈");
        ring.transform.position = new Vector3(0, .028f, .32f);
        var line = ring.AddComponent<LineRenderer>();
        var shader = Shader.Find("Sprites/Default");
        if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader) { if (!glow) glow = new Material(shader); line.sharedMaterial = glow; }
        line.useWorldSpace = false;
        line.loop = true;
        line.widthMultiplier = .055f;
        line.startColor = line.endColor = new Color(1,.72f,.16f);
        line.positionCount = 48;
        for (int i=0; i<48; i++)
        {
            float a = i * Mathf.PI / 24;
            line.SetPosition(i,new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.39f);
        }
    }

    void Show(Step next)
    {
        if (card) { card.gameObject.SetActive(false); Destroy(card.gameObject); }
        if (ring) Destroy(ring);
        step = next;
        litUntil = 0;
        started = Time.frameCount;
        var where = step == Step.Resume ? interrupted : step;
        var facing = where <= Step.Turn ? forward : Quaternion.Euler(0,30,0) * forward;
        float distance = step == Step.Walk ? 2.78f - walked * .60f : 2.32f;
        // On desktop the menu camera looks down at the deck. Keep the upper controls in the viewport.
        if (vr) board.SetPositionAndRotation(viewer.position + facing * distance, Quaternion.LookRotation(facing));
        else
        {
            float halfFov = Mathf.Tan(canvas.worldCamera.fieldOfView * Mathf.Deg2Rad * .5f);
            distance = Mathf.Max(distance, 1.06f / halfFov, 1.29f / (halfFov * canvas.worldCamera.aspect));
            board.SetPositionAndRotation(viewer.position + viewer.forward * distance, viewer.rotation);
        }
        card = Panel(board,"教學提示",0,0,1020,450);
        if (step == Step.Resume)
        {
            Label(card,"已暫停",0,128,840,93,59,Paper);
            Label(card,"試試按左手 X 繼續，也可以直接回到選章。",0,23,960,85,39,Paper);
            Action(card,"教學繼續","X　繼續練習",-219,-107,390,107,ContinuePractice,true);
            Action(card,"教學返回","A　返回選章",219,-107,390,107,()=>Finish(true));
            return;
        }
        if (step == Step.Done)
        {
            Label(card,"練習完成",0,138,840,87,56,Gold).fontStyle = FontStyle.Bold;
            Label(card,"進入各章後，看到提示再按對應的鍵。\n隨時可按選單鍵，或用任一手點左上角暫停。",0,20,960,135,38,Paper);
            Action(card,"再練一次","再練一次",-213,-132,386,104,Restart);
            Action(card,"教學完成",destination < 0 ? "回主選單" : "進入第" + "一二三四"[destination] + "章",
                213,-132,386,104,()=>Finish(false),true);
            return;
        }

        int number = step <= Step.Aim ? (int)step : step <= Step.Put ? 4 : step <= Step.LeftY ? 5 : 6;
        string title, hint;
        switch (step)
        {
            case Step.Walk:
                title = vr ? "左搖桿　向前走" : "按住 W　向前走";
                hint = "往前移到金圈，身體留在原地就好。";
                MakeRing();
                var rail = Box(card,"步行距離",0,-129,674,19);
                Fill(rail,new Color(.26f,.36f,.31f));
                progress = Fill(Box(rail,"進度",0,0,674,19),Gold);
                progress.rectTransform.pivot = progress.rectTransform.anchorMax = progress.rectTransform.anchorMin = new Vector2(0,.5f);
                progress.rectTransform.anchoredPosition = Vector2.zero;
                progress.rectTransform.localScale = new Vector3(0,1,1);
                break;
            case Step.Turn:
                title = vr ? "右搖桿　轉身" : "向右方向鍵　轉身";
                hint = vr ? "向右撥一下，轉向木椅旁的族人。" : "按一下方向鍵，轉向右邊的族人。";
                neutral = false;
                Label(card,"向右轉  30°   〉",0,-125,760,83,44,Gold);
                break;
            case Step.Aim:
                title = vr ? "右手食指　選取" : "滑鼠左鍵　選取";
                hint = vr ? "用右手射線指向下方，再扣一下背面的扳機。" : "點選下方的木杯。";
                Action(card,"練習木杯","選取木杯",0,-127,426,106,SelectCup,true);
                break;
            case Step.Take:
            case Step.Put:
                bool holding = step == Step.Put;
                title = holding ? "右手 B　放回木杯" : "右手 A　拿起木杯";
                hint = holding ? "杯子在手上了，按上方的 B 放回。" : "按右手下方的 A 拿起木杯。";
                FaceKeys(false,holding);
                Cup(holding);
                break;
            case Step.LeftX:
            case Step.LeftY:
                bool upper = step == Step.LeftY;
                title = upper ? "左手 Y　點亮第二格" : "左手 X　點亮第一格";
                hint = upper ? "按一下上方的 Y，試試另一個按鍵。" : "先按左手下方的 X，練習選擇。";
                FaceKeys(true,upper);
                var unlit = new Color(.28f,.38f,.34f);
                Fill(Box(card,"指示燈",80,-119,74,74),upper ? Gold : unlit);
                secondLight = Fill(Box(card,"指示燈",179,-119,74,74),unlit);
                break;
            default:
                title = "想休息時，先暫停";
                hint = vr ? "用任一手點左上角，或按控制器選單鍵。" : "點左上角，或按 Esc 鍵。";
                Label(card,"暫停後再決定要繼續或離開",0,-118,925,89,39,Gold);
                break;
        }
        Action(card,"練習暫停","返回選章",-380,365,264,90,Pause,false,true);
        Label(card,"新手教學   " + number + " / 6",-329,157,309,78,35,Gold);
        Action(card,"略過教學","略過教學",342,155,247,85,()=>Finish(false));
        Label(card,title,0,63,950,89,55,Paper).fontStyle = FontStyle.Bold;
        detail = Label(card,hint,0,-17,977,77,39,Paper);
    }

    void FaceKeys(bool left,bool upper)
    {
        for (int i=0;i<2;i++)
        {
            bool active = (i==1)==upper;
            var pad = Box(card,"按鍵",-155 + (left?63:-63)*i,-163+79*i,70,70);
            Fill(pad,active ? Gold : new Color(.25f,.35f,.30f));
            Label(pad,(left?"XY":"AB")[i].ToString(),0,0,70,70,43,active?Pine:Paper).fontStyle = FontStyle.Bold;
        }
    }
    void Cup(bool holding)
    {
        var cup = Box(card,"木杯",136,holding?-99:-143,100,84);
        Fill(cup,new Color(.69f,.40f,.18f));
        Fill(Box(cup,"杯沿",0,37,112,13),Gold);
        Fill(Box(cup,"刻紋",0,-13,100,9),Paper);
        Fill(Box(card,"木桌",136,-194,247,12),Gold);
    }
    void SelectCup()
    {
        if (vr && canvas.GetComponent<ChapterVRMenuPointer>().ClickHand != XRNode.RightHand)
        {
            detail.text = "剛才用的是左手，換右手食指再試一次。";
            return;
        }
        Show(Step.Take);
    }
    void Pause()
    {
        interrupted = step;
        Show(Step.Resume);
    }
    void ContinuePractice() => Show(interrupted == Step.Menu ? Step.Done : interrupted);
    void Update()
    {
        if (!Active) return;
        if (!viewer || !rig || !canvas.worldCamera || canvas.worldCamera.transform != viewer) { Close(); return; }
        var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool focus = vr && OpenXRUtility.IsSessionFocused;
        hands.Read(focus,left,right);
        if (vr && !focus) return;
        var keys = Keyboard.current;
        bool menu = (left.TryGetFeatureValue(CommonUsages.menuButton,out bool l) && l) ||
                    (right.TryGetFeatureValue(CommonUsages.menuButton,out bool r) && r);
        bool toggle = menu && !menuHeld || keys?.escapeKey.wasPressedThisFrame == true;
        menuHeld = menu;
        if (Time.frameCount <= started) return;
        if (toggle && step != Step.Resume && step != Step.Done) { Pause(); return; }
        switch (step)
        {
            case Step.Walk:
                left.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 walk);
                float speed = keys?.wKey.isPressed == true ? 1 : Mathf.InverseLerp(.2f,1,walk.y);
                walked = Mathf.Min(1.05f,walked+speed*.72f*Mathf.Min(Time.unscaledDeltaTime,.05f));
                rig.position = origin + forward * walked;
                progress.rectTransform.localScale = new Vector3(walked/1.05f,1,1);
                if (walked >= 1.05f) Show(Step.Turn);
                break;
            case Step.Turn:
                right.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 turn);
                if (Mathf.Abs(turn.x)<.4f) neutral=true;
                if ((neutral && turn.x>.75f) || keys?.rightArrowKey.wasPressedThisFrame==true)
                {
                    rig.RotateAround(viewer.position,Vector3.up,30f);
                    Show(Step.Aim);
                }
                break;
            case Step.Take: if (hands.APressed || keys?.aKey.wasPressedThisFrame==true) Show(Step.Put); break;
            case Step.Put: if (hands.BPressed || keys?.bKey.wasPressedThisFrame==true) Show(Step.LeftX); break;
            case Step.LeftX: if (hands.XPressed || keys?.xKey.wasPressedThisFrame==true) Show(Step.LeftY); break;
            case Step.LeftY:
                if (litUntil > 0)
                {
                    if (Time.unscaledTime >= litUntil) Show(Step.Menu);
                }
                else if (hands.YPressed || keys?.yKey.wasPressedThisFrame==true)
                {
                    secondLight.color = Gold;
                    detail.text = "兩個燈都亮了！";
                    litUntil = Time.unscaledTime + .6f;
                }
                break;
            case Step.Resume:
                if (hands.XPressed || toggle || keys?.xKey.wasPressedThisFrame==true) ContinuePractice();
                else if (hands.APressed || keys?.aKey.wasPressedThisFrame==true) Finish(true);
                break;
        }
    }

    void Restart()
    {
        int target = destination;
        Close();
        Begin(target);
    }
    void Finish(bool returnToSelection)
    {
        if (!Active) return;
        PlayerPrefs.SetInt(Seen,1);
        PlayerPrefs.Save();
        Close();
        if (returnToSelection)
        {
            Chapter2LocalDialogue.ReleasePreload();
            MenuPresentationController.ShowPage(MenuPage.Chapters);
        }
        else if (destination>=0) MenuPresentationController.EnterChapter(destination);
    }
    void Close()
    {
        step = Step.Off;
        if (rig) rig.SetPositionAndRotation(origin,originalRotation);
        if (pages && pages.Current) pages.Current.gameObject.SetActive(true);
        if (board) { board.gameObject.SetActive(false); Destroy(board.gameObject); }
        if (ring) Destroy(ring);
        if (glow) { Destroy(glow); glow = null; }
    }
    void OnDestroy() { if (glow) Destroy(glow); }
}
