using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

public sealed partial class Chapter2Controller : MonoBehaviour
{
    public enum Stage { Intro, Follow, TreeChoice, Chopping, Consequence, Meeting, Vote, Ending, Complete }
    [Header("Scene references")]
    public Chapter2Player player;
    [Header("第二章音樂、歷史旁白與角色配音")]
    public Chapter2AudioManager chapterAudio;
    [Tooltip("片頭影片結束後，播放原本四句背景字幕與旁白；影片已有旁白時可關閉。")]
    public bool narrateAfterOpeningFilm = true;
    public Chapter2Presentation ui;
    public Transform sacredTree, treeApproach, meetingSpawn, campfire;
    public GameObject fallenStump, axe, dayGroup, nightGroup;
    public Chapter2Actor[] workers, leaders, conservatives;
    public Chapter2Actor officer, mona;
    public Chapter2Actor tado, bawan, watan;
    public Light sun, fireLight;
    public AudioSource ambience, effects, fireAudio;
    public AudioClip forestAudio, nightAudio, chopAudio, threatAudio;
    public Chapter2RouteGuide routeGuide;
    [Header("三分鐘自由探索與路邊交談")]
    [Min(1)] public float explorationSeconds = 180;
    public Chapter2Exploration exploration;
    public Chapter2ForestEscort forestEscort;
    public Collider trunkSurface;
    [Header("Replace this clip with the final opening film")]
    public VideoClip openingFilm;
    public Chapter2OpeningFraming openingFraming;
    [Min(1)] public float videoPrepareTimeout = 12;
    public bool stopEditorAfterEnding = true;
    public bool saveResult = true;
    [Header("Interaction")]
    [Min(.1f)] public float treeArrivalDistance = 1.5f;
    public float interactionDistance = .7f;
    public float rhythmPeriod = 2.6f;
    public float lineSeconds = 4.5f;
    public Stage CurrentStage { get; private set; }
    public int TreeDecision { get; private set; } = -1;
    public int MeetingDecision { get; private set; } = -1;
    public int ValidCuts { get; private set; }
    public int FailedCuts { get; private set; }
    public int ConsecutiveFailedCuts { get; private set; }
    public float Integrity { get; private set; } = 100;
    public bool VideoPlayed { get; private set; }
    public bool VideoFinished { get; private set; }
    public bool Completed => CurrentStage == Stage.Complete;
    public float TreeDistance => Vector3.ProjectOnPlane(player.transform.position - treeApproach.position, Vector3.up).magnitude;
    public bool ArrivedAtTree => TreeDistance < treeArrivalDistance;
    public bool AtTree => CurrentStage == Stage.Chopping && player.IsVR
        ? TryGetChopContact(out _) : TreeDistance <= interactionDistance;
    public Vector3 WorkerDestination(int index)
    {
        Vector3[] offsets = { new Vector3(-1.8f, 0, -2.1f), new Vector3(2.3f, 0, -2.4f), new Vector3(-2.9f, 0, -1.3f) };
        var p = sacredTree.position + offsets[index % offsets.Length]; p.y = workers[index].transform.position.y; return p;
    }
    float ChopBeatAt(float time) => Mathf.Max(0f, time - chopStarted) / Mathf.Max(.1f, rhythmPeriod);
    public float RhythmPhase => Mathf.PingPong(ChopBeatAt(Time.time), 1);
    public event Action<Stage> StageChanged;
    VideoPlayer video;
    AudioSource filmAudio;
    RenderTexture videoTexture;
    readonly Chapter2RenderQuality renderQuality = new Chapter2RenderQuality();
    Chapter2ForestDetail forestDetail;
    bool dayPausedForFilm;
    bool videoError, videoEnded, skip, readyToChoose, canChop;
    Chapter2Axe choppingAxe;
    bool choppingInVR;
    const string DesktopChopHint = "等游標進入綠色區域再落斧。";
    public const string OpeningSkipHint = "按 A 跳過影片";
    UnityEngine.UI.Button openingSkipButton;

    void UpdateOpeningControls()
    {
        if (openingSkipButton && openingSkipButton.enabled != player.IsVR)
        {
            openingSkipButton.enabled = player.IsVR;
            openingSkipButton.targetGraphic.raycastTarget = player.IsVR;
        }
        bool jump = player.RightPrimaryPressed;
#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null) jump |= keyboard.aKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        jump |= Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space);
#endif
        if (jump) SkipIntro();
    }

    void ShowOpeningControls()
    {
        var go = new GameObject("Opening VR shortcuts", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        go.layer = ui.videoImage.gameObject.layer;
        var r = (RectTransform)go.transform;
        r.SetParent(ui.videoImage.transform, false);
        r.anchorMin = new Vector2(.36f, .885f); r.anchorMax = new Vector2(.64f, .975f);
        r.offsetMin = r.offsetMax = Vector2.zero;
        var bg = go.GetComponent<UnityEngine.UI.Image>(); bg.color = new Color(0, 0, 0, .85f); bg.raycastTarget = player.IsVR;
        openingSkipButton = go.AddComponent<UnityEngine.UI.Button>();
        openingSkipButton.enabled = player.IsVR;
        openingSkipButton.targetGraphic = bg;
        openingSkipButton.onClick.AddListener(SkipIntro);
        ChapterVRMenuPointer.For(ui.canvas).RegisterContextButton(openingSkipButton);
        var label = new GameObject("Shortcut label", typeof(RectTransform), typeof(UnityEngine.UI.Text));
        label.layer = go.layer;
        var lr = (RectTransform)label.transform; lr.SetParent(r, false);
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        var text = label.GetComponent<UnityEngine.UI.Text>();
        text.font = ui.hint.font; text.fontSize = 36;
        text.resizeTextForBestFit = true; text.resizeTextMinSize = 12; text.resizeTextMaxSize = 42;
        text.alignment = TextAnchor.MiddleCenter; text.color = Color.white; text.raycastTarget = false;
        text.text = OpeningSkipHint;
    }

    float chopStarted, nextCut;
    int lastVRChopBeat = -1;
    float handRaisedSince = -1f;
    Coroutine flow;
    readonly string[] introLines = {
        "警察要求族人集合，宣讀新的伐木與搬運規定。",
        "木材不准拖曳，必須肩扛下山。陡坡與長途搬運，使族人的生活更加艱困。",
        "警察進一步命令族人前往聖地「西仔希克」，砍伐被視為守護者的巨木。",
        "在槍口與鞭子的威逼下，族人走入森林。壓抑的憤怒，逐漸化為反抗的決心。"
    };
    void Start()
    {
        if (!player || !ui || !sacredTree || !treeApproach || !meetingSpawn || !officer || !mona || !sun)
        { Debug.LogError("[Chapter2] Required scene references are missing.", this); enabled = false; return; }
        if (!chapterAudio) chapterAudio = GetComponent<Chapter2AudioManager>();
        if (!chapterAudio) chapterAudio = gameObject.AddComponent<Chapter2AudioManager>();
        forestDetail = dayGroup.GetComponent<Chapter2ForestDetail>();
        if (!exploration) exploration = GetComponent<Chapter2Exploration>();
        if (!exploration) exploration = gameObject.AddComponent<Chapter2Exploration>();
        exploration.chapter = this;
        player.Exploration = exploration;
        choppingAxe = axe.GetComponent<Chapter2Axe>();
        if (!forestEscort) forestEscort = GetComponent<Chapter2ForestEscort>();
        if (!forestEscort) forestEscort = gameObject.AddComponent<Chapter2ForestEscort>();
        forestEscort.Initialize(this);
        Chapter2CastNames.Apply(this);
        foreach (var face in dayGroup.GetComponentsInChildren<Chapter2SpeechFace>(true)) face.DetailViewer = player;
        foreach (var face in nightGroup.GetComponentsInChildren<Chapter2SpeechFace>(true)) face.DetailViewer = player;
        ui.buttonA.onClick.AddListener(SelectA); ui.buttonB.onClick.AddListener(SelectB);
        ui.continueButton.onClick.AddListener(ReturnToMenu);
        player.canMove = false; player.canLook = false;
        dayGroup.SetActive(true); nightGroup.SetActive(false); fallenStump.SetActive(false); axe.SetActive(false);
        ambience.loop = true;
        if (routeGuide) { routeGuide.chapter = this; player.routeGuide = routeGuide; }
        flow = StartCoroutine(Run());
    }
    void SetStage(Stage value)
    {
        CurrentStage = value;
        if (chapterAudio && value != Stage.Intro) chapterAudio.MusicForStage(value, TreeDecision, MeetingDecision);
        StageChanged?.Invoke(value); Debug.Log("[Chapter2] Stage=" + value);
    }
    void Update()
    {
        if (!player || !ui) return;
        renderQuality.Configure(player.IsVR, forestDetail && forestDetail.isActiveAndEnabled, fireLight);
        ui.ConfigureVR(player.IsVR, exploration && exploration.ChatOpen, player.HasTrackedHeadPose, sacredTree);
        if (CurrentStage == Stage.Intro) UpdateOpeningControls();
        if (CurrentStage == Stage.TreeChoice)
        {
            if (player.LeftPrimaryPressed || Chapter2Player.Key(Chapter2Player.KeyControlName.One)) SelectA();
            else if (player.RightPrimaryPressed || Chapter2Player.Key(Chapter2Player.KeyControlName.Two)) SelectB();
        }
        if (CurrentStage == Stage.Vote && readyToChoose)
        {
            if (player.LeftPrimaryPressed || (!player.IsVR && Chapter2Player.Key(Chapter2Player.KeyControlName.X))) Choose(1);
            else if (!player.HandRaised) handRaisedSince = -1f;
            else if (handRaisedSince < 0f) handRaisedSince = Time.unscaledTime;
            else if (Time.unscaledTime - handRaisedSince >= .85f) Choose(0);
        }
        if (CurrentStage == Stage.Chopping && canChop) UpdateChopping();
        if (CurrentStage == Stage.Complete && player.ActionPressed) ReturnToMenu();
    }
    public void SelectA() { if (CurrentStage != Stage.Vote || !player.IsVR) Choose(0); }
    public void SelectB() { if (CurrentStage != Stage.Vote) Choose(1); }
    public bool TryGetChopContact(out RaycastHit contact) => TryGetChopContact(player.view.transform.position, out contact);

    bool TryGetChopContact(Vector3 origin, out RaycastHit contact)
    {
        contact = default;
        origin.y = sacredTree.position.y + 1.15f;
        Vector3 inward = sacredTree.position + Vector3.up * 1.15f - origin;
        return trunkSurface && trunkSurface.Raycast(new Ray(origin, inward.normalized), out contact, 2.9f);
    }
    public void Choose(int choice)
    {
        if (choice < 0 || choice > 1 || !readyToChoose) return;
        if (CurrentStage == Stage.TreeChoice && routeGuide.EscortArrived)
        { TreeDecision = choice; readyToChoose = false; ui.HideChoices(); }
        else if (CurrentStage == Stage.Vote)
        { MeetingDecision = choice; readyToChoose = false; ui.HideChoices(); }
    }
    public bool TryChop()
    {
        if (player.IsVR || CurrentStage != Stage.Chopping || !canChop || Time.time < nextCut) return false;
        var tool = choppingAxe;
        if (!tool || tool.IsSwinging) return false;
        if (!AtTree)
        { ui.hint.text = "靠近巨木前的斧痕，再進行砍伐。"; return false; }
        Vector3 direction = sacredTree.position + Vector3.up * 1.2f - player.view.transform.position;
        if (Vector3.Angle(player.view.transform.forward, direction) > 40)
        { ui.hint.text = "面向巨木的樹幹再落斧。"; return false; }
        ui.hint.text = DesktopChopHint;
        if (!TryGetChopContact(out RaycastHit contact))
        { ui.hint.text = "再靠近樹幹正面的黃色位置，讓斧刃能碰到木頭。"; return false; }
        nextCut = Time.time + .85f;
        StartCoroutine(SwingAxe(tool, contact, ui.InChopWindow(RhythmPhase)));
        return true;
    }
    void ConfigureChoppingMode()
    {
        choppingInVR = player.IsVR;
        // Room-scale head and hand poses keep updating while the virtual stance stays put.
        player.canMove = !choppingInVR && (!choppingAxe || !choppingAxe.IsSwinging);
        ui.objective.text = choppingInVR ? "在綠色區間砍中樹幹五次" : "對準樹幹，小心落斧";
        ui.Line("伐木", choppingInVR ? "用任一手揮斧。白色游標在綠區時砍中樹幹，收手後等下一次。" : "握穩木柄斧。等游標進入綠色區域，再朝樹幹落斧。");
        ui.hint.text = choppingInVR ? "" : DesktopChopHint;
        ui.SetMeter(RhythmPhase, ValidCuts);
    }
    void UpdateChopping()
    {
        if (!choppingAxe || ValidCuts >= 5) return;
        if (choppingInVR != player.IsVR) ConfigureChoppingMode();
        ui.SetRhythmCursor(RhythmPhase);
        if (!player.IsVR)
        {
            choppingAxe.RestoreDesktopGrip();
            if (player.ActionPressed && !choppingAxe.IsSwinging) TryChop();
            return;
        }
        if (choppingAxe.IsSwinging || !choppingAxe.TrackHands(player, trunkSurface, out var contact, out float impactTime)) return;
        float beat = ChopBeatAt(impactTime);
        bool accurate = ui.InChopWindow(Mathf.PingPong(beat, 1));
        if (accurate)
        {
            int pass = Mathf.FloorToInt(beat);
            if (pass == lastVRChopBeat) { ui.hint.text = "每次綠區只算一下，收手後等下一次。"; return; }
            lastVRChopBeat = pass;
        }
        choppingAxe.TrackedImpact(contact);
        ui.hint.text = "";
        RecordCut(accurate);
    }
    IEnumerator Run()
    {
        SetStage(Stage.Intro); ui.objective.text = "新規定"; ui.hint.text = "";
        yield return Intro();
        ui.videoImage.gameObject.SetActive(false); ui.fade.color = Color.black;
        player.Warp(new Vector3(0, .08f, -17), sacredTree.position);
        player.canMove = false; player.canLook = false;
        if (routeGuide) routeGuide.GuidanceEnabled = false;
        SetStage(Stage.Follow); ui.objective.text = "跟隨族人，前往巨木";
        ambience.clip = forestAudio;
        if (ambience.isActiveAndEnabled) ambience.Play();
        ui.hint.text = player.IsVR ? "左搖桿移動，右搖桿轉向" : "";
        yield return Fade(0, 1.2f);
        yield return IntroduceForest();
        yield return exploration.Explore(explorationSeconds);
        yield return BeginForestEscort();
        yield return forestEscort.LeadToTree();
        workers[0].Face(sacredTree.position);
        if (routeGuide) routeGuide.EscortArrived = true;
        while (!ArrivedAtTree)
        { ui.objective.text = "沿黃色箭頭走近巨木"; ui.hint.text = $"距離黃色標記小於 {treeArrivalDistance:0.0} 公尺，就會自動進入劇情。"; yield return null; }
        player.canMove = false;
        forestEscort.StopWitnessPatrols();
        routeGuide.GuidanceEnabled = false;
        ui.hint.text = ""; ui.objective.text = "聆聽警察與族人的對話";
        yield return FrameTreeExchange();
        yield return Say(officer, "日本警察", "把這些樹都砍了。", 0, workers[0]);
        yield return StepForwardToOfficer();
        yield return Say(workers[0], "族人", "這棵巨木是我們的守護者……真的要砍下去嗎？", 0, officer);
        yield return FrameConfrontation();
        SetStage(Stage.TreeChoice); ui.objective.text = "面對聖地的抉擇";
        ui.hint.text = "";
        ui.Choices("你要如何回應伐木命令？", "左手 X　保護巨樹", "右手 A　砍伐巨樹"); readyToChoose = true;
        while (TreeDecision < 0) yield return null;
        if (TreeDecision == 0) yield return Protect(); else yield return Fell();
        yield return Fade(1, 1.6f);
        ui.Line("", ""); ui.hint.text = ""; yield return new WaitForSeconds(.6f);
        yield return RunMeeting();
    }
    IEnumerator RunMeeting()
    {
        SetNight();
        PrepareCouncilDrama();
        player.Warp(meetingSpawn.position, campfire.position);
        yield return FrameCouncilOverview(.01f);
        SetStage(Stage.Meeting); ui.chapter.text = "第二章  /  夜晚的秘密會議"; ui.objective.text = "聆聽營火旁的密議";
        yield return Fade(0, 1.5f);
        yield return new WaitForSeconds(3);
        yield return CouncilScript();
        yield return FrameCouncilOverview();
        SetStage(Stage.Vote); ui.objective.text = "表達你的立場"; ui.hint.text = "";
        handRaisedSince = -1f;
        ui.ShowCouncilVote();
        readyToChoose = true;
        while (MeetingDecision < 0) yield return null;
        SetStage(Stage.Ending); ui.hint.text = "";
        if (MeetingDecision == 0) yield return CouncilAgreement();
        else yield return CouncilRefusal();
        ui.Line("", "");
        if (MeetingDecision == 0) yield return FrameCouncilOverview(5, true);
        yield return Fade(1, 2);
        if (MeetingDecision == 0)
        {
            ui.endingPanel.SetActive(true); ui.continueButton.gameObject.SetActive(false);
            yield return new WaitForSeconds(3);
        }
        else yield return new WaitForSeconds(.8f);
        SetStage(Stage.Complete);
        if (saveResult)
        {
            var result = new Chapter2Result { treeChoice = TreeDecision == 0 ? "protect" : "fell", meetingChoice = MeetingDecision == 0 ? "support" : "refuse", woodIntegrity = Integrity, validCuts = ValidCuts, failedCuts = FailedCuts, casualties = TreeDecision == 0 ? 1 : 0, completed = true };
            PlayerPrefs.SetString("WusheEvent.Chapter2.Result", JsonUtility.ToJson(result)); PlayerPrefs.Save();
        }
        ui.continueButton.gameObject.SetActive(true); player.canLook = false;
#if UNITY_EDITOR
        if (stopEditorAfterEnding) UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
    IEnumerator Intro()
    {
        // Retain the selected clip while the decoder prepares it. Inspector changes
        // to the source field must not invalidate an already running introduction.
        var clip = openingFilm;
        if (clip)
        {
            // The daytime cast animates its skinned meshes even behind an opaque film.
            dayPausedForFilm = dayGroup.activeSelf;
            if (dayPausedForFilm) dayGroup.SetActive(false);
            ui.BeginFilmView();
            var track = openingFraming && openingFraming.clip == clip ? openingFraming.soundtrack : null;
            if (track && track.loadState == AudioDataLoadState.Unloaded) track.LoadAudioData();
            float loadBegan = Time.realtimeSinceStartup;
            while (track && track.loadState == AudioDataLoadState.Loading && !skip &&
                   Time.realtimeSinceStartup - loadBegan < videoPrepareTimeout) yield return null;
            if (track && track.loadState != AudioDataLoadState.Loaded) track = null;
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.isLooping = false;
            video.clip = clip;
            if (video.canSetSkipOnDrop) video.skipOnDrop = true;
            if (track)
            {
                // Keep PCM on the audio thread even when rendering a VR frame takes longer.
                var sound = new GameObject("片頭原聲");
                sound.transform.SetParent(transform, false);
                filmAudio = sound.AddComponent<AudioSource>();
                filmAudio.playOnAwake = false;
                filmAudio.spatialBlend = 0;
                filmAudio.priority = 0;
                filmAudio.volume = effects.volume;
                filmAudio.outputAudioMixerGroup = effects.outputAudioMixerGroup;
                filmAudio.clip = track;
                video.audioOutputMode = VideoAudioOutputMode.None;
                video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            }
            else if (clip.audioTrackCount > 0)
            {
                video.audioOutputMode = VideoAudioOutputMode.AudioSource;
                video.controlledAudioTrackCount = 1;
                video.SetTargetAudioSource(0, effects);
            }
            else
            {
                video.audioOutputMode = VideoAudioOutputMode.None;
                chapterAudio.PlayMusic(chapterAudio.introMusic);
            }
            video.renderMode = VideoRenderMode.RenderTexture;
            int width = clip.width > 0 ? (int)clip.width : 1280;
            int height = clip.height > 0 ? (int)clip.height : 720;
            float scale = Mathf.Min(1f, (float)SystemInfo.maxTextureSize / Mathf.Max(width, height));
            videoTexture = new RenderTexture(Mathf.Max(1, Mathf.RoundToInt(width * scale)),
                Mathf.Max(1, Mathf.RoundToInt(height * scale)), 0) { wrapMode = TextureWrapMode.Clamp };
            videoTexture.Create();
            video.targetTexture = videoTexture;
            var viewport = ui.videoImage.GetComponent<Chapter2FilmViewport>();
            if (!viewport) viewport = ui.videoImage.gameObject.AddComponent<Chapter2FilmViewport>();
            viewport.Bind(player.view, video, openingFraming);
            ui.videoImage.texture = videoTexture; ui.videoImage.gameObject.SetActive(true);
            ShowOpeningControls();
            video.errorReceived += VideoError; video.loopPointReached += VideoEnd;
            video.Prepare(); float began = Time.realtimeSinceStartup;
            while (!video.isPrepared && !videoError && Time.realtimeSinceStartup - began < videoPrepareTimeout && !skip) yield return null;
            if (video.isPrepared && !skip && !videoError)
            {
                video.Play();
                VideoPlayed = true;
                double audioEnd = 0;
                if (filmAudio)
                {
                    // Start both prepared streams in this tick. Scene startup may stall the next one.
                    double audioStart = AudioSettings.dspTime;
                    audioEnd = audioStart + (double)track.samples / track.frequency;
                    filmAudio.PlayScheduled(audioStart);
                }
                // Start and finish watchdogs cover decoder failures without trapping the player.
                float deadline = Time.realtimeSinceStartup + (float)clip.length + 8;
                while ((!videoEnded || (filmAudio && AudioSettings.dspTime < audioEnd)) &&
                       !videoError && !skip && Time.realtimeSinceStartup < deadline)
                    yield return null;
                VideoFinished = videoEnded;
            }
            ReleaseOpeningFilm();
        }
        if ((narrateAfterOpeningFilm || !VideoPlayed || videoError || !videoEnded) && !skip)
        {
            chapterAudio.PlayMusic(chapterAudio.introMusic);
            ui.hint.text = OpeningSkipHint;
            for (int i = 0; i < introLines.Length && !skip; i++)
            {
                ui.Line("新規定", introLines[i]);
                float hold = BeginChapterVoice(null, "旁白", introLines[i], 6);
                for (float t = 0; t < hold && !skip; t += Time.unscaledDeltaTime) yield return null;
                if (chapterAudio) chapterAudio.StopVoice();
            }
        }
        ui.Line("", "");
    }

    void ReleaseOpeningFilm()
    {
        if (openingSkipButton)
        {
            if (ui && ui.canvas && ui.canvas.TryGetComponent<ChapterVRMenuPointer>(out var pointer))
                pointer.UnregisterContextButton(openingSkipButton);
            Destroy(openingSkipButton.gameObject);
            openingSkipButton = null;
        }
        if (filmAudio) { filmAudio.Stop(); Destroy(filmAudio.gameObject); filmAudio = null; }
        if (video)
        {
            video.errorReceived -= VideoError;
            video.loopPointReached -= VideoEnd;
            video.Stop();
            video.targetTexture = null;
            Destroy(video);
            video = null;
        }
        if (ui && ui.videoImage)
        {
            ui.videoImage.gameObject.SetActive(false);
            ui.videoImage.texture = null;
        }
        if (videoTexture) { videoTexture.Release(); Destroy(videoTexture); videoTexture = null; }
        if (ui) ui.EndFilmView();
        if (dayPausedForFilm && dayGroup) dayGroup.SetActive(true);
        dayPausedForFilm = false;
    }
    void VideoError(VideoPlayer source, string message) { videoError = true; Debug.LogWarning("[Chapter2] Opening film unavailable; using story captions. " + message); }
    void VideoEnd(VideoPlayer source) { videoEnded = true; }
    public void SkipIntro() { if (CurrentStage == Stage.Intro) skip = true; }
    IEnumerator Protect()
    {
        SetStage(Stage.Consequence); ui.objective.text = "保護巨樹"; ui.hint.text = "";
        // Prepare the hand meshes before the threat, keeping the gunshot frame smooth.
        for (int i = 1; i < workers.Length; i++)
            workers[i].gameObject.AddComponent<Chapter2GriefReaction>().Prepare();
        var blocking = workers[0].gameObject.AddComponent<Chapter2BlockingPose>();
        blocking.Prepare();
        // Speak while approaching, then hold a close confrontation at the rifle's reach.
        var start = workers[0].transform.position;
        var block = officer.transform.position + new Vector3(-1.7f, 0, .15f); block.y = start.y;
        yield return CameraShot(new Vector3(1.1f, 1.65f, 2.5f), new Vector3(1.1f, .85f, 7.4f), .65f);
        CameraBeat = "blocking";
        ui.Line(workers[0].DisplayName, "別碰它！這是我們的聖地。");
        float blockVoiceEnd = Time.unscaledTime + BeginChapterVoice(workers[0], "族人", "別碰它！這是我們的聖地。", 4.3f);
        workers[0].speaking = true; workers[0].Rig.conversationTarget = officer.Rig.Head;
        for (float t = 0; t < 1; t += Time.deltaTime / 2.1f)
        {
            workers[0].transform.position = Vector3.Lerp(start, block, Mathf.SmoothStep(0, 1, t));
            officer.Face(workers[0].transform.position); yield return null;
        }
        workers[0].transform.position = block;
        blocking.Raise();
        CameraBeat = "shooting";
        workers[0].Face(officer.transform.position); officer.Face(workers[0].transform.position);
        yield return new WaitForSeconds(2.2f);
        while (Time.unscaledTime < blockVoiceEnd) yield return null;
        if (chapterAudio) chapterAudio.StopVoice();
        workers[0].speaking = false; workers[0].Rig.conversationTarget = null;
        var rifle = officer.GetComponent<Chapter2Rifle>();
        rifle.target = workers[0];
        for (float t = 0; t < 1; t += Time.deltaTime / 1.3f) { rifle.aim = Mathf.SmoothStep(0, 1, t); yield return null; }
        rifle.aim = 1;
        yield return Say(officer, "日本警察", "退開！誰敢違抗命令？", 4, workers[0], immediateReply: true);
        yield return Say(workers[0], "族人", "這是祖靈守護的地方……我們不能退。", 1.2f, officer);
        rifle.Fire();
        if (threatAudio) effects.PlayOneShot(threatAudio, .45f);
        workers[0].BeginFall(officer.transform.position);
        CameraBeat = "shot-lowering";
        // Lower immediately while the casualty collapses; witnesses wait for the fall.
        for (float t = 0; t < 1; t += Time.deltaTime / .42f)
        {
            rifle.aim = 1 - Mathf.SmoothStep(0, 1, t); rifle.lowered = Mathf.SmoothStep(0, 1, t);
            yield return null;
        }
        rifle.aim = 0; rifle.lowered = 1;
        ui.Line("族人", "槍聲過後，一名阻擋警察的族人倒下。同伴急忙上前查看。");
        float rescueVoiceEnd = Time.unscaledTime + BeginChapterVoice(null, "旁白", "槍聲過後，一名阻擋警察的族人倒下。同伴急忙上前查看。", 0);
        while (workers[0].FallProgress < 1) yield return null;
        CameraBeat = "rescue";
        for (int i = 1; i < workers.Length; i++)
        {
            Vector3 beside = workers[0].transform.position + new Vector3(i == 1 ? .65f : -.95f, 0, i == 1 ? .95f : 1.1f);
            workers[i].GetComponent<Chapter2GriefReaction>().Begin(workers[0], .12f + (i - 1) * .2f, beside);
        }
        foreach (var worker in workers)
        {
            var reaction = worker.GetComponent<Chapter2GriefReaction>();
            if (reaction) while (!reaction.Examining) yield return null;
        }
        CameraBeat = "checking-casualty";
        yield return new WaitForSeconds(2.2f);
        while (Time.unscaledTime < rescueVoiceEnd) yield return null;
        if (chapterAudio) chapterAudio.StopVoice();
        yield return OrderSurvivorsToTrees(rifle);
    }
    IEnumerator Fell()
    {
        yield return RestoreChoppingView();
        SetStage(Stage.Chopping); canChop = true; axe.SetActive(true); chopStarted = Time.time;
        lastVRChopBeat = -1;
        ConfigureChoppingMode(); ui.meterPanel.SetActive(true);
        while (ValidCuts < 5)
        {
            if (ConsecutiveFailedCuts >= 3)
            {
                canChop = false; player.canMove = false; ui.meterPanel.SetActive(false);
                axe.SetActive(false); yield return FrameSpeaker(officer);
                yield return Say(officer, "日本警察", "木材不能再受損！放慢動作，重新找準落點。", 4);
                yield return RestoreChoppingView(); axe.SetActive(true);
                Integrity = 100; ValidCuts = 0; ConsecutiveFailedCuts = 0; chopStarted = Time.time; canChop = true;
                lastVRChopBeat = -1;
                ConfigureChoppingMode(); ui.meterPanel.SetActive(true);
            }
            yield return null;
        }
        canChop = false; player.canMove = false;
        // Leave the full meter visible and the axe attached through the last impact.
        float completedAt = Time.unscaledTime;
        while (player.IsVR && Time.unscaledTime - completedAt < .65f)
        { choppingAxe.TrackHands(player, null, out _, out _); yield return null; }
        SetStage(Stage.Consequence); ui.meterPanel.SetActive(false); ui.hint.text = "";
        axe.SetActive(false); ui.objective.text = "巨木倒下";
        yield return FallingTreeWarning();
        foreach (var c in sacredTree.GetComponentsInChildren<Collider>()) c.enabled = false;
        Quaternion start = sacredTree.rotation;
        Vector3 axis = Vector3.Cross(Vector3.up, TreeFallDirection).normalized;
        for (float t = 0; t < 1; t += Time.deltaTime / 4)
        { TreeFallProgress = t; sacredTree.rotation = Quaternion.AngleAxis(82 * t * t, axis) * start; yield return null; }
        sacredTree.rotation = Quaternion.AngleAxis(82, axis) * start; TreeFallProgress = 1;
        fallenStump.SetActive(true);
        yield return new WaitForSeconds(.6f);
        foreach (var worker in workers) worker.GetComponent<Chapter2StartleReaction>().Release();
        yield return new WaitForSeconds(.65f);
        yield return FrameSpeaker(workers[0]);
        yield return Say(workers[0], "族人", "命令完成了。可是，我們該怎麼面對祖靈？", 5);
    }
    IEnumerator SwingAxe(Chapter2Axe tool, RaycastHit contact, bool accurate)
    {
        player.canMove = false;
        yield return tool.Swing(contact, () => RecordCut(accurate));
        if (CurrentStage == Stage.Chopping && canChop) player.canMove = !player.IsVR;
    }
    void RecordCut(bool accurate)
    {
        if (accurate)
        {
            ValidCuts++; ConsecutiveFailedCuts = 0;
            if (player.IsVR) ui.Line("", "");
            else ui.Line("伐木", "斧刃切進樹皮，木屑飛散。放穩斧頭，等待下一次時機。");
        }
        else
        {
            FailedCuts++; ConsecutiveFailedCuts++; Integrity = Mathf.Max(0, Integrity - 20);
            ui.Line("伐木", player.IsVR ? "這一下沒對上節奏，木材受損了。等游標進入綠區再砍中樹幹。" : "落斧偏了，木材受到損傷。等游標進入綠色區域，再落斧。");
        }
        ui.SetMeter(RhythmPhase, ValidCuts);
        if (chopAudio) effects.PlayOneShot(chopAudio, .7f);
    }
    IEnumerator Say(Chapter2Actor actor, string name, string words, float seconds = 0, Chapter2Actor listener = null, bool immediateReply = false)
    {
        if (actor && CurrentStage >= Stage.Meeting && nightGroup.activeInHierarchy)
        { ui.Line("", ""); yield return FrameCouncilSpeaker(actor); }
        string display = actor && (name == "族人" || name == "日本警察") ? actor.DisplayName : name;
        ui.Line(display, words);
        if (actor)
        {
            actor.speaking = true;
            if (listener) { actor.Face(listener.transform.position); listener.Face(actor.transform.position); }
            if (actor.Rig) actor.Rig.conversationTarget = listener ? (listener.Rig.Head ? listener.Rig.Head : listener.transform) : player.view.transform;
        }
        float hold = BeginChapterVoice(actor, name, words, seconds > 0 ? seconds : lineSeconds);
        // An immediate reply follows the last audio buffer. Subtitle-only lines keep their reading time.
        if (immediateReply && chapterAudio && chapterAudio.VoicePlaying) hold = 0;
        yield return WaitChapterVoice(hold);
        if (actor) actor.speaking = false;
    }
    float BeginChapterVoice(Chapter2Actor actor, string speaker, string words, float fallback)
    {
        var role = Chapter2AudioManager.Role.Villager;
        if (speaker == "旁白") role = Chapter2AudioManager.Role.Narrator;
        else if (actor == officer || speaker == "日本警察") role = Chapter2AudioManager.Role.Officer;
        else if (actor && actor == mona) role = Chapter2AudioManager.Role.Mona;
        else if (actor && actor == tado) role = Chapter2AudioManager.Role.Tado;
        else if (actor && actor == bawan) role = Chapter2AudioManager.Role.Bawan;
        else if (actor && actor == watan) role = Chapter2AudioManager.Role.Watan;
        else if (speaker == "玩家") role = Chapter2AudioManager.Role.Player;
        else if (speaker == "巴萬與眾戰士") role = Chapter2AudioManager.Role.Warriors;
        return chapterAudio ? chapterAudio.BeginLine(role, words, fallback) : fallback;
    }
    IEnumerator WaitChapterVoice(float seconds)
    {
        float end = Time.unscaledTime + Mathf.Max(0, seconds);
        while (Time.unscaledTime < end || (chapterAudio && chapterAudio.VoicePlaying)) yield return null;
        if (chapterAudio) chapterAudio.StopVoice();
    }
    public void SetNight()
    {
        var loggedForest = GetComponent<Chapter2LoggedForest>();
        if (loggedForest) loggedForest.ApplyNight();
        else if (TreeDecision == 1) { sacredTree.gameObject.SetActive(false); fallenStump.SetActive(false); }
        dayGroup.SetActive(false); nightGroup.SetActive(true); sun.color = new Color(.38f, .5f, .78f); sun.intensity = .25f; sun.transform.rotation = Quaternion.Euler(35, -40, 0);
        mona.Face(campfire.position);
        foreach (var leader in leaders) leader.Face(campfire.position);
        foreach (var conservative in conservatives) conservative.Face(campfire.position);
        RenderSettings.ambientLight = new Color(.12f, .17f, .24f); RenderSettings.ambientIntensity = .45f; RenderSettings.fogColor = new Color(.025f, .04f, .065f); RenderSettings.fogDensity = .018f;
        player.view.backgroundColor = RenderSettings.fogColor; fireLight.gameObject.SetActive(true);
        ambience.clip = nightAudio;
        if (ambience.isActiveAndEnabled) ambience.Play();
        if (fireAudio && fireAudio.isActiveAndEnabled) fireAudio.Play();
    }
    IEnumerator Fade(float target, float seconds)
    {
        float from = ui.fade.color.a;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / Mathf.Max(.01f, seconds)) { ui.fade.color = new Color(0, 0, 0, Mathf.Lerp(from, target, t)); yield return null; }
        ui.fade.color = new Color(0, 0, 0, target);
    }
    void ReturnToMenu()
    {
        const string menu = "選擇章節ˊ";
        if (Application.CanStreamedLevelBeLoaded(menu)) SceneManager.LoadScene(menu);
    }
    void OnDisable()
    {
        if (chapterAudio) chapterAudio.StopAllAudio();
        if (flow != null) StopCoroutine(flow);
        ReleaseOpeningFilm();
        renderQuality.Restore();
        if (ui) { ui.buttonA.onClick.RemoveListener(SelectA); ui.buttonB.onClick.RemoveListener(SelectB); ui.continueButton.onClick.RemoveListener(ReturnToMenu); }
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }
    [Serializable]
    public class Chapter2Result
    {
        public string treeChoice, meetingChoice;
        public float woodIntegrity;
        public int validCuts, failedCuts, casualties;
        public bool completed;
    }
}
