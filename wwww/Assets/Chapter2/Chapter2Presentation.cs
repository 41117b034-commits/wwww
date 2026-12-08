using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public sealed class Chapter2Presentation : MonoBehaviour
{
    public Font font;
    public Camera view;
    public Canvas canvas;
    public Text chapter, objective, speaker, subtitle, choiceTitle, choiceA, choiceB, hint, meterLabel, endText;
    public GameObject dialoguePanel, choicePanel, meterPanel, endingPanel;
    public Button buttonA, buttonB, continueButton;
    public RawImage videoImage;
    public Image fade, meter, cursor;
    public RectTransform safeZone;
    bool inVR, showingCouncilVote;
    RectTransform statusArea;
    Transform desktopParent;
    int desktopSibling;
    RenderMode desktopMode;
    Vector2 desktopMeterMin;
    CanvasScaler scaler;
    float desktopPixelsPerUnit;
    bool worldAnchored, readyToAnchor;
    const float PanelDistance = 2.7f;
    const float FilmDistance = 10f;
    const float FilmCanvasScale = .0055f; // The 1600 x 900 movie canvas stays 8.8 x 4.95 metres.
    bool filmViewActive, restoreFilmPointer;
    int previousMask, previousCanvasLayer, previousVideoLayer;
    CameraClearFlags previousClearFlags;
    Color previousBackground;
    UniversalAdditionalCameraData filmCameraData;
    bool previousShadows, previousPostProcessing;

    public void BeginFilmView()
    {
        if (filmViewActive) return;
        filmViewActive = true;
        var pointer = ChapterVRMenuPointer.For(canvas);
        restoreFilmPointer = pointer.enabled;
        pointer.enabled = false;
        if (inVR) PlaceVRCanvas(false);
        previousMask = view.cullingMask;
        previousClearFlags = view.clearFlags;
        previousBackground = view.backgroundColor;
        previousCanvasLayer = canvas.gameObject.layer;
        previousVideoLayer = videoImage.gameObject.layer;

        // The same canvas switches between screen space and stereo world space.
        int uiLayer = LayerMask.NameToLayer("UI");
        canvas.gameObject.layer = videoImage.gameObject.layer = uiLayer;
        view.cullingMask = 1 << uiLayer;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Color.black;
        if (view.TryGetComponent(out filmCameraData))
        {
            previousShadows = filmCameraData.renderShadows;
            previousPostProcessing = filmCameraData.renderPostProcessing;
            filmCameraData.renderShadows = false;
            filmCameraData.renderPostProcessing = false;
        }
    }

    public void EndFilmView()
    {
        if (!filmViewActive) return;
        filmViewActive = false;
        if (canvas && canvas.TryGetComponent<ChapterVRMenuPointer>(out var pointer))
            pointer.enabled = restoreFilmPointer;
        if (inVR) PlaceVRCanvas(false);
        if (view)
        {
            view.cullingMask = previousMask;
            view.clearFlags = previousClearFlags;
            view.backgroundColor = previousBackground;
        }
        if (canvas) canvas.gameObject.layer = previousCanvasLayer;
        if (videoImage) videoImage.gameObject.layer = previousVideoLayer;
        if (filmCameraData)
        {
            filmCameraData.renderShadows = previousShadows;
            filmCameraData.renderPostProcessing = previousPostProcessing;
        }
    }

    public RectTransform StatusArea
    {
        get
        {
            if (statusArea) return statusArea;
            statusArea = new GameObject("Chapter status", typeof(RectTransform)).GetComponent<RectTransform>();
            statusArea.SetParent(canvas.transform, false);
            statusArea.SetSiblingIndex(chapter.rectTransform.parent.GetSiblingIndex());
            statusArea.anchorMin = Vector2.zero;
            statusArea.anchorMax = Vector2.one;
            statusArea.offsetMin = statusArea.offsetMax = Vector2.zero;
            meterPanel.transform.SetParent(statusArea, false);
            return statusArea;
        }
    }
    Text locationCaption;
    CanvasGroup locationCaptionGroup;
    void Awake()
    {
        if (chapter) chapter.transform.parent.gameObject.SetActive(false);
        GameDialogueOverlay.Ensure(canvas ? canvas : GetComponent<Canvas>());
        GameViewFade.Attach(fade);
    }
    public void ShowLocationCaption(string text, float alpha = 1)
    {
        if (!locationCaption)
        {
            var background=Panel(canvas.transform,"夜景地點介紹",new Vector2(.08f,.035f),new Vector2(.92f,.19f),new Color(0,0,0,.90f));
            locationCaptionGroup=background.gameObject.AddComponent<CanvasGroup>();
            locationCaptionGroup.blocksRaycasts=false;locationCaptionGroup.interactable=false;
            locationCaption=Label(background,"",34,new Vector2(.04f,.12f),new Vector2(.96f,.88f),
                Color.white,TextAnchor.MiddleLeft);
            background.SetSiblingIndex(fade.transform.GetSiblingIndex());
        }
        locationCaption.text=text;
        locationCaptionGroup.alpha=Mathf.Clamp01(alpha);
        locationCaptionGroup.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }
    public void ConfigureVR(bool value, bool conversationOpen = false, bool trackedPose = true, Transform choppingTree = null)
    {
        readyToAnchor = trackedPose;
        Transform meterTarget = meterPanel.activeSelf ? choppingTree : null;
        bool anchor = readyToAnchor && !filmViewActive && (choicePanel.activeSelf || conversationOpen || meterTarget);
        if (value == inVR)
        {
            if (inVR && worldAnchored != anchor) PlaceVRCanvas(anchor, meterTarget);
            return;
        }
        inVR = value;
        var r = (RectTransform)canvas.transform;
        var status = StatusArea;
        var progress = (RectTransform)meterPanel.transform;
        if(value)
        {
            desktopParent = r.parent;
            desktopSibling = r.GetSiblingIndex();
            desktopMode = canvas.renderMode;
            scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler)
            {
                desktopPixelsPerUnit = scaler.dynamicPixelsPerUnit;
                scaler.dynamicPixelsPerUnit = Mathf.Max(2f, desktopPixelsPerUnit);
            }
            canvas.renderMode=RenderMode.WorldSpace;
            canvas.worldCamera = view;
            ChapterVRMenuPointer.For(canvas);
            r.sizeDelta = new Vector2(1600, 900);
            PlaceVRCanvas(anchor, meterTarget);
            // Keep status text in the binocular centre without shrinking its glyphs or the film.
            status.anchorMin = new Vector2(.22f, .20f);
            status.anchorMax = new Vector2(.78f, .98f);
            desktopMeterMin = progress.anchorMin;
            progress.anchorMin = new Vector2(.65f, desktopMeterMin.y);
        }
        else
        {
            r.SetParent(desktopParent, false);
            r.SetSiblingIndex(desktopSibling);
            r.localScale = Vector3.one;
            if (scaler) scaler.dynamicPixelsPerUnit = desktopPixelsPerUnit;
            canvas.renderMode = desktopMode;
            canvas.worldCamera = view;
            status.anchorMin = Vector2.zero;
            status.anchorMax = Vector2.one;
            progress.anchorMin = desktopMeterMin;
        }
        status.offsetMin = status.offsetMax = Vector2.zero;
        if (showingCouncilVote) ShowCouncilVote();
    }
    void PlaceVRCanvas(bool anchor, Transform facing = null)
    {
        worldAnchored = anchor;
        var panel = canvas.transform;
        var eye = view.transform;
        if (anchor)
        {
            Vector3 forward = Vector3.ProjectOnPlane(facing ? facing.position - eye.position : eye.forward, Vector3.up);
            if (forward.sqrMagnitude < .001f)
                forward = Vector3.Cross(eye.right, Vector3.up);
            forward.Normalize();
            panel.SetParent(null, false);
            panel.SetPositionAndRotation(eye.position + forward * PanelDistance, Quaternion.LookRotation(forward, Vector3.up));
        }
        else
        {
            panel.SetParent(eye, false);
            panel.SetLocalPositionAndRotation(Vector3.forward * (filmViewActive ? FilmDistance : PanelDistance), Quaternion.identity);
        }
        panel.localScale = Vector3.one * (filmViewActive ? FilmCanvasScale : .0023f);
    }
    public void Line(string name, string text)
    {
        dialoguePanel.SetActive(!string.IsNullOrEmpty(text)); speaker.text=name; subtitle.text=text;
    }
    public void Choices(string title,string a,string b)
    {
        choiceTitle.text=title; choiceA.text=a; choiceB.text=b;
        choicePanel.SetActive(true);
        if (inVR && readyToAnchor && !worldAnchored) PlaceVRCanvas(true);
    }
    public void ShowCouncilVote()
    {
        showingCouncilVote = true;
        Choices("你願意跟隨莫那·魯道嗎？", inVR ? "按左手 X　拒絕起義" : "按鍵盤 X　拒絕起義",
            inVR ? "舉起右手　同意起義" : "舉手同意起義");
        buttonA.enabled = false;
        buttonB.enabled = !inVR;
    }
    public void HideChoices()
    {
        choicePanel.SetActive(false);
        if (!showingCouncilVote) return;
        showingCouncilVote = false;
        buttonA.enabled = buttonB.enabled = true;
    }
    public void SetMeter(float phase,int hits)
    {
        int progress=Mathf.Clamp(hits*20,0,100);
        meterLabel.text=inVR ? $"揮砍 {hits} / 5　{progress}%" : $"砍伐完成度 {progress}%     有效砍伐 {hits} / 5";
        meter.fillAmount=progress/100f;
        // This solid-color Image has no sprite, so Filled alone does not clip it.
        var bar=meter.rectTransform;
        bar.anchorMax=new Vector2(Mathf.Lerp(.06f,.94f,meter.fillAmount),bar.anchorMax.y);
        SetRhythmCursor(phase);
    }
    public bool InChopWindow(float phase) => phase >= safeZone.anchorMin.x && phase <= safeZone.anchorMax.x;
    public void SetRhythmCursor(float phase)
    {
        cursor.rectTransform.anchorMin=new Vector2(phase,0); cursor.rectTransform.anchorMax=new Vector2(phase,1);
    }
    public static Chapter2Presentation Build(Camera camera,Font font)
    {
        var go=new GameObject("Chapter2_HUD",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var ui=go.AddComponent<Chapter2Presentation>(); ui.font=font;ui.view=camera;ui.canvas=go.GetComponent<Canvas>();
        ui.canvas.renderMode=RenderMode.ScreenSpaceCamera;ui.canvas.worldCamera=camera;ui.canvas.planeDistance=0.5f;ui.canvas.sortingOrder=100;
        GameDialogueOverlay.Ensure(ui.canvas);
        var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=0.5f;
        var header=ui.Panel(go.transform,"Chapter heading",new Vector2(.025f,.84f),new Vector2(.42f,.975f),new Color(.025f,.045f,.04f,.85f));
        ui.chapter=ui.Label(header,"第二章  /  新規定與秘密會議",24,new Vector2(.045f,.54f),new Vector2(.96f,.96f),new Color(.83f,.73f,.5f));
        ui.objective=ui.Label(header,"",28,new Vector2(.045f,.03f),new Vector2(.96f,.58f),Color.white);
        header.gameObject.SetActive(false);
        ui.hint=ui.Label(go.transform,"",24,new Vector2(.04f,.24f),new Vector2(.96f,.30f),Color.white,TextAnchor.MiddleCenter);
        ui.dialoguePanel=ui.Panel(go.transform,"Subtitles",new Vector2(.1f,.055f),new Vector2(.9f,.23f),new Color(.018f,.027f,.024f,.92f)).gameObject;
        ui.speaker=ui.Label(ui.dialoguePanel.transform,"",24,new Vector2(.035f,.64f),new Vector2(.965f,.96f),new Color(.89f,.76f,.48f));
        ui.subtitle=ui.Label(ui.dialoguePanel.transform,"",30,new Vector2(.035f,.07f),new Vector2(.965f,.68f),Color.white);
        ui.choicePanel=ui.Panel(go.transform,"Decision",new Vector2(.16f,.32f),new Vector2(.84f,.64f),new Color(.025f,.04f,.035f,.95f)).gameObject;
        ui.choiceTitle=ui.Label(ui.choicePanel.transform,"",31,new Vector2(.05f,.66f),new Vector2(.95f,.95f),Color.white,TextAnchor.MiddleCenter);
        ui.buttonA=ui.MakeButton(ui.choicePanel.transform,new Vector2(.045f,.13f),new Vector2(.48f,.58f),out ui.choiceA);
        ui.buttonB=ui.MakeButton(ui.choicePanel.transform,new Vector2(.52f,.13f),new Vector2(.955f,.58f),out ui.choiceB);
        ui.meterPanel=ui.Panel(go.transform,"Chopping progress",new Vector2(.25f,.34f),new Vector2(.75f,.48f),new Color(.02f,.04f,.03f,.9f)).gameObject;
        ui.meterLabel=ui.Label(ui.meterPanel.transform,"",25,new Vector2(.04f,.54f),new Vector2(.96f,.94f),Color.white,TextAnchor.MiddleCenter);
        var track=ui.Panel(ui.meterPanel.transform,"Rhythm",new Vector2(.06f,.2f),new Vector2(.94f,.43f),new Color(.25f,.25f,.22f,1));
        ui.safeZone=ui.Panel(track,"Safe band",new Vector2(.32f,0),new Vector2(.68f,1),new Color(.58f,.74f,.36f,1));
        ui.cursor=ui.Panel(track,"Timing cursor",new Vector2(0,0),new Vector2(0,1),Color.white).GetComponent<Image>(); ui.cursor.rectTransform.sizeDelta=new Vector2(5,8);
        ui.meter=ui.Panel(ui.meterPanel.transform,"Completed cuts",new Vector2(.06f,.07f),new Vector2(.94f,.12f),new Color(.87f,.72f,.42f)).GetComponent<Image>();ui.meter.type=Image.Type.Filled;ui.meter.fillMethod=Image.FillMethod.Horizontal;
        var videoPanel=ui.Panel(go.transform,"Video",Vector2.zero,Vector2.one,Color.black).gameObject;Object.DestroyImmediate(videoPanel.GetComponent<Image>());
        ui.videoImage=videoPanel.AddComponent<RawImage>();ui.videoImage.color=Color.white;ui.videoImage.raycastTarget=false;
        ui.fade=ui.Panel(go.transform,"Fade",Vector2.zero,Vector2.one,new Color(0,0,0,0)).GetComponent<Image>();ui.fade.raycastTarget=false;
        GameViewFade.Attach(ui.fade);
        ui.endingPanel=ui.Panel(go.transform,"Chapter complete",Vector2.zero,Vector2.one,Color.black).gameObject;
        ui.endText=ui.Label(ui.endingPanel.transform,"決戰的時刻，將至。",46,new Vector2(.1f,.4f),new Vector2(.9f,.6f),new Color(.93f,.84f,.65f),TextAnchor.MiddleCenter);
        Text buttonText;ui.continueButton=ui.MakeButton(ui.endingPanel.transform,new Vector2(.36f,.18f),new Vector2(.64f,.28f),out buttonText);buttonText.text="返回章節選單";
        ui.dialoguePanel.SetActive(false);ui.choicePanel.SetActive(false);ui.meterPanel.SetActive(false);ui.videoImage.gameObject.SetActive(false);ui.endingPanel.SetActive(false);
        return ui;
    }
    RectTransform Panel(Transform parent,string name,Vector2 min,Vector2 max,Color color)
    {
        var g=new GameObject(name,typeof(RectTransform),typeof(Image));var r=g.GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;
        g.GetComponent<Image>().color=color;g.GetComponent<Image>().raycastTarget=false;return r;
    }
    Text Label(Transform parent,string value,int size,Vector2 min,Vector2 max,Color color,TextAnchor align=TextAnchor.MiddleLeft)
    {
        var g=new GameObject("Text",typeof(RectTransform),typeof(Text));var r=g.GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;
        var t=g.GetComponent<Text>();t.font=font;t.text=value;t.fontSize=size;t.color=color;t.alignment=align;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;return t;
    }
    Button MakeButton(Transform parent,Vector2 min,Vector2 max,out Text text)
    {
        var r=Panel(parent,"Choice",min,max,new Color(.19f,.25f,.2f,1));r.GetComponent<Image>().raycastTarget=true;
        var b=r.gameObject.AddComponent<Button>();var colors=b.colors;colors.highlightedColor=new Color(1,.88f,.62f);colors.selectedColor=colors.highlightedColor;b.colors=colors;
        text=Label(r,"",28,new Vector2(.05f,.05f),new Vector2(.95f,.95f),Color.white,TextAnchor.MiddleCenter);return b;
    }
}
