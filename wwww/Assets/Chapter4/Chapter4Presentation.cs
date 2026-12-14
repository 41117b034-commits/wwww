using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public sealed class Chapter4Presentation : MonoBehaviour
{
    public Canvas canvas;
    public Text objective;
    public Text controls;
    public GameObject menuPanel;
    public Text menuTitle;
    public Text menuMessage;
    public Text continueLabel;
    public Button continueButton;
    public Button menuButton;
    public GameObject speechPanel;
    public Text speakerName, speechText, carryover, partyStatus, interaction, navigation;
    public Button signalButton;
    public Text gasStatus;
    public Image gasVeil;
    public Button contactButton;
    public Text contactText;
    public GameObject endingPanel;
    public Text endingKicker, endingTitle, endingBody, endingFooter;
    Chapter4EpilogueFilm endingFilm;
    public Text retreatWarning;
    public Text impactTarget;
    public Text rifleStatus;
    RectTransform navigationPlate, healthPlate, healthFill;
    Text healthText, healthNote;
    AudioSource heartbeat;
    Chapter4Crosshair desktopCrosshair;
    Canvas aimCanvas;
    internal Transform AimMarker => aimCanvas ? aimCanvas.transform : null;
    string lastObjective;
    int displayedHealth = -1, displayedReserve = -1;
    AmmoDisplay displayedAmmo;
    bool ammoWasVR;
    static readonly Color PlateColor = new Color(.045f, .065f, .055f, .94f);
    static readonly Color KeyColor = new Color(1f, .81f, .40f);

    bool vr;
    Camera filmCamera;
    int gameplayMask;
    CameraClearFlags gameplayClear;
    Color gameplayBackground;
    UniversalAdditionalCameraData filmCameraData;
    bool gameplayPostProcessing;
    readonly List<(GameObject item, int layer)> filmLayers = new List<(GameObject, int)>();
    bool contactStyleConfigured;
    Transform desktopParent;
    Vector2 desktopAnchorMin, desktopAnchorMax, desktopPivot, desktopSize;
    Vector3 desktopPosition, desktopScale;
    Quaternion desktopRotation;
    RenderMode desktopMode;
    GraphicRaycaster raycaster;
    readonly List<RaycastResult> gazeHits = new List<RaycastResult>();

    void Awake()
    {
        if (objective) objective.transform.parent.gameObject.SetActive(false);
    }
    Chapter4RetreatAction activeFork;
    RectTransform forkOptions;

    public void SetObjective(string text, bool showActionHint = false, Chapter4RetreatAction fork = null)
    {
        if (objective) objective.text = text;
        if (!navigation) return;
        if (showActionHint && lastObjective != text)
        {
            lastObjective = text;
            navigation.text = HighlightKeys(text);
            if (navigationPlate)
            {
                float canvasWidth = ((RectTransform)canvas.transform).rect.width;
                float halfWidth = Mathf.Min(.35f, Mathf.Max(340f, navigation.preferredWidth + 84f) / (2 * Mathf.Max(1f, canvasWidth)));
                Place(navigationPlate, .5f - halfWidth, .235f, .5f + halfWidth, .325f);
            }
        }
        if (activeFork != fork)
        {
            activeFork = fork;
            if (fork != null && !forkOptions)
            {
                forkOptions = new GameObject("岔路選擇", typeof(RectTransform)).GetComponent<RectTransform>();
                forkOptions.SetParent(navigationPlate, false);
                Place(forkOptions, .02f, .06f, .98f, .94f);
                AddForkButton("左手 X　走左路", .01f, .49f, Chapter4RetreatAction.RouteChoice.Sheltered);
                AddForkButton("右手 A　走右路", .51f, .99f, Chapter4RetreatAction.RouteChoice.Exposed);
            }
            if (forkOptions) SetVisible(forkOptions, fork != null);
        }
        SetVisible(navigation.transform, showActionHint && fork == null);
        if (navigationPlate) SetVisible(navigationPlate, showActionHint && !menuPanel.activeSelf);
    }

    void AddForkButton(string title, float left, float right, Chapter4RetreatAction.RouteChoice route)
    {
        var button = CreateButton(forkOptions, title, objective.font, new Vector2(left, 0f), new Vector2(right, 1f), out var label);
        StyleActionHint(label);
        button.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        button.onClick.AddListener(() => activeFork?.ChooseFork(route));
        ChapterVRMenuPointer.For(canvas).RegisterContextButton(button);
    }

    public void EnsureCombatUI()
    {
        if (healthPlate) return;
        var panel = HintPlate("彈藥提示", .665f, .775f, .935f, .865f);
        if (!rifleStatus) rifleStatus = Label(panel, "", objective.font, 32, Vector2.zero, Vector2.one);
        rifleStatus.transform.SetParent(panel, false);
        Place(rifleStatus.transform, .04f, .04f, .96f, .96f);
        StyleActionHint(rifleStatus);
        SetVisible(panel, false);

        healthPlate = HintPlate("玩家生命", .065f, .775f, .275f, .865f);
        healthText = Label(healthPlate, "", objective.font, 30, new Vector2(.08f,.32f), new Vector2(.94f,.95f));
        healthText.fontStyle = FontStyle.Bold;
        healthText.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        var track = Panel(healthPlate, "生命條底色", new Vector2(.08f,.15f), new Vector2(.92f,.31f), new Color(.32f,.33f,.30f), false);
        track.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        healthFill = Panel(track, "剩餘生命", Vector2.zero, Vector2.one, Color.white, false);
        healthFill.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        var note = Panel(healthPlate, "生命變化", new Vector2(0,-.85f), new Vector2(1,-.055f), PlateColor, false);
        healthNote = Label(note, "", objective.font, 28, new Vector2(.06f,0), new Vector2(.96f,1));
        healthNote.alignment = TextAnchor.MiddleCenter;
        KeepReadable(note.gameObject);
        SetHealth(1, true);
        desktopCrosshair = Chapter4Crosshair.Create(canvas.transform);
        menuPanel.transform.SetAsLastSibling();
    }
    void Heartbeat(bool active)
    {
        if (!active)
        {
            if (heartbeat && heartbeat.isPlaying) heartbeat.Stop();
            return;
        }
        if (!heartbeat)
        {
            var emitter = new GameObject("微弱心跳");
            emitter.transform.SetParent(transform,false);
            heartbeat = emitter.AddComponent<AudioSource>();
            heartbeat.playOnAwake = false;
            heartbeat.spatialBlend = 0;
            heartbeat.loop = true;
            const int rate = 24000;
            var sound = new float[rate * 4 / 5];
            for (int i=0; i<sound.Length; ++i)
            {
                float t=i/(float)rate;
                sound[i]=Pulse(t,76) + .65f * Pulse(t-.17f,92);
            }
            heartbeat.clip=AudioClip.Create("心跳",sound.Length,1,rate,false);
            heartbeat.clip.SetData(sound,0);
        }
        heartbeat.volume = .095f;
        if (!heartbeat.isPlaying) heartbeat.Play();
    }
    static float Pulse(float time, float hz)
    {
        if (time < 0 || time > .16f) return 0;
        return Mathf.Sin(2*Mathf.PI*hz*time) * Mathf.Sin(Mathf.PI*time/.16f) * Mathf.Exp(-19*time);
    }

    public void SetHealth(float fraction, bool visible, string detail=null)
    {
        if (!healthPlate) return;
        SetVisible(healthPlate, visible);
        int percent = Mathf.CeilToInt(Mathf.Clamp01(fraction) * 100);
        Heartbeat(visible && percent > 0 && percent <= 25);
        bool recovering = detail == "生命恢復中";
        SetVisible(healthNote.transform.parent, visible && !string.IsNullOrEmpty(detail) && percent > 0 && percent < 100);
        if (healthNote.text != detail) healthNote.text = detail ?? "";
        healthNote.color = recovering ? new Color(.60f,1,.77f) : percent <= 25 ? new Color(1,.56f,.40f) : KeyColor;
        if (percent == displayedHealth) return;
        displayedHealth = percent;
        healthText.text = "生命　" + percent + " / 100";
        healthFill.anchorMax = new Vector2(percent / 100f, 1);
        healthFill.GetComponent<Image>().color = percent <= 25 ? new Color(1f,.40f,.32f) :
            percent <= 50 ? KeyColor : new Color(.48f,.88f,.64f);
    }
    enum AmmoDisplay { Hidden, Reloading, Reload, Empty, Supply, Shoot, Aiming, Knife }
    public void SetCombatStatus(Chapter4Rifle gun, bool visible, bool nearSupply)
    {
        if (!rifleStatus) return;
        var state = AmmoDisplay.Hidden;
        if (visible)
        {
            if (gun.UsesKnife) state = AmmoDisplay.Knife;
            else if (gun.Reloading) state = AmmoDisplay.Reloading;
            else if (!gun.Loaded && gun.Reserve > 0) state = AmmoDisplay.Reload;
            else if (nearSupply && gun.Reserve < 10) state = AmmoDisplay.Supply;
            else if (!gun.Loaded) state = AmmoDisplay.Empty;
            else state = gun.Aiming ? AmmoDisplay.Aiming : AmmoDisplay.Shoot;
        }
        if (state == displayedAmmo && gun.Reserve == displayedReserve && vr == ammoWasVR) return;
        displayedAmmo = state; displayedReserve = gun.Reserve; ammoWasVR = vr;
        SetVisible(rifleStatus.transform.parent, state != AmmoDisplay.Hidden);
        switch (state)
        {
            case AmmoDisplay.Knife: rifleStatus.text = vr ? "揮動右手　揮刀　B 蹲下" : HighlightKeys("滑鼠左鍵　揮刀"); break;
            case AmmoDisplay.Reloading: rifleStatus.text = "換彈中　備彈 " + gun.Reserve; break;
            case AmmoDisplay.Reload: rifleStatus.text = HighlightKeys(vr ? "左手 X　換彈" : "R　換彈"); break;
            case AmmoDisplay.Supply: rifleStatus.text = HighlightKeys(vr ? "左手 X　補充備彈" : "E　補充備彈"); break;
            case AmmoDisplay.Empty: rifleStatus.text = "備彈用盡"; break;
            case AmmoDisplay.Shoot:
            case AmmoDisplay.Aiming:
                rifleStatus.text = HighlightKeys(vr ? "右扳機開鏡　A 射擊　B 蹲下" : "左鍵瞄準　右鍵射擊");
                if (state == AmmoDisplay.Aiming) rifleStatus.text += "　備彈 " + gun.Reserve;
                break;
        }
    }

    public void SetAim(Chapter4RearGuard combat, Ray ray, bool visible)
    {
        if (!desktopCrosshair) return;
        var player = combat.Chapter.player;
        SetVisible(desktopCrosshair.transform, visible && !player.IsVR);
        if (!visible || !player.IsVR)
        {
            if (aimCanvas) SetVisible(aimCanvas.transform, false);
            return;
        }
        if (!aimCanvas)
        {
            aimCanvas = new GameObject("右手瞄準點", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            aimCanvas.transform.SetParent(combat.transform, false);
            aimCanvas.gameObject.layer = canvas.gameObject.layer;
            aimCanvas.renderMode = RenderMode.WorldSpace;
            aimCanvas.worldCamera = player.view;
            ((RectTransform)aimCanvas.transform).sizeDelta = new Vector2(40, 40);
            Chapter4Crosshair.Create(aimCanvas.transform);
        }
        var eye = player.view.transform;
        Vector3 point = combat.TryGetAimHit(ray, out var hit) ? hit.point : ray.GetPoint(Chapter4RearGuard.AimRange);
        Vector3 toPoint = point - eye.position;
        bool inFront = Vector3.Dot(toPoint, eye.forward) > player.view.nearClipPlane + .015f;
        SetVisible(aimCanvas.transform, inFront);
        if (!inFront) return;
        float distance = toPoint.magnitude;
        // Put the mark just in front of the surface at its stereo depth. Scale it by
        // distance to keep the gap and the four arms legible in both eyes.
        aimCanvas.transform.SetPositionAndRotation(point - toPoint * .002f, eye.rotation);
        aimCanvas.transform.localScale = Vector3.one * (.00082f * distance);
    }

    public void EnsureEndingUI()
    {
        if (endingPanel) return;
        contactButton = CreateButton(canvas.transform, "聯絡歐冰", objective.font, new Vector2(.52f, .72f), new Vector2(.975f, .825f), out contactText);
        ChapterVRMenuPointer.For(canvas).RegisterContextButton(contactButton);
        contactText.fontSize = 23;
        var backdrop = Panel(canvas.transform, "個人結局與共同史實後記", Vector2.zero, Vector2.one, new Color(.025f, .037f, .03f, .98f), true);
        endingPanel = backdrop.gameObject;
        var card = Panel(backdrop, "章末文字", new Vector2(.13f, .15f), new Vector2(.87f, .86f), new Color(.055f, .075f, .06f, 1), true);
        endingTitle = Label(card, "", objective.font, 38, new Vector2(.065f, .72f), new Vector2(.935f, .88f));
        endingTitle.color = new Color(.95f, .83f, .62f);
        endingBody = Label(card, "", objective.font, 29, new Vector2(.065f, .16f), new Vector2(.935f, .71f));
        endingBody.alignment = TextAnchor.UpperLeft;
        endingBody.lineSpacing = 1.15f;
        endingFooter = Label(card, "", objective.font, 19, new Vector2(.065f, .025f), new Vector2(.935f, .14f));
        endingFooter.color = new Color(.75f, .78f, .72f);
        SetContactStatus("", false);
        endingPanel.SetActive(false);
        menuPanel.transform.SetAsLastSibling();
    }

    public void SetContactStatus(string prompt, bool ready)
    {
        if (!contactButton) return;
        if (!contactStyleConfigured)
        {
            contactButton.transform.SetParent(canvas.transform, false);
            Place(contactButton.transform, .33f, .345f, .67f, .435f);
            var background = contactButton.GetComponent<Image>();
            background.color = PlateColor;
            background.gameObject.AddComponent<GameDialogueOverlayGraphic>();
            StyleActionHint(contactText);
            contactButton.targetGraphic = background;
            contactText.gameObject.SetActive(true);
            contactStyleConfigured = true;
        }
        contactButton.gameObject.SetActive(ready);
        contactButton.interactable=ready;
        contactButton.targetGraphic.raycastTarget=ready;
        if (ready) contactText.text = prompt;
    }

    public void ShowEnding(Chapter4SceneController chapter, string title, string body, string footer = null)
    {
        if (navigationPlate) SetVisible(navigationPlate, false);
        if (contactButton) SetVisible(contactButton.transform, false);
        PrepareEndingFilm(chapter);
        endingPanel.SetActive(true);
        endingFilm.Show(chapter.ending.CurrentStage);
        endingTitle.text=title; endingBody.text=body;
        endingFooter.text=footer ?? "";
        endingFooter.gameObject.SetActive(!string.IsNullOrEmpty(footer));
        if (vr) UpdateFilmView();
    }

    public bool ExitFilmReady => endingFilm && endingFilm.ExitFilmReady;
    public bool ExitFilmFinished => endingFilm && endingFilm.ExitFilmFinished;

    public void PrepareEndingFilm(Chapter4SceneController chapter)
    {
        if (!endingFilm && endingPanel)
        {
            endingPanel.GetComponent<Image>().color = new Color(.16f,.17f,.15f);
            var card = (RectTransform)endingBody.transform.parent;
            card.GetComponent<Image>().color = Color.clear;
            Place(card,0,0,1,1);
            if (endingKicker) endingKicker.gameObject.SetActive(false);
            Place(endingTitle.transform,.075f,.71f,.93f,.85f);
            Place(endingBody.transform,.078f,.215f,.83f,.68f);
            Place(endingFooter.transform,.078f,.075f,.96f,.185f);
            endingBody.lineSpacing = 1.18f;
            endingBody.resizeTextForBestFit = false;
            endingBody.fontSize = 30;
            endingBody.fontStyle = FontStyle.Normal;
            endingBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            foreach (var text in new[] { endingTitle, endingBody, endingFooter })
            {
                var shadow=text.gameObject.AddComponent<Shadow>();
                shadow.effectColor=new Color(0,0,0,.62f);
                shadow.effectDistance=new Vector2(1,-1);
            }
            endingFilm=endingPanel.AddComponent<Chapter4EpilogueFilm>();
            endingFilm.Initialize(chapter);
        }
    }

    public void EnsureGasUI()
    {
        if (!gasVeil)
        {
            var veil=Panel(canvas.transform,"毒氣影響",Vector2.zero,Vector2.one,Color.clear,false);
            gasVeil=veil.GetComponent<Image>();
            veil.SetAsFirstSibling();
        }
        gasVeil.raycastTarget = false;
        // Same full-view geometry as the chapter fade, including head turns in a paused menu.
        GameViewFade.Attach(gasVeil);
        KeepReadable(menuPanel);
    }

    // Keep text and its backing together above the fog and passing companions.
    static void KeepReadable(GameObject panel)
    {
        foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
            if (!graphic.TryGetComponent<GameDialogueOverlayGraphic>(out _))
                graphic.gameObject.AddComponent<GameDialogueOverlayGraphic>();
    }

    public void SetGasVeil(float exposure,float collapse,float mist=0)
    {
        if (!gasVeil) return;
        Color tint = Color.Lerp(new Color(.16f,.19f,.13f),new Color(.58f,.59f,.51f),mist);
        tint.a=Mathf.Max(exposure*.20f,collapse*.82f,mist*.18f);
        gasVeil.color=tint;
    }

    // Saved scenes may still contain panels from the desktop prototype.
    public void EnsureRetreatUI()
    {
        if (controls) controls.transform.parent.gameObject.SetActive(false);
        if (carryover) carryover.transform.parent.gameObject.SetActive(false);
        if (gasStatus) gasStatus.transform.parent.gameObject.SetActive(false);
        if (!navigation) navigation = Label(canvas.transform, "", objective.font, 24, Vector2.zero, Vector2.one);
        if (!navigationPlate) navigationPlate = HintPlate("操作按鍵", .225f, .235f, .775f, .325f);
        navigation.transform.SetParent(navigationPlate, false);
        Place(navigation.transform, .035f, .03f, .965f, .97f);
        StyleActionHint(navigation);
        navigation.gameObject.SetActive(false);
        SetVisible(navigationPlate, false);
        if (signalButton) signalButton.gameObject.SetActive(false);
        if (retreatWarning) retreatWarning.transform.parent.gameObject.SetActive(false);
        if (impactTarget) impactTarget.transform.parent.gameObject.SetActive(false);
        Place(speechPanel.transform,.16f,.075f,.84f,.21f);
        KeepReadable(speechPanel);
        speechPanel.GetComponent<Image>().color=new Color(.035f,.047f,.04f,.78f);
        speakerName.fontSize=20; speechText.fontSize=25;
    }

    static void StyleActionHint(Text label)
    {
        label.alignment = TextAnchor.MiddleCenter;
        label.fontSize = 36;
        label.fontStyle = FontStyle.Bold;
        label.supportRichText = true;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 27;
        label.resizeTextMaxSize = 36;
        label.raycastTarget = false;
        if (!label.TryGetComponent<Outline>(out var outline)) outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0, 0, 0, .9f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        if (!label.GetComponent<GameDialogueOverlayGraphic>()) label.gameObject.AddComponent<GameDialogueOverlayGraphic>();
    }

    static string HighlightKeys(string hint)
    {
        const string open = "<color=#FFD474>";
        if (hint.Contains("左手") && hint.Contains("右手"))
            return hint.Replace("左手 X", open + "左手 X</color>").Replace("右手 A", open + "右手 A</color>").Replace("右手 B", open + "右手 B</color>");
        int split = hint.IndexOf('　');
        return split > 0 ? open + hint.Substring(0, split) + "</color>" + hint.Substring(split) : hint;
    }

    RectTransform HintPlate(string title, float left, float bottom, float right, float top)
    {
        var plate = Panel(canvas.transform, title, new Vector2(left, bottom), new Vector2(right, top), PlateColor, false);
        plate.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        var stripe = Panel(plate, "提示色條", Vector2.zero, new Vector2(0, 1), KeyColor, false);
        stripe.offsetMax = new Vector2(5, 0);
        stripe.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        return plate;
    }

    static void SetVisible(Transform item, bool visible)
    {
        if (item.gameObject.activeSelf != visible) item.gameObject.SetActive(visible);
    }

    static void Place(Transform item, float left, float bottom, float right, float top)
    {
        var rect = (RectTransform)item;
        rect.anchorMin = new Vector2(left, bottom); rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    public void EnsureStoryUI()
    {
        if (speechPanel) return;
        Font font = objective.font;
        var speech = Panel(canvas.transform, "撤離對話", new Vector2(.16f, .17f), new Vector2(.84f, .35f), new Color(.035f, .047f, .04f, .94f), false);
        speechPanel = speech.gameObject;
        speakerName = Label(speech, "", font, 24, new Vector2(.035f, .69f), new Vector2(.965f, .96f));
        speakerName.color = new Color(.94f, .83f, .62f);
        speechText = Label(speech, "", font, 28, new Vector2(.035f, .08f), new Vector2(.965f, .70f));
        menuPanel.transform.SetAsLastSibling();
        speechPanel.SetActive(false);
    }

    public void ShowSpeech(string name, string text)
    {
        speakerName.text = name; speechText.text = text; speechPanel.SetActive(true);
    }
    public void HideSpeech() { if (speechPanel) speechPanel.SetActive(false); }
    Image fadeImage;
    public float FadeAmount => fadeImage ? fadeImage.color.a : 0;

    public void SetFade(float amount)
    {
        if (!fadeImage && amount <= 0) return;
        if (!fadeImage)
        {
            fadeImage = Panel(canvas.transform, "黑幕", Vector2.zero, Vector2.one, Color.clear, false).GetComponent<Image>();
            fadeImage.gameObject.layer = canvas.gameObject.layer;
            GameViewFade.Attach(fadeImage);
        }
        fadeImage.transform.SetAsLastSibling();
        fadeImage.color = new Color(0, 0, 0, Mathf.Clamp01(amount));
        bool visible = amount > 0 && (!menuPanel || !menuPanel.activeSelf);
        fadeImage.gameObject.SetActive(visible);
    }

    int menuOpenedFrame;
    public void ShowMenu(string title, string message, string continueText)
    {
        menuTitle.text = title;
        menuMessage.text = message;
        menuOpenedFrame = Time.frameCount;
        var left = (RectTransform)continueButton.transform;
        left.anchorMin = new Vector2(.055f, .10f); left.anchorMax = new Vector2(.48f, .35f);
        var right = (RectTransform)menuButton.transform;
        right.anchorMin = new Vector2(.52f, .10f); right.anchorMax = new Vector2(.945f, .35f);
        continueLabel.text = vr ? "左手 X　" + continueText : continueText;
        menuButton.GetComponentInChildren<Text>().text = vr ? "右手 A　返回章節選單" : "返回章節選單";
        menuPanel.SetActive(true);
        if (navigationPlate) SetVisible(navigationPlate, false);
        if (contactButton) SetVisible(contactButton.transform, false);
        if (fadeImage) fadeImage.gameObject.SetActive(false);
        if (vr) PlaceVRCanvas();
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
    }

    public void SetMenuMessage(string message) { if (menuMessage) menuMessage.text = message; }

    public void HideMenu()
    {
        if (menuPanel) menuPanel.SetActive(false);
        if (navigationPlate && navigation) SetVisible(navigationPlate, navigation.gameObject.activeSelf || activeFork != null);
        if (fadeImage) SetFade(FadeAmount);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }

    public void ConfigureVR(bool useVR)
    {
        if (vr == useVR || !canvas || !canvas.worldCamera) return;
        var rect = (RectTransform)canvas.transform;
        if (useVR)
        {
            desktopParent = rect.parent;
            desktopMode = canvas.renderMode;
            desktopAnchorMin = rect.anchorMin;
            desktopAnchorMax = rect.anchorMax;
            desktopPivot = rect.pivot;
            desktopSize = rect.sizeDelta;
            desktopPosition = rect.anchoredPosition3D;
            desktopRotation = rect.localRotation;
            desktopScale = rect.localScale;
            canvas.renderMode = RenderMode.WorldSpace;
            ChapterVRMenuPointer.For(canvas).RegisterContextButton(contactButton);
            rect.SetParent(null, false);
            rect.sizeDelta = new Vector2(1600, 900);
            rect.localScale = Vector3.one * .0017f;
            PlaceVRCanvas();
        }
        else
        {
            rect.SetParent(desktopParent, false);
            rect.anchorMin = desktopAnchorMin;
            rect.anchorMax = desktopAnchorMax;
            rect.pivot = desktopPivot;
            rect.sizeDelta = desktopSize;
            rect.anchoredPosition3D = desktopPosition;
            rect.localRotation = desktopRotation;
            rect.localScale = desktopScale;
            canvas.renderMode = desktopMode;
        }
        vr = useVR;
        UpdateFilmView();
        if (fadeImage) SetFade(FadeAmount);
    }

    void LateUpdate()
    {
        UpdateFilmView();
        if (vr && menuPanel && !menuPanel.activeSelf && (!endingPanel || !endingPanel.activeSelf)) PlaceVRCanvas();
    }

    void UpdateFilmView()
    {
        if (!vr || !endingPanel || !endingPanel.activeInHierarchy || !canvas || !canvas.worldCamera)
        {
            if (filmCamera) RestoreFilmView();
            return;
        }
        if (!filmCamera)
        {
            filmCamera = canvas.worldCamera;
            gameplayMask = filmCamera.cullingMask;
            gameplayClear = filmCamera.clearFlags;
            gameplayBackground = filmCamera.backgroundColor;
            int ui = LayerMask.NameToLayer("UI");
            foreach (var child in canvas.GetComponentsInChildren<Transform>(true))
            {
                var item = child.gameObject;
                if (item.layer == ui) continue;
                filmLayers.Add((item, item.layer));
                item.layer = ui;
            }
            filmCamera.cullingMask = 1 << ui;
            filmCamera.clearFlags = CameraClearFlags.SolidColor;
            filmCamera.backgroundColor = Color.black;
            if (filmCamera.TryGetComponent(out filmCameraData))
            {
                gameplayPostProcessing = filmCameraData.renderPostProcessing;
                filmCameraData.renderPostProcessing = false;
            }
        }
        // Playback stays in front of both eyes. The pause menu keeps a fixed position for pointing.
        if (!menuPanel.activeSelf && canvas.transform.parent != filmCamera.transform)
        {
            canvas.transform.SetParent(filmCamera.transform, true);
            canvas.transform.SetLocalPositionAndRotation(Vector3.forward * 2.3f, Quaternion.identity);
        }
    }

    void RestoreFilmView()
    {
        if (filmCamera)
        {
            filmCamera.cullingMask = gameplayMask;
            filmCamera.clearFlags = gameplayClear;
            filmCamera.backgroundColor = gameplayBackground;
        }
        if (filmCameraData) filmCameraData.renderPostProcessing = gameplayPostProcessing;
        foreach (var entry in filmLayers)
            if (entry.item) entry.item.layer = entry.layer;
        filmLayers.Clear();
        filmCamera = null;
        filmCameraData = null;
    }

    void OnDisable() => RestoreFilmView();
    void OnDestroy() { if (heartbeat && heartbeat.clip) Destroy(heartbeat.clip); }

    void PlaceVRCanvas()
    {
        if (!canvas || !canvas.worldCamera) return;
        Transform cameraTransform = canvas.worldCamera.transform;
        if (canvas.transform.parent == cameraTransform) canvas.transform.SetParent(null, true);
        canvas.transform.position = cameraTransform.position + cameraTransform.forward * 2.3f;
        canvas.transform.rotation = cameraTransform.rotation;
    }

    public void UpdateMenuInput(Chapter4Player player)
    {
        if (!menuPanel.activeInHierarchy || Time.frameCount == menuOpenedFrame) return;
        int index = player.ReadChoice();
        Button choice = index == 1 ? continueButton : index == 2 ? menuButton : null;
        if (choice && choice.isActiveAndEnabled && choice.IsInteractable()) choice.onClick.Invoke();
        else if (!ChapterVRMenuPointer.HasTrackedHand) UpdateGaze(player.SubmitPressed);
    }
    public void UpdateGaze(bool submit)
    {
        if (!vr || !menuPanel || !menuPanel.activeSelf || !EventSystem.current || !canvas.worldCamera ||
            !UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused) return;
        if (!raycaster) raycaster = canvas.GetComponent<GraphicRaycaster>();
        if (!raycaster) return;
        var pointer = new PointerEventData(EventSystem.current) { position = canvas.worldCamera.pixelRect.center };
        gazeHits.Clear();
        raycaster.Raycast(pointer, gazeHits);
        Button target = null;
        foreach (RaycastResult hit in gazeHits)
        {
            target = hit.gameObject.GetComponentInParent<Button>();
            if (target && target.IsInteractable()) break;
            target = null;
        }
        EventSystem.current.SetSelectedGameObject(target ? target.gameObject : null);
        if (submit && target) target.onClick.Invoke();
    }

    public static Chapter4Presentation Build(Camera camera, Font font)
    {
        var go = new GameObject("第四章介面", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var ui = go.AddComponent<Chapter4Presentation>();
        ui.canvas = go.GetComponent<Canvas>();
        ui.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        ui.canvas.worldCamera = camera;
        ui.canvas.sortingOrder = 100;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = .5f;
        var heading = Panel(go.transform, "章節目標", new Vector2(.025f, .835f), new Vector2(.48f, .97f), new Color(.035f, .047f, .04f, .86f), false);
        Label(heading, "第四章　日軍鎮壓與毒氣攻擊", font, 25, new Vector2(.035f, .56f), new Vector2(.97f, .96f)).color = new Color(.92f, .81f, .58f);
        ui.objective = Label(heading, "沿山路前往岩窟", font, 29, new Vector2(.035f, .08f), new Vector2(.97f, .53f));
        heading.gameObject.SetActive(false);
        var dim = Panel(go.transform, "選單遮罩", Vector2.zero, Vector2.one, new Color(0, 0, 0, .52f), true);
        ui.menuPanel = dim.gameObject;
        var panel = Panel(dim, "選單", new Vector2(.29f, .26f), new Vector2(.71f, .74f), new Color(.055f, .075f, .06f, .98f), true);
        ui.menuTitle = Label(panel, "暫停", font, 36, new Vector2(.08f, .77f), new Vector2(.92f, .95f));
        ui.menuTitle.alignment = TextAnchor.MiddleCenter;
        ui.menuTitle.color = new Color(.94f, .83f, .62f);
        ui.menuMessage = Label(panel, "沿山路前往岩窟。", font, 25, new Vector2(.08f, .51f), new Vector2(.92f, .75f));
        ui.menuMessage.alignment = TextAnchor.MiddleCenter;
        ui.continueButton = CreateButton(panel, "繼續", font, new Vector2(.16f, .29f), new Vector2(.84f, .46f), out ui.continueLabel);
        ui.menuButton = CreateButton(panel, "返回章節選單", font, new Vector2(.16f, .075f), new Vector2(.84f, .245f), out _);
        ui.menuPanel.SetActive(false);
        if (!Object.FindFirstObjectByType<EventSystem>())
        {
            var events = new GameObject("第四章介面事件", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
        return ui;
    }

    static RectTransform Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color, bool raycast)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var graphic = go.GetComponent<Image>();
        graphic.color = color;
        graphic.raycastTarget = raycast;
        return rect;
    }

    static Text Label(Transform parent, string value, Font font, int size, Vector2 min, Vector2 max)
    {
        var go = new GameObject("文字", typeof(RectTransform), typeof(Text));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var label = go.GetComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.text = value;
        label.color = new Color(.94f, .94f, .89f);
        label.alignment = TextAnchor.MiddleLeft;
        label.supportRichText = false;
        label.raycastTarget = false;
        return label;
    }

    static Button CreateButton(Transform parent, string title, Font font, Vector2 min, Vector2 max, out Text label)
    {
        var rect = Panel(parent, title, min, max, new Color(.26f, .33f, .25f, 1), true);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1.18f, 1.18f, 1.12f, 1);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.73f, .79f, .7f, 1);
        button.colors = colors;
        label = Label(rect, title, font, 27, Vector2.zero, Vector2.one);
        label.alignment = TextAnchor.MiddleCenter;
        return button;
    }
}
