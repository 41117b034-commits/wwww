using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using Keyboard=UnityEngine.InputSystem.Keyboard;

// A scene-owned overlay keeps its two rays independent of the story's world-anchored UI.
[DefaultExecutionOrder(-275)]
public sealed class ChapterExitMenu : MonoBehaviour
{
    const string Selection = "選擇章節ˊ";
    static ChapterExitMenu current;
    public static bool Paused => current && current.open;
    public static bool BlocksInput => current && (current.open || current.leaving || Time.frameCount <= current.released);
    public static float StoryTime => !current ? Time.unscaledTime :
        (current.open ? current.pausedAt : Time.unscaledTime) - current.lostTime;
    public static float StoryDelta => Paused ? 0 : Time.unscaledDeltaTime;
    public bool IsOpen => open;
    public Button Back {get; private set;}
    public Button Continue {get; private set;}
    public Button Confirm {get; private set;}
    Canvas board;
    RectTransform panel;
    GameObject overlay;
    Text question;
    ChapterVRMenuPointer pointer;
    Chapter1PlayerScale wedding;
    Chapter4SceneController fourth;
    readonly ChapterVRButtons buttons=new ChapterVRButtons();
    Camera eye;
    VideoPlayer film;
    bool open,leaving,previousMenu,vr,wasPaused,cursorVisible;
    float scale,pausedAt,lostTime,oldTimeScale;
    CursorLockMode cursorLock;
    int opened,released=-1;
    GameObject selection;

    internal static void Attach(Scene scene)
    {
        if(current && current.gameObject.scene==scene)return;
        if(scene.name!="第一章新版警察" && scene.name!="第二章" && scene.name!="第三章" && scene.name!="第四章")return;
        var obj=new GameObject("章節暫停與返回",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
        obj.layer=LayerMask.NameToLayer("UI");
        obj.AddComponent<ChapterExitMenu>();
    }
    void Awake()
    {
        current=this;
        board=GetComponent<Canvas>();board.sortingOrder=32000;
        panel=(RectTransform)transform;
        wedding=FindFirstObjectByType<Chapter1PlayerScale>();
        fourth=FindFirstObjectByType<Chapter4SceneController>();
        eye=Camera.main;
        Back=VillageUI.Action(panel,"返回選章","返回選章",-380,365,264,90,Open,false,true);
        var shade=VillageUI.Box(panel,"暫停背景",0,0,3200,2400);
        overlay=shade.gameObject;
        GameViewFade.Attach(VillageUI.Fill(shade,new Color(.012f,.045f,.039f,.66f),true));
        var card=VillageUI.Panel(shade,"確認返回",0,0,850,348);
        VillageUI.Label(card,"已暫停",0,102,730,78,56,VillageUI.Paper).fontStyle=FontStyle.Bold;
        question=VillageUI.Label(card,"要離開本章，回到章節選擇嗎？",0,25,780,64,35,VillageUI.Paper);
        Continue=VillageUI.Action(card,"繼續遊戲","X　繼續遊戲",-197,-79,366,99,Resume);
        Confirm=VillageUI.Action(card,"確認返回","A　返回選章",197,-79,366,99,Return,true);
        overlay.SetActive(false);
        pointer=ChapterVRMenuPointer.For(board);
        pointer.IsExitPointer=true;pointer.RegisterContextButton(Back);
        Configure(InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid);
    }
    void Configure(bool useVR)
    {
        vr=useVR;
        var scaler=GetComponent<CanvasScaler>();
        if(vr)
        {
            if(scaler)scaler.enabled=false;
            board.renderMode=RenderMode.WorldSpace;
            panel.sizeDelta=new Vector2(1600,1200);
            Back.GetComponent<RectTransform>().anchoredPosition=new Vector2(-380,365);
            panel.SetParent(null,false);
            Place();
        }
        else
        {
            board.renderMode=RenderMode.ScreenSpaceOverlay;
            if(!scaler)scaler=gameObject.AddComponent<CanvasScaler>();
            scaler.enabled=true;scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=0;
            var rect=(RectTransform)Back.transform;
            rect.anchorMin=rect.anchorMax=new Vector2(0,1);
            rect.anchoredPosition=new Vector2(163,-56);
            rect.localScale=Vector3.one*.76f;
        }
        if(vr)
        {
            var rect=(RectTransform)Back.transform;
            rect.anchorMin=rect.anchorMax=Vector2.one*.5f;
            rect.localScale=Vector3.one;
        }
    }
    void Place()
    {
        if(!eye || !eye.isActiveAndEnabled)
        {
            eye=Camera.main;
            if(!eye || !eye.isActiveAndEnabled)
                foreach(var camera in Camera.allCameras)
                    if(camera.isActiveAndEnabled && camera.cameraType==CameraType.Game && !camera.targetTexture){eye=camera;break;}
        }
        if(!eye)return;
        if(!wedding && gameObject.scene.name=="第一章新版警察")wedding=eye.GetComponentInParent<Chapter1PlayerScale>();
        board.worldCamera=eye;
        scale=wedding?Chapter1PlayerScale.UnitsPerMetre:1f;
        pointer.PlayerSpace=wedding;pointer.UnitsPerMetre=scale;
        panel.localScale=Vector3.one*(.0022f*scale);
        panel.SetPositionAndRotation(eye.transform.position+eye.transform.forward*(2.2f*scale),eye.transform.rotation);
    }
    void Update()
    {
        if(leaving)return;
        bool headset=InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
        if(headset!=vr)Configure(headset);
        if(vr&&!open)Place();
        bool available=!fourth || !fourth.IsPaused || open;
        bool show=!open && available;
        if(Back.gameObject.activeSelf!=show)Back.gameObject.SetActive(show);
        var left=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        var right=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool focused=vr && OpenXRUtility.IsSessionFocused;
        buttons.Read(focused,left,right,true);
        bool menu=focused && ((left.TryGetFeatureValue(CommonUsages.menuButton,out var l)&&l)||
            (right.TryGetFeatureValue(CommonUsages.menuButton,out var r)&&r));
        bool toggle=(menu&&!previousMenu)||Keyboard.current?.escapeKey.wasPressedThisFrame==true;
        previousMenu=menu;
        if(available&&toggle){if(open)Resume();else Open();}
        else if(open&&Time.frameCount>opened)
        {
            if(buttons.XPressed || Keyboard.current?.xKey.wasPressedThisFrame==true)Resume();
            else if(buttons.APressed || Keyboard.current?.aKey.wasPressedThisFrame==true)Return();
        }
        if(vr)pointer.UpdateExitRays();
    }
    void LateUpdate()
    {
        if(vr&&!open&&!leaving)Place();
    }
    public void Open()
    {
        if(open||leaving||Time.frameCount<=released||fourth&&fourth.IsPaused)return;
        opened=Time.frameCount;open=true;pausedAt=Time.unscaledTime;
        oldTimeScale=Time.timeScale;wasPaused=AudioListener.pause;
        cursorLock=Cursor.lockState;cursorVisible=Cursor.visible;
        if(EventSystem.current)
        {
            selection=EventSystem.current.currentSelectedGameObject;
            EventSystem.current.SetSelectedGameObject(null);
        }
        if(fourth)fourth.PauseForExit();
        else
        {
            foreach(var video in FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
                if(video.isPlaying){film=video;film.Pause();break;}
        }
        Time.timeScale=0;AudioListener.pause=true;
        Cursor.lockState=CursorLockMode.None;Cursor.visible=!vr;
        if(vr)Place();
        Back.gameObject.SetActive(false);
        overlay.SetActive(true);
    }
    void Restore()
    {
        if(!open)return;
        open=false;released=Time.frameCount+1;
        lostTime+=Time.unscaledTime-pausedAt;
        Time.timeScale=oldTimeScale;AudioListener.pause=wasPaused;
        Cursor.lockState=cursorLock;Cursor.visible=cursorVisible;
    }
    public void Resume()
    {
        if(!open||leaving||Time.frameCount==opened)return;
        Restore();
        if(fourth)fourth.Resume();
        if(film){film.Play();film=null;}
        overlay.SetActive(false);
        if(EventSystem.current && selection && selection.activeInHierarchy)EventSystem.current.SetSelectedGameObject(selection);
        Back.gameObject.SetActive(true);
        if(vr)Place();
    }
    public void Return()
    {
        if(!open||leaving||Time.frameCount==opened)return;
        if(!Application.CanStreamedLevelBeLoaded(Selection)){question.text="暫時無法開啟選章，請先繼續遊戲。";return;}
        leaving=true;
        Continue.interactable=Confirm.interactable=false;
        // Keep the story frozen until unload, even if loading requires several frames.
        SceneManager.LoadScene(Selection,LoadSceneMode.Single);
    }
    void OnDisable()
    {
        Restore();
        if(leaving){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        if(current==this)current=null;
    }
}
