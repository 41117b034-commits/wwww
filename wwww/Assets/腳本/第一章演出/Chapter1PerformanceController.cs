using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.XR;

public partial class Chapter1PerformanceController : MonoBehaviour
{
    public bool IsPoliceSequenceStarted => policeSequenceStarted;

    private static readonly string[] AddedWeddingDancerNames =
    {
        "1",
        "2",
        "3",
        "4",
        "5",
        "賽德克新娘"
    };

    private static readonly string[] UnreliableWeddingDancerNames =
    {
        "3",
        "5",
        "賽德克青年"
    };

    private static readonly string[] ReplacementWeddingDancerNames =
    {
        "賽德克中年(2)",
        "部落男性",
        "賽德克中年(2)"
    };

    public enum ConflictChoice
    {
        Intervene,
        Watch
    }

    [Header("Player Control")]
    public MonoBehaviour playerController;
    public CharacterController characterController;

    [Header("Performance Timeline")]
    public PlayableDirector danceTimeline;
    public PlayableDirector policeEnterTimeline;
    public PlayableDirector interveneTimeline;
    public PlayableDirector watchTimeline;
    public PlayableDirector endingTimeline;

    [Header("Scene Objects")]
    public GameObject policeGroup;
    public GameObject weddingNpcGroup;
    public GameObject choiceFocusPoint;

    [Header("Immersive Dance")]
    public Transform playerRoot;
    public Transform danceCenter;
    public float danceDuration = 9f;
    public float danceRadius = 3.2f;
    public float danceOrbitDegrees = 330f;
    public float danceStepHeight = 0.1f;
    public float danceStepFrequency = 2.4f;
    public float danceLookAtHeight = 1.25f;
    public float danceFollowSharpness = 14f;
    public bool startPoliceAfterDance = false;

    [Header("Wedding Crowd Dance")]
    public bool autoStartWeddingCrowdDance = true;
    public float weddingCrowdDanceRange = 95f;
    public float weddingCrowdOrbitSpeedDegrees = -34f;
    public float weddingCrowdStepHeight = 0.12f;
    public float weddingCrowdStepFrequency = 2.2f;
    public float weddingCrowdRadialStepDistance = 0.12f;
    public float weddingCrowdSwayDegrees = 5f;
    public bool normalizeNamedAddedDancerHeight = true;
    [Range(0.8f, 1.2f)] public float namedAddedDancerHeightRatio = 1f;

    [Header("Wedding NPC Proportions")]
    public bool normalizeWeddingNpcProportions = true;
    [Range(0.8f, 0.98f)] public float minimumWeddingNpcHeightRatio = 0.9f;
    [Range(1.02f, 1.25f)] public float maximumWeddingNpcHeightRatio = 1.1f;
    [Range(1f, 20f)] public float maximumWeddingNpcScaleCorrection = 16f;
    [Range(0.55f, 0.9f)] public float fallbackChildHeightRatio = 0.72f;

    [Range(0, 2)] public int weddingReservedPlayerSlots = 1;
    public bool autoFitWeddingCircleToArmReach = false;
    [Range(1.5f, 1.9f)] public float weddingNeighborSpacingArmMultiplier = 1.7f;
    [Range(3.5f, 30f)] public float minimumWeddingCircleRadius = 11.9f;
    [Range(1f, 8f)] public float minimumWeddingNeighborSpacing = 6.05f;
    public float weddingCircleRadius = 18.5f;
    public float weddingCircleTempoBpm = 88f;
    public float weddingCircleDegreesPerBeat = 1.65f;

    [Header("UI")]
    public Chapter1DialogueUI dialogueUI;
    public Chapter1ChoiceUI choiceUI;
    public CanvasGroup fadeCanvas;

    [Header("Audio")]
    public AudioSource weddingAmbience;

    [Tooltip("族人唱歌的背景 Audio Source。可直接拖 Hierarchy 裡的 WeddingVocals；留空時會自動尋找。")]
    public AudioSource weddingVocals;

    public AudioSource tensionAmbience;
    public AudioSource heartbeatAudio;

    [Header("Wedding Music Volume")]
    [Tooltip("婚宴音樂的平時音量。角色說話時可自動降低。")]
    [Range(0f, 1f)] public float weddingMusicVolume = 0.002f;
    [SerializeField] private bool duckWeddingSongDuringSpeech;

    [Tooltip("族人歌聲固定音量。")]
    [Range(0f, 1f)] public float weddingVocalsVolume = 0.22f;

    [Tooltip("警察事件開始前，每幀把鼓聲音量鎖住，避免 Play 後被其他設定改回 1。")]
    public bool lockWeddingMusicVolumeUntilPolice = true;

    [Tooltip("警察事件開始前，每幀把族人歌聲音量鎖住。")]
    public bool lockWeddingVocalsVolumeUntilPolice = true;

    [Tooltip("警察進場時，鼓聲與歌聲立刻一起停掉，再播放緊張音樂。")]
    public bool hardCutWeddingAudioOnPolice = true;

    [Header("Receiver Thank You Voice")]
    [Tooltip("保底『謝謝』語音。男女專用語音沒指定時才使用。")]
    public AudioClip receiverThanksVoice;

    [Tooltip("男性 NPC 收到物品時的『謝謝』語音。")]
    public AudioClip maleReceiverThanksVoice;

    [Tooltip("女性 NPC 收到物品時的『謝謝』語音。")]
    public AudioClip femaleReceiverThanksVoice;

    [Tooltip("送酒專用語音。男女專用語音都沒指定時才使用。")]
    public AudioClip wineReceiverThanksVoice;

    [Tooltip("收到食物專用語音。男女專用語音都沒指定時才使用。")]
    public AudioClip foodReceiverThanksVoice;

    [Range(0f, 1f)]
    [Tooltip("謝謝語音音量。這版預設 1，會比上一版明顯大聲。")]
    public float receiverThanksVoiceVolume = 1f;

    [Range(0f, 1f)]
    [Tooltip("0=完全2D，1=完全3D。預設0.35，仍有方向感但不會因距離衰減得太小聲。")]
    public float receiverThanksSpatialBlend = 0.35f;

    [Tooltip("3D 語音在這個距離內維持最大音量。")]
    public float receiverThanksMinDistance = 4f;

    [Tooltip("3D 語音最大可聽距離。")]
    public float receiverThanksMaxDistance = 28f;

    [Tooltip("手動指定女性 NPC。拖進來後一定使用 Female Receiver Thanks Voice。")]
    public Transform[] femaleThankYouTargets;

    [Tooltip("手動指定男性 NPC。拖進來後一定使用 Male Receiver Thanks Voice。")]
    public Transform[] maleThankYouTargets;

    [Tooltip("沒有手動指定性別時，依 NPC 名稱自動判斷『女、新娘、female、woman、girl』等關鍵字。")]
    public bool autoDetectReceiverGenderByName = true;

    [Header("Story Music Transition")]
    public bool useStoryMusicCrossfade = true;
    public float storyMusicCrossfadeSeconds = 1.6f;
    [Range(0f, 1f)] public float tensionMusicTargetVolume = 0.12f;


    [Header("Quest Progress")]
    public int wineTargetCount = 3;
    public int foodTargetCount = 2;
    public bool requireWineAndFoodBeforeDance = true;
    public bool requireAllWeddingTasksBeforePolice = true;
    public bool autoStartPoliceAfterWeddingTasks = true;
    public float policeStartDelayAfterWeddingTasks = 1.5f;
    public bool showWeddingQuestProgress = true;
    public bool autoStartOnAwake = false;

    [Header("Debug")]
    public bool debugStartPoliceWithP = true;
    public bool debugStartDanceWithJ = true;

    [Header("Chapter 1 Story Flow")]
    public bool autoBeginStoryIfControllerExists = true;
    public bool autoFindMissingReferences = true;
    public bool requireWineBeforeDance = false;
    public bool allowChoiceHotkeys = true;

    [Header("VR Choice Input")]
    [Tooltip("使用左手 X 選左側選項，右手 A 選右側選項。")]
    public bool allowVRChoiceButtons = true;

    [Tooltip("婚禮互動與右側選項使用的手把。")]
    public XRNode vrChoiceHand = XRNode.RightHand;

    public bool showFallbackHud = true;
    public bool lockPlayerDuringPoliceEntrance = false;
    public float defaultDialogueSeconds = 3f;

    [Header("Auto Cinematic Story - Vindictus Style")]
    [Tooltip("婚禮任務全部完成後，自動進入劇情過場，不需要玩家再按任何按鍵。")]
    public bool autoPlayCinematicStoryAfterWeddingTasks = true;

    [Tooltip("劇情過場時上下加入黑邊，畫面更像遊戲 Cutscene。")]
    public bool showCinematicLetterbox = false;

    [Range(0.06f, 0.20f)]
    public float cinematicLetterboxHeightRatio = 0.11f;

    [Tooltip("任務完成後，正式切入劇情前停一下。")]
    public float cinematicPreRollSeconds = 0.65f;

    [Tooltip("婚禮聲音突然停掉後保留短暫安靜。")]
    public float cinematicSilenceBeatSeconds = 0.55f;

    [Tooltip("鏡頭切到角色後多停一下。")]
    public float cinematicExtraShotHoldSeconds = 0.18f;

    [Tooltip("劇情時隱藏任務、倒數與互動提示，只留下字幕。")]
    public bool hideGameplayHudDuringCinematic = true;

    [Header("Free Exploration Timer")]
    public bool useExplorationTimer = true;
    public float explorationDurationSeconds = 180f;
    public bool showExplorationTimer = true;
    public bool pauseCountdownDuringDance = false;
    public string explorationTimerTitle = "自由探索";

    [Header("Auto Exploration Interactions")]
    public bool autoCreateMissingExplorationInteractions = true;
    public float autoInteractionDistance = 4.5f;
    public float autoInteractionMarkerSize = 0.7f;
    public bool showCenterInteractionMenu = true;
    public bool showWorldInteractionPrompt = true;
    public float centerInteractionRange = 18f;
    public bool requireFireDistanceForCenterMenu = true;
    public bool preferControllerPositionForFireCenter = true;
    public float maxDanceCenterOffsetForFireCenter = 18f;
    public KeyCode centerDanceKey = KeyCode.E;
    public KeyCode centerWineKey = KeyCode.R;
    public KeyCode centerFoodKey = KeyCode.T;
    public KeyCode centerDanceAltKey = KeyCode.Alpha1;
    public KeyCode centerWineAltKey = KeyCode.Alpha2;
    public KeyCode centerFoodAltKey = KeyCode.Alpha3;
    public KeyCode centerDanceGamepadKey = KeyCode.JoystickButton0;
    public KeyCode centerWineGamepadKey = KeyCode.JoystickButton1;
    public KeyCode centerFoodGamepadKey = KeyCode.JoystickButton2;
    public bool reserveEForDanceAtFireCenter = true;

    [Header("Interaction Animation")]
    public bool playInteractionAnimations = true;
    public float interactionAnimationSeconds = 2.4f;
    public float interactionArcHeight = 1.15f;
    public float heldPropScale = 0.28f;
    public bool lockPlayerDuringInteractionAnimation = false;
    [Tooltip("開啟後，送酒/送食物必須由玩家自己走到目標旁邊互動，不會再由系統自動帶路。")]
    public bool manualWalkForItemTasks = true;

    [Header("Receiver Dialogue Camera")]
    public bool focusCameraOnReceiverDialogue = true;
    public float receiverDialoguePanSeconds = 0.38f;
    public float receiverDialogueHoldSeconds = 3f;
    public float receiverDialogueReturnSeconds = 0.3f;
    public float receiverFallbackFaceHeight = 1.55f;
    public float receiverDialogueCameraDistance = 2.4f;
    [Range(0.2f, 0.6f)]
    public float receiverDialogueUpperBodyBottomRatio = 0.4f;
    public float receiverDialogueFramePadding = 1.3f;
    public float receiverDialogueMaxCameraDistance = 8f;

    [Header("Hide Player Hands During Receiver Dialogue")]
    [Tooltip("NPC 收到酒 / 食物後進入對話鏡頭時，暫時隱藏玩家手模型，避免手跑到 NPC 頭上。")]
    public bool hidePlayerHandsDuringReceiverDialogue = true;

    [Tooltip("玩家手模型 Root。留空會自動尋找名稱 Hands_Rigged。")]
    public Transform playerHandsRoot;

    [Tooltip("自動尋找玩家手模型時使用的物件名稱。")]
    public string playerHandsObjectName = "Hands_Rigged";

    [Tooltip("只關閉 Renderer，不停用 Hands_Rigged GameObject，避免影響 XR / 手部腳本。")]
    public bool hidePlayerHandsByRendererOnly = true;

    [Header("Player Hands During Dance")]
    [Tooltip("玩家加入舞圈時暫時縮小雙手，避免第一人稱手掌遮住火堆與舞者。")]
    public bool shrinkPlayerHandsDuringDance = true;

    [Range(0.35f, 0.9f)]
    public float dancePlayerHandsScaleMultiplier = 0.58f;

    [Header("Player View During Dance")]
    [Tooltip("玩家加入舞圈時只暫時抬高視角，讓相鄰舞者的手移出畫面。")]
    public bool raisePlayerViewDuringDance = true;

    [Tooltip("只套用在舞蹈期間的 Camera Offset 高度；舞蹈結束或跳過時會還原。")]
    public float dancePlayerViewHeightOffset = 1.65f;

    [Header("Receiver Thank You Motion")]
    [Tooltip("NPC 收到酒或食物後，自動做感謝動作。")]
    public bool playReceiverThankYouMotion = true;

    [Tooltip("如果 Animator 裡有 Thank / Thanks / ThankYou / Bow / Wave / Talk，優先使用現成動畫。")]
    public bool preferAnimatorThankYouMotion = true;

    [Tooltip("感謝動作長度。")]
    public float receiverThankYouMotionSeconds = 1.05f;

    [Tooltip("沒有現成動畫時的點頭角度。")]
    public float receiverThankYouNodDegrees = 11f;

    [Tooltip("沒有現成動畫時，右手會微微抬起，像收到東西後致意。")]
    public float receiverThankYouHandLiftDegrees = 18f;

    [Range(1, 2)]
    public int receiverThankYouNodCount = 1;

    [Tooltip("感謝動畫完成後回到哪個 Animator State。")]
    public string receiverThankYouReturnStateName = "Idle";

    [Header("Food Receiver Celebration Motion")]
    [Tooltip("送食物時，NPC 會優先做比較開心、像慶祝的動作；沒有的話才回退到謝謝動作。")]
    public bool foodReceiverPreferCelebrateMotion = true;

    [Tooltip("診斷保底：送食物時無視 Inspector 舊值，強制播放可見慶祝動作。先保持勾選。")]
    public bool forceFoodReceiverCelebration = true;

    [Tooltip("診斷時在 Console 印出實際收到食物的 NPC 名稱與動作 Root。")]
    public bool debugFoodReceiverCelebration = true;

    [Tooltip("送食物時的動作長度。")]
    public float foodReceiverCelebrateMotionSeconds = 1.25f;

    [Tooltip("如果 Animator 有 Celebrate / Cheer / Happy / Clap / Dance，就優先播。")]
    public bool preferAnimatorCelebrateMotionForFood = true;

    [Tooltip("沒有現成動畫時，送食物時雙手抬起的角度。")]
    public float foodReceiverCelebrateHandLiftDegrees = 28f;

    [Tooltip("沒有現成動畫時，送食物時身體起伏高度。這版預設更明顯。")]
    public float foodReceiverCelebrateBounceHeight = 0.08f;

    [Tooltip("沒有現成動畫時，整個角色左右小幅擺動角度。")]
    public float foodReceiverCelebrateBodySwayDegrees = 7f;

    [Tooltip("沒有現成動畫時，角色會短暫放大一點，讓慶祝動作一定看得見。")]
    public float foodReceiverCelebrateScalePulse = 0.035f;

    [Range(1, 3)]
    [Tooltip("送食物時點頭 / 開心節奏次數。")]
    public int foodReceiverCelebrateNodCount = 2;

    [Header("Receiver Face Player On Delivery")]
    [Tooltip("玩家交付酒或食物時，NPC 會先自然轉身面向玩家。")]
    public bool faceReceiverTowardPlayerOnDelivery = true;

    [Tooltip("NPC 轉向玩家需要的時間。")]
    public float receiverTurnToPlayerSeconds = 0.32f;

    [Tooltip("交付後維持面向玩家多久，會涵蓋謝謝聲音、慶祝動作與對話。")]
    public float receiverFacePlayerHoldSeconds = 4.2f;

    [Tooltip("互動對話鏡頭期間不要再把 NPC 轉去其他方向。")]
    public bool keepReceiverFacingPlayerDuringDialogue = true;

    [Tooltip("動作結束後是否仍保持面向玩家。")]
    public bool keepReceiverFacingPlayerAfterDelivery = true;

    [Tooltip("只有模型本身正面軸仍然相反時才調整。正常保持 0。")]
    public float receiverVisualForwardYawOffset = 0f;

    [Tooltip("優先用左右肩膀位置判斷 Humanoid 的真正正面，比模型 Root.forward 更穩。")]
    public bool autoDetectReceiverForwardFromShoulders = true;

    [Tooltip("少數模型如果正面軸剛好相反，把那些 NPC 拖進來，會自動再補 180 度。")]
    public Transform[] receiverReverseFacingTargets;

    [Header("Natural Receiver Gesture")]
    [Tooltip("不要再用跳躍/縮放假裝慶祝，改成上半身、頭部與手臂的自然動作。")]
    public bool useNaturalReceiverGesture = true;

    [Tooltip("如果 Animator 有真正的慶祝 State，可在這裡填名稱；留空就自動找 Celebrate/Cheer/Happy/Clap。")]
    public string foodReceiverCustomAnimationState = "";

    [Header("Receiver NPC Animation By Gender")]
    [Tooltip("勾選後，男 NPC 與女 NPC 會播放不同 Animator State。")]
    public bool useGenderSpecificReceiverAnimation = true;

    [Tooltip("男 NPC 收到酒 / 食物後播放的 Animator State 名稱。")]
    public string maleReceiverCustomAnimationState = "男生動作";

    [Tooltip("女 NPC 收到酒 / 食物後播放的 Animator State 名稱。")]
    public string femaleReceiverCustomAnimationState = "女生動作";

    [Tooltip("如果關閉男女分開，所有收到酒/食物的 NPC 使用同一個 Animator State。")]
    public bool useSameReceiverAnimationForAllNPCs = false;

    [Tooltip("男女不分開時共用的 State 名稱。")]
    public string allReceiverCustomAnimationState = "打招呼";

    [Tooltip("如果男女不分開且不共用，送酒 NPC 使用這個 State。")]
    public string wineReceiverCustomAnimationState = "";

    [Tooltip("如果男女不分開且不共用，送食物 NPC 使用 Food Receiver Custom Animation State。")]
    public bool useFoodReceiverCustomAnimationStateWhenSeparated = true;

    [Tooltip("Animator 動作播放多久後回 Idle。")]
    public float receiverCustomAnimationSeconds = 1.8f;

    [Tooltip("找不到指定 State 時，自動改用自然上半身感謝動作，不會完全沒反應。")]
    public bool fallbackToNaturalReceiverGesture = true;

    [Tooltip("自然感謝動作長度。")]
    public float naturalReceiverGestureSeconds = 1.7f;

    [Tooltip("收到食物時輕微鞠躬/前傾角度。")]
    public float naturalReceiverChestBowDegrees = 6f;

    [Tooltip("收到食物時點頭角度。")]
    public float naturalReceiverHeadNodDegrees = 10f;

    [Tooltip("收到食物時雙手往前抬的角度。")]
    public float naturalReceiverArmForwardDegrees = 18f;

    [Tooltip("收到食物時手肘再微微彎起。")]
    public float naturalReceiverForearmDegrees = 14f;

    [Header("Physical Wedding Delivery - Recommended")]
    [Tooltip("最佳版：玩家先走到酒/食物旁拿取，再自己走到 NPC 旁交付。完全不移動 XR Origin。")]
    public bool usePhysicalWeddingDelivery = true;
    public KeyCode physicalInteractKey = KeyCode.E;
    public KeyCode physicalInteractGamepadKey = KeyCode.JoystickButton0;
    public KeyCode physicalCancelKey = KeyCode.Q;
    public float physicalPickupRange = 3f;
    public float physicalDeliveryRange = 2.25f;
    public float physicalGiveSeconds = 0.45f;
    public Transform winePickupPoint;
    public Transform foodPickupPoint;
    [Tooltip("Use the prop positions saved in this scene instead of the legacy startup placement.")]
    public bool preserveAuthoredWeddingPropPlacement;
    private bool weddingPickupPropsReady;
    public Transform carryHoldPoint;
    public GameObject foodCarryTemplate;
    public string foodPickupObjectName = "烤魚";
    public Transform[] wineDeliveryTargets;
    public Transform[] foodDeliveryTargets;
    public Vector3 carryHoldLocalEuler = Vector3.zero;

    [Header("Delivery Target Guidance - Very Obvious")]
    public bool showDeliveryTargetMarker = true;
    [Tooltip("可選：自訂箭頭/驚嘆號 Prefab。留 None 會自動生成黃色旋轉菱形。")]
    public GameObject deliveryTargetMarkerPrefab;
    public float deliveryTargetMarkerHeight = 2.35f;
    public float deliveryTargetMarkerScale = 0.42f;
    public float deliveryTargetMarkerBobHeight = 0.16f;
    public float deliveryTargetMarkerSpinSpeed = 110f;
    public bool pulseDeliveryTargetMarker = true;
    public Color deliveryTargetMarkerColor = new Color(1f, 0.78f, 0.05f, 1f);
    public bool showDeliveryTargetNameAndDistance = true;

    [Header("Delivery Ground Arrow Path")]
    public bool showDeliveryGroundArrows;
    public int deliveryGroundArrowMaxCount = 12;
    public float deliveryGroundArrowSpacing = 2.2f;
    public float deliveryGroundArrowStartDistance = 1.2f;
    public float deliveryGroundArrowEndDistance = 1.1f;
    public float deliveryGroundArrowHeight = 0.08f;
    public float deliveryGroundArrowSize = 1.05f;
    public float deliveryGroundArrowRefreshSeconds = 0.12f;
    public float deliveryGroundArrowPulseAmount = 0.1f;
    public float deliveryGroundArrowPulseSpeed = 4.5f;
    public Color deliveryGroundArrowColor = new Color(1f, 0.82f, 0.02f, 1f);

    [Header("Delivery NPC Stationary")]
    [Tooltip("勾選後，Wine/Food Delivery Targets 裡的 NPC 不會再繞圈，會固定站著等玩家。")]
    public bool keepDeliveryTargetsStationary = true;
    [Tooltip("如果 NPC 是 DanceCirclePivot 的子物件，會把該角色 Root 從旋轉 Pivot 底下移出，保留原本世界位置。")]
    public bool detachDeliveryTargetsFromDancePivot = true;
    public string deliveryTargetIdleStateName = "Idle";

    public bool guidePlayerDuringItemInteractions = true;
    public float guidedWalkToPickupSeconds = 1.15f;
    public float guidedWalkToReceiverSeconds = 1.65f;
    public float guidedGiveSeconds = 0.55f;
    public float guidedPickupDistance = 1.15f;
    public float guidedReceiverDistance = 1.35f;
    public bool keepGuidedPlayerAboveGround = true;
    public LayerMask guidedGroundLayers = ~0;
    public float guidedGroundRaycastHeight = 25f;
    public float guidedGroundRaycastDistance = 80f;
    public float guidedGroundClearance = 0.06f;
    public float firstPersonHoldSeconds = 0.85f;
    public float carriedPropViewDistance = 0.95f;
    public float carriedPropViewRightOffset = 0.22f;
    public float carriedPropViewDownOffset = 0.05f;
    public Color winePropColor = new Color(0.45f, 0.12f, 0.08f, 1f);
    public Color foodPropColor = new Color(0.95f, 0.58f, 0.18f, 1f);

    [Header("New Police Scene Food Carry Presentation")]
    public float newPoliceSceneFoodViewDistance = 1.65f;
    public float newPoliceSceneFoodViewRightOffset = 0.3f;
    public float newPoliceSceneFoodViewDownOffset = 0.13f;
    public float newPoliceSceneFoodTargetSize = 0.72f;

    [Header("New Police Scene Pickup Location Guidance")]
    public bool showPickupLocationGuidance = true;
    public float pickupLocationRefreshSeconds = 0.15f;
    public float pickupLocationMarkerHeight = 1.65f;
    public float pickupLocationMarkerBobHeight = 0.12f;
    public float pickupLocationMarkerSpinSpeed = 80f;
    public Color winePickupLocationColor = new Color(1f, 0.28f, 0.06f, 1f);
    public Color foodPickupLocationColor = new Color(0.72f, 1f, 0.12f, 1f);

    [Header("Wine Bottle Model")]
    public GameObject wineBottleTemplate;
    public string wineBottleObjectName = "酒瓶";
    public bool hideWineBottleSourceWhileCarried = true;
    public float wineBottleTargetSize = 0.38f;
    public Vector3 wineBottleHeldEulerOffset = Vector3.zero;

    [Header("Police Entrance Fallback")]
    public bool animatePoliceEntranceWithoutTimeline = true;
    public Transform policeEntranceTarget;
    public float policeEntranceDistance = 12f;
    public float policeEntranceDuration = 4f;
    public bool rotatePoliceTowardPath = true;

    [Header("Police Rigged Run")]
    public bool animatePoliceRunBones = true;
    public float newPoliceSceneRunDuration = 2.8f;
    public float policeRunCadence = 2.45f;
    [Range(0f, 1f)] public float policeRunLegSwing = 0.62f;
    [Range(0f, 1f)] public float policeRunKneeBend = 0.55f;
    [Range(0f, 1f)] public float policeRunArmSwing = 0.58f;
    public float policeRunForwardLeanDegrees = 9f;

    [Header("Police Intrusion Staging")]
    public string primaryPoliceObjectName = "警察";
    public Transform primaryPoliceActor;
    public Transform secondaryPoliceActor;
    public bool createSecondPoliceFromPrimary = true;
    public float policePairSpacing = 1.25f;
    public float policeEntranceStaggerSeconds = 0.25f;
    public bool guidePlayerToWitnessPoint = true;
    public float witnessRunDistance = 9f;
    public float witnessRunSeconds = 1.5f;
    public float witnessLookAtHeight = 1.35f;

    [Header("Police Cinematic Camera")]
    public bool usePoliceCinematicCamera = true;
    public float policeCameraPanSeconds = 0.85f;
    public float policeCameraHoldSeconds = 0.2f;
    public float policeCameraLookHeight = 1.35f;

    [Header("New Police Scene Entrance Framing")]
    [Tooltip("Use a close front-side tracking shot so both officers stay visible while entering the wedding.")]
    public bool forceVisiblePoliceEntranceShot = true;
    public float policeVisibleShotLeadDistance = 4.8f;
    public float policeVisibleShotSideOffset = 3f;
    public float policeVisibleShotHeight = 2.65f;
    public float policeVisibleShotLookHeight = 1.25f;
    public float policeVisibleShotBlendSeconds = 0.42f;
    public float policeVisibleShotEndHoldSeconds = 0.9f;

    [Header("Police Entrance Tracking Shot")]
    [Tooltip("警察進場時，先用天空俯視鏡頭慢慢看著他們走進來。")]
    public bool usePoliceEntranceAerialIntro = true;

    [Tooltip("如果關掉天空鏡頭，才改用原本的側後方跟拍。")]
    public bool usePoliceEntranceTrackingCamera = false;

    [Tooltip("天空鏡頭高度。")]
    public float policeAerialHeight = 9.5f;

    [Tooltip("天空鏡頭略偏向山路入口的距離。")]
    public float policeAerialBackOffset = 4.2f;

    [Tooltip("天空鏡頭略偏側邊，畫面不會太正。")]
    public float policeAerialSideOffset = 1.8f;

    [Tooltip("天空鏡頭看向警察隊伍時的仰角修正。數值越大越往下看。")]
    public float policeAerialLookHeight = 1.2f;

    [Tooltip("切到天空鏡頭的速度。")]
    public float policeAerialBlendSeconds = 0.9f;

    [Tooltip("天空鏡頭會很慢地往前跟，數值越大跟得越明顯。")]
    [Range(0f, 1f)] public float policeAerialFollowStrength = 0.38f;

    [Tooltip("警察走近時，天空鏡頭會慢慢往下降並推近。")]
    public bool usePoliceAerialDescent = true;

    [Tooltip("天空鏡頭最後下降到的高度。")]
    public float policeAerialEndHeight = 4.8f;

    [Tooltip("天空鏡頭最後推近到警察後方的距離。")]
    public float policeAerialEndBackOffset = 2.6f;

    [Range(0f, 0.9f)]
    [Tooltip("警察走到整段路徑的幾成後，天空鏡頭開始明顯下降。")]
    public float policeAerialDescentStartNormalized = 0.28f;

    [Header("Police Front Reveal")]
    [Tooltip("警察走到會場後，鏡頭切到正面近景讓第一句台詞更有壓迫感。")]
    public bool usePoliceFrontReveal = true;

    public float policeFrontRevealDistance = 2.15f;
    public float policeFrontRevealHeight = 1.55f;
    public float policeFrontRevealSideOffset = 0.35f;
    public float policeFrontRevealMoveSeconds = 0.72f;
    public float policeFrontRevealHoldSeconds = 0.22f;
    public float policeFrontRevealReturnSeconds = 0.42f;

    [Tooltip("跟拍鏡頭在警察側邊的距離。")]
    public float policeTrackingSideOffset = 3.6f;

    [Tooltip("跟拍鏡頭落後警察的距離。")]
    public float policeTrackingBackOffset = 4.6f;

    [Tooltip("跟拍鏡頭高度。")]
    public float policeTrackingHeight = 1.75f;

    [Tooltip("跟拍開始時，從目前鏡頭滑到跟拍位置的速度。")]
    public float policeTrackingBlendSeconds = 0.45f;

    [Tooltip("警察進場結束後，鏡頭滑回玩家原本的劇情觀看位置。")]
    public bool returnCameraAfterPoliceEntrance = true;

    public float policeTrackingReturnSeconds = 0.7f;

    [Header("Police Natural Walk")]
    [Tooltip("優先使用角色原本 Animator 裡的 Walk 動畫，讓警察走步更自然。")]
    public bool preferAnimatorWalkForPoliceEntrance = true;

    [Tooltip("如果沒有真正的 Walk 動畫，才用程序骨架補步態。")]
    public bool useProceduralPoliceWalkFallback = true;

    [Tooltip("兩名警察不要完全同步，第二位會自然慢一點。")]
    public float policeSecondarySpeedScale = 0.94f;

    [Tooltip("走路時左右微幅開闔，畫面不會像兩個貼著滑行。")]
    public float policeNaturalLateralDrift = 0.08f;

    [Tooltip("走步節奏。若沒有真正 Walk 動畫，程序步態會依這個節奏走。")]
    public float policeWalkCadence = 1.75f;

    [Range(0f, 1f)] public float policeWalkLegSwing = 0.33f;
    [Range(0f, 1f)] public float policeWalkKneeBend = 0.26f;
    [Range(0f, 1f)] public float policeWalkArmSwing = 0.28f;
    public float policeWalkForwardLeanDegrees = 3.5f;

    [Range(0f, 1f)]
    [Tooltip("第二名警察的走路動畫從不同時間點開始，避免兩人同手同腳。")]
    public float policeSecondWalkAnimationPhase = 0.43f;

    [Tooltip("第一名警察 Walk 動畫速度。")]
    public float policeFirstWalkAnimatorSpeed = 1f;

    [Tooltip("第二名警察 Walk 動畫稍慢一點。")]
    public float policeSecondWalkAnimatorSpeed = 0.96f;

    [Header("Ceremony Cup Close Up")]
    [Tooltip("日警掃落酒杯時切到酒杯近距離特寫。")]
    public bool useCeremonyCupCloseUp = true;

    [Tooltip("酒杯特寫鏡頭與酒杯的距離。")]
    public float cupCloseUpDistance = 0.72f;

    [Tooltip("酒杯特寫鏡頭略高於酒杯的高度。")]
    public float cupCloseUpHeight = 0.24f;

    [Tooltip("切進酒杯特寫需要的時間。")]
    public float cupCloseUpMoveSeconds = 0.38f;

    [Tooltip("酒杯被打掉前先停一拍。")]
    public float cupCloseUpBeforeImpactSeconds = 0.18f;

    [Tooltip("酒杯被打掉後特寫停留時間。")]
    public float cupCloseUpAfterImpactSeconds = 0.85f;

    [Tooltip("特寫結束後回到原鏡頭的時間。")]
    public float cupCloseUpReturnSeconds = 0.42f;

    [Header("Police Incident Scene References")]
    public Transform groomActor;
    public Transform shovedVillagerActor;
    public Transform femaleVillagerActor;
    public Transform hutEntrancePoint;
    public Transform policeExitPoint;
    public Transform ceremonyCup;
    public Rigidbody ceremonyCupRigidbody;
    public Transform[] interveneVillagers;
    public Transform[] casualtyVillagers;

    [Header("Police Incident Fallback Animation")]
    public bool useFallbackIncidentAnimation = true;
    public float policeApproachWomanSeconds = 1.1f;
    public float harassmentHoldSeconds = 1.25f;
    [Tooltip("警察先把女性拖到距離火堆約多遠的位置，才顯示衝突選項。")]
    public float harassmentCornerDistanceFromFire = 70f;
    [Tooltip("警察把女性拖離火堆時至少花費的時間。")]
    public float harassmentCornerTravelSeconds = 8f;
    public float dragToHutSeconds = 4.8f;
    public float policeBatonStrikeSeconds = 1.35f;
    public float policeExitSeconds = 8f;
    public float shoveDistance = 0.9f;
    public float fallbackFallAngle = 78f;
    public string policeWalkStateName = "Walk";
    public string policeIdleStateName = "Idle";
    public string villagerFallStateName = "Fall";

    [Header("Intervene Knockout Sequence")]
    [Tooltip("選擇上前阻止後，警察緩步走到玩家面前的時間。")]
    public float policeApproachPlayerSeconds = 2.4f;

    [Tooltip("被警棍擊中後，鏡頭倒向地面的時間。")]
    public float knockoutCameraFallSeconds = 0.9f;

    [Tooltip("倒地後視點距離地面的高度。")]
    public float knockoutCameraHeightAboveGround = 0.28f;

    [Tooltip("倒地視點的側傾角度。")]
    public float knockoutCameraRollDegrees = 78f;

    [Tooltip("畫面中央暈眩圖案每秒旋轉角度。")]
    public float knockoutDizzyRotationDegreesPerSecond = 180f;

    [Range(0.1f, 0.3f)]
    [Tooltip("暈眩圖案佔螢幕寬度的比例。")]
    public float knockoutDizzyScreenWidthRatio = 0.17f;

    public string knockoutDizzyResourcePath = "Chapter1UI/KnockoutDizzy";

    [Header("Police Victim Sequence Timing")]
    [Tooltip("警察從事件中心小跑到女性族人面前的時間。")]
    public float policeJogToWomanSeconds = 1.65f;

    [Tooltip("警察抓住女性後，至少先讓玩家看到這麼久的掙扎才顯示選項。")]
    public float struggleBeforeChoiceSeconds = 3f;

    [Tooltip("沉默觀望分支中，拖往屋子的動作至少維持這麼久。")]
    public float minimumSlowDragToHutSeconds = 5.5f;

    [Tooltip("兩人進屋消失後，等待這麼久才重新出現。")]
    public float hutInteriorHoldSeconds = 5f;

    [Tooltip("進屋後多久播放女性慘叫聲。")]
    public float hutScreamDelaySeconds = 0.8f;

    [Tooltip("警察把女性從屋內拖回屋外的時間。")]
    public float dragVictimBackOutSeconds = 3.2f;

    [Tooltip("結尾兩名警察下山背影至少跟拍這麼久。")]
    public float minimumPoliceExitSeconds = 8f;

    [Header("Police Incident Ending Camera")]
    public bool frameHarassmentFromOutsideCrowd = true;
    public float incidentCameraMinimumDistance = 5.5f;
    public float incidentCameraSideRatio = 0.65f;
    public float incidentCameraHeightRatio = 0.70f;
    public bool followPoliceBacksDuringExit = true;
    public float policeExitCameraBackDistance = 5.2f;
    public float policeExitCameraHeight = 2.2f;
    public float policeExitCameraSideOffset = 0.45f;
    public float policeExitCameraLookAhead = 2.2f;
    [Range(12f, 40f)]
    [Tooltip("角色位於約 70 公尺外時，固定原住民視角使用的視野角。")]
    public float distantHarassmentFieldOfView = 20f;
    public bool stopPlayModeAfterChapterEnding = true;

    [Header("Chapter 2 Transition")]
    [Tooltip("第一章結束淡出後，自動切換到第二章。")]
    public bool loadChapter2AfterEnding = true;

    [Tooltip("第二章 Scene 名稱。留空時，自動載入 Build Profiles / Build Settings 中目前場景的下一個 Scene。")]
    public string chapter2SceneName = "";

    [Tooltip("畫面淡黑後，等待多久再切換到第二章。")]
    [Min(0f)] public float chapter2LoadDelaySeconds = 0.25f;

    [Header("Wedding Quest Skip")]
    public bool showSkipToIncidentButton = true;
    public KeyCode skipToIncidentKey = KeyCode.P;

    [Header("Police Incident Audio")]
    public AudioSource policeEventAudio;
    public AudioClip cupCrashClip;
    public AudioClip struggleClip;
    public AudioClip gunshotClip;
    public AudioClip painfulCryClip;

    [Header("Police Dialogue Voice")]
    public AudioSource policeDialogueAudio;
    [Range(0f, 1f)] public float policeDialogueVolume = 1f;
    public AudioClip policeInsultVoice;
    public AudioClip groomReplyVoice;
    [Range(0f, 2f)] public float groomReplyVolumeScale = 1.4f;
    public AudioClip femaleResistVoice;
    public AudioClip playerInterveneVoice;
    public AudioClip policeWatchCommandVoice;

    [Header("Result For Later Chapters")]
    public bool saveResultToPlayerPrefs = true;
    public string conflictChoicePrefsKey = "Chapter1_ConflictChoice";
    public string peopleInjuredPrefsKey = "Chapter1_PeopleInjured";
    public string moralePrefsKey = "Chapter1_Morale";

    private enum WeddingCarryItem
    {
        None,
        Wine,
        Food
    }

    private WeddingCarryItem carriedWeddingItem = WeddingCarryItem.None;
    private GameObject physicalCarriedProp;
    private bool physicalDeliveryAnimating;
    private bool physicalDeliveryInputConsumed;

    private GameObject activeDeliveryTargetMarker;
    private Transform activeDeliveryTarget;
    private float activeDeliveryMarkerHeight;
    private Vector3 deliveryMarkerBaseScale = Vector3.one;
    private readonly List<GameObject> activeDeliveryGroundArrows = new List<GameObject>();
    private readonly List<GameObject> alternatePickupArrows = new List<GameObject>();
    private float nextDeliveryGroundArrowRefreshTime;
    private GameObject winePickupLocationMarker;
    private GameObject foodPickupLocationMarker;
    private Transform guidedWinePickupSource;
    private Transform guidedFoodPickupSource;
    private float nextPickupLocationRefreshTime;

    private int deliveredWineCount;
    private int sharedFoodCount;
    private readonly HashSet<int> deliveredWineTargets = new HashSet<int>();
    private readonly HashSet<int> sharedFoodTargets = new HashSet<int>();
    private bool policeStartQueued;
    private int peopleInjured;
    private int morale;
    private bool danceFinished;
    private bool danceRoutineRunning;
    private bool policeSequenceStarted;
    private bool choiceResolved;
    private bool storyStarted;
    private bool waitingForChoice;
    private bool chapterCompleted;
    private bool chapter2TransitionStarted;
    private bool freeExplorationUnlocked;
    private bool explorationTimerRunning;
    private bool explorationTimerFinished;
    private Chapter1VictimResistanceMotion victimResistanceMotion;
    private Chapter1PoliceIncidentMotion harassingPoliceMotion;
    private Chapter1PoliceIncidentMotion batonPoliceMotion;
    private bool playerKnockedOut;
    private bool knockoutDizzyVisible;
    private bool loggedMissingKnockoutDizzy;
    private float knockoutDizzyRotationDegrees;
    private Texture2D knockoutDizzyTexture;
    private Vector3 knockoutCameraPosition;
    private Quaternion knockoutCameraRotation;
    private Transform endingCameraView;
    private Chapter1CinematicCameraPoseLock endingCameraPoseLock;
    private List<Behaviour> endingCameraTrackedPoseDrivers;
    private Renderer[] endingHiddenHandRenderers;
    private bool[] endingHiddenHandRendererStates;
    private Transform incidentCameraView;
    private Chapter1CinematicCameraPoseLock incidentCameraPoseLock;
    private List<Behaviour> incidentCameraTrackedPoseDrivers;
    private Renderer[] incidentHiddenHandRenderers;
    private bool[] incidentHiddenHandRendererStates;
    private Vector3 policeWitnessViewPosition;
    private Quaternion policeWitnessViewRotation;
    private bool hasPoliceWitnessViewPose;
    private Camera witnessZoomCamera;
    private float witnessOriginalFieldOfView;
    private bool witnessZoomApplied;
    private bool loggedMissingHutScream;
    private Transform scaledDanceHandsRoot;
    private Vector3 originalDanceHandsLocalScale;
    private bool danceHandsScaleApplied;
    private Transform raisedDanceViewOffset;
    private Vector3 originalDanceViewOffsetLocalPosition;
    private bool danceViewHeightApplied;
    // Cached once per incident so camera visibility checks stay inexpensive.
    private Renderer[] incidentOcclusionRenderers;
    private readonly List<Renderer> incidentShotHiddenRenderers =
        new List<Renderer>();
    private bool startPoliceWhenDanceEnds;
    private bool autoInteractionsCreated;
    private float explorationTimerRemaining;
    private ConflictChoice lastChoice;
    private Vector3 policeOriginalPosition;
    private Quaternion policeOriginalRotation;
    private bool hasPoliceOriginalTransform;
    private GameObject runtimeSecondPolice;
    private Quaternion wineBottleUprightOffset = Quaternion.identity;
    private readonly List<Chapter1CircleDancer> weddingCrowdDancers = new List<Chapter1CircleDancer>();
    private readonly List<Chapter1NpcGrounding> weddingNpcGrounders = new List<Chapter1NpcGrounding>();
    private readonly Dictionary<int, DeliveryNpcAuthoredTransform> deliveryNpcAuthoredTransforms =
        new Dictionary<int, DeliveryNpcAuthoredTransform>();
    private bool weddingCircleConfigured;
    private bool weddingPlayerSlotActive;
    private float weddingPlayerGapAngleRadians;

    private string fallbackSpeaker = "";
    private string fallbackLine = "";
    private float fallbackLineUntil;
    private string missionText = "";
    private string choiceQuestion = "";
    private const string InterveneChoiceLabel = "左手Ｘ　上前阻止";
    private const string WatchChoiceAction = "沉默觀望";
    private const string WatchChoiceLabel = "右手Ａ　" + WatchChoiceAction;
    private readonly ChapterVRButtons choiceButtons = new ChapterVRButtons();
    private Coroutine clearMissionRoutine;
    private bool clearMissionWhenPlayerMoves;
    private string movementSensitiveMissionText = "";
    private Vector3 temporaryMissionStartPlayerPosition;
    private bool interactionAnimationRunning;
    private bool openingStoryPlaying;
    private bool cinematicStoryPlaying;
    private bool tensionAudioHasStarted;
    private readonly HashSet<AudioSource> capturedWeddingAudioSources = new HashSet<AudioSource>();
    private readonly HashSet<Transform> incidentPoliceScaleAdjusted = new HashSet<Transform>();

    private GUIStyle hudBoxStyle;
    private GUIStyle hudTitleStyle;
    private GUIStyle hudBodyStyle;
    private GUIStyle hudButtonStyle;
    private GUIStyle timerBoxStyle;
    private GUIStyle timerTitleStyle;
    private GUIStyle timerNumberStyle;
    private GUIStyle centerMenuStyle;
    private GUIStyle winePickupIndicatorStyle;
    private GUIStyle foodPickupIndicatorStyle;
    private GameObject worldPromptObject;
    private TextMesh worldPromptText;

    private readonly string[] villagerTalkLines =
    {
        "今晚一定要喝醉！",
        "願祖靈庇佑新人。",
        "火堆亮起來，祖靈會看見我們的歌聲。",
        "今天是新人的日子，先把煩惱放在山路外吧。"
    };

    private int talkLineIndex;

    private sealed class DeliveryNpcAuthoredTransform
    {
        public Transform actorRoot;
        public Transform parent;
        public int siblingIndex;
        public Vector3 worldPosition;
        public Quaternion worldRotation;
        public Vector3 localScale;
    }

    private void Awake()
    {
        if (openWeddingWineJars != null)
            foreach (var jar in openWeddingWineJars)
            {
                if (!jar) continue;
                if (!weddingClay && jar.TryGetComponent(out MeshRenderer pottery)) weddingClay = pottery.sharedMaterial;
                Chapter1CupWine.FillOpenJar(jar.transform, jarWineMaterial);
            }
        PrepareChapterPresentation();
        if (autoFindMissingReferences)
        {
            AutoFindReferences();
        }

        RepairInteractionHudRuntimeDefaults();
        CaptureDeliveryTaskNpcOriginalTransforms();
        PrepareDeliveryTaskNPCs();
        EnsureWeddingVocalsReference();
        ApplyWeddingMusicVolume();
        ApplyWeddingVocalsVolume();

        if (choiceUI != null)
        {
            choiceUI.HideInstant();
            choiceUI.Bind(this);
        }

        if (policeGroup != null)
        {
            policeOriginalPosition = policeGroup.transform.position;
            policeOriginalRotation = policeGroup.transform.rotation;
            hasPoliceOriginalTransform = true;
            policeGroup.SetActive(false);
            Debug.Log("[Chapter1] Police group hidden at start: " + policeGroup.name);
        }
        else
        {
            Debug.LogWarning("[Chapter1] Police group is not assigned.");
        }
    }

    private void Start()
    {
        PrepareSceneryDetail();
        ReplaceUnreliableWeddingDancers();
        EnsureWeddingCrowdDancers();
        EnsureNewPoliceSceneNpcGrounding();
        PrepareDeliveryTaskNPCs();
        StartCoroutine(RepairWeddingPickupPropsAfterSceneReady());
        StartCoroutine(RefreshWeddingDancerSizingAfterAnimatorUpdate());

        if (autoStartOnAwake || autoBeginStoryIfControllerExists)
        {
            BeginChapter();
        }
        else
        {
            // 如果不播放開場故事，就直接進入自由探索。
            if (saveResultToPlayerPrefs) Chapter2StoryMemory.BeginChapter();
            openingStoryPlaying = false;
            StageWeddingHosts();
            SetMission("自由探索婚禮：與族人交談、幫新郎送酒，或靠近舞圈加入舞蹈。");
            UnlockFreeExploration();
            if (weddingElder) InvitePlayerToHelp();
            SetPlayerControl(true);
        }
    }

    private void Update()
    {
        if (ChapterExitMenu.BlocksInput) return;
        if (knockoutDizzyVisible)
        {
            knockoutDizzyRotationDegrees = Mathf.Repeat(
                knockoutDizzyRotationDegrees
                    + Time.deltaTime * knockoutDizzyRotationDegreesPerSecond,
                360f);
        }

        if (debugStartDanceWithJ && Input.GetKeyDown(KeyCode.J))
        {
            Debug.Log("[Chapter1] Debug J key pressed.");
#if UNITY_EDITOR
            bool originalRequireWineBeforeDance = requireWineBeforeDance;
            bool originalRequireWeddingTasks = requireWineAndFoodBeforeDance;
            requireWineBeforeDance = false;
            requireWineAndFoodBeforeDance = false;
            JoinDance(null, playerRoot);
            requireWineBeforeDance = originalRequireWineBeforeDance;
            requireWineAndFoodBeforeDance = originalRequireWeddingTasks;
#else
            JoinDance(null, playerRoot);
#endif
        }

        if (skipToIncidentKey != KeyCode.None
            && Input.GetKeyDown(skipToIncidentKey))
        {
            Debug.Log("[Chapter1] Skip key pressed: " + skipToIncidentKey + ".");
            SkipWeddingTasksToPoliceIncident();
        }

        if (waitingForChoice && allowChoiceHotkeys)
        {
            // PC 鍵盤：1 = 上前阻止，2 = 沉默觀望。
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            {
                ChooseIntervene();
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            {
                ChooseWatch();
            }
        }

        // Keep sampling between panels so a held button cannot choose the next option.
        UpdateVRChoiceInput();
        UpdateDanceRhythm();

        physicalDeliveryInputConsumed = false;
        UpdatePhysicalWeddingDelivery();
        UpdateDeliveryTargetGuidance();
        UpdatePickupLocationGuidance();
        UpdateCenterInteractionInput();
        UpdateExplorationTimer();
        UpdateTemporaryMissionMovementClear();
        UpdateWorldInteractionPrompt();

        if (!tensionAudioHasStarted
            && tensionAmbience != null
            && tensionAmbience.isPlaying)
        {
            // Timeline / 其他腳本先啟動恐怖音效時，也立刻抓當下其他正在播放的 AudioSource。
            StartTensionAudioAndStopDrums();
        }
    }

    private void LateUpdate()
    {
        UpdateSceneryDetail();
        UpdateDancePalms();
        UpdatePendingGuestSpeech();
        if (physicalCarriedProp && !physicalDeliveryAnimating && IsFreeExplorationActive())
            PlacePhysicalCarriedProp();
        UpdateChapterPresentation();
        if (tensionAudioHasStarted)
        {
            StopWeddingVocalsHard();
            return;
        }

        if (!policeSequenceStarted)
        {
            if (lockWeddingMusicVolumeUntilPolice)
            {
                ApplyWeddingMusicVolume();
            }

            if (lockWeddingVocalsVolumeUntilPolice)
            {
                ApplyWeddingVocalsVolume();
            }
        }
    }

    private void EnsureWeddingVocalsReference()
    {
        if (weddingVocals != null)
        {
            return;
        }

        GameObject vocalsObject = GameObject.Find("WeddingVocals");
        if (vocalsObject != null)
        {
            weddingVocals = vocalsObject.GetComponent<AudioSource>();
        }
    }

    private void ApplyWeddingMusicVolume()
    {
        if (weddingAmbience == null)
        {
            return;
        }

        float target = Mathf.Clamp01(weddingMusicVolume);
        if (!duckWeddingSongDuringSpeech) { weddingAmbience.volume = target; return; }
        bool speaking = (receiverSpeechSource && receiverSpeechSource.isPlaying)
            || (chineseSpeech && chineseSpeech.Output && chineseSpeech.Output.isPlaying)
            || (policeDialogueAudio && policeDialogueAudio.isPlaying);
        if (speaking) target *= .42f;
        weddingAmbience.volume = Mathf.MoveTowards(weddingAmbience.volume, target,
            (speaking ? 1.4f : .65f) * Time.unscaledDeltaTime);
    }

    private void ApplyWeddingVocalsVolume()
    {
        if (weddingVocals == null)
        {
            return;
        }

        weddingVocals.volume = Mathf.Clamp01(weddingVocalsVolume);
        weddingVocals.loop = true;
        weddingVocals.spatialBlend = 0f;
    }

    private bool IsPoliceAudioAllowed(AudioSource source)
    {
        if (source == null)
        {
            return false;
        }

        return source == tensionAmbience
            || source == heartbeatAudio
            || source == policeEventAudio
            || source == policeDialogueAudio
            || source == hutInteriorAudio
            || (chineseSpeech && source == chineseSpeech.Output);
    }

    private void EnsureTensionAmbienceReference()
    {
        if (tensionAmbience != null)
        {
            return;
        }

        GameObject tensionObject = GameObject.Find("TensionBGN");
        if (tensionObject != null)
        {
            tensionAmbience = tensionObject.GetComponent<AudioSource>();
        }
    }

    private void CaptureCurrentlyPlayingWeddingAudio()
    {
        capturedWeddingAudioSources.Clear();

        AudioSource[] allSources =
            FindObjectsOfType<AudioSource>(true);

        for (int i = 0; i < allSources.Length; i++)
        {
            AudioSource source = allSources[i];

            if (source == null
                || IsPoliceAudioAllowed(source)
                || !source.isPlaying)
            {
                continue;
            }

            capturedWeddingAudioSources.Add(source);

            string clipName =
                source.clip != null
                    ? source.clip.name
                    : "(PlayOneShot / no main clip)";

            Debug.Log(
                "[Chapter1 AudioCapture] 捕捉並鎖定："
                + source.gameObject.name
                + " / Clip="
                + clipName);
        }

        // 保底：你場景中已知的 WeddingVocals 也一定加入。
        GameObject knownWeddingVocals =
            GameObject.Find("WeddingVocals");

        if (knownWeddingVocals != null)
        {
            AudioSource knownSource =
                knownWeddingVocals.GetComponent<AudioSource>();

            if (knownSource != null
                && !IsPoliceAudioAllowed(knownSource))
            {
                capturedWeddingAudioSources.Add(knownSource);
            }
        }

        if (weddingVocals != null
            && !IsPoliceAudioAllowed(weddingVocals))
        {
            capturedWeddingAudioSources.Add(weddingVocals);
        }

        if (weddingAmbience != null
            && !IsPoliceAudioAllowed(weddingAmbience))
        {
            capturedWeddingAudioSources.Add(weddingAmbience);
        }

        Debug.Log(
            "[Chapter1 AudioCapture] 總共鎖定 "
            + capturedWeddingAudioSources.Count
            + " 個恐怖音效開始前正在播放的 AudioSource。");
    }

    private void StopCapturedWeddingAudioHard()
    {
        foreach (AudioSource source in capturedWeddingAudioSources)
        {
            if (source == null)
            {
                continue;
            }

            source.Stop();
            source.mute = true;
            source.volume = 0f;
            source.loop = false;
            source.playOnAwake = false;
        }
    }

    private void StopWeddingVocalsHard()
    {
        // 保留舊方法名稱，讓其他程式碼不用改。
        // 現在實際上會停止「恐怖音效開始前所有正在播放的婚禮 AudioSource」。
        StopCapturedWeddingAudioHard();
    }

    private void StartTensionAudioAndStopDrums()
    {
        EnsureTensionAmbienceReference();

        if (!tensionAudioHasStarted)
        {
            // 關鍵：先抓「這一刻所有正在播放的聲音」。
            // 不管真正鼓聲物件叫什麼，只要恐怖音效開始前它正在播，就會被抓到。
            CaptureCurrentlyPlayingWeddingAudio();
        }

        tensionAudioHasStarted = true;

        // Keep the police entrance source out of the wedding-audio stop list,
        // including when P jumps directly into the incident.
        capturedWeddingAudioSources.Remove(tensionAmbience);

        // 同一幀全部 Stop + Mute。
        StopCapturedWeddingAudioHard();

        if (tensionAmbience != null)
        {
            if (!tensionAmbience.gameObject.activeSelf)
            {
                tensionAmbience.gameObject.SetActive(true);
            }
            tensionAmbience.enabled = true;
            tensionAmbience.mute = false;
            tensionAmbience.loop = true;
            tensionAmbience.playOnAwake = false;
            tensionAmbience.spatialBlend = 0f;
            tensionAmbience.pitch = 1f;
            tensionAmbience.volume = Mathf.Clamp01(tensionMusicTargetVolume);

            if (!tensionAmbience.isPlaying)
            {
                tensionAmbience.Play();
            }
        }
        else
        {
            Debug.LogWarning(
                "[Chapter1 AudioCapture] Tension Ambience 沒有指定。");
        }
    }

    private void OnGUI()
    {
        if (doorwayStaged) { DrawDoorwayHud(); return; }
        if (!showFallbackHud)
        {
            DrawKnockoutDizzyEffect();
            return;
        }

        EnsureHudStyles();

        // 開場期間只顯示字幕，不顯示任務 HUD。
        if (openingStoryPlaying)
        {
            if (dialogueUI == null)
            {
                DrawFallbackDialogue();
            }

            DrawKnockoutDizzyEffect();

            return;
        }

        // 自動劇情過場：隱藏一般遊戲 HUD，保留滿版畫面與字幕。
        if (cinematicStoryPlaying && hideGameplayHudDuringCinematic)
        {
            DrawCinematicLetterbox();

            if (dialogueUI == null)
            {
                DrawFallbackDialogue();
            }

            DrawKnockoutDizzyEffect();

            return;
        }

        if (showExplorationTimer && explorationTimerRunning)
        {
            DrawExplorationTimer();
        }

        DrawSkipToIncidentButton();

        if (!weddingElder) DrawPickupLocationIndicators();

        // 舊場景沒有婚宴的場景提示時，才使用底部的備援操作框。
        if (!weddingElder && ShouldShowCenterInteractionMenu())
        {
            DrawCenterInteractionMenu();
        }

        // 有正式 DialogueUI 時不重複畫 fallback 字幕。
        if (dialogueUI == null)
        {
            DrawFallbackDialogue();
        }

        if (waitingForChoice && choiceUI == null)
        {
            float width = Mathf.Min(Screen.width - 40f, 620f);
            float height = 178f;
            float bottomClearance = 122f;
            float choiceY = Mathf.Min(
                Screen.height * 0.61f,
                Screen.height - height - bottomClearance);
            Rect box = new Rect(
                (Screen.width - width) * 0.5f,
                Mathf.Max(20f, choiceY),
                width,
                height);

            GUI.Box(box, GUIContent.none, hudBoxStyle);

            GUI.Label(
                new Rect(box.x + 24f, box.y + 18f, box.width - 48f, 36f),
                choiceQuestion,
                hudTitleStyle);

            Rect optionA =
                new Rect(box.x + 24f, box.y + 68f, box.width - 48f, 40f);

            Rect optionB =
                new Rect(box.x + 24f, box.y + 116f, box.width - 48f, 40f);

            if (GUI.Button(optionA, InterveneChoiceLabel, hudButtonStyle))
            {
                PlayChapterUiClick();
                ChooseIntervene();
            }

            if (GUI.Button(optionB, WatchChoiceLabel, hudButtonStyle))
            {
                PlayChapterUiClick();
                ChooseWatch();
            }
        }

        DrawKnockoutDizzyEffect();
    }

    private void OnDisable()
    {
        GameLanguageSettings.Changed -= ClearGuestSpeech;
        ClearGuestSpeech();
        if (playerDanceRoutine != null)
        {
            StopCoroutine(playerDanceRoutine);
            playerDanceRoutine = null;
            danceRoutineRunning = false;
            ReturnToDanceEntrance();
            SetWeddingPlayerSlotActive(false);
            RestoreDancePlayerHandsScale();
            RestoreDancePlayerViewHeight();
            if (fadeCanvas) { fadeCanvas.alpha = 0f; fadeCanvas.blocksRaycasts = false; }
            if (IsFreeExplorationActive()) SetPlayerControl(true);
        }
        StopDanceRhythm();
        if (dancePanel) dancePanel.gameObject.SetActive(false);
        if (chapterObjective) chapterObjective.transform.parent.gameObject.SetActive(false);
        if (wineHint != null) wineHint.canvas.gameObject.SetActive(false);
        if (foodHint != null) foodHint.canvas.gameObject.SetActive(false);
        if (danceHint != null) danceHint.canvas.gameObject.SetActive(false);
        if (groomName) groomName.gameObject.SetActive(false);
        if (brideName) brideName.gameObject.SetActive(false);
        if(chineseSpeech)chineseSpeech.Stop();
        if (doorwayWatchActive) StopAllCoroutines();
        CleanupDoorwayWatch();
        if (doorwayVignette != null) { Destroy(doorwayVignette); doorwayVignette = null; }
        knockoutDizzyVisible = false;
        ReleaseIncidentCameraLock();
        ReleaseEndingCameraLock();
        RestoreDancePlayerHandsScale();
        RestoreDancePlayerViewHeight();
        RestoreIncidentShotOccluders();
        RestoreWitnessCameraFieldOfView();
    }

    private bool ShouldShowSkipToIncidentButton()
    {
        return showSkipToIncidentButton && !HasWeddingWorldPrompts && CanSkipWeddingTasks();
    }

    private bool CanSkipWeddingTasks()
    {
        return IsFreeExplorationActive() && !AreWineAndFoodTasksComplete() && !openingStoryPlaying
            && !danceRoutineRunning && !interactionAnimationRunning && !physicalDeliveryAnimating;
    }

    private void DrawSkipToIncidentButton()
    {
        if (!ShouldShowSkipToIncidentButton())
        {
            return;
        }

        float width = Mathf.Clamp(Screen.width * 0.18f, 190f, 260f);
        float height = 46f;
        float y = showExplorationTimer && explorationTimerRunning ? 98f : 20f;
        Rect buttonRect = new Rect(Screen.width - width - 20f, y, width, height);

        GUIStyle style = new GUIStyle(hudButtonStyle);
        style.alignment = TextAnchor.MiddleCenter;
        style.fontStyle = FontStyle.Bold;
        if (GUI.Button(buttonRect, "跳過送餐，前往舞圈", style))
        {
            SkipWeddingTasksToPoliceIncident();
        }
    }

    private void DrawCinematicLetterbox()
    {
        if (!showCinematicLetterbox)
        {
            return;
        }

        float barHeight =
            Screen.height
            * Mathf.Clamp(
                cinematicLetterboxHeightRatio,
                0.04f,
                0.25f);

        Color previousColor = GUI.color;
        GUI.color = Color.black;

        GUI.DrawTexture(
            new Rect(0f, 0f, Screen.width, barHeight),
            Texture2D.whiteTexture);

        GUI.DrawTexture(
            new Rect(
                0f,
                Screen.height - barHeight,
                Screen.width,
                barHeight),
            Texture2D.whiteTexture);

        GUI.color = previousColor;
    }

    private void ShowKnockoutDizzyEffect()
    {
        if (knockoutDizzyTexture == null
            && !string.IsNullOrWhiteSpace(knockoutDizzyResourcePath))
        {
            knockoutDizzyTexture = Resources.Load<Texture2D>(
                knockoutDizzyResourcePath);
        }

        knockoutDizzyRotationDegrees = 0f;
        knockoutDizzyVisible = knockoutDizzyTexture != null;
        if (!knockoutDizzyVisible && !loggedMissingKnockoutDizzy)
        {
            loggedMissingKnockoutDizzy = true;
            Debug.LogWarning(
                "[Chapter1] Missing knockout dizzy texture at Resources/"
                + knockoutDizzyResourcePath + ".");
        }
    }

    private void DrawKnockoutDizzyEffect()
    {
        if (!knockoutDizzyVisible || knockoutDizzyTexture == null)
        {
            return;
        }

        float width = Mathf.Clamp(
            Screen.width * knockoutDizzyScreenWidthRatio,
            150f,
            300f);
        float aspect = knockoutDizzyTexture.height > 0
            ? (float)knockoutDizzyTexture.width / knockoutDizzyTexture.height
            : 1.75f;
        float height = width / Mathf.Max(0.5f, aspect);
        Rect effectRect = new Rect(
            (Screen.width - width) * 0.5f,
            (Screen.height - height) * 0.5f,
            width,
            height);

        Matrix4x4 previousMatrix = GUI.matrix;
        Color previousColor = GUI.color;
        GUI.color = Color.white;
        GUIUtility.RotateAroundPivot(
            knockoutDizzyRotationDegrees,
            effectRect.center);
        GUI.DrawTexture(
            effectRect,
            knockoutDizzyTexture,
            ScaleMode.ScaleToFit,
            true);
        GUI.matrix = previousMatrix;
        GUI.color = previousColor;
    }

    private void DrawFallbackDialogue()
    {
        if (Time.time >= fallbackLineUntil || (string.IsNullOrEmpty(fallbackSpeaker) && string.IsNullOrEmpty(fallbackLine)))
        {
            return;
        }

        float width = Mathf.Min(Screen.width - 40f, 720f);
        bool showSpeaker = !string.IsNullOrWhiteSpace(fallbackSpeaker);
        float height = showSpeaker ? 96f : 72f;
        Rect box = new Rect(
            (Screen.width - width) * 0.5f,
            Screen.height - height - 24f,
            width,
            height);

        GUI.Box(box, GUIContent.none, hudBoxStyle);

        if (showSpeaker)
        {
            GUI.Label(
                new Rect(box.x + 20f, box.y + 12f, box.width - 40f, 24f),
                fallbackSpeaker,
                hudTitleStyle);
        }

        GUI.Label(
            new Rect(
                box.x + 20f,
                box.y + (showSpeaker ? 39f : 13f),
                box.width - 40f,
                46f),
            fallbackLine,
            hudBodyStyle);
    }

    public void BeginChapter()
    {
        if (storyStarted)
        {
            return;
        }

        storyStarted = true;
        if (saveResultToPlayerPrefs) Chapter2StoryMemory.BeginChapter();
        openingStoryPlaying = true;
        cinematicStoryPlaying = false;
        tensionAudioHasStarted = false;
        capturedWeddingAudioSources.Clear();

        if (physicalCarriedProp != null)
        {
            Destroy(physicalCarriedProp);
            physicalCarriedProp = null;
        }
        carriedWeddingItem = WeddingCarryItem.None;
        physicalDeliveryAnimating = false;
        physicalDeliveryInputConsumed = false;
        ClearDeliveryTargetMarker();
        SetWeddingNpcGrounding(true);

        weddingDeliveriesSkipped = false;
        deliveredWineCount = 0;
        sharedFoodCount = 0;
        deliveredWineTargets.Clear();
        sharedFoodTargets.Clear();
        policeStartQueued = false;
        peopleInjured = 0;
        morale = 0;
        danceFinished = false;
        policeSequenceStarted = false;
        choiceResolved = false;
        waitingForChoice = false;
        chapterCompleted = false;
        freeExplorationUnlocked = false;
        explorationTimerRunning = false;
        explorationTimerFinished = false;
        startPoliceWhenDanceEnds = false;
        explorationTimerRemaining = Mathf.Max(1f, explorationDurationSeconds);

        // 開場故事開始前先清掉所有遊戲 HUD / 提示，避免畫面同時塞滿任務與互動資訊。
        missionText = "";
        fallbackSpeaker = "";
        fallbackLine = "";
        fallbackLineUntil = 0f;
        SetWorldInteractionPromptVisible(false);

        if (choiceUI != null)
        {
            choiceUI.HideInstant();
        }

        if (dialogueUI != null)
        {
            dialogueUI.HideInstant();
        }

        SetPlayerControl(false);
        StartCoroutine(BeginChapterRoutine());
    }

    private IEnumerator BeginChapterRoutine()
    {
        openingStoryPlaying = true;
        SetPlayerControl(false);
        SetWorldInteractionPromptVisible(false);

        if (openingSequence)
        {
            if (fadeCanvas) fadeCanvas.alpha = 1f;
            // Present a full black frame before revealing the hosts.
            yield return null;
            StageWeddingHosts();
            yield return new WaitForSeconds(.2f);
            yield return RevealWedding();
        }
        else
        {
            yield return Fade(1f, 0f, 1.2f);
        }

        if (openingSequence && Chapter1StorySubtitleBridge.Instance)
            Chapter1StorySubtitleBridge.Instance.HideImmediate();
        if (dialogueUI != null)
        {
            dialogueUI.HideInstant();
        }

        fallbackSpeaker = "";
        fallbackLine = "";
        fallbackLineUntil = 0f;

        if (weddingAmbience != null && !weddingAmbience.isPlaying)
        {
            ApplyWeddingMusicVolume();
            weddingAmbience.loop = true;
            weddingAmbience.Play();
        }

        EnsureWeddingVocalsReference();
        if (weddingVocals && weddingVocals.clip && weddingVocals.isActiveAndEnabled)
        {
            ApplyWeddingVocalsVolume();
            weddingVocals.playOnAwake = false;

            if (!weddingVocals.isPlaying)
            {
                weddingVocals.Play();
            }
        }

        openingStoryPlaying = false;

        FillWeddingCup(ResolvePhysicalPickupPoint(true));

        // 到這裡才正式開始自由探索：先完成婚禮任務，再進入導火線事件。
        UnlockFreeExploration();
        SetPlayerControl(true);
        if (weddingElder) InvitePlayerToHelp();
        else ShowLine(
            "新郎",
            "朋友，今晚人多。跟著橘紅色標記拿酒送給賓客，再跟著黃綠色標記把食物分給族人；忙完再到舞圈一起跳吧。",
            6f);
        UpdateWeddingQuestMission();
    }

    private void UnlockFreeExploration()
    {
        if (freeExplorationUnlocked)
        {
            return;
        }

        freeExplorationUnlocked = true;
        EnsureDanceInteractionFallback();
        CreateMissingExplorationInteractions();

        if (usePhysicalWeddingDelivery)
        {
            DisableLegacyItemTaskInteractables();
        }

        StartExplorationTimer();
    }

    private void StartExplorationTimer()
    {
        if (!useExplorationTimer)
        {
            UpdateWeddingQuestMission();
            return;
        }

        explorationTimerRemaining = Mathf.Max(1f, explorationDurationSeconds);
        explorationTimerFinished = false;
        explorationTimerRunning = true;
        startPoliceWhenDanceEnds = false;
        UpdateWeddingQuestMission();
    }

    private void UpdateExplorationTimer()
    {
        if (!explorationTimerRunning || explorationTimerFinished || policeSequenceStarted)
        {
            return;
        }

        if (pauseCountdownDuringDance && danceRoutineRunning)
        {
            return;
        }

        explorationTimerRemaining -= Time.deltaTime;

        if (explorationTimerRemaining > 0f)
        {
            return;
        }

        explorationTimerRemaining = 0f;
        explorationTimerFinished = true;
        explorationTimerRunning = false;

        // 倒數只結束自由探索，不會跳過婚禮任務。之後用地面箭頭
        // 依序帶玩家取得物品、完成交付，最後前往舞圈。
        if (requireAllWeddingTasksBeforePolice)
        {
            showPickupLocationGuidance = true;
            showDeliveryGroundArrows = true;
            UpdateWeddingQuestMission();
            if (!weddingElder) ShowLine("系統", "自由探索時間結束，請跟著地面箭頭完成婚禮任務。", 4f);
            TryStartPoliceAfterWeddingTasks();
            return;
        }

        if (danceRoutineRunning)
        {
            startPoliceWhenDanceEnds = true;
            return;
        }

        StartPoliceSequence();
    }

    private void DrawExplorationTimer()
    {
        float width = 168f;
        float height = 68f;
        float x = Screen.width - width - 20f;
        float y = 20f;

        Rect box = new Rect(x, y, width, height);
        GUI.Box(box, GUIContent.none, timerBoxStyle);

        GUI.Label(
            new Rect(x + 14f, y + 7f, width - 28f, 22f),
            explorationTimerTitle,
            timerTitleStyle);

        GUI.Label(
            new Rect(x + 14f, y + 27f, width - 28f, 32f),
            FormatTimer(explorationTimerRemaining),
            timerNumberStyle);
    }

    private string FormatTimer(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(seconds));
        int minutes = totalSeconds / 60;
        int remainingSeconds = totalSeconds % 60;
        return minutes.ToString("00") + ":" + remainingSeconds.ToString("00");
    }

    private void UpdateCenterInteractionInput()
    {
        if (danceRoutineRunning || !ShouldAllowCenterInteractionInput())
        {
            return;
        }

        // 實體送酒/送食物模式會先吃掉 E，避免交付同時誤觸舞蹈。
        if (usePhysicalWeddingDelivery && physicalDeliveryInputConsumed)
        {
            return;
        }

        if (CanUseDanceInteraction() && IsPlayerNearFireCenter())
        {
            JoinDance(null, playerRoot);
            return;
        }
        if (AreWineAndFoodTasksComplete()) return;

        if (usePhysicalWeddingDelivery)
        {
            // 最佳版不再使用遠端 R/T 自動送達。
            if (IsCenterActionPressed(centerWineKey, centerWineAltKey, centerWineGamepadKey))
            {
                ShowLine("任務", "請先拿起酒杯，再把酒送給有標記的賓客。", 2.6f);
            }
            else if (IsCenterActionPressed(centerFoodKey, centerFoodAltKey, centerFoodGamepadKey))
            {
                ShowLine("任務", "請先拿起烤魚，再把魚送給有標記的族人。", 2.6f);
            }
            return;
        }

        if (IsCenterActionPressed(centerWineKey, centerWineAltKey, centerWineGamepadKey))
        {
            if (manualWalkForItemTasks)
            {
                ShowLine("任務", "請自己走到送酒目標旁邊，靠近後送酒。", 2.4f);
            }
            else
            {
                DeliverWine("賓客", FindNextInteractionTarget(true));
            }
        }
        else if (IsCenterActionPressed(centerFoodKey, centerFoodAltKey, centerFoodGamepadKey))
        {
            if (manualWalkForItemTasks)
            {
                ShowLine("任務", "請自己走到分享食物的族人旁邊，靠近後分享食物。", 2.4f);
            }
            else
            {
                ShareFood("族人", FindNextInteractionTarget(false));
            }
        }
    }

    private void UpdatePhysicalWeddingDelivery()
    {
        if (danceRoutineRunning || !usePhysicalWeddingDelivery || !IsFreeExplorationActive() || policeSequenceStarted || waitingForChoice)
        {
            return;
        }

        if (physicalDeliveryAnimating || interactionAnimationRunning)
        {
            return;
        }

        if ((IsKeyPressed(physicalCancelKey) || weddingReturnPressed) && carriedWeddingItem != WeddingCarryItem.None)
        {
            CancelPhysicalCarry();
            physicalDeliveryInputConsumed = true;
            return;
        }

        KeyCode resolvedPhysicalInteractKey =
            physicalInteractKey == KeyCode.None ? KeyCode.E : physicalInteractKey;

        bool interactPressed =
            weddingPrimaryPressed || IsKeyPressed(resolvedPhysicalInteractKey)
            || IsKeyPressed(physicalInteractGamepadKey);

        if (!interactPressed)
        {
            return;
        }

        // 兩項送餐完成後，玩家可以直接走進舞圈。
        if (carriedWeddingItem == WeddingCarryItem.None
            && AreWineAndFoodTasksComplete()
            && !danceFinished
            && !danceRoutineRunning)
        {
            return;
        }

        physicalDeliveryInputConsumed = true;

        if (carriedWeddingItem == WeddingCarryItem.None)
        {
            TryPickupPhysicalWeddingItem();
            return;
        }

        bool isWine = carriedWeddingItem == WeddingCarryItem.Wine;
        Transform receiver = GetDesignatedPhysicalDeliveryTarget(isWine);

        if (receiver == null)
        {
            ShowLine(
                "系統",
                isWine
                    ? "尚未設定下一位送酒 NPC。請設定 Wine Delivery Targets。"
                    : "尚未設定下一位分享食物 NPC。請設定 Food Delivery Targets。",
                2.8f);
            return;
        }

        float receiverDistance =
            GetFlatDistance(GetCurrentPlayerPosition(), receiver.position);

        if (receiverDistance > Mathf.Max(0.5f, physicalDeliveryRange))
        {
            if (weddingElder) return;
            ShowLine(
                "任務",
                "目標：" + receiver.name
                + "　距離約 " + receiverDistance.ToString("0.0") + "m"
                + "\n請走到頭上有黃色標記的 NPC 旁邊按右手 A 交付。",
                2.6f);
            return;
        }

        StartCoroutine(CompletePhysicalWeddingDelivery(receiver, isWine));
    }

    private void TryPickupPhysicalWeddingItem()
    {
        if (weddingElder)
        {
            WeddingAction action = NearbyWeddingAction();
            if (action == WeddingAction.TakeWine || action == WeddingAction.TakeFood)
                PickupPhysicalWeddingItem(action == WeddingAction.TakeWine);
            return;
        }
        bool wineComplete = deliveredWineCount >= Mathf.Max(1, wineTargetCount);
        bool foodComplete = sharedFoodCount >= Mathf.Max(1, foodTargetCount);

        if (wineComplete && foodComplete)
        {
            ShowLine("任務", "送酒與分享食物都完成了，去舞圈加入舞蹈吧。", 2.3f);
            return;
        }

        Transform wineSource = ResolvePhysicalPickupPoint(true);
        Transform foodSource = ResolvePhysicalPickupPoint(false);

        Vector3 playerPosition = GetCurrentPlayerPosition();
        float wineDistance = wineSource != null
            ? GetPhysicalPickupDistance(wineSource, playerPosition)
            : float.MaxValue;
        float foodDistance = foodSource != null
            ? GetPhysicalPickupDistance(foodSource, playerPosition)
            : float.MaxValue;

        // 如果 Inspector 的 Food Pickup Point 指錯/太遠，
        // 但玩家眼前有「烤魚、魚、食物」等物件，優先使用最近的食物。
        if (!foodComplete)
        {
            Transform nearbyFood = FindBestScenePickupByKeywords(
                "烤魚", "魚", "食物", "烤肉", "food", "fish", "meat");

            if (nearbyFood != null)
            {
                float nearbyFoodDistance =
                    GetPhysicalPickupDistance(nearbyFood, playerPosition);

                if (foodSource == null
                    || nearbyFoodDistance + 0.35f < foodDistance)
                {
                    foodSource = nearbyFood;
                    foodPickupPoint = nearbyFood;
                    foodDistance = nearbyFoodDistance;
                }
            }
        }

        bool canPickupWine = !wineComplete && wineSource != null && wineDistance <= Mathf.Max(0.5f, physicalPickupRange);
        bool canPickupFood = !foodComplete && foodSource != null && foodDistance <= Mathf.Max(0.5f, physicalPickupRange);

        if (!canPickupWine && !canPickupFood)
        {
            if (!wineComplete && wineSource == null)
            {
                ShowLine("系統", "尚未指定 Wine Pickup Point。請在 Inspector 把酒瓶/酒甕位置拖進去。", 3f);
                return;
            }

            if (!foodComplete && foodSource == null)
            {
                ShowLine("系統", "尚未指定 Food Pickup Point。請在 Inspector 把食物位置拖進去。", 3f);
                return;
            }

            string distanceHint = "";
            if (!wineComplete && wineSource != null && wineDistance < float.MaxValue)
            {
                distanceHint = "（離酒約 " + wineDistance.ToString("0.0") + "m）";
            }
            else if (!foodComplete && foodSource != null && foodDistance < float.MaxValue)
            {
                distanceHint = "（離食物約 " + foodDistance.ToString("0.0") + "m）";
            }

            ShowLine(
                "任務",
                (!wineComplete && !foodComplete
                    ? "再靠近酒或食物一點，然後按右手 A 拿取。"
                    : (!wineComplete ? "再靠近酒一點，然後按右手 A 拿取。" : "再靠近食物一點，然後按右手 A 拿取。"))
                    + distanceHint,
                2.5f);
            return;
        }

        bool pickupWine = canPickupWine && (!canPickupFood || wineDistance <= foodDistance);
        PickupPhysicalWeddingItem(pickupWine);
    }

    private void PickupPhysicalWeddingItem(bool isWine)
    {
        if (physicalCarriedProp != null)
        {
            Destroy(physicalCarriedProp);
            physicalCarriedProp = null;
        }

        carriedWeddingItem = isWine ? WeddingCarryItem.Wine : WeddingCarryItem.Food;
        physicalCarriedProp = CreatePhysicalCarryProp(isWine);
        RefreshDeliveryTargetMarker();

        if (physicalCarriedProp == null)
        {
            carriedWeddingItem = WeddingCarryItem.None;
            ShowLine("系統", "拿取物件建立失敗。", 2f);
            return;
        }

        PlacePhysicalCarriedProp();
        if (isWine && winePickupPoint) PickupItem.NotifyPickedUp(winePickupPoint.gameObject);

        if (weddingElder)
        {
            UpdateWeddingQuestMission();
            return;
        }

        SetTemporaryMission(
            isWine
                ? "手上：酒　走到賓客旁，按右手 A 交付，右手 B 放回。"
                : "手上：食物　走到族人旁，按右手 A 交付，右手 B 放回。",
            4f);
    }

    private GameObject CreatePhysicalCarryProp(bool isWine)
    {
        if (isWine && weddingElder && bambooCupModel)
        {
            return CreatePlayerCup();
        }
        if (!isWine && foodCarryTemplate != null)
        {
            if (weddingElder && fishHandMesh) return CreatePlayerFish();
            GameObject food = Instantiate(foodCarryTemplate);
            food.name = "Chapter1_Food_PhysicalCarry";
            food.SetActive(true);
            PrepareHeldProp(food);
            FitNewPoliceSceneHeldFood(food);
            return food;
        }

        GameObject prop = CreateHeldProp(isWine);
        if (prop != null)
        {
            prop.name = isWine ? "Chapter1_Wine_PhysicalCarry" : "Chapter1_Food_PhysicalCarry";
            PrepareHeldProp(prop);
        }
        return prop;
    }

    private void PlacePhysicalCarriedProp()
    {
        if (physicalCarriedProp == null)
        {
            return;
        }

        if (carryHoldPoint != null && !(weddingTracking && weddingTracking.HasHeadset && playerCarryHand))
        {
            physicalCarriedProp.transform.position = carryHoldPoint.position;
            physicalCarriedProp.transform.rotation = carryHoldPoint.rotation * Quaternion.Euler(carryHoldLocalEuler);
            return;
        }

        Transform view = GetPlayerViewTransform();
        if (view == null)
        {
            return;
        }
        if (weddingElder && playerCarryHand)
        {
            PositionWeddingGrip(view, carriedWeddingItem == WeddingCarryItem.Wine ? Vector3.up * CupGripHeight : Vector3.zero);
            return;
        }

        physicalCarriedProp.transform.position = GetCarriedPropPosition();

        if (carriedWeddingItem == WeddingCarryItem.Wine)
        {
            Vector3 horizontalView = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            if (horizontalView.sqrMagnitude < 0.001f)
            {
                horizontalView = Vector3.forward;
            }

            Quaternion viewYaw = Quaternion.LookRotation(horizontalView.normalized, Vector3.up);
            physicalCarriedProp.transform.rotation =
                FirstCupPending ? viewYaw : viewYaw * wineBottleUprightOffset * Quaternion.Euler(wineBottleHeldEulerOffset);
        }
        else
        {
            physicalCarriedProp.transform.rotation =
                Quaternion.LookRotation(view.forward, Vector3.up) * Quaternion.Euler(carryHoldLocalEuler);
        }
    }

    private IEnumerator CompletePhysicalWeddingDelivery(Transform receiver, bool isWine)
    {
        if (receiver == null || physicalCarriedProp == null)
        {
            yield break;
        }

        physicalDeliveryAnimating = true;
        Transform actor = GetDeliveryActorRoot(receiver);
        var fishPlate = weddingElder && !isWine && playerCarryHand ? PrepareFishPlate(actor) : null;
        var cupReceiver = isWine && (receiver == weddingBride || actor == weddingBride) ? bridePose
            : isWine && receiver == weddingElder && FirstCupPending ? elderPose : null;
        if (cupReceiver && !cupReceiver.CanHoldCup) cupReceiver = null;
        bool bridalToast = cupReceiver && cupReceiver == bridePose;
        if (weddingElder) StartCoroutine(HoldWeddingConversationPosition(receiver, fishPlate,
            isWine && weddingBride && (actor == weddingBride || receiver == weddingBride)));

        // 一交付就讓真正收到物品的 NPC 自然轉過來面向玩家，
        // 並在謝謝 / 慶祝 / 對話期間持續保持這個方向。
        if (faceReceiverTowardPlayerOnDelivery)
        {
            StartCoroutine(
                HoldReceiverFacingPlayerRoutine(
                    receiver,
                    Mathf.Max(
                        receiverFacePlayerHoldSeconds,
                        receiverDialogueHoldSeconds + 1.1f)));
        }

        GameObject prop = physicalCarriedProp;
        if (fishPlate) yield return ServeFishOnPlate(prop.transform, fishPlate);
        if (cupReceiver)
        {
            cupReceiver.Face(GetReceiverVisualForward(receiver));
            if (bridalToast && weddingBride.GetComponentInChildren<Chapter1WeddingFishPlate>() is Chapter1WeddingFishPlate plate)
                plate.RightHandHoldsCup = true;
            cupReceiver.BeginCupReception();
        }
        if (bridalToast)
        {
            Transform eye = GetPlayerViewTransform();
            for (float time = 0f; time < .38f; time += Time.deltaTime)
            {
                cupReceiver.ReachForCup(.52f * Mathf.SmoothStep(0f, 1f, time / .38f));
                if (eye && playerCarryHand) PositionWeddingGrip(eye, Vector3.up * CupGripHeight);
                yield return null;
            }
        }
        if (weddingTracking) weddingTracking.Release(prop.transform);
        if (playerCarryHand)
        {
            playerCarryHand.SetActive(false);
            Destroy(playerCarryHand);
            playerCarryHand = null;
        }
        Vector3 start = prop.transform.position;
        Vector3 end = receiver.position + Vector3.up * 1.05f;
        Transform receivingHand = weddingElder && !isWine
            ? Chapter1WeddingRigBones.Resolve(receiver.GetComponentInChildren<Animator>(), HumanBodyBones.RightHand, "R_Hand", "RightHand")
            : null;
        Vector3 originalScale = prop.transform.localScale;
        float duration = Mathf.Max(bridalToast ? .48f : .15f, physicalGiveSeconds);
        Quaternion passingRotation = prop.transform.rotation;
        float elapsed = 0f;

        while (!fishPlate && elapsed < duration && prop != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (cupReceiver)
            {
                cupReceiver.ReachForCup(bridalToast ? Mathf.Lerp(.52f, 1f, t) : t);
                end = cupReceiver.CupGrip;
                if (bridalToast) prop.transform.rotation = Quaternion.Slerp(passingRotation,
                    Quaternion.LookRotation(cupReceiver.Forward, Vector3.up), t);
                prop.transform.localScale = Vector3.Lerp(originalScale, Vector3.one * (cupReceiver.HeldCupHeight / PlayerCupHeight), t);
            }
            else if (receivingHand) end = receivingHand.position;
            Vector3 p = Vector3.Lerp(start, end, t);
            p.y += Mathf.Sin(t * Mathf.PI) * 0.08f;
            prop.transform.position = p;
            yield return null;
        }

        if (cupReceiver && prop != null)
            cupReceiver.AcceptCup(prop.transform);
        else if (prop != null)
        {
            Destroy(prop);
        }

        physicalCarriedProp = null;
        carriedWeddingItem = WeddingCarryItem.None;
        ClearDeliveryTargetMarker();

        // 任務計數沿用原本已經測通的 DeliverWine / ShareFood，
        // 但暫時關掉舊動畫，避免又生成第二個酒瓶/食物。
        bool oldPlayInteractionAnimations = playInteractionAnimations;
        playInteractionAnimations = false;

        // 物理交付模式最保險的觸發點：
        // 這裡的 receiver 就是玩家眼前真正收到物品的 NPC。
        if (!cupReceiver && !fishPlate) StartCoroutine(
            PlayReceiverUniversalAnimationRoutine(
                receiver,
                isWine));

        if (isWine)
        {
            DeliverWine(receiver.name, receiver);
        }
        else
        {
            ShareFood(receiver.name, receiver);
        }

        playInteractionAnimations = oldPlayInteractionAnimations;
        physicalDeliveryAnimating = false;
    }

    private void CancelPhysicalCarry()
    {
        if (physicalCarriedProp != null)
        {
            Destroy(physicalCarriedProp);
            physicalCarriedProp = null;
        }

        carriedWeddingItem = WeddingCarryItem.None;
        physicalDeliveryAnimating = false;
        ClearDeliveryTargetMarker();
        UpdateWeddingQuestMission();
    }

    private Transform ResolvePhysicalPickupPoint(bool isWine)
    {
        if (isWine)
        {
            // Wine Pickup Point 必須是「場景裡的物件」，不能是 Project 裡的 Prefab 資產。
            if (IsValidScenePickupTransform(winePickupPoint))
            {
                return winePickupPoint;
            }

            winePickupPoint = null;

            if (wineBottleTemplate != null
                && wineBottleTemplate.scene.IsValid()
                && wineBottleTemplate.activeInHierarchy)
            {
                winePickupPoint = wineBottleTemplate.transform;
                return winePickupPoint;
            }

            string requestedName =
                string.IsNullOrWhiteSpace(wineBottleObjectName)
                    ? "酒瓶"
                    : wineBottleObjectName.Trim();

            Transform found = FindBestScenePickupByKeywords(
                requestedName,
                "酒瓶",
                "酒",
                "wine",
                "bottle",
                "酒甕");

            if (found != null)
            {
                winePickupPoint = found;
                return winePickupPoint;
            }

            // 最後保底：如果酒就在婚禮火堆附近，但物件命名太特殊，
            // 仍允許玩家到舞圈/火堆附近按 E 測試流程。
            if (danceCenter != null)
            {
                return danceCenter;
            }

            return null;
        }

        if (IsValidScenePickupTransform(foodPickupPoint))
        {
            return foodPickupPoint;
        }

        foodPickupPoint = null;

        Transform foodFound = FindBestScenePickupByKeywords(
            string.IsNullOrWhiteSpace(foodPickupObjectName) ? "食物" : foodPickupObjectName.Trim(),
            "食物",
            "烤肉",
            "烤魚",
            "魚",
            "food",
            "meat",
            "fish",
            "pig");

        if (foodFound != null)
        {
            foodPickupPoint = foodFound;
            return foodPickupPoint;
        }

        // 舊場景保留舞圈保底；新版警察場景必須等到真正食物解析完成，
        // 否則綠色標記會在載入第一幀短暫跳到火堆中央。
        if (danceCenter != null && !IsNewPoliceScene())
        {
            return danceCenter;
        }

        return null;
    }

    private bool IsValidScenePickupTransform(Transform candidate)
    {
        return candidate != null
            && candidate.gameObject != null
            && candidate.gameObject.scene.IsValid()
            && candidate.gameObject.activeInHierarchy
            // Runtime guidance and carried visuals must never become pickup sources.
            && candidate != transform
            && !candidate.IsChildOf(transform)
            && (physicalCarriedProp == null
                || (candidate != physicalCarriedProp.transform
                    && !candidate.IsChildOf(physicalCarriedProp.transform)));
    }

    private Transform FindBestScenePickupByKeywords(params string[] keywords)
    {
        Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        Transform best = null;
        float bestDistance = float.MaxValue;
        Vector3 playerPosition = GetCurrentPlayerPosition();

        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform candidate = allTransforms[i];
            if (!IsValidScenePickupTransform(candidate))
            {
                continue;
            }

            string candidateName = candidate.name;
            if (string.IsNullOrWhiteSpace(candidateName))
            {
                continue;
            }

            bool nameMatched = false;
            for (int k = 0; k < keywords.Length; k++)
            {
                string keyword = keywords[k];
                if (string.IsNullOrWhiteSpace(keyword))
                {
                    continue;
                }

                if (candidateName.IndexOf(
                    keyword,
                    System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    nameMatched = true;
                    break;
                }
            }

            if (!nameMatched)
            {
                continue;
            }

            float distance =
                GetPhysicalPickupDistance(
                    candidate,
                    playerPosition);

            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best;
    }

    private readonly List<Renderer> pickupDistanceRenderers = new List<Renderer>();

    private float GetPhysicalPickupDistance(Transform source, Vector3 playerPosition)
    {
        if (source == null)
        {
            return float.MaxValue;
        }

        source.GetComponentsInChildren(true, pickupDistanceRenderers);
        float bestDistance = float.MaxValue;
        bool foundRenderer = false;

        for (int i = 0; i < pickupDistanceRenderers.Count; i++)
        {
            Renderer renderer = pickupDistanceRenderers[i];
            if (renderer == null || !renderer.enabled)
            {
                continue;
            }

            foundRenderer = true;

            // 距離取「模型表面最近點」，所以就算 Pivot/Root 在很遠的位置，
            // 玩家站在烤魚旁邊仍然會被判定為靠近。
            Vector3 closestPoint = renderer.bounds.ClosestPoint(playerPosition);
            float distance = GetFlatDistance(playerPosition, closestPoint);

            if (distance < bestDistance)
            {
                bestDistance = distance;
            }
        }

        if (foundRenderer)
        {
            return bestDistance;
        }

        return GetFlatDistance(playerPosition, source.position);
    }

    private Vector3 GetPhysicalPickupWorldPosition(Transform source)
    {
        if (source == null)
        {
            return GetCurrentPlayerPosition();
        }

        Renderer[] renderers = source.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        Bounds combinedBounds = new Bounds(source.position, Vector3.zero);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
            {
                continue;
            }

            if (!hasBounds)
            {
                combinedBounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                combinedBounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds ? combinedBounds.center : source.position;
    }

    private Transform GetDesignatedPhysicalDeliveryTarget(bool isWine)
    {
        Transform[] targets = isWine ? wineDeliveryTargets : foodDeliveryTargets;
        HashSet<int> completedTargets = isWine ? deliveredWineTargets : sharedFoodTargets;

        if (targets == null || targets.Length == 0)
        {
            return null;
        }

        for (int i = 0; i < targets.Length; i++)
        {
            Transform candidate = targets[i];
            if (candidate == null)
            {
                continue;
            }

            if (completedTargets.Contains(candidate.GetInstanceID()))
            {
                continue;
            }

            return candidate;
        }

        return null;
    }

    private void RefreshDeliveryTargetMarker()
    {
        bool showGroundArrows = ShouldShowDeliveryGroundArrows();
        if ((!showDeliveryTargetMarker && !showGroundArrows)
            || carriedWeddingItem == WeddingCarryItem.None)
        {
            ClearDeliveryTargetMarker();
            return;
        }

        Transform target = GetDesignatedPhysicalDeliveryTarget(
            carriedWeddingItem == WeddingCarryItem.Wine);

        if (target == null)
        {
            ClearDeliveryTargetMarker();
            return;
        }

        if (activeDeliveryTarget == target
            && (!showDeliveryTargetMarker || activeDeliveryTargetMarker != null))
        {
            RefreshDeliveryGroundArrows(true);
            return;
        }

        ClearDeliveryTargetMarker();
        activeDeliveryTarget = target;

        if (keepDeliveryTargetsStationary)
        {
            StopDeliveryTargetNPC(target);
        }

        if (showDeliveryTargetMarker && deliveryTargetMarkerPrefab != null)
        {
            activeDeliveryTargetMarker = Instantiate(deliveryTargetMarkerPrefab);
        }
        else if (showDeliveryTargetMarker)
        {
            activeDeliveryTargetMarker = GameObject.CreatePrimitive(PrimitiveType.Cube);

            Collider markerCollider = activeDeliveryTargetMarker.GetComponent<Collider>();
            if (markerCollider != null)
            {
                Destroy(markerCollider);
            }

            Renderer markerRenderer = activeDeliveryTargetMarker.GetComponent<Renderer>();
            if (markerRenderer != null && markerRenderer.material != null)
            {
                Material material = markerRenderer.material;

                if (material.HasProperty("_BaseColor"))
                {
                    material.SetColor("_BaseColor", deliveryTargetMarkerColor);
                }

                if (material.HasProperty("_Color"))
                {
                    material.SetColor("_Color", deliveryTargetMarkerColor);
                }

                if (material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", deliveryTargetMarkerColor * 2.2f);
                }
            }

            activeDeliveryTargetMarker.transform.rotation =
                Quaternion.Euler(45f, 45f, 45f);
        }

        if (activeDeliveryTargetMarker != null)
        {
            activeDeliveryTargetMarker.name = "DeliveryTargetMarker_" + target.name;
            activeDeliveryMarkerHeight = deliveryTargetMarkerHeight;
            if (weddingElder && TryGetReceiverHeadBonePosition(target, out Vector3 head))
            {
                // The wedding cast has different authored scales. Keep the label above the recipient.
                activeDeliveryMarkerHeight = Mathf.Max(deliveryTargetMarkerHeight, (head.y - target.position.y) * 1.15f);
            }
            deliveryMarkerBaseScale =
                Vector3.one * Mathf.Max(0.08f, deliveryTargetMarkerScale);
            activeDeliveryTargetMarker.transform.localScale = deliveryMarkerBaseScale;
        }

        RefreshDeliveryGroundArrows(true);
    }

    private void UpdateDeliveryTargetGuidance()
    {
        bool showGroundArrows = ShouldShowDeliveryGroundArrows();
        bool showTaskArrows = ShouldShowTaskGroundGuidance();
        if ((weddingElder && WeddingActionPlaying)
            || (!showDeliveryTargetMarker && !showGroundArrows && !showTaskArrows)
            || policeSequenceStarted
            || !IsFreeExplorationActive())
        {
            ClearDeliveryTargetMarker();
            return;
        }

        if (carriedWeddingItem == WeddingCarryItem.None)
        {
            if (!showTaskArrows)
            {
                ClearDeliveryTargetMarker();
                return;
            }

            Transform target = GetTaskGuidanceTarget();
            if (target == null)
            {
                ClearDeliveryTargetMarker();
                return;
            }

            if (activeDeliveryTargetMarker != null)
            {
                Destroy(activeDeliveryTargetMarker);
                activeDeliveryTargetMarker = null;
            }

            activeDeliveryTarget = target;
            RefreshDeliveryGroundArrows(false);
            return;
        }

        Transform expectedTarget =
            GetDesignatedPhysicalDeliveryTarget(
                carriedWeddingItem == WeddingCarryItem.Wine);

        if (expectedTarget == null)
        {
            ClearDeliveryTargetMarker();
            return;
        }

        if (activeDeliveryTarget != expectedTarget
            || (showDeliveryTargetMarker && activeDeliveryTargetMarker == null))
        {
            RefreshDeliveryTargetMarker();
        }

        if (activeDeliveryTarget == null)
        {
            return;
        }

        RefreshDeliveryGroundArrows(false);

        if (activeDeliveryTargetMarker != null)
        {
            float bob =
                Mathf.Sin(Time.time * 3.2f)
                * Mathf.Max(0f, deliveryTargetMarkerBobHeight);

            activeDeliveryTargetMarker.transform.position =
                activeDeliveryTarget.position
                + Vector3.up * (activeDeliveryMarkerHeight + bob);

            activeDeliveryTargetMarker.transform.Rotate(
                Vector3.up,
                deliveryTargetMarkerSpinSpeed * Time.deltaTime,
                Space.World);

            if (pulseDeliveryTargetMarker)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.16f;
                activeDeliveryTargetMarker.transform.localScale =
                    deliveryMarkerBaseScale * pulse;
            }
            else
            {
                activeDeliveryTargetMarker.transform.localScale =
                    deliveryMarkerBaseScale;
            }
        }
    }

    private bool ShouldShowDeliveryGroundArrows()
    {
        return showDeliveryGroundArrows || IsNewPoliceScene();
    }

    private bool ShouldShowTaskGroundGuidance()
    {
        return (explorationTimerFinished || (weddingElder && weddingPickupPropsReady && showDeliveryGroundArrows))
            && IsFreeExplorationActive()
            && !AreWeddingTasksComplete();
    }

    private Transform GetTaskGuidanceTarget()
    {
        if (deliveredWineCount < Mathf.Max(1, wineTargetCount))
        {
            return ResolvePhysicalPickupPoint(true);
        }

        if (sharedFoodCount < Mathf.Max(1, foodTargetCount))
        {
            return ResolvePhysicalPickupPoint(false);
        }

        if (!danceFinished)
        {
            return danceCenter != null ? danceCenter : GetDanceCenter();
        }

        return null;
    }

    private void RefreshDeliveryGroundArrows(bool force)
    {
        bool taskGuidance = ShouldShowTaskGroundGuidance();
        if ((!ShouldShowDeliveryGroundArrows() && !taskGuidance)
            || activeDeliveryTarget == null
            || (carriedWeddingItem == WeddingCarryItem.None && !taskGuidance))
        {
            ClearDeliveryGroundArrows();
            return;
        }

        if (!force && Time.unscaledTime < nextDeliveryGroundArrowRefreshTime)
        {
            return;
        }

        nextDeliveryGroundArrowRefreshTime =
            Time.unscaledTime + Mathf.Max(0.03f, deliveryGroundArrowRefreshSeconds);

        PositionGroundArrows(activeDeliveryGroundArrows, activeDeliveryTarget);
        bool bothAvailable = weddingElder && carriedWeddingItem == WeddingCarryItem.None
            && deliveredWineCount < Mathf.Max(1, wineTargetCount) && sharedFoodCount < Mathf.Max(1, foodTargetCount);
        PositionGroundArrows(alternatePickupArrows, bothAvailable ? ResolvePhysicalPickupPoint(false) : null);
    }

    private void PositionGroundArrows(List<GameObject> arrows, Transform target)
    {
        if (!target)
        {
            SetDeliveryGroundArrowCount(arrows, 0);
            return;
        }
        Vector3 playerPosition = GetCurrentPlayerPosition();
        Vector3 targetPosition = target.position;
        if (carriedWeddingItem == WeddingCarryItem.None && (target == winePickupPoint || target == foodPickupPoint))
            targetPosition = GetPhysicalPickupWorldPosition(target);
        Vector3 flatDirection = targetPosition - playerPosition;
        flatDirection.y = 0f;

        float distance = flatDirection.magnitude;
        float startDistance = Mathf.Max(0.25f, deliveryGroundArrowStartDistance);
        float endDistance = Mathf.Max(0.25f, deliveryGroundArrowEndDistance);
        float usableDistance = distance - startDistance - endDistance;

        if (flatDirection.sqrMagnitude < 0.01f || usableDistance <= 0f)
        {
            SetDeliveryGroundArrowCount(arrows, 0);
            return;
        }

        flatDirection.Normalize();
        float spacing = Mathf.Max(0.6f, deliveryGroundArrowSpacing);
        int arrowCount = Mathf.Clamp(
            Mathf.FloorToInt(usableDistance / spacing) + 1,
            1,
            Mathf.Max(1, deliveryGroundArrowMaxCount));

        SetDeliveryGroundArrowCount(arrows, arrowCount);

        Quaternion arrowRotation = Quaternion.LookRotation(flatDirection, Vector3.up);
        float pulseAmount = Mathf.Clamp(deliveryGroundArrowPulseAmount, 0f, 0.35f);
        float baseSize = Mathf.Max(0.35f, deliveryGroundArrowSize);

        for (int i = 0; i < arrowCount; i++)
        {
            GameObject arrow = arrows[i];
            float pathDistance = arrowCount == 1
                ? startDistance + usableDistance * 0.5f
                : startDistance + usableDistance * i / (arrowCount - 1f);
            Vector3 arrowPosition = playerPosition + flatDirection * pathDistance;

            if (TryGetTerrainGroundY(arrowPosition, out float terrainGroundY))
            {
                arrowPosition.y = terrainGroundY + deliveryGroundArrowHeight;
            }
            else if (TryGetPhysicsGroundY(null, arrowPosition, out float physicsGroundY))
            {
                arrowPosition.y = physicsGroundY + deliveryGroundArrowHeight;
            }
            else
            {
                float pathProgress = Mathf.Clamp01(pathDistance / Mathf.Max(0.01f, distance));
                arrowPosition.y = Mathf.Lerp(playerPosition.y, targetPosition.y, pathProgress)
                    + deliveryGroundArrowHeight;
            }

            float phase = Time.unscaledTime * Mathf.Max(0f, deliveryGroundArrowPulseSpeed) - i * 0.42f;
            float pulse = 1f + Mathf.Sin(phase) * pulseAmount;
            arrow.transform.SetPositionAndRotation(arrowPosition, arrowRotation);
            arrow.transform.localScale = Vector3.one * (baseSize * pulse);
        }
    }

    private void SetDeliveryGroundArrowCount(List<GameObject> arrows, int count)
    {
        int safeCount = Mathf.Max(0, count);

        while (arrows.Count < safeCount)
        {
            arrows.Add(CreateDeliveryGroundArrow(arrows.Count + 1));
        }

        for (int i = 0; i < arrows.Count; i++)
        {
            GameObject arrow = arrows[i];
            if (arrow != null)
            {
                arrow.SetActive(i < safeCount);
            }
        }
    }

    private GameObject CreateDeliveryGroundArrow(int index)
    {
        GameObject arrowRoot = new GameObject("DeliveryGroundArrow_" + index);
        arrowRoot.transform.SetParent(transform, true);

        CreateDeliveryGroundArrowPart(
            arrowRoot.transform,
            "Shaft",
            new Vector3(0f, 0f, -0.16f),
            new Vector3(0.22f, 0.045f, 0.76f),
            Quaternion.identity);
        CreateDeliveryGroundArrowPart(
            arrowRoot.transform,
            "HeadLeft",
            new Vector3(-0.15f, 0f, 0.31f),
            new Vector3(0.2f, 0.05f, 0.55f),
            Quaternion.Euler(0f, 45f, 0f));
        CreateDeliveryGroundArrowPart(
            arrowRoot.transform,
            "HeadRight",
            new Vector3(0.15f, 0f, 0.31f),
            new Vector3(0.2f, 0.05f, 0.55f),
            Quaternion.Euler(0f, -45f, 0f));

        return arrowRoot;
    }

    private void CreateDeliveryGroundArrowPart(
        Transform parent,
        string partName,
        Vector3 localPosition,
        Vector3 localScale,
        Quaternion localRotation)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = localRotation;
        part.transform.localScale = localScale;

        Collider partCollider = part.GetComponent<Collider>();
        if (partCollider != null)
        {
            Destroy(partCollider);
        }

        Renderer partRenderer = part.GetComponent<Renderer>();
        if (partRenderer == null || partRenderer.material == null)
        {
            return;
        }

        Material material = partRenderer.material;
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", deliveryGroundArrowColor);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", deliveryGroundArrowColor);
        }

        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", deliveryGroundArrowColor * 2.4f);
        }
    }

    private void ClearDeliveryGroundArrows()
    {
        foreach (GameObject arrow in alternatePickupArrows)
            if (arrow) Destroy(arrow);
        alternatePickupArrows.Clear();
        for (int i = 0; i < activeDeliveryGroundArrows.Count; i++)
        {
            if (activeDeliveryGroundArrows[i] != null)
            {
                Destroy(activeDeliveryGroundArrows[i]);
            }
        }

        activeDeliveryGroundArrows.Clear();
        nextDeliveryGroundArrowRefreshTime = 0f;
    }

    private void ClearDeliveryTargetMarker()
    {
        if (activeDeliveryTargetMarker != null)
        {
            Destroy(activeDeliveryTargetMarker);
            activeDeliveryTargetMarker = null;
        }

        ClearDeliveryGroundArrows();
        activeDeliveryTarget = null;
    }

    private bool ShouldShowPickupLocationGuidance()
    {
        return showPickupLocationGuidance && IsNewPoliceScene() && weddingPickupPropsReady;
    }

    private void UpdatePickupLocationGuidance()
    {
        bool shouldShow = ShouldShowPickupLocationGuidance()
            && IsFreeExplorationActive()
            && (!weddingElder || !WeddingGuidanceQuiet)
            && !policeSequenceStarted
            && !waitingForChoice
            && !physicalDeliveryAnimating
            && carriedWeddingItem == WeddingCarryItem.None;

        if (!shouldShow)
        {
            SetPickupLocationMarkersVisible(false, false);
            return;
        }

        bool wineComplete = deliveredWineCount >= Mathf.Max(1, wineTargetCount);
        bool foodComplete = sharedFoodCount >= Mathf.Max(1, foodTargetCount);

        if (Time.unscaledTime >= nextPickupLocationRefreshTime)
        {
            nextPickupLocationRefreshTime =
                Time.unscaledTime + Mathf.Max(0.05f, pickupLocationRefreshSeconds);

            guidedWinePickupSource = wineComplete
                ? null
                : ResolvePhysicalPickupPoint(true);
            guidedFoodPickupSource = foodComplete
                ? null
                : ResolvePhysicalPickupPoint(false);

            UpdatePickupLocationMarker(
                ref winePickupLocationMarker,
                guidedWinePickupSource,
                "WinePickupLocationMarker",
                winePickupLocationColor,
                !wineComplete);
            UpdatePickupLocationMarker(
                ref foodPickupLocationMarker,
                guidedFoodPickupSource,
                "FoodPickupLocationMarker",
                foodPickupLocationColor,
                !foodComplete);
        }

        AnimatePickupLocationMarker(winePickupLocationMarker, 0f);
        AnimatePickupLocationMarker(foodPickupLocationMarker, 1.7f);
    }

    private void UpdatePickupLocationMarker(
        ref GameObject marker,
        Transform source,
        string markerName,
        Color markerColor,
        bool taskIncomplete)
    {
        if (!taskIncomplete || source == null)
        {
            if (marker != null)
            {
                marker.SetActive(false);
            }
            return;
        }

        if (marker == null)
        {
            marker = CreatePickupLocationMarker(markerName, markerColor);
        }

        Vector3 markerPosition = GetPhysicalPickupWorldPosition(source);
        if (TryGetTerrainGroundY(markerPosition, out float terrainGroundY))
        {
            markerPosition.y = terrainGroundY + 0.07f;
        }
        else if (TryGetPhysicsGroundY(source, markerPosition, out float physicsGroundY))
        {
            markerPosition.y = physicsGroundY + 0.07f;
        }
        else
        {
            markerPosition.y = source.position.y + 0.07f;
        }

        marker.transform.position = markerPosition;
        marker.SetActive(true);
    }

    private GameObject CreatePickupLocationMarker(string markerName, Color markerColor)
    {
        GameObject marker = new GameObject(markerName);
        marker.transform.SetParent(transform, true);

        CreatePickupLocationMarkerPart(
            marker.transform,
            "GroundDisc",
            PrimitiveType.Cylinder,
            new Vector3(0f, 0.025f, 0f),
            new Vector3(0.72f, 0.025f, 0.72f),
            Quaternion.identity,
            markerColor,
            1.8f);

        float beaconHeight = Mathf.Max(0.8f, pickupLocationMarkerHeight);
        float beamLength = Mathf.Max(0.45f, beaconHeight - 0.32f);
        CreatePickupLocationMarkerPart(
            marker.transform,
            "Beam",
            PrimitiveType.Cylinder,
            new Vector3(0f, beamLength * 0.5f, 0f),
            new Vector3(0.055f, beamLength * 0.5f, 0.055f),
            Quaternion.identity,
            markerColor,
            2.3f);

        CreatePickupLocationMarkerPart(
            marker.transform,
            "Beacon",
            PrimitiveType.Cube,
            new Vector3(0f, beaconHeight, 0f),
            Vector3.one * 0.34f,
            Quaternion.Euler(45f, 45f, 45f),
            markerColor,
            2.8f);

        return marker;
    }

    private void CreatePickupLocationMarkerPart(
        Transform parent,
        string partName,
        PrimitiveType primitiveType,
        Vector3 localPosition,
        Vector3 localScale,
        Quaternion localRotation,
        Color markerColor,
        float emissionMultiplier)
    {
        GameObject part = GameObject.CreatePrimitive(primitiveType);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = localRotation;
        part.transform.localScale = localScale;

        Collider partCollider = part.GetComponent<Collider>();
        if (partCollider != null)
        {
            Destroy(partCollider);
        }

        Renderer partRenderer = part.GetComponent<Renderer>();
        if (partRenderer == null || partRenderer.material == null)
        {
            return;
        }

        Material material = partRenderer.material;
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", markerColor);
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", markerColor);
        }

        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", markerColor * emissionMultiplier);
        }
    }

    private void AnimatePickupLocationMarker(GameObject marker, float phaseOffset)
    {
        if (marker == null || !marker.activeSelf)
        {
            return;
        }

        Transform beacon = marker.transform.Find("Beacon");
        if (beacon == null)
        {
            return;
        }

        float phase = Time.unscaledTime * 3.5f + phaseOffset;
        float bob = Mathf.Sin(phase) * Mathf.Max(0f, pickupLocationMarkerBobHeight);
        float pulse = 1f + Mathf.Sin(phase * 1.35f) * 0.1f;
        beacon.localPosition =
            Vector3.up * (Mathf.Max(0.8f, pickupLocationMarkerHeight) + bob);
        beacon.localScale = Vector3.one * (0.34f * pulse);
        beacon.Rotate(
            Vector3.up,
            pickupLocationMarkerSpinSpeed * Time.unscaledDeltaTime,
            Space.World);
    }

    private void SetPickupLocationMarkersVisible(bool showWine, bool showFood)
    {
        if (winePickupLocationMarker != null)
        {
            winePickupLocationMarker.SetActive(showWine);
        }

        if (foodPickupLocationMarker != null)
        {
            foodPickupLocationMarker.SetActive(showFood);
        }
    }

    private void DrawPickupLocationIndicators()
    {
        if (!ShouldShowPickupLocationGuidance()
            || !IsFreeExplorationActive()
            || policeSequenceStarted
            || waitingForChoice
            || physicalDeliveryAnimating
            || carriedWeddingItem != WeddingCarryItem.None)
        {
            return;
        }

        Transform viewTransform = GetPlayerViewTransform();
        Camera viewCamera = viewTransform != null
            ? viewTransform.GetComponent<Camera>()
            : null;

        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }

        if (viewCamera == null)
        {
            return;
        }

        Rect firstIndicator = default(Rect);
        bool drewFirstIndicator = false;

        if (winePickupLocationMarker != null
            && winePickupLocationMarker.activeSelf
            && guidedWinePickupSource != null)
        {
            float distance = GetFlatDistance(
                GetCurrentPlayerPosition(),
                GetPhysicalPickupWorldPosition(guidedWinePickupSource));
            firstIndicator = DrawPickupLocationIndicator(
                viewCamera,
                winePickupLocationMarker.transform.position
                    + Vector3.up * pickupLocationMarkerHeight,
                "酒",
                distance,
                winePickupIndicatorStyle,
                false,
                default(Rect));
            drewFirstIndicator = true;
        }

        if (foodPickupLocationMarker != null
            && foodPickupLocationMarker.activeSelf
            && guidedFoodPickupSource != null)
        {
            float distance = GetFlatDistance(
                GetCurrentPlayerPosition(),
                GetPhysicalPickupWorldPosition(guidedFoodPickupSource));
            DrawPickupLocationIndicator(
                viewCamera,
                foodPickupLocationMarker.transform.position
                    + Vector3.up * pickupLocationMarkerHeight,
                "食物",
                distance,
                foodPickupIndicatorStyle,
                drewFirstIndicator,
                firstIndicator);
        }
    }

    private Rect DrawPickupLocationIndicator(
        Camera viewCamera,
        Vector3 worldPosition,
        string itemName,
        float distance,
        GUIStyle indicatorStyle,
        bool hasAvoidRect,
        Rect avoidRect)
    {
        Vector3 screenPosition = viewCamera.WorldToScreenPoint(worldPosition);
        bool behindCamera = screenPosition.z <= 0f;

        if (behindCamera)
        {
            screenPosition.x = Screen.width - screenPosition.x;
            screenPosition.y = Screen.height - screenPosition.y;
        }

        float guiX = screenPosition.x;
        float guiY = Screen.height - screenPosition.y;
        float width = Mathf.Clamp(Screen.width * 0.12f, 112f, 148f);
        float height = 54f;
        float horizontalMargin = 14f;
        float topMargin = 108f;
        float bottomMargin = 72f;

        bool offScreen = behindCamera
            || guiX < horizontalMargin + width * 0.5f
            || guiX > Screen.width - horizontalMargin - width * 0.5f
            || guiY < topMargin + height * 0.5f
            || guiY > Screen.height - bottomMargin - height * 0.5f;

        Vector2 fromCenter = new Vector2(
            guiX - Screen.width * 0.5f,
            guiY - Screen.height * 0.5f);

        guiX = Mathf.Clamp(
            guiX,
            horizontalMargin + width * 0.5f,
            Screen.width - horizontalMargin - width * 0.5f);
        guiY = Mathf.Clamp(
            guiY,
            topMargin + height * 0.5f,
            Screen.height - bottomMargin - height * 0.5f);

        Rect indicatorRect = new Rect(
            guiX - width * 0.5f,
            guiY - height * 0.5f,
            width,
            height);

        if (hasAvoidRect && indicatorRect.Overlaps(avoidRect))
        {
            float shiftedY = avoidRect.yMax + 6f;
            if (shiftedY + height <= Screen.height - bottomMargin)
            {
                indicatorRect.y = shiftedY;
            }
            else
            {
                indicatorRect.y = Mathf.Max(topMargin, avoidRect.y - height - 6f);
            }
        }

        string direction = offScreen ? GetPickupIndicatorDirection(fromCenter) + " " : "";
        string label = direction + itemName + "  " + distance.ToString("0") + "m\n右手 A 拿取";
        GUI.Box(indicatorRect, label, indicatorStyle ?? hudBoxStyle);
        return indicatorRect;
    }

    private string GetPickupIndicatorDirection(Vector2 fromCenter)
    {
        if (Mathf.Abs(fromCenter.x) >= Mathf.Abs(fromCenter.y))
        {
            return fromCenter.x >= 0f ? "▶" : "◀";
        }

        return fromCenter.y >= 0f ? "▼" : "▲";
    }

    private Transform FindNearestPhysicalDeliveryTarget(bool isWine, float maxRange)
    {
        Transform[] configuredTargets = isWine ? wineDeliveryTargets : foodDeliveryTargets;
        HashSet<int> completedTargets = isWine ? deliveredWineTargets : sharedFoodTargets;

        Transform best = null;
        float bestDistance = Mathf.Max(0.5f, maxRange);
        Vector3 playerPosition = GetCurrentPlayerPosition();

        if (configuredTargets != null && configuredTargets.Length > 0)
        {
            for (int i = 0; i < configuredTargets.Length; i++)
            {
                Transform candidate = configuredTargets[i];
                if (candidate == null || completedTargets.Contains(candidate.GetInstanceID()))
                {
                    continue;
                }

                float distance = GetFlatDistance(playerPosition, candidate.position);
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }

            return best;
        }

        // 沒填陣列時才回退到場景內既有 DeliverWine / ShareFood 互動物件。
        Chapter1Interactable.InteractionType wantedType = isWine
            ? Chapter1Interactable.InteractionType.DeliverWine
            : Chapter1Interactable.InteractionType.ShareFood;

        Chapter1Interactable[] interactables = FindObjectsOfType<Chapter1Interactable>(true);
        for (int i = 0; i < interactables.Length; i++)
        {
            Chapter1Interactable interactable = interactables[i];
            if (interactable == null || interactable.interactionType != wantedType)
            {
                continue;
            }

            Transform candidate = interactable.transform;
            if (completedTargets.Contains(candidate.GetInstanceID()))
            {
                continue;
            }

            float distance = GetFlatDistance(playerPosition, candidate.position);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return best;
    }

    private string GetPhysicalWeddingDeliveryPrompt(string danceText)
    {
        int wineTarget = Mathf.Max(1, wineTargetCount);
        int foodTarget = Mathf.Max(1, foodTargetCount);
        bool wineComplete = deliveredWineCount >= wineTarget;
        bool foodComplete = sharedFoodCount >= foodTarget;

        if (carriedWeddingItem != WeddingCarryItem.None)
        {
            bool isWine = carriedWeddingItem == WeddingCarryItem.Wine;
            Transform receiver = GetDesignatedPhysicalDeliveryTarget(isWine);

            if (receiver != null)
            {
                float distance =
                    GetFlatDistance(GetCurrentPlayerPosition(), receiver.position);

                string targetLine = showDeliveryTargetNameAndDistance
                    ? "目標：" + receiver.name + "　" + distance.ToString("0.0") + "m"
                    : "請跟著黃色標記";

                string actionLine = distance <= Mathf.Max(0.5f, physicalDeliveryRange)
                    ? "右手 A  交付"
                    : "走向頭上有黃色標記的 NPC";

                return "手上：" + (isWine ? "酒" : "食物")
                    + "\\n" + targetLine
                    + "\\n" + actionLine
                    + "\\n右手 B　放回物品";
            }

            return "手上：" + (isWine ? "酒" : "食物")
                + "\\n尚未設定交付 NPC"
                + "\\n右手 B　放回物品";
        }

        if (wineComplete && foodComplete)
        {
            return danceText;
        }

        Transform wineSource = ResolvePhysicalPickupPoint(true);
        Transform foodSource = ResolvePhysicalPickupPoint(false);
        Vector3 playerPosition = GetCurrentPlayerPosition();

        float wineDistance = wineSource != null
            ? GetFlatDistance(playerPosition, GetPhysicalPickupWorldPosition(wineSource))
            : float.MaxValue;
        float foodDistance = foodSource != null
            ? GetFlatDistance(playerPosition, GetPhysicalPickupWorldPosition(foodSource))
            : float.MaxValue;

        if (!wineComplete && wineDistance <= Mathf.Max(0.5f, physicalPickupRange)
            && (foodComplete || wineDistance <= foodDistance))
        {
            return "送酒 " + deliveredWineCount + " / " + wineTarget
                + "\\n右手 A  拿起酒"
                + "\\n拿到後自己走去賓客旁";
        }

        if (!foodComplete && foodDistance <= Mathf.Max(0.5f, physicalPickupRange))
        {
            return "分享食物 " + sharedFoodCount + " / " + foodTarget
                + "\\n右手 A  拿起食物"
                + "\\n拿到後自己走去族人旁";
        }

        string wineLine = wineComplete
            ? "送酒 " + wineTarget + " / " + wineTarget + " ✓"
            : "送酒 " + deliveredWineCount + " / " + wineTarget + "：先走到酒旁";
        string foodLine = foodComplete
            ? "分享食物 " + foodTarget + " / " + foodTarget + " ✓"
            : "分享食物 " + sharedFoodCount + " / " + foodTarget + "：先走到食物旁";

        return wineLine + "\\n" + foodLine + "\\n" + danceText;
    }

    private void DisableLegacyItemTaskInteractables()
    {
        Chapter1Interactable[] interactables = FindObjectsOfType<Chapter1Interactable>(true);
        for (int i = 0; i < interactables.Length; i++)
        {
            Chapter1Interactable interactable = interactables[i];
            if (interactable == null)
            {
                continue;
            }

            if (interactable.interactionType == Chapter1Interactable.InteractionType.DeliverWine
                || interactable.interactionType == Chapter1Interactable.InteractionType.ShareFood)
            {
                interactable.enabled = false;
            }
        }
    }

    private bool IsCenterActionPressed(KeyCode primaryKey, KeyCode altKey, KeyCode gamepadKey)
    {
        return IsKeyPressed(primaryKey) || IsKeyPressed(altKey) || IsKeyPressed(gamepadKey);
    }

    private KeyCode GetDanceInteractionKey()
    {
        // Older copies of the chapter scene serialized this field as None even
        // though the HUD says E. Keep the keyboard prompt and actual input aligned.
        return centerDanceKey == KeyCode.None ? KeyCode.E : centerDanceKey;
    }

    private bool IsKeyPressed(KeyCode key)
    {
        if (key == KeyCode.E && UnityEngine.InputSystem.Keyboard.current?.eKey.wasPressedThisFrame == true)
            return true;
        return key != KeyCode.None && Input.GetKeyDown(key);
    }

    private bool ShouldShowCenterInteractionMenu()
    {
        if (danceRoutineRunning || !showCenterInteractionMenu || !IsFreeExplorationActive())
        {
            return false;
        }

        return !requireFireDistanceForCenterMenu || IsPlayerNearFireCenter();
    }

    private bool ShouldAllowCenterInteractionInput()
    {
        if (!IsFreeExplorationActive())
        {
            return false;
        }

        return !requireFireDistanceForCenterMenu || IsPlayerNearFireCenter();
    }

    private bool IsPlayerNearFireCenter()
    {
        if (weddingElder) return IsWithinWeddingCircle();
        Vector3 center = GetFireCenterPosition();
        Vector3 player = GetCurrentPlayerPosition();
        center.y = player.y;
        return Vector3.Distance(center, player) <= Mathf.Max(12f, centerInteractionRange);
    }

    private Vector3 GetFireCenterPosition()
    {
        if (preferControllerPositionForFireCenter && transform != null)
        {
            if (danceCenter == null || GetFlatDistance(transform.position, danceCenter.position) > Mathf.Max(1f, maxDanceCenterOffsetForFireCenter))
            {
                return transform.position;
            }
        }

        if (danceCenter != null)
        {
            return danceCenter.position;
        }

        if (choiceFocusPoint != null)
        {
            return choiceFocusPoint.transform.position;
        }

        return transform.position;
    }

    private float GetFlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private Vector3 GetCurrentPlayerPosition()
    {
        if (playerRoot != null)
        {
            return playerRoot.position;
        }

        if (characterController != null)
        {
            return characterController.transform.position;
        }

        if (playerController != null)
        {
            return playerController.transform.position;
        }

        Transform viewTransform = GetPlayerViewTransform();
        if (viewTransform != null)
        {
            return viewTransform.position;
        }

        Transform player = GetDancePlayerRoot();
        return player != null ? player.position : transform.position;
    }

    private void DrawCenterInteractionMenu()
    {
        string text = GetCleanInteractionPromptText();

        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        float width = Mathf.Min(Screen.width - 40f, 560f);
        float height = 58f;
        float bottomMargin =
            (Time.time < fallbackLineUntil && dialogueUI == null) ? 126f : 24f;

        Rect rect = new Rect(
            (Screen.width - width) * 0.5f,
            Screen.height - height - bottomMargin,
            width,
            height);

        GUI.Box(rect, text, centerMenuStyle);
    }

    private string GetCleanInteractionPromptText()
    {
        if (usePhysicalWeddingDelivery)
        {
            int wineTarget = Mathf.Max(1, wineTargetCount);
            int foodTarget = Mathf.Max(1, foodTargetCount);

            bool wineComplete = deliveredWineCount >= wineTarget;
            bool foodComplete = sharedFoodCount >= foodTarget;

            if (carriedWeddingItem != WeddingCarryItem.None)
            {
                bool isWine = carriedWeddingItem == WeddingCarryItem.Wine;
                Transform receiver = GetDesignatedPhysicalDeliveryTarget(isWine);

                if (receiver == null)
                {
                    return "尚未設定交付 NPC";
                }

                float distance =
                    GetFlatDistance(
                        GetCurrentPlayerPosition(),
                        receiver.position);

                if (distance <= Mathf.Max(0.5f, physicalDeliveryRange))
                {
                    return "右手 A　交給 " + receiver.name;
                }

                return "目標：" + receiver.name
                    + "　" + distance.ToString("0.0") + "m"
                    + "　｜　跟著黃色標記";
            }

            if (wineComplete && foodComplete)
            {
                return danceFinished
                    ? ""
                    : (CanUseDanceInteraction() ? DanceJoinPrompt : "前往舞圈");
            }

            Transform wineSource = ResolvePhysicalPickupPoint(true);
            Transform foodSource = ResolvePhysicalPickupPoint(false);
            Vector3 playerPosition = GetCurrentPlayerPosition();

            float wineDistance = wineSource != null
                ? GetPhysicalPickupDistance(wineSource, playerPosition)
                : float.MaxValue;

            float foodDistance = foodSource != null
                ? GetPhysicalPickupDistance(foodSource, playerPosition)
                : float.MaxValue;

            if (!foodComplete)
            {
                Transform nearbyFood = FindBestScenePickupByKeywords(
                    "烤魚", "魚", "食物", "烤肉", "food", "fish", "meat");

                if (nearbyFood != null)
                {
                    float nearbyFoodDistance =
                        GetPhysicalPickupDistance(nearbyFood, playerPosition);

                    if (foodSource == null
                        || nearbyFoodDistance + 0.35f < foodDistance)
                    {
                        foodSource = nearbyFood;
                        foodPickupPoint = nearbyFood;
                        foodDistance = nearbyFoodDistance;
                    }
                }
            }

            if (!wineComplete
                && wineDistance <= Mathf.Max(0.5f, physicalPickupRange)
                && (foodComplete || wineDistance <= foodDistance))
            {
                return "右手 A　拿酒";
            }

            if (!foodComplete
                && foodDistance <= Mathf.Max(0.5f, physicalPickupRange))
            {
                return "右手 A　拿食物";
            }

            if (!wineComplete && !foodComplete)
            {
                return "先到酒或食物旁拿取物品";
            }

            return !wineComplete
                ? "前往酒的位置"
                : "前往食物的位置";
        }

        if (AreWineAndFoodTasksComplete() && !danceFinished)
        {
            return CanUseDanceInteraction() ? DanceJoinPrompt : "前往舞圈";
        }

        return "";
    }

    private void UpdateWorldInteractionPrompt()
    {
        if (HasWeddingWorldPrompts || !showWorldInteractionPrompt || !ShouldShowCenterInteractionMenu())
        {
            SetWorldInteractionPromptVisible(false);
            return;
        }

        EnsureWorldInteractionPrompt();
        if (worldPromptObject == null || worldPromptText == null)
        {
            return;
        }

        Transform cameraTransform = GetPlayerViewTransform();
        if (cameraTransform != null && worldPromptObject.transform.parent != cameraTransform)
        {
            worldPromptObject.transform.SetParent(cameraTransform, false);
        }

        if (worldPromptObject.transform.parent != null)
        {
            worldPromptObject.transform.localPosition = new Vector3(0f, -0.42f, 1.75f);
            worldPromptObject.transform.localRotation = Quaternion.identity;
        }
        else
        {
            worldPromptObject.transform.position = GetCurrentPlayerPosition() + Vector3.up * 1.45f + Vector3.forward * 1.2f;
        }

        worldPromptText.text = GetCenterInteractionPromptText();
        SetWorldInteractionPromptVisible(true);
    }

    private void EnsureWorldInteractionPrompt()
    {
        if (worldPromptObject != null && worldPromptText != null)
        {
            return;
        }

        worldPromptObject = new GameObject("Chapter1_WorldInteractionPrompt");
        worldPromptText = worldPromptObject.AddComponent<TextMesh>();
        worldPromptText.anchor = TextAnchor.MiddleCenter;
        worldPromptText.alignment = TextAlignment.Center;
        worldPromptText.fontSize = 52;
        worldPromptText.characterSize = 0.035f;
        worldPromptText.color = Color.white;
        worldPromptText.text = GetCenterInteractionPromptText();

        Renderer promptRenderer = worldPromptObject.GetComponent<Renderer>();
        if (promptRenderer != null)
        {
            promptRenderer.sortingOrder = 1000;
        }
    }

    private void SetWorldInteractionPromptVisible(bool visible)
    {
        if (worldPromptObject != null && worldPromptObject.activeSelf != visible)
        {
            worldPromptObject.SetActive(visible);
        }
    }

    private string GetCenterInteractionPromptText()
    {
        string danceText;
        if (danceFinished)
        {
            danceText = "舞蹈已完成";
        }
        else if (!AreWineAndFoodTasksComplete())
        {
            danceText = "完成送酒與分享食物後解鎖舞蹈";
        }
        else
        {
            danceText = CanUseDanceInteraction() ? DanceJoinPrompt : "前往舞圈";
        }

        if (usePhysicalWeddingDelivery)
        {
            return GetPhysicalWeddingDeliveryPrompt(danceText);
        }

        if (manualWalkForItemTasks)
        {
            return danceText
                + "\n右手 B  走近賓客後送酒"
                + "\n左手 X  走近族人後分享食物";
        }

        return danceText + "\n右手 B  送酒\n左手 X  分享食物";
    }

    public void Talk(string speaker, string line, float seconds = -1f)
    {
        TalkTo(null, speaker, line, seconds);
    }

    public void TalkTo(Transform actor, string speaker, string line, float seconds = -1f)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            line = GetNextVillagerTalkLine();
        }

        if (string.IsNullOrWhiteSpace(speaker))
        {
            speaker = "族人";
        }

        ShowCharacterLine(actor ? actor : NamedSpeaker(speaker), speaker, line, seconds > 0f ? seconds : defaultDialogueSeconds);
    }

    public void DeliverWine(string npcName, Transform receiverTarget = null)
    {
        if (interactionAnimationRunning)
        {
            ShowLine("系統", "先等目前的互動動作結束。", 1.5f);
            return;
        }

        int target = Mathf.Max(1, wineTargetCount);
        if (deliveredWineCount >= target)
        {
            ShowLine("新郎", "酒已經送得差不多了，去看看還有沒有族人需要食物。", 2.5f);
            UpdateWeddingQuestMission();
            return;
        }

        if (receiverTarget == null)
        {
            receiverTarget = FindNextInteractionTarget(true);
        }

        if (receiverTarget != null)
        {
            int id = receiverTarget.GetInstanceID();
            if (deliveredWineTargets.Contains(id))
            {
                ShowCharacterLine(receiverTarget, "賓客", "我已經拿到酒了，先送給其他人吧。", 2.4f);
                return;
            }
            deliveredWineTargets.Add(id);
        }

        deliveredWineCount++;
        morale++;

        bool elderServing = weddingElder && receiverTarget == weddingElder;
        string speaker = string.IsNullOrWhiteSpace(npcName) ? "賓客" : npcName;
        if (weddingElder && receiverTarget)
            speaker = elderServing ? ElderName : WeddingReceiverLabel(receiverTarget, true);
        string reply = "謝謝你，這杯我收下了。願祖靈庇佑新人。";
        if (elderServing) reply = ElderInvitation;
        else if (weddingBride && receiverTarget == weddingBride) reply = BrideToast;

        // NPC 收到酒後：先出聲 + 做感謝動作。
        if (receiverTarget && !physicalDeliveryAnimating)
            StartCoroutine(PlayReceiverUniversalAnimationRoutine(receiverTarget, true));

        PlayGiveItemAnimation(
            true,
            speaker,
            reply,
            receiverTarget);

        int shownCount = Mathf.Min(deliveredWineCount, target);
        if (AreWineAndFoodTasksComplete()) UpdateWeddingQuestMission();
        else SetTemporaryMission("送酒任務：" + shownCount + " / " + target + " 位賓客已收到酒。", 3.5f);

        if (!weddingElder && deliveredWineCount >= target)
        {
            StartCoroutine(ShowLineAfterDelay("新郎", "謝謝你。酒送好了，再幫忙把食物分給族人，等等一起去舞圈。", 3.8f, 4f));
        }

        TryStartPoliceAfterWeddingTasks();
    }

    public void ShareFood(string npcName, Transform receiverTarget = null)
    {
        if (interactionAnimationRunning)
        {
            ShowLine("系統", "先等目前的互動動作結束。", 1.5f);
            return;
        }

        int target = Mathf.Max(1, foodTargetCount);
        if (sharedFoodCount >= target)
        {
            ShowCharacterLine(receiverTarget, "族人", "食物已經分得差不多了，謝謝你。", 2.3f);
            UpdateWeddingQuestMission();
            return;
        }

        if (receiverTarget == null)
        {
            receiverTarget = FindNextInteractionTarget(false);
        }

        if (receiverTarget != null)
        {
            int id = receiverTarget.GetInstanceID();
            if (sharedFoodTargets.Contains(id))
            {
                ShowCharacterLine(receiverTarget, "族人", "我已經拿到食物了，分給其他人吧。", 2.4f);
                return;
            }
            sharedFoodTargets.Add(id);
        }

        sharedFoodCount++;
        morale++;

        string speaker = string.IsNullOrWhiteSpace(npcName) ? "族人" : npcName;
        string reply = "謝謝你。今晚能這樣相聚，已經很難得。";
        if (weddingElder && receiverTarget)
        {
            speaker = WeddingReceiverLabel(receiverTarget, false);
            if (speaker == "孩子") reply = ChildFish;
            else if (IsFemaleThankYouReceiver(receiverTarget)) speaker = "女性族人";
        }

        // NPC 收到食物後：先出聲 + 做感謝動作。
        if (receiverTarget && !physicalDeliveryAnimating)
            StartCoroutine(PlayReceiverUniversalAnimationRoutine(receiverTarget, false));

        PlayGiveItemAnimation(
            false,
            speaker,
            reply,
            receiverTarget);

        int shownCount = Mathf.Min(sharedFoodCount, target);
        if (AreWineAndFoodTasksComplete()) UpdateWeddingQuestMission();
        else SetTemporaryMission("分享食物：" + shownCount + " / " + target + " 位族人已收到食物。", 3.5f);

        if (!weddingElder && sharedFoodCount >= target)
        {
            StartCoroutine(ShowLineAfterDelay("新郎", "辛苦了。事情都忙得差不多了，來舞圈一起跳吧。", 3.8f, 3.5f));
        }

        TryStartPoliceAfterWeddingTasks();
    }

    private void CreateMissingExplorationInteractions()
    {
        if (autoInteractionsCreated)
        {
            return;
        }

        autoInteractionsCreated = true;
        Vector3 anchor = GetAutoInteractionAnchor();
        Vector3 forward = GetAutoInteractionForward();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        if (right.sqrMagnitude < 0.01f)
        {
            right = Vector3.right;
        }

        int wineCount = Mathf.Max(1, wineTargetCount);
        if (!HasInteractionType(Chapter1Interactable.InteractionType.DeliverWine))
        {
            for (int i = 0; i < wineCount; i++)
            {
                float side = i - (wineCount - 1) * 0.5f;
                Vector3 position = anchor + forward * 5.5f + right * side * 2.2f;
                CreateAutoInteraction(
                    "Auto_WineGuest_" + (i + 1),
                    position,
                    Chapter1Interactable.InteractionType.DeliverWine,
                    "賓客",
                    "送酒",
                    new Color(0.55f, 0.12f, 0.1f, 1f));
            }
        }

        if (!HasInteractionType(Chapter1Interactable.InteractionType.ShareFood))
        {
            int foodCount = Mathf.Max(1, foodTargetCount);
            for (int i = 0; i < foodCount; i++)
            {
                float side = i - (foodCount - 1) * 0.5f;
                Vector3 position = anchor - forward * (4f + i * 0.35f) + right * side * 2.6f;
                CreateAutoInteraction(
                    "Auto_FoodShare_" + (i + 1),
                    position,
                    Chapter1Interactable.InteractionType.ShareFood,
                    "族人",
                    "分享食物",
                    new Color(0.85f, 0.45f, 0.12f, 1f));
            }
        }
    }

    private void EnsureDanceInteractionFallback()
    {
        if (danceCenter == null)
        {
            danceCenter = FindTransformByName("DanceTrigger");
        }

        if (danceCenter == null)
        {
            Debug.LogWarning("[Chapter1] Dance interaction fallback could not find DanceTrigger.");
            return;
        }

        Chapter1Interactable interactable =
            danceCenter.GetComponent<Chapter1Interactable>();
        if (interactable == null)
        {
            interactable = danceCenter.gameObject.AddComponent<Chapter1Interactable>();
        }

        interactable.controller = this;
        interactable.playerRoot = playerRoot;
        interactable.interactionType = Chapter1Interactable.InteractionType.JoinDance;
        interactable.interactKey = GetDanceInteractionKey();
        interactable.alsoUseEKey = true;
        interactable.autoFindController = true;
        interactable.disableAfterUse = false;
        interactable.hidePromptAfterUse = true;
        interactable.showPrompt = false;
        interactable.restrictDancePromptToFreeExploration = true;
        interactable.useDistanceCheck = true;
        interactable.interactRange = Mathf.Max(4.5f, autoInteractionDistance);
        interactable.dancePromptRange = Mathf.Max(4.5f, autoInteractionDistance);
    }

    private bool HasInteractionType(Chapter1Interactable.InteractionType interactionType)
    {
        Chapter1Interactable[] interactables = FindObjectsOfType<Chapter1Interactable>(true);
        for (int i = 0; i < interactables.Length; i++)
        {
            if (interactables[i] != null && interactables[i].interactionType == interactionType)
            {
                return true;
            }
        }

        return false;
    }

    private void CreateAutoInteraction(
        string objectName,
        Vector3 position,
        Chapter1Interactable.InteractionType interactionType,
        string speaker,
        string prompt,
        Color markerColor)
    {
        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        marker.name = objectName;
        marker.transform.SetParent(transform);
        marker.transform.position = position;
        marker.transform.localScale = Vector3.one * Mathf.Max(0.2f, autoInteractionMarkerSize);

        Collider markerCollider = marker.GetComponent<Collider>();
        if (markerCollider != null)
        {
            markerCollider.isTrigger = true;
        }

        Renderer markerRenderer = marker.GetComponent<Renderer>();
        if (markerRenderer != null)
        {
            // 保留互動 Collider / E 鍵功能，但不要顯示紅色、橘色圓柱。
            markerRenderer.enabled = false;
        }

        Chapter1Interactable interactable = marker.AddComponent<Chapter1Interactable>();
        interactable.controller = this;
        interactable.playerRoot = playerRoot;
        interactable.interactionType = interactionType;
        interactable.interactKey = GetAutoInteractionKey(interactionType);
        interactable.alsoUseEKey = interactionType != Chapter1Interactable.InteractionType.DeliverWine
            && interactionType != Chapter1Interactable.InteractionType.ShareFood;
        interactable.disableAfterUse = true;
        interactable.hidePromptAfterUse = true;
        interactable.showPrompt = true;
        interactable.promptText = GetAutoInteractionPrompt(interactionType, prompt);
        interactable.useDistanceCheck = true;
        interactable.interactRange = Mathf.Max(1.5f, autoInteractionDistance);
        interactable.speakerName = speaker;
        interactable.rotateDialogueLines = false;
    }

    private KeyCode GetAutoInteractionKey(Chapter1Interactable.InteractionType interactionType)
    {
        if (interactionType == Chapter1Interactable.InteractionType.DeliverWine)
        {
            return centerWineKey == KeyCode.None || centerWineKey == KeyCode.E ? KeyCode.R : centerWineKey;
        }

        if (interactionType == Chapter1Interactable.InteractionType.ShareFood)
        {
            return centerFoodKey == KeyCode.None || centerFoodKey == KeyCode.E ? KeyCode.T : centerFoodKey;
        }

        return GetDanceInteractionKey();
    }

    private string GetAutoInteractionPrompt(Chapter1Interactable.InteractionType interactionType, string fallbackPrompt)
    {
        if (interactionType == Chapter1Interactable.InteractionType.DeliverWine)
        {
            return "靠近後送酒";
        }

        if (interactionType == Chapter1Interactable.InteractionType.ShareFood)
        {
            return "靠近後分享食物";
        }

        return fallbackPrompt;
    }

    private Vector3 GetReceiverVisualForward(Transform actorRoot)
    {
        if (actorRoot == null)
        {
            return Vector3.forward;
        }

        Animator animator =
            actorRoot.GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            animator =
                actorRoot.GetComponentInParent<Animator>();
        }

        Vector3 detectedForward = Vector3.zero;

        if (animator != null
            && animator.avatar != null
            && animator.avatar.isValid
            && animator.isHuman)
        {
            // 最穩：用左右肩膀位置推算真正正面。
            if (autoDetectReceiverForwardFromShoulders)
            {
                Transform leftShoulder =
                    animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);

                Transform rightShoulder =
                    animator.GetBoneTransform(HumanBodyBones.RightUpperArm);

                if (leftShoulder != null && rightShoulder != null)
                {
                    Vector3 rightAxis =
                        Vector3.ProjectOnPlane(
                            rightShoulder.position - leftShoulder.position,
                            Vector3.up);

                    if (rightAxis.sqrMagnitude > 0.0001f)
                    {
                        // right × up = forward
                        detectedForward =
                            Vector3.Cross(
                                rightAxis.normalized,
                                Vector3.up).normalized;
                    }
                }
            }

            // 第二順位：腳掌 -> 腳趾。
            if (detectedForward.sqrMagnitude < 0.001f)
            {
                Vector3 footForward = Vector3.zero;
                int samples = 0;

                Transform leftFoot =
                    animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform leftToes =
                    animator.GetBoneTransform(HumanBodyBones.LeftToes);
                Transform rightFoot =
                    animator.GetBoneTransform(HumanBodyBones.RightFoot);
                Transform rightToes =
                    animator.GetBoneTransform(HumanBodyBones.RightToes);

                if (leftFoot != null && leftToes != null)
                {
                    Vector3 f =
                        Vector3.ProjectOnPlane(
                            leftToes.position - leftFoot.position,
                            Vector3.up);

                    if (f.sqrMagnitude > 0.0001f)
                    {
                        footForward += f.normalized;
                        samples++;
                    }
                }

                if (rightFoot != null && rightToes != null)
                {
                    Vector3 f =
                        Vector3.ProjectOnPlane(
                            rightToes.position - rightFoot.position,
                            Vector3.up);

                    if (f.sqrMagnitude > 0.0001f)
                    {
                        footForward += f.normalized;
                        samples++;
                    }
                }

                if (samples > 0 && footForward.sqrMagnitude > 0.001f)
                {
                    detectedForward = footForward.normalized;
                }
            }

            // 最後才用 Animator.forward。
            if (detectedForward.sqrMagnitude < 0.001f)
            {
                detectedForward =
                    Vector3.ProjectOnPlane(
                        animator.transform.forward,
                        Vector3.up);
            }
        }

        if (detectedForward.sqrMagnitude < 0.001f)
        {
            detectedForward =
                Vector3.ProjectOnPlane(
                    actorRoot.forward,
                    Vector3.up);
        }

        if (detectedForward.sqrMagnitude < 0.001f)
        {
            detectedForward = Vector3.forward;
        }

        float extraYaw = receiverVisualForwardYawOffset;

        if (IsTransformInReceiverList(
            actorRoot,
            receiverReverseFacingTargets))
        {
            extraYaw += 180f;
        }

        return Quaternion.AngleAxis(
            extraYaw,
            Vector3.up)
            * detectedForward.normalized;
    }

    private Quaternion GetReceiverRotationFacingPosition(
        Transform actorRoot,
        Vector3 targetPosition)
    {
        if (actorRoot == null)
        {
            return Quaternion.identity;
        }

        Vector3 toPlayer =
            Vector3.ProjectOnPlane(
                targetPosition - actorRoot.position,
                Vector3.up);

        if (toPlayer.sqrMagnitude < 0.001f)
        {
            return actorRoot.rotation;
        }

        Vector3 visualForward =
            GetReceiverVisualForward(actorRoot);

        if (visualForward.sqrMagnitude < 0.001f)
        {
            return actorRoot.rotation;
        }

        float yaw =
            Vector3.SignedAngle(
                visualForward.normalized,
                toPlayer.normalized,
                Vector3.up);

        return Quaternion.AngleAxis(
            yaw,
            Vector3.up)
            * actorRoot.rotation;
    }

    private IEnumerator HoldReceiverFacingPlayerRoutine(
        Transform receiverTarget,
        float holdSeconds)
    {
        if (receiverTarget == null)
        {
            yield break;
        }

        Transform actorRoot =
            GetDeliveryActorRoot(receiverTarget);

        if (actorRoot == null)
        {
            actorRoot = receiverTarget;
        }

        Transform playerView =
            GetPlayerViewTransform();

        Vector3 playerPosition =
            playerView != null
                ? playerView.position
                : GetCurrentPlayerPosition();

        Quaternion startRotation =
            actorRoot.rotation;

        Quaternion facingRotation =
            GetReceiverRotationFacingPosition(
                actorRoot,
                playerPosition);

        Chapter1FaceFire[] faceFireComponents =
            actorRoot.GetComponentsInChildren<Chapter1FaceFire>(true);

        bool[] faceFireWasEnabled =
            new bool[faceFireComponents.Length];

        for (int i = 0; i < faceFireComponents.Length; i++)
        {
            Chapter1FaceFire faceFire = faceFireComponents[i];
            if (faceFire == null)
            {
                continue;
            }

            faceFireWasEnabled[i] = faceFire.enabled;
            faceFire.enabled = false;
        }

        float turnDuration =
            Mathf.Max(
                0.05f,
                receiverTurnToPlayerSeconds);

        float elapsed = 0f;

        while (elapsed < turnDuration
            && actorRoot != null)
        {
            elapsed += Time.deltaTime;

            float t =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01(
                        elapsed / turnDuration));

            actorRoot.rotation =
                Quaternion.Slerp(
                    startRotation,
                    facingRotation,
                    t);

            yield return null;
        }

        if (actorRoot == null)
        {
            yield break;
        }

        actorRoot.rotation = facingRotation;

        Chapter1ReceiverFacingLock facingLock =
            actorRoot.GetComponent<Chapter1ReceiverFacingLock>();

        if (facingLock == null)
        {
            facingLock =
                actorRoot.gameObject.AddComponent<Chapter1ReceiverFacingLock>();
        }

        facingLock.LockFacing(
            facingRotation,
            Mathf.Max(
                0.5f,
                holdSeconds));

        float remaining =
            Mathf.Max(
                0f,
                holdSeconds - turnDuration);

        elapsed = 0f;

        while (elapsed < remaining
            && actorRoot != null)
        {
            elapsed += Time.deltaTime;

            // 玩家在交付期間通常不會移很遠，但仍重新取玩家位置，
            // 讓 NPC 保持自然地看著玩家，而不是看著舊位置。
            playerView = GetPlayerViewTransform();

            playerPosition =
                playerView != null
                    ? playerView.position
                    : GetCurrentPlayerPosition();

            facingRotation =
                GetReceiverRotationFacingPosition(
                    actorRoot,
                    playerPosition);

            actorRoot.rotation =
                Quaternion.Slerp(
                    actorRoot.rotation,
                    facingRotation,
                    Time.deltaTime * 9f);

            if (facingLock != null)
            {
                facingLock.UpdateTargetRotation(
                    facingRotation);
            }

            yield return null;
        }

        if (actorRoot != null)
        {
            if (keepReceiverFacingPlayerAfterDelivery)
            {
                actorRoot.rotation = facingRotation;
            }
            else
            {
                actorRoot.rotation = startRotation;
            }
        }

        for (int i = 0; i < faceFireComponents.Length; i++)
        {
            Chapter1FaceFire faceFire = faceFireComponents[i];
            if (faceFire != null)
            {
                faceFire.enabled = faceFireWasEnabled[i];
            }
        }
    }

    private string GetReceiverCustomAnimationState(
        Transform receiverTarget,
        bool isWine)
    {
        // 第一順位：男女不同動作。
        if (useGenderSpecificReceiverAnimation
            && receiverTarget != null)
        {
            bool isFemale =
                IsFemaleThankYouReceiver(
                    receiverTarget);

            string genderState =
                isFemale
                    ? femaleReceiverCustomAnimationState
                    : maleReceiverCustomAnimationState;

            if (!string.IsNullOrWhiteSpace(genderState))
            {
                return genderState.Trim();
            }
        }

        // 第二順位：全部共用同一個動作。
        if (useSameReceiverAnimationForAllNPCs
            && !string.IsNullOrWhiteSpace(allReceiverCustomAnimationState))
        {
            return allReceiverCustomAnimationState.Trim();
        }

        // 第三順位：酒 / 食物分開。
        if (isWine)
        {
            return string.IsNullOrWhiteSpace(wineReceiverCustomAnimationState)
                ? ""
                : wineReceiverCustomAnimationState.Trim();
        }

        if (useFoodReceiverCustomAnimationStateWhenSeparated
            && !string.IsNullOrWhiteSpace(foodReceiverCustomAnimationState))
        {
            return foodReceiverCustomAnimationState.Trim();
        }

        return "";
    }

    private IEnumerator PlayReceiverUniversalAnimationRoutine(
        Transform receiverTarget,
        bool isWine)
    {
        if (receiverTarget == null)
        {
            yield break;
        }

        Transform actorRoot =
            GetDeliveryActorRoot(receiverTarget);

        if (actorRoot == null)
        {
            actorRoot = receiverTarget;
        }

        Animator animator =
            actorRoot.GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            animator =
                actorRoot.GetComponentInParent<Animator>();
        }

        float duration =
            Mathf.Max(
                0.6f,
                receiverCustomAnimationSeconds);

        string requestedState =
            GetReceiverCustomAnimationState(
                receiverTarget,
                isWine);

        if (animator != null
            && animator.runtimeAnimatorController != null)
        {
            List<string> candidates = new List<string>();

            if (!string.IsNullOrWhiteSpace(requestedState))
            {
                candidates.Add(requestedState);
            }

            // 指定 State 找不到時再找常見名稱。
            candidates.Add("Thank");
            candidates.Add("ThankYou");
            candidates.Add("Thanks");
            candidates.Add("Wave");
            candidates.Add("Bow");
            candidates.Add("Celebrate");
            candidates.Add("Cheer");
            candidates.Add("Happy");
            candidates.Add("Clap");

            for (int i = 0; i < candidates.Count; i++)
            {
                string stateName = candidates[i];

                if (string.IsNullOrWhiteSpace(stateName))
                {
                    continue;
                }

                int stateHash =
                    Animator.StringToHash(stateName);

                if (!animator.HasState(0, stateHash))
                {
                    continue;
                }

                animator.applyRootMotion = false;
                animator.CrossFade(stateHash, 0.12f, 0);

                bool debugIsFemale =
                    IsFemaleThankYouReceiver(
                        receiverTarget);

                Debug.Log(
                    "[Chapter1 ReceiverAnimation] NPC="
                    + receiverTarget.name
                    + " Gender="
                    + (debugIsFemale ? "Female" : "Male")
                    + " State="
                    + stateName);

                yield return new WaitForSeconds(duration);

                string returnState =
                    string.IsNullOrWhiteSpace(receiverThankYouReturnStateName)
                        ? deliveryTargetIdleStateName
                        : receiverThankYouReturnStateName.Trim();

                if (!string.IsNullOrWhiteSpace(returnState))
                {
                    int returnHash =
                        Animator.StringToHash(returnState);

                    if (animator.HasState(0, returnHash))
                    {
                        animator.CrossFade(
                            returnHash,
                            0.18f,
                            0);
                    }
                }

                yield break;
            }
        }

        // 沒有同名 State 或 Controller 時，Humanoid 仍做自然感謝姿勢。
        if (fallbackToNaturalReceiverGesture)
        {
            GameObject driverObject =
                animator != null
                    ? animator.gameObject
                    : actorRoot.gameObject;

            Chapter1ReceiverNaturalGestureDriver driver =
                driverObject.GetComponent<Chapter1ReceiverNaturalGestureDriver>();

            if (driver == null)
            {
                driver =
                    driverObject.AddComponent<Chapter1ReceiverNaturalGestureDriver>();
            }

            bool started =
                driver.PlayGesture(
                    animator,
                    actorRoot,
                    Mathf.Max(0.8f, naturalReceiverGestureSeconds),
                    naturalReceiverChestBowDegrees,
                    naturalReceiverHeadNodDegrees,
                    naturalReceiverArmForwardDegrees,
                    naturalReceiverForearmDegrees);

            if (started)
            {
                Debug.Log(
                    "[Chapter1 ReceiverAnimation] NPC="
                    + receiverTarget.name
                    + " 使用自然感謝動作");

                yield return new WaitForSeconds(
                    Mathf.Max(
                        0.8f,
                        naturalReceiverGestureSeconds));

                yield break;
            }
        }

        Debug.LogWarning(
            "[Chapter1 ReceiverAnimation] NPC="
            + receiverTarget.name
            + " 找不到可播放動畫。請確認 Animator Controller / Avatar / State 名稱。");
    }

    private IEnumerator ForceVisibleFoodCelebrationRoutine(Transform receiverTarget)
    {
        if (receiverTarget == null)
        {
            yield break;
        }

        Transform actorRoot =
            GetDeliveryActorRoot(receiverTarget);

        if (actorRoot == null)
        {
            actorRoot = receiverTarget;
        }

        Animator animator =
            actorRoot.GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            animator =
                actorRoot.GetComponentInParent<Animator>();
        }

        if (debugFoodReceiverCelebration)
        {
            Debug.Log(
                "[Chapter1 FoodCelebrate] receiver="
                + receiverTarget.name
                + " actorRoot="
                + actorRoot.name
                + " animator="
                + (animator != null ? animator.name : "None"));
        }

        float duration =
            Mathf.Max(
                0.8f,
                naturalReceiverGestureSeconds);

        // 1. 只有「真的存在」的動畫 State 才播放。
        // 不再把 Talk 當慶祝動畫，避免找到一個幾乎不動的 Talk 後直接結束。
        if (animator != null
            && animator.runtimeAnimatorController != null)
        {
            List<string> candidates = new List<string>();

            if (!string.IsNullOrWhiteSpace(foodReceiverCustomAnimationState))
            {
                candidates.Add(foodReceiverCustomAnimationState.Trim());
            }

            candidates.Add("Celebrate");
            candidates.Add("Cheer");
            candidates.Add("Happy");
            candidates.Add("Clap");
            candidates.Add("Wave");
            candidates.Add("Thank");
            candidates.Add("ThankYou");
            candidates.Add("Bow");

            for (int i = 0; i < candidates.Count; i++)
            {
                string stateName = candidates[i];

                if (string.IsNullOrWhiteSpace(stateName))
                {
                    continue;
                }

                int stateHash =
                    Animator.StringToHash(stateName);

                if (!animator.HasState(0, stateHash))
                {
                    continue;
                }

                animator.applyRootMotion = false;
                animator.CrossFade(stateHash, 0.12f, 0);

                if (debugFoodReceiverCelebration)
                {
                    Debug.Log(
                        "[Chapter1 FoodCelebrate] 使用 Animator State："
                        + stateName
                        + " / NPC="
                        + receiverTarget.name);
                }

                yield return new WaitForSeconds(duration);

                string returnState =
                    string.IsNullOrWhiteSpace(receiverThankYouReturnStateName)
                        ? deliveryTargetIdleStateName
                        : receiverThankYouReturnStateName.Trim();

                if (!string.IsNullOrWhiteSpace(returnState))
                {
                    int returnHash =
                        Animator.StringToHash(returnState);

                    if (animator.HasState(0, returnHash))
                    {
                        animator.CrossFade(returnHash, 0.18f, 0);
                    }
                }

                yield break;
            }
        }

        // 2. 沒有真正動畫時，交給 LateUpdate Driver。
        // LateUpdate 發生在 Animator 更新之後、畫面 Render 之前，
        // 所以這次骨頭動作真的會出現在畫面上，不會再被 Animator 吃掉。
        GameObject driverObject =
            animator != null
                ? animator.gameObject
                : actorRoot.gameObject;

        Chapter1ReceiverNaturalGestureDriver driver =
            driverObject.GetComponent<Chapter1ReceiverNaturalGestureDriver>();

        if (driver == null)
        {
            driver =
                driverObject.AddComponent<Chapter1ReceiverNaturalGestureDriver>();
        }

        bool started =
            driver.PlayGesture(
                animator,
                actorRoot,
                duration,
                naturalReceiverChestBowDegrees,
                naturalReceiverHeadNodDegrees,
                naturalReceiverArmForwardDegrees,
                naturalReceiverForearmDegrees);

        if (debugFoodReceiverCelebration)
        {
            Debug.Log(
                "[Chapter1 FoodCelebrate] LateUpdate自然動作="
                + started
                + " / NPC="
                + receiverTarget.name);
        }

        if (started)
        {
            yield return new WaitForSeconds(duration);
            yield break;
        }

        // 3. 最後保底：如果模型不是 Humanoid，也至少做非常小的自然鞠躬。
        Quaternion originalRotation = actorRoot.rotation;
        float elapsed = 0f;

        while (elapsed < duration
            && actorRoot != null)
        {
            elapsed += Time.deltaTime;

            float t =
                Mathf.Clamp01(
                    elapsed / duration);

            float envelope =
                Mathf.Sin(t * Mathf.PI);

            actorRoot.rotation =
                originalRotation
                * Quaternion.Euler(
                    naturalReceiverChestBowDegrees
                    * 0.55f
                    * envelope,
                    0f,
                    0f);

            yield return null;
        }

        if (actorRoot != null)
        {
            actorRoot.rotation = originalRotation;
        }
    }

    private float ShowReceiverLine(bool isWine, Transform receiver, string speaker, string line, float seconds)
    {
        AudioSource voice = null;
        if (receiver && !GameLanguageSettings.ChineseVoice)
        {
            if (receiverSpeechSource) receiverSpeechSource.Stop();
            AudioClip clip = WeddingRecording(line);
            if (!clip)
            {
                if (weddingElder && isWine && receiver != weddingElder)
                {
                    // The source transcript for this recording is exactly "Mhuwe su bale."
                    clip = Resources.Load<AudioClip>("Chapter3Voice/Audio/f68329268836638b9bc4");
                    line = "非常謝謝你。";
                }
                else
                {
                    clip = IsFemaleThankYouReceiver(receiver) ? femaleReceiverThanksVoice : maleReceiverThanksVoice;
                    if (!clip) clip = isWine ? wineReceiverThanksVoice : foodReceiverThanksVoice;
                    if (!clip) clip = receiverThanksVoice;
                    if (weddingElder && !isWine && clip == femaleReceiverThanksVoice) line = "謝謝你。";
                }
            }
            if (clip)
            {
                voice = PlayReceiverThanksVoiceAtPosition(clip, GetReceiverFacePosition(receiver));
                receiverSpeechSource = voice;
                seconds = Mathf.Max(seconds, clip.length);
            }
        }
        return ShowCharacterLine(receiver, speaker, line, seconds, voice);
    }

    private bool IsFemaleThankYouReceiver(Transform receiverTarget)
    {
        if (receiverTarget == null)
        {
            return false;
        }

        Transform receiverRoot =
            GetDeliveryActorRoot(receiverTarget);

        if (receiverRoot == null)
        {
            receiverRoot = receiverTarget;
        }

        // 手動指定優先。
        if (IsTransformInReceiverList(receiverRoot, femaleThankYouTargets)
            || IsTransformInReceiverList(receiverTarget, femaleThankYouTargets))
        {
            return true;
        }

        if (IsTransformInReceiverList(receiverRoot, maleThankYouTargets)
            || IsTransformInReceiverList(receiverTarget, maleThankYouTargets))
        {
            return false;
        }

        if (!autoDetectReceiverGenderByName)
        {
            return false;
        }

        string combinedName =
            (receiverRoot.name + " " + receiverTarget.name)
            .ToLowerInvariant();

        string[] femaleKeywords =
        {
            "女",
            "新娘",
            "female",
            "woman",
            "girl",
            "bride",
            "mother",
            "sister",
            "mom",
            "woman"
        };

        for (int i = 0; i < femaleKeywords.Length; i++)
        {
            if (combinedName.Contains(femaleKeywords[i]))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsTransformInReceiverList(
        Transform candidate,
        Transform[] list)
    {
        if (candidate == null
            || list == null)
        {
            return false;
        }

        for (int i = 0; i < list.Length; i++)
        {
            Transform assigned = list[i];

            if (assigned == null)
            {
                continue;
            }

            if (candidate == assigned
                || candidate.IsChildOf(assigned)
                || assigned.IsChildOf(candidate))
            {
                return true;
            }
        }

        return false;
    }

    private AudioSource PlayReceiverThanksVoiceAtPosition(
        AudioClip clip,
        Vector3 position)
    {
        GameObject temp = new GameObject("Chapter1_ReceiverThanksVoice");

        temp.transform.position = position;

        AudioSource source =
            temp.AddComponent<AudioSource>();

        source.clip = clip;
        source.volume =
            Mathf.Clamp01(
                receiverThanksVoiceVolume);

        source.spatialBlend =
            Mathf.Clamp01(
                receiverThanksSpatialBlend);

        source.minDistance =
            Mathf.Max(
                0.1f,
                receiverThanksMinDistance);

        source.maxDistance =
            Mathf.Max(
                source.minDistance + 0.1f,
                receiverThanksMaxDistance);

        source.rolloffMode =
            AudioRolloffMode.Logarithmic;

        source.loop = false;
        source.playOnAwake = false;
        source.dopplerLevel = 0f;
        source.priority = 64;

        source.Play();

        Destroy(temp, clip.length + .15f);
        return source;
    }

    private IEnumerator PlayReceiverThanks2D(AudioClip clip, float volume)
    {
        if(GameLanguageSettings.ChineseVoice)yield break;
        if (clip == null)
        {
            yield break;
        }

        GameObject temp =
            new GameObject("Chapter1_ReceiverThanksAudio");

        AudioSource source =
            temp.AddComponent<AudioSource>();

        source.clip = clip;
        source.volume = volume;
        source.spatialBlend = 0f;
        source.loop = false;
        source.Play();

        yield return new WaitForSeconds(
            Mathf.Max(
                0.1f,
                clip.length + 0.1f));

        if (temp != null)
        {
            Destroy(temp);
        }
    }

    private IEnumerator PlayReceiverThankYouMotionRoutine(
        Transform receiverTarget,
        bool isWine)
    {
        if (receiverTarget == null)
        {
            yield break;
        }

        bool isFood = !isWine;

        Transform receiverRoot =
            GetDeliveryActorRoot(receiverTarget);

        if (receiverRoot == null)
        {
            receiverRoot = receiverTarget;
        }

        Animator animator =
            receiverRoot.GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            animator =
                receiverRoot.GetComponentInParent<Animator>();
        }

        float duration =
            Mathf.Max(
                0.4f,
                isFood
                    ? foodReceiverCelebrateMotionSeconds
                    : receiverThankYouMotionSeconds);

        // 1. 優先播放角色本來就有的動作。
        if (animator != null
            && animator.runtimeAnimatorController != null)
        {
            string[] candidates =
                isFood
                    ? new string[]
                    {
                        "Celebrate",
                        "Cheer",
                        "Happy",
                        "Clap",
                        "Dance",
                        "Wave",
                        "Thank",
                        "Thanks",
                        "ThankYou",
                        "Bow",
                        "Talk"
                    }
                    : new string[]
                    {
                        "Thank",
                        "Thanks",
                        "ThankYou",
                        "Bow",
                        "Wave",
                        "Talk"
                    };

            bool shouldPreferAnimator =
                isFood
                    ? preferAnimatorCelebrateMotionForFood
                    : preferAnimatorThankYouMotion;

            if (shouldPreferAnimator)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    int stateHash =
                        Animator.StringToHash(candidates[i]);

                    if (!animator.HasState(0, stateHash))
                    {
                        continue;
                    }

                    animator.applyRootMotion = false;
                    animator.CrossFade(stateHash, 0.12f, 0);

                    yield return new WaitForSeconds(duration);

                    string returnState =
                        string.IsNullOrWhiteSpace(receiverThankYouReturnStateName)
                            ? deliveryTargetIdleStateName
                            : receiverThankYouReturnStateName.Trim();

                    if (!string.IsNullOrWhiteSpace(returnState))
                    {
                        int returnHash =
                            Animator.StringToHash(returnState);

                        if (animator.HasState(0, returnHash))
                        {
                            animator.CrossFade(
                                returnHash,
                                0.18f,
                                0);
                        }
                    }

                    yield break;
                }
            }
        }

        // 2. 沒有現成動畫時，直接做「一定看得到」的程式動作。
        // 之前只改骨頭，有些匯入模型會被 Animator 每幀蓋掉，所以這版同時動角色 Visual Root。
        Transform visualRoot = animator != null ? animator.transform : receiverRoot;

        Vector3 originalVisualLocalPosition =
            visualRoot != null ? visualRoot.localPosition : Vector3.zero;

        Quaternion originalVisualLocalRotation =
            visualRoot != null ? visualRoot.localRotation : Quaternion.identity;

        Vector3 originalVisualLocalScale =
            visualRoot != null ? visualRoot.localScale : Vector3.one;

        Transform head = null;
        Transform rightUpperArm = null;
        Transform rightForearm = null;
        Transform leftUpperArm = null;
        Transform leftForearm = null;

        if (animator != null
            && animator.avatar != null
            && animator.avatar.isValid
            && animator.isHuman)
        {
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightForearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            leftForearm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        }

        float elapsed = 0f;
        int beatCount =
            Mathf.Clamp(
                isFood ? foodReceiverCelebrateNodCount : receiverThankYouNodCount,
                1,
                3);

        while (elapsed < duration)
        {
            // 等 Animator 寫完，再疊我們自己的動作。
            yield return new WaitForEndOfFrame();

            if (visualRoot == null)
            {
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float envelope = Mathf.Sin(t * Mathf.PI);
            float beat = Mathf.Sin(t * Mathf.PI * beatCount);

            if (isFood)
            {
                // 整個模型做明顯的小慶祝：上下彈、左右擺、輕微縮放。
                float bounce =
                    Mathf.Max(0f, beat)
                    * Mathf.Max(0.02f, foodReceiverCelebrateBounceHeight);

                float sway =
                    Mathf.Sin(t * Mathf.PI * 2f)
                    * foodReceiverCelebrateBodySwayDegrees
                    * envelope;

                float scalePulse =
                    1f
                    + Mathf.Max(0f, beat)
                    * Mathf.Max(0f, foodReceiverCelebrateScalePulse);

                visualRoot.localPosition =
                    originalVisualLocalPosition
                    + Vector3.up * bounce;

                visualRoot.localRotation =
                    originalVisualLocalRotation
                    * Quaternion.Euler(0f, 0f, sway);

                visualRoot.localScale =
                    Vector3.Scale(
                        originalVisualLocalScale,
                        new Vector3(1f, scalePulse, 1f));

                // Humanoid 的話再疊雙手抬起，看起來更像開心收到食物。
                float armEnvelope = Mathf.Max(0f, envelope);
                float handLift = Mathf.Max(8f, foodReceiverCelebrateHandLiftDegrees);

                if (rightUpperArm != null)
                {
                    rightUpperArm.localRotation =
                        rightUpperArm.localRotation
                        * Quaternion.Euler(0f, 0f, -handLift * 0.55f * armEnvelope);
                }

                if (rightForearm != null)
                {
                    rightForearm.localRotation =
                        rightForearm.localRotation
                        * Quaternion.Euler(-handLift * 0.85f * armEnvelope, 0f, 0f);
                }

                if (leftUpperArm != null)
                {
                    leftUpperArm.localRotation =
                        leftUpperArm.localRotation
                        * Quaternion.Euler(0f, 0f, handLift * 0.55f * armEnvelope);
                }

                if (leftForearm != null)
                {
                    leftForearm.localRotation =
                        leftForearm.localRotation
                        * Quaternion.Euler(-handLift * 0.75f * armEnvelope, 0f, 0f);
                }

                if (head != null)
                {
                    head.localRotation =
                        head.localRotation
                        * Quaternion.Euler(
                            receiverThankYouNodDegrees
                            * 0.7f
                            * Mathf.Max(0f, beat),
                            0f,
                            0f);
                }
            }
            else
            {
                // 送酒維持比較克制的謝謝動作。
                visualRoot.localRotation =
                    originalVisualLocalRotation
                    * Quaternion.Euler(
                        receiverThankYouNodDegrees * 0.18f * envelope,
                        0f,
                        0f);

                if (rightUpperArm != null)
                {
                    rightUpperArm.localRotation =
                        rightUpperArm.localRotation
                        * Quaternion.Euler(
                            0f,
                            0f,
                            -receiverThankYouHandLiftDegrees * 0.45f * envelope);
                }

                if (rightForearm != null)
                {
                    rightForearm.localRotation =
                        rightForearm.localRotation
                        * Quaternion.Euler(
                            -receiverThankYouHandLiftDegrees * envelope,
                            0f,
                            0f);
                }
            }
        }

        // 一定恢復原本模型 Transform，避免角色永久歪掉或變大。
        if (visualRoot != null)
        {
            visualRoot.localPosition = originalVisualLocalPosition;
            visualRoot.localRotation = originalVisualLocalRotation;
            visualRoot.localScale = originalVisualLocalScale;
        }
    }

    private void PlayGiveItemAnimation(bool isWine, string receiverName, string receiverLine, Transform receiverTarget = null)
    {
        if (!playInteractionAnimations)
        {
            StartCoroutine(ReceiverDialogueOnlyRoutine(
                isWine, receiverName,
                receiverLine,
                receiverTarget));
            return;
        }

        StartCoroutine(GiveItemAnimationRoutine(isWine, receiverName, receiverLine, receiverTarget));
    }

    private IEnumerator GiveItemAnimationRoutine(bool isWine, string receiverName, string receiverLine, Transform receiverTarget)
    {
        interactionAnimationRunning = true;
        bool shouldGuidePlayer =
            !usePhysicalWeddingDelivery
            && !manualWalkForItemTasks
            && guidePlayerDuringItemInteractions
            && GetDancePlayerRoot() != null;

        bool shouldLockControl =
            !manualWalkForItemTasks
            && (lockPlayerDuringInteractionAnimation || shouldGuidePlayer);

        if (shouldLockControl)
        {
            SetPlayerControl(false);
        }

        GameObject prop = CreateHeldProp(isWine);
        Vector3 pickupPosition = GetItemPickupPosition(isWine);
        Vector3 receiverPosition = GetItemReceiverPosition(isWine, receiverTarget);
        prop.transform.position = pickupPosition;

        Renderer[] sourceRenderers = null;
        bool[] sourceRendererStates = null;
        if (isWine
            && hideWineBottleSourceWhileCarried
            && wineBottleTemplate != null
            && wineBottleTemplate.scene.IsValid())
        {
            sourceRenderers = wineBottleTemplate.GetComponentsInChildren<Renderer>(true);
            sourceRendererStates = new bool[sourceRenderers.Length];
            for (int i = 0; i < sourceRenderers.Length; i++)
            {
                if (sourceRenderers[i] == null)
                {
                    continue;
                }

                sourceRendererStates[i] = sourceRenderers[i].enabled;
                sourceRenderers[i].enabled = false;
            }
        }

        if (shouldGuidePlayer)
        {

            Vector3 currentPlayerPosition = GetCurrentPlayerPosition();
            Vector3 pickupCameraPosition = GetApproachCameraPosition(pickupPosition, currentPlayerPosition, guidedPickupDistance);
            yield return MovePlayerCameraToPosition(pickupCameraPosition, pickupPosition, guidedWalkToPickupSeconds, null);

            Vector3 handPosition = GetCarriedPropPosition();
            yield return MovePropToPosition(prop, pickupPosition, handPosition, 0.35f, 0.15f);
            yield return HoldPropInView(prop, firstPersonHoldSeconds);

            Vector3 receiverCameraPosition = GetApproachCameraPosition(receiverPosition, pickupPosition, guidedReceiverDistance);
            yield return MovePlayerCameraToPosition(receiverCameraPosition, receiverPosition, guidedWalkToReceiverSeconds, prop);
            yield return HoldPropInView(prop, 0.25f);

            yield return MovePropToPosition(prop, GetCarriedPropPosition(), receiverPosition, guidedGiveSeconds, 0.12f);
        }
        else
        {
            if (manualWalkForItemTasks)
            {
                // 玩家已經自己走到 NPC 旁邊，只播放近距離的交付動作，不移動 XR Origin。
                Vector3 handPosition = GetCarriedPropPosition();
                prop.transform.position = handPosition;
                yield return HoldPropInView(prop, 0.18f);
                yield return MovePropToPosition(
                    prop,
                    GetCarriedPropPosition(),
                    receiverPosition,
                    Mathf.Max(0.25f, guidedGiveSeconds),
                    0.12f);
            }
            else
            {
                yield return MovePropToPosition(prop, pickupPosition, receiverPosition, interactionAnimationSeconds, interactionArcHeight);
            }
        }

        prop.transform.position = receiverPosition;
        Destroy(prop, 0.15f);

        if (sourceRenderers != null && sourceRendererStates != null)
        {
            for (int i = 0; i < sourceRenderers.Length; i++)
            {
                if (sourceRenderers[i] != null)
                {
                    sourceRenderers[i].enabled = sourceRendererStates[i];
                }
            }
        }

        yield return FocusOnReceiverDuringDialogue(
            isWine, receiverName,
            receiverLine,
            receiverTarget);

        if (shouldLockControl)
        {
            SetPlayerControl(true);
        }

        interactionAnimationRunning = false;
    }

    private IEnumerator ReceiverDialogueOnlyRoutine(
        bool isWine, string receiverName,
        string receiverLine,
        Transform receiverTarget)
    {
        interactionAnimationRunning = true;
        yield return FocusOnReceiverDuringDialogue(
            isWine, receiverName,
            receiverLine,
            receiverTarget);
        interactionAnimationRunning = false;
    }

    private Transform GetPlayerHandsRoot()
    {
        if (playerHandsRoot != null)
        {
            return playerHandsRoot;
        }

        if (!string.IsNullOrWhiteSpace(playerHandsObjectName))
        {
            Transform found =
                FindTransformByName(
                    playerHandsObjectName.Trim());

            if (found != null)
            {
                playerHandsRoot = found;
                return playerHandsRoot;
            }
        }

        return null;
    }

    private Renderer[] HidePlayerHandRenderers(
        out bool[] originalStates, bool force = false)
    {
        originalStates = null;

        if (!force && !hidePlayerHandsDuringReceiverDialogue)
        {
            return null;
        }

        Transform handsRoot =
            GetPlayerHandsRoot();

        if (handsRoot == null)
        {
            return null;
        }

        Renderer[] renderers =
            handsRoot.GetComponentsInChildren<Renderer>(true);

        originalStates =
            new bool[renderers.Length];

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];

            if (renderer == null)
            {
                continue;
            }

            originalStates[i] =
                renderer.enabled;

            renderer.enabled = false;
        }

        return renderers;
    }

    private void RestorePlayerHandRenderers(
        Renderer[] renderers,
        bool[] originalStates)
    {
        if (renderers == null
            || originalStates == null)
        {
            return;
        }

        int count =
            Mathf.Min(
                renderers.Length,
                originalStates.Length);

        for (int i = 0; i < count; i++)
        {
            Renderer renderer = renderers[i];

            if (renderer != null)
            {
                renderer.enabled =
                    originalStates[i];
            }
        }
    }

    private IEnumerator FocusOnReceiverDuringDialogue(
        bool isWine, string receiverName,
        string receiverLine,
        Transform receiverTarget)
    {
        Renderer[] hiddenHandRenderers = null;
        bool[] hiddenHandRendererStates = null;

        if (hidePlayerHandsDuringReceiverDialogue)
        {
            hiddenHandRenderers =
                HidePlayerHandRenderers(
                    out hiddenHandRendererStates);
        }

        float holdSeconds = Mathf.Max(0.5f, receiverDialogueHoldSeconds);
        if (receiverLine == ElderInvitation && elderPose)
        {
            holdSeconds = Mathf.Max(holdSeconds, 4.8f);
            StartCoroutine(MakeRoomForPlayer());
        }
        // The standing origin supplies this wedding's dialogue view. Keep the
        // tracked eye on the player throughout the exchange and the return to play.
        if (weddingElder || !focusCameraOnReceiverDialogue || receiverTarget == null)
        {
            holdSeconds = Mathf.Max(holdSeconds, ShowReceiverLine(isWine, receiverTarget, receiverName, receiverLine, holdSeconds));
            yield return new WaitForSeconds(holdSeconds);

            RestorePlayerHandRenderers(
                hiddenHandRenderers,
                hiddenHandRendererStates);

            yield break;
        }

        Transform playerRootTransform = GetDancePlayerRoot();
        Transform playerView = GetPlayerViewTransform();
        if (playerRootTransform == null || playerView == null)
        {
            holdSeconds = Mathf.Max(holdSeconds, ShowReceiverLine(isWine, receiverTarget, receiverName, receiverLine, holdSeconds));
            yield return new WaitForSeconds(holdSeconds);

            RestorePlayerHandRenderers(
                hiddenHandRenderers,
                hiddenHandRendererStates);

            yield break;
        }

        Transform receiverRoot = GetDeliveryActorRoot(receiverTarget);
        if (receiverRoot == null)
        {
            receiverRoot = receiverTarget;
        }

        Vector3 originalViewPosition = playerView.position;
        Quaternion originalViewRotation = playerView.rotation;
        Vector3 originalViewLocalPosition = playerView.localPosition;
        Quaternion originalViewLocalRotation = playerView.localRotation;
        Quaternion originalReceiverRotation = receiverRoot.rotation;
        Chapter1FaceFire faceFire = receiverRoot.GetComponentInChildren<Chapter1FaceFire>(true);
        bool faceFireWasEnabled = faceFire != null && faceFire.enabled;
        if (faceFire != null)
        {
            faceFire.enabled = false;
        }

        SetPlayerControl(false);

        List<Behaviour> trackedPoseDrivers = DisableCameraTrackedPoseDrivers(playerView);
        GetReceiverDialogueCameraPose(
            receiverRoot,
            playerView,
            out Vector3 dialogueCameraPosition,
            out Quaternion dialogueCameraRotation);
        if (receiverLine == ElderInvitation && elderPose && elderPose.Head)
        {
            // Frame the waving hand, face and cup together on this much larger authored avatar.
            float height = elderPose.Height;
            Vector3 focus = elderPose.Head.position - Vector3.up * (.23f * height);
            dialogueCameraPosition = focus + (elderPose.Forward * 1.12f + elderPose.Right * .16f + Vector3.up * .06f) * height;
            dialogueCameraRotation = Quaternion.LookRotation(focus - dialogueCameraPosition, Vector3.up);
        }
        Quaternion focusedReceiverRotation =
            keepReceiverFacingPlayerDuringDialogue
                ? originalReceiverRotation
                : GetHorizontalLookRotation(
                    receiverRoot,
                    dialogueCameraPosition,
                    originalReceiverRotation);

        float panDuration = Mathf.Max(0.05f, receiverDialoguePanSeconds);
        float elapsed = 0f;
        while (elapsed < panDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / panDuration));
            playerView.SetPositionAndRotation(
                Vector3.Lerp(originalViewPosition, dialogueCameraPosition, t),
                Quaternion.Slerp(originalViewRotation, dialogueCameraRotation, t));
            receiverRoot.rotation = Quaternion.Slerp(
                originalReceiverRotation,
                focusedReceiverRotation,
                t);
            yield return null;
        }

        playerView.SetPositionAndRotation(dialogueCameraPosition, dialogueCameraRotation);
        receiverRoot.rotation = focusedReceiverRotation;
        holdSeconds = Mathf.Max(holdSeconds, ShowReceiverLine(isWine, receiverTarget, receiverName, receiverLine, holdSeconds));

        elapsed = 0f;
        while (elapsed < holdSeconds)
        {
            elapsed += Time.deltaTime;
            playerView.SetPositionAndRotation(dialogueCameraPosition, dialogueCameraRotation);
            receiverRoot.rotation = focusedReceiverRotation;
            yield return null;
        }

        float returnDuration = Mathf.Max(0.05f, receiverDialogueReturnSeconds);
        elapsed = 0f;
        while (elapsed < returnDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / returnDuration));
            playerView.SetPositionAndRotation(
                Vector3.Lerp(dialogueCameraPosition, originalViewPosition, t),
                Quaternion.Slerp(dialogueCameraRotation, originalViewRotation, t));

            if (!keepReceiverFacingPlayerDuringDialogue)
            {
                receiverRoot.rotation = Quaternion.Slerp(
                    focusedReceiverRotation,
                    originalReceiverRotation,
                    t);
            }

            yield return null;
        }

        playerView.localPosition = originalViewLocalPosition;
        playerView.localRotation = originalViewLocalRotation;

        if (!keepReceiverFacingPlayerDuringDialogue)
        {
            receiverRoot.rotation = originalReceiverRotation;
        }
        RestoreCameraTrackedPoseDrivers(trackedPoseDrivers);
        if (faceFire != null)
        {
            faceFire.enabled = faceFireWasEnabled;
        }

        RestorePlayerHandRenderers(
            hiddenHandRenderers,
            hiddenHandRendererStates);

        if (!policeSequenceStarted && !waitingForChoice && !chapterCompleted)
        {
            SetPlayerControl(true);
        }
    }

    private List<Behaviour> DisableCameraTrackedPoseDrivers(Transform playerView)
    {
        List<Behaviour> disabledDrivers = new List<Behaviour>();
        if (playerView == null || UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid)
        {
            return disabledDrivers;
        }

        Transform current = playerView;
        while (current != null)
        {
            Behaviour[] behaviours = current.GetComponents<Behaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                Behaviour behaviour = behaviours[i];
                if (behaviour == null || !behaviour.enabled)
                {
                    continue;
                }

                string typeName = behaviour.GetType().Name;
                if (typeName.IndexOf("TrackedPoseDriver", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                behaviour.enabled = false;
                disabledDrivers.Add(behaviour);
            }

            current = current.parent;
        }

        return disabledDrivers;
    }

    private Chapter1CinematicCameraPoseLock BeginCinematicCameraPoseLock(
        Transform playerView)
    {
        if (playerView == null)
        {
            return null;
        }

        Chapter1CinematicCameraPoseLock poseLock =
            playerView.GetComponent<Chapter1CinematicCameraPoseLock>();
        if (poseLock == null)
        {
            poseLock =
                playerView.gameObject.AddComponent<Chapter1CinematicCameraPoseLock>();
        }

        Transform rigRoot = GetDancePlayerRoot();
        if (rigRoot == playerView || !playerView.IsChildOf(rigRoot))
        {
            rigRoot = null;
        }

        poseLock.Configure(playerView, rigRoot);
        poseLock.LockPose(playerView.position, playerView.rotation);
        return poseLock;
    }

    private static void SetCinematicCameraPose(
        Transform playerView,
        Chapter1CinematicCameraPoseLock poseLock,
        Vector3 position,
        Quaternion rotation)
    {
        if (playerView == null)
        {
            return;
        }

        if (poseLock != null)
        {
            poseLock.LockPose(position, rotation);
            return;
        }

        if (!UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid)
            playerView.SetPositionAndRotation(position, rotation);
    }

    private static void EndCinematicCameraPoseLock(
        Chapter1CinematicCameraPoseLock poseLock)
    {
        if (poseLock != null)
        {
            poseLock.Release();
        }
    }

    private void RestoreCameraTrackedPoseDrivers(List<Behaviour> trackedPoseDrivers)
    {
        if (trackedPoseDrivers == null)
        {
            return;
        }

        for (int i = 0; i < trackedPoseDrivers.Count; i++)
        {
            if (trackedPoseDrivers[i] != null)
            {
                trackedPoseDrivers[i].enabled = true;
            }
        }
    }

    private void GetReceiverDialogueCameraPose(
        Transform receiverRoot,
        Transform playerView,
        out Vector3 cameraPosition,
        out Quaternion cameraRotation)
    {
        Vector3 facePosition = GetReceiverFacePosition(receiverRoot);
        Vector3 framingCenter = facePosition - Vector3.up * 0.28f;
        float framingHeight = Mathf.Max(0.8f, receiverFallbackFaceHeight * 0.72f);
        float framingWidth = framingHeight * 0.75f;

        bool hasVisualBounds = TryGetReceiverVisualBounds(receiverRoot, out Bounds actorBounds);
        if (TryGetReceiverSkeletonFrame(
            receiverRoot,
            hasVisualBounds ? actorBounds : default(Bounds),
            hasVisualBounds,
            out Vector3 skeletonCenter,
            out float skeletonHeight,
            out float skeletonWidth))
        {
            framingCenter = skeletonCenter;
            framingHeight = skeletonHeight;
            framingWidth = skeletonWidth;
        }
        else if (hasVisualBounds)
        {
            float bodyHeight = Mathf.Max(0.2f, actorBounds.size.y);
            float upperBodyBottom = Mathf.Lerp(
                actorBounds.min.y,
                actorBounds.max.y,
                Mathf.Clamp(receiverDialogueUpperBodyBottomRatio, 0.2f, 0.6f));
            float top = actorBounds.max.y;

            framingCenter = new Vector3(
                actorBounds.center.x,
                (upperBodyBottom + top) * 0.5f,
                actorBounds.center.z);
            framingHeight = Mathf.Max(0.4f, top - upperBodyBottom);
            framingWidth = Mathf.Max(
                actorBounds.size.x,
                actorBounds.size.z) * 0.9f;

            // Keep the head as the source of truth if clothing bounds stop below it.
            if (facePosition.y > top - bodyHeight * 0.18f)
            {
                float headTop = facePosition.y + bodyHeight * 0.1f;
                framingCenter.y = (upperBodyBottom + headTop) * 0.5f;
                framingHeight = Mathf.Max(framingHeight, headTop - upperBodyBottom);
            }
        }

        Debug.Log(
            "[Chapter1 ReceiverCamera] target=" + receiverRoot.name
            + ", center=" + framingCenter.ToString("F2")
            + ", frame=" + framingWidth.ToString("0.00")
            + "x" + framingHeight.ToString("0.00"));

        float verticalFov = 60f;
        float aspect = 16f / 9f;
        Camera viewCamera = playerView != null ? playerView.GetComponent<Camera>() : null;
        if (viewCamera != null)
        {
            verticalFov = Mathf.Clamp(viewCamera.fieldOfView, 30f, 100f);
            aspect = Mathf.Max(0.5f, viewCamera.aspect);
        }

        float padding = Mathf.Max(1.05f, receiverDialogueFramePadding);
        float verticalTangent = Mathf.Tan(verticalFov * Mathf.Deg2Rad * 0.5f);
        float horizontalTangent = verticalTangent * aspect;
        float heightDistance = framingHeight * 0.5f * padding / Mathf.Max(0.1f, verticalTangent);
        float widthDistance = framingWidth * 0.5f * padding / Mathf.Max(0.1f, horizontalTangent);
        float distance = Mathf.Max(
            Mathf.Max(1f, receiverDialogueCameraDistance),
            Mathf.Max(heightDistance, widthDistance));
        distance = Mathf.Min(distance, Mathf.Max(1f, receiverDialogueMaxCameraDistance));

        Vector3 cameraSide = playerView != null
            ? playerView.position - framingCenter
            : -receiverRoot.forward;
        cameraSide.y = 0f;
        if (cameraSide.sqrMagnitude < 0.01f)
        {
            cameraSide = -receiverRoot.forward;
            cameraSide.y = 0f;
        }
        if (cameraSide.sqrMagnitude < 0.01f)
        {
            cameraSide = Vector3.back;
        }

        cameraPosition = framingCenter + cameraSide.normalized * distance;
        Vector3 lookDirection = framingCenter - cameraPosition;
        cameraRotation = lookDirection.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(lookDirection.normalized, Vector3.up)
            : (playerView != null ? playerView.rotation : Quaternion.identity);
    }

    private bool TryGetReceiverSkeletonFrame(
        Transform receiverRoot,
        Bounds actorBounds,
        bool hasVisualBounds,
        out Vector3 framingCenter,
        out float framingHeight,
        out float framingWidth)
    {
        framingCenter = Vector3.zero;
        framingHeight = 0f;
        framingWidth = 0f;

        if (!TryGetReceiverHeadBonePosition(receiverRoot, out Vector3 headPosition))
        {
            return false;
        }

        bool hasHips = TryGetReceiverHipsBonePosition(receiverRoot, out Vector3 hipsPosition);
        bool hasFeet = TryGetReceiverFeetY(receiverRoot, out float feetY);

        float estimatedBodyHeight;
        if (hasFeet && headPosition.y > feetY + 0.2f)
        {
            estimatedBodyHeight = (headPosition.y - feetY) / 0.9f;
        }
        else if (hasHips && headPosition.y > hipsPosition.y + 0.15f)
        {
            estimatedBodyHeight = (headPosition.y - hipsPosition.y) * 2.15f;
        }
        else if (hasVisualBounds)
        {
            estimatedBodyHeight = Mathf.Max(0.5f, actorBounds.size.y);
        }
        else
        {
            estimatedBodyHeight = Mathf.Max(0.5f, receiverFallbackFaceHeight);
        }

        float headTopY = headPosition.y + estimatedBodyHeight * 0.09f;
        Vector3 upperBodyBottom;
        if (hasHips)
        {
            upperBodyBottom = hipsPosition;
        }
        else
        {
            float lowerY = hasFeet
                ? Mathf.Lerp(feetY, headTopY, 0.46f)
                : headPosition.y - estimatedBodyHeight * 0.48f;
            upperBodyBottom = new Vector3(headPosition.x, lowerY, headPosition.z);
        }

        Vector3 headTop = new Vector3(headPosition.x, headTopY, headPosition.z);
        framingCenter = Vector3.Lerp(upperBodyBottom, headTop, 0.5f);
        framingHeight = Mathf.Max(0.45f, headTopY - upperBodyBottom.y);

        float estimatedWidth = estimatedBodyHeight * 0.42f;
        if (hasVisualBounds)
        {
            float rendererWidth = Mathf.Max(actorBounds.size.x, actorBounds.size.z);
            estimatedWidth = Mathf.Clamp(
                rendererWidth,
                estimatedBodyHeight * 0.28f,
                estimatedBodyHeight * 0.72f);
        }

        framingWidth = Mathf.Max(0.3f, estimatedWidth);
        return true;
    }

    private bool TryGetReceiverHeadBonePosition(Transform receiverRoot, out Vector3 headPosition)
    {
        headPosition = Vector3.zero;
        if (receiverRoot == null)
        {
            return false;
        }

        Animator animator = receiverRoot.GetComponentInChildren<Animator>(true);
        if (animator != null
            && animator.avatar != null
            && animator.avatar.isValid
            && animator.isHuman)
        {
            Transform humanoidHead = animator.GetBoneTransform(HumanBodyBones.Head);
            if (humanoidHead != null)
            {
                headPosition = humanoidHead.position;
                return true;
            }
        }

        Transform[] descendants = receiverRoot.GetComponentsInChildren<Transform>(true);
        Transform best = null;
        for (int i = 0; i < descendants.Length; i++)
        {
            Transform candidate = descendants[i];
            if (candidate == null)
            {
                continue;
            }

            string boneName = candidate.name.ToLowerInvariant();
            if (!boneName.Contains("head") && !boneName.Contains("頭"))
            {
                continue;
            }

            if (best == null || candidate.position.y > best.position.y)
            {
                best = candidate;
            }
        }

        if (best == null)
        {
            return false;
        }

        headPosition = best.position;
        return true;
    }

    private bool TryGetReceiverHipsBonePosition(Transform receiverRoot, out Vector3 hipsPosition)
    {
        hipsPosition = Vector3.zero;
        if (receiverRoot == null)
        {
            return false;
        }

        Animator animator = receiverRoot.GetComponentInChildren<Animator>(true);
        if (animator != null
            && animator.avatar != null
            && animator.avatar.isValid
            && animator.isHuman)
        {
            Transform humanoidHips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (humanoidHips != null)
            {
                hipsPosition = humanoidHips.position;
                return true;
            }
        }

        Transform[] descendants = receiverRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < descendants.Length; i++)
        {
            Transform candidate = descendants[i];
            if (candidate == null)
            {
                continue;
            }

            string boneName = candidate.name.ToLowerInvariant();
            if (boneName.Contains("hips")
                || boneName.Contains("pelvis")
                || boneName.Contains("骨盆"))
            {
                hipsPosition = candidate.position;
                return true;
            }
        }

        return false;
    }

    private bool TryGetReceiverFeetY(Transform receiverRoot, out float feetY)
    {
        feetY = float.MaxValue;
        if (receiverRoot == null)
        {
            return false;
        }

        bool found = false;
        Animator animator = receiverRoot.GetComponentInChildren<Animator>(true);
        if (animator != null
            && animator.avatar != null
            && animator.avatar.isValid
            && animator.isHuman)
        {
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (leftFoot != null)
            {
                feetY = Mathf.Min(feetY, leftFoot.position.y);
                found = true;
            }
            if (rightFoot != null)
            {
                feetY = Mathf.Min(feetY, rightFoot.position.y);
                found = true;
            }
        }

        if (!found)
        {
            Transform[] descendants = receiverRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < descendants.Length; i++)
            {
                Transform candidate = descendants[i];
                if (candidate == null)
                {
                    continue;
                }

                string boneName = candidate.name.ToLowerInvariant();
                if (!boneName.Contains("foot")
                    && !boneName.Contains("ankle")
                    && !boneName.Contains("腳"))
                {
                    continue;
                }

                feetY = Mathf.Min(feetY, candidate.position.y);
                found = true;
            }
        }

        return found;
    }

    private bool TryGetReceiverVisualBounds(Transform receiverRoot, out Bounds combinedBounds)
    {
        combinedBounds = default(Bounds);
        if (receiverRoot == null)
        {
            return false;
        }

        Renderer[] renderers = receiverRoot.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null
                || !renderer.enabled
                || !renderer.gameObject.activeInHierarchy
                || renderer is ParticleSystemRenderer
                || renderer is TrailRenderer
                || renderer is LineRenderer)
            {
                continue;
            }

            string rendererName = renderer.name.ToLowerInvariant();
            if (rendererName.Contains("marker") || rendererName.Contains("arrow"))
            {
                continue;
            }

            if (!hasBounds)
            {
                combinedBounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                combinedBounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    private Vector3 GetReceiverFacePosition(Transform receiverRoot)
    {
        if (receiverRoot == null)
        {
            return transform.position + Vector3.up * receiverFallbackFaceHeight;
        }

        if (TryGetReceiverHeadBonePosition(receiverRoot, out Vector3 headPosition))
        {
            return headPosition + Vector3.up * 0.08f;
        }

        Renderer[] renderers = receiverRoot.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        Bounds combinedBounds = default(Bounds);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
            {
                continue;
            }

            if (!hasBounds)
            {
                combinedBounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                combinedBounds.Encapsulate(renderer.bounds);
            }
        }

        if (hasBounds)
        {
            return new Vector3(
                combinedBounds.center.x,
                combinedBounds.max.y - combinedBounds.size.y * 0.09f,
                combinedBounds.center.z);
        }

        return receiverRoot.position + Vector3.up * Mathf.Max(0.5f, receiverFallbackFaceHeight);
    }

    private Quaternion GetHorizontalLookRotation(
        Transform actor,
        Vector3 toPosition,
        Quaternion fallback)
    {
        if (actor == null)
        {
            return fallback;
        }

        Vector3 direction = Vector3.ProjectOnPlane(
            toPosition - actor.position,
            Vector3.up);
        if (direction.sqrMagnitude < 0.001f)
        {
            return fallback;
        }

        Vector3 currentFacing =
            GetReceiverVisualForward(actor);

        if (currentFacing.sqrMagnitude < 0.001f)
        {
            return fallback;
        }

        float yaw = Vector3.SignedAngle(
            currentFacing.normalized,
            direction.normalized,
            Vector3.up);
        return Quaternion.AngleAxis(yaw, Vector3.up) * fallback;
    }

    private IEnumerator MovePropToPosition(GameObject prop, Vector3 startPosition, Vector3 endPosition, float seconds, float arcHeight)
    {
        float duration = Mathf.Max(0.05f, seconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            Vector3 position = Vector3.Lerp(startPosition, endPosition, eased);
            position.y += Mathf.Sin(eased * Mathf.PI) * arcHeight;
            prop.transform.position = position;
            prop.transform.Rotate(Vector3.up, 140f * Time.deltaTime, Space.World);
            yield return null;
        }

        prop.transform.position = endPosition;
    }

    private IEnumerator HoldPropInView(GameObject prop, float seconds)
    {
        if (prop == null)
        {
            yield break;
        }

        float duration = Mathf.Max(0.05f, seconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            PlaceCarriedProp(prop);
            yield return null;
        }
    }

    private IEnumerator MovePlayerCameraToPosition(Vector3 targetCameraPosition, Vector3 lookAtPosition, float seconds, GameObject carriedProp)
    {
        Transform root = GetDancePlayerRoot();
        if (root == null)
        {
            yield break;
        }

        Vector3 startRootPosition = GetSafeGuidedRootPosition(root, root.position, root.position);
        root.position = startRootPosition;
        Vector3 startCameraPosition = GetCurrentPlayerPosition();
        targetCameraPosition.y = startCameraPosition.y;

        Vector3 targetRootPosition = startRootPosition + (targetCameraPosition - startCameraPosition);
        targetRootPosition = GetSafeGuidedRootPosition(root, targetRootPosition, startRootPosition);
        Quaternion startRotation = root.rotation;
        Quaternion targetRotation = startRotation;
        Vector3 faceDirection = lookAtPosition - targetCameraPosition;
        faceDirection.y = 0f;

        if (faceDirection.sqrMagnitude > 0.01f)
        {
            targetRotation = Quaternion.LookRotation(faceDirection.normalized, Vector3.up);
        }

        float duration = Mathf.Max(0.05f, seconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            Vector3 nextRootPosition = Vector3.Lerp(startRootPosition, targetRootPosition, eased);
            root.position = GetSafeGuidedRootPosition(root, nextRootPosition, root.position);
            root.rotation = Quaternion.Slerp(startRotation, targetRotation, eased);

            if (carriedProp != null)
            {
                PlaceCarriedProp(carriedProp);
            }

            yield return null;
        }

        root.position = GetSafeGuidedRootPosition(root, targetRootPosition, root.position);
        root.rotation = targetRotation;

        if (carriedProp != null)
        {
            PlaceCarriedProp(carriedProp);
        }
    }

    private Vector3 GetSafeGuidedRootPosition(Transform root, Vector3 candidatePosition, Vector3 fallbackPosition)
    {
        if (!keepGuidedPlayerAboveGround)
        {
            return candidatePosition;
        }

        float clearance = GetGuidedRootGroundClearance(root);
        if (TryGetTerrainGroundY(candidatePosition, out float terrainGroundY))
        {
            candidatePosition.y = terrainGroundY + clearance;
            return candidatePosition;
        }

        if (TryGetPhysicsGroundY(root, candidatePosition, out float physicsGroundY))
        {
            candidatePosition.y = physicsGroundY + clearance;
            return candidatePosition;
        }

        candidatePosition.y = fallbackPosition.y;
        return candidatePosition;
    }

    private float GetGuidedRootGroundClearance(Transform root)
    {
        float clearance = Mathf.Max(0.02f, guidedGroundClearance);
        if (characterController == null || root == null)
        {
            return clearance;
        }

        Transform controllerTransform = characterController.transform;
        bool controllerBelongsToRoot = controllerTransform == root
            || controllerTransform.IsChildOf(root)
            || root.IsChildOf(controllerTransform);

        if (!controllerBelongsToRoot)
        {
            return clearance;
        }

        float controllerBottomOffset = characterController.height * 0.5f - characterController.center.y + characterController.skinWidth;
        return Mathf.Max(clearance, controllerBottomOffset);
    }

    private bool TryGetTerrainGroundY(Vector3 position, out float groundY)
    {
        return FindTerrainSurface(position, out groundY) != null;
    }

    private static Terrain FindTerrainSurface(Vector3 position, out float groundY)
    {
        groundY = 0f;
        Terrain surface = null;
        Terrain[] terrains = Terrain.activeTerrains;

        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain terrain = terrains[i];
            if (terrain == null || terrain.terrainData == null)
            {
                continue;
            }

            Vector3 terrainPosition = terrain.transform.position;
            Vector3 terrainSize = terrain.terrainData.size;
            bool insideX = position.x >= terrainPosition.x && position.x <= terrainPosition.x + terrainSize.x;
            bool insideZ = position.z >= terrainPosition.z && position.z <= terrainPosition.z + terrainSize.z;
            if (!insideX || !insideZ)
            {
                continue;
            }

            float sampledY = terrainPosition.y + terrain.SampleHeight(position);
            if (!surface || sampledY > groundY)
            {
                groundY = sampledY;
                surface = terrain;
            }
        }

        return surface;
    }

    private bool TryGetPhysicsGroundY(Transform root, Vector3 position, out float groundY)
    {
        groundY = 0f;
        Vector3 origin = position + Vector3.up * Mathf.Max(0.5f, guidedGroundRaycastHeight);
        float distance = Mathf.Max(1f, guidedGroundRaycastHeight + guidedGroundRaycastDistance);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, distance, guidedGroundLayers, QueryTriggerInteraction.Ignore);
        bool foundGround = false;

        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.transform == null || hit.normal.y < 0.25f)
            {
                continue;
            }

            if (root != null && (hit.transform == root || hit.transform.IsChildOf(root)))
            {
                continue;
            }

            if (!foundGround || hit.point.y > groundY)
            {
                groundY = hit.point.y;
                foundGround = true;
            }
        }

        return foundGround;
    }

    private Vector3 GetApproachCameraPosition(Vector3 focusPosition, Vector3 fromPosition, float distance)
    {
        Vector3 approachDirection = fromPosition - focusPosition;
        approachDirection.y = 0f;

        if (approachDirection.sqrMagnitude < 0.01f && Camera.main != null)
        {
            approachDirection = -Camera.main.transform.forward;
            approachDirection.y = 0f;
        }

        if (approachDirection.sqrMagnitude < 0.01f)
        {
            approachDirection = Vector3.back;
        }

        Vector3 position = focusPosition + approachDirection.normalized * Mathf.Max(0.3f, distance);
        position.y = GetCurrentPlayerPosition().y;
        return position;
    }

    private Vector3 GetCarriedPropPosition()
    {
        Transform viewTransform = GetPlayerViewTransform();
        if (viewTransform != null)
        {
            float viewDistance = carriedPropViewDistance;
            float rightOffset = carriedPropViewRightOffset;
            float downOffset = carriedPropViewDownOffset;

            if (IsNewPoliceScene()
                && carriedWeddingItem == WeddingCarryItem.Food)
            {
                viewDistance = Mathf.Max(viewDistance, newPoliceSceneFoodViewDistance);
                rightOffset = newPoliceSceneFoodViewRightOffset;
                downOffset = newPoliceSceneFoodViewDownOffset;
            }

            return viewTransform.position
                + viewTransform.forward * Mathf.Max(0.35f, viewDistance)
                + viewTransform.right * rightOffset
                - viewTransform.up * downOffset;
        }

        Transform root = GetDancePlayerRoot();
        if (root != null)
        {
            return root.position + root.forward * 0.65f + Vector3.up * 1.15f + root.right * 0.22f;
        }

        return GetCurrentPlayerPosition() + Vector3.up * 1f;
    }

    private void PlaceCarriedProp(GameObject prop)
    {
        if (prop == null)
        {
            return;
        }

        prop.transform.position = GetCarriedPropPosition();

        Transform viewTransform = GetPlayerViewTransform();
        if (viewTransform != null)
        {
            if (prop.name == "Chapter1_WineBottle_Animation")
            {
                Vector3 horizontalView = Vector3.ProjectOnPlane(viewTransform.forward, Vector3.up);
                if (horizontalView.sqrMagnitude < 0.001f)
                {
                    horizontalView = Vector3.ProjectOnPlane(viewTransform.right, Vector3.up);
                }

                if (horizontalView.sqrMagnitude < 0.001f)
                {
                    horizontalView = Vector3.forward;
                }

                Quaternion viewYaw = Quaternion.LookRotation(horizontalView.normalized, Vector3.up);
                prop.transform.rotation = viewYaw
                    * wineBottleUprightOffset
                    * Quaternion.Euler(wineBottleHeldEulerOffset);
            }
            else
            {
                prop.transform.rotation = Quaternion.LookRotation(viewTransform.forward, Vector3.up);
            }
        }
    }

    private GameObject CreateHeldProp(bool isWine)
    {
        if (isWine)
        {
            GameObject sourceBottle = FindWineBottleTemplate();
            if (sourceBottle != null)
            {
                CaptureWineBottleUprightOffset(sourceBottle.transform);
                GameObject bottle = Instantiate(sourceBottle);
                bottle.name = "Chapter1_WineBottle_Animation";
                bottle.transform.SetParent(null, true);
                bottle.transform.localScale = sourceBottle.transform.lossyScale;
                bottle.SetActive(true);
                PrepareHeldProp(bottle);
                FitHeldWineBottle(bottle);
                return bottle;
            }

            Debug.LogWarning("[Chapter1] No scene object containing '" + wineBottleObjectName + "' was found. Using the cylinder fallback.");
        }

        PrimitiveType primitive = isWine ? PrimitiveType.Cylinder : PrimitiveType.Sphere;
        GameObject prop = GameObject.CreatePrimitive(primitive);
        prop.name = isWine ? "Chapter1_WineBottle_Animation" : "Chapter1_Food_Animation";

        Collider propCollider = prop.GetComponent<Collider>();
        if (propCollider != null)
        {
            propCollider.enabled = false;
        }

        float scale = Mathf.Max(0.08f, heldPropScale);
        prop.transform.localScale = isWine
            ? new Vector3(scale * 0.35f, scale * 1.45f, scale * 0.35f)
            : Vector3.one * scale;

        Renderer propRenderer = prop.GetComponent<Renderer>();
        if (propRenderer != null)
        {
            propRenderer.material.color = isWine ? winePropColor : foodPropColor;
        }

        return prop;
    }

    private void CaptureWineBottleUprightOffset(Transform sourceBottle)
    {
        Vector3 horizontalReference = Vector3.ProjectOnPlane(sourceBottle.forward, Vector3.up);
        if (horizontalReference.sqrMagnitude < 0.001f)
        {
            horizontalReference = Vector3.ProjectOnPlane(sourceBottle.right, Vector3.up);
        }

        if (horizontalReference.sqrMagnitude < 0.001f)
        {
            horizontalReference = Vector3.forward;
        }

        Quaternion sourceYaw = Quaternion.LookRotation(horizontalReference.normalized, Vector3.up);
        wineBottleUprightOffset = Quaternion.Inverse(sourceYaw) * sourceBottle.rotation;
    }

    private GameObject FindWineBottleTemplate()
    {
        if (wineBottleTemplate != null && wineBottleTemplate.name != "Chapter1_WineBottle_Animation")
        {
            return wineBottleTemplate;
        }

        string requestedName = string.IsNullOrWhiteSpace(wineBottleObjectName) ? "酒瓶" : wineBottleObjectName.Trim();
        Transform exactMatch = FindTransformByName(requestedName);
        if (exactMatch != null && exactMatch.name != "Chapter1_WineBottle_Animation")
        {
            wineBottleTemplate = exactMatch.gameObject;
            Debug.Log("[Chapter1] Using scene wine bottle: " + wineBottleTemplate.name);
            return wineBottleTemplate;
        }

        Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        Transform bestMatch = null;
        float bestDistance = float.MaxValue;
        Vector3 pickupCenter = GetFireCenterPosition();

        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform candidate = allTransforms[i];
            if (candidate == null
                || !candidate.gameObject.scene.IsValid()
                || candidate.name == "Chapter1_WineBottle_Animation"
                || candidate.name.IndexOf(requestedName, System.StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            float distance = (candidate.position - pickupCenter).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestMatch = candidate;
            }
        }

        if (bestMatch != null)
        {
            wineBottleTemplate = bestMatch.gameObject;
            Debug.Log("[Chapter1] Using scene wine bottle: " + wineBottleTemplate.name);
        }

        return wineBottleTemplate;
    }

    private void PrepareHeldProp(GameObject prop)
    {
        Collider[] colliders = prop.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = false;
        }

        Rigidbody[] rigidbodies = prop.GetComponentsInChildren<Rigidbody>(true);
        for (int i = 0; i < rigidbodies.Length; i++)
        {
            rigidbodies[i].useGravity = false;
            rigidbodies[i].isKinematic = true;
            rigidbodies[i].detectCollisions = false;
        }

        Chapter1Interactable[] interactables = prop.GetComponentsInChildren<Chapter1Interactable>(true);
        for (int i = 0; i < interactables.Length; i++)
        {
            interactables[i].enabled = false;
        }
    }

    private void FitNewPoliceSceneHeldFood(GameObject food)
    {
        if (!IsNewPoliceScene() || food == null)
        {
            return;
        }

        Renderer[] renderers = food.GetComponentsInChildren<Renderer>(true);
        Bounds combinedBounds = new Bounds();
        bool hasBounds = false;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
            {
                continue;
            }

            if (!hasBounds)
            {
                combinedBounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                combinedBounds.Encapsulate(renderer.bounds);
            }
        }

        if (!hasBounds)
        {
            return;
        }

        float largestDimension = Mathf.Max(
            combinedBounds.size.x,
            combinedBounds.size.y,
            combinedBounds.size.z);

        if (largestDimension <= 0.0001f)
        {
            return;
        }

        float targetSize = Mathf.Max(0.2f, newPoliceSceneFoodTargetSize);
        food.transform.localScale *= targetSize / largestDimension;
    }

    private IEnumerator RepairWeddingPickupPropsAfterSceneReady()
    {
        if (!IsNewPoliceScene())
        {
            yield break;
        }

        if (preserveAuthoredWeddingPropPlacement)
        {
            GroundWeddingWineProps();
            guidedFoodPickupSource = ResolvePhysicalPickupPoint(false);
            guidedWinePickupSource = ResolvePhysicalPickupPoint(true);
            weddingPickupPropsReady = true;
            nextPickupLocationRefreshTime = 0f;
            yield break;
        }

        yield return null;
        yield return new WaitForEndOfFrame();

        Transform food = ResolvePhysicalPickupPoint(false);
        if (food != null)
        {
            RestoreOriginalPoliceSceneFoodTransform(food);
            FlattenFoodPickup(food);
        }

        Transform wine = ResolvePhysicalPickupPoint(true);
        if (wine != null)
        {
            SnapPickupPropToGround(wine, 0.02f);
        }

        List<Transform> looseGroundProps = FindLooseWeddingGroundProps();
        for (int i = 0; i < looseGroundProps.Count; i++)
        {
            SnapLooseWeddingPropToGround(looseGroundProps[i], 0.018f);
        }
        PlaceFoodOnWeddingPlates(food);

        Physics.SyncTransforms();
        yield return null;

        if (food != null)
        {
            RestoreOriginalPoliceSceneFoodTransform(food);
            FlattenFoodPickup(food);
        }
        SnapPickupPropToGround(wine, 0.02f);
        for (int i = 0; i < looseGroundProps.Count; i++)
        {
            SnapLooseWeddingPropToGround(looseGroundProps[i], 0.018f);
        }
        PlaceFoodOnWeddingPlates(food);
        guidedFoodPickupSource = food;
        weddingPickupPropsReady = true;
        nextPickupLocationRefreshTime = 0f;
        Debug.Log(
            "[Chapter1 Pickup Grounding] Fish was placed on the stone plates; wine and loose props were aligned to ground.");
    }

    private static void RestoreOriginalPoliceSceneFoodTransform(Transform food)
    {
        if (food == null)
        {
            return;
        }

        // Authored transform in 第一章新版警察.unity. The fish model contains the
        // pair arranged for the two nearby stone plates, so preserve X/Z and yaw.
        food.position = new Vector3(3676.19f, -5814f, -133.47f);
        food.rotation = new Quaternion(
            -0.58882827f,
            0.3915115f,
            -0.4503087f,
            0.54518086f);
        Physics.SyncTransforms();
    }

    private List<Transform> FindLooseWeddingGroundProps()
    {
        Transform[] sceneTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        List<Transform> result = new List<Transform>();
        for (int i = 0; i < sceneTransforms.Length; i++)
        {
            Transform candidate = sceneTransforms[i];
            if (!IsValidScenePickupTransform(candidate)
                || candidate.GetComponentInParent<Animator>() != null)
            {
                continue;
            }

            string objectName = candidate.name.ToLowerInvariant();
            bool isLooseGroundProp = objectName.Contains("酒瓶")
                || objectName.Contains("酒甕")
                || objectName.Contains("酒缸")
                || objectName.Contains("酒桶")
                || objectName.Contains("wine jar")
                || objectName.Contains("barrel")
                || objectName.Contains("盤子")
                || objectName.Contains("plate")
                || objectName.Contains("籃")
                || objectName.Contains("basket");
            if (isLooseGroundProp && !result.Contains(candidate))
            {
                result.Add(candidate);
            }
        }
        return result;
    }

    private void SnapLooseWeddingPropToGround(Transform prop, float clearance)
    {
        if (prop == null)
        {
            return;
        }

        string objectName = prop.name.ToLowerInvariant();
        bool isWineJar = objectName.Contains("酒瓶")
                || objectName.Contains("酒甕")
            || objectName.Contains("酒缸")
            || objectName.Contains("酒桶")
            || objectName.Contains("wine jar")
            || objectName.Contains("barrel");
        bool isGroundPlate = objectName.Contains("盤子")
            || objectName.Contains("stone plate")
            || objectName.Contains("plate");

        if ((!isWineJar && !isGroundPlate)
            || !TryGetVisibleBounds(prop, out Bounds bounds))
        {
            SnapPickupPropToGround(prop, clearance);
            return;
        }

        // A physics probe can hit fish, nearby props, or a stilt-house floor and
        // lift these loose props. They belong on terrain, so use visible bounds.
        if (!TryGetTerrainGroundY(bounds.center, out float terrainGroundY))
        {
            SnapPickupPropToGround(prop, clearance);
            return;
        }

        Vector3 position = prop.position;
        position.y += terrainGroundY + Mathf.Max(0f, clearance) - bounds.min.y;
        prop.position = position;
        Physics.SyncTransforms();
        if (TryGetVisibleBounds(prop, out Bounds groundedBounds))
        {
            Debug.Log(
                "[Chapter1 Pickup Grounding] " + prop.name
                + " bottom/terrain delta="
                + (groundedBounds.min.y - terrainGroundY).ToString("0.000"));
        }
    }

    private void PlaceFoodOnWeddingPlates(Transform food)
    {
        if (food == null || !TryGetVisibleBounds(food, out Bounds foodBounds))
        {
            return;
        }

        Transform[] sceneTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        Transform nearestPlate = null;
        Bounds nearestPlateBounds = new Bounds();
        float nearestPlateDistance = float.PositiveInfinity;
        const float maximumPlateDistance = 12f;
        for (int i = 0; i < sceneTransforms.Length; i++)
        {
            Transform candidate = sceneTransforms[i];
            if (!IsValidScenePickupTransform(candidate)
                || candidate.GetComponentInParent<Animator>() != null)
            {
                continue;
            }

            string objectName = candidate.name.ToLowerInvariant();
            if (!objectName.Contains("盤子")
                && !objectName.Contains("stone plate")
                && !objectName.Contains("plate"))
            {
                continue;
            }

            Vector3 foodPosition = food.position;
            Vector3 platePosition = candidate.position;
            foodPosition.y = 0f;
            platePosition.y = 0f;
            float plateDistance = (platePosition - foodPosition).sqrMagnitude;
            if (plateDistance > maximumPlateDistance * maximumPlateDistance
                || plateDistance >= nearestPlateDistance
                || !TryGetVisibleBounds(candidate, out Bounds plateBounds))
            {
                continue;
            }

            nearestPlate = candidate;
            nearestPlateBounds = plateBounds;
            nearestPlateDistance = plateDistance;
        }

        if (nearestPlate == null)
        {
            Debug.LogWarning("[Chapter1 Pickup Grounding] No nearby stone plate was found for the fish.");
            return;
        }

        float plateDiameter = Mathf.Max(
            nearestPlateBounds.size.x,
            nearestPlateBounds.size.z);
        float foodLength = Mathf.Max(foodBounds.size.x, foodBounds.size.z);
        float targetFoodLength = plateDiameter * 0.82f;
        if (foodLength > 0.0001f && targetFoodLength > 0.0001f)
        {
            float fitScale = Mathf.Min(1f, targetFoodLength / foodLength);
            if (fitScale < 0.999f)
            {
                food.localScale *= fitScale;
                Physics.SyncTransforms();
                if (!TryGetVisibleBounds(food, out foodBounds))
                {
                    return;
                }
            }
        }

        Vector3 position = food.position;
        position.x += nearestPlateBounds.center.x - foodBounds.center.x;
        position.z += nearestPlateBounds.center.z - foodBounds.center.z;
        position.y += nearestPlateBounds.max.y + 0.025f - foodBounds.min.y;
        food.position = position;
        Physics.SyncTransforms();
        if (TryGetVisibleBounds(food, out Bounds placedBounds))
        {
            Debug.Log(
                "[Chapter1 Pickup Grounding] Fish bottom/plate-top delta="
                + (placedBounds.min.y - nearestPlateBounds.max.y).ToString("0.000")
                + ", center offset="
                + Vector2.Distance(
                    new Vector2(placedBounds.center.x, placedBounds.center.z),
                    new Vector2(nearestPlateBounds.center.x, nearestPlateBounds.center.z))
                    .ToString("0.000"));
        }
    }

    private void FlattenFoodPickup(Transform food)
    {
        if (food == null)
        {
            return;
        }

        MeshFilter[] filters = food.GetComponentsInChildren<MeshFilter>(true);
        MeshFilter reference = null;
        float largestVolume = 0f;
        for (int i = 0; i < filters.Length; i++)
        {
            Mesh mesh = filters[i] != null ? filters[i].sharedMesh : null;
            if (mesh == null)
            {
                continue;
            }

            Vector3 size = mesh.bounds.size;
            float volume = Mathf.Abs(size.x * size.y * size.z);
            if (reference == null || volume > largestVolume)
            {
                reference = filters[i];
                largestVolume = volume;
            }
        }

        if (reference == null || reference.sharedMesh == null)
        {
            return;
        }

        Vector3 meshSize = reference.sharedMesh.bounds.size;
        Vector3 localThinAxis = meshSize.x <= meshSize.y && meshSize.x <= meshSize.z
            ? Vector3.right
            : (meshSize.y <= meshSize.z ? Vector3.up : Vector3.forward);
        Vector3 worldThinAxis = reference.transform.TransformDirection(localThinAxis).normalized;
        if (Vector3.Dot(worldThinAxis, Vector3.up) < 0f)
        {
            worldThinAxis = -worldThinAxis;
        }

        food.rotation = Quaternion.FromToRotation(worldThinAxis, Vector3.up)
            * food.rotation;
        Physics.SyncTransforms();
    }

    private void SnapPickupPropToGround(Transform prop, float clearance)
    {
        if (prop == null || !TryGetVisibleBounds(prop, out Bounds bounds))
        {
            return;
        }

        Physics.SyncTransforms();
        if (!TryGetPickupGroundY(prop, bounds, out float groundY))
        {
            return;
        }

        Vector3 position = prop.position;
        position.y += groundY + Mathf.Max(0f, clearance) - bounds.min.y;
        prop.position = position;
        Physics.SyncTransforms();
    }

    private bool TryGetPickupGroundY(
        Transform prop,
        Bounds bounds,
        out float groundY)
    {
        float probeHeight = Mathf.Max(bounds.max.y + 2f, prop.position.y + 2f);
        Vector3 origin = new Vector3(bounds.center.x, probeHeight, bounds.center.z);
        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            Vector3.down,
            80f,
            guidedGroundLayers,
            QueryTriggerInteraction.Ignore);

        bool found = false;
        groundY = float.NegativeInfinity;
        float highestAllowedSurface = prop.position.y
            + Mathf.Max(1.5f, bounds.extents.y + 0.5f);
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.collider == null
                || hit.normal.y < 0.45f
                || hit.point.y > highestAllowedSurface)
            {
                continue;
            }

            Transform hitTransform = hit.collider.transform;
            if (hitTransform == prop
                || hitTransform.IsChildOf(prop)
                || prop.IsChildOf(hitTransform)
                || hitTransform.GetComponentInParent<Animator>() != null)
            {
                continue;
            }

            if (!found || hit.point.y > groundY)
            {
                groundY = hit.point.y;
                found = true;
            }
        }

        if (found)
        {
            return true;
        }

        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain terrain = terrains[i];
            if (terrain == null || terrain.terrainData == null)
            {
                continue;
            }

            Vector3 terrainPosition = terrain.transform.position;
            Vector3 terrainSize = terrain.terrainData.size;
            if (origin.x < terrainPosition.x
                || origin.x > terrainPosition.x + terrainSize.x
                || origin.z < terrainPosition.z
                || origin.z > terrainPosition.z + terrainSize.z)
            {
                continue;
            }

            groundY = terrain.SampleHeight(origin) + terrainPosition.y;
            return true;
        }

        return false;
    }

    private static bool TryGetVisibleBounds(Transform root, out Bounds bounds)
    {
        bounds = new Bounds(root != null ? root.position : Vector3.zero, Vector3.zero);
        if (root == null)
        {
            return false;
        }

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
            {
                continue;
            }

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return found;
    }

    private void FitHeldWineBottle(GameObject bottle)
    {
        Renderer[] renderers = bottle.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        Bounds combinedBounds = new Bounds(bottle.transform.position, Vector3.zero);

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
            {
                continue;
            }

            if (!hasBounds)
            {
                combinedBounds = renderers[i].bounds;
                hasBounds = true;
            }
            else
            {
                combinedBounds.Encapsulate(renderers[i].bounds);
            }
        }

        if (!hasBounds)
        {
            return;
        }

        float largestDimension = Mathf.Max(combinedBounds.size.x, combinedBounds.size.y, combinedBounds.size.z);
        if (largestDimension <= 0.0001f)
        {
            return;
        }

        float scaleMultiplier = Mathf.Max(0.08f, wineBottleTargetSize) / largestDimension;
        bottle.transform.localScale *= scaleMultiplier;
    }

    private Vector3 GetItemPickupPosition(bool isWine)
    {
        Vector3 center = GetFireCenterPosition();
        Vector3 player = GetCurrentPlayerPosition();
        Vector3 toPlayer = player - center;
        toPlayer.y = 0f;

        if (toPlayer.sqrMagnitude < 0.01f)
        {
            toPlayer = Vector3.forward;
        }

        Vector3 side = Vector3.Cross(Vector3.up, toPlayer.normalized);
        float sideOffset = isWine ? -0.7f : 0.7f;
        return center + toPlayer.normalized * 0.8f + side * sideOffset + Vector3.up * 0.85f;
    }

    private Vector3 GetItemReceiverPosition(bool isWine, Transform receiverTarget)
    {
        if (receiverTarget != null)
        {
            return receiverTarget.position + Vector3.up * 1.05f;
        }

        Transform target = FindNextInteractionTarget(isWine);
        if (target != null)
        {
            return target.position + Vector3.up * 1.05f;
        }

        if (Camera.main != null)
        {
            return Camera.main.transform.position + Camera.main.transform.forward * 1.2f + Vector3.down * 0.25f;
        }

        return GetCurrentPlayerPosition() + Vector3.up * 1f;
    }

    private Transform FindNextInteractionTarget(bool isWine)
    {
        string prefix = isWine ? "Auto_WineGuest_" : "Auto_FoodShare_";
        int count = isWine ? Mathf.Max(1, wineTargetCount) : Mathf.Max(1, foodTargetCount);
        int progress = isWine ? deliveredWineCount : sharedFoodCount;

        // 依目前進度找「下一位」尚未互動的目標。
        // 例如進度 0 -> 1、進度 1 -> 2、進度 2 -> 3。
        int index = (progress % count) + 1;

        GameObject target = GameObject.Find(prefix + index);
        if (target != null)
        {
            return target.transform;
        }

        target = GameObject.Find(prefix + "1");
        if (target != null)
        {
            return target.transform;
        }

        Transform existingTarget = FindExistingInteractionTarget(isWine, true);
        if (existingTarget != null)
        {
            return existingTarget;
        }

        return FindExistingInteractionTarget(isWine, false);
    }

    private Transform FindExistingInteractionTarget(bool isWine, bool requireActive)
    {
        Chapter1Interactable.InteractionType targetType = isWine
            ? Chapter1Interactable.InteractionType.DeliverWine
            : Chapter1Interactable.InteractionType.ShareFood;
        Chapter1Interactable[] interactables = FindObjectsOfType<Chapter1Interactable>(true);
        Transform bestTarget = null;
        float bestDistance = float.MaxValue;
        Vector3 center = GetFireCenterPosition();

        for (int i = 0; i < interactables.Length; i++)
        {
            Chapter1Interactable interactable = interactables[i];
            if (interactable == null || interactable.interactionType != targetType)
            {
                continue;
            }

            if (requireActive && (!interactable.isActiveAndEnabled || !interactable.gameObject.activeInHierarchy))
            {
                continue;
            }

            float distance = (interactable.transform.position - center).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestTarget = interactable.transform;
            }
        }

        return bestTarget;
    }

    private Vector3 GetAutoInteractionAnchor()
    {
        return GetFireCenterPosition();
    }

    private Vector3 GetAutoInteractionForward()
    {
        if (danceCenter != null)
        {
            Vector3 toPlayer = playerRoot != null ? playerRoot.position - danceCenter.position : danceCenter.forward;
            toPlayer.y = 0f;

            if (toPlayer.sqrMagnitude > 0.01f)
            {
                return toPlayer.normalized;
            }

            return danceCenter.forward;
        }

        if (playerRoot != null)
        {
            Vector3 forward = playerRoot.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
        }

        return Vector3.forward;
    }

    public void JoinDance()
    {
        JoinDance(null, null);
    }

    public void JoinDance(Transform centerOverride)
    {
        JoinDance(centerOverride, null);
    }

    public void JoinDance(Transform centerOverride, Transform playerOverride)
    {
        if (danceFinished || danceRoutineRunning)
        {
            return;
        }

        if (requireWineAndFoodBeforeDance && !AreWineAndFoodTasksComplete())
        {
            ShowLine("新郎", GetDanceLockedLine(), 3.5f);
            UpdateWeddingQuestMission();
            return;
        }

        if (requireWineBeforeDance && !weddingDeliveriesSkipped && deliveredWineCount < Mathf.Max(1, wineTargetCount))
        {
            ShowLine("新郎", "朋友，先幫我把酒送給大家，再一起來跳舞。", 3f);
            return;
        }

        playerDanceRoutine = StartCoroutine(PlayDanceRoutine(centerOverride, playerOverride));
    }

    private IEnumerator PlayDanceRoutine(Transform centerOverride, Transform playerOverride)
    {
        danceRoutineRunning = true;
        SetPlayerControl(false);
        SetMission(DanceSwingPrompt);
        Transform root = playerOverride != null ? playerOverride : GetDancePlayerRoot();
        Transform center = centerOverride != null ? centerOverride : GetDanceCenter();
        if (weddingCircleConfigured)
        {
            Transform circleCenter = FindTransformByName("烤乳豬舞圈中心");
            if (circleCenter != null)
            {
                center = circleCenter;
            }
        }

        if (center != null && GetFlatDistance(center.position, GetFireCenterPosition()) > Mathf.Max(1f, maxDanceCenterOffsetForFireCenter))
        {
            center = GetDanceCenter();
        }

        SetWeddingPlayerSlotActive(true, center);
        PrepareDanceCircle(root, center);
        bool headset = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid;
        if (!HoldingDancePlace && !headset)
        {
            ApplyDancePlayerHandsScale();
            ApplyDancePlayerViewHeight();
        }
        ShowCharacterLine(dancePartner ? dancePartner.transform : null, "族人", "來，跟著鼓聲一起踏步。今晚讓祖靈聽見我們的歌。", 3f);
        StartDanceRhythm();
        PlayDirector(danceTimeline);
        if (HoldingDancePlace)
        {
            yield return Fade(0f, 1f, .16f);
            TakeDancePlace(root, center, headset);
            yield return Fade(1f, 0f, .24f);
        }
        else if (!headset && root != null && center != null)
        {
            yield return DanceAroundCenter(root, center);
        }

        while (danceHitCount < RequiredDanceHits || DanceBeatPosition < lastDanceHit + .45f)
            yield return null;
        StopDanceRhythm();
        danceFinished = true;
        SetMission(DanceCompletePrompt);
        yield return new WaitForSeconds(2f);

        bool cutFromDance = IsNewPoliceScene() && requireAllWeddingTasksBeforePolice
            && autoStartPoliceAfterWeddingTasks && AreWineAndFoodTasksComplete();
        if (!cutFromDance)
        {
            if (danceEntryRoot)
            {
                yield return Fade(0f, 1f, .15f);
                ReturnToDanceEntrance();
                SetWeddingPlayerSlotActive(false, center);
                yield return Fade(1f, 0f, .20f);
            }
            else SetWeddingPlayerSlotActive(false, center);
        }
        else danceEntryRoot = null;
        RestoreDancePlayerHandsScale();
        RestoreDancePlayerViewHeight();
        danceRoutineRunning = false;
        playerDanceRoutine = null;
        if (!cutFromDance) SetPlayerControl(true);
        SetMission("");
        UpdateWeddingQuestMission();

        if (requireAllWeddingTasksBeforePolice)
        {
            TryStartPoliceAfterWeddingTasks();
            yield break;
        }

        if (startPoliceWhenDanceEnds)
        {
            startPoliceWhenDanceEnds = false;
            StartPoliceSequence();
        }
        else if (startPoliceAfterDance && !useExplorationTimer)
        {
            StartPoliceSequence();
        }
    }

    private IEnumerator DanceAroundCenter(Transform root, Transform center)
    {
        float duration = Mathf.Max(1f, danceDuration);
        float sharpness = Mathf.Max(1f, danceFollowSharpness);
        float elapsed = 0f;
        float baseHeight = root.position.y;
        Vector3 flatOffset = root.position - center.position;
        flatOffset.y = 0f;

        if (flatOffset.sqrMagnitude < 0.25f)
        {
            flatOffset = -center.forward;
            flatOffset.y = 0f;

            if (flatOffset.sqrMagnitude < 0.01f)
            {
                flatOffset = Vector3.back;
            }
        }

        float radius = danceRadius > 0.1f ? danceRadius : flatOffset.magnitude;
        float startAngle = Mathf.Atan2(flatOffset.x, flatOffset.z);
        float totalRadians = danceOrbitDegrees * Mathf.Deg2Rad;

        while (elapsed < duration && danceHitCount < RequiredDanceHits)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
            float angle = startAngle + totalRadians * easedProgress;
            float stepBob = Mathf.Abs(Mathf.Sin(elapsed * Mathf.PI * 2f * danceStepFrequency)) * danceStepHeight;

            Vector3 centerPosition = center.position;
            Vector3 targetPosition = centerPosition + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
            targetPosition.y = baseHeight + stepBob;
            root.position = Vector3.Lerp(root.position, targetPosition, Time.deltaTime * sharpness);

            Vector3 lookDirection = (centerPosition + Vector3.up * danceLookAtHeight) - root.position;
            lookDirection.y = 0f;

            if (lookDirection.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
                root.rotation = Quaternion.Slerp(root.rotation, targetRotation, Time.deltaTime * sharpness);
            }

            yield return null;
        }
    }

    public void StartPoliceSequence()
    {
        StartPoliceSequenceInternal();
    }

    // Existing scene buttons and shortcuts can skip deliveries. The dance still requires five timed gestures.
    public void SkipWeddingTasksToPoliceIncident()
    {
        if (!CanSkipWeddingTasks()) return;
        PlayChapterUiClick();
        weddingDeliveriesSkipped = true;
        CancelPhysicalCarry();
        SetPickupLocationMarkersVisible(false, false);
    }

    private void PlayChapterUiClick()
    {
        UIButtonSound uiAudio = Object.FindFirstObjectByType<UIButtonSound>();
        if (uiAudio != null)
        {
            uiAudio.PlayClickSound();
        }
    }

    private void StartPoliceSequenceInternal()
    {
        if (policeSequenceStarted)
        {
            Debug.Log("[Chapter1] Police sequence already started.");
            return;
        }

        if (!danceFinished || danceRoutineRunning || (requireAllWeddingTasksBeforePolice && !AreWeddingTasksComplete()))
        {
            Debug.Log("[Chapter1] Police sequence blocked until wedding tasks are complete.");
            ShowLine("系統", "先完成送酒、分享食物與舞蹈，導火線事件才會發生。", 3f);
            UpdateWeddingQuestMission();
            return;
        }

        CancelOpeningForPoliceIncident();
        Chapter1WeddingCrowdDetail.UseStoryDetail(groomActor);
        Chapter1WeddingCrowdDetail.UseStoryDetail(weddingBride);
        if (elderPose && elderPose.Cup) Chapter1WeddingCrowdDetail.UseStoryDetail(weddingElder);
        policeStartQueued = false;
        RestoreDancePlayerHandsScale();
        RestoreDancePlayerViewHeight();
        weddingEntranceDance = IsNewPoliceScene() && primaryPoliceActor && secondaryPoliceActor;
        if (!weddingEntranceDance)
        {
            SetWeddingCrowdDancing(false);
            SetWeddingNpcGrounding(true);
        }
        policeSequenceStarted = true;
        EndWeddingGuestMovement();
        incidentOcclusionRenderers = Object.FindObjectsByType<Renderer>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        freeExplorationUnlocked = false;
        explorationTimerRunning = false;
        explorationTimerFinished = true;
        Debug.Log("[Chapter1] StartPoliceSequence called.");
        if (!weddingEntranceDance) StartCoroutine(StabilizeNpcGroundingAfterPoliceStart());
        StartCoroutine(PoliceSequenceRoutine());
    }

    private IEnumerator StabilizeNpcGroundingAfterPoliceStart()
    {
        // Stopping a dance Animator can change foot bounds one frame later.
        // Re-snap after both Animator and LateUpdate have evaluated the idle pose.
        yield return null;
        EnsureNewPoliceSceneNpcGrounding();
        PrepareDeliveryTaskNPCs();
        EnsureCinematicActorGrounding(primaryPoliceActor, true);
        EnsureCinematicActorGrounding(secondaryPoliceActor, true);
        EnsureCinematicActorGrounding(femaleVillagerActor, true);
        SetWeddingNpcGrounding(true);
        yield return new WaitForEndOfFrame();
        EnsureCinematicActorGrounding(primaryPoliceActor, true);
        EnsureCinematicActorGrounding(secondaryPoliceActor, true);
        EnsureCinematicActorGrounding(femaleVillagerActor, true);
        SetWeddingNpcGrounding(true);
    }

    private bool weddingDeliveriesSkipped;

    private bool AreWineAndFoodTasksComplete()
    {
        return weddingDeliveriesSkipped || (deliveredWineCount >= Mathf.Max(1, wineTargetCount)
            && sharedFoodCount >= Mathf.Max(1, foodTargetCount));
    }

    private bool AreWeddingTasksComplete()
    {
        return AreWineAndFoodTasksComplete() && danceFinished && !danceRoutineRunning;
    }

    private string GetDanceLockedLine()
    {
        bool wineDone = deliveredWineCount >= Mathf.Max(1, wineTargetCount);
        bool foodDone = sharedFoodCount >= Mathf.Max(1, foodTargetCount);
        if (!wineDone && !foodDone)
        {
            return "朋友，先幫我把酒送給賓客，也把食物分給族人，再一起來跳舞。";
        }
        if (!wineDone)
        {
            return "還有幾位賓客沒有酒，送完再一起跳舞。";
        }
        return "先把食物分給族人，忙完再一起跳舞。";
    }

    private string GetWeddingQuestMissionText()
    {
        if (AreWineAndFoodTasksComplete()) return weddingDeliveriesSkipped ? DanceJoinPrompt : WeddingDanceObjective;
        int wineTarget = Mathf.Max(1, wineTargetCount), fishTarget = Mathf.Max(1, foodTargetCount);
        int wine = Mathf.Clamp(deliveredWineCount, 0, wineTarget), fish = Mathf.Clamp(sharedFoodCount, 0, fishTarget);
        return $"酒 {wine}/{wineTarget}　烤魚 {fish}/{fishTarget}";
    }

    private void UpdateWeddingQuestMission()
    {
        if (!showWeddingQuestProgress || danceRoutineRunning || policeSequenceStarted || chapterCompleted)
        {
            return;
        }
        SetMission(GetWeddingQuestMissionText());
    }

    private void TryStartPoliceAfterWeddingTasks()
    {
        if (!autoStartPoliceAfterWeddingTasks || policeSequenceStarted || policeStartQueued || !AreWeddingTasksComplete())
        {
            return;
        }

        policeStartQueued = true;
        StartCoroutine(StartPoliceAfterWeddingTasksDelay());
    }

    private IEnumerator StartPoliceAfterWeddingTasksDelay()
    {
        // 先讓最後一個收禮 / 舞蹈動作完整結束。
        while (interactionAnimationRunning)
        {
            yield return null;
        }

        if (autoPlayCinematicStoryAfterWeddingTasks)
        {
            cinematicStoryPlaying = true;
            SetPlayerControl(false);
            SetWorldInteractionPromptVisible(false);
            ClearDeliveryTargetMarker();
            missionText = "";

            if (!IsNewPoliceScene())
                yield return new WaitForSeconds(Mathf.Max(0f, cinematicPreRollSeconds));
        }

        if (!IsNewPoliceScene())
            yield return new WaitForSeconds(Mathf.Max(0f, policeStartDelayAfterWeddingTasks));

        if (!policeSequenceStarted)
        {
            StartPoliceSequenceInternal();
        }
    }

    private void EnsureWeddingCrowdDancers()
    {
        if (!autoStartWeddingCrowdDance)
        {
            return;
        }

        // DanceTrigger marks the wedding circle. The interaction system may use a
        // fallback center, so the crowd intentionally prefers this scene marker.
        Transform center = danceCenter != null ? danceCenter : GetDanceCenter();
        if (center == null)
        {
            Debug.LogWarning("[Chapter1] Wedding crowd dance skipped because no dance center was found.");
            return;
        }

        Transform circleCenter = FindTransformByName("烤乳豬舞圈中心");
        if (circleCenter == null)
        {
            circleCenter = center;
        }

        Transform facingCenter = circleCenter;

        Animator[] animators = EnsureNamedAddedWeddingDancerAnimators();
        NormalizeNamedAddedWeddingDancers(animators, circleCenter);
        weddingCrowdDancers.Clear();

        float neighborSpacing;
        weddingCircleRadius = CalculateWeddingCircleRadius(
            animators,
            circleCenter,
            out neighborSpacing,
            0);
        danceRadius = weddingCircleRadius;

        Vector3 playerOffset = playerRoot != null
            ? playerRoot.position - circleCenter.position
            : -circleCenter.forward;
        playerOffset.y = 0f;
        if (playerOffset.sqrMagnitude < 0.01f)
        {
            playerOffset = Vector3.back;
        }

        weddingPlayerGapAngleRadians = Mathf.Atan2(playerOffset.x, playerOffset.z);
        float playerGapAngleDegrees = weddingPlayerGapAngleRadians * Mathf.Rad2Deg;

        List<RuntimeAnimatorController> crowdControllers = new List<RuntimeAnimatorController>();

        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (!IsWeddingCrowdActor(animator, circleCenter))
            {
                continue;
            }

            RuntimeAnimatorController runtimeController = animator.runtimeAnimatorController;
            if (runtimeController != null
                && runtimeController.name.StartsWith("VillagerAnimator")
                && !crowdControllers.Contains(runtimeController))
            {
                crowdControllers.Add(runtimeController);
            }
        }

        int fallbackControllerIndex = 0;
        HashSet<string> namedAddedDancersFound = new HashSet<string>();
        HashSet<int> configuredActorRoots = new HashSet<int>();
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (!IsWeddingCrowdActor(animator, circleCenter))
            {
                continue;
            }

            bool isNamedAddedDancer = TryFindNamedAddedDancerRoot(
                animator.transform,
                out Transform namedAddedRoot);
            Transform actorRoot = GetWeddingDancerActorRoot(animator);

            if (actorRoot == null || !configuredActorRoots.Add(actorRoot.GetInstanceID()))
            {
                continue;
            }

            animator = GetBestWeddingAnimator(actorRoot, animator);
            if (animator == null)
            {
                continue;
            }

            if (isNamedAddedDancer && namedAddedRoot != null)
            {
                string rootName = namedAddedRoot.name.Trim();
                for (int nameIndex = 0; nameIndex < AddedWeddingDancerNames.Length; nameIndex++)
                {
                    string expectedName = AddedWeddingDancerNames[nameIndex];
                    if (rootName == expectedName
                        || rootName.StartsWith(expectedName + " (", System.StringComparison.Ordinal))
                    {
                        namedAddedDancersFound.Add(expectedName);
                        break;
                    }
                }
            }

            if ((animator.runtimeAnimatorController == null || isNamedAddedDancer)
                && animator.avatar != null
                && animator.avatar.isHuman
                && crowdControllers.Count > 0)
            {
                animator.runtimeAnimatorController = crowdControllers[fallbackControllerIndex % crowdControllers.Count];
                fallbackControllerIndex++;
            }

            PrepareWeddingDancerVisuals(animator);
            if (weddingElder) Chapter1WeddingCrowdDetail.Stage(actorRoot, animator);
            Chapter1CircleDancer[] actorDancers =
                actorRoot.GetComponentsInChildren<Chapter1CircleDancer>(true);
            Chapter1CircleDancer dancer =
                actorRoot.GetComponent<Chapter1CircleDancer>();
            if (dancer == null)
            {
                dancer = actorRoot.gameObject.AddComponent<Chapter1CircleDancer>();
            }

            // The controller must live on the complete actor root. Moving a nested
            // Animator can leave clothes, limbs, or sibling renderers behind.
            for (int dancerIndex = 0; dancerIndex < actorDancers.Length; dancerIndex++)
            {
                if (actorDancers[dancerIndex] != dancer)
                {
                    DisableDuplicateWeddingDancer(actorDancers[dancerIndex]);
                }
            }

            dancer.animator = animator;
            dancer.center = circleCenter;
            dancer.roastedPigCenter = circleCenter;
            dancer.useRoastedPigAsCenter = true;
            dancer.playOnAwake = true;
            dancer.orbitSpeedDegrees = weddingCrowdOrbitSpeedDegrees;
            dancer.stepHeight = weddingCrowdStepHeight;
            dancer.stepFrequency = weddingCrowdStepFrequency;
            dancer.radialStepDistance = weddingCrowdRadialStepDistance;
            dancer.swayDegrees = weddingCrowdSwayDegrees;
            dancer.autoArrangeEvenlyAroundCenter = true;
            dancer.synchronizeRootMovement = true;
            dancer.danceCaller = this;
            dancer.inOutDistance = 0f;
            dancer.circleArrangeSpeed = 12f;
            dancer.reservedPlayerSlots = 0;
            dancer.groupStartAngleDegrees = playerGapAngleDegrees;
            dancer.useFixedCircleRadius = true;
            dancer.fixedCircleRadius = weddingCircleRadius;
            dancer.desiredNeighborSpacing = Mathf.Max(0.65f, neighborSpacing);
            dancer.preventHandHoldAutoShrink = true;
            dancer.tempoBpm = weddingCircleTempoBpm;
            dancer.degreesPerBeat = weddingCircleDegreesPerBeat;
            dancer.enableHandHolding = true;
            dancer.enableProceduralHandHolding = true;
            dancer.proceduralHandHoldWeight = 1f;
            dancer.maximumProceduralArmExtensionRatio = 0.94f;
            dancer.maximumHandBehindShoulderRatio = 0.04f;
            dancer.autoCreateHandHoldIKDriver = false;
            dancer.handHoldIKWeight = 0f;
            dancer.handHoldRotationWeight = 0f;
            dancer.handHoldShoulderToHipRatio = 0.52f;
            dancer.handHoldPulseHeightRatio = 0.018f;
            dancer.maximumHandPairDistance = GetWeddingMaximumHandPairDistance(neighborSpacing);

            Chapter1HandHoldIK handHoldDriver =
                animator.GetComponent<Chapter1HandHoldIK>();
            if (handHoldDriver != null)
            {
                handHoldDriver.enabled = false;
            }

            // Add knee and pelvis motion only to a validated Humanoid avatar.
            bool hasSafeHumanoidRig = animator.avatar != null
                && animator.avatar.isValid
                && animator.isHuman;
            dancer.enableProceduralStepping = hasSafeHumanoidRig;
            dancer.upperLegLiftDegrees = 9f;
            dancer.kneeBendDegrees = 16f;
            dancer.pelvisBobHeightRatio = 0.007f;
            dancer.pelvisWeightShiftRatio = 0.004f;
            dancer.stabilizeFootFacing = true;
            dancer.individualTempoVariation = 0f;
            dancer.individualPhaseVariation = 0f;
            dancer.faceCenter = true;
            dancer.travelFacingBlend = 0f;
            dancer.turnSmooth = Mathf.Max(12f, dancer.turnSmooth);

            Chapter1FaceFire[] actorFaceControllers =
                actorRoot.GetComponentsInChildren<Chapter1FaceFire>(true);
            Chapter1FaceFire faceFire = actorRoot.GetComponent<Chapter1FaceFire>();
            if (faceFire == null)
            {
                faceFire = actorRoot.gameObject.AddComponent<Chapter1FaceFire>();
            }

            for (int faceIndex = 0; faceIndex < actorFaceControllers.Length; faceIndex++)
            {
                if (actorFaceControllers[faceIndex] != faceFire)
                {
                    actorFaceControllers[faceIndex].enabled = false;
                }
            }

            faceFire.target = facingCenter;
            faceFire.owner = this;
            faceFire.turnSpeed = 1000f;
            faceFire.yawOffsetDegrees = GetWeddingVisualYawOffset(
                actorRoot,
                animator);
            faceFire.useSkeletonFacing = false;
            faceFire.enabled = true;

            Chapter1WeddingFaceCenter[] exactFacingControllers =
                actorRoot.GetComponentsInChildren<Chapter1WeddingFaceCenter>(true);
            Chapter1WeddingFaceCenter exactFacing =
                actorRoot.GetComponent<Chapter1WeddingFaceCenter>();
            if (exactFacing == null)
            {
                exactFacing = actorRoot.gameObject.AddComponent<Chapter1WeddingFaceCenter>();
            }

            for (int facingIndex = 0;
                facingIndex < exactFacingControllers.Length;
                facingIndex++)
            {
                if (exactFacingControllers[facingIndex] != exactFacing)
                {
                    exactFacingControllers[facingIndex].enabled = false;
                }
            }

            exactFacing.Configure(
                animator,
                facingCenter,
                faceFire,
                this,
                faceFire.yawOffsetDegrees,
                ShouldReverseWeddingSkeletonFacing(actorRoot));

            Chapter1WeddingLimbDance limbDance =
                actorRoot.GetComponent<Chapter1WeddingLimbDance>();
            if (limbDance == null)
            {
                limbDance = actorRoot.gameObject.AddComponent<Chapter1WeddingLimbDance>();
            }

            limbDance.Configure(
                animator,
                dancer,
                faceFire,
                this,
                weddingCircleTempoBpm,
                i);
            limbDance.armSwingDegrees = 8f;
            limbDance.armLiftDegrees = 4f;
            limbDance.genericLegSwingDegrees = 7f;

            dancer.enabled = true;
            dancer.SetCanCircleDance(true);
            dancer.SetDancing(true);

            if (!weddingCrowdDancers.Contains(dancer))
            {
                weddingCrowdDancers.Add(dancer);
            }
        }

        SanitizeWeddingCircleDancers(circleCenter);

        // Recalculate from the actual authoritative participant list. This keeps
        // the radius and slot count identical even when a prefab has nested Animators.
        Animator[] configuredAnimators = GetConfiguredWeddingAnimatorArray();
        float finalizedNeighborSpacing;
        weddingCircleRadius = CalculateWeddingCircleRadius(
            configuredAnimators,
            circleCenter,
            out finalizedNeighborSpacing,
            0);
        danceRadius = weddingCircleRadius;
        for (int i = 0; i < weddingCrowdDancers.Count; i++)
        {
            Chapter1CircleDancer dancer = weddingCrowdDancers[i];
            if (dancer == null || !dancer.canCircleDance)
            {
                continue;
            }

            dancer.fixedCircleRadius = weddingCircleRadius;
            dancer.desiredNeighborSpacing = Mathf.Max(
                0.65f,
                finalizedNeighborSpacing);
            dancer.maximumHandPairDistance = GetWeddingMaximumHandPairDistance(
                finalizedNeighborSpacing);
        }

        SnapWeddingDancersToSingleCircle(
            circleCenter,
            weddingCircleRadius,
            playerGapAngleDegrees);

        weddingPlayerSlotActive = false;
        weddingCircleConfigured = weddingCrowdDancers.Count > 0;
        Debug.Log(
            "[Chapter1] Wedding crowd dancers started: " + weddingCrowdDancers.Count
            + ", radius: " + weddingCircleRadius.ToString("0.00")
            + ", reserved player slots: " + Mathf.Max(0, weddingReservedPlayerSlots)
            + ", added dancers found: " + namedAddedDancersFound.Count + "/"
            + AddedWeddingDancerNames.Length);

        for (int i = 0; i < AddedWeddingDancerNames.Length; i++)
        {
            if (!namedAddedDancersFound.Contains(AddedWeddingDancerNames[i])
                && !(weddingBride && weddingBride.name == AddedWeddingDancerNames[i])
                && !(weddingElder && weddingElder.name == AddedWeddingDancerNames[i]))
            {
                Debug.LogWarning(
                    "[Chapter1] Added wedding dancer was not included: "
                    + AddedWeddingDancerNames[i]);
            }
        }
    }

    private void DisableDuplicateWeddingDancer(Chapter1CircleDancer dancer)
    {
        if (dancer == null)
        {
            return;
        }

        dancer.StopDancing();
        dancer.canCircleDance = false;
        dancer.enabled = false;

        Chapter1HandHoldIK handHoldDriver =
            dancer.GetComponent<Chapter1HandHoldIK>();
        if (handHoldDriver != null && handHoldDriver.owner == dancer)
        {
            handHoldDriver.enabled = false;
        }
    }

    private void SanitizeWeddingCircleDancers(Transform circleCenter)
    {
        HashSet<int> trackedDancerIds = new HashSet<int>();
        HashSet<int> trackedActorRootIds = new HashSet<int>();

        for (int i = weddingCrowdDancers.Count - 1; i >= 0; i--)
        {
            Chapter1CircleDancer dancer = weddingCrowdDancers[i];
            Animator dancerAnimator = dancer != null ? dancer.animator : null;
            Transform actorRoot = GetWeddingDancerActorRoot(dancerAnimator);
            if (dancer == null
                || dancerAnimator == null
                || actorRoot == null
                || dancer.transform != actorRoot
                || !trackedDancerIds.Add(dancer.GetInstanceID())
                || !trackedActorRootIds.Add(actorRoot.GetInstanceID()))
            {
                DisableDuplicateWeddingDancer(dancer);
                weddingCrowdDancers.RemoveAt(i);
            }
        }

        Chapter1CircleDancer[] allDancers =
            Resources.FindObjectsOfTypeAll<Chapter1CircleDancer>();
        for (int i = 0; i < allDancers.Length; i++)
        {
            Chapter1CircleDancer candidate = allDancers[i];
            if (candidate == null
                || trackedDancerIds.Contains(candidate.GetInstanceID())
                || !candidate.gameObject.scene.IsValid())
            {
                continue;
            }

            Animator candidateAnimator = candidate.animator != null
                ? candidate.animator
                : candidate.GetComponentInChildren<Animator>(true);
            bool isCurrentSceneDancer = candidate.gameObject.scene == gameObject.scene;
            bool belongsToWeddingCircle = candidate.center == circleCenter
                || candidate.roastedPigCenter == circleCenter
                || IsWeddingCrowdActor(candidateAnimator, circleCenter);
            if (isCurrentSceneDancer
                && (IsNewPoliceScene() || belongsToWeddingCircle))
            {
                DisableDuplicateWeddingDancer(candidate);
            }
        }
    }

    private Animator[] GetConfiguredWeddingAnimatorArray()
    {
        List<Animator> animators = new List<Animator>();
        HashSet<int> actorRootIds = new HashSet<int>();

        for (int i = 0; i < weddingCrowdDancers.Count; i++)
        {
            Chapter1CircleDancer dancer = weddingCrowdDancers[i];
            Animator animator = dancer != null ? dancer.animator : null;
            Transform actorRoot = GetWeddingDancerActorRoot(animator);
            if (animator != null
                && actorRoot != null
                && actorRootIds.Add(actorRoot.GetInstanceID()))
            {
                animators.Add(animator);
            }
        }

        return animators.ToArray();
    }

    private void SnapWeddingDancersToSingleCircle(
        Transform circleCenter,
        float circleRadius,
        float startAngleDegrees)
    {
        if (circleCenter == null)
        {
            return;
        }

        List<Chapter1CircleDancer> activeDancers =
            new List<Chapter1CircleDancer>();
        for (int i = 0; i < weddingCrowdDancers.Count; i++)
        {
            Chapter1CircleDancer dancer = weddingCrowdDancers[i];
            if (dancer != null && dancer.canCircleDance && dancer.enabled)
            {
                activeDancers.Add(dancer);
            }
        }

        activeDancers.Sort(
            (a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
        int participantCount = activeDancers.Count;
        if (participantCount == 0)
        {
            return;
        }

        float startAngle = startAngleDegrees * Mathf.Deg2Rad;
        for (int i = 0; i < participantCount; i++)
        {
            float angle = startAngle + Mathf.PI * 2f * i / participantCount;
            Vector3 position = circleCenter.position
                + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle))
                * circleRadius;
            Transform actorRoot = activeDancers[i].transform;
            position.y = actorRoot.position.y;
            actorRoot.position = position;

            SnapWeddingActorFacing(actorRoot, circleCenter);
        }
    }

    private float GetWeddingVisualYawOffset(
        Transform actorRoot,
        Animator animator)
    {
        if (actorRoot == null || animator == null)
        {
            return 0f;
        }

        Vector3 rootForward = actorRoot.forward;
        Vector3 visualForward = animator.transform.forward;
        rootForward.y = 0f;
        visualForward.y = 0f;
        if (rootForward.sqrMagnitude < 0.001f
            || visualForward.sqrMagnitude < 0.001f)
        {
            return 0f;
        }

        float yawOffset = Vector3.SignedAngle(
            rootForward.normalized,
            visualForward.normalized,
            Vector3.up);

        // The elder FBX used by Mona was authored with its visible front on -Z.
        // Keep this per-model correction separate from the shared circle facing.
        string actorName = actorRoot.name.Trim();
        if (actorName.Contains("莫那")
            || actorName.Contains("長老")
            || actorName.ToLowerInvariant().Contains("elder"))
        {
            yawOffset += 180f;
        }

        return Mathf.DeltaAngle(0f, yawOffset);
    }

    private bool ShouldReverseWeddingSkeletonFacing(Transform actorRoot)
    {
        if (actorRoot == null)
        {
            return false;
        }

        string actorName = actorRoot.name.Trim();
        return actorName.Contains("原住民青年2");
    }

    private void ReplaceUnreliableWeddingDancers()
    {
        int count = Mathf.Min(
            UnreliableWeddingDancerNames.Length,
            ReplacementWeddingDancerNames.Length);
        for (int i = 0; i < count; i++)
        {
            ReplaceWeddingDancerVisual(
                UnreliableWeddingDancerNames[i],
                ReplacementWeddingDancerNames[i]);
        }
    }

    private void ReplaceWeddingDancerVisual(
        string unreliableActorName,
        string donorActorName)
    {
        Transform unreliableActor = FindExactSceneActorRoot(unreliableActorName);
        Transform donorActor = FindExactSceneActorRoot(donorActorName);
        Animator donorAnimator = donorActor != null
            ? donorActor.GetComponentInChildren<Animator>(true)
            : null;
        if (unreliableActor == null)
        {
            Debug.LogWarning(
                "[Chapter1] Wedding dancer " + unreliableActorName
                + " was not found, so no replacement was needed.");
            return;
        }

        if (donorActor == null
            || donorActor == unreliableActor
            || donorAnimator == null
            || donorAnimator.avatar == null
            || !donorAnimator.avatar.isValid
            || !donorAnimator.isHuman)
        {
            Debug.LogError(
                "[Chapter1] Could not replace wedding dancer "
                + unreliableActorName + " because Humanoid donor "
                + donorActorName + " was not available. The original actor was kept.");
            return;
        }

        Transform originalParent = unreliableActor.parent;
        int originalSiblingIndex = unreliableActor.GetSiblingIndex();
        Vector3 originalPosition = unreliableActor.position;

        // Runtime-only visual swap keeps the shared scene and imported model assets untouched.
        GameObject replacementObject = Instantiate(
            donorActor.gameObject,
            originalParent);
        if (originalParent == null
            && replacementObject.scene != gameObject.scene)
        {
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(
                replacementObject,
                gameObject.scene);
        }
        Transform replacement = replacementObject.transform;
        replacement.name = unreliableActorName;
        replacement.position = originalPosition;
        replacement.rotation = donorActor.rotation;
        replacement.localScale = donorActor.localScale;
        replacement.SetSiblingIndex(originalSiblingIndex);
        replacementObject.SetActive(true);
        RemoveCopiedWeddingRuntimeBehaviours(replacement);

        unreliableActor.name = unreliableActorName + "_Unreliable_Replaced";
        unreliableActor.gameObject.SetActive(false);
        Destroy(unreliableActor.gameObject);

        Debug.Log(
            "[Chapter1] Replaced unreliable dancer " + unreliableActorName
            + " with Humanoid Indigenous donor " + donorActorName
            + " under " + (originalParent != null ? originalParent.name : "scene root")
            + " in scene " + gameObject.scene.name + ".");
    }

    private void RemoveCopiedWeddingRuntimeBehaviours(Transform actorRoot)
    {
        if (actorRoot == null)
        {
            return;
        }

        MonoBehaviour[] behaviours =
            actorRoot.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour behaviour = behaviours[i];
            if (behaviour == null)
            {
                continue;
            }

            string typeName = behaviour.GetType().Name;
            bool belongsToWeddingRuntime =
                typeName == "Chapter1Interactable"
                || typeName == "Chapter1ReceiverFacingLock";
            if (!belongsToWeddingRuntime)
            {
                continue;
            }

            behaviour.enabled = false;
            Destroy(behaviour);
        }
    }

    private Transform FindExactSceneActorRoot(string actorName)
    {
        Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        string duplicatePrefix = actorName + " (";
        Transform bestMatch = null;
        int bestScore = 0;
        for (int i = 0; i < transforms.Length; i++)
        {
            Transform candidate = transforms[i];
            string candidateName = candidate != null
                ? candidate.name.Trim()
                : string.Empty;
            bool exactMatch = string.Equals(
                candidateName,
                actorName,
                System.StringComparison.Ordinal);
            bool unityDuplicateName = candidateName.StartsWith(
                duplicatePrefix,
                System.StringComparison.Ordinal)
                && candidateName.EndsWith(")", System.StringComparison.Ordinal);
            if (candidate != null
                && candidate.gameObject.scene == gameObject.scene
                && (exactMatch || unityDuplicateName))
            {
                int score = GetSceneActorRootScore(candidate);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestMatch = candidate;
                }
            }
        }

        return bestMatch;
    }

    private int GetSceneActorRootScore(Transform candidate)
    {
        if (candidate == null)
        {
            return 0;
        }

        int score = 0;
        Animator animator = candidate.GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            score += 40;
            if (animator.transform == candidate)
            {
                score += 12;
            }
            if (animator.avatar != null
                && animator.avatar.isValid
                && animator.isHuman)
            {
                score += 80;
            }
        }

        SkinnedMeshRenderer skinned =
            candidate.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (skinned != null && skinned.sharedMesh != null)
        {
            score += 45;
        }
        else if (candidate.GetComponentInChildren<Renderer>(true) != null)
        {
            score += 15;
        }

        if (candidate.gameObject.activeSelf)
        {
            score += 4;
        }
        return score;
    }

    private bool IsLikelyWeddingActorRoot(Transform candidate)
    {
        return GetSceneActorRootScore(candidate) >= 15;
    }

    private void ApplyDancePlayerHandsScale()
    {
        if (!shrinkPlayerHandsDuringDance || danceHandsScaleApplied)
        {
            return;
        }

        Transform handsRoot = GetPlayerHandsRoot();
        if (handsRoot == null)
        {
            return;
        }

        scaledDanceHandsRoot = handsRoot;
        originalDanceHandsLocalScale = handsRoot.localScale;
        float multiplier = Mathf.Clamp(dancePlayerHandsScaleMultiplier, 0.35f, 0.9f);
        handsRoot.localScale = originalDanceHandsLocalScale * multiplier;
        danceHandsScaleApplied = true;
    }

    private void RestoreDancePlayerHandsScale()
    {
        if (!danceHandsScaleApplied)
        {
            return;
        }

        if (scaledDanceHandsRoot != null)
        {
            scaledDanceHandsRoot.localScale = originalDanceHandsLocalScale;
        }

        scaledDanceHandsRoot = null;
        danceHandsScaleApplied = false;
    }

    private void ApplyDancePlayerViewHeight()
    {
        if (!raisePlayerViewDuringDance || danceViewHeightApplied)
        {
            return;
        }

        Transform root = GetDancePlayerRoot();
        Transform view = GetPlayerViewTransform();
        if (root == null || view == null)
        {
            return;
        }

        Transform offset = view;
        while (offset.parent != null && offset.parent != root)
        {
            offset = offset.parent;
        }

        if (offset.parent != root)
        {
            return;
        }

        raisedDanceViewOffset = offset;
        originalDanceViewOffsetLocalPosition = offset.localPosition;
        Vector3 raisedPosition = originalDanceViewOffsetLocalPosition;
        raisedPosition.y += Mathf.Max(0f, dancePlayerViewHeightOffset);
        offset.localPosition = raisedPosition;
        danceViewHeightApplied = true;
    }

    private void RestoreDancePlayerViewHeight()
    {
        if (!danceViewHeightApplied)
        {
            return;
        }

        if (raisedDanceViewOffset != null)
        {
            raisedDanceViewOffset.localPosition = originalDanceViewOffsetLocalPosition;
        }

        raisedDanceViewOffset = null;
        danceViewHeightApplied = false;
    }

    private void SnapWeddingActorFacing(
        Transform actorRoot,
        Transform circleCenter)
    {
        if (actorRoot == null || circleCenter == null)
        {
            return;
        }

        Chapter1WeddingFaceCenter exactFacing =
            actorRoot.GetComponent<Chapter1WeddingFaceCenter>();
        if (exactFacing != null)
        {
            exactFacing.FaceCenterNow();
            return;
        }

        Chapter1FaceFire faceFire = actorRoot.GetComponent<Chapter1FaceFire>();
        float yawOffset = faceFire != null
            ? faceFire.yawOffsetDegrees
            : 0f;
        Transform facingTarget = faceFire != null && faceFire.target != null
            ? faceFire.target
            : circleCenter;
        Vector3 visualForward = actorRoot.rotation
            * (Quaternion.Euler(0f, yawOffset, 0f) * Vector3.forward);
        Vector3 towardCenter = facingTarget.position - actorRoot.position;
        visualForward.y = 0f;
        towardCenter.y = 0f;
        if (visualForward.sqrMagnitude < 0.001f
            || towardCenter.sqrMagnitude < 0.001f)
        {
            return;
        }

        float yawDelta = Vector3.SignedAngle(
            visualForward.normalized,
            towardCenter.normalized,
            Vector3.up);
        actorRoot.rotation = Quaternion.AngleAxis(yawDelta, Vector3.up)
            * actorRoot.rotation;
    }

    private void PrepareWeddingDancerVisuals(Animator animator)
    {
        if (animator == null)
        {
            return;
        }

        animator.enabled = true;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        SkinnedMeshRenderer[] renderers =
            animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            var skin = renderers[i];
            if (!skin || !skin.sharedMesh) continue;
            // Keep the skeleton animated for hand contacts and grounding. A generous
            // fixed envelope lets Unity skip skinning bodies outside the camera.
            Bounds envelope = skin.sharedMesh.bounds;
            envelope.Encapsulate(skin.localBounds);
            envelope.Expand(Vector3.one * envelope.size.magnitude * .30f);
            skin.updateWhenOffscreen = false;
            skin.localBounds = envelope;
        }
    }

    private void SetWeddingPlayerSlotActive(bool active, Transform centerOverride = null)
    {
        if (!weddingCircleConfigured)
        {
            return;
        }

        int reservedSlotCount = active
            ? Mathf.Max(1, weddingReservedPlayerSlots)
            : 0;
        weddingPlayerSlotActive = active;

        Transform center = centerOverride != null
            ? centerOverride
            : FindTransformByName("烤乳豬舞圈中心");
        if (center == null)
        {
            center = danceCenter != null ? danceCenter : GetDanceCenter();
        }

        if (center == null)
        {
            return;
        }

        Animator[] animators = GetConfiguredWeddingAnimatorArray();
        float neighborSpacing;
        weddingCircleRadius = CalculateWeddingCircleRadius(
            animators,
            center,
            out neighborSpacing,
            reservedSlotCount);
        danceRadius = weddingCircleRadius;

        float playerGapAngleDegrees = weddingPlayerGapAngleRadians * Mathf.Rad2Deg;
        for (int i = 0; i < weddingCrowdDancers.Count; i++)
        {
            Chapter1CircleDancer dancer = weddingCrowdDancers[i];
            if (dancer == null || !dancer.canCircleDance)
            {
                continue;
            }

            dancer.center = center;
            dancer.roastedPigCenter = center;
            dancer.reservedPlayerSlots = reservedSlotCount;
            dancer.groupStartAngleDegrees = playerGapAngleDegrees;
            dancer.useFixedCircleRadius = true;
            dancer.fixedCircleRadius = weddingCircleRadius;
            dancer.desiredNeighborSpacing = Mathf.Max(0.65f, neighborSpacing);
            dancer.maximumHandPairDistance = GetWeddingMaximumHandPairDistance(neighborSpacing);
        }
    }

    private void NormalizeNamedAddedWeddingDancers(
        Animator[] animators,
        Transform center)
    {
        if ((!normalizeNamedAddedDancerHeight && !normalizeWeddingNpcProportions)
            || animators == null
            || center == null)
        {
            return;
        }

        if (weddingElder && normalizeWeddingNpcProportions)
        {
            var measured = new HashSet<Transform>();
            foreach (Animator candidate in animators)
            {
                if (!candidate || !candidate.gameObject.activeInHierarchy) continue;
                bool guest = IsDeliveryTaskNPC(candidate.transform);
                Transform root = guest ? GetDeliveryActorRoot(candidate.transform) : GetWeddingDancerActorRoot(candidate);
                if (!root || measured.Contains(root) || (!guest && root != groomActor && root != weddingBride
                    && !IsWeddingCrowdActor(candidate, center))) continue;
                Animator animator = GetBestWeddingAnimator(root, candidate);
                if (MatchForestStature(root, animator, IsChildCharacter(animator))) measured.Add(root);
            }
            return;
        }

        List<float> adultReferenceHeights = new List<float>();
        List<float> childReferenceHeights = new List<float>();
        List<float> allAdultHeights = new List<float>();
        List<float> allChildHeights = new List<float>();
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (!IsWeddingCrowdActor(animator, center))
            {
                if (animator && IsDeliveryTaskNPC(animator.transform) && IsChildCharacter(animator)
                    && TryGetAnimatorRigHeight(animator, out float childHeight))
                    allChildHeights.Add(childHeight);
                continue;
            }
            if (!TryGetAnimatorRigHeight(animator, out float rigHeight))
            {
                continue;
            }

            bool isChild = IsChildCharacter(animator);
            List<float> allHeights = isChild ? allChildHeights : allAdultHeights;
            allHeights.Add(rigHeight);

            bool isTrustedReference = !IsAdultStripedDancer(animator) && !IsDeliveryTaskNPC(animator.transform)
                && !TryFindNamedAddedDancerRoot(animator.transform, out _);
            if (isTrustedReference)
            {
                List<float> referenceHeights = isChild
                    ? childReferenceHeights
                    : adultReferenceHeights;
                referenceHeights.Add(rigHeight);
            }
        }

        if (adultReferenceHeights.Count == 0)
        {
            adultReferenceHeights.AddRange(allAdultHeights);
        }

        if (childReferenceHeights.Count == 0)
        {
            childReferenceHeights.AddRange(allChildHeights);
        }

        if (adultReferenceHeights.Count == 0)
        {
            Debug.LogWarning("[Chapter1] No adult NPC rig height was available for proportion normalization.");
            return;
        }

        float adultTargetHeight = GetMedian(adultReferenceHeights)
            * Mathf.Clamp(namedAddedDancerHeightRatio, 0.8f, 1.2f);
        float childTargetHeight = childReferenceHeights.Count > 0
            ? GetMedian(childReferenceHeights)
            : adultTargetHeight * Mathf.Clamp(fallbackChildHeightRatio, 0.55f, 0.9f);
        float minimumRatio = Mathf.Clamp(minimumWeddingNpcHeightRatio, 0.8f, 0.98f);
        float maximumRatio = Mathf.Clamp(maximumWeddingNpcHeightRatio, 1.02f, 1.25f);
        float maximumCorrection = Mathf.Max(1f, maximumWeddingNpcScaleCorrection);
        HashSet<int> adjustedRoots = new HashSet<int>();
        int auditedCount = 0;
        int correctedCount = 0;

        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null
                || !animator.gameObject.scene.IsValid()
                || !animator.gameObject.activeInHierarchy)
            {
                continue;
            }

            // Stationary delivery guests need the same proportions as the
            // dancers, without adding them to the dance circle.
            bool isDeliveryGuest = IsDeliveryTaskNPC(animator.transform);
            if (!isDeliveryGuest && !IsWeddingCrowdActor(animator, center))
            {
                continue;
            }

            bool isNamedAddedDancer = TryFindNamedAddedDancerRoot(
                animator.transform,
                out Transform namedRoot);
            if (!normalizeWeddingNpcProportions && !isNamedAddedDancer)
            {
                continue;
            }

            Transform actorRoot = isDeliveryGuest
                ? GetDeliveryActorRoot(animator.transform)
                : GetWeddingDancerActorRoot(animator);

            if (actorRoot == null
                || !adjustedRoots.Add(actorRoot.GetInstanceID())
                || !TryGetAnimatorRigHeight(animator, out float currentHeight))
            {
                continue;
            }

            auditedCount++;
            bool isChild = IsChildCharacter(animator);
            float targetHeight = isChild ? childTargetHeight : adultTargetHeight;
            float currentRatio = currentHeight / Mathf.Max(0.05f, targetHeight);
            if (currentRatio >= minimumRatio && currentRatio <= maximumRatio)
            {
                continue;
            }

            float scaleFactor = Mathf.Clamp(
                targetHeight / currentHeight,
                1f / maximumCorrection,
                maximumCorrection);
            if (Mathf.Abs(scaleFactor - 1f) > 0.01f)
            {
                actorRoot.localScale *= scaleFactor;
                // Preparing task NPCs restores their saved transforms again
                // before the incident; preserve the corrected startup size.
                if (isDeliveryGuest && deliveryNpcAuthoredTransforms.TryGetValue(
                    actorRoot.GetInstanceID(), out DeliveryNpcAuthoredTransform authored))
                {
                    authored.localScale = actorRoot.localScale;
                }
                correctedCount++;
            }

            Debug.Log(
                "[Chapter1 Proportions] " + actorRoot.name
                + " " + currentHeight.ToString("0.00")
                + "m -> " + targetHeight.ToString("0.00")
                + "m (" + (isChild ? "child" : "adult") + ").");
        }

        Debug.Log(
            "[Chapter1 Proportions] Audited " + auditedCount
            + " NPCs; corrected " + correctedCount
            + ". Adult target=" + adultTargetHeight.ToString("0.00")
            + "m, child target=" + childTargetHeight.ToString("0.00") + "m.");
    }

    private bool MatchForestStature(Transform actor, Animator animator, bool child)
    {
        if (!Chapter1PlayerScale.TryGetStandingHeight(animator, out float height)) return false;
        float metres = height / Chapter1PlayerScale.UnitsPerMetre;
        float target = child ? Chapter1PlayerScale.ChildStature : Chapter1PlayerScale.AdultStature;
        // Preserve the range of heights present among the standing forest adults.
        if (child ? Mathf.Abs(metres - target) > .02f : metres < 1.82f || metres > 1.94f)
            actor.localScale *= target / metres;
        if (deliveryNpcAuthoredTransforms.TryGetValue(actor.GetInstanceID(), out var authored))
            authored.localScale = actor.localScale;
        return true;
    }

    private bool IsAdultStripedDancer(Animator animator)
    {
        if (!animator || !IsNewPoliceScene()) return false;
        var root = GetWeddingDancerActorRoot(animator);
        return root && (root.name == "4" || root.name == "賽德克小孩");
    }

    private bool IsChildCharacter(Animator animator)
    {
        if (animator == null)
        {
            return false;
        }

        // Two instances of the striped wedding dancer share the same adult body mesh.
        // The child who receives the second fish is a separately authored guest.
        if (IsAdultStripedDancer(animator)) return false;

        if (TryFindNamedAddedDancerRoot(animator.transform, out Transform namedRoot)
            && namedRoot != null
            && string.Equals(
                namedRoot.name.Trim(),
                "4",
                System.StringComparison.Ordinal))
        {
            return true;
        }

        if (ContainsChildKeyword(animator.name)
            || (animator.avatar != null && ContainsChildKeyword(animator.avatar.name)))
        {
            return true;
        }

        Transform current = animator.transform;
        while (current != null && current.gameObject.scene.IsValid())
        {
            if (ContainsChildKeyword(current.name))
            {
                return true;
            }

            current = current.parent;
        }

        SkinnedMeshRenderer[] renderers =
            animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SkinnedMeshRenderer renderer = renderers[i];
            if (renderer != null
                && (ContainsChildKeyword(renderer.name)
                    || (renderer.sharedMesh != null
                        && ContainsChildKeyword(renderer.sharedMesh.name))))
            {
                return true;
            }
        }

        return false;
    }

    private bool ContainsChildKeyword(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string normalized = value.ToLowerInvariant();
        return normalized.Contains("小孩")
            || normalized.Contains("兒童")
            || normalized.Contains("孩童")
            || normalized.Contains("child")
            || normalized.Contains("kid");
    }

    private IEnumerator RefreshWeddingDancerSizingAfterAnimatorUpdate()
    {
        yield return null;
        yield return new WaitForEndOfFrame();

        Transform center = FindTransformByName("烤乳豬舞圈中心");
        if (center == null)
        {
            center = danceCenter != null ? danceCenter : GetDanceCenter();
        }

        if (center == null)
        {
            yield break;
        }

        Animator[] animators = EnsureNamedAddedWeddingDancerAnimators();
        NormalizeNamedAddedWeddingDancers(animators, center);
        EnsureNewPoliceSceneNpcGrounding();
        PrepareDeliveryTaskNPCs();

        float neighborSpacing;
        weddingCircleRadius = CalculateWeddingCircleRadius(
            GetConfiguredWeddingAnimatorArray(),
            center,
            out neighborSpacing,
            weddingPlayerSlotActive ? Mathf.Max(1, weddingReservedPlayerSlots) : 0);
        danceRadius = weddingCircleRadius;

        for (int i = 0; i < weddingCrowdDancers.Count; i++)
        {
            Chapter1CircleDancer dancer = weddingCrowdDancers[i];
            if (dancer == null
                || !dancer.canCircleDance)
            {
                continue;
            }

            dancer.fixedCircleRadius = weddingCircleRadius;
            dancer.useFixedCircleRadius = true;
            dancer.desiredNeighborSpacing = Mathf.Max(0.65f, neighborSpacing);
            dancer.maximumHandPairDistance = GetWeddingMaximumHandPairDistance(neighborSpacing);
        }
    }

    private float GetWeddingMaximumHandPairDistance(float neighborSpacing)
    {
        return Mathf.Clamp(neighborSpacing * 1.08f, 0.45f, 1.65f);
    }

    private bool TryGetAnimatorRigHeight(Animator animator, out float height)
    {
        height = 0f;
        if (animator != null && ((animator.avatar && animator.avatar.isValid && animator.isHuman)
            || (IsNewPoliceScene() && TryFindNamedAddedDancerRoot(animator.transform, out var guest) && guest.name == "1")))
        {
            // The dark-shawled guest has a generic rig. Her renderer's animation
            // bounds include empty space above the head and overstate her stature.
            Transform head = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Head, "Head");
            Transform hips = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.Hips, "Hips", "Pelvis");
            Transform leftUpperLeg = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftUpperLeg, "L_Thigh");
            Transform leftLowerLeg = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftLowerLeg, "L_Calf");
            Transform leftFoot = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.LeftFoot, "L_Foot");
            Transform rightUpperLeg = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightUpperLeg, "R_Thigh");
            Transform rightLowerLeg = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightLowerLeg, "R_Calf");
            Transform rightFoot = Chapter1WeddingRigBones.Resolve(animator, HumanBodyBones.RightFoot, "R_Foot");

            if (head != null && hips != null)
            {
                float legLengthTotal = 0f;
                int legCount = 0;
                if (leftUpperLeg != null && leftLowerLeg != null && leftFoot != null)
                {
                    legLengthTotal += Vector3.Distance(hips.position, leftUpperLeg.position)
                        + Vector3.Distance(leftUpperLeg.position, leftLowerLeg.position)
                        + Vector3.Distance(leftLowerLeg.position, leftFoot.position);
                    legCount++;
                }

                if (rightUpperLeg != null && rightLowerLeg != null && rightFoot != null)
                {
                    legLengthTotal += Vector3.Distance(hips.position, rightUpperLeg.position)
                        + Vector3.Distance(rightUpperLeg.position, rightLowerLeg.position)
                        + Vector3.Distance(rightLowerLeg.position, rightFoot.position);
                    legCount++;
                }

                if (legCount > 0)
                {
                    height = Vector3.Distance(head.position, hips.position)
                        + legLengthTotal / legCount;
                }
            }
        }

        if (height <= 0.05f
            && animator != null
            && TryGetCharacterBounds(animator.transform, out Bounds bounds))
        {
            height = bounds.size.y;
        }

        return height > 0.05f;
    }

    private float CalculateWeddingCircleRadius(
        Animator[] animators,
        Transform center,
        out float neighborSpacing,
        int reservedSlotCount = -1)
    {
        List<float> armReaches = new List<float>();
        HashSet<int> countedActorRoots = new HashSet<int>();
        int activeDancerCount = 0;

        if (animators != null)
        {
            for (int i = 0; i < animators.Length; i++)
            {
                Animator animator = animators[i];
                if (!IsWeddingCrowdActor(animator, center))
                {
                    continue;
                }

                Transform actorRoot = GetWeddingDancerActorRoot(animator);
                if (actorRoot == null
                    || !countedActorRoots.Add(actorRoot.GetInstanceID()))
                {
                    continue;
                }

                activeDancerCount++;
                float reach = GetAnimatorArmReach(animator);
                if (reach > 0.05f)
                {
                    armReaches.Add(reach);
                }
            }
        }

        int slotCount = Mathf.Max(
            3,
            activeDancerCount + (reservedSlotCount >= 0
                ? reservedSlotCount
                : Mathf.Max(0, weddingReservedPlayerSlots)));
        neighborSpacing = Mathf.Max(1.12f, minimumWeddingNeighborSpacing);

        if (autoFitWeddingCircleToArmReach && armReaches.Count > 0)
        {
            float medianArmReach = GetMedian(armReaches);
            neighborSpacing = Mathf.Max(
                neighborSpacing,
                medianArmReach
                    * Mathf.Clamp(weddingNeighborSpacingArmMultiplier, 1.55f, 1.75f));
        }

        float denominator = 2f * Mathf.Sin(Mathf.PI / slotCount);
        float radius = denominator > 0.001f
            ? neighborSpacing / denominator
            : 2.2f;
        radius = Mathf.Clamp(
            radius,
            Mathf.Max(2.2f, minimumWeddingCircleRadius),
            30f);
        neighborSpacing = 2f * radius * Mathf.Sin(Mathf.PI / slotCount);
        return radius;
    }

    private float GetAnimatorArmReach(Animator animator)
    {
        if (animator == null)
        {
            return 0f;
        }

        float total = 0f;
        int count = 0;
        if (animator.avatar != null
            && animator.avatar.isValid
            && animator.isHuman)
        {
            Transform leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);

            if (leftUpperArm != null && leftHand != null)
            {
                total += Vector3.Distance(leftUpperArm.position, leftHand.position);
                count++;
            }

            if (rightUpperArm != null && rightHand != null)
            {
                total += Vector3.Distance(rightUpperArm.position, rightHand.position);
                count++;
            }
        }

        if (count > 0)
        {
            return total / count;
        }

        Chapter1CircleDancer dancer =
            animator.GetComponentInParent<Chapter1CircleDancer>(true);
        return dancer != null ? dancer.GetAverageArmReach() : 0f;
    }

    private Transform GetWeddingDancerActorRoot(Animator animator)
    {
        if (animator == null)
        {
            return null;
        }

        if (TryFindNamedAddedDancerRoot(animator.transform, out Transform namedRoot)
            && namedRoot != null)
        {
            return namedRoot;
        }

        Transform actorRoot = animator.transform;
        while (actorRoot.parent != null)
        {
            Transform parent = actorRoot.parent;
            string parentName = parent.name.ToLowerInvariant();
            bool isSceneContainer = IsDancePivotTransform(parent)
                || parentName.Contains("weddingnpcgroup")
                || parentName.Contains("npcgroup")
                || parentName.Contains("villagergroup")
                || parentName.Contains("crowdgroup");
            if (isSceneContainer)
            {
                break;
            }

            Animator[] parentAnimators =
                parent.GetComponentsInChildren<Animator>(true);
            bool parentLooksLikeActorRoot = parent.GetComponent<Animator>() != null
                || parent.GetComponent<Chapter1CircleDancer>() != null
                || parentAnimators.Length <= 1;
            if (!parentLooksLikeActorRoot)
            {
                break;
            }

            actorRoot = parent;
        }

        return actorRoot;
    }

    private Animator GetBestWeddingAnimator(
        Transform actorRoot,
        Animator fallback)
    {
        if (actorRoot == null)
        {
            return fallback;
        }

        Animator[] candidates = actorRoot.GetComponentsInChildren<Animator>(true);
        Animator best = fallback;
        int bestScore = GetWeddingAnimatorScore(best);
        for (int i = 0; i < candidates.Length; i++)
        {
            Animator candidate = candidates[i];
            int score = GetWeddingAnimatorScore(candidate);
            if (score > bestScore)
            {
                best = candidate;
                bestScore = score;
            }
        }

        return best;
    }

    private int GetWeddingAnimatorScore(Animator candidate)
    {
        if (candidate == null)
        {
            return int.MinValue;
        }

        int score = candidate.enabled ? 1 : 0;
        if (candidate.runtimeAnimatorController != null)
        {
            score += 8;
        }

        if (candidate.avatar != null && candidate.avatar.isValid)
        {
            score += 4;
            if (candidate.isHuman)
            {
                score += 2;
            }
        }

        if (candidate.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
        {
            score += 2;
        }

        return score;
    }

    private bool TryFindNamedAddedDancerRoot(
        Transform candidate,
        out Transform actorRoot)
    {
        actorRoot = null;
        Transform current = candidate;

        while (current != null && current.gameObject.scene.IsValid())
        {
            if (IsNamedWeddingActor(current))
            {
                actorRoot = current;
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    private bool IsNamedWeddingActor(Transform candidate)
    {
        string name = candidate.name.Trim();
        if (name.EndsWith(")", System.StringComparison.Ordinal))
        {
            int suffix = name.IndexOf(" (", System.StringComparison.Ordinal);
            if (suffix > 0) name = name.Substring(0, suffix);
        }
        return System.Array.IndexOf(AddedWeddingDancerNames, name) >= 0 && IsLikelyWeddingActorRoot(candidate);
    }

    private Animator[] EnsureNamedAddedWeddingDancerAnimators()
    {
        // The roots themselves are in this list. Walking upwards from every bone
        // repeated the same checks thousands of times before the opening frame.
        Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < transforms.Length; i++)
        {
            Transform actorRoot = transforms[i];
            if (actorRoot.gameObject.scene != gameObject.scene || !IsNamedWeddingActor(actorRoot))
            {
                continue;
            }

            Animator actorAnimator = actorRoot.GetComponentInChildren<Animator>(true);
            if (actorAnimator == null)
            {
                actorAnimator = actorRoot.gameObject.AddComponent<Animator>();
                Debug.Log(
                    "[Chapter1] Added missing Animator for wedding dancer: "
                    + actorRoot.name);
            }

            actorAnimator.enabled = true;
            actorAnimator.applyRootMotion = false;
            actorAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        return Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private bool TryGetCharacterBounds(Transform root, out Bounds bounds)
    {
        bounds = new Bounds(root != null ? root.position : Vector3.zero, Vector3.zero);
        if (root == null)
        {
            return false;
        }

        SkinnedMeshRenderer[] renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        bool found = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            SkinnedMeshRenderer renderer = renderers[i];
            if (renderer == null || renderer.sharedMesh == null)
            {
                continue;
            }

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return found;
    }

    private float GetMedian(List<float> values)
    {
        values.Sort();
        int middle = values.Count / 2;
        return values.Count % 2 == 0
            ? (values[middle - 1] + values[middle]) * 0.5f
            : values[middle];
    }

    private void EnsureNewPoliceSceneNpcGrounding()
    {
        if (!IsNewPoliceScene())
        {
            return;
        }

        Transform center = danceCenter != null ? danceCenter : GetDanceCenter();
        if (center == null)
        {
            return;
        }

        Animator[] animators = Resources.FindObjectsOfTypeAll<Animator>();
        HashSet<int> groundedActorRoots = new HashSet<int>();
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (!IsWeddingCrowdActor(animator, center))
            {
                continue;
            }

            Transform actorRoot = GetWeddingDancerActorRoot(animator);
            if (actorRoot == null
                || !groundedActorRoots.Add(actorRoot.GetInstanceID()))
            {
                continue;
            }

            animator = GetBestWeddingAnimator(actorRoot, animator);
            Chapter1NpcGrounding[] actorGrounders =
                actorRoot.GetComponentsInChildren<Chapter1NpcGrounding>(true);
            Chapter1NpcGrounding grounder =
                actorRoot.GetComponent<Chapter1NpcGrounding>();
            if (grounder == null)
            {
                grounder = actorRoot.gameObject.AddComponent<Chapter1NpcGrounding>();
            }

            for (int grounderIndex = 0;
                grounderIndex < actorGrounders.Length;
                grounderIndex++)
            {
                if (actorGrounders[grounderIndex] != grounder)
                {
                    actorGrounders[grounderIndex].enabled = false;
                }
            }

            grounder.Configure(animator, guidedGroundLayers);
            if (weddingElder)
                grounder.SetDanceFloor(actorRoot.GetComponent<Chapter1CircleDancer>(), FindTerrainSurface(actorRoot.position, out _));
            grounder.footClearance = 0.018f;
            grounder.hardSnapThreshold = 0.08f;
            grounder.followSpeed = 32f;
            grounder.maximumCorrection = 12f;
            grounder.enabled = true;
            grounder.SnapImmediately();

            if (!weddingNpcGrounders.Contains(grounder))
            {
                weddingNpcGrounders.Add(grounder);
            }
        }

        Debug.Log("[Chapter1] Wedding NPC grounders enabled: " + weddingNpcGrounders.Count);
    }

    private void SetWeddingNpcGrounding(bool enabled)
    {
        for (int i = weddingNpcGrounders.Count - 1; i >= 0; i--)
        {
            Chapter1NpcGrounding grounder = weddingNpcGrounders[i];
            if (grounder == null)
            {
                weddingNpcGrounders.RemoveAt(i);
                continue;
            }

            grounder.enabled = enabled;
            if (enabled)
            {
                grounder.SnapImmediately();
            }
        }
    }

    private bool IsWeddingCrowdActor(Animator animator, Transform center)
    {
        if (animator == null
            || !animator.gameObject.scene.IsValid()
            || !animator.gameObject.activeInHierarchy)
        {
            return false;
        }

        Transform actor = GetWeddingDancerActorRoot(animator);
        if (actor == null
            || actor.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
        {
            return false;
        }

        if ((weddingElder && actor == groomActor) || actor == weddingBride
            || (keepDeliveryTargetsStationary && IsDeliveryTaskNPC(actor)))
        {
            return false;
        }

        if (playerRoot != null && (actor.IsChildOf(playerRoot) || playerRoot.IsChildOf(actor)))
        {
            return false;
        }

        if (policeGroup != null && (actor.IsChildOf(policeGroup.transform) || policeGroup.transform.IsChildOf(actor)))
        {
            return false;
        }

        if (primaryPoliceActor != null && (actor.IsChildOf(primaryPoliceActor) || primaryPoliceActor.IsChildOf(actor)))
        {
            return false;
        }

        string actorName = actor.name.ToLowerInvariant();
        if (actorName.Contains("police")
            || actorName.Contains("警察")
            || actorName.Contains("xr origin")
            || actorName.Contains("controller"))
        {
            return false;
        }

        if (TryFindNamedAddedDancerRoot(actor, out _))
        {
            return true;
        }

        return GetFlatDistance(actor.position, center.position) <= Mathf.Max(1f, weddingCrowdDanceRange);
    }

    private void PrepareDeliveryTaskNPCs()
    {
        if (!keepDeliveryTargetsStationary)
        {
            return;
        }

        StopDeliveryTargetArray(wineDeliveryTargets);
        StopDeliveryTargetArray(foodDeliveryTargets);
    }

    private void CaptureDeliveryTaskNpcOriginalTransforms()
    {
        CaptureDeliveryTargetArray(wineDeliveryTargets);
        CaptureDeliveryTargetArray(foodDeliveryTargets);
    }

    private void CaptureDeliveryTargetArray(Transform[] targets)
    {
        if (targets == null)
        {
            return;
        }

        for (int i = 0; i < targets.Length; i++)
        {
            Transform actorRoot = GetDeliveryActorRoot(targets[i]);
            if (actorRoot == null
                || deliveryNpcAuthoredTransforms.ContainsKey(actorRoot.GetInstanceID()))
            {
                continue;
            }

            deliveryNpcAuthoredTransforms.Add(
                actorRoot.GetInstanceID(),
                new DeliveryNpcAuthoredTransform
                {
                    actorRoot = actorRoot,
                    parent = actorRoot.parent,
                    siblingIndex = actorRoot.GetSiblingIndex(),
                    worldPosition = actorRoot.position,
                    worldRotation = actorRoot.rotation,
                    localScale = actorRoot.localScale
                });
        }
    }

    private void RestoreDeliveryTaskNpcOriginalTransform(Transform actorRoot)
    {
        if (actorRoot == null
            || !deliveryNpcAuthoredTransforms.TryGetValue(
                actorRoot.GetInstanceID(),
                out DeliveryNpcAuthoredTransform authored))
        {
            return;
        }

        if (actorRoot.parent != authored.parent)
        {
            actorRoot.SetParent(authored.parent, false);
        }

        actorRoot.position = authored.worldPosition;
        actorRoot.rotation = authored.worldRotation;
        actorRoot.localScale = authored.localScale;

        if (actorRoot.parent != null)
        {
            actorRoot.SetSiblingIndex(Mathf.Clamp(
                authored.siblingIndex,
                0,
                actorRoot.parent.childCount - 1));
        }
    }

    private void StopDeliveryTargetArray(Transform[] targets)
    {
        if (targets == null)
        {
            return;
        }

        for (int i = 0; i < targets.Length; i++)
        {
            StopDeliveryTargetNPC(targets[i]);
        }
    }

    private void StopDeliveryTargetNPC(Transform target)
    {
        if (target == null)
        {
            return;
        }

        // 你目前的婚禮舞圈如果是靠 DanceCirclePivot 父物件旋轉，
        // 只關 Chapter1CircleDancer 是不夠的；子物件仍會被父物件帶著繞圈。
        // 所以先找出「角色 Root」，再把它從旋轉 Pivot 底下移出去。
        Transform actorRoot = GetDeliveryActorRoot(target);

        // Story and delivery take over at the place this guest actually reached.
        if (actorRoot && actorRoot.TryGetComponent(out Chapter1WeddingGuestPose guest) && guest.HasWeddingWalk)
            RememberWeddingPlace(actorRoot);
        RestoreDeliveryTaskNpcOriginalTransform(actorRoot);

        if (detachDeliveryTargetsFromDancePivot && actorRoot != null)
        {
            DetachActorFromDancePivot(actorRoot);
        }

        Transform searchRoot = actorRoot != null ? actorRoot : target;

        // 關掉角色自己身上的繞圈元件。
        Chapter1CircleDancer[] childDancers =
            searchRoot.GetComponentsInChildren<Chapter1CircleDancer>(true);

        for (int i = 0; i < childDancers.Length; i++)
        {
            Chapter1CircleDancer dancer = childDancers[i];
            if (dancer == null)
            {
                continue;
            }

            dancer.SetDancing(false);
            dancer.enabled = false;
        }

        Chapter1CircleDancer parentDancer =
            searchRoot.GetComponentInParent<Chapter1CircleDancer>();

        if (parentDancer != null)
        {
            parentDancer.SetDancing(false);
            parentDancer.enabled = false;
        }

        DisableDeliveryNpcBehaviour<Chapter1HandHoldIK>(searchRoot);
        DisableDeliveryNpcBehaviour<Chapter1FaceFire>(searchRoot);
        DisableDeliveryNpcBehaviour<Chapter1WeddingFaceCenter>(searchRoot);
        DisableDeliveryNpcBehaviour<Chapter1WeddingLimbDance>(searchRoot);

        // 切回 Idle。
        Animator[] animators = searchRoot.GetComponentsInChildren<Animator>(true);

        if (animators.Length == 0)
        {
            Animator parentAnimator = searchRoot.GetComponentInParent<Animator>();
            if (parentAnimator != null)
            {
                animators = new Animator[] { parentAnimator };
            }
        }

        string idleState =
            string.IsNullOrWhiteSpace(deliveryTargetIdleStateName)
                ? "Idle"
                : deliveryTargetIdleStateName.Trim();

        int idleHash = Animator.StringToHash(idleState);

        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null)
            {
                continue;
            }

            animator.applyRootMotion = false;

            if (animator.runtimeAnimatorController != null)
            {
                if (animator.HasState(0, idleHash))
                {
                    animator.CrossFade(idleHash, 0.08f, 0);
                }
                else
                {
                    Debug.LogWarning(
                        "[Chapter1] 任務 NPC " + searchRoot.name
                        + " 的 Animator 找不到 Idle State："
                        + idleState);
                }
            }
        }

        EnsureDeliveryTargetGrounding(searchRoot, animators);
    }

    private void EnsureDeliveryTargetGrounding(
        Transform actorRoot,
        Animator[] animators)
    {
        if (actorRoot == null)
        {
            return;
        }

        Animator fallbackAnimator = animators != null && animators.Length > 0
            ? animators[0]
            : null;
        Animator groundingAnimator = GetBestWeddingAnimator(
            actorRoot,
            fallbackAnimator);
        Chapter1NpcGrounding[] grounders =
            actorRoot.GetComponentsInChildren<Chapter1NpcGrounding>(true);
        Chapter1NpcGrounding grounder =
            actorRoot.GetComponent<Chapter1NpcGrounding>();
        if (grounder == null)
        {
            grounder = actorRoot.gameObject.AddComponent<Chapter1NpcGrounding>();
        }

        for (int i = 0; i < grounders.Length; i++)
        {
            if (grounders[i] != null && grounders[i] != grounder)
            {
                grounders[i].enabled = false;
            }
        }

        grounder.Configure(groundingAnimator, guidedGroundLayers);
        grounder.footClearance = 0.018f;
        grounder.groundProbeUp = 8f;
        grounder.groundProbeDown = 30f;
        grounder.hardSnapThreshold = 0.08f;
        grounder.followSpeed = 32f;
        grounder.maximumCorrection = 20f;
        grounder.enabled = true;
        grounder.SnapImmediately();

        if (!weddingNpcGrounders.Contains(grounder))
        {
            weddingNpcGrounders.Add(grounder);
        }
    }

    private void DisableDeliveryNpcBehaviour<T>(Transform searchRoot)
        where T : Behaviour
    {
        if (searchRoot == null)
        {
            return;
        }

        T[] behaviours = searchRoot.GetComponentsInChildren<T>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] != null)
            {
                behaviours[i].enabled = false;
            }
        }
    }

    private Transform GetDeliveryActorRoot(Transform target)
    {
        if (target == null)
        {
            return null;
        }

        // 如果拖到 Model / Armature / Mesh，也盡量往上找到完整角色。
        Transform current = target;
        Transform best = target;

        while (current.parent != null)
        {
            Transform parent = current.parent;
            string parentName = parent.name.ToLowerInvariant();

            if (IsDancePivotTransform(parent))
            {
                // current 就是 Dance Pivot 底下的角色 Root。
                return current;
            }

            // 遇到明顯的場景總群組就不要再往上吃。
            if (parentName.Contains("weddingnpcgroup")
                || parentName.Contains("npcgroup")
                || parentName.Contains("villagergroup")
                || parentName.Contains("crowdgroup"))
            {
                return current;
            }

            best = current;
            current = parent;
        }

        // 沒找到 Pivot 時，優先使用 Animator 所在的角色層級。
        Animator childAnimator = target.GetComponentInChildren<Animator>(true);
        if (childAnimator != null)
        {
            Transform animatorTransform = childAnimator.transform;
            Transform actor = animatorTransform;

            while (actor.parent != null
                && !IsDancePivotTransform(actor.parent)
                && actor.parent.GetComponentInParent<Animator>() == null)
            {
                actor = actor.parent;
            }

            return actor;
        }

        Animator parentAnimator = target.GetComponentInParent<Animator>();
        if (parentAnimator != null)
        {
            return parentAnimator.transform;
        }

        return best;
    }

    private bool IsDancePivotTransform(Transform candidate)
    {
        if (candidate == null)
        {
            return false;
        }

        if (danceCenter != null && candidate == danceCenter)
        {
            return true;
        }

        string n = candidate.name.ToLowerInvariant();

        return n.Contains("dancecirclepivot")
            || n.Contains("dancepivot")
            || n.Contains("circlepivot")
            || (n.Contains("dance") && n.Contains("pivot"))
            || (n.Contains("舞") && n.Contains("圈"));
    }

    private void DetachActorFromDancePivot(Transform actorRoot)
    {
        if (actorRoot == null || actorRoot.parent == null)
        {
            return;
        }

        Transform parent = actorRoot.parent;

        // 往上找旋轉舞圈 Pivot。
        Transform pivot = null;
        Transform cursor = parent;

        while (cursor != null)
        {
            if (IsDancePivotTransform(cursor))
            {
                pivot = cursor;
                break;
            }

            // 不要一路爬到整個場景根節點。
            if (cursor.parent == null)
            {
                break;
            }

            cursor = cursor.parent;
        }

        if (pivot == null)
        {
            return;
        }

        // 把角色移到 Pivot 的上一層；true 會保留世界座標/旋轉/縮放，
        // 所以角色不會瞬移。
        Transform newParent = pivot.parent;
        actorRoot.SetParent(newParent, true);

        Debug.Log(
            "[Chapter1] 任務 NPC 已離開舞圈 Pivot："
            + actorRoot.name
            + "，不再跟著 "
            + pivot.name
            + " 繞圈。");
    }

    private void SetWeddingCrowdDancing(bool enabled)
    {
        for (int i = weddingCrowdDancers.Count - 1; i >= 0; i--)
        {
            Chapter1CircleDancer dancer = weddingCrowdDancers[i];
            if (dancer == null)
            {
                weddingCrowdDancers.RemoveAt(i);
                continue;
            }

            if (enabled && keepDeliveryTargetsStationary && IsDeliveryTaskNPC(dancer.transform))
            {
                dancer.SetDancing(false);
                dancer.enabled = false;
                continue;
            }

            dancer.enabled = true;
            dancer.SetDancing(enabled);
        }
    }

    private bool IsDeliveryTaskNPC(Transform candidate)
    {
        return TransformBelongsToAnyDeliveryTarget(candidate, wineDeliveryTargets)
            || TransformBelongsToAnyDeliveryTarget(candidate, foodDeliveryTargets);
    }

    private bool TransformBelongsToAnyDeliveryTarget(Transform candidate, Transform[] targets)
    {
        if (candidate == null || targets == null)
        {
            return false;
        }

        for (int i = 0; i < targets.Length; i++)
        {
            Transform target = targets[i];
            if (target == null)
            {
                continue;
            }

            Transform actorRoot = GetDeliveryActorRoot(target);
            if (actorRoot == null)
            {
                actorRoot = target;
            }

            if (candidate == actorRoot
                || candidate.IsChildOf(actorRoot)
                || actorRoot.IsChildOf(candidate))
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerator CrossfadeStoryMusic(
        AudioSource from,
        AudioSource to,
        float seconds,
        float targetVolume)
    {
        float duration = Mathf.Max(0.05f, seconds);
        float fromStartVolume = from != null ? from.volume : 0f;
        float toTargetVolume = Mathf.Clamp01(targetVolume);

        if (to != null)
        {
            to.loop = true;
            to.playOnAwake = false;
            to.volume = 0f;

            if (!to.isPlaying)
            {
                to.Play();
            }
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));

            if (from != null)
            {
                from.volume = Mathf.Lerp(fromStartVolume, 0f, t);
            }

            if (to != null)
            {
                to.volume = Mathf.Lerp(0f, toTargetVolume, t);
            }

            yield return null;
        }

        if (from != null)
        {
            from.Stop();
            from.volume = fromStartVolume;
        }

        if (to != null)
        {
            to.volume = toTargetVolume;
        }
    }

    private IEnumerator PoliceSequenceRoutine()
    {
        SetPlayerControl(false);
        EnsurePoliceActorsForIntrusion();
        SelectNearbyIncidentFemale();
        PrepareIncidentVictimForPoliceSequence();
        EnsureCinematicActorGrounding(primaryPoliceActor, true);
        EnsureCinematicActorGrounding(secondaryPoliceActor, true);
        EnsureCinematicActorGrounding(femaleVillagerActor, true);
        SetMission("");

        if (IsNewPoliceScene())
        {
            yield return StableWeddingPoliceEntrance();
        }
        else
        {
            if (hardCutWeddingAudioOnPolice)
            {
                if (weddingAmbience) weddingAmbience.Stop();
                if (weddingVocals) weddingVocals.Stop();
                if (cinematicStoryPlaying) yield return new WaitForSeconds(Mathf.Max(0f, cinematicSilenceBeatSeconds));
            }
            StartTensionAudioAndStopDrums();
            yield return MovePlayerToWitnessPoint();
            CapturePoliceWitnessViewPose();
            yield return new WaitForSeconds(0.35f);

            if (animatePoliceEntranceWithoutTimeline)
            {
                yield return AnimatePoliceEntranceFallback();
            }
            else if (policeEnterTimeline != null)
            {
                PlayDirector(policeEnterTimeline);
                yield return WaitForDirector(policeEnterTimeline, 8f);
            }
            else
            {
                yield return new WaitForSeconds(3f);
            }

            // 天空俯視慢慢壓低後，切到第一名日警正面近景說第一句台詞。
            yield return CinematicPoliceFrontRevealAndFirstLine();

        }

        if (IsNewPoliceScene())
        {
            yield return WeddingCupAndConfrontation();
        }
        else if (useFallbackIncidentAnimation)
        {
            if (useCeremonyCupCloseUp && ceremonyCup != null)
            {
                yield return CinematicCupCloseUpAndShoveVillagerFallback();
            }
            else
            {
                yield return CinematicPanTo(
                    ceremonyCup != null ? ceremonyCup : shovedVillagerActor,
                    policeCameraPanSeconds * 0.8f);

                yield return KnockCupAndShoveVillagerFallback();
            }
        }
        else
        {
            yield return CinematicPanTo(shovedVillagerActor, policeCameraPanSeconds * 0.8f);
        }

        if (IsNewPoliceScene())
        {
            yield return DoorwayIncidentRoutine();
            yield break;
        }

        yield return PlayCinematicSpeakerLine(groomActor, "族人", WeddingGuestProtest, null,
            leaderQuestionSeconds, groomReplyVolumeScale);
        Transform harassingPolice = secondaryPoliceActor != null ? secondaryPoliceActor : primaryPoliceActor;
        if (femaleVillagerActor != null && harassingPolice != null)
        {
            if (frameHarassmentFromOutsideCrowd)
            {
                yield return CinematicFrameIncidentActors(
                    harassingPolice,
                    femaleVillagerActor,
                    policeCameraPanSeconds);
            }
            else
            {
                yield return CinematicPanTo(femaleVillagerActor, policeCameraPanSeconds);
            }
            yield return CinematicExtraHold();

            float harassmentDistance = GetIncidentPersonalSpace(
                harassingPolice,
                femaleVillagerActor,
                0.32f,
                0.58f);
            harassmentDistance = Mathf.Clamp(harassmentDistance, 0.58f, 1.05f);
            yield return PoliceJogToVictimRoutine(
                harassingPolice,
                femaleVillagerActor,
                harassmentDistance,
                Mathf.Max(policeApproachWomanSeconds, policeJogToWomanSeconds));
            EnsureCinematicActorGrounding(femaleVillagerActor, true);
            StageHarassmentPair(harassingPolice, femaleVillagerActor);
            float struggleStartedAt = Time.time;
            BeginHarassmentPerformance(harassingPolice, femaleVillagerActor);
            PlayPoliceEventClip(struggleClip);
            yield return new WaitForSeconds(0.45f);

            Vector3 rightCorner = GetIncidentRightCornerPosition(
                femaleVillagerActor.position);
            float cornerTravelDistance = GetFlatDistance(
                femaleVillagerActor.position,
                rightCorner);
            float cornerTravelSeconds = Mathf.Max(
                harassmentCornerTravelSeconds,
                cornerTravelDistance / 9f);
            yield return DragVictimWithFixedWitnessCameraRoutine(
                harassingPolice,
                femaleVillagerActor,
                rightCorner,
                cornerTravelSeconds);

            // The plea comes only after the officer has visibly dragged her
            // out of the dancers and into the right-side corner.
            yield return PlayCinematicSpeakerLine(
                femaleVillagerActor,
                "女性族人",
                "放開我！",
                femaleResistVoice,
                2.5f);
            float requiredStruggleSeconds = Mathf.Max(
                3f,
                Mathf.Max(struggleBeforeChoiceSeconds, harassmentHoldSeconds));
            float remainingStruggleSeconds = requiredStruggleSeconds
                - (Time.time - struggleStartedAt);
            if (remainingStruggleSeconds > 0f)
            {
                yield return new WaitForSeconds(remainingStruggleSeconds);
            }
        }


        // 選項出現前，必須讓玩家清楚看到警察正抓住並壓制女性族人。
        if (harassingPolice != null && femaleVillagerActor != null)
        {
            StageHarassmentPairForWitness(
                harassingPolice,
                femaleVillagerActor);
            BeginHarassmentPerformance(
                harassingPolice,
                femaleVillagerActor);
            ApplyDistantHarassmentFieldOfView(
                harassingPolice,
                femaleVillagerActor);
            yield return CinematicFrameIncidentActorsFromWitness(
                harassingPolice,
                femaleVillagerActor,
                Mathf.Max(0.3f, policeCameraPanSeconds * 0.6f),
                true);
        }
        else
        {
            Transform choiceTarget = choiceFocusPoint != null
                ? choiceFocusPoint.transform
                : (groomActor != null ? groomActor : primaryPoliceActor);
            yield return CinematicPanTo(choiceTarget, policeCameraPanSeconds * 0.85f);
        }

        yield return new WaitForSeconds(Mathf.Max(0.2f, policeCameraPanSeconds * 0.35f));

        ShowConflictChoice();
    }

    private IEnumerator CinematicFrameIncidentActors(
        Transform firstActor,
        Transform secondActor,
        float seconds,
        bool keepOccludersHidden = false,
        float framingDistanceScale = 1f)
    {
        RestoreIncidentShotOccluders();
        if (incidentCameraView == null)
        {
            incidentCameraView = GetPlayerViewTransform();
        }
        if (incidentCameraView == null || firstActor == null)
        {
            yield return CinematicPanTo(secondActor != null ? secondActor : firstActor, seconds);
            yield break;
        }

        Vector3 startPosition = incidentCameraView.position;
        Quaternion startRotation = incidentCameraView.rotation;
        if (incidentCameraPoseLock == null)
        {
            incidentCameraTrackedPoseDrivers = DisableCameraTrackedPoseDrivers(incidentCameraView);
            incidentCameraPoseLock = BeginCinematicCameraPoseLock(incidentCameraView);
            incidentHiddenHandRenderers = HidePlayerHandRenderers(
                out incidentHiddenHandRendererStates);
        }

        Vector3 focus;
        float verticalExtent;
        float stableFrameDistance;
        GetStableIncidentFrame(
            firstActor,
            secondActor,
            incidentCameraMinimumDistance,
            out focus,
            out verticalExtent,
            out stableFrameDistance);
        Vector3 outward = focus - GetFireCenterPosition();
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = startPosition - focus;
            outward.y = 0f;
        }
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = -firstActor.forward;
        }
        outward.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;

        float framingDistance = Mathf.Max(
            3.2f,
            stableFrameDistance * Mathf.Max(0.55f, framingDistanceScale));
        Vector3 preferredDirection = (
            outward + side * incidentCameraSideRatio).normalized;
        Vector3 desiredPosition = GetDirectIncidentCameraPosition(
            focus,
            firstActor,
            secondActor,
            preferredDirection,
            framingDistance,
            verticalExtent);
        HideIncidentShotOccluders(
            desiredPosition,
            focus,
            firstActor,
            secondActor,
            Mathf.Max(12f, verticalExtent * 8f));
        Quaternion desiredRotation = Quaternion.LookRotation(
            (focus - desiredPosition).normalized,
            Vector3.up);

        float duration = Mathf.Max(0.2f, seconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            SetCinematicCameraPose(
                incidentCameraView,
                incidentCameraPoseLock,
                Vector3.Lerp(startPosition, desiredPosition, t),
                Quaternion.Slerp(startRotation, desiredRotation, t));
            yield return null;
        }

        SetCinematicCameraPose(
            incidentCameraView,
            incidentCameraPoseLock,
            desiredPosition,
            desiredRotation);

        if (!keepOccludersHidden)
        {
            RestoreIncidentShotOccluders();
        }
    }

    private IEnumerator CinematicFrameIncidentActorsFromWitness(
        Transform firstActor,
        Transform secondActor,
        float seconds,
        bool keepOccludersHidden)
    {
        RestoreIncidentShotOccluders();
        if (!hasPoliceWitnessViewPose)
        {
            CapturePoliceWitnessViewPose();
        }
        if (incidentCameraView == null)
        {
            incidentCameraView = GetPlayerViewTransform();
        }
        if (incidentCameraView == null || firstActor == null || !hasPoliceWitnessViewPose)
        {
            yield return CinematicFrameIncidentActors(
                firstActor,
                secondActor,
                seconds,
                keepOccludersHidden,
                0.72f);
            yield break;
        }

        if (incidentCameraPoseLock == null)
        {
            incidentCameraTrackedPoseDrivers = DisableCameraTrackedPoseDrivers(incidentCameraView);
            incidentCameraPoseLock = BeginCinematicCameraPoseLock(incidentCameraView);
            incidentHiddenHandRenderers = HidePlayerHandRenderers(
                out incidentHiddenHandRendererStates);
        }

        GetStableIncidentFrame(
            firstActor,
            secondActor,
            incidentCameraMinimumDistance,
            out Vector3 focus,
            out float verticalExtent,
            out float ignoredDistance);
        // Aim below the grip so both upper bodies and the grabbing arm remain
        // visible above the choice panel while the witness position stays fixed.
        focus.y -= verticalExtent * 0.68f;
        Vector3 witnessPosition = policeWitnessViewPosition;
        Vector3 lookDirection = focus - witnessPosition;
        Quaternion witnessRotation = lookDirection.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(lookDirection.normalized, Vector3.up)
            : policeWitnessViewRotation;
        HideIncidentShotOccluders(
            witnessPosition,
            focus,
            firstActor,
            secondActor,
            Mathf.Max(12f, verticalExtent * 8f));

        Vector3 startPosition = incidentCameraView.position;
        Quaternion startRotation = incidentCameraView.rotation;
        float duration = Mathf.Max(0.2f, seconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            SetCinematicCameraPose(
                incidentCameraView,
                incidentCameraPoseLock,
                Vector3.Lerp(startPosition, witnessPosition, progress),
                Quaternion.Slerp(startRotation, witnessRotation, progress));
            yield return null;
        }

        SetCinematicCameraPose(
            incidentCameraView,
            incidentCameraPoseLock,
            witnessPosition,
            witnessRotation);
        if (!keepOccludersHidden)
        {
            RestoreIncidentShotOccluders();
        }
    }

    private Vector3 GetDirectIncidentCameraPosition(
        Vector3 focus,
        Transform firstActor,
        Transform secondActor,
        Vector3 viewingDirection,
        float distance,
        float verticalExtent)
    {
        viewingDirection.y = 0f;
        if (viewingDirection.sqrMagnitude < 0.01f)
        {
            viewingDirection = Vector3.back;
        }

        viewingDirection.Normalize();
        float safeDistance = Mathf.Max(2.2f, distance);
        float cameraLift = Mathf.Clamp(verticalExtent * 0.12f, 0.12f, 0.42f);
        float[] yawOffsets = { 0f, -18f, 18f, -34f, 34f, -52f, 52f, -68f, 68f };
        float[] distanceScales = { 1f, 1.14f };
        Vector3 fallback = focus + viewingDirection * safeDistance + Vector3.up * cameraLift;

        for (int distanceIndex = 0; distanceIndex < distanceScales.Length; distanceIndex++)
        {
            for (int yawIndex = 0; yawIndex < yawOffsets.Length; yawIndex++)
            {
                Vector3 direction = Quaternion.AngleAxis(
                    yawOffsets[yawIndex],
                    Vector3.up) * viewingDirection;
                Vector3 candidate = focus
                    + direction * (safeDistance * distanceScales[distanceIndex])
                    + Vector3.up * cameraLift;
                if (IsIncidentCameraPositionClear(
                    candidate,
                    focus,
                    firstActor,
                    secondActor,
                    Mathf.Max(0.8f, verticalExtent)))
                {
                    return candidate;
                }
            }
        }

        return fallback;
    }

    private void GetStableIncidentFrame(
        Transform firstActor,
        Transform secondActor,
        float minimumDistance,
        out Vector3 focus,
        out float verticalExtent,
        out float framingDistance)
    {
        Vector3 firstPosition = firstActor != null
            ? firstActor.position
            : (secondActor != null ? secondActor.position : Vector3.zero);
        Vector3 secondPosition = secondActor != null
            ? secondActor.position
            : firstPosition;
        Vector3 rootCenter = (firstPosition + secondPosition) * 0.5f;
        float minimumY = Mathf.Min(firstPosition.y, secondPosition.y);
        float maximumY = minimumY;
        bool hasVerticalSpan = TryGetStableActorVerticalSpan(
            firstActor,
            out float firstMinimumY,
            out float firstMaximumY);
        if (hasVerticalSpan)
        {
            minimumY = firstMinimumY;
            maximumY = firstMaximumY;
        }
        if (TryGetStableActorVerticalSpan(
            secondActor,
            out float secondMinimumY,
            out float secondMaximumY))
        {
            minimumY = hasVerticalSpan
                ? Mathf.Min(minimumY, secondMinimumY)
                : secondMinimumY;
            maximumY = hasVerticalSpan
                ? Mathf.Max(maximumY, secondMaximumY)
                : secondMaximumY;
            hasVerticalSpan = true;
        }

        float fallbackScale = Mathf.Max(
            1f,
            Mathf.Max(
                GetLargestAbsoluteScale(firstActor),
                GetLargestAbsoluteScale(secondActor)));
        float fallbackStandingHeight = Mathf.Max(2.5f, fallbackScale * 0.88f);
        float standingHeight = hasVerticalSpan
            ? Mathf.Clamp(
                maximumY - minimumY,
                fallbackStandingHeight * 0.72f,
                fallbackStandingHeight * 1.55f)
            : fallbackStandingHeight;
        if (!hasVerticalSpan)
        {
            maximumY = minimumY + standingHeight;
        }
        float actorSeparation = Vector3.Distance(
            Vector3.ProjectOnPlane(firstPosition, Vector3.up),
            Vector3.ProjectOnPlane(secondPosition, Vector3.up));

        focus = new Vector3(
            rootCenter.x,
            minimumY + standingHeight * 0.5f,
            rootCenter.z);
        verticalExtent = standingHeight * 0.5f;

        Bounds stableBounds = new Bounds(
            focus,
            new Vector3(
                Mathf.Max(1.15f, actorSeparation + 1.05f),
                standingHeight,
                Mathf.Max(0.9f, actorSeparation * 0.65f + 0.75f)));
        framingDistance = Mathf.Clamp(
            GetPoliceFramingDistance(
                incidentCameraView != null ? incidentCameraView : GetPlayerViewTransform(),
                stableBounds,
                Mathf.Max(3.5f, minimumDistance),
                1.16f),
            Mathf.Max(3.5f, minimumDistance),
            Mathf.Max(
                Mathf.Max(3.5f, minimumDistance),
                standingHeight * 2.4f + actorSeparation * 0.7f));
    }

    private bool TryGetStableActorVerticalSpan(
        Transform actor,
        out float minimumY,
        out float maximumY)
    {
        minimumY = 0f;
        maximumY = 0f;
        if (actor == null)
        {
            return false;
        }

        Animator humanoid = actor.GetComponentInChildren<Animator>(true);
        if (humanoid != null && humanoid.isHuman && humanoid.avatar != null && humanoid.avatar.isValid)
        {
            Transform head = humanoid.GetBoneTransform(HumanBodyBones.Head);
            Transform hips = humanoid.GetBoneTransform(HumanBodyBones.Hips);
            Transform leftFoot = humanoid.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = humanoid.GetBoneTransform(HumanBodyBones.RightFoot);
            if (head != null && hips != null)
            {
                float feetY = actor.position.y;
                bool hasFoot = false;
                if (leftFoot != null)
                {
                    feetY = leftFoot.position.y;
                    hasFoot = true;
                }
                if (rightFoot != null)
                {
                    feetY = hasFoot ? Mathf.Min(feetY, rightFoot.position.y) : rightFoot.position.y;
                    hasFoot = true;
                }

                float torsoLength = Mathf.Max(0.15f, Vector3.Distance(head.position, hips.position));
                float estimatedHeadTop = head.position.y + torsoLength * 0.18f;
                float bodyHeight = estimatedHeadTop - feetY;
                if (bodyHeight > 0.65f && bodyHeight < 4.5f)
                {
                    minimumY = feetY;
                    maximumY = estimatedHeadTop;
                    return true;
                }
            }
        }

        float scaleReference = Mathf.Max(1f, GetLargestAbsoluteScale(actor));
        float maximumVerticalOffset = Mathf.Max(4f, scaleReference * 2.5f);
        bool found = false;
        SkinnedMeshRenderer[] renderers =
            actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int rendererIndex = 0;
            rendererIndex < renderers.Length;
            rendererIndex++)
        {
            SkinnedMeshRenderer renderer = renderers[rendererIndex];
            if (renderer == null
                || !renderer.enabled
                || !renderer.gameObject.activeInHierarchy)
            {
                continue;
            }

            Transform[] bones = renderer.bones;
            for (int boneIndex = 0; boneIndex < bones.Length; boneIndex++)
            {
                Transform bone = bones[boneIndex];
                if (bone == null)
                {
                    continue;
                }

                float boneY = bone.position.y;
                if (float.IsNaN(boneY)
                    || float.IsInfinity(boneY)
                    || Mathf.Abs(boneY - actor.position.y) > maximumVerticalOffset)
                {
                    continue;
                }

                if (!found)
                {
                    minimumY = boneY;
                    maximumY = boneY;
                    found = true;
                }
                else
                {
                    minimumY = Mathf.Min(minimumY, boneY);
                    maximumY = Mathf.Max(maximumY, boneY);
                }
            }
        }

        return found && maximumY - minimumY > scaleReference * 0.2f;
    }

    private static float GetLargestAbsoluteScale(Transform actor)
    {
        if (actor == null)
        {
            return 1f;
        }

        Vector3 scale = actor.lossyScale;
        return Mathf.Max(
            Mathf.Abs(scale.x),
            Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
    }

    private float GetActorStandingHeight(Transform actor)
    {
        if (TryGetStableActorVerticalSpan(actor, out float minimumY, out float maximumY))
        {
            return Mathf.Clamp(maximumY - minimumY, 1f, 30f);
        }

        return Mathf.Clamp(GetLargestAbsoluteScale(actor) * 0.88f, 1.4f, 30f);
    }

    private float GetIncidentPersonalSpace(
        Transform firstActor,
        Transform secondActor,
        float standingHeightRatio,
        float minimumDistance)
    {
        GetStableIncidentFrame(
            firstActor,
            secondActor,
            minimumDistance,
            out Vector3 ignoredFocus,
            out float verticalExtent,
            out float ignoredFramingDistance);
        return Mathf.Max(
            minimumDistance,
            verticalExtent * 2f * Mathf.Max(0.1f, standingHeightRatio));
    }

    private Vector3 FindClearIncidentCameraPosition(
        Vector3 focus,
        Transform firstActor,
        Transform secondActor,
        Vector3 preferredDirection,
        float distance,
        float verticalExtent)
    {
        preferredDirection.y = 0f;
        if (preferredDirection.sqrMagnitude < 0.01f)
        {
            preferredDirection = Vector3.back;
        }
        preferredDirection.Normalize();

        float safeDistance = Mathf.Max(2f, distance);
        float extent = Mathf.Max(0.8f, verticalExtent);
        float[] yawSteps =
        {
            0f, 30f, -30f, 60f, -60f, 90f, -90f,
            120f, -120f, 150f, -150f, 180f
        };
        float[] heightRatios =
        {
            Mathf.Max(0.08f, incidentCameraHeightRatio),
            0.58f,
            0.95f,
            1.35f
        };

        Vector3 fallback = focus
            + preferredDirection * safeDistance
            + Vector3.up * extent;
        fallback = RaiseIncidentCameraAboveSurfaces(
            fallback,
            firstActor,
            secondActor,
            extent);
        for (int heightIndex = 0; heightIndex < heightRatios.Length; heightIndex++)
        {
            for (int yawIndex = 0; yawIndex < yawSteps.Length; yawIndex++)
            {
                Vector3 direction = Quaternion.AngleAxis(
                    yawSteps[yawIndex],
                    Vector3.up) * preferredDirection;
                Vector3 candidate = focus
                    + direction * safeDistance
                    + Vector3.up * (extent * heightRatios[heightIndex]);
                candidate = RaiseIncidentCameraAboveSurfaces(
                    candidate,
                    firstActor,
                    secondActor,
                    extent);
                fallback = candidate;

                if (IsIncidentCameraPositionClear(
                    candidate,
                    focus,
                    firstActor,
                    secondActor,
                    extent))
                {
                    return candidate;
                }
            }
        }

        return fallback;
    }

    private Vector3 RaiseIncidentCameraAboveSurfaces(
        Vector3 cameraPosition,
        Transform firstActor,
        Transform secondActor,
        float verticalExtent)
    {
        float extent = Mathf.Max(0.8f, verticalExtent);
        float allowedSurfaceRise = extent * 3f;
        float probeHeight = Mathf.Max(30f, extent * 6f);
        RaycastHit[] hits = Physics.RaycastAll(
            cameraPosition + Vector3.up * probeHeight,
            Vector3.down,
            probeHeight * 2f,
            ~0,
            QueryTriggerInteraction.Ignore);
        bool foundSurface = false;
        float highestSurfaceY = float.NegativeInfinity;
        Transform player = GetDancePlayerRoot();
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            Collider collider = hit.collider;
            if (collider == null
                || hit.normal.y < 0.35f
                || hit.point.y > cameraPosition.y + allowedSurfaceRise
                || IsIncidentActorCollider(collider, firstActor, secondActor)
                || (player != null
                    && (collider.transform == player
                        || collider.transform.IsChildOf(player))))
            {
                continue;
            }

            if (!foundSurface || hit.point.y > highestSurfaceY)
            {
                highestSurfaceY = hit.point.y;
                foundSurface = true;
            }
        }

        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain terrain = terrains[i];
            if (terrain == null || terrain.terrainData == null)
            {
                continue;
            }

            Vector3 terrainPosition = terrain.transform.position;
            Vector3 terrainSize = terrain.terrainData.size;
            if (cameraPosition.x < terrainPosition.x
                || cameraPosition.x > terrainPosition.x + terrainSize.x
                || cameraPosition.z < terrainPosition.z
                || cameraPosition.z > terrainPosition.z + terrainSize.z)
            {
                continue;
            }

            float terrainY = terrain.SampleHeight(cameraPosition)
                + terrainPosition.y;
            if (terrainY <= cameraPosition.y + allowedSurfaceRise
                && (!foundSurface || terrainY > highestSurfaceY))
            {
                highestSurfaceY = terrainY;
                foundSurface = true;
            }
        }

        if (foundSurface)
        {
            cameraPosition.y = Mathf.Max(
                cameraPosition.y,
                highestSurfaceY + Mathf.Max(0.9f, extent * 0.42f));
        }
        return cameraPosition;
    }

    private bool IsIncidentCameraPositionClear(
        Vector3 cameraPosition,
        Vector3 focus,
        Transform firstActor,
        Transform secondActor,
        float verticalExtent)
    {
        float clearanceRadius = Mathf.Clamp(verticalExtent * 0.035f, 0.16f, 0.55f);
        Collider[] overlaps = Physics.OverlapSphere(
            cameraPosition,
            clearanceRadius,
            ~0,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlaps.Length; i++)
        {
            if (!IsIncidentActorCollider(overlaps[i], firstActor, secondActor))
            {
                return false;
            }
        }

        Vector3 toFocus = focus - cameraPosition;
        float distance = toFocus.magnitude;
        if (distance < 0.2f)
        {
            return false;
        }

        Ray viewRay = new Ray(cameraPosition, toFocus / distance);
        if (incidentOcclusionRenderers == null
            || incidentOcclusionRenderers.Length == 0)
        {
            incidentOcclusionRenderers = Object.FindObjectsByType<Renderer>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
        }
        Transform player = GetDancePlayerRoot();
        for (int i = 0; i < incidentOcclusionRenderers.Length; i++)
        {
            Renderer renderer = incidentOcclusionRenderers[i];
            if (renderer == null
                || !renderer.enabled
                || !renderer.gameObject.activeInHierarchy
                || renderer is ParticleSystemRenderer
                || renderer is LineRenderer
                || renderer is TrailRenderer
                || IsIncidentActorTransform(
                    renderer.transform,
                    firstActor,
                    secondActor)
                || (player != null
                    && (renderer.transform == player
                        || renderer.transform.IsChildOf(player))))
            {
                continue;
            }

            Bounds rendererBounds = renderer.bounds;
            Vector3 boundsSize = rendererBounds.size;
            float largestDimension = Mathf.Max(
                boundsSize.x,
                Mathf.Max(boundsSize.y, boundsSize.z));
            if (boundsSize.sqrMagnitude < 0.0001f
                || largestDimension > Mathf.Max(200f, distance * 8f))
            {
                continue;
            }
            rendererBounds.Expand(clearanceRadius * 2f);
            if (rendererBounds.Contains(cameraPosition)
                || (rendererBounds.IntersectRay(viewRay, out float entryDistance)
                    && entryDistance > clearanceRadius
                    && entryDistance < distance - clearanceRadius))
            {
                return false;
            }
        }

        RaycastHit[] hits = Physics.RaycastAll(
            cameraPosition,
            toFocus / distance,
            distance - 0.12f,
            ~0,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider collider = hits[i].collider;
            if (collider == null
                || IsIncidentActorCollider(collider, firstActor, secondActor))
            {
                continue;
            }

            if (player != null
                && (collider.transform == player
                    || collider.transform.IsChildOf(player)))
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private void HideIncidentShotOccluders(
        Vector3 cameraPosition,
        Vector3 focus,
        Transform firstActor,
        Transform secondActor,
        float maximumDimension)
    {
        RestoreIncidentShotOccluders();

        Vector3 toFocus = focus - cameraPosition;
        float distance = toFocus.magnitude;
        if (distance < 0.2f)
        {
            return;
        }

        if (incidentOcclusionRenderers == null
            || incidentOcclusionRenderers.Length == 0)
        {
            incidentOcclusionRenderers = Object.FindObjectsByType<Renderer>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
        }

        Transform player = GetDancePlayerRoot();
        Ray viewRay = new Ray(cameraPosition, toFocus / distance);
        float safeMaximumDimension = Mathf.Max(4f, maximumDimension);
        for (int i = 0; i < incidentOcclusionRenderers.Length; i++)
        {
            Renderer renderer = incidentOcclusionRenderers[i];
            if (renderer == null
                || !renderer.enabled
                || !renderer.gameObject.activeInHierarchy
                || renderer is ParticleSystemRenderer
                || renderer is LineRenderer
                || renderer is TrailRenderer
                || IsIncidentActorTransform(renderer.transform, firstActor, secondActor)
                || (player != null
                    && (renderer.transform == player
                        || renderer.transform.IsChildOf(player))))
            {
                continue;
            }

            Bounds rendererBounds = renderer.bounds;
            Vector3 size = rendererBounds.size;
            float largestDimension = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (size.sqrMagnitude < 0.0001f
                || largestDimension > safeMaximumDimension)
            {
                continue;
            }

            rendererBounds.Expand(0.12f);
            if (rendererBounds.Contains(cameraPosition)
                || (rendererBounds.IntersectRay(viewRay, out float entryDistance)
                    && entryDistance > 0.05f
                    && entryDistance < distance - 0.08f))
            {
                renderer.enabled = false;
                incidentShotHiddenRenderers.Add(renderer);
            }
        }
    }

    private void RestoreIncidentShotOccluders()
    {
        for (int i = 0; i < incidentShotHiddenRenderers.Count; i++)
        {
            Renderer renderer = incidentShotHiddenRenderers[i];
            if (renderer != null)
            {
                renderer.enabled = true;
            }
        }

        incidentShotHiddenRenderers.Clear();
    }

    private static bool IsIncidentActorTransform(
        Transform candidate,
        Transform firstActor,
        Transform secondActor)
    {
        return candidate != null
            && (firstActor != null
                && (candidate == firstActor
                    || candidate.IsChildOf(firstActor))
                || secondActor != null
                && (candidate == secondActor
                    || candidate.IsChildOf(secondActor)));
    }

    private static bool IsIncidentActorCollider(
        Collider collider,
        Transform firstActor,
        Transform secondActor)
    {
        if (collider == null)
        {
            return false;
        }

        return IsIncidentActorTransform(
            collider.transform,
            firstActor,
            secondActor);
    }

    private IEnumerator CinematicPoliceFrontRevealAndFirstLine()
    {
        RestoreIncidentShotOccluders();

        if (!usePoliceFrontReveal
            || !usePoliceCinematicCamera
            || primaryPoliceActor == null)
        {
            yield return CinematicPanTo(
                primaryPoliceActor,
                policeCameraPanSeconds);

            yield return CinematicExtraHold();

            yield return PlayPoliceVoicedLine(
                "日警",
                WeddingPoliceInsult,
                null,
                4f);

            yield break;
        }

        Transform playerView = GetPlayerViewTransform();
        if (playerView == null)
        {
            yield return PlayPoliceVoicedLine(
                "日警",
                WeddingPoliceInsult,
                null,
                4f);

            yield break;
        }

        Vector3 originalPosition = playerView.position;
        Quaternion originalRotation = playerView.rotation;
        Vector3 originalLocalPosition = playerView.localPosition;
        Quaternion originalLocalRotation = playerView.localRotation;

        List<Behaviour> trackedPoseDrivers =
            DisableCameraTrackedPoseDrivers(playerView);
        Chapter1CinematicCameraPoseLock poseLock =
            BeginCinematicCameraPoseLock(playerView);

        Vector3 policeForward =
            Vector3.ProjectOnPlane(
                primaryPoliceActor.forward,
                Vector3.up);

        if (policeForward.sqrMagnitude < 0.01f)
        {
            policeForward =
                Vector3.ProjectOnPlane(
                    GetFireCenterPosition() - primaryPoliceActor.position,
                    Vector3.up);
        }

        if (policeForward.sqrMagnitude < 0.01f)
        {
            policeForward = Vector3.forward;
        }

        policeForward.Normalize();

        Vector3 policeRight =
            Vector3.Cross(Vector3.up, policeForward).normalized;

        Vector3 focusPoint = GetPoliceVisualFocusPoint(
            primaryPoliceActor,
            null,
            Mathf.Max(0.8f, policeFrontRevealHeight));

        Bounds primaryPoliceBounds;
        bool hasPrimaryPoliceBounds =
            TryGetPoliceVisualBounds(
                primaryPoliceActor,
                null,
                out primaryPoliceBounds);

        float revealDistance =
            hasPrimaryPoliceBounds
                ? GetPoliceFramingDistance(
                    playerView,
                    primaryPoliceBounds,
                    Mathf.Max(0.8f, policeFrontRevealDistance),
                    1.08f)
                : Mathf.Max(0.8f, policeFrontRevealDistance);

        float policeHeight = hasPrimaryPoliceBounds
            ? Mathf.Max(1f, primaryPoliceBounds.size.y)
            : GetActorStandingHeight(primaryPoliceActor);
        float sideRatio = policeFrontRevealSideOffset
            / Mathf.Max(0.1f, revealDistance);
        Vector3 desiredPosition = GetFrontSpeakerCameraPosition(
            primaryPoliceActor,
            focusPoint,
            (policeForward + policeRight * sideRatio).normalized,
            revealDistance,
            policeHeight);
        HideIncidentShotOccluders(
            desiredPosition,
            focusPoint,
            primaryPoliceActor,
            null,
            Mathf.Max(12f, policeHeight * 5f));

        Vector3 lookDirection =
            focusPoint - desiredPosition;

        Quaternion desiredRotation =
            lookDirection.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(
                    lookDirection.normalized,
                    Vector3.up)
                : originalRotation;

        float moveDuration =
            Mathf.Max(0.05f, policeFrontRevealMoveSeconds);

        float elapsed = 0f;
        while (elapsed < moveDuration)
        {
            elapsed += Time.deltaTime;

            float t =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01(elapsed / moveDuration));

            SetCinematicCameraPose(
                playerView,
                poseLock,
                Vector3.Lerp(
                    originalPosition,
                    desiredPosition,
                    t),
                Quaternion.Slerp(
                    originalRotation,
                    desiredRotation,
                    t));

            yield return null;
        }

        SetCinematicCameraPose(
            playerView,
            poseLock,
            desiredPosition,
            desiredRotation);

        if (policeFrontRevealHoldSeconds > 0f)
        {
            yield return new WaitForSeconds(
                policeFrontRevealHoldSeconds);
        }

        // 第一名日警的第一句話就在正面近景中說完。
        yield return PlayPoliceVoicedLine(
            "日警",
            WeddingPoliceInsult,
            null,
            4f);

        Vector3 closePosition = playerView.position;
        Quaternion closeRotation = playerView.rotation;

        float returnDuration =
            Mathf.Max(0.05f, policeFrontRevealReturnSeconds);

        elapsed = 0f;
        while (elapsed < returnDuration)
        {
            elapsed += Time.deltaTime;

            float t =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01(elapsed / returnDuration));

            SetCinematicCameraPose(
                playerView,
                poseLock,
                Vector3.Lerp(
                    closePosition,
                    originalPosition,
                    t),
                Quaternion.Slerp(
                    closeRotation,
                    originalRotation,
                    t));

            yield return null;
        }

        SetCinematicCameraPose(
            playerView,
            poseLock,
            originalPosition,
            originalRotation);
        EndCinematicCameraPoseLock(poseLock);
        playerView.localPosition = originalLocalPosition;
        playerView.localRotation = originalLocalRotation;

        RestoreCameraTrackedPoseDrivers(trackedPoseDrivers);
        RestoreIncidentShotOccluders();
    }

    private IEnumerator PlayCinematicSpeakerLine(
        Transform speakerActor,
        string speaker,
        string line,
        AudioClip voiceClip,
        float fallbackSeconds,
        float volumeScale = 1f)
    {
        RestoreIncidentShotOccluders();
        Transform view = GetPlayerViewTransform();
        if (!usePoliceCinematicCamera || speakerActor == null || view == null)
        {
            yield return PlayPoliceVoicedLine(
                speaker,
                line,
                voiceClip,
                fallbackSeconds,
                volumeScale, speakerActor: speakerActor);
            yield break;
        }

        Vector3 originalPosition = view.position;
        Quaternion originalRotation = view.rotation;
        Vector3 originalLocalPosition = view.localPosition;
        Quaternion originalLocalRotation = view.localRotation;

        bool usesIncidentLock = view == incidentCameraView && incidentCameraPoseLock != null;
        bool usesEndingLock = view == endingCameraView && endingCameraPoseLock != null;
        Chapter1CinematicCameraPoseLock poseLock = usesIncidentLock
            ? incidentCameraPoseLock
            : (usesEndingLock ? endingCameraPoseLock : null);
        List<Behaviour> trackedPoseDrivers = null;
        Renderer[] hiddenHandRenderers = null;
        bool[] hiddenHandRendererStates = null;
        bool ownsCameraLock = poseLock == null;
        if (ownsCameraLock)
        {
            trackedPoseDrivers = DisableCameraTrackedPoseDrivers(view);
            poseLock = BeginCinematicCameraPoseLock(view);
            hiddenHandRenderers = HidePlayerHandRenderers(out hiddenHandRendererStates);
        }

        float minimumY;
        float maximumY;
        float actorHeight;
        if (TryGetStableActorVerticalSpan(speakerActor, out minimumY, out maximumY))
        {
            actorHeight = Mathf.Max(1f, maximumY - minimumY);
        }
        else
        {
            actorHeight = GetActorStandingHeight(speakerActor);
            minimumY = speakerActor.position.y;
            maximumY = minimumY + actorHeight;
        }

        Vector3 actorForward = Vector3.ProjectOnPlane(speakerActor.forward, Vector3.up);
        if (actorForward.sqrMagnitude < 0.01f)
        {
            actorForward = Vector3.ProjectOnPlane(view.position - speakerActor.position, Vector3.up);
        }
        if (actorForward.sqrMagnitude < 0.01f)
        {
            actorForward = Vector3.forward;
        }
        actorForward.Normalize();

        Vector3 actorRight = Vector3.Cross(Vector3.up, actorForward).normalized;
        Vector3 focusPoint = new Vector3(
            speakerActor.position.x,
            Mathf.Lerp(minimumY, maximumY, 0.72f),
            speakerActor.position.z);
        float shotDistance = Mathf.Clamp(
            actorHeight * 1.12f,
            Mathf.Max(2.1f, actorHeight * 0.9f),
            Mathf.Max(4.4f, actorHeight * 1.3f));
        Vector3 preferredSpeakerDirection = (
            actorForward
            + actorRight * 0.04f).normalized;
        Vector3 desiredPosition = GetFrontSpeakerCameraPosition(
            speakerActor,
            focusPoint,
            preferredSpeakerDirection,
            shotDistance,
            actorHeight);
        HideIncidentShotOccluders(
            desiredPosition,
            focusPoint,
            speakerActor,
            null,
            Mathf.Max(12f, actorHeight * 5f));
        Quaternion desiredRotation = Quaternion.LookRotation(
            (focusPoint - desiredPosition).normalized,
            Vector3.up);

        float moveDuration = Mathf.Max(0.25f, policeCameraPanSeconds * 0.65f);
        float elapsed = 0f;
        while (elapsed < moveDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / moveDuration));
            SetCinematicCameraPose(
                view,
                poseLock,
                Vector3.Lerp(originalPosition, desiredPosition, t),
                Quaternion.Slerp(originalRotation, desiredRotation, t));
            yield return null;
        }

        SetCinematicCameraPose(view, poseLock, desiredPosition, desiredRotation);
        yield return PlayPoliceVoicedLine(
            speaker,
            line,
            voiceClip,
            fallbackSeconds,
            volumeScale, speakerActor: speakerActor);

        Vector3 closePosition = view.position;
        Quaternion closeRotation = view.rotation;
        float returnDuration = Mathf.Max(0.25f, policeTrackingReturnSeconds * 0.55f);
        elapsed = 0f;
        while (elapsed < returnDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / returnDuration));
            SetCinematicCameraPose(
                view,
                poseLock,
                Vector3.Lerp(closePosition, originalPosition, t),
                Quaternion.Slerp(closeRotation, originalRotation, t));
            yield return null;
        }

        SetCinematicCameraPose(view, poseLock, originalPosition, originalRotation);
        if (ownsCameraLock)
        {
            EndCinematicCameraPoseLock(poseLock);
            view.localPosition = originalLocalPosition;
            view.localRotation = originalLocalRotation;
            RestoreCameraTrackedPoseDrivers(trackedPoseDrivers);
            RestorePlayerHandRenderers(hiddenHandRenderers, hiddenHandRendererStates);
        }
        RestoreIncidentShotOccluders();
    }

    private Vector3 GetFrontSpeakerCameraPosition(
        Transform speakerActor,
        Vector3 focusPoint,
        Vector3 frontDirection,
        float distance,
        float actorHeight)
    {
        frontDirection.y = 0f;
        if (frontDirection.sqrMagnitude < 0.01f)
        {
            frontDirection = Vector3.forward;
        }
        frontDirection.Normalize();

        float lift = Mathf.Clamp(actorHeight * 0.04f, 0.06f, 0.16f);
        float[] yawOffsets = { 0f, -14f, 14f, -26f, 26f, -38f, 38f };
        float[] distanceScales = { 1f, 1.18f, 1.36f };
        Vector3 fallback = focusPoint
            + frontDirection * (distance * distanceScales[distanceScales.Length - 1])
            + Vector3.up * lift;

        for (int distanceIndex = 0; distanceIndex < distanceScales.Length; distanceIndex++)
        {
            for (int yawIndex = 0; yawIndex < yawOffsets.Length; yawIndex++)
            {
                Vector3 direction = Quaternion.AngleAxis(
                    yawOffsets[yawIndex],
                    Vector3.up) * frontDirection;
                Vector3 candidate = focusPoint
                    + direction * (distance * distanceScales[distanceIndex])
                    + Vector3.up * lift;
                if (IsIncidentCameraPositionClear(
                    candidate,
                    focusPoint,
                    speakerActor,
                    null,
                    Mathf.Max(0.8f, actorHeight * 0.5f)))
                {
                    return candidate;
                }
            }
        }

        return fallback;
    }

    private IEnumerator CinematicExtraHold()
    {
        if (!cinematicStoryPlaying)
        {
            yield break;
        }

        float seconds = Mathf.Max(0f, cinematicExtraShotHoldSeconds);
        if (seconds > 0f)
        {
            yield return new WaitForSeconds(seconds);
        }
    }

    private IEnumerator CinematicPanTo(Transform target, float seconds)
    {
        if (!usePoliceCinematicCamera || target == null)
        {
            yield break;
        }

        Transform root = GetDancePlayerRoot();
        Transform view = GetPlayerViewTransform();
        if (root == null || view == null)
        {
            yield break;
        }

        Vector3 focusPosition = target.position + Vector3.up * policeCameraLookHeight;
        Vector3 desiredViewDirection = focusPosition - view.position;
        desiredViewDirection.y = 0f;

        Vector3 currentViewDirection = view.forward;
        currentViewDirection.y = 0f;

        if (desiredViewDirection.sqrMagnitude < 0.001f || currentViewDirection.sqrMagnitude < 0.001f)
        {
            yield break;
        }

        Quaternion currentViewYaw = Quaternion.LookRotation(currentViewDirection.normalized, Vector3.up);
        Quaternion desiredViewYaw = Quaternion.LookRotation(desiredViewDirection.normalized, Vector3.up);
        Quaternion yawDelta = desiredViewYaw * Quaternion.Inverse(currentViewYaw);

        Quaternion startRotation = root.rotation;
        Quaternion targetRotation = yawDelta * startRotation;

        float duration = Mathf.Max(0.05f, seconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            root.rotation = Quaternion.Slerp(startRotation, targetRotation, t);
            yield return null;
        }

        root.rotation = targetRotation;

        if (policeCameraHoldSeconds > 0f)
        {
            yield return new WaitForSeconds(policeCameraHoldSeconds);
        }
    }

    private bool HasAnimatorState(Transform actor, string stateName)
    {
        if (actor == null || string.IsNullOrWhiteSpace(stateName))
        {
            return false;
        }

        Animator animator = actor.GetComponentInChildren<Animator>(true);
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            return false;
        }

        return animator.HasState(0, Animator.StringToHash(stateName));
    }

    private void PlayPoliceWalkAnimation(
        Transform actor,
        float normalizedTime,
        float animatorSpeed)
    {
        if (actor == null || string.IsNullOrWhiteSpace(policeWalkStateName))
        {
            return;
        }

        Animator animator = actor.GetComponentInChildren<Animator>(true);
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            return;
        }

        int stateHash = Animator.StringToHash(policeWalkStateName);
        if (!animator.HasState(0, stateHash))
        {
            return;
        }

        animator.applyRootMotion = false;
        animator.speed = Mathf.Max(0.25f, animatorSpeed);
        animator.Play(stateHash, 0, Mathf.Repeat(normalizedTime, 1f));
        animator.Update(0f);
    }

    private void ResetPoliceAnimatorSpeed(Transform actor)
    {
        if (actor == null)
        {
            return;
        }

        Animator animator = actor.GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.speed = 1f;
        }
    }

    private Vector3 GetPoliceAerialCameraPosition(
        Vector3 policeCenter,
        Vector3 pathDirection,
        Vector3 sideDirection)
    {
        return policeCenter
            - pathDirection * Mathf.Max(0.5f, policeAerialBackOffset)
            + sideDirection * policeAerialSideOffset
            + Vector3.up * Mathf.Max(2f, policeAerialHeight);
    }

    private bool TryGetPoliceVisualBounds(
        Transform firstPolice,
        Transform secondPolice,
        out Bounds combinedBounds)
    {
        combinedBounds = new Bounds();
        Transform[] actors = { firstPolice, secondPolice };

        // SkinnedMeshRenderer.bounds can remain at the prefab's previous pose for
        // an off-screen rig. The bones themselves always carry the live pose, so
        // build the cinematic frame from those first.
        bool hasBoneBounds = false;
        for (int actorIndex = 0; actorIndex < actors.Length; actorIndex++)
        {
            Transform actor = actors[actorIndex];
            if (actor == null)
            {
                continue;
            }

            SkinnedMeshRenderer[] skinnedRenderers =
                actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int rendererIndex = 0;
                rendererIndex < skinnedRenderers.Length;
                rendererIndex++)
            {
                SkinnedMeshRenderer skinnedRenderer =
                    skinnedRenderers[rendererIndex];
                if (skinnedRenderer == null
                    || !skinnedRenderer.enabled
                    || !skinnedRenderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Transform[] bones = skinnedRenderer.bones;
                for (int boneIndex = 0; boneIndex < bones.Length; boneIndex++)
                {
                    Transform bone = bones[boneIndex];
                    if (bone == null)
                    {
                        continue;
                    }

                    Vector3 bonePosition = bone.position;
                    if (float.IsNaN(bonePosition.x)
                        || float.IsNaN(bonePosition.y)
                        || float.IsNaN(bonePosition.z)
                        || float.IsInfinity(bonePosition.x)
                        || float.IsInfinity(bonePosition.y)
                        || float.IsInfinity(bonePosition.z))
                    {
                        continue;
                    }

                    if (!hasBoneBounds)
                    {
                        combinedBounds =
                            new Bounds(bonePosition, Vector3.zero);
                        hasBoneBounds = true;
                    }
                    else
                    {
                        combinedBounds.Encapsulate(bonePosition);
                    }
                }
            }
        }

        if (hasBoneBounds && combinedBounds.size.y > 0.1f)
        {
            Vector3 skeletonSize = combinedBounds.size;
            skeletonSize.x = Mathf.Max(skeletonSize.x, skeletonSize.y * 0.24f);
            skeletonSize.z = Mathf.Max(skeletonSize.z, skeletonSize.y * 0.20f);
            combinedBounds.size = skeletonSize;
            return true;
        }

        bool hasBounds = false;

        for (int actorIndex = 0; actorIndex < actors.Length; actorIndex++)
        {
            Transform actor = actors[actorIndex];
            if (actor == null)
            {
                continue;
            }

            Renderer[] renderers = actor.GetComponentsInChildren<Renderer>(true);
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                Renderer actorRenderer = renderers[rendererIndex];
                if (actorRenderer == null
                    || !actorRenderer.enabled
                    || !actorRenderer.gameObject.activeInHierarchy
                    || actorRenderer.bounds.size.sqrMagnitude < 0.0001f)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    combinedBounds = actorRenderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    combinedBounds.Encapsulate(actorRenderer.bounds);
                }
            }
        }

        return hasBounds;
    }

    private Vector3 GetPoliceVisualFocusPoint(
        Transform firstPolice,
        Transform secondPolice,
        float fallbackHeight)
    {
        Bounds combinedBounds;
        if (TryGetPoliceVisualBounds(
            firstPolice,
            secondPolice,
            out combinedBounds))
        {
            return combinedBounds.center;
        }

        Vector3 rootCenter =
            firstPolice != null && secondPolice != null
                ? (firstPolice.position + secondPolice.position) * 0.5f
                : (firstPolice != null
                    ? firstPolice.position
                    : (secondPolice != null
                        ? secondPolice.position
                        : Vector3.zero));
        return rootCenter + Vector3.up * Mathf.Max(0.5f, fallbackHeight);
    }

    private float GetPoliceFramingDistance(
        Transform playerView,
        Bounds visualBounds,
        float minimumDistance,
        float padding)
    {
        Camera viewCamera =
            playerView != null
                ? playerView.GetComponent<Camera>()
                : null;

        float verticalFov = viewCamera != null
            ? Mathf.Clamp(viewCamera.fieldOfView, 25f, 100f)
            : 60f;
        float aspect = viewCamera != null && viewCamera.aspect > 0.1f
            ? viewCamera.aspect
            : (16f / 9f);

        float halfVerticalRadians = verticalFov * 0.5f * Mathf.Deg2Rad;
        float halfHorizontalRadians =
            Mathf.Atan(Mathf.Tan(halfVerticalRadians) * aspect);
        float paddedVerticalExtent =
            visualBounds.extents.y * Mathf.Max(1f, padding);
        float paddedHorizontalExtent =
            Mathf.Sqrt(
                visualBounds.extents.x * visualBounds.extents.x
                + visualBounds.extents.z * visualBounds.extents.z)
            * Mathf.Max(1f, padding);

        float verticalDistance =
            paddedVerticalExtent
            / Mathf.Max(0.15f, Mathf.Tan(halfVerticalRadians));
        float horizontalDistance =
            paddedHorizontalExtent
            / Mathf.Max(0.15f, Mathf.Tan(halfHorizontalRadians));

        float smallestHalfFov =
            Mathf.Min(halfVerticalRadians, halfHorizontalRadians);
        float sphereDistance =
            visualBounds.extents.magnitude
            * Mathf.Max(1f, padding)
            / Mathf.Max(0.15f, Mathf.Tan(smallestHalfFov));

        return Mathf.Max(
            minimumDistance,
            Mathf.Max(
                sphereDistance,
                Mathf.Max(verticalDistance, horizontalDistance)));
    }

    private IEnumerator AnimatePoliceEntranceFallback()
    {
        EnsurePoliceActorsForIntrusion();

        Transform firstPolice =
            primaryPoliceActor != null
                ? primaryPoliceActor
                : (policeGroup != null
                    ? policeGroup.transform
                    : null);

        if (firstPolice == null)
        {
            yield return new WaitForSeconds(3f);
            yield break;
        }

        Transform secondPolice = secondaryPoliceActor;

        Vector3 endPosition =
            policeEntranceTarget != null
                ? policeEntranceTarget.position
                : (hasPoliceOriginalTransform
                    ? policeOriginalPosition
                    : firstPolice.position);

        Quaternion endRotation =
            hasPoliceOriginalTransform
                ? policeOriginalRotation
                : firstPolice.rotation;

        Vector3 focusPosition =
            GetEntranceFocusPosition(endPosition);

        Vector3 awayFromFocus =
            endPosition - focusPosition;

        awayFromFocus.y = 0f;

        if (awayFromFocus.sqrMagnitude < 0.01f)
        {
            awayFromFocus = -GetAutoInteractionForward();
            awayFromFocus.y = 0f;
        }

        if (awayFromFocus.sqrMagnitude < 0.01f)
        {
            awayFromFocus = Vector3.back;
        }

        Vector3 startPosition =
            endPosition
            + awayFromFocus.normalized
                * Mathf.Max(1f, policeEntranceDistance);

        Vector3 pathDirection =
            endPosition - startPosition;

        pathDirection.y = 0f;

        Vector3 normalizedPath =
            pathDirection.sqrMagnitude > 0.01f
                ? pathDirection.normalized
                : Vector3.forward;

        Vector3 sideDirection =
            Vector3.Cross(
                Vector3.up,
                normalizedPath);

        if (sideDirection.sqrMagnitude < 0.01f)
        {
            sideDirection = Vector3.right;
        }

        sideDirection.Normalize();

        float halfSpacing =
            Mathf.Max(0.15f, policePairSpacing)
                * 0.5f;

        Vector3 firstStart =
            startPosition
            - sideDirection * halfSpacing;

        Vector3 firstEnd =
            endPosition
            - sideDirection * halfSpacing;

        Vector3 secondStart =
            startPosition
            + sideDirection * halfSpacing;

        Vector3 secondEnd =
            endPosition
            + sideDirection * halfSpacing;

        SetActiveIncludingParents(firstPolice);
        firstPolice.position = firstStart;

        if (secondPolice != null)
        {
            SetActiveIncludingParents(secondPolice);
            secondPolice.position = secondStart;
        }

        Quaternion walkingRotation = endRotation;

        if (rotatePoliceTowardPath
            && pathDirection.sqrMagnitude > 0.01f)
        {
            walkingRotation =
                Quaternion.LookRotation(
                    normalizedPath,
                    Vector3.up);

            firstPolice.rotation = walkingRotation;

            if (secondPolice != null)
            {
                secondPolice.rotation = walkingRotation;
            }
        }

        bool firstHasWalk =
            HasAnimatorState(firstPolice, policeWalkStateName);

        bool secondHasWalk =
            secondPolice == null
                || HasAnimatorState(secondPolice, policeWalkStateName);

        bool useAnimatorWalk =
            preferAnimatorWalkForPoliceEntrance
            && firstHasWalk
            && secondHasWalk;

        if (useAnimatorWalk)
        {
            // 兩名警察故意用不同的動畫相位與速度，避免完全同步。
            PlayPoliceWalkAnimation(
                firstPolice,
                0f,
                policeFirstWalkAnimatorSpeed);

            if (secondPolice != null)
            {
                PlayPoliceWalkAnimation(
                    secondPolice,
                    policeSecondWalkAnimationPhase,
                    policeSecondWalkAnimatorSpeed);
            }
        }
        else
        {
            // 沒有真正 Walk 動畫時才用程序步態，避免角色只是平移。
            PlayAnimatorStateIfAvailable(firstPolice, policeWalkStateName);

            if (secondPolice != null)
            {
                PlayAnimatorStateIfAvailable(secondPolice, policeWalkStateName);
            }
        }

        Chapter1PoliceRunAnimator firstRun = null;
        Chapter1PoliceRunAnimator secondRun = null;

        if (!useAnimatorWalk
            && useProceduralPoliceWalkFallback)
        {
            float cachedCadence = policeRunCadence;
            float cachedLegSwing = policeRunLegSwing;
            float cachedKneeBend = policeRunKneeBend;
            float cachedArmSwing = policeRunArmSwing;
            float cachedLean = policeRunForwardLeanDegrees;

            policeRunCadence = policeWalkCadence;
            policeRunLegSwing = policeWalkLegSwing;
            policeRunKneeBend = policeWalkKneeBend;
            policeRunArmSwing = policeWalkArmSwing;
            policeRunForwardLeanDegrees = policeWalkForwardLeanDegrees;

            firstRun = BeginPoliceRiggedRun(firstPolice, 0f);
            secondRun = BeginPoliceRiggedRun(secondPolice, Mathf.PI * 0.65f);

            policeRunCadence = cachedCadence;
            policeRunLegSwing = cachedLegSwing;
            policeRunKneeBend = cachedKneeBend;
            policeRunArmSwing = cachedArmSwing;
            policeRunForwardLeanDegrees = cachedLean;
        }

        float requestedDuration =
            IsNewPoliceScene()
                ? newPoliceSceneRunDuration
                : policeEntranceDuration;

        // 走步比跑步要更穩、更慢。
        float duration =
            Mathf.Max(1.8f, requestedDuration + 0.55f);

        float stagger =
            secondPolice != null
                ? Mathf.Max(0.12f, policeEntranceStaggerSeconds)
                : 0f;

        float totalDuration = duration + stagger;
        float elapsed = 0f;

        Transform playerView = GetPlayerViewTransform();

        bool fixedWitnessCamera =
            usePoliceCinematicCamera
            && IsNewPoliceScene()
            && playerView != null;

        bool visiblePoliceCamera =
            usePoliceCinematicCamera
            && !fixedWitnessCamera
            && forceVisiblePoliceEntranceShot
            && IsNewPoliceScene()
            && playerView != null;

        bool aerialCamera =
            usePoliceCinematicCamera
            && !fixedWitnessCamera
            && !visiblePoliceCamera
            && usePoliceEntranceAerialIntro
            && playerView != null;

        bool trackingCamera =
            !fixedWitnessCamera
            && (visiblePoliceCamera
            || (usePoliceCinematicCamera
                && !usePoliceEntranceAerialIntro
                && usePoliceEntranceTrackingCamera
                && playerView != null));

        Vector3 originalViewPosition =
            playerView != null ? playerView.position : Vector3.zero;

        Quaternion originalViewRotation =
            playerView != null ? playerView.rotation : Quaternion.identity;

        Vector3 originalViewLocalPosition =
            playerView != null ? playerView.localPosition : Vector3.zero;

        Quaternion originalViewLocalRotation =
            playerView != null ? playerView.localRotation : Quaternion.identity;

        List<Behaviour> trackedPoseDrivers = null;
        Chapter1CinematicCameraPoseLock poseLock = null;
        Renderer[] hiddenHandRenderers = null;
        bool[] hiddenHandRendererStates = null;

        if ((fixedWitnessCamera || aerialCamera || trackingCamera)
            && playerView != null)
        {
            trackedPoseDrivers =
                DisableCameraTrackedPoseDrivers(playerView);
            poseLock = BeginCinematicCameraPoseLock(playerView);
            hiddenHandRenderers = HidePlayerHandRenderers(
                out hiddenHandRendererStates);
        }


        Vector3 aerialAnchorCenter =
            secondPolice != null
                ? (firstStart + secondStart) * 0.5f
                : firstStart;

        Vector3 aerialStartPosition =
            GetPoliceAerialCameraPosition(
                aerialAnchorCenter,
                normalizedPath,
                sideDirection);

        Vector3 aerialStartLookPoint =
            aerialAnchorCenter
            + Vector3.up * Mathf.Max(0.5f, policeAerialLookHeight);

        Quaternion aerialStartRotation =
            Quaternion.LookRotation(
                (aerialStartLookPoint - aerialStartPosition).normalized,
                Vector3.up);

        float stableEntranceHeight = Mathf.Max(
            GetActorStandingHeight(firstPolice),
            GetActorStandingHeight(secondPolice));
        float stableEntranceDistance = Mathf.Clamp(
            stableEntranceHeight * 2.45f + policePairSpacing * 0.55f,
            6.8f,
            10.5f);
        Vector3 entranceProbeCenter = (startPosition + endPosition) * 0.5f;
        Vector3 entranceProbeFocus = entranceProbeCenter
            + Vector3.up * stableEntranceHeight * 0.56f;
        Vector3 requestedEntranceDirection = (
            -normalizedPath + sideDirection * 0.28f).normalized;
        Vector3 clearEntranceProbe = GetDirectIncidentCameraPosition(
            entranceProbeFocus,
            firstPolice,
            secondPolice,
            requestedEntranceDirection,
            stableEntranceDistance,
            stableEntranceHeight * 0.5f);
        Vector3 stableEntranceViewDirection = Vector3.ProjectOnPlane(
            clearEntranceProbe - entranceProbeFocus,
            Vector3.up).normalized;
        if (stableEntranceViewDirection.sqrMagnitude < 0.01f)
        {
            stableEntranceViewDirection = requestedEntranceDirection;
        }
        Vector3 initialEntranceCenter = secondPolice != null
            ? (firstStart + secondStart) * 0.5f
            : firstStart;
        Vector3 smoothedVisibleLookPoint = initialEntranceCenter
            + Vector3.up * stableEntranceHeight * 0.56f;
        Vector3 smoothedVisibleCameraPosition = smoothedVisibleLookPoint
            + stableEntranceViewDirection * stableEntranceDistance;
        smoothedVisibleCameraPosition.y = smoothedVisibleLookPoint.y
            + stableEntranceHeight * 0.16f;

        while (elapsed < totalDuration)
        {
            elapsed += Time.deltaTime;

            float firstProgress =
                Mathf.Clamp01(elapsed / duration);

            float secondProgress =
                secondPolice != null
                    ? Mathf.Clamp01(
                        (elapsed - stagger)
                        / (duration / Mathf.Max(0.6f, policeSecondarySpeedScale)))
                    : 0f;

            // 走步不要完全一模一樣：加非常小的左右開闔與相位差。
            float firstDrift =
                Mathf.Sin(
                    elapsed * Mathf.PI * Mathf.Max(0.6f, policeWalkCadence))
                * policeNaturalLateralDrift;

            float secondDrift =
                Mathf.Sin(
                    elapsed * Mathf.PI * Mathf.Max(0.6f, policeWalkCadence)
                    + Mathf.PI * 0.65f)
                * policeNaturalLateralDrift;

            Vector3 firstBase =
                Vector3.Lerp(
                    firstStart,
                    firstEnd,
                    Mathf.SmoothStep(0f, 1f, firstProgress));

            Vector3 firstFramePosition =
                firstBase + sideDirection * firstDrift;
            firstFramePosition.y = firstPolice.position.y;
            firstPolice.position = firstFramePosition;

            if (secondPolice != null)
            {
                Vector3 secondBase =
                    Vector3.Lerp(
                        secondStart,
                        secondEnd,
                        Mathf.SmoothStep(0f, 1f, secondProgress));

                Vector3 secondFramePosition =
                    secondBase - sideDirection * secondDrift;
                secondFramePosition.y = secondPolice.position.y;
                secondPolice.position = secondFramePosition;
            }

            if (firstPolice != null)
            {
                firstPolice.rotation =
                    Quaternion.Slerp(
                        firstPolice.rotation,
                        walkingRotation,
                        Time.deltaTime * 8f);
            }

            if (secondPolice != null)
            {
                secondPolice.rotation =
                    Quaternion.Slerp(
                        secondPolice.rotation,
                        walkingRotation,
                        Time.deltaTime * 8f);
            }

            if (fixedWitnessCamera && playerView != null)
            {
                Vector3 policeCenter = secondPolice != null
                    ? (firstPolice.position + secondPolice.position) * 0.5f
                    : firstPolice.position;
                Vector3 witnessLookPoint = policeCenter
                    + Vector3.up * stableEntranceHeight * 0.48f;
                Vector3 witnessLookDirection = witnessLookPoint - originalViewPosition;
                Quaternion witnessRotation = witnessLookDirection.sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(witnessLookDirection.normalized, Vector3.up)
                    : originalViewRotation;
                float witnessAimBlend = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01(elapsed / 0.45f));
                SetCinematicCameraPose(
                    playerView,
                    poseLock,
                    originalViewPosition,
                    Quaternion.Slerp(originalViewRotation, witnessRotation, witnessAimBlend));
            }
            else if ((aerialCamera || trackingCamera)
                && playerView != null)
            {
                Vector3 policeCenter =
                    secondPolice != null
                        ? (firstPolice.position + secondPolice.position) * 0.5f
                        : firstPolice.position;

                Vector3 desiredCameraPosition;
                Vector3 lookPoint;

                if (visiblePoliceCamera)
                {
                    // Use the actor roots and one cached body height. Animated
                    // skinned bounds change every frame and made the old camera
                    // visibly jump while the officers walked.
                    lookPoint = new Vector3(
                        policeCenter.x,
                        policeCenter.y + stableEntranceHeight * 0.56f,
                        policeCenter.z);

                    desiredCameraPosition =
                        lookPoint
                        + stableEntranceViewDirection * stableEntranceDistance;

                    desiredCameraPosition.y =
                        lookPoint.y + stableEntranceHeight * 0.16f;

                    float cameraFollow = 1f - Mathf.Exp(-5f * Time.deltaTime);
                    smoothedVisibleCameraPosition = Vector3.Lerp(
                        smoothedVisibleCameraPosition,
                        desiredCameraPosition,
                        cameraFollow);
                    smoothedVisibleLookPoint = Vector3.Lerp(
                        smoothedVisibleLookPoint,
                        lookPoint,
                        cameraFollow);

                    Vector3 lookDirection = smoothedVisibleLookPoint - smoothedVisibleCameraPosition;
                    Quaternion desiredCameraRotation =
                        lookDirection.sqrMagnitude > 0.001f
                            ? Quaternion.LookRotation(lookDirection.normalized, Vector3.up)
                            : playerView.rotation;

                    float blend =
                        Mathf.SmoothStep(
                            0f,
                            1f,
                            Mathf.Clamp01(
                                elapsed / Mathf.Max(0.05f, policeVisibleShotBlendSeconds)));

                    SetCinematicCameraPose(
                        playerView,
                        poseLock,
                        Vector3.Lerp(originalViewPosition, smoothedVisibleCameraPosition, blend),
                        Quaternion.Slerp(originalViewRotation, desiredCameraRotation, blend));

                }
                else if (aerialCamera)
                {
                    // 從天空慢慢看著警察進場，鏡頭只微微跟隨，不要太晃。
                    Vector3 followOffset =
                        (policeCenter - aerialAnchorCenter)
                        * Mathf.Clamp01(policeAerialFollowStrength);

                    float descentT = 0f;
                    if (usePoliceAerialDescent)
                    {
                        float startT =
                            Mathf.Clamp(
                                policeAerialDescentStartNormalized,
                                0f,
                                0.9f);

                        descentT =
                            Mathf.SmoothStep(
                                0f,
                                1f,
                                Mathf.Clamp01(
                                    (firstProgress - startT)
                                    / Mathf.Max(0.01f, 1f - startT)));
                    }

                    float currentAerialHeight =
                        Mathf.Lerp(
                            policeAerialHeight,
                            Mathf.Max(2f, policeAerialEndHeight),
                            descentT);

                    float currentAerialBackOffset =
                        Mathf.Lerp(
                            policeAerialBackOffset,
                            Mathf.Max(0.5f, policeAerialEndBackOffset),
                            descentT);

                    desiredCameraPosition =
                        aerialAnchorCenter
                        + followOffset
                        - normalizedPath * currentAerialBackOffset
                        + sideDirection * policeAerialSideOffset
                        + Vector3.up * currentAerialHeight;

                    lookPoint =
                        policeCenter
                        + Vector3.up * Mathf.Max(0.5f, policeAerialLookHeight);

                    float blend =
                        Mathf.SmoothStep(
                            0f,
                            1f,
                            Mathf.Clamp01(
                                elapsed / Mathf.Max(0.05f, policeAerialBlendSeconds)));

                    Quaternion desiredRotation =
                        Quaternion.LookRotation(
                            (lookPoint - desiredCameraPosition).normalized,
                            Vector3.up);

                    SetCinematicCameraPose(
                        playerView,
                        poseLock,
                        Vector3.Lerp(
                            originalViewPosition,
                            desiredCameraPosition,
                            blend),
                        Quaternion.Slerp(
                            originalViewRotation,
                            desiredRotation,
                            blend));
                }
                else
                {
                    desiredCameraPosition =
                        policeCenter
                        - normalizedPath * Mathf.Max(0.5f, policeTrackingBackOffset)
                        + sideDirection * policeTrackingSideOffset
                        + Vector3.up * policeTrackingHeight;

                    lookPoint = policeCenter + Vector3.up * 1.25f;

                    Vector3 lookDirection = lookPoint - desiredCameraPosition;

                    Quaternion desiredCameraRotation =
                        lookDirection.sqrMagnitude > 0.001f
                            ? Quaternion.LookRotation(lookDirection.normalized, Vector3.up)
                            : playerView.rotation;

                    float blend =
                        Mathf.SmoothStep(
                            0f,
                            1f,
                            Mathf.Clamp01(
                                elapsed / Mathf.Max(0.05f, policeTrackingBlendSeconds)));

                    SetCinematicCameraPose(
                        playerView,
                        poseLock,
                        Vector3.Lerp(originalViewPosition, desiredCameraPosition, blend),
                        Quaternion.Slerp(originalViewRotation, desiredCameraRotation, blend));
                }
            }

            yield return null;
        }

        SetHorizontalPosition(firstPolice, firstEnd);
        firstPolice.rotation = endRotation;

        EndPoliceRiggedRun(firstRun);
        ResetPoliceAnimatorSpeed(firstPolice);
        PlayAnimatorStateIfAvailable(firstPolice, policeIdleStateName);

        if (secondPolice != null)
        {
            SetHorizontalPosition(secondPolice, secondEnd);
            secondPolice.rotation = endRotation;

            EndPoliceRiggedRun(secondRun);
            ResetPoliceAnimatorSpeed(secondPolice);
            PlayAnimatorStateIfAvailable(secondPolice, policeIdleStateName);
        }

        if (visiblePoliceCamera && policeVisibleShotEndHoldSeconds > 0f)
        {
            yield return new WaitForSeconds(policeVisibleShotEndHoldSeconds);
        }

        if ((fixedWitnessCamera || aerialCamera || trackingCamera)
            && playerView != null)
        {
            if (returnCameraAfterPoliceEntrance)
            {
                Vector3 endTrackedPosition = playerView.position;
                Quaternion endTrackedRotation = playerView.rotation;

                float returnDuration =
                    Mathf.Max(0.05f, policeTrackingReturnSeconds);

                float returnElapsed = 0f;

                while (returnElapsed < returnDuration)
                {
                    returnElapsed += Time.deltaTime;

                    float t =
                        Mathf.SmoothStep(
                            0f,
                            1f,
                            Mathf.Clamp01(returnElapsed / returnDuration));

                    SetCinematicCameraPose(
                        playerView,
                        poseLock,
                        Vector3.Lerp(endTrackedPosition, originalViewPosition, t),
                        Quaternion.Slerp(endTrackedRotation, originalViewRotation, t));

                    yield return null;
                }
            }

            SetCinematicCameraPose(
                playerView,
                poseLock,
                originalViewPosition,
                originalViewRotation);
            EndCinematicCameraPoseLock(poseLock);
            playerView.localPosition = originalViewLocalPosition;
            playerView.localRotation = originalViewLocalRotation;

            RestoreCameraTrackedPoseDrivers(trackedPoseDrivers);
            RestorePlayerHandRenderers(
                hiddenHandRenderers,
                hiddenHandRendererStates);
        }
    }

    private void CapturePoliceWitnessViewPose()
    {
        Transform view = GetPlayerViewTransform();
        if (view == null)
        {
            hasPoliceWitnessViewPose = false;
            return;
        }

        policeWitnessViewPosition = view.position;
        policeWitnessViewRotation = view.rotation;
        hasPoliceWitnessViewPose = true;
    }

    private Chapter1PoliceRunAnimator BeginPoliceRiggedRun(Transform actor, float phaseOffset)
    {
        if (!animatePoliceRunBones || actor == null)
        {
            return null;
        }

        Animator animator = actor.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            return null;
        }

        Chapter1PoliceRunAnimator runAnimator = animator.GetComponent<Chapter1PoliceRunAnimator>();
        if (runAnimator == null)
        {
            runAnimator = animator.gameObject.AddComponent<Chapter1PoliceRunAnimator>();
        }

        bool configured = runAnimator.Configure(
            animator,
            policeRunCadence,
            policeRunLegSwing,
            policeRunKneeBend,
            policeRunArmSwing,
            policeRunForwardLeanDegrees);

        if (!configured || !runAnimator.BeginRun(phaseOffset))
        {
            return null;
        }

        return runAnimator;
    }

    private Chapter1PoliceRunAnimator BeginPoliceRiggedWalk(
        Transform actor,
        float phaseOffset)
    {
        float cachedCadence = policeRunCadence;
        float cachedLegSwing = policeRunLegSwing;
        float cachedKneeBend = policeRunKneeBend;
        float cachedArmSwing = policeRunArmSwing;
        float cachedLean = policeRunForwardLeanDegrees;

        policeRunCadence = policeWalkCadence;
        policeRunLegSwing = policeWalkLegSwing;
        policeRunKneeBend = policeWalkKneeBend;
        policeRunArmSwing = policeWalkArmSwing;
        policeRunForwardLeanDegrees = policeWalkForwardLeanDegrees;

        Chapter1PoliceRunAnimator result = BeginPoliceRiggedRun(actor, phaseOffset);

        policeRunCadence = cachedCadence;
        policeRunLegSwing = cachedLegSwing;
        policeRunKneeBend = cachedKneeBend;
        policeRunArmSwing = cachedArmSwing;
        policeRunForwardLeanDegrees = cachedLean;
        return result;
    }

    private static void EndPoliceRiggedRun(Chapter1PoliceRunAnimator runAnimator)
    {
        if (runAnimator != null)
        {
            runAnimator.EndRun();
        }
    }

    private void EnsurePoliceActorsForIntrusion()
    {
        if (primaryPoliceActor == null)
        {
            Transform namedPolice = FindTransformByName(primaryPoliceObjectName);
            if (namedPolice != null)
            {
                primaryPoliceActor = namedPolice;
            }
            else if (policeGroup != null)
            {
                primaryPoliceActor = policeGroup.transform;
            }
        }

        if (policeGroup == null && primaryPoliceActor != null)
        {
            policeGroup = primaryPoliceActor.gameObject;
        }

        if (primaryPoliceActor != null && !hasPoliceOriginalTransform)
        {
            policeOriginalPosition = primaryPoliceActor.position;
            policeOriginalRotation = primaryPoliceActor.rotation;
            hasPoliceOriginalTransform = true;
        }

        if (secondaryPoliceActor == null)
        {
            secondaryPoliceActor = FindSecondaryPoliceActor();
        }

        if (secondaryPoliceActor == null && createSecondPoliceFromPrimary && primaryPoliceActor != null)
        {
            if (runtimeSecondPolice == null)
            {
                runtimeSecondPolice = Instantiate(primaryPoliceActor.gameObject, primaryPoliceActor.parent);
                runtimeSecondPolice.name = "Chapter1_SecondPolice";
            }

            secondaryPoliceActor = runtimeSecondPolice.transform;
        }

        if (secondaryPoliceActor != null && secondaryPoliceActor == primaryPoliceActor)
        {
            secondaryPoliceActor = null;
        }
    }

    private void SetActiveIncludingParents(Transform target)
    {
        Transform current = target;
        while (current != null)
        {
            if (!current.gameObject.activeSelf)
            {
                current.gameObject.SetActive(true);
            }

            current = current.parent;
        }
    }

    private Transform FindSecondaryPoliceActor()
    {
        string[] names = { "警察 (1)", "警察2", "警察 2", "Police2", "SecondPolice", "Chapter1_SecondPolice" };
        for (int i = 0; i < names.Length; i++)
        {
            Transform candidate = FindTransformByName(names[i]);
            if (candidate != null && candidate != primaryPoliceActor)
            {
                return candidate;
            }
        }

        return null;
    }

    private IEnumerator MovePlayerToWitnessPoint()
    {
        if (!guidePlayerToWitnessPoint)
        {
            yield break;
        }

        Transform root = GetDancePlayerRoot();
        if (root == null)
        {
            yield break;
        }

        Vector3 fireCenter = GetFireCenterPosition();
        Vector3 startPosition = GetSafeGuidedRootPosition(root, root.position, root.position);
        root.position = startPosition;
        Vector3 startOutward = startPosition - fireCenter;
        startOutward.y = 0f;
        Vector3 policeApproach = policeEntranceTarget != null
            ? policeEntranceTarget.position - fireCenter
            : GetAutoInteractionForward();
        policeApproach.y = 0f;
        if (policeApproach.sqrMagnitude < 0.01f)
        {
            policeApproach = Vector3.forward;
        }

        Vector3 witnessDirection = startOutward.sqrMagnitude > 0.01f
            ? startOutward.normalized
            : -policeApproach.normalized;
        float witnessDistance = Mathf.Max(
            startOutward.magnitude,
            Mathf.Max(
                30f,
                Mathf.Max(witnessRunDistance, weddingCircleRadius + 13f)));
        Vector3 targetPosition = fireCenter + witnessDirection * witnessDistance;
        targetPosition.y = startPosition.y;
        targetPosition = GetSafeGuidedRootPosition(root, targetPosition, startPosition);

        Vector3 incidentFocus = policeEntranceTarget != null
            ? Vector3.Lerp(fireCenter, policeEntranceTarget.position, 0.42f)
            : fireCenter;
        Vector3 lookDirection = (incidentFocus + Vector3.up * witnessLookAtHeight) - targetPosition;
        lookDirection.y = 0f;
        Quaternion startRotation = root.rotation;
        Quaternion targetRotation = lookDirection.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(lookDirection.normalized, Vector3.up)
            : startRotation;

        float duration = Mathf.Max(0.1f, witnessRunSeconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            Vector3 nextPosition = Vector3.Lerp(startPosition, targetPosition, eased);
            root.position = GetSafeGuidedRootPosition(root, nextPosition, root.position);
            root.rotation = Quaternion.Slerp(startRotation, targetRotation, eased);
            yield return null;
        }

        root.position = GetSafeGuidedRootPosition(root, targetPosition, root.position);
        root.rotation = targetRotation;
    }

    private Vector3 GetEntranceFocusPosition(Vector3 fallbackPosition)
    {
        if (choiceFocusPoint != null)
        {
            return choiceFocusPoint.transform.position;
        }

        return GetFireCenterPosition();
    }

    private void ShowConflictChoice()
    {
        // 劇情自動播到這裡才停下，讓玩家做一次真正的選擇。
        cinematicStoryPlaying = false;
        SetPlayerControl(false);
        waitingForChoice = true;
        choiceQuestion = "你要怎麼做？";
        SetMission("選擇上前阻止，或留在原地觀望。");

        if (heartbeatAudio != null)
        {
            heartbeatAudio.Play();
        }

        RefreshChoicePanel();

        if (!doorwayStaged)
            ShowLine("系統", "你要上前阻止，還是沉默觀望？", 8f);
    }

    private void RefreshChoicePanel()
    {
        if (!waitingForChoice || !choiceUI) return;
        bool headset = chapterCanvas && chapterCanvas.renderMode == RenderMode.WorldSpace;
        choiceUI.Show(choiceQuestion, InterveneChoiceLabel, WatchChoiceLabel,
            doorwayStaged && !headset);
    }

    private void UpdateVRChoiceInput()
    {
        var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        var right = InputDevices.GetDeviceAtXRNode(vrChoiceHand);
        bool focused = allowVRChoiceButtons && UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused;
        choiceButtons.Read(focused, left, right);
        bool atWedding = weddingElder && IsFreeExplorationActive();
        weddingPrimaryPressed = atWedding && choiceButtons.APressed;
        weddingReturnPressed = atWedding && choiceButtons.BPressed;
        if (choiceButtons.SkipHeldLongEnough && CanSkipWeddingTasks())
            SkipWeddingTasksToPoliceIncident();

        if (!waitingForChoice || choiceResolved) return;
        if (choiceButtons.XPressed) ChooseIntervene();
        else if (choiceButtons.APressed) ChooseWatch();
    }

    public void ChooseIntervene()
    {
        ResolveChoice(ConflictChoice.Intervene);
    }

    public void ChooseWatch()
    {
        ResolveChoice(ConflictChoice.Watch);
    }

    public void ResolveChoice(ConflictChoice choice)
    {
        if (choiceResolved || !waitingForChoice)
        {
            return;
        }

        choiceResolved = true;
        waitingForChoice = false;
        lastChoice = choice;
        RestoreIncidentShotOccluders();
        if (choice == ConflictChoice.Intervene)
        {
            RestoreWitnessCameraFieldOfView();
        }

        // 玩家選完後，後續分支與結尾繼續自動播放。
        if (autoPlayCinematicStoryAfterWeddingTasks)
        {
            cinematicStoryPlaying = true;
        }

        if (choiceUI != null)
        {
            choiceUI.Hide();
        }

        StartCoroutine(ResolveChoiceRoutine(choice));
    }

    private IEnumerator ResolveChoiceRoutine(ConflictChoice choice)
    {
        if (heartbeatAudio != null)
        {
            heartbeatAudio.Stop();
        }

        if (IsNewPoliceScene() && doorwayStaged)
        {
            // The staged choice owns the player's line while the first-person camera advances.
            yield return ResolveDoorwayChoice(choice);
            yield break;
        }

        SetMission("");
        if (choice == ConflictChoice.Intervene)
        {
            morale += 2;
            peopleInjured += Mathf.Max(1, casualtyVillagers != null && casualtyVillagers.Length > 0 ? casualtyVillagers.Length : 2);
            yield return PlayPoliceVoicedLine(
                "你",
                "夠了！不要再羞辱我們！",
                playerInterveneVoice,
                2.8f);

            if (interveneTimeline != null)
            {
                PlayDirector(interveneTimeline);
                yield return WaitForDirector(interveneTimeline, 8f);
            }
            else
            {
                yield return InterveneFallbackRoutine();
            }
        }
        else
        {
            morale -= 1;
            peopleInjured += 1;

            if (watchTimeline != null)
            {
                PlayDirector(watchTimeline);
                yield return WaitForDirector(watchTimeline, 8f);
            }
            else
            {
                yield return WatchFallbackRoutine();
            }
        }

        Transform elderSpeaker = FindTransformByName("族人長者");
        string elderSpeakerName = "族人長者";
        if (elderSpeaker == null)
        {
            elderSpeaker = FindTransformByName("莫那");
            if (elderSpeaker) elderSpeakerName = "莫那·魯道";
        }
        RestoreWitnessCameraFieldOfView();
        if (choice == ConflictChoice.Intervene && playerKnockedOut)
        {
            // 玩家已倒地，保持地面視點，只讓長者的話從現場傳來。
            float lineSeconds = ShowCharacterLine(elderSpeaker, elderSpeakerName, "今天的事，族人不會忘記。", 3.5f);
            yield return new WaitForSeconds(lineSeconds);
        }
        else
        {
            yield return PlayCinematicSpeakerLine(
                elderSpeaker,
                elderSpeakerName,
                "今天的事，族人不會忘記。",
                null,
                3.5f);
        }

        if (endingTimeline != null)
        {
            PlayDirector(endingTimeline);
            yield return WaitForDirector(endingTimeline, 6f);
        }
        else
        {
            yield return EndingFallbackRoutine();
        }

        yield return PlayWeddingClosingNarration();
        SetMission("");
        SaveChapterResult();
        chapterCompleted = true;

        cinematicStoryPlaying = false;
        ReleaseEndingCameraLock();

        // 把轉場交給獨立、DontDestroyOnLoad 的物件處理。
        // 即使 Chapter1PerformanceController 的 coroutine 被停止/物件被清理，
        // 轉場仍會繼續完成。
        Chapter1ToChapter2Transition.BeginTransition();
        yield break;
    }

    private IEnumerator CinematicCupCloseUpAndShoveVillagerFallback()
    {
        if (ceremonyCup == null)
        {
            yield return KnockCupAndShoveVillagerFallback();
            yield break;
        }

        Transform playerView =
            GetPlayerViewTransform();

        if (playerView == null
            || !usePoliceCinematicCamera)
        {
            yield return KnockCupAndShoveVillagerFallback();
            yield break;
        }

        Vector3 originalViewPosition =
            playerView.position;

        Quaternion originalViewRotation =
            playerView.rotation;

        Vector3 originalViewLocalPosition =
            playerView.localPosition;

        Quaternion originalViewLocalRotation =
            playerView.localRotation;

        List<Behaviour> trackedPoseDrivers =
            DisableCameraTrackedPoseDrivers(
                playerView);

        Vector3 cupPosition =
            ceremonyCup.position;

        // 優先從玩家原本所在方向看酒杯，
        // 避免突然跳到桌子另一側。
        Vector3 cameraSide =
            originalViewPosition
            - cupPosition;

        cameraSide.y = 0f;

        if (cameraSide.sqrMagnitude < 0.01f
            && primaryPoliceActor != null)
        {
            cameraSide =
                -primaryPoliceActor.forward;

            cameraSide.y = 0f;
        }

        if (cameraSide.sqrMagnitude < 0.01f)
        {
            cameraSide =
                Vector3.back;
        }

        cameraSide.Normalize();

        Vector3 closeUpPosition =
            cupPosition
            + cameraSide
                * Mathf.Max(
                    0.25f,
                    cupCloseUpDistance)
            + Vector3.up
                * cupCloseUpHeight;

        Vector3 lookPoint =
            cupPosition
            + Vector3.up * 0.04f;

        Vector3 lookDirection =
            lookPoint
            - closeUpPosition;

        Quaternion closeUpRotation =
            lookDirection.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(
                    lookDirection.normalized,
                    Vector3.up)
                : originalViewRotation;

        // 切進酒杯特寫。
        float moveDuration =
            Mathf.Max(
                0.05f,
                cupCloseUpMoveSeconds);

        float elapsed = 0f;

        while (elapsed < moveDuration)
        {
            elapsed += Time.deltaTime;

            float t =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01(
                        elapsed / moveDuration));

            playerView.SetPositionAndRotation(
                Vector3.Lerp(
                    originalViewPosition,
                    closeUpPosition,
                    t),
                Quaternion.Slerp(
                    originalViewRotation,
                    closeUpRotation,
                    t));

            yield return null;
        }

        playerView.SetPositionAndRotation(
            closeUpPosition,
            closeUpRotation);


        yield return new WaitForSeconds(
            Mathf.Max(
                0f,
                cupCloseUpBeforeImpactSeconds));

        // 酒杯就在鏡頭前被掃落。
        PlayPoliceEventClip(cupCrashClip);

        if (ceremonyCupRigidbody != null)
        {
            ceremonyCupRigidbody.isKinematic =
                false;

            ceremonyCupRigidbody.useGravity =
                true;

            Vector3 forceDirection =
                primaryPoliceActor != null
                    ? primaryPoliceActor.forward
                    : Vector3.forward;

            ceremonyCupRigidbody.AddForce(
                forceDirection * 1.6f
                + Vector3.up * 0.55f,
                ForceMode.Impulse);
        }
        else
        {
            ceremonyCup.Rotate(
                Vector3.forward,
                78f,
                Space.Self);
        }

        // 酒杯落下後繼續維持特寫一小段時間。
        float impactHold =
            Mathf.Max(
                0.1f,
                cupCloseUpAfterImpactSeconds);

        elapsed = 0f;

        while (elapsed < impactHold)
        {
            elapsed += Time.deltaTime;

            Vector3 dynamicLookPoint =
                ceremonyCup != null
                    ? ceremonyCup.position
                    : lookPoint;

            Vector3 dynamicDirection =
                dynamicLookPoint
                - playerView.position;

            if (dynamicDirection.sqrMagnitude
                > 0.001f)
            {
                playerView.rotation =
                    Quaternion.LookRotation(
                        dynamicDirection.normalized,
                        Vector3.up);
            }

            yield return null;
        }

        // 回到原鏡頭。
        Vector3 closeEndPosition =
            playerView.position;

        Quaternion closeEndRotation =
            playerView.rotation;

        float returnDuration =
            Mathf.Max(
                0.05f,
                cupCloseUpReturnSeconds);

        elapsed = 0f;

        while (elapsed < returnDuration)
        {
            elapsed += Time.deltaTime;

            float t =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01(
                        elapsed / returnDuration));

            playerView.SetPositionAndRotation(
                Vector3.Lerp(
                    closeEndPosition,
                    originalViewPosition,
                    t),
                Quaternion.Slerp(
                    closeEndRotation,
                    originalViewRotation,
                    t));

            yield return null;
        }

        playerView.localPosition =
            originalViewLocalPosition;

        playerView.localRotation =
            originalViewLocalRotation;

        RestoreCameraTrackedPoseDrivers(
            trackedPoseDrivers);

        // 酒杯特寫結束，立刻帶到被推開的族人。
        if (shovedVillagerActor != null)
        {
            yield return CinematicPanTo(
                shovedVillagerActor,
                policeCameraPanSeconds * 0.65f);
        }


        if (shovedVillagerActor != null)
        {
            Vector3 away =
                shovedVillagerActor.position
                - (primaryPoliceActor != null
                    ? primaryPoliceActor.position
                    : GetFireCenterPosition());

            away.y = 0f;

            if (away.sqrMagnitude < 0.01f)
            {
                away =
                    -shovedVillagerActor.forward;
            }

            Vector3 destination =
                shovedVillagerActor.position
                + away.normalized
                    * Mathf.Max(
                        0.3f,
                        shoveDistance);

            yield return MoveTransform(
                shovedVillagerActor,
                destination,
                0.45f);
        }
        else
        {
            yield return new WaitForSeconds(
                0.7f);
        }
    }

    private IEnumerator KnockCupAndShoveVillagerFallback()
    {
        PlayPoliceEventClip(cupCrashClip);

        if (ceremonyCupRigidbody != null)
        {
            ceremonyCupRigidbody.isKinematic = false;
            ceremonyCupRigidbody.useGravity = true;
            Vector3 forceDirection = primaryPoliceActor != null ? primaryPoliceActor.forward : Vector3.forward;
            ceremonyCupRigidbody.AddForce(forceDirection * 1.6f + Vector3.up * 0.55f, ForceMode.Impulse);
        }
        else if (ceremonyCup != null)
        {
            ceremonyCup.Rotate(Vector3.forward, 78f, Space.Self);
        }

        yield return new WaitForSeconds(1.2f);

        if (shovedVillagerActor != null)
        {
            Vector3 away = shovedVillagerActor.position - (primaryPoliceActor != null ? primaryPoliceActor.position : GetFireCenterPosition());
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -shovedVillagerActor.forward;
            Vector3 destination = shovedVillagerActor.position + away.normalized * Mathf.Max(0.3f, shoveDistance);
            yield return MoveTransform(shovedVillagerActor, destination, 0.45f);
        }
        else
        {
            yield return new WaitForSeconds(0.7f);
        }
    }

    private IEnumerator PoliceJogToVictimRoutine(
        Transform police,
        Transform victim,
        float stopDistance,
        float seconds)
    {
        if (police == null || victim == null)
        {
            yield break;
        }

        EnsureCinematicActorGrounding(police, true);
        EnsureCinematicActorGrounding(victim, true);

        Vector3 start = police.position;
        Vector3 travelDirection = victim.position - start;
        travelDirection.y = 0f;
        if (travelDirection.sqrMagnitude < 0.01f)
        {
            yield break;
        }
        travelDirection.Normalize();

        Vector3 destination = victim.position
            - travelDirection * Mathf.Max(0.2f, stopDistance);
        destination.y = start.y;
        Quaternion targetRotation = Quaternion.LookRotation(
            travelDirection,
            Vector3.up);

        bool usesAnimatorWalk = HasAnimatorState(police, policeWalkStateName);
        if (usesAnimatorWalk)
        {
            PlayPoliceWalkAnimation(
                police,
                policeSecondWalkAnimationPhase,
                Mathf.Max(1.25f, policeSecondWalkAnimatorSpeed * 1.45f));
        }
        Chapter1PoliceRunAnimator runFallback = usesAnimatorWalk
            ? null
            : BeginPoliceRiggedRun(police, 0f);

        Vector3 side = Vector3.Cross(Vector3.up, travelDirection).normalized;
        Vector3 cameraPosition = incidentCameraView != null
            ? incidentCameraView.position
            : Vector3.zero;
        Vector3 cameraLookPoint = (police.position + victim.position) * 0.5f
            + Vector3.up * 1.25f;
        float nextCameraRefresh = 0f;
        float duration = Mathf.Max(0.8f, seconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);

            Vector3 nextPosition = Vector3.Lerp(start, destination, eased);
            nextPosition.y = police.position.y;
            police.position = nextPosition;
            police.rotation = Quaternion.Slerp(
                police.rotation,
                targetRotation,
                Time.deltaTime * 12f);

            if (incidentCameraView != null && incidentCameraPoseLock != null)
            {
                if (elapsed >= nextCameraRefresh)
                {
                    GetStableIncidentFrame(
                        police,
                        victim,
                        incidentCameraMinimumDistance,
                        out Vector3 desiredLookPoint,
                        out float verticalExtent,
                        out float framingDistance);
                    Vector3 preferredDirection = (
                        -travelDirection + side * 0.32f).normalized;
                    Vector3 desiredCameraPosition = GetDirectIncidentCameraPosition(
                        desiredLookPoint,
                        police,
                        victim,
                        preferredDirection,
                        framingDistance,
                        verticalExtent);
                    cameraPosition = Vector3.Lerp(
                        cameraPosition,
                        desiredCameraPosition,
                        0.62f);
                    cameraLookPoint = desiredLookPoint;
                    nextCameraRefresh = elapsed + 0.12f;
                }

                Quaternion desiredCameraRotation = Quaternion.LookRotation(
                    (cameraLookPoint - cameraPosition).normalized,
                    Vector3.up);
                SetCinematicCameraPose(
                    incidentCameraView,
                    incidentCameraPoseLock,
                    cameraPosition,
                    desiredCameraRotation);
            }

            yield return null;
        }

        SetHorizontalPosition(police, destination);
        police.rotation = targetRotation;
        EndPoliceRiggedRun(runFallback);
        ResetPoliceAnimatorSpeed(police);
        PlayAnimatorStateIfAvailable(police, policeIdleStateName);
    }

    private void StageHarassmentPair(Transform police, Transform victim)
    {
        if (police == null || victim == null)
        {
            return;
        }

        EnsureHarassingPoliceIsAdultSized(police, victim);

        Vector3 outward = victim.position - GetFireCenterPosition();
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = Vector3.ProjectOnPlane(victim.forward, Vector3.up);
        }
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = Vector3.forward;
        }
        outward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, outward).normalized;
        float sideSpacing = GetNaturalGrabRootSpacing(police, victim);
        Vector3 policePosition = victim.position
            - right * sideSpacing
            - outward * Mathf.Clamp(sideSpacing * 0.12f, 0.04f, 0.08f);
        SetHorizontalPosition(police, policePosition);

        Quaternion outwardRotation = Quaternion.LookRotation(outward, Vector3.up);
        victim.rotation = outwardRotation;
        police.rotation = outwardRotation;
        Quaternion victimFacing = AlignActorVisibleForward(victim, outward);
        Quaternion policeFacing = AlignActorVisibleForward(police, outward);
        victim.rotation = victimFacing;
        police.rotation = policeFacing;
        EnsureCinematicActorGrounding(police, true);
        EnsureCinematicActorGrounding(victim, true);
        AlignPoliceVisualBesideVictim(police, victim, right);
        EnsureCinematicActorGrounding(police, true);
    }

    private float GetNaturalGrabRootSpacing(Transform police, Transform victim)
    {
        float policeHeight = GetActorStandingHeight(police);
        float victimHeight = GetActorStandingHeight(victim);
        float shorterHeight = Mathf.Min(policeHeight, victimHeight);
        return Mathf.Clamp(shorterHeight * 0.20f, 0.46f, 0.74f);
    }

    private void StageHarassmentPairForWitness(
        Transform police,
        Transform victim)
    {
        if (police == null || victim == null)
        {
            return;
        }

        EnsureHarassingPoliceIsAdultSized(police, victim);

        Vector3 viewDirection = victim.position - policeWitnessViewPosition;
        viewDirection.y = 0f;
        if (viewDirection.sqrMagnitude < 0.01f)
        {
            viewDirection = policeWitnessViewRotation * Vector3.forward;
            viewDirection.y = 0f;
        }
        if (viewDirection.sqrMagnitude < 0.01f)
        {
            viewDirection = Vector3.forward;
        }
        viewDirection.Normalize();

        Vector3 screenRight = Vector3.Cross(Vector3.up, viewDirection).normalized;
        float spacing = GetNaturalGrabRootSpacing(police, victim);
        // The victim is already staged at the right edge of the wedding. Keep
        // the officer on her centre-facing side so both actors remain on screen.
        SetHorizontalPosition(police, victim.position - screenRight * spacing);

        // Face both visible rigs toward the witness. These two source models use
        // opposite prefab forward axes, so root rotation alone is not enough.
        Vector3 policeForward = -viewDirection;
        Quaternion pairRotation = Quaternion.LookRotation(policeForward, Vector3.up);
        police.rotation = pairRotation;
        victim.rotation = pairRotation;
        Quaternion correctedPoliceRotation = AlignActorVisibleForward(police, policeForward);
        Quaternion correctedVictimRotation = AlignActorVisibleForward(victim, policeForward);
        police.rotation = correctedPoliceRotation;
        victim.rotation = correctedVictimRotation;
        EnsureCinematicActorGrounding(police, true);
        Chapter1NpcGrounding victimGrounder = victim.GetComponent<Chapter1NpcGrounding>();
        if (victimGrounder == null || victimGrounder.enabled)
        {
            EnsureCinematicActorGrounding(victim, true);
        }
        AlignPoliceVisualBesideVictim(police, victim, screenRight);
        EnsureCinematicActorGrounding(police, true);
    }

    private void EnsureHarassingPoliceIsAdultSized(
        Transform police,
        Transform victim)
    {
        if (police == null
            || victim == null
            || incidentPoliceScaleAdjusted.Contains(police))
        {
            return;
        }

        float policeHeight = GetVisibleRigHeight(police);
        float victimHeight = GetVisibleRigHeight(victim);
        if (policeHeight <= 0.1f || victimHeight <= 0.1f)
        {
            return;
        }

        float desiredPoliceHeight = victimHeight * 1.08f;
        float scaleFactor = Mathf.Clamp(
            desiredPoliceHeight / policeHeight,
            1f,
            2.25f);
        police.localScale *= scaleFactor;
        incidentPoliceScaleAdjusted.Add(police);
        Physics.SyncTransforms();

        Debug.Log(
            "[Chapter1 Incident] Adult-sized harassing police "
            + police.name
            + " by x"
            + scaleFactor.ToString("0.00")
            + ".");
    }

    private float GetVisibleRigHeight(Transform actor)
    {
        if (actor == null)
        {
            return 0f;
        }

        Animator animator = actor.GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.Update(0f);
            Transform head = Chapter1WeddingRigBones.Resolve(
                animator,
                HumanBodyBones.Head,
                "Head");
            Transform hips = Chapter1WeddingRigBones.Resolve(
                animator,
                HumanBodyBones.Hips,
                "Hips");
            Transform leftFoot = Chapter1WeddingRigBones.Resolve(
                animator,
                HumanBodyBones.LeftFoot,
                "LeftFoot");
            Transform rightFoot = Chapter1WeddingRigBones.Resolve(
                animator,
                HumanBodyBones.RightFoot,
                "RightFoot");
            if (head != null && (leftFoot != null || rightFoot != null))
            {
                float feetY = leftFoot != null
                    ? leftFoot.position.y
                    : rightFoot.position.y;
                if (rightFoot != null)
                {
                    feetY = Mathf.Min(feetY, rightFoot.position.y);
                }

                float headAllowance = hips != null
                    ? Vector3.Distance(head.position, hips.position) * 0.18f
                    : 0f;
                float rigHeight = head.position.y + headAllowance - feetY;
                if (rigHeight > 0.2f && rigHeight < 30f)
                {
                    return rigHeight;
                }
            }
        }

        return GetActorStandingHeight(actor);
    }

    private Quaternion AlignActorVisibleForward(
        Transform actor,
        Vector3 desiredWorldForward)
    {
        if (actor == null)
        {
            return Quaternion.identity;
        }

        Vector3 desiredForward = Vector3.ProjectOnPlane(
            desiredWorldForward,
            Vector3.up);
        if (desiredForward.sqrMagnitude < 0.001f)
        {
            return actor.rotation;
        }
        desiredForward.Normalize();

        Animator animator = actor.GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.Update(0f);
        }
        Vector3 visibleForward = GetReceiverVisualForward(actor);
        if (visibleForward.sqrMagnitude < 0.001f)
        {
            return actor.rotation;
        }

        Quaternion correction = Quaternion.FromToRotation(
            visibleForward.normalized,
            desiredForward);
        actor.rotation = correction * actor.rotation;
        if (animator != null)
        {
            animator.Update(0f);
        }
        return actor.rotation;
    }

    private void AlignPoliceVisualBesideVictim(
        Transform police,
        Transform victim,
        Vector3 victimSideDirection)
    {
        Animator policeAnimator = police.GetComponentInChildren<Animator>(true);
        Animator victimAnimator = victim.GetComponentInChildren<Animator>(true);
        if (policeAnimator == null || victimAnimator == null)
        {
            return;
        }

        policeAnimator.Update(0f);
        victimAnimator.Update(0f);
        Transform policeHead = Chapter1WeddingRigBones.Resolve(
            policeAnimator,
            HumanBodyBones.Head,
            "Head");
        Transform victimHead = Chapter1WeddingRigBones.Resolve(
            victimAnimator,
            HumanBodyBones.Head,
            "Head");
        if (policeHead == null || victimHead == null)
        {
            return;
        }

        Vector3 sideDirection = victimSideDirection;
        sideDirection.y = 0f;
        if (sideDirection.sqrMagnitude < 0.01f)
        {
            sideDirection = Vector3.right;
        }
        sideDirection.Normalize();

        float shorterHeight = Mathf.Min(
            GetVisibleRigHeight(police),
            GetVisibleRigHeight(victim));
        float visualSpacing = Mathf.Clamp(
            shorterHeight * 0.20f,
            1.15f,
            2.60f);
        Vector3 desiredPoliceHead = victimHead.position
            - sideDirection * visualSpacing;
        Vector3 correction = desiredPoliceHead - policeHead.position;
        correction.y = 0f;
        if (correction.sqrMagnitude > 0.0001f)
        {
            police.position += Vector3.ClampMagnitude(correction, 30f);
            Physics.SyncTransforms();
            policeAnimator.Update(0f);
        }
    }

    private void PrepareIncidentVictimForPoliceSequence()
    {
        if (femaleVillagerActor == null)
        {
            return;
        }

        Animator victimAnimator = femaleVillagerActor.GetComponentInChildren<Animator>(true);
        Transform victimRoot = GetWeddingDancerActorRoot(victimAnimator);
        if (victimRoot == null)
        {
            victimRoot = femaleVillagerActor;
        }
        femaleVillagerActor = victimRoot;

        for (int i = weddingCrowdDancers.Count - 1; i >= 0; i--)
        {
            Chapter1CircleDancer dancer = weddingCrowdDancers[i];
            if (dancer == null)
            {
                weddingCrowdDancers.RemoveAt(i);
                continue;
            }

            Transform dancerRoot = dancer.transform;
            bool sameActor = dancerRoot == victimRoot
                || dancerRoot.IsChildOf(victimRoot)
                || victimRoot.IsChildOf(dancerRoot);
            if (!sameActor)
            {
                continue;
            }

            dancer.StopDancing();
            dancer.SetCanCircleDance(false);
            dancer.enabled = false;
            weddingCrowdDancers.RemoveAt(i);
        }

        Chapter1CircleDancer[] victimDancers =
            victimRoot.GetComponentsInChildren<Chapter1CircleDancer>(true);
        for (int i = 0; i < victimDancers.Length; i++)
        {
            victimDancers[i].StopDancing();
            victimDancers[i].SetCanCircleDance(false);
            victimDancers[i].enabled = false;
        }

        Chapter1HandHoldIK[] handHolding =
            victimRoot.GetComponentsInChildren<Chapter1HandHoldIK>(true);
        for (int i = 0; i < handHolding.Length; i++)
        {
            handHolding[i].enabled = false;
        }

        Chapter1FaceFire[] faceControllers =
            victimRoot.GetComponentsInChildren<Chapter1FaceFire>(true);
        for (int i = 0; i < faceControllers.Length; i++)
        {
            faceControllers[i].enabled = false;
        }

        Chapter1WeddingFaceCenter[] exactFacing =
            victimRoot.GetComponentsInChildren<Chapter1WeddingFaceCenter>(true);
        for (int i = 0; i < exactFacing.Length; i++)
        {
            exactFacing[i].enabled = false;
        }

        Chapter1WeddingLimbDance[] limbDance =
            victimRoot.GetComponentsInChildren<Chapter1WeddingLimbDance>(true);
        for (int i = 0; i < limbDance.Length; i++)
        {
            limbDance[i].enabled = false;
        }

        DetachActorFromDancePivot(victimRoot);
        Vector3 center = GetFireCenterPosition();
        Vector3 outward = victimRoot.position - center;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f && hasPoliceWitnessViewPose)
        {
            outward = Vector3.ProjectOnPlane(
                policeWitnessViewRotation * Vector3.right,
                Vector3.up);
        }
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = Vector3.right;
        }
        outward.Normalize();

        float outsideRadius = Mathf.Max(
            weddingCircleRadius + 2.4f,
            minimumWeddingCircleRadius + 2.4f);
        // The new entrance walks the victim out with the crowd. Preserve her
        // current position here so the reaction does not begin with a teleport.
        if (!IsNewPoliceScene() && GetFlatDistance(victimRoot.position, center) < outsideRadius)
        {
            SetHorizontalPosition(victimRoot, center + outward * outsideRadius);
        }

        EnsureCinematicActorGrounding(victimRoot, true);
        Debug.Log("[Chapter1 Incident] Female actor removed from the dance circle and grounded.");
    }

    private Vector3 GetIncidentRightCornerPosition(Vector3 start)
    {
        Vector3 screenRight = hasPoliceWitnessViewPose
            ? policeWitnessViewRotation * Vector3.right
            : (GetPlayerViewTransform() != null
                ? GetPlayerViewTransform().right
                : Vector3.right);
        screenRight.y = 0f;
        if (screenRight.sqrMagnitude < 0.01f)
        {
            screenRight = Vector3.right;
        }
        screenRight.Normalize();

        Vector3 fireCenter = GetFireCenterPosition();
        float targetRadius = Mathf.Max(
            harassmentCornerDistanceFromFire,
            Mathf.Max(weddingCircleRadius, minimumWeddingCircleRadius) + 2.2f);
        float[] angleOffsets =
        {
            0f, -18f, 18f, -36f, 36f, -54f, 54f,
            -72f, 72f, -90f, 90f, -108f, 108f,
            -126f, 126f, -144f, 144f, -162f, 162f, 180f
        };

        for (int i = 0; i < angleOffsets.Length; i++)
        {
            Vector3 direction = Quaternion.AngleAxis(
                angleOffsets[i],
                Vector3.up) * screenRight;
            Vector3 candidate = fireCenter + direction.normalized * targetRadius;
            candidate.y = start.y;
            if (!TryGetIncidentSurfaceY(candidate, out float groundY)
                || !IsIncidentCornerOpenAndVisible(start, candidate, groundY))
            {
                continue;
            }

            candidate.y = groundY;
            return candidate;
        }

        Vector3 fallback = fireCenter + screenRight * targetRadius;
        fallback.y = TryGetIncidentSurfaceY(fallback, out float fallbackGroundY)
            ? fallbackGroundY
            : start.y;
        return fallback;
    }

    private bool TryGetIncidentSurfaceY(Vector3 point, out float groundY)
    {
        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain terrain = terrains[i];
            if (terrain == null || terrain.terrainData == null)
            {
                continue;
            }

            Vector3 terrainPosition = terrain.transform.position;
            Vector3 terrainSize = terrain.terrainData.size;
            if (point.x < terrainPosition.x
                || point.x > terrainPosition.x + terrainSize.x
                || point.z < terrainPosition.z
                || point.z > terrainPosition.z + terrainSize.z)
            {
                continue;
            }

            groundY = terrain.SampleHeight(point) + terrainPosition.y;
            return true;
        }

        Vector3 origin = point + Vector3.up * 80f;
        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            Vector3.down,
            180f,
            guidedGroundLayers,
            QueryTriggerInteraction.Ignore);
        groundY = float.NegativeInfinity;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.collider == null
                || hit.normal.y < 0.45f
                || hit.collider.GetComponentInParent<Animator>() != null)
            {
                continue;
            }
            if (!found || hit.point.y > groundY)
            {
                groundY = hit.point.y;
                found = true;
            }
        }
        return found;
    }

    private bool IsIncidentCornerOpenAndVisible(
        Vector3 start,
        Vector3 point,
        float groundY)
    {
        Collider[] nearby = Physics.OverlapBox(
            new Vector3(point.x, groundY + 1.35f, point.z),
            new Vector3(2.2f, 1.25f, 2.2f),
            Quaternion.identity,
            ~0,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < nearby.Length; i++)
        {
            Collider collider = nearby[i];
            if (collider == null
                || collider is TerrainCollider
                || collider.GetComponentInParent<Animator>() != null
                || collider.bounds.max.y <= groundY + 0.25f)
            {
                continue;
            }
            return false;
        }

        Vector3 travelStart = start + Vector3.up * 1.1f;
        Vector3 travelEnd = new Vector3(point.x, groundY + 1.1f, point.z);
        Vector3 travelLine = travelEnd - travelStart;
        float travelDistance = travelLine.magnitude;
        if (travelDistance > 0.1f)
        {
            RaycastHit[] travelHits = Physics.SphereCastAll(
                travelStart,
                0.72f,
                travelLine / travelDistance,
                travelDistance,
                ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < travelHits.Length; i++)
            {
                Collider collider = travelHits[i].collider;
                if (collider == null
                    || collider is TerrainCollider
                    || collider.GetComponentInParent<Animator>() != null
                    || collider.bounds.max.y <= Mathf.Min(start.y, groundY) + 0.25f)
                {
                    continue;
                }
                return false;
            }
        }

        if (!hasPoliceWitnessViewPose)
        {
            return true;
        }

        Vector3 focus = new Vector3(point.x, groundY + 1.35f, point.z);
        Vector3 sightLine = focus - policeWitnessViewPosition;
        float sightDistance = sightLine.magnitude;
        if (sightDistance < 0.1f)
        {
            return true;
        }

        RaycastHit[] sightHits = Physics.RaycastAll(
            policeWitnessViewPosition,
            sightLine / sightDistance,
            sightDistance - 0.1f,
            ~0,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < sightHits.Length; i++)
        {
            Collider collider = sightHits[i].collider;
            if (collider == null
                || collider is TerrainCollider
                || collider.GetComponentInParent<Animator>() != null)
            {
                continue;
            }
            return false;
        }
        return true;
    }

    private void ApplyDistantHarassmentFieldOfView(
        Transform firstActor,
        Transform secondActor)
    {
        if (firstActor == null || secondActor == null)
        {
            return;
        }

        Vector3 focus = (firstActor.position + secondActor.position) * 0.5f;
        if (GetFlatDistance(policeWitnessViewPosition, focus) < 35f)
        {
            return;
        }

        Transform view = incidentCameraView != null
            ? incidentCameraView
            : GetPlayerViewTransform();
        Camera camera = view != null ? view.GetComponent<Camera>() : null;
        if (camera == null && view != null)
        {
            camera = view.GetComponentInChildren<Camera>(true);
        }
        if (camera == null)
        {
            return;
        }

        if (!witnessZoomApplied)
        {
            witnessZoomCamera = camera;
            witnessOriginalFieldOfView = camera.fieldOfView;
            witnessZoomApplied = true;
        }
        camera.fieldOfView = Mathf.Clamp(distantHarassmentFieldOfView, 12f, 40f);
    }

    private void RestoreWitnessCameraFieldOfView()
    {
        if (witnessZoomApplied && witnessZoomCamera != null)
        {
            witnessZoomCamera.fieldOfView = witnessOriginalFieldOfView;
        }
        witnessZoomCamera = null;
        witnessZoomApplied = false;
    }

    private void HoldPoliceWitnessView()
    {
        if (!hasPoliceWitnessViewPose)
        {
            CapturePoliceWitnessViewPose();
        }
        if (!hasPoliceWitnessViewPose)
        {
            return;
        }

        if (incidentCameraView == null)
        {
            incidentCameraView = GetPlayerViewTransform();
        }
        if (incidentCameraView == null)
        {
            return;
        }

        if (incidentCameraPoseLock == null)
        {
            incidentCameraTrackedPoseDrivers = DisableCameraTrackedPoseDrivers(incidentCameraView);
            incidentCameraPoseLock = BeginCinematicCameraPoseLock(incidentCameraView);
            incidentHiddenHandRenderers = HidePlayerHandRenderers(
                out incidentHiddenHandRendererStates);
        }

        SetCinematicCameraPose(
            incidentCameraView,
            incidentCameraPoseLock,
            policeWitnessViewPosition,
            policeWitnessViewRotation);
    }

    private void HoldPoliceWitnessViewTowardsActors(
        Transform firstActor,
        Transform secondActor)
    {
        if (!hasPoliceWitnessViewPose)
        {
            CapturePoliceWitnessViewPose();
        }
        if (!hasPoliceWitnessViewPose)
        {
            return;
        }
        if (incidentCameraView == null)
        {
            incidentCameraView = GetPlayerViewTransform();
        }
        if (incidentCameraView == null)
        {
            return;
        }
        if (incidentCameraPoseLock == null)
        {
            incidentCameraTrackedPoseDrivers = DisableCameraTrackedPoseDrivers(incidentCameraView);
            incidentCameraPoseLock = BeginCinematicCameraPoseLock(incidentCameraView);
            incidentHiddenHandRenderers = HidePlayerHandRenderers(
                out incidentHiddenHandRendererStates);
        }

        GetStableIncidentFrame(
            firstActor,
            secondActor,
            incidentCameraMinimumDistance,
            out Vector3 focus,
            out float verticalExtent,
            out float ignoredDistance);
        focus.y -= verticalExtent * 0.52f;
        HoldPoliceWitnessViewTowardsPoint(focus);
    }

    private void HoldPoliceWitnessViewTowardsPoint(Vector3 focus)
    {
        if (!hasPoliceWitnessViewPose)
        {
            CapturePoliceWitnessViewPose();
        }
        if (!hasPoliceWitnessViewPose)
        {
            return;
        }
        if (incidentCameraView == null)
        {
            incidentCameraView = GetPlayerViewTransform();
        }
        if (incidentCameraView == null)
        {
            return;
        }
        if (incidentCameraPoseLock == null)
        {
            incidentCameraTrackedPoseDrivers = DisableCameraTrackedPoseDrivers(incidentCameraView);
            incidentCameraPoseLock = BeginCinematicCameraPoseLock(incidentCameraView);
            incidentHiddenHandRenderers = HidePlayerHandRenderers(
                out incidentHiddenHandRendererStates);
        }

        Vector3 lookDirection = focus - policeWitnessViewPosition;
        Quaternion rotation = lookDirection.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(lookDirection.normalized, Vector3.up)
            : policeWitnessViewRotation;
        SetCinematicCameraPose(
            incidentCameraView,
            incidentCameraPoseLock,
            policeWitnessViewPosition,
            rotation);
    }

    private IEnumerator DragVictimWithFixedWitnessCameraRoutine(
        Transform police,
        Transform victim,
        Vector3 victimDestination,
        float seconds)
    {
        if (police == null || victim == null)
        {
            yield break;
        }

        Vector3 travelDirection = victimDestination - victim.position;
        travelDirection.y = 0f;
        if (travelDirection.sqrMagnitude < 0.01f)
        {
            travelDirection = Vector3.ProjectOnPlane(police.forward, Vector3.up);
        }
        if (travelDirection.sqrMagnitude < 0.01f)
        {
            travelDirection = Vector3.forward;
        }
        travelDirection.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, travelDirection).normalized;
        Quaternion walkingRotation = Quaternion.LookRotation(travelDirection, Vector3.up);
        victim.rotation = walkingRotation;
        police.rotation = walkingRotation;
        Quaternion victimWalkingRotation = AlignActorVisibleForward(victim, travelDirection);
        Quaternion policeWalkingRotation = AlignActorVisibleForward(police, travelDirection);
        victim.rotation = victimWalkingRotation;
        police.rotation = policeWalkingRotation;
        Chapter1NpcGrounding policeGrounder = EnsureCinematicActorGrounding(
            police,
            true);

        Chapter1NpcGrounding victimGrounder = victim.GetComponent<Chapter1NpcGrounding>();
        bool alreadyBeingCarried = victimGrounder != null && !victimGrounder.enabled;
        if (!alreadyBeingCarried)
        {
            victimGrounder = EnsureCinematicActorGrounding(victim, true);
        }
        if (victimGrounder != null)
        {
            victimGrounder.enabled = false;
        }

        AlignPoliceVisualBesideVictim(police, victim, side);
        EnsureCinematicActorGrounding(police, true);

        if (policeGrounder != null)
        {
            policeGrounder.enabled = false;
        }

        float policeRootToBottom = 0f;
        if (TryGetVisibleBounds(police, out Bounds policeBounds))
        {
            policeRootToBottom = police.position.y - policeBounds.min.y;
        }
        float victimRootToBottom = 0f;
        if (TryGetVisibleBounds(victim, out Bounds victimBounds))
        {
            victimRootToBottom = victim.position.y - victimBounds.min.y;
        }

        Vector3 victimStart = victim.position;
        Vector3 policeStart = police.position;
        float victimLiftHeight = alreadyBeingCarried
            ? 0f
            : Mathf.Clamp(GetVisibleRigHeight(victim) * 0.18f, 0.42f, 1.35f);
        Vector3 policeOffset = police.position - victim.position;
        BeginHarassmentPerformance(police, victim);
        if (victimResistanceMotion != null)
        {
            victimResistanceMotion.SetCarried(true);
        }
        HoldPoliceWitnessViewTowardsActors(police, victim);

        Vector3 victimTarget = victimDestination;
        float victimStartGroundY = TryGetIncidentSurfaceY(
            victimStart,
            out float sampledVictimStartGroundY)
                ? sampledVictimStartGroundY
                : victimStart.y - victimRootToBottom;
        float victimTargetGroundY = TryGetIncidentSurfaceY(
            victimTarget,
            out float sampledVictimTargetGroundY)
                ? sampledVictimTargetGroundY
                : victimStartGroundY;
        victimTarget.y = victimTargetGroundY
            + victimRootToBottom
            + victimLiftHeight;
        Vector3 policeTarget = victimTarget + policeOffset;
        float policeStartGroundY = TryGetIncidentSurfaceY(
            policeStart,
            out float sampledPoliceStartGroundY)
                ? sampledPoliceStartGroundY
                : policeStart.y - policeRootToBottom;
        float policeTargetGroundY = TryGetIncidentSurfaceY(
            policeTarget,
            out float sampledPoliceTargetGroundY)
                ? sampledPoliceTargetGroundY
                : policeStartGroundY;
        policeTarget.y = policeTargetGroundY + policeRootToBottom;
        PlayPoliceWalkAnimation(
            police,
            policeSecondWalkAnimationPhase,
            policeSecondWalkAnimatorSpeed * 0.72f);
        Chapter1PoliceRunAnimator walkFallback = BeginPoliceRiggedWalk(
            police,
            policeSecondWalkAnimationPhase);

        float elapsed = 0f;
        float duration = Mathf.Max(1.2f, seconds);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            float resistance = Mathf.Sin(elapsed * 10.5f) * (1f - progress * 0.35f);
            float liftProgress = alreadyBeingCarried
                ? 1f
                : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.18f));

            Vector3 nextVictim = Vector3.Lerp(victimStart, victimTarget, eased)
                + side * resistance * 0.065f;
            float nextVictimGroundY = TryGetIncidentSurfaceY(
                nextVictim,
                out float sampledNextVictimGroundY)
                    ? sampledNextVictimGroundY
                    : Mathf.Lerp(victimStartGroundY, victimTargetGroundY, eased);
            nextVictim.y = nextVictimGroundY
                + victimRootToBottom
                + victimLiftHeight * liftProgress;
            Vector3 nextPolice = Vector3.Lerp(policeStart, policeTarget, eased)
                + side * resistance * 0.012f;
            float nextPoliceGroundY = TryGetIncidentSurfaceY(
                nextPolice,
                out float sampledNextPoliceGroundY)
                    ? sampledNextPoliceGroundY
                    : Mathf.Lerp(policeStartGroundY, policeTargetGroundY, eased);
            nextPolice.y = nextPoliceGroundY + policeRootToBottom;
            victim.position = nextVictim;
            police.position = nextPolice;
            victim.rotation = victimWalkingRotation;
            police.rotation = policeWalkingRotation;
            HoldPoliceWitnessViewTowardsActors(police, victim);
            yield return null;
        }

        victim.position = victimTarget;
        police.position = policeTarget;
        victim.rotation = victimWalkingRotation;
        police.rotation = policeWalkingRotation;
        EndPoliceRiggedRun(walkFallback);
        ResetPoliceAnimatorSpeed(police);
        PlayAnimatorStateIfAvailable(police, policeIdleStateName);
        if (policeGrounder != null)
        {
            policeGrounder.enabled = true;
            policeGrounder.SnapImmediately();
        }
        else
        {
            EnsureCinematicActorGrounding(police, true);
        }
        BeginHarassmentPerformance(police, victim);
        if (victimResistanceMotion != null)
        {
            victimResistanceMotion.SetCarried(true);
        }
        HoldPoliceWitnessViewTowardsActors(police, victim);
    }

    private void BeginHarassmentPerformance(Transform police, Transform victim)
    {
        if (police == null || victim == null)
        {
            return;
        }

        Animator victimAnimator = victim.GetComponentInChildren<Animator>(true);
        victimResistanceMotion = victim.GetComponent<Chapter1VictimResistanceMotion>();
        if (victimResistanceMotion == null)
        {
            victimResistanceMotion = victim.gameObject.AddComponent<Chapter1VictimResistanceMotion>();
        }
        victimResistanceMotion.BeginResistance(victimAnimator, police, 0.72f);
        Chapter1NpcGrounding victimGrounder = victim.GetComponent<Chapter1NpcGrounding>();
        victimResistanceMotion.SetCarried(
            victimGrounder != null && !victimGrounder.enabled);

        Animator policeAnimator = police.GetComponentInChildren<Animator>(true);
        harassingPoliceMotion = police.GetComponent<Chapter1PoliceIncidentMotion>();
        if (harassingPoliceMotion == null)
        {
            harassingPoliceMotion = police.gameObject.AddComponent<Chapter1PoliceIncidentMotion>();
        }
        harassingPoliceMotion.BeginHarassment(policeAnimator, victim);
    }

    private void StopIncidentActorMotions(bool hideBaton)
    {
        if (victimResistanceMotion != null)
        {
            victimResistanceMotion.StopResistance();
        }
        if (harassingPoliceMotion != null)
        {
            harassingPoliceMotion.StopMotion(true);
        }
        if (batonPoliceMotion != null && batonPoliceMotion != harassingPoliceMotion)
        {
            batonPoliceMotion.StopMotion(hideBaton);
        }
    }

    private Chapter1NpcGrounding EnsureCinematicActorGrounding(
        Transform actor,
        bool snapImmediately)
    {
        if (actor == null)
        {
            return null;
        }

        Animator animator = actor.GetComponentInChildren<Animator>(true);
        Chapter1NpcGrounding grounder = actor.GetComponent<Chapter1NpcGrounding>();
        if (grounder == null)
        {
            grounder = actor.gameObject.AddComponent<Chapter1NpcGrounding>();
        }

        grounder.Configure(animator, guidedGroundLayers);
        Chapter1IncidentRig incidentRig = actor.GetComponent<Chapter1IncidentRig>();
        if (incidentRig != null && incidentRig.isActiveAndEnabled && incidentRig.Height > 0f)
        {
            // The incident rig accounts for the actual shoe soles. The older
            // ankle-based correction would overwrite that height each frame.
            grounder.enabled = false;
            if (snapImmediately && TryGetIncidentSurfaceY(actor.position, out float incidentGround))
                incidentRig.Ground(incidentGround);
            return grounder;
        }
        grounder.footClearance = 0.018f;
        grounder.hardSnapThreshold = 0.08f;
        grounder.followSpeed = 32f;
        grounder.maximumCorrection = 30f;
        grounder.enabled = true;
        if (snapImmediately)
        {
            grounder.SnapImmediately();
        }
        return grounder;
    }

    private IEnumerator DragVictimToHutRoutine(
        Transform police,
        Transform victim,
        Vector3 hutPoint,
        float seconds)
    {
        if (police == null || victim == null)
        {
            yield break;
        }

        EnsureCinematicActorGrounding(police, true);
        EnsureCinematicActorGrounding(victim, true);
        if (victimResistanceMotion == null || !victimResistanceMotion.isActiveAndEnabled)
        {
            BeginHarassmentPerformance(police, victim);
        }

        Vector3 victimStart = victim.position;
        Vector3 policeStart = police.position;
        Vector3 travelDirection = hutPoint - victimStart;
        travelDirection.y = 0f;
        if (travelDirection.sqrMagnitude < 0.01f)
        {
            travelDirection = police.forward;
            travelDirection.y = 0f;
        }
        travelDirection.Normalize();

        Vector3 side = Vector3.Cross(Vector3.up, travelDirection).normalized;
        float pairOffset = Mathf.Clamp(
            GetActorStandingHeight(victim) * 0.23f,
            0.40f,
            0.58f);
        Vector3 victimTarget = hutPoint - travelDirection * 0.12f;
        // Keep the victim on the officer's right-hand side for the whole drag.
        // Both roots travel as one pair so the grabbing hand cannot drift away.
        Vector3 policeTarget = victimTarget
            - side * pairOffset
            - travelDirection * 0.08f;
        Quaternion policeRotation = Quaternion.LookRotation(travelDirection, Vector3.up);
        Quaternion victimRotation = policeRotation;

        PlayPoliceWalkAnimation(police, policeSecondWalkAnimationPhase, policeSecondWalkAnimatorSpeed);

        Transform playerView = GetPlayerViewTransform();
        Vector3 originalViewPosition = playerView != null ? playerView.position : Vector3.zero;
        Quaternion originalViewRotation = playerView != null ? playerView.rotation : Quaternion.identity;
        Vector3 originalViewLocalPosition = playerView != null ? playerView.localPosition : Vector3.zero;
        Quaternion originalViewLocalRotation = playerView != null ? playerView.localRotation : Quaternion.identity;
        List<Behaviour> trackedDrivers = playerView != null
            ? DisableCameraTrackedPoseDrivers(playerView)
            : null;
        Chapter1CinematicCameraPoseLock poseLock = playerView != null
            ? BeginCinematicCameraPoseLock(playerView)
            : null;
        Vector3 initialLookPoint;
        float dragVerticalExtent;
        float dragFramingDistance;
        GetStableIncidentFrame(
            police,
            victim,
            5f,
            out initialLookPoint,
            out dragVerticalExtent,
            out dragFramingDistance);
        // Film along the travel axis so the side-by-side police and victim do
        // not visually collapse into one silhouette.
        Vector3 dragPreferredDirection = (
            -travelDirection + side * 0.18f).normalized;
        Vector3 clearDragCameraPosition = GetDirectIncidentCameraPosition(
            initialLookPoint,
            police,
            victim,
            dragPreferredDirection,
            dragFramingDistance,
            dragVerticalExtent);
        Vector3 dragCameraTarget = clearDragCameraPosition;
        Vector3 smoothedCameraPosition = originalViewPosition;
        Vector3 dragLookTarget = initialLookPoint;
        Vector3 smoothedLookPoint = initialLookPoint;
        float nextCameraRefresh = 0f;

        float duration = Mathf.Max(1.2f, seconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            float struggle = Mathf.Sin(elapsed * 9.5f) * (1f - progress * 0.45f);

            Vector3 nextPolice = Vector3.Lerp(policeStart, policeTarget, eased);
            nextPolice.y = police.position.y;
            police.position = nextPolice;
            police.rotation = Quaternion.Slerp(police.rotation, policeRotation, Time.deltaTime * 8f);

            Vector3 nextVictim = Vector3.Lerp(victimStart, victimTarget, eased)
                + side * (struggle * 0.08f);
            nextVictim.y = victim.position.y;
            victim.position = nextVictim;
            victim.rotation = Quaternion.Slerp(victim.rotation, victimRotation, Time.deltaTime * 6f);

            if (playerView != null)
            {
                if (elapsed >= nextCameraRefresh)
                {
                    GetStableIncidentFrame(
                        police,
                        victim,
                        5f,
                        out dragLookTarget,
                        out dragVerticalExtent,
                        out dragFramingDistance);
                    dragCameraTarget = GetDirectIncidentCameraPosition(
                        dragLookTarget,
                        police,
                        victim,
                        dragPreferredDirection,
                        dragFramingDistance,
                        dragVerticalExtent);
                    nextCameraRefresh = elapsed + 0.16f;
                }

                float followBlend = 1f - Mathf.Exp(-5.5f * Time.deltaTime);
                smoothedCameraPosition = Vector3.Lerp(
                    smoothedCameraPosition,
                    dragCameraTarget,
                    followBlend);
                smoothedLookPoint = Vector3.Lerp(
                    smoothedLookPoint,
                    dragLookTarget,
                    followBlend);
                Quaternion desiredCameraRotation = Quaternion.LookRotation(
                    (smoothedLookPoint - smoothedCameraPosition).normalized,
                    Vector3.up);
                float cameraBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.14f));
                SetCinematicCameraPose(
                    playerView,
                    poseLock,
                    Vector3.Lerp(originalViewPosition, smoothedCameraPosition, cameraBlend),
                    Quaternion.Slerp(originalViewRotation, desiredCameraRotation, cameraBlend));
            }

            yield return null;
        }

        SetHorizontalPosition(police, policeTarget);
        SetHorizontalPosition(victim, victimTarget);
        police.rotation = policeRotation;
        victim.rotation = victimRotation;
        ResetPoliceAnimatorSpeed(police);
        PlayAnimatorStateIfAvailable(police, policeIdleStateName);

        if (playerView != null)
        {
            yield return new WaitForSeconds(0.45f);
            Vector3 currentPosition = playerView.position;
            Quaternion currentRotation = playerView.rotation;
            float returnElapsed = 0f;
            const float returnDuration = 0.55f;
            while (returnElapsed < returnDuration)
            {
                returnElapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(returnElapsed / returnDuration));
                SetCinematicCameraPose(
                    playerView,
                    poseLock,
                    Vector3.Lerp(currentPosition, originalViewPosition, t),
                    Quaternion.Slerp(currentRotation, originalViewRotation, t));
                yield return null;
            }

            EndCinematicCameraPoseLock(poseLock);
            playerView.localPosition = originalViewLocalPosition;
            playerView.localRotation = originalViewLocalRotation;
            RestoreCameraTrackedPoseDrivers(trackedDrivers);
        }
    }

    private IEnumerator PoliceBatonAttackPlayerRoutine(Transform police)
    {
        if (police == null)
        {
            yield return new WaitForSeconds(1f);
            yield break;
        }

        Transform playerGroundRoot = GetDancePlayerRoot();
        Transform playerView = incidentCameraView != null
            ? incidentCameraView
            : GetPlayerViewTransform();
        Vector3 targetPosition = incidentCameraView != null && playerView != null
            ? playerView.position
            : (playerGroundRoot != null
                ? playerGroundRoot.position
                : (playerView != null ? playerView.position : police.position + police.forward * 2f));
        targetPosition.y = police.position.y;

        EnsureCinematicActorGrounding(police, true);
        float batonConfrontDistance = GetIncidentPersonalSpace(
            police,
            null,
            0.43f,
            1.25f);
        Animator policeAnimator = police.GetComponentInChildren<Animator>(true);
        bool usesWalkState = HasAnimatorState(police, policeWalkStateName);
        if (usesWalkState)
        {
            PlayPoliceWalkAnimation(
                police,
                policeSecondWalkAnimationPhase,
                policeSecondWalkAnimatorSpeed * 0.62f);
        }
        Chapter1PoliceRunAnimator approachWalkFallback = usesWalkState
            ? null
            : BeginPoliceWalkingFallback(police, policeSecondWalkAnimationPhase);
        Vector3 approachDestination;
        if (playerView != null)
        {
            Vector3 cameraForward = Vector3.ProjectOnPlane(
                playerView.forward,
                Vector3.up);
            if (cameraForward.sqrMagnitude < 0.01f)
            {
                cameraForward = targetPosition - police.position;
                cameraForward.y = 0f;
            }
            if (cameraForward.sqrMagnitude < 0.01f)
            {
                cameraForward = police.forward;
            }
            cameraForward.Normalize();

            approachDestination = playerView.position
                + cameraForward * batonConfrontDistance;
            approachDestination.y = police.position.y;
        }
        else
        {
            Vector3 approach = targetPosition - police.position;
            approach.y = 0f;
            approachDestination = approach.sqrMagnitude > 0.01f
                ? targetPosition - approach.normalized * batonConfrontDistance
                : police.position;
        }

        float rootToBottom = 0f;
        if (TryGetVisibleBounds(police, out Bounds policeBounds))
        {
            rootToBottom = police.position.y - policeBounds.min.y;
        }
        if (TryGetPhysicsGroundY(police, approachDestination, out float approachGroundY)
            || TryGetIncidentSurfaceY(approachDestination, out approachGroundY))
        {
            approachDestination.y = approachGroundY + rootToBottom;
        }

        float approachDistance = Vector3.ProjectOnPlane(
            approachDestination - police.position,
            Vector3.up).magnitude;
        float approachSeconds = Mathf.Clamp(
            approachDistance / 1.8f,
            Mathf.Max(1.8f, policeApproachPlayerSeconds),
            7.5f);
        yield return MoveTransform(police, approachDestination, approachSeconds);
        EndPoliceRiggedRun(approachWalkFallback);
        ResetPoliceAnimatorSpeed(police);
        PlayAnimatorStateIfAvailable(police, policeIdleStateName);

        Vector3 facePlayer = targetPosition - police.position;
        facePlayer.y = 0f;
        if (facePlayer.sqrMagnitude > 0.01f)
        {
            police.rotation = Quaternion.LookRotation(facePlayer.normalized, Vector3.up);
        }

        batonPoliceMotion = police.GetComponent<Chapter1PoliceIncidentMotion>();
        if (batonPoliceMotion == null)
        {
            batonPoliceMotion = police.gameObject.AddComponent<Chapter1PoliceIncidentMotion>();
        }
        batonPoliceMotion.BeginBatonStrike(policeAnimator, playerView != null ? playerView : playerGroundRoot);

        Vector3 originalViewPosition = playerView != null ? playerView.position : Vector3.zero;
        Quaternion originalViewRotation = playerView != null ? playerView.rotation : Quaternion.identity;
        List<Behaviour> trackedDrivers = playerView != null
            ? DisableCameraTrackedPoseDrivers(playerView)
            : null;
        Chapter1CinematicCameraPoseLock poseLock = playerView != null
            ? BeginCinematicCameraPoseLock(playerView)
            : null;

        bool impactPlayed = false;
        float duration = Mathf.Max(0.8f, policeBatonStrikeSeconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            batonPoliceMotion.SetStrikeProgress(progress);

            if (!impactPlayed && progress >= 0.69f)
            {
                impactPlayed = true;
                PlayPoliceEventClip(struggleClip);
            }

            if (playerView != null)
            {
                Vector3 policeFocus = GetPoliceVisualFocusPoint(police, null, 1.35f);
                Vector3 shake = Vector3.zero;
                if (progress >= 0.66f && progress <= 0.9f)
                {
                    float hitPhase = (progress - 0.66f) / 0.24f;
                    float envelope = Mathf.Sin(Mathf.Clamp01(hitPhase) * Mathf.PI);
                    shake = playerView.right * Mathf.Sin(elapsed * 65f) * 0.08f * envelope
                        + Vector3.down * envelope * 0.055f;
                }

                Vector3 cameraPosition = originalViewPosition + shake;
                Quaternion cameraRotation = Quaternion.LookRotation(
                    (policeFocus - cameraPosition).normalized,
                    Vector3.up);
                SetCinematicCameraPose(playerView, poseLock, cameraPosition, cameraRotation);
            }

            if (fadeCanvas != null)
            {
                float hitFlash = progress >= 0.69f && progress <= 0.88f
                    ? Mathf.Sin((progress - 0.69f) / 0.19f * Mathf.PI) * 0.38f
                    : 0f;
                fadeCanvas.alpha = Mathf.Max(0f, hitFlash);
            }
            yield return null;
        }

        batonPoliceMotion.SetStrikeProgress(1f);
        batonPoliceMotion.StopMotion(true);
        PlayAnimatorStateIfAvailable(police, policeIdleStateName);
        if (fadeCanvas != null)
        {
            fadeCanvas.alpha = 0f;
        }

        if (playerView != null)
        {
            Vector3 downedPosition = originalViewPosition
                + originalViewRotation * Vector3.right * 0.12f;
            bool foundGround = TryGetPhysicsGroundY(
                playerGroundRoot,
                originalViewPosition,
                out float groundY);
            if (!foundGround)
            {
                foundGround = TryGetIncidentSurfaceY(
                    originalViewPosition,
                    out groundY);
            }
            downedPosition.y = foundGround
                ? groundY + Mathf.Max(0.16f, knockoutCameraHeightAboveGround)
                : originalViewPosition.y - 1.25f;
            downedPosition.y = Mathf.Min(
                downedPosition.y,
                originalViewPosition.y - 0.7f);

            Vector3 downedFocus = GetPoliceVisualFocusPoint(police, null, 1.05f);
            Vector3 downedLookDirection = downedFocus - downedPosition;
            Quaternion downedLookRotation = downedLookDirection.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(downedLookDirection.normalized, Vector3.up)
                : originalViewRotation;
            Quaternion downedRotation = downedLookRotation
                * Quaternion.AngleAxis(knockoutCameraRollDegrees, Vector3.forward);

            Vector3 fallStartPosition = playerView.position;
            Quaternion fallStartRotation = playerView.rotation;
            float fallDuration = Mathf.Max(0.35f, knockoutCameraFallSeconds);
            float fallElapsed = 0f;
            while (fallElapsed < fallDuration)
            {
                fallElapsed += Time.deltaTime;
                float fallProgress = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01(fallElapsed / fallDuration));
                SetCinematicCameraPose(
                    playerView,
                    poseLock,
                    Vector3.Lerp(fallStartPosition, downedPosition, fallProgress),
                    Quaternion.Slerp(fallStartRotation, downedRotation, fallProgress));
                yield return null;
            }

            knockoutCameraPosition = downedPosition;
            knockoutCameraRotation = downedRotation;
            SetCinematicCameraPose(
                playerView,
                poseLock,
                knockoutCameraPosition,
                knockoutCameraRotation);

            // 不恢復頭戴追蹤與原本站姿；倒地視點持續到本章結束。
            if (trackedDrivers != null && trackedDrivers.Count > 0)
            {
                incidentCameraTrackedPoseDrivers = trackedDrivers;
            }
        }

        playerKnockedOut = true;
        ShowKnockoutDizzyEffect();
        Debug.Log("[Chapter1] Player knocked out; floor view and rotating dizzy effect enabled.");
    }

    private static void SetHorizontalPosition(Transform actor, Vector3 target)
    {
        if (actor == null)
        {
            return;
        }
        Vector3 position = actor.position;
        position.x = target.x;
        position.z = target.z;
        actor.position = position;
    }

    private IEnumerator FrameHutEntranceRoutine(Transform hutEntrance, float seconds)
    {
        if (hutEntrance == null)
        {
            yield break;
        }

        if (incidentCameraView == null || incidentCameraPoseLock == null)
        {
            yield return CinematicPanTo(hutEntrance, seconds);
            yield break;
        }

        Vector3 startPosition = incidentCameraView.position;
        Quaternion startRotation = incidentCameraView.rotation;
        Vector3 focus = hutEntrance.position + Vector3.up * 1.35f;
        Vector3 outward = focus - GetFireCenterPosition();
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = startPosition - focus;
            outward.y = 0f;
        }
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = -hutEntrance.forward;
        }
        outward.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
        Vector3 preferredDirection = (outward + side * 0.32f).normalized;
        Vector3 desiredPosition = GetDirectIncidentCameraPosition(
            focus,
            null,
            null,
            preferredDirection,
            Mathf.Max(incidentCameraMinimumDistance, 5.8f),
            1.1f);
        Quaternion desiredRotation = Quaternion.LookRotation(
            (focus - desiredPosition).normalized,
            Vector3.up);

        float duration = Mathf.Max(0.2f, seconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            SetCinematicCameraPose(
                incidentCameraView,
                incidentCameraPoseLock,
                Vector3.Lerp(startPosition, desiredPosition, t),
                Quaternion.Slerp(startRotation, desiredRotation, t));
            yield return null;
        }

        SetCinematicCameraPose(
            incidentCameraView,
            incidentCameraPoseLock,
            desiredPosition,
            desiredRotation);
    }

    private AudioClip GetHutCryClip()
    {
        AudioClip scream = Resources.Load<AudioClip>(
            "Chapter1Voice/10_hut_female_scream");
        if (scream != null)
        {
            return scream;
        }

        if (!loggedMissingHutScream)
        {
            loggedMissingHutScream = true;
            Debug.LogWarning(
                "[Chapter1] Missing Resources/Chapter1Voice/10_hut_female_scream; "
                + "the hut scene will remain silent instead of using dialogue audio.");
        }

        return null;
    }

    private IEnumerator WatchFallbackRoutine()
    {
        Transform draggingPolice = secondaryPoliceActor != null ? secondaryPoliceActor : primaryPoliceActor;
        HoldPoliceWitnessViewTowardsActors(draggingPolice, femaleVillagerActor);
        yield return PlayCinematicSpeakerLine(
            draggingPolice,
            "日警",
            "都給我安靜。你們最好記住自己的身分。",
            policeWatchCommandVoice,
            3.2f);
        StageHarassmentPairForWitness(
            draggingPolice,
            femaleVillagerActor);
        BeginHarassmentPerformance(
            draggingPolice,
            femaleVillagerActor);
        HoldPoliceWitnessViewTowardsActors(draggingPolice, femaleVillagerActor);

        if (femaleVillagerActor != null && draggingPolice != null && hutEntrancePoint != null)
        {
            yield return DragVictimWithFixedWitnessCameraRoutine(
                draggingPolice,
                femaleVillagerActor,
                hutEntrancePoint.position,
                Mathf.Max(minimumSlowDragToHutSeconds, dragToHutSeconds));

            StopIncidentActorMotions(true);
            draggingPolice.gameObject.SetActive(false);
            femaleVillagerActor.gameObject.SetActive(false);
            HoldPoliceWitnessViewTowardsPoint(
                hutEntrancePoint.position + Vector3.up * 1.2f);

            float screamDelay = Mathf.Clamp(
                hutScreamDelaySeconds,
                0f,
                2f);
            float interiorSeconds = Mathf.Max(
                screamDelay + 10f,
                hutInteriorHoldSeconds);
            if (screamDelay > 0f)
            {
                yield return new WaitForSeconds(screamDelay);
                HoldPoliceWitnessViewTowardsPoint(
                    hutEntrancePoint.position + Vector3.up * 1.2f);
            }

            PlayPoliceEventClip(GetHutCryClip());
            ShowLine("女性族人", "不要！放開我！", 3.2f);
            float remainingInsideSeconds = interiorSeconds - screamDelay;
            if (remainingInsideSeconds > 0f)
            {
                yield return new WaitForSeconds(remainingInsideSeconds);
                HoldPoliceWitnessViewTowardsPoint(
                    hutEntrancePoint.position + Vector3.up * 1.2f);
            }

            Vector3 outward = GetFireCenterPosition() - hutEntrancePoint.position;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f)
            {
                outward = -hutEntrancePoint.forward;
                outward.y = 0f;
            }
            outward.Normalize();

            SetHorizontalPosition(
                femaleVillagerActor,
                hutEntrancePoint.position - outward * 0.18f);
            SetHorizontalPosition(
                draggingPolice,
                hutEntrancePoint.position - outward * 0.5f);
            draggingPolice.gameObject.SetActive(true);
            femaleVillagerActor.gameObject.SetActive(true);
            EnsureCinematicActorGrounding(draggingPolice, true);
            EnsureCinematicActorGrounding(femaleVillagerActor, true);
            BeginHarassmentPerformance(draggingPolice, femaleVillagerActor);

            Vector3 outsidePoint = hutEntrancePoint.position + outward * 2.3f;
            yield return DragVictimWithFixedWitnessCameraRoutine(
                draggingPolice,
                femaleVillagerActor,
                outsidePoint,
                Mathf.Max(2.5f, dragVictimBackOutSeconds));
            StopIncidentActorMotions(true);
        }
        else
        {
            StopIncidentActorMotions(true);
            PlayPoliceEventClip(GetHutCryClip());
            yield return new WaitForSeconds(3.2f);
        }
    }

    private IEnumerator InterveneFallbackRoutine()
    {
        StopIncidentActorMotions(true);
        Transform attackingPolice = secondaryPoliceActor != null
            ? secondaryPoliceActor
            : primaryPoliceActor;

        yield return PoliceBatonAttackPlayerRoutine(attackingPolice);
    }

    private IEnumerator EndingFallbackRoutine()
    {

        StopIncidentActorMotions(true);
        if (!playerKnockedOut)
        {
            ReleaseIncidentCameraLock();
        }

        Transform first = primaryPoliceActor;
        Transform second = secondaryPoliceActor;
        Vector3 target;
        if (policeExitPoint != null)
        {
            target = policeExitPoint.position;
        }
        else
        {
            Vector3 center = GetFireCenterPosition();
            Vector3 away = first != null ? first.position - center : Vector3.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            target = center + away.normalized * 12f;
        }

        yield return MovePolicePairToExit(
            first,
            second,
            target,
            Mathf.Max(minimumPoliceExitSeconds, policeExitSeconds));
        yield return new WaitForSeconds(1.2f);
    }

    private IEnumerator MoveInterveningVillagersTowardPolice(float seconds)
    {
        if (interveneVillagers == null || interveneVillagers.Length == 0 || primaryPoliceActor == null)
        {
            yield return new WaitForSeconds(seconds);
            yield break;
        }

        Vector3[] starts = new Vector3[interveneVillagers.Length];
        Vector3[] ends = new Vector3[interveneVillagers.Length];
        for (int i = 0; i < interveneVillagers.Length; i++)
        {
            Transform actor = interveneVillagers[i];
            if (actor == null) continue;
            starts[i] = actor.position;
            Vector3 dir = actor.position - primaryPoliceActor.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.right * (i + 1);
            ends[i] = primaryPoliceActor.position + dir.normalized * (0.7f + i * 0.18f);
        }

        float elapsed = 0f;
        float duration = Mathf.Max(0.1f, seconds);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            for (int i = 0; i < interveneVillagers.Length; i++)
            {
                if (interveneVillagers[i] != null)
                    interveneVillagers[i].position = Vector3.Lerp(starts[i], ends[i], t);
            }
            yield return null;
        }
    }

    private void MakeCasualtiesFall()
    {
        if (casualtyVillagers == null) return;
        for (int i = 0; i < casualtyVillagers.Length; i++)
        {
            Transform casualty = casualtyVillagers[i];
            if (casualty == null) continue;
            Animator animator = casualty.GetComponentInChildren<Animator>();
            if (animator != null && !string.IsNullOrWhiteSpace(villagerFallStateName))
            {
                int hash = Animator.StringToHash(villagerFallStateName);
                if (animator.HasState(0, hash))
                {
                    animator.Play(hash, 0, 0f);
                    continue;
                }
            }
            casualty.Rotate(Vector3.forward, fallbackFallAngle, Space.Self);
        }
    }

    private IEnumerator MoveActorNearTarget(Transform actor, Vector3 targetPosition, float stopDistance, float seconds)
    {
        if (actor == null) yield break;
        Vector3 direction = targetPosition - actor.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) yield break;
        Vector3 destination = targetPosition - direction.normalized * Mathf.Max(0.2f, stopDistance);
        yield return MoveTransform(actor, destination, seconds);
    }

    private IEnumerator MoveTransform(Transform target, Vector3 destination, float seconds)
    {
        if (target == null) yield break;
        Vector3 start = target.position;
        Quaternion startRot = target.rotation;
        Vector3 flat = destination - start;
        flat.y = 0f;
        Quaternion endRot = flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat.normalized, Vector3.up) : startRot;
        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, seconds);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            target.position = Vector3.Lerp(start, destination, t);
            target.rotation = Quaternion.Slerp(startRot, endRot, t);
            yield return null;
        }
        target.position = destination;
    }

    private IEnumerator MoveTwoActorsToPoint(Transform police, Transform villager, Vector3 point, float seconds)
    {
        if (police == null || villager == null) yield break;
        Vector3 policeOffset = police.position - villager.position;
        policeOffset.y = 0f;
        if (policeOffset.sqrMagnitude < 0.05f) policeOffset = Vector3.right * 0.65f;
        policeOffset = policeOffset.normalized * 0.65f;
        Vector3 policeTarget = point + policeOffset;
        Vector3 villagerTarget = point;
        Vector3 pStart = police.position;
        Vector3 vStart = villager.position;
        float elapsed = 0f;
        float duration = Mathf.Max(0.1f, seconds);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            police.position = Vector3.Lerp(pStart, policeTarget, t);
            villager.position = Vector3.Lerp(vStart, villagerTarget, t);
            yield return null;
        }
        police.position = policeTarget;
        villager.position = villagerTarget;
    }

    private IEnumerator MovePolicePairToExit(Transform first, Transform second, Vector3 target, float seconds)
    {
        if (first == null && second == null)
        {
            yield return new WaitForSeconds(Mathf.Max(0.1f, seconds));
            yield break;
        }

        EnsureCinematicActorGrounding(first, true);
        EnsureCinematicActorGrounding(second, true);

        Vector3 firstStart = first != null ? first.position : second.position;
        Vector3 secondStart = second != null ? second.position : first.position;
        Vector3 pairStart = first != null && second != null
            ? (firstStart + secondStart) * 0.5f
            : (first != null ? firstStart : secondStart);
        Transform fixedWitnessView = followPoliceBacksDuringExit
            ? GetPlayerViewTransform()
            : null;
        Vector3 fixedWitnessPosition = playerKnockedOut && fixedWitnessView != null
            ? knockoutCameraPosition
            : (hasPoliceWitnessViewPose
                ? policeWitnessViewPosition
                : (fixedWitnessView != null ? fixedWitnessView.position : Vector3.zero));
        if (fixedWitnessView != null)
        {
            Vector3 awayFromWitness = Vector3.ProjectOnPlane(
                pairStart - fixedWitnessPosition,
                Vector3.up);
            if (awayFromWitness.sqrMagnitude < 0.01f)
            {
                awayFromWitness = Vector3.ProjectOnPlane(
                    hasPoliceWitnessViewPose
                        ? policeWitnessViewRotation * Vector3.forward
                        : fixedWitnessView.forward,
                    Vector3.up);
            }
            if (awayFromWitness.sqrMagnitude < 0.01f)
            {
                awayFromWitness = Vector3.forward;
            }

            awayFromWitness.Normalize();
            float configuredDistance = Vector3.ProjectOnPlane(
                target - pairStart,
                Vector3.up).magnitude;
            float visibleExitDistance = Mathf.Max(configuredDistance, 24f);
            target = pairStart + awayFromWitness * visibleExitDistance;
        }
        Vector3 pathDirection = target - pairStart;
        pathDirection.y = 0f;
        if (pathDirection.sqrMagnitude < 0.01f)
        {
            pathDirection = first != null ? first.forward : second.forward;
            pathDirection.y = 0f;
        }
        pathDirection.Normalize();

        Vector3 sideDirection = Vector3.Cross(Vector3.up, pathDirection).normalized;
        float halfSpacing = GetIncidentPersonalSpace(
            first,
            second,
            0.28f,
            Mathf.Max(0.4f, policePairSpacing * 0.5f));
        Vector3 firstTarget = target - sideDirection * halfSpacing;
        Vector3 secondTarget = target + sideDirection * halfSpacing;
        Quaternion walkingRotation = Quaternion.LookRotation(pathDirection, Vector3.up);

        bool firstUsesAnimator = first != null && HasAnimatorState(first, policeWalkStateName);
        bool secondUsesAnimator = second != null && HasAnimatorState(second, policeWalkStateName);
        if (firstUsesAnimator)
        {
            PlayPoliceWalkAnimation(first, 0f, policeFirstWalkAnimatorSpeed * 0.62f);
        }
        if (secondUsesAnimator)
        {
            PlayPoliceWalkAnimation(second, policeSecondWalkAnimationPhase, policeSecondWalkAnimatorSpeed * 0.62f);
        }

        Chapter1PoliceRunAnimator firstWalk = firstUsesAnimator
            ? null
            : BeginPoliceWalkingFallback(first, 0f);
        Chapter1PoliceRunAnimator secondWalk = secondUsesAnimator
            ? null
            : BeginPoliceWalkingFallback(second, Mathf.PI * 0.65f);

        endingCameraView = fixedWitnessView;
        Vector3 cameraStartPosition = endingCameraView != null
            ? fixedWitnessPosition
            : Vector3.zero;
        GetStableIncidentFrame(
            first,
            second,
            incidentCameraMinimumDistance,
            out Vector3 exitFocus,
            out float exitVerticalExtent,
            out float ignoredExitFramingDistance);
        exitFocus.y += Mathf.Max(0.35f, exitVerticalExtent * 0.32f);
        float exitActorHeight = Mathf.Max(1f, exitVerticalExtent * 2f);
        Vector3 exitLookDirection = exitFocus - cameraStartPosition;
        Vector3 cameraUp = playerKnockedOut
            ? knockoutCameraRotation * Vector3.up
            : Vector3.up;
        if (Vector3.Cross(exitLookDirection, cameraUp).sqrMagnitude < 0.01f)
        {
            cameraUp = Vector3.up;
        }
        Quaternion cameraStartRotation = endingCameraView != null
            && exitLookDirection.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(exitLookDirection.normalized, cameraUp)
                : (playerKnockedOut ? knockoutCameraRotation : Quaternion.identity);
        if (endingCameraView != null)
        {
            HideIncidentShotOccluders(
                cameraStartPosition,
                exitFocus,
                first,
                second,
                Mathf.Max(12f, exitActorHeight * 5f));
            endingCameraTrackedPoseDrivers = DisableCameraTrackedPoseDrivers(endingCameraView);
            endingCameraPoseLock = BeginCinematicCameraPoseLock(endingCameraView);
            endingHiddenHandRenderers = HidePlayerHandRenderers(
                out endingHiddenHandRendererStates);
            SetCinematicCameraPose(
                endingCameraView,
                endingCameraPoseLock,
                cameraStartPosition,
                cameraStartRotation);
        }
        float elapsed = 0f;
        float duration = Mathf.Max(4f, seconds);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float t = Mathf.SmoothStep(0f, 1f, progress);
            float drift = Mathf.Sin(elapsed * policeWalkCadence * Mathf.PI * 2f)
                * policeNaturalLateralDrift;

            if (first != null)
            {
                Vector3 position = Vector3.Lerp(firstStart, firstTarget, t)
                    - sideDirection * drift;
                position.y = first.position.y;
                first.position = position;
                first.rotation = Quaternion.Slerp(first.rotation, walkingRotation, Time.deltaTime * 8f);
            }
            if (second != null)
            {
                Vector3 position = Vector3.Lerp(secondStart, secondTarget, t)
                    + sideDirection * drift;
                position.y = second.position.y;
                second.position = position;
                second.rotation = Quaternion.Slerp(second.rotation, walkingRotation, Time.deltaTime * 8f);
            }

            if (endingCameraView != null)
            {
                SetCinematicCameraPose(
                    endingCameraView,
                    endingCameraPoseLock,
                    cameraStartPosition,
                    cameraStartRotation);
            }

            yield return null;
        }

        SetHorizontalPosition(first, firstTarget);
        SetHorizontalPosition(second, secondTarget);
        if (first != null) first.rotation = walkingRotation;
        if (second != null) second.rotation = walkingRotation;

        EndPoliceRiggedRun(firstWalk);
        EndPoliceRiggedRun(secondWalk);
        ResetPoliceAnimatorSpeed(first);
        ResetPoliceAnimatorSpeed(second);
        PlayAnimatorStateIfAvailable(first, policeIdleStateName);
        PlayAnimatorStateIfAvailable(second, policeIdleStateName);
    }

    private Chapter1PoliceRunAnimator BeginPoliceWalkingFallback(
        Transform actor,
        float phaseOffset)
    {
        if (!useProceduralPoliceWalkFallback || actor == null)
        {
            return null;
        }

        Animator animator = actor.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            return null;
        }

        Chapter1PoliceRunAnimator walk = animator.GetComponent<Chapter1PoliceRunAnimator>();
        if (walk == null)
        {
            walk = animator.gameObject.AddComponent<Chapter1PoliceRunAnimator>();
        }

        bool configured = walk.Configure(
            animator,
            policeWalkCadence,
            policeWalkLegSwing,
            policeWalkKneeBend,
            policeWalkArmSwing,
            policeWalkForwardLeanDegrees);
        return configured && walk.BeginRun(phaseOffset) ? walk : null;
    }

    private void ReleaseEndingCameraLock()
    {
        RestoreIncidentShotOccluders();
        EndCinematicCameraPoseLock(endingCameraPoseLock);
        endingCameraPoseLock = null;
        RestoreCameraTrackedPoseDrivers(endingCameraTrackedPoseDrivers);
        endingCameraTrackedPoseDrivers = null;
        RestorePlayerHandRenderers(
            endingHiddenHandRenderers,
            endingHiddenHandRendererStates);
        endingHiddenHandRenderers = null;
        endingHiddenHandRendererStates = null;
        endingCameraView = null;
    }

    private void ReleaseIncidentCameraLock()
    {
        RestoreWitnessCameraFieldOfView();
        RestoreIncidentShotOccluders();
        EndCinematicCameraPoseLock(incidentCameraPoseLock);
        incidentCameraPoseLock = null;
        RestoreCameraTrackedPoseDrivers(incidentCameraTrackedPoseDrivers);
        incidentCameraTrackedPoseDrivers = null;
        RestorePlayerHandRenderers(
            incidentHiddenHandRenderers,
            incidentHiddenHandRendererStates);
        incidentHiddenHandRenderers = null;
        incidentHiddenHandRendererStates = null;
        incidentCameraView = null;
    }

    private void StopChapterPlayMode()
    {
        // Both doorway choices share the fade. In the Editor it stops Play
        // Mode after the black frame; builds retain their chapter transition.
        Chapter1ToChapter2Transition.BeginTransition();
    }

    private void PlayAnimatorStateIfAvailable(Transform actor, string stateName)
    {
        if (actor == null || string.IsNullOrWhiteSpace(stateName)) return;
        Animator animator = actor.GetComponentInChildren<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null) return;
        int hash = Animator.StringToHash(stateName);
        if (animator.HasState(0, hash)) animator.Play(hash, 0, 0f);
    }

    private void EnsurePoliceDialogueAudioSource()
    {
        if (policeDialogueAudio == null)
        {
            policeDialogueAudio = gameObject.AddComponent<AudioSource>();
        }

        policeDialogueAudio.playOnAwake = false;
        policeDialogueAudio.loop = false;

        // 過場對話先使用 2D，確保玩家不會因角色距離而聽不到。
        policeDialogueAudio.spatialBlend = 0f;
        policeDialogueAudio.volume = Mathf.Clamp01(policeDialogueVolume);
    }

    private IEnumerator PlayPoliceVoicedLine(
        string speaker,
        string line,
        AudioClip voiceClip,
        float fallbackSeconds,
        float volumeScale = 1f,
        bool holdForCaption = false,
        Transform speakerActor = null)
    {
        bool officer = speaker == "日警" || speaker == "日本警察";
        if (officer)
        {
            if (chineseSpeech) chineseSpeech.Stop();
            string clipName = line == WeddingPoliceInsult ? "officer_insult_ja" :
                line == "停止！立刻停止婚禮！" ? "officer_stop_ja" : "officer_quiet_ja";
            voiceClip = Resources.Load<AudioClip>("Chapter1Voice/" + clipName);
        }
        else if (!GameLanguageSettings.ChineseVoice && WeddingRecording(line) is AudioClip localized)
            voiceClip = localized;
        float duration = voiceClip != null
            ? Mathf.Max(0.1f, voiceClip.length)
            : Mathf.Max(0.1f, fallbackSeconds);

        bool mandarin = !officer && GameLanguageSettings.ChineseVoice;
        AudioSource performing = null;
        if (!mandarin && voiceClip)
        {
            EnsurePoliceDialogueAudioSource();
            performing = policeDialogueAudio;
            performing.Stop();
            performing.volume = Mathf.Clamp01(policeDialogueVolume);
            performing.PlayOneShot(voiceClip, Mathf.Max(0f, volumeScale));
        }
        float captionEnd = Time.time + ShowCharacterLine(speakerActor ? speakerActor : NamedSpeaker(speaker),
            speaker, line, duration + .1f, performing);
        if (mandarin)
        {
            while (ChineseSpeech.Busy) yield return null;
            yield return new WaitForSeconds(ChineseSpeech.HasAudio ? .12f : duration);
        }
        else if (voiceClip && policeDialogueAudio)
        {
            while (ChapterExitMenu.Paused || (policeDialogueAudio && policeDialogueAudio.isPlaying)) yield return null;
        }
        else
        {
            yield return new WaitForSeconds(duration);
        }

        if (holdForCaption)
            while (Time.time < captionEnd) yield return null;
    }

    private void PlayPoliceEventClip(AudioClip clip)
    {
        if (clip == null) return;
        if (policeEventAudio == null)
        {
            policeEventAudio = gameObject.AddComponent<AudioSource>();
            policeEventAudio.playOnAwake = false;
            policeEventAudio.spatialBlend = 0f;
        }
        policeEventAudio.PlayOneShot(clip);
    }

    public void SetPlayerControl(bool enabled)
    {
        SetPlayerMovementInput(enabled);
        if (characterController != null)
        {
            characterController.enabled = enabled;
        }
    }

    private void SetPlayerMovementInput(bool allow)
    {
        if (playerController is PCPlayerController player)
        {
            player.MovementInputEnabled = allow;
            player.enabled = true;
        }
        else if (playerController && playerController != this) playerController.enabled = allow;
    }

    public bool IsChapterCompleted()
    {
        return chapterCompleted;
    }

    public ConflictChoice GetLastChoice()
    {
        return lastChoice;
    }

    public int GetDeliveredWineCount()
    {
        return deliveredWineCount;
    }

    public int GetSharedFoodCount()
    {
        return sharedFoodCount;
    }

    public int GetPeopleInjured()
    {
        return peopleInjured;
    }

    public int GetMorale()
    {
        return morale;
    }

    public bool IsFreeExplorationActive()
    {
        if (!freeExplorationUnlocked || policeSequenceStarted || waitingForChoice || chapterCompleted)
        {
            return false;
        }

        return true;
    }

    public bool CanUseDanceInteraction()
    {
        if (!IsFreeExplorationActive() || danceFinished || danceRoutineRunning
            || (weddingElder && (physicalDeliveryAnimating || interactionAnimationRunning)))
        {
            return false;
        }

        if ((weddingElder || requireWineAndFoodBeforeDance) && !AreWineAndFoodTasksComplete())
        {
            return false;
        }

        return !weddingElder || IsWithinWeddingCircle();
    }

    public bool ShouldReserveEForDanceAtFireCenter()
    {
        if (weddingElder) return CanUseDanceInteraction();
        return reserveEForDanceAtFireCenter && ShouldShowCenterInteractionMenu() && CanUseDanceInteraction();
    }

    private float ShowLine(string speaker, string line, float seconds)
    {
        return ShowCharacterLine(NamedSpeaker(speaker), speaker, line, seconds);
    }

    private Transform NamedSpeaker(string speaker)
    {
        if (speaker == "新郎") return groomActor;
        if (speaker == ElderName) return weddingElder;
        if (speaker == "女性族人" || speaker == "新娘") return femaleVillagerActor;
        if (speaker == "日警") return primaryPoliceActor;
        return null;
    }

    private float ShowCharacterLine(Transform actor, string speaker, string line, float seconds, AudioSource performedVoice = null)
    {
        if (GameLanguageSettings.ChineseVoice)
        {
            if (!(performedVoice && (speaker == "日警" || speaker == "日本警察")))
                seconds = BeginChineseLine(speaker, line, seconds);
        }
        else if (!performedVoice && WeddingRecording(line) is AudioClip recording)
        {
            if (receiverSpeechSource) receiverSpeechSource.Stop();
            performedVoice = receiverSpeechSource = PlayReceiverThanksVoiceAtPosition(recording,
                actor ? GetReceiverFacePosition(actor) : GetCurrentPlayerPosition());
            seconds = recording.length + .12f;
        }
        if (actor || speaker == "你") StartGuestSpeech(actor, line, seconds, performedVoice);
        // The chapter canvas follows the headset in VR and scales to the Game view on desktop.
        if (chapterCanvas && dialogueUI)
        {
            dialogueUI.ShowLine(speaker, line, seconds, HoldingDancePlace);
            return seconds;
        }
        var bridge = Chapter1StorySubtitleBridge.Instance;
        bool openingCaption = openingStoryPlaying && openingSequence;
        bool guestCaption = weddingElder && (line == GroomRequest || line == ElderInvitation);
        bool singleCaption = openingCaption || guestCaption || (doorwayStaged && line == DoorwayProtest);
        bool headsetCaption = singleCaption && chapterCanvas && chapterCanvas.renderMode == RenderMode.WorldSpace;
        if (bridge && GameLanguageSettings.SubtitlesEnabled && (!singleCaption || headsetCaption))
            bridge.ShowFromStory(speaker, line, seconds, guestCaption);

        if (!GameLanguageSettings.SubtitlesEnabled || (headsetCaption && bridge && bridge.IsVisible))
        {
            if (dialogueUI != null)
            {
                dialogueUI.HideInstant();
            }

            fallbackSpeaker = "";
            fallbackLine = "";
            fallbackLineUntil = 0f;
            return seconds;
        }

        if (dialogueUI != null)
        {
            // 有正式字幕 UI 時，只使用它，避免 OnGUI 又畫一次造成重疊。
            dialogueUI.ShowLine(speaker, line, seconds);
            fallbackSpeaker = "";
            fallbackLine = "";
            fallbackLineUntil = 0f;
        }
        else
        {
            // 沒有綁 DialogueUI 才使用舊版 fallback HUD。
            fallbackSpeaker = ShouldHideNarrationLabel(speaker)
                ? ""
                : GameLanguageSettings.LocalizeSpeaker(speaker);
            fallbackLine = GameLanguageSettings.LocalizeSubtitle(line);
            fallbackLineUntil = Time.time + Mathf.Max(0.5f, seconds);
        }

        Debug.Log("[Chapter1 Dialogue] " + speaker + ": " + line);
        return seconds;
    }

    private static bool ShouldHideNarrationLabel(string speaker)
    {
        if (string.IsNullOrWhiteSpace(speaker))
        {
            return true;
        }

        string label = speaker.Trim();
        return label == "字幕"
            || label == "旁白"
            || label.Equals("Subtitle", System.StringComparison.OrdinalIgnoreCase)
            || label.Equals("Narration", System.StringComparison.OrdinalIgnoreCase)
            || label.Equals("Narrator", System.StringComparison.OrdinalIgnoreCase);
    }

    private void SetMission(string text)
    {
        missionText = text;
        Debug.Log("[Chapter1 Mission] " + text);
    }

    private void SetTemporaryMission(string text, float seconds, bool clearWhenPlayerMoves = false)
    {
        SetMission(text);

        if (clearMissionRoutine != null)
        {
            StopCoroutine(clearMissionRoutine);
        }

        clearMissionWhenPlayerMoves = clearWhenPlayerMoves;
        movementSensitiveMissionText = clearWhenPlayerMoves ? text : "";
        temporaryMissionStartPlayerPosition = GetCurrentPlayerPosition();
        clearMissionRoutine = StartCoroutine(ClearMissionAfterSeconds(text, seconds));
    }

    private IEnumerator ClearMissionAfterSeconds(string expectedText, float seconds)
    {
        yield return new WaitForSeconds(Mathf.Max(0.1f, seconds));

        if (missionText == expectedText)
        {
            missionText = "";
        }

        if (movementSensitiveMissionText == expectedText)
        {
            clearMissionWhenPlayerMoves = false;
            movementSensitiveMissionText = "";
        }

        clearMissionRoutine = null;
    }

    private void UpdateTemporaryMissionMovementClear()
    {
        if (!clearMissionWhenPlayerMoves)
        {
            return;
        }

        if (missionText != movementSensitiveMissionText)
        {
            clearMissionWhenPlayerMoves = false;
            movementSensitiveMissionText = "";
            return;
        }

        Vector3 currentPlayerPosition = GetCurrentPlayerPosition();
        Vector3 movement = currentPlayerPosition - temporaryMissionStartPlayerPosition;
        movement.y = 0f;

        if (movement.sqrMagnitude < 0.09f)
        {
            return;
        }

        missionText = "";
        clearMissionWhenPlayerMoves = false;
        movementSensitiveMissionText = "";

        if (clearMissionRoutine != null)
        {
            StopCoroutine(clearMissionRoutine);
            clearMissionRoutine = null;
        }
    }

    private IEnumerator ShowLineAfterDelay(string speaker, string line, float delay, float seconds)
    {
        yield return new WaitForSeconds(Mathf.Max(0f, delay));
        ShowLine(speaker, line, seconds);
    }

    private string GetNextVillagerTalkLine()
    {
        if (villagerTalkLines.Length == 0)
        {
            return "願祖靈庇佑新人。";
        }

        string line = villagerTalkLines[talkLineIndex % villagerTalkLines.Length];
        talkLineIndex++;
        return line;
    }

    private void SaveChapterResult()
    {
        if (!saveResultToPlayerPrefs)
        {
            return;
        }

        PlayerPrefs.SetString(conflictChoicePrefsKey, lastChoice.ToString());
        PlayerPrefs.SetInt(peopleInjuredPrefsKey, peopleInjured);
        PlayerPrefs.SetInt(moralePrefsKey, morale);
        Chapter2StoryMemory.Complete(lastChoice.ToString(), IsNewPoliceScene() && doorwayStaged,
            deliveredWineCount, sharedFoodCount, danceFinished);
        PlayerPrefs.Save();
    }

    private void AutoFindReferences()
    {
        if (dialogueUI == null)
        {
            dialogueUI = FindObjectOfType<Chapter1DialogueUI>(true);
        }

        if (choiceUI == null)
        {
            choiceUI = FindObjectOfType<Chapter1ChoiceUI>(true);
        }

        if (playerController == null)
        {
            playerController = FindObjectOfType<PCPlayerController>(true);
        }

        if (characterController == null)
        {
            characterController = FindObjectOfType<CharacterController>(true);
        }

        if (playerRoot == null)
        {
            playerRoot = FindTransformByName("XR Origin (VR)");
        }

        if (playerRoot == null)
        {
            playerRoot = FindTransformByName("XR Origin");
        }

        if (playerRoot == null && playerController != null)
        {
            playerRoot = playerController.transform;
        }

        if (danceCenter == null)
        {
            danceCenter = FindTransformByName("DanceTrigger");
        }

        if (primaryPoliceActor == null && !string.IsNullOrWhiteSpace(primaryPoliceObjectName))
        {
            primaryPoliceActor = FindTransformByName(primaryPoliceObjectName);
        }


        if (groomActor == null)
        {
            groomActor = FindTransformByName("新郎");
        }

        if (femaleVillagerActor == null)
        {
            femaleVillagerActor = FindTransformByName("新娘");
            if (femaleVillagerActor == null) femaleVillagerActor = FindTransformByName("女性族人");
            if (femaleVillagerActor == null) femaleVillagerActor = FindTransformByName("部落女姓2");
            if (femaleVillagerActor == null) femaleVillagerActor = FindTransformByName("部落女性1");
            if (femaleVillagerActor == null) femaleVillagerActor = FindTransformContaining("女姓", "女性", "新娘");
        }

        if (shovedVillagerActor == null)
        {
            shovedVillagerActor = FindTransformByName("被推族人");
        }

        if (ceremonyCup == null)
        {
            ceremonyCup = FindTransformByName("酒杯");
        }
        if (ceremonyCupRigidbody == null && ceremonyCup != null)
        {
            ceremonyCupRigidbody = ceremonyCup.GetComponent<Rigidbody>();
        }

        if (hutEntrancePoint == null)
        {
            hutEntrancePoint = FindTransformByName("小木屋入口");
            if (hutEntrancePoint == null) hutEntrancePoint = FindTransformByName("HutEntrancePoint");
        }

        if (policeExitPoint == null)
        {
            policeExitPoint = FindTransformByName("PoliceExitPoint");
        }

        if (policeGroup == null)
        {
            Transform police = FindTransformByName("PoliceIntrusionSequence");
            if (police == null)
            {
                police = FindTransformByName("PoliceGroup");
            }

            if (police == null && primaryPoliceActor != null)
            {
                police = primaryPoliceActor;
            }

            if (police != null)
            {
                policeGroup = police.gameObject;
            }
        }
    }

    private void RepairInteractionHudRuntimeDefaults()
    {
        showFallbackHud = true;
        showCenterInteractionMenu = true;

        // 婚宴互動使用物品與角色上的提示。
        // 舊的鏡頭 TextMesh 預設關閉。
        showWorldInteractionPrompt = false;
        // 不再在遊戲開始時強制恢復火堆距離限制。
        // 這樣 Inspector 中取消 Require Fire Distance For Center Menu 才會真的生效。
        requireFireDistanceForCenterMenu = false;
        autoCreateMissingExplorationInteractions = true;
        startPoliceAfterDance = false;
        requireWineBeforeDance = true;
        requireWineAndFoodBeforeDance = true;
        requireAllWeddingTasksBeforePolice = true;
        autoStartPoliceAfterWeddingTasks = true;
        foodTargetCount = Mathf.Max(1, foodTargetCount);
        centerDanceKey = GetDanceInteractionKey();
        if (wineBottleTargetSize <= 0f || wineBottleTargetSize > 0.4f)
        {
            wineBottleTargetSize = 0.38f;
        }
        centerInteractionRange = Mathf.Max(centerInteractionRange, 18f);
        autoInteractionDistance = Mathf.Max(autoInteractionDistance, 4.5f);
        heldPropScale = Mathf.Max(heldPropScale, 0.42f);
        carriedPropViewDistance = Mathf.Max(carriedPropViewDistance, 0.95f);
        firstPersonHoldSeconds = Mathf.Max(firstPersonHoldSeconds, 0.85f);

        if (IsNewPoliceScene())
        {
            showSkipToIncidentButton = false;
            followPoliceBacksDuringExit = true;
            minimumPoliceExitSeconds = 8f;
            policeExitSeconds = 8f;
            useExplorationTimer = true;
            explorationDurationSeconds = 180f;
            showPickupLocationGuidance = true;
            normalizeNamedAddedDancerHeight = true;
            normalizeWeddingNpcProportions = true;
            minimumWeddingNpcHeightRatio = Mathf.Max(
                minimumWeddingNpcHeightRatio,
                0.93f);
            maximumWeddingNpcHeightRatio = Mathf.Min(
                maximumWeddingNpcHeightRatio,
                1.07f);
            minimumWeddingCircleRadius = Mathf.Max(
                minimumWeddingCircleRadius,
                11.9f);
            minimumWeddingNeighborSpacing = Mathf.Max(
                minimumWeddingNeighborSpacing,
                6.05f);
            maximumWeddingNpcScaleCorrection = Mathf.Max(
                maximumWeddingNpcScaleCorrection,
                16f);
            weddingCrowdDanceRange = Mathf.Max(weddingCrowdDanceRange, 95f);
            keepDeliveryTargetsStationary = true;
            detachDeliveryTargetsFromDancePivot = true;
            forceVisiblePoliceEntranceShot = true;
            policePairSpacing = Mathf.Max(policePairSpacing, 2.2f);
            policeVisibleShotLeadDistance = Mathf.Max(policeVisibleShotLeadDistance, 4.8f);
            policeVisibleShotHeight = Mathf.Max(policeVisibleShotHeight, 2.65f);
            policeVisibleShotEndHoldSeconds = Mathf.Max(policeVisibleShotEndHoldSeconds, 0.9f);
            tensionMusicTargetVolume = Mathf.Max(tensionMusicTargetVolume, 0.52f);
            SelectNearbyIncidentFemale();
        }
    }

    private void SelectNearbyIncidentFemale()
    {
        if (weddingBride)
        {
            femaleVillagerActor = weddingBride;
            return;
        }
        Vector3 fireCenter = GetFireCenterPosition();
        float currentDistance = femaleVillagerActor != null
            ? GetFlatDistance(femaleVillagerActor.position, fireCenter)
            : float.PositiveInfinity;
        float maximumIncidentDistance = Mathf.Max(42f, weddingCircleRadius * 2.75f);
        if (femaleVillagerActor != null
            && !IsDeliveryTaskNPC(femaleVillagerActor)
            && currentDistance <= maximumIncidentDistance)
        {
            return;
        }

        string[] preferredNames =
        {
            "部落女性1",
            "賽德克新娘",
            "新娘",
            "女性族人"
        };
        Transform nearest = null;
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < preferredNames.Length; i++)
        {
            Transform candidate = FindTransformByName(preferredNames[i]);
            if (candidate == null || IsDeliveryTaskNPC(candidate))
            {
                continue;
            }

            Animator animator = candidate.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                continue;
            }

            float distance = GetFlatDistance(candidate.position, fireCenter);
            if (distance < nearestDistance)
            {
                nearest = candidate;
                nearestDistance = distance;
            }
        }

        if (nearest != null)
        {
            femaleVillagerActor = nearest;
            Debug.Log(
                "[Chapter1] Incident female reassigned to nearby actor "
                + nearest.name + " at " + nearestDistance.ToString("0.0")
                + " units from the fire.");
        }
    }

    private bool IsNewPoliceScene()
    {
        if (!gameObject.scene.IsValid())
        {
            return false;
        }

        if (string.Equals(
                gameObject.scene.name,
                "第一章新版警察",
                System.StringComparison.Ordinal))
        {
            return true;
        }

        string scenePath = gameObject.scene.path.Replace('\\', '/');
        if (scenePath.EndsWith(
                "/第一章新版警察.unity",
                System.StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Unity 在場景尚未儲存時會從 Temp/__Backupscenes/0.backup
        // 進入 Play，這時名稱與路徑都不再是原場景。用新版場景的
        // 取物與警察演出配置作為保底辨識，避免導引標記整組消失。
        return usePhysicalWeddingDelivery
            && winePickupPoint != null
            && foodPickupPoint != null
            && animatePoliceEntranceWithoutTimeline;
    }

    private Transform GetPlayerViewTransform()
    {
        if (playerRoot != null)
        {
            Camera[] childCameras = playerRoot.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < childCameras.Length; i++)
            {
                Camera childCamera = childCameras[i];
                if (childCamera != null && childCamera.isActiveAndEnabled)
                {
                    return childCamera.transform;
                }
            }

            if (childCameras.Length > 0 && childCameras[0] != null)
            {
                return childCameras[0].transform;
            }
        }

        if (Camera.main != null)
        {
            return Camera.main.transform;
        }

        return null;
    }

    private Transform GetDancePlayerRoot()
    {
        if (playerRoot != null)
        {
            return playerRoot;
        }

        if (characterController != null)
        {
            return characterController.transform;
        }

        if (playerController != null)
        {
            return playerController.transform;
        }

        GameObject xrOrigin = GameObject.Find("XR Origin (VR)");
        if (xrOrigin != null)
        {
            return xrOrigin.transform;
        }

        GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
        if (taggedPlayer != null)
        {
            return taggedPlayer.transform;
        }

        if (Camera.main != null)
        {
            return Camera.main.transform.root;
        }

        return null;
    }

    private Transform GetDanceCenter()
    {
        Vector3 fireCenter = GetFireCenterPosition();
        float allowedOffset = Mathf.Max(1f, maxDanceCenterOffsetForFireCenter);

        if (danceCenter != null && GetFlatDistance(danceCenter.position, fireCenter) <= allowedOffset)
        {
            return danceCenter;
        }

        if (choiceFocusPoint != null && GetFlatDistance(choiceFocusPoint.transform.position, fireCenter) <= allowedOffset)
        {
            return choiceFocusPoint.transform;
        }

        return transform;
    }

    private Transform FindTransformByName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
        {
            return null;
        }

        GameObject target = GameObject.Find(objectName);
        if (target != null)
        {
            return target.transform;
        }

        Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform candidate = allTransforms[i];
            if (candidate != null
                && candidate.name == objectName
                && candidate.gameObject.scene.IsValid())
            {
                return candidate;
            }
        }

        return null;
    }

    private Transform FindTransformContaining(params string[] keywords)
    {
        if (keywords == null || keywords.Length == 0)
        {
            return null;
        }

        Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform candidate = allTransforms[i];
            if (candidate == null || !candidate.gameObject.scene.IsValid())
            {
                continue;
            }

            for (int keywordIndex = 0; keywordIndex < keywords.Length; keywordIndex++)
            {
                string keyword = keywords[keywordIndex];
                if (!string.IsNullOrWhiteSpace(keyword)
                    && candidate.name.IndexOf(
                        keyword,
                        System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private void PlayDirector(PlayableDirector director)
    {
        if (director == null)
        {
            return;
        }

        director.time = 0;
        director.Play();
    }

    private IEnumerator WaitForDirector(PlayableDirector director, float fallbackSeconds)
    {
        if (director == null)
        {
            yield return new WaitForSeconds(fallbackSeconds);
            yield break;
        }

        while (director.state == PlayState.Playing)
        {
            yield return null;
        }
    }

    private IEnumerator Fade(float from, float to, float seconds, System.Action<float> onProgress = null)
    {
        EnsureFadeCanvas();

        if (fadeCanvas == null)
        {
            Debug.LogError(
                "[Chapter1] 無法建立 Fade Canvas。");
            yield break;
        }

        if (!fadeCanvas.gameObject.activeSelf)
        {
            fadeCanvas.gameObject.SetActive(true);
        }

        fadeCanvas.alpha = from;
        fadeCanvas.blocksRaycasts = to > 0.01f;

        float duration = Mathf.Max(0.01f, seconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            yield return null;
            // A slow scene-loading frame should not skip most of the reveal.
            elapsed += Mathf.Min(ChapterExitMenu.StoryDelta, .12f);
            float progress = Mathf.Clamp01(elapsed / duration);
            fadeCanvas.alpha = Mathf.SmoothStep(from, to, progress);
            onProgress?.Invoke(progress);
        }

        fadeCanvas.alpha = to;
        fadeCanvas.blocksRaycasts = to > 0.01f;
    }

    private void EnsureFadeCanvas()
    {
        if (fadeCanvas != null)
        {
            GameViewFade.Attach(fadeCanvas.GetComponentInChildren<UnityEngine.UI.Image>(true));
            return;
        }

        GameObject canvasObject = new GameObject(
            "Chapter1FadeCanvas_Auto",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasGroup));

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;

        fadeCanvas = canvasObject.GetComponent<CanvasGroup>();
        fadeCanvas.alpha = 0f;
        fadeCanvas.interactable = false;
        fadeCanvas.blocksRaycasts = false;

        GameObject blackObject = new GameObject(
            "Black",
            typeof(RectTransform),
            typeof(UnityEngine.UI.Image));

        blackObject.transform.SetParent(
            canvasObject.transform,
            false);

        RectTransform blackRect =
            blackObject.GetComponent<RectTransform>();

        blackRect.anchorMin = Vector2.zero;
        blackRect.anchorMax = Vector2.one;
        blackRect.offsetMin = Vector2.zero;
        blackRect.offsetMax = Vector2.zero;

        UnityEngine.UI.Image blackImage =
            blackObject.GetComponent<UnityEngine.UI.Image>();

        blackImage.color = Color.black;
        blackImage.raycastTarget = false;
        GameViewFade.Attach(blackImage, canvas);
    }

    private void EnsureHudStyles()
    {
        if (hudBoxStyle != null)
        {
            return;
        }

        Texture2D background =
            MakeTexture(new Color(0.025f, 0.025f, 0.025f, 0.68f));

        hudBoxStyle = new GUIStyle(GUI.skin.box);
        hudBoxStyle.normal.background = background;
        hudBoxStyle.padding = new RectOffset(16, 16, 10, 10);

        hudTitleStyle = new GUIStyle(GUI.skin.label);
        hudTitleStyle.normal.textColor = new Color(1f, 0.86f, 0.52f, 1f);
        hudTitleStyle.fontSize = Mathf.Clamp(Screen.height / 46, 16, 22);
        hudTitleStyle.fontStyle = FontStyle.Bold;
        hudTitleStyle.wordWrap = true;

        hudBodyStyle = new GUIStyle(GUI.skin.label);
        hudBodyStyle.normal.textColor = new Color(0.96f, 0.96f, 0.96f, 1f);
        hudBodyStyle.fontSize = Mathf.Clamp(Screen.height / 58, 14, 19);
        hudBodyStyle.wordWrap = true;

        hudButtonStyle = new GUIStyle(GUI.skin.button);
        hudButtonStyle.fontSize = Mathf.Clamp(Screen.height / 50, 16, 21);
        hudButtonStyle.alignment = TextAnchor.MiddleLeft;
        hudButtonStyle.padding = new RectOffset(18, 18, 8, 8);
        hudButtonStyle.wordWrap = true;

        timerBoxStyle = new GUIStyle(GUI.skin.box);
        timerBoxStyle.normal.background = background;
        timerBoxStyle.padding = new RectOffset(14, 14, 10, 10);

        timerTitleStyle = new GUIStyle(GUI.skin.label);
        timerTitleStyle.normal.textColor = new Color(1f, 0.9f, 0.68f, 1f);
        timerTitleStyle.fontSize = Mathf.Clamp(Screen.height / 60, 13, 17);
        timerTitleStyle.fontStyle = FontStyle.Bold;
        timerTitleStyle.alignment = TextAnchor.MiddleRight;

        timerNumberStyle = new GUIStyle(GUI.skin.label);
        timerNumberStyle.normal.textColor = Color.white;
        timerNumberStyle.fontSize = Mathf.Clamp(Screen.height / 38, 22, 30);
        timerNumberStyle.fontStyle = FontStyle.Bold;
        timerNumberStyle.alignment = TextAnchor.MiddleRight;

        centerMenuStyle = new GUIStyle(GUI.skin.box);
        centerMenuStyle.normal.background = background;
        centerMenuStyle.normal.textColor = Color.white;
        centerMenuStyle.fontSize = Mathf.Clamp(Screen.height / 50, 15, 21);
        centerMenuStyle.fontStyle = FontStyle.Bold;
        centerMenuStyle.alignment = TextAnchor.MiddleCenter;
        centerMenuStyle.padding = new RectOffset(16, 16, 8, 8);
        centerMenuStyle.wordWrap = false;

        winePickupIndicatorStyle = new GUIStyle(GUI.skin.box);
        winePickupIndicatorStyle.normal.background =
            MakeTexture(new Color(0.5f, 0.1f, 0.025f, 0.88f));
        winePickupIndicatorStyle.normal.textColor = Color.white;
        winePickupIndicatorStyle.fontSize = Mathf.Clamp(Screen.height / 55, 14, 19);
        winePickupIndicatorStyle.fontStyle = FontStyle.Bold;
        winePickupIndicatorStyle.alignment = TextAnchor.MiddleCenter;
        winePickupIndicatorStyle.padding = new RectOffset(8, 8, 5, 5);
        winePickupIndicatorStyle.wordWrap = true;

        foodPickupIndicatorStyle = new GUIStyle(GUI.skin.box);
        foodPickupIndicatorStyle.normal.background =
            MakeTexture(new Color(0.27f, 0.42f, 0.035f, 0.88f));
        foodPickupIndicatorStyle.normal.textColor = Color.white;
        foodPickupIndicatorStyle.fontSize = Mathf.Clamp(Screen.height / 55, 14, 19);
        foodPickupIndicatorStyle.fontStyle = FontStyle.Bold;
        foodPickupIndicatorStyle.alignment = TextAnchor.MiddleCenter;
        foodPickupIndicatorStyle.padding = new RectOffset(8, 8, 5, 5);
        foodPickupIndicatorStyle.wordWrap = true;
    }

    private Texture2D MakeTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}

/// <summary>
/// 在 Animator 完成當幀骨架更新後，再疊加自然感謝姿勢。
/// 重點：用 LateUpdate，而不是 WaitForEndOfFrame。
/// </summary>
public class Chapter1ReceiverNaturalGestureDriver : MonoBehaviour
{
    private Animator animator;
    private Transform actorRoot;

    private Transform chest;
    private Transform head;
    private Transform leftUpperArm;
    private Transform rightUpperArm;
    private Transform leftForearm;
    private Transform rightForearm;

    private float duration;
    private float elapsed;
    private float chestBowDegrees;
    private float headNodDegrees;
    private float armForwardDegrees;
    private float forearmDegrees;

    private bool playing;

    public bool PlayGesture(
        Animator sourceAnimator,
        Transform sourceActorRoot,
        float seconds,
        float chestBow,
        float headNod,
        float armForward,
        float forearmBend)
    {
        animator = sourceAnimator;
        actorRoot = sourceActorRoot;

        if (animator == null
            || animator.avatar == null
            || !animator.avatar.isValid
            || !animator.isHuman)
        {
            playing = false;
            return false;
        }

        chest =
            animator.GetBoneTransform(
                HumanBodyBones.UpperChest);

        if (chest == null)
        {
            chest =
                animator.GetBoneTransform(
                    HumanBodyBones.Chest);
        }

        head =
            animator.GetBoneTransform(
                HumanBodyBones.Head);

        leftUpperArm =
            animator.GetBoneTransform(
                HumanBodyBones.LeftUpperArm);

        rightUpperArm =
            animator.GetBoneTransform(
                HumanBodyBones.RightUpperArm);

        leftForearm =
            animator.GetBoneTransform(
                HumanBodyBones.LeftLowerArm);

        rightForearm =
            animator.GetBoneTransform(
                HumanBodyBones.RightLowerArm);

        if (chest == null
            && head == null
            && leftUpperArm == null
            && rightUpperArm == null
            && leftForearm == null
            && rightForearm == null)
        {
            playing = false;
            return false;
        }

        duration = Mathf.Max(0.5f, seconds);
        elapsed = 0f;

        chestBowDegrees = chestBow;
        headNodDegrees = headNod;
        armForwardDegrees = armForward;
        forearmDegrees = forearmBend;

        playing = true;
        enabled = true;

        return true;
    }

    private void LateUpdate()
    {
        if (!playing)
        {
            return;
        }

        elapsed += Time.deltaTime;

        float t =
            Mathf.Clamp01(
                elapsed / duration);

        // 一個自然的「收到 → 致意 → 回到放鬆」包絡。
        float envelope =
            Mathf.Sin(t * Mathf.PI);

        // 一次主要點頭，加一個很小的二次回應。
        float nod =
            Mathf.Max(
                0f,
                Mathf.Sin(t * Mathf.PI * 1.8f))
            * envelope;

        Vector3 rightAxis =
            actorRoot != null
                ? Vector3.ProjectOnPlane(
                    actorRoot.right,
                    Vector3.up)
                : Vector3.right;

        Vector3 forwardAxis =
            actorRoot != null
                ? Vector3.ProjectOnPlane(
                    actorRoot.forward,
                    Vector3.up)
                : Vector3.forward;

        if (rightAxis.sqrMagnitude < 0.001f)
        {
            rightAxis = Vector3.right;
        }
        else
        {
            rightAxis.Normalize();
        }

        if (forwardAxis.sqrMagnitude < 0.001f)
        {
            forwardAxis = Vector3.forward;
        }
        else
        {
            forwardAxis.Normalize();
        }

        // 胸口只前傾一點，不整個人跳。
        if (chest != null)
        {
            chest.rotation =
                Quaternion.AngleAxis(
                    chestBowDegrees * envelope,
                    rightAxis)
                * chest.rotation;
        }

        // 頭部自然點一下。
        if (head != null)
        {
            head.rotation =
                Quaternion.AngleAxis(
                    headNodDegrees * nod,
                    rightAxis)
                * head.rotation;
        }

        // 雙臂稍微往前，像收到食物後自然回應。
        float armAmount =
            armForwardDegrees * envelope;

        if (leftUpperArm != null)
        {
            leftUpperArm.rotation =
                Quaternion.AngleAxis(
                    -armAmount,
                    rightAxis)
                * leftUpperArm.rotation;

            leftUpperArm.rotation =
                Quaternion.AngleAxis(
                    -3f * envelope,
                    forwardAxis)
                * leftUpperArm.rotation;
        }

        if (rightUpperArm != null)
        {
            rightUpperArm.rotation =
                Quaternion.AngleAxis(
                    -armAmount,
                    rightAxis)
                * rightUpperArm.rotation;

            rightUpperArm.rotation =
                Quaternion.AngleAxis(
                    3f * envelope,
                    forwardAxis)
                * rightUpperArm.rotation;
        }

        float forearmAmount =
            forearmDegrees * envelope;

        if (leftForearm != null)
        {
            leftForearm.rotation =
                Quaternion.AngleAxis(
                    -forearmAmount,
                    rightAxis)
                * leftForearm.rotation;
        }

        if (rightForearm != null)
        {
            rightForearm.rotation =
                Quaternion.AngleAxis(
                    -forearmAmount,
                    rightAxis)
                * rightForearm.rotation;
        }

        if (elapsed >= duration)
        {
            playing = false;
        }
    }
}

internal static class Chapter1WeddingRigBones
{
    public static Transform Resolve(
        Animator animator,
        HumanBodyBones humanoidBone,
        params string[] genericNames)
    {
        if (animator == null)
        {
            return null;
        }

        if (animator.avatar != null
            && animator.avatar.isValid
            && animator.isHuman)
        {
            Transform humanoidTransform = animator.GetBoneTransform(humanoidBone);
            if (humanoidTransform != null)
            {
                return humanoidTransform;
            }
        }

        Transform[] transforms =
            animator.transform.GetComponentsInChildren<Transform>(true);
        for (int nameIndex = 0; nameIndex < genericNames.Length; nameIndex++)
        {
            string expected = Normalize(genericNames[nameIndex]);
            for (int transformIndex = 0;
                transformIndex < transforms.Length;
                transformIndex++)
            {
                Transform candidate = transforms[transformIndex];
                if (candidate != null && Normalize(candidate.name) == expected)
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrEmpty(value)
            ? string.Empty
            : value.ToLowerInvariant()
                .Replace("mixamorig:", string.Empty)
                .Replace("_", string.Empty)
                .Replace(" ", string.Empty);
    }
}

/// <summary>
/// Adds a restrained full-body dance pulse after the Animator pose is evaluated.
/// Generic rigs use absolute offsets from a cached pose to prevent accumulation.
/// </summary>
[DefaultExecutionOrder(2200)]
public sealed class Chapter1WeddingLimbDance : MonoBehaviour
{
    public Animator animator;
    public Chapter1CircleDancer dancer;
    public Chapter1FaceFire faceFire;
    public Chapter1PerformanceController owner;
    public float tempoBpm = 88f;
    public float phaseRadians;
    public float armSwingDegrees = 18f;
    public float armLiftDegrees = 8f;
    public float genericLegSwingDegrees = 9f;

    private Transform leftUpperArm;
    private Transform rightUpperArm;
    private Transform leftUpperLeg;
    private Transform rightUpperLeg;
    private Transform hips;
    private Transform head;
    private Quaternion genericLeftArmBase;
    private Quaternion genericRightArmBase;
    private Quaternion genericLeftLegBase;
    private Quaternion genericRightLegBase;
    private bool genericPoseCaptured;

    public void Configure(
        Animator sourceAnimator,
        Chapter1CircleDancer sourceDancer,
        Chapter1FaceFire sourceFaceFire,
        Chapter1PerformanceController chapterOwner,
        float bpm,
        int slotIndex)
    {
        animator = sourceAnimator;
        dancer = sourceDancer;
        faceFire = sourceFaceFire;
        owner = chapterOwner;
        tempoBpm = Mathf.Max(72f, bpm);
        phaseRadians = Mathf.Repeat(slotIndex, 5) * 0.16f;
        CacheBones();
        enabled = HasSafeHumanoidRig() || HasSafeGenericRig();
    }

    private void Awake()
    {
        CacheBones();
    }

    private void LateUpdate()
    {
        bool humanoid = HasSafeHumanoidRig();
        if ((!humanoid && !HasSafeGenericRig())
            || faceFire == null
            || !faceFire.enabled
            || (owner != null && owner.WeddingDanceHasStopped))
        {
            if (!humanoid)
            {
                RestoreGenericPose();
            }
            return;
        }

        if (leftUpperArm == null
            || rightUpperArm == null
            || hips == null
            || head == null)
        {
            CacheBones();
        }

        if (leftUpperArm == null
            || rightUpperArm == null
            || hips == null
            || head == null)
        {
            return;
        }

        if (!humanoid)
        {
            ApplySafeGenericDance();
            return;
        }

        Vector3 bodyRight = rightUpperArm.position - leftUpperArm.position;
        Vector3 bodyUp = head.position - hips.position;
        Vector3 bodyForward = Vector3.Cross(bodyRight, bodyUp);
        bodyRight = Vector3.ProjectOnPlane(bodyRight, Vector3.up);
        bodyForward = Vector3.ProjectOnPlane(bodyForward, Vector3.up);
        if (bodyRight.sqrMagnitude < 0.001f
            || bodyForward.sqrMagnitude < 0.001f)
        {
            return;
        }

        bodyRight.Normalize();
        bodyForward.Normalize();

        float beat = LimbBeatAngle();
        float leftSwing = Mathf.Sin(beat) * armSwingDegrees;
        float rightSwing = Mathf.Sin(beat + Mathf.PI) * armSwingDegrees;
        float liftPulse = (0.7f + 0.3f * Mathf.Sin(beat * 0.5f))
            * armLiftDegrees;

        leftUpperArm.rotation = Quaternion.AngleAxis(leftSwing, bodyRight)
            * Quaternion.AngleAxis(-liftPulse, bodyForward)
            * leftUpperArm.rotation;
        rightUpperArm.rotation = Quaternion.AngleAxis(rightSwing, bodyRight)
            * Quaternion.AngleAxis(liftPulse, bodyForward)
            * rightUpperArm.rotation;
    }

    private float LimbBeatAngle()
    {
        if (owner && owner.HoldingDancePlace)
            return Mathf.Max(0f, owner.DanceBeatPosition) * Mathf.PI * 2f;
        return Time.time * tempoBpm / 60f * Mathf.PI * 2f + phaseRadians;
    }

    private bool HasSafeHumanoidRig()
    {
        return animator != null
            && animator.avatar != null
            && animator.avatar.isValid
            && animator.isHuman;
    }

    private bool HasSafeGenericRig()
    {
        return animator != null
            && !HasSafeHumanoidRig()
            && leftUpperArm != null
            && rightUpperArm != null
            && leftUpperLeg != null
            && rightUpperLeg != null
            && hips != null
            && head != null;
    }

    private void CacheBones()
    {
        leftUpperArm = null;
        rightUpperArm = null;
        leftUpperLeg = null;
        rightUpperLeg = null;
        hips = null;
        head = null;
        genericPoseCaptured = false;

        if (animator == null)
        {
            return;
        }

        if (HasSafeHumanoidRig())
        {
            leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            return;
        }

        leftUpperArm = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.LeftUpperArm,
            "L_Upperarm",
            "LeftArm");
        rightUpperArm = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.RightUpperArm,
            "R_Upperarm",
            "RightArm");
        leftUpperLeg = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.LeftUpperLeg,
            "L_Thigh",
            "LeftUpLeg",
            "LeftUpperLeg");
        rightUpperLeg = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.RightUpperLeg,
            "R_Thigh",
            "RightUpLeg",
            "RightUpperLeg");
        hips = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.Hips,
            "Hips",
            "Pelvis");
        head = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.Head,
            "Head");
    }

    private void ApplySafeGenericDance()
    {
        if (!genericPoseCaptured)
        {
            genericLeftArmBase = leftUpperArm.localRotation;
            genericRightArmBase = rightUpperArm.localRotation;
            genericLeftLegBase = leftUpperLeg.localRotation;
            genericRightLegBase = rightUpperLeg.localRotation;
            genericPoseCaptured = true;
        }

        RestoreGenericPose();

        Vector3 bodyRight = Vector3.ProjectOnPlane(
            rightUpperArm.position - leftUpperArm.position,
            Vector3.up);
        Vector3 bodyUp = head.position - hips.position;
        Vector3 bodyForward = Vector3.ProjectOnPlane(
            Vector3.Cross(bodyRight, bodyUp),
            Vector3.up);
        if (bodyRight.sqrMagnitude < 0.001f
            || bodyForward.sqrMagnitude < 0.001f)
        {
            return;
        }

        bodyRight.Normalize();
        bodyForward.Normalize();
        float beat = LimbBeatAngle();
        float step = Mathf.Sin(beat);
        float armSwing = step * Mathf.Min(16f, armSwingDegrees);
        float armLift = (0.65f + 0.35f * Mathf.Sin(beat * 0.5f))
            * Mathf.Min(9f, armLiftDegrees);
        float legSwing = step * Mathf.Clamp(genericLegSwingDegrees, 4f, 12f);

        leftUpperArm.rotation = Quaternion.AngleAxis(armSwing, bodyRight)
            * Quaternion.AngleAxis(-armLift, bodyForward)
            * leftUpperArm.rotation;
        rightUpperArm.rotation = Quaternion.AngleAxis(-armSwing, bodyRight)
            * Quaternion.AngleAxis(armLift, bodyForward)
            * rightUpperArm.rotation;
        leftUpperLeg.rotation = Quaternion.AngleAxis(legSwing, bodyRight)
            * leftUpperLeg.rotation;
        rightUpperLeg.rotation = Quaternion.AngleAxis(-legSwing, bodyRight)
            * rightUpperLeg.rotation;
    }

    private void RestoreGenericPose()
    {
        if (!genericPoseCaptured)
        {
            return;
        }

        if (leftUpperArm != null)
        {
            leftUpperArm.localRotation = genericLeftArmBase;
        }
        if (rightUpperArm != null)
        {
            rightUpperArm.localRotation = genericRightArmBase;
        }
        if (leftUpperLeg != null)
        {
            leftUpperLeg.localRotation = genericLeftLegBase;
        }
        if (rightUpperLeg != null)
        {
            rightUpperLeg.localRotation = genericRightLegBase;
        }
    }
}

/// <summary>
/// Applies the final wedding-dancer yaw after animation and grounding updates.
/// </summary>
[DefaultExecutionOrder(3000)]
public sealed class Chapter1WeddingFaceCenter : MonoBehaviour
{
    public Animator animator;
    public Transform target;
    public Chapter1FaceFire faceFire;
    public Chapter1PerformanceController owner;
    public float visualYawOffsetDegrees;
    public bool reverseSkeletonFacing;

    private Transform leftShoulder;
    private Transform rightShoulder;
    private Transform leftUpperArm;
    private Transform rightUpperArm;
    private Transform hips;
    private Transform head;
    private Vector3 fallbackLocalVisualForward = Vector3.forward;

    public void Configure(
        Animator sourceAnimator,
        Transform centerTarget,
        Chapter1FaceFire sourceFaceFire,
        Chapter1PerformanceController chapterOwner,
        float yawOffsetDegrees,
        bool reverseFacing)
    {
        animator = sourceAnimator;
        target = centerTarget;
        faceFire = sourceFaceFire;
        owner = chapterOwner;
        visualYawOffsetDegrees = yawOffsetDegrees;
        reverseSkeletonFacing = reverseFacing;
        CacheFacingBones();

        Vector3 fallbackVisualForward = transform.rotation
            * (Quaternion.Euler(0f, visualYawOffsetDegrees, 0f)
                * Vector3.forward);
        fallbackVisualForward.y = 0f;
        if (fallbackVisualForward.sqrMagnitude > 0.001f)
        {
            fallbackLocalVisualForward = transform.InverseTransformDirection(
                fallbackVisualForward.normalized);
        }

        enabled = true;
        FaceCenterNow();
    }

    private void Awake()
    {
        CacheFacingBones();
    }

    private void CacheFacingBones()
    {
        leftShoulder = null;
        rightShoulder = null;
        leftUpperArm = null;
        rightUpperArm = null;
        hips = null;
        head = null;

        if (animator == null)
        {
            return;
        }

        leftShoulder = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.LeftShoulder,
            "L_Shoulder",
            "LeftShoulder");
        rightShoulder = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.RightShoulder,
            "R_Shoulder",
            "RightShoulder");
        leftUpperArm = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.LeftUpperArm,
            "L_Upperarm",
            "LeftArm");
        rightUpperArm = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.RightUpperArm,
            "R_Upperarm",
            "RightArm");
        hips = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.Hips,
            "Hips",
            "Pelvis");
        head = Chapter1WeddingRigBones.Resolve(
            animator,
            HumanBodyBones.Head,
            "Head");
    }

    private void LateUpdate()
    {
        if (target == null
            || faceFire == null
            || !faceFire.enabled
            || (owner != null && owner.WeddingDanceHasStopped))
        {
            return;
        }

        FaceCenterNow();
    }

    public void FaceCenterNow()
    {
        if (target == null)
        {
            return;
        }

        Vector3 towardCenter = target.position - transform.position;
        towardCenter.y = 0f;
        if (towardCenter.sqrMagnitude < 0.001f)
        {
            return;
        }

        Vector3 visualForward;
        if (!TryGetSkeletonVisualForward(out visualForward))
        {
            visualForward = transform.TransformDirection(
                fallbackLocalVisualForward);
        }

        visualForward.y = 0f;
        if (visualForward.sqrMagnitude < 0.001f)
        {
            return;
        }

        float yawDelta = Vector3.SignedAngle(
            visualForward.normalized,
            towardCenter.normalized,
            Vector3.up);
        transform.rotation = Quaternion.AngleAxis(yawDelta, Vector3.up)
            * transform.rotation;
    }

    private bool TryGetSkeletonVisualForward(out Vector3 visualForward)
    {
        visualForward = Vector3.zero;

        Transform leftSide = leftShoulder != null
            ? leftShoulder
            : leftUpperArm;
        Transform rightSide = rightShoulder != null
            ? rightShoulder
            : rightUpperArm;
        if (leftSide == null
            || rightSide == null
            || hips == null
            || head == null)
        {
            return false;
        }

        Vector3 bodyRight = rightSide.position - leftSide.position;
        Vector3 bodyUp = head.position - hips.position;
        if (bodyRight.sqrMagnitude < 0.0001f
            || bodyUp.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        visualForward = Vector3.Cross(
            bodyRight.normalized,
            bodyUp.normalized);
        if (reverseSkeletonFacing)
        {
            visualForward = -visualForward;
        }
        visualForward.y = 0f;
        return visualForward.sqrMagnitude > 0.001f;
    }
}

/// <summary>
/// 避免 NPC 已經轉向玩家後，又被其他 Update / LateUpdate 腳本轉回火堆或原方向。
/// </summary>
public class Chapter1ReceiverFacingLock : MonoBehaviour
{
    private Quaternion targetRotation;
    private float untilTime;
    private bool locked;

    public void LockFacing(
        Quaternion rotation,
        float seconds)
    {
        targetRotation = rotation;
        untilTime = Time.time + Mathf.Max(0.1f, seconds);
        locked = true;
        enabled = true;
    }

    public void UpdateTargetRotation(
        Quaternion rotation)
    {
        targetRotation = rotation;
    }

    private void LateUpdate()
    {
        if (!locked)
        {
            return;
        }

        if (Time.time >= untilTime)
        {
            locked = false;
            return;
        }

        transform.rotation =
            Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                Time.deltaTime * 18f);
    }
}

/// <summary>
/// Places the player at a witness mark. The XR camera keeps its tracked pose
/// and the desktop camera can look around from the same position.
/// </summary>
[DefaultExecutionOrder(30000)]
public sealed class Chapter1CinematicCameraPoseLock : MonoBehaviour
{
    private Vector3 worldPosition;
    private Quaternion worldRotation;
    private bool locked;
    private Transform targetView;
    private Transform rigRoot;
    private bool witnessing;
    private bool witnessRigPlaced;
    private Vector2 lookOffset;
    private Terrain fallTerrain;
    private float fallGround, fallClearance, fallLift;

    public Pose WitnessPose => new Pose(worldPosition, worldRotation);

    public void Witness(Vector3 eye, Vector3 focus)
    {
        Vector3 forward = Vector3.ProjectOnPlane(focus - eye, Vector3.up);
        if (forward.sqrMagnitude < .001f) return;
        if (HeadTracked && rigRoot && targetView)
        {
            // At a later cut, move the previous standing mark. A player who was
            // looking to one side or leaning still has that same offset afterwards.
            Vector3 pivot = witnessRigPlaced ? worldPosition : targetView.position;
            Vector3 previous = witnessRigPlaced ? worldRotation * Vector3.forward : targetView.forward;
            previous = Vector3.ProjectOnPlane(previous, Vector3.up);
            if (previous.sqrMagnitude > .001f)
                rigRoot.RotateAround(pivot, Vector3.up, Vector3.SignedAngle(previous, forward, Vector3.up));
            rigRoot.position += eye - pivot;
            witnessRigPlaced = true;
        }
        else witnessRigPlaced = false;
        witnessing = true;
        worldPosition = eye;
        worldRotation = Quaternion.LookRotation(focus - eye, Vector3.up);
        lookOffset = Vector2.zero;
        ApplyPose();
    }
    public void BeginWitnessFall(Terrain terrain, float ground, float clearance)
    {
        fallTerrain = terrain;
        fallGround = ground;
        fallClearance = clearance;
    }

    // Translate the body mark, leaving physical head motion and the player's look offset intact.
    public void MoveWitness(Vector3 eye, Quaternion desktopFacing)
    {
        if (!witnessing)
        {
            LockPose(eye, desktopFacing);
            return;
        }
        if (HeadTracked && rigRoot)
        {
            rigRoot.position += eye - (witnessRigPlaced ? worldPosition : targetView.position);
            witnessRigPlaced = true;
        }
        else worldRotation = desktopFacing;
        worldPosition = eye;
        ApplyPose();
    }

    private static bool HeadTracked => UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid;


    public void Configure(Transform view, Transform root)
    {
        targetView = view;
        rigRoot = root;
    }

    public void LockPose(Vector3 position, Quaternion rotation)
    {
        if (witnessing) return;
        worldPosition = position;
        worldRotation = rotation;
        locked = true;
        enabled = true;
        ApplyPose();
    }

    public void Release()
    {
        if (rigRoot && fallLift > 0f) rigRoot.position -= Vector3.up * fallLift;
        fallTerrain = null;
        fallClearance = fallLift = 0f;
        witnessing = witnessRigPlaced = false;
        locked = false;
        enabled = false;
    }

    private void LateUpdate()
    {
        if (witnessing && !HeadTracked && UnityEngine.InputSystem.Mouse.current is UnityEngine.InputSystem.Mouse mouse &&
            (mouse.rightButton.isPressed || Cursor.lockState == CursorLockMode.Locked))
        {
            Vector2 delta = mouse.delta.ReadValue() * .15f;
            lookOffset.x += delta.x;
            lookOffset.y = Mathf.Clamp(lookOffset.y - delta.y, -75f, 75f);
        }
        ApplyPose();
    }

    private void OnEnable()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += BeforeCameraRendering;
        Application.onBeforeRender += ApplyPose;
    }

    private void OnDisable()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= BeforeCameraRendering;
        Application.onBeforeRender -= ApplyPose;
    }

    private void BeforeCameraRendering(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
    {
        if (camera != null && camera.transform == (targetView != null ? targetView : transform))
            ApplyPose();
    }

    private void OnPreCull()
    {
        ApplyPose();
    }

    [BeforeRenderOrder(150)]
    private void ApplyPose()
    {
        if (!locked) return;
        if (HeadTracked)
        {
            // A seated player can duck below the authored fall mark. Correct the
            // origin after tracking, including during narration, never the local head pose.
            if (fallClearance > 0f && witnessing && rigRoot && targetView)
            {
                Vector3 eye = targetView.position;
                float floor = fallTerrain
                    ? fallTerrain.transform.position.y + fallTerrain.SampleHeight(eye)
                    : fallGround;
                float lift = Mathf.Max(0f, floor + fallClearance - (eye.y - fallLift));
                rigRoot.position += Vector3.up * (lift - fallLift);
                fallLift = lift;
            }
            return;
        }

        Transform view = targetView != null ? targetView : transform;
        if (witnessing)
        {
            view.SetPositionAndRotation(worldPosition, worldRotation * Quaternion.Euler(lookOffset.y, lookOffset.x, 0));
            return;
        }
        if (rigRoot != null
            && rigRoot != view
            && view.IsChildOf(rigRoot))
        {
            // XR providers can rewrite the camera's local tracked pose immediately
            // before rendering. Moving the complete XR Origin instead keeps that
            // local head pose intact while placing the rendered eye at the shot.
            Quaternion rotationDelta =
                worldRotation * Quaternion.Inverse(view.rotation);
            rigRoot.rotation = rotationDelta * rigRoot.rotation;
            rigRoot.position += worldPosition - view.position;
            return;
        }

        view.SetPositionAndRotation(worldPosition, worldRotation);
    }
}

