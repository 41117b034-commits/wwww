using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

public partial class Chapter1PerformanceController
{
    [Header("開場與章節目標")]
    public Chapter1EyeOpening openingSequence;
    [SerializeField] private Text chapterObjective;
    private static readonly Vector2 NormalTaskCorner = new Vector2(.30f, .36f);
    private static readonly Vector2 TaskPanelSpan = new Vector2(.40f, .16f);
    private static readonly Vector2 ToastTaskCorner = new Vector2(.59f, .82f);
    private Canvas chapterCanvas;
    private Camera chapterViewCamera;
    private Text weddingDirection;
    private Text foodDirection;
    private Text brideName, groomName;
    private Image dancePanel;
    private Text danceJoinLabel, danceCountLabel;
    private int shownDanceCount = -1;
    private (int wine, int fish, int wineTarget, int fishTarget, bool skipped) shownWeddingTasks;
    private enum DanceCard { Unset, Join, Playing, Complete }
    private DanceCard shownDanceCard;
    private RectTransform danceBeatGuide, danceTimingCursor;
    private Image wineActionBadge, foodActionBadge;
    private Sprite actionBadgeSprite;
    private WeddingHintBoard wineHint, foodHint, danceHint;
    private Chapter1CircleDancer joinGuide;
    internal bool HasWeddingWorldPrompts => wineHint != null;


    private void PrepareChapterPresentation()
    {
        EnsureFadeCanvas();
        if (!chapterObjective) return;
        chapterCanvas = chapterObjective.GetComponentInParent<Canvas>(true);
        chapterViewCamera = chapterCanvas && chapterCanvas.worldCamera ? chapterCanvas.worldCamera : Camera.main;
        if (chapterCanvas && !dialogueUI) dialogueUI = Chapter1DialogueUI.Create(chapterCanvas, chapterObjective.font);
        var taskPanel = (RectTransform)chapterObjective.transform.parent;
        foreach (Transform child in taskPanel)
            if (child != chapterObjective.transform && child.TryGetComponent<Text>(out Text label) && label.text.StartsWith("第一章"))
                child.gameObject.SetActive(false);
        // The task board shares the tracked canvas. Keep its position fixed in that space.
        taskPanel.anchorMin = NormalTaskCorner;
        taskPanel.anchorMax = NormalTaskCorner + TaskPanelSpan;
        taskPanel.anchoredPosition = Vector2.zero;
        chapterObjective.alignment = TextAnchor.MiddleCenter;
        chapterObjective.rectTransform.anchorMax = new Vector2(.97f, .92f);
        chapterObjective.resizeTextForBestFit = true;
        taskPanel.gameObject.SetActive(false);
        if (weddingElder && chapterCanvas)
        {
            wineHint = new WeddingHintBoard("Wine or guest action", transform, new Vector2(250f, 48f));
            foodHint = new WeddingHintBoard("Food action", transform, new Vector2(250f, 48f));
            danceHint = new WeddingHintBoard("Wedding dance guide", transform, new Vector2(580f, 132f));
            weddingDirection = new GameObject("WeddingDirection", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
            weddingDirection.transform.SetParent(wineHint.canvas.transform, false);
            weddingDirection.font = chapterObjective.font;
            weddingDirection.fontSize = 30;
            weddingDirection.alignment = TextAnchor.MiddleCenter;
            weddingDirection.raycastTarget = false;
            weddingDirection.rectTransform.sizeDelta = new Vector2(244f, 48f);
            weddingDirection.fontStyle = FontStyle.Bold;
            var outline = weddingDirection.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, .85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            foodDirection = Instantiate(weddingDirection, foodHint.canvas.transform, false);
            foodDirection.name = "WeddingFoodDirection";

            dancePanel = new GameObject("Wedding dance instructions", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dancePanel.raycastTarget = false;
            dancePanel.color = new Color(.14f, .10f, .065f, .93f);
            RectTransform rect = dancePanel.rectTransform;
            rect.SetParent(danceHint.canvas.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            danceJoinLabel = Instantiate(weddingDirection, rect, false);
            danceJoinLabel.rectTransform.anchorMin = Vector2.zero;
            danceJoinLabel.rectTransform.anchorMax = Vector2.one;
            danceJoinLabel.rectTransform.sizeDelta = Vector2.zero;
            danceJoinLabel.rectTransform.offsetMin = new Vector2(12f, 0f);
            danceJoinLabel.rectTransform.offsetMax = new Vector2(-12f, 0f);
            danceJoinLabel.fontStyle = FontStyle.Bold;
            danceJoinLabel.resizeTextForBestFit = true;
            danceJoinLabel.resizeTextMinSize = 18;
            danceJoinLabel.resizeTextMaxSize = 32;
            danceJoinLabel.color = new Color(1f, .92f, .74f);
            danceJoinLabel.text = DanceJoinPrompt;
            danceJoinLabel.gameObject.SetActive(true);

            danceCountLabel = Instantiate(danceJoinLabel, rect, false);
            danceCountLabel.name = "Successful hand strokes";
            danceCountLabel.fontStyle = FontStyle.Normal;
            danceCountLabel.resizeTextMaxSize = 26;
            danceCountLabel.gameObject.SetActive(false);
            CreateDanceBeatGuide(rect);
            if (dialogueUI) dialogueUI.PrepareDanceCaption(rect, chapterObjective.font);
            dancePanel.gameObject.SetActive(false);
            wineActionBadge = CreateActionBadge(weddingDirection);
            foodActionBadge = CreateActionBadge(foodDirection);
        }
        GameDialogueOverlay.Ensure(chapterCanvas);
        if (chapterViewCamera) weddingTracking = chapterViewCamera.GetComponentInParent<Chapter1PlayerScale>();
        if (fadeCanvas)
            fadeCanvas.alpha = autoStartOnAwake || autoBeginStoryIfControllerExists ? 1f : 0f;
    }

    private IEnumerator RevealWedding()
    {
        yield return Fade(1f, 0f, 1.8f, progress =>
        {
            // Keep the raised hand visible as the scene brightens even after a slow loading frame.
            if (groomPose) groomPose.Beckon(1.4f * progress);
            if (bridePose) bridePose.Beckon(1.4f * progress);
        });
    }

    private void PrepareCoupleNames()
    {
        if (!weddingDirection) return;
        groomName = CreateWeddingName("新郎");
        brideName = CreateWeddingName("新娘");
    }

    private Text CreateWeddingName(string role)
    {
        Text caption = Instantiate(weddingDirection, chapterCanvas.transform, false);
        caption.name = role;
        Transform copiedBadge = caption.transform.Find("VR_A_Badge");
        if (copiedBadge) { copiedBadge.gameObject.SetActive(false); Destroy(copiedBadge.gameObject); }
        caption.text = role;
        caption.gameObject.SetActive(false);
        caption.fontStyle = FontStyle.Normal;
        caption.fontSize = 24;
        caption.color = new Color(1f, .9f, .68f);
        return caption;
    }

    private void UpdateWeddingName(Text caption, Chapter1WeddingGuestPose host, bool introduce)
    {
        if (!caption || !host || !host.Head) return;
        bool visible = introduce && chapterViewCamera;
        if (visible)
        {
            Vector3 viewport = chapterViewCamera.WorldToViewportPoint(host.Head.position + Vector3.up * (.24f * host.Height));
            visible = viewport.z > 0f && viewport.x > .04f && viewport.x < .96f && viewport.y > .16f && viewport.y < .96f;
            if (visible)
            {
                caption.rectTransform.anchorMin = caption.rectTransform.anchorMax = new Vector2(viewport.x, viewport.y);
                caption.rectTransform.anchoredPosition = Vector2.zero;
                var taskPanel = (RectTransform)chapterObjective.transform.parent;
                if (taskPanel.gameObject.activeSelf)
                {
                    Rect label = caption.rectTransform.rect;
                    label.position += (Vector2)(caption.rectTransform.localPosition - taskPanel.localPosition);
                    visible = !taskPanel.rect.Overlaps(label);
                }
            }
        }
        if (caption.gameObject.activeSelf != visible) caption.gameObject.SetActive(visible);
    }

    private void UpdateChapterPresentation()
    {
        if (!chapterCanvas) return;
        bool xrActive = weddingTracking ? weddingTracking.HasHeadset : InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
        if (xrActive && (!chapterViewCamera || !chapterViewCamera.isActiveAndEnabled || !weddingTracking))
        {
            var active = Camera.main;
            if (active && active.GetComponentInParent<Chapter1PlayerScale>() is Chapter1PlayerScale tracking)
            {
                chapterViewCamera = active;
                weddingTracking = tracking;
            }
        }
        ConfigureChapterCanvas(xrActive);
        bool showTasks = showWeddingQuestProgress && IsFreeExplorationActive() && !openingStoryPlaying
            && !danceRoutineRunning && !(cinematicStoryPlaying && hideGameplayHudDuringCinematic);
        var taskPanel = (RectTransform)chapterObjective.transform.parent;
        bool wasVisible = taskPanel.gameObject.activeSelf;
        if (wasVisible != showTasks) taskPanel.gameObject.SetActive(showTasks);
        if (showTasks)
        {
            // Keep the delivery totals visible beside the raised cup and the bride's face.
            Vector2 corner = bridePose && bridePose.ShowingBridalToast ? ToastTaskCorner : NormalTaskCorner;
            if (taskPanel.anchorMin != corner)
            {
                taskPanel.anchorMin = corner;
                taskPanel.anchorMax = corner + TaskPanelSpan;
            }
            var counts = (deliveredWineCount, sharedFoodCount, wineTargetCount, foodTargetCount, weddingDeliveriesSkipped);
            if (!wasVisible || counts != shownWeddingTasks)
            {
                chapterObjective.text = GetWeddingQuestMissionText();
                shownWeddingTasks = counts;
            }
        }
        if (!weddingDirection) return;
        bool exploring = IsFreeExplorationActive() && !openingStoryPlaying && !danceRoutineRunning
            && !(cinematicStoryPlaying && hideGameplayHudDuringCinematic)
            && !(interactionAnimationRunning || physicalDeliveryAnimating);
        UpdateDancePrompt(exploring && AreWineAndFoodTasksComplete());
        bool introducing = !policeSequenceStarted && ((openingStoryPlaying && (!fadeCanvas || fadeCanvas.alpha < .15f))
            || (exploring && Time.time < greetingUntil && !WeddingActionPlaying));
        UpdateWeddingName(groomName, groomPose, introducing);
        UpdateWeddingName(brideName, bridePose, introducing);
        UpdateWeddingDirection(exploring);
    }

    const float DanceTimingPanelWidth = 560f;
    float danceTimingScale;
    Vector3 danceTimingOffset;

    private void UpdateDancePrompt(bool canJoin)
    {
        bool dancing = danceRoutineRunning && !policeSequenceStarted && !chapterCompleted;
        var guide = dancing && dancePartner ? dancePartner : canJoin || dancing ? FindDanceGuide() : null;
        Transform host = guide ? guide.transform : (canJoin || dancing ? groomActor : null);
        float height = WeddingHintHeight;
        // The wider meter sits just inside the circle, clear of the caller's face.
        Vector3 inward = host && danceCenter ? Vector3.ProjectOnPlane(danceCenter.position - host.position, Vector3.up).normalized : Vector3.zero;
        bool seated = dancing && danceTimingScale > 0f;
        Vector3 offset = seated ? danceTimingOffset : inward * (height * (dancing ? .27f : .08f));
        danceHint.Place(this, host, true, seated ? danceTimingScale : height * .00088f,
            height * (dancing ? -.045f : .20f), offset);
        bool visible = host && danceHint.canvas.gameObject.activeSelf;
        if (dancePanel.gameObject.activeSelf != visible) dancePanel.gameObject.SetActive(visible);
        if (!visible) return;

        bool playing = dancing && !danceFinished;
        DanceCard card = !dancing ? DanceCard.Join : playing ? DanceCard.Playing : DanceCard.Complete;
        if (card != shownDanceCard)
        {
            shownDanceCard = card;
            var panel = dancePanel.rectTransform;
            panel.sizeDelta = playing ? new Vector2(DanceTimingPanelWidth, 126f)
                : card == DanceCard.Join ? new Vector2(300f, 56f) : new Vector2(420f, 88f);
            danceJoinLabel.rectTransform.anchorMin = new Vector2(0f, playing ? .57f : dancing ? .43f : 0f);
            danceCountLabel.rectTransform.anchorMin = new Vector2(0f, playing ? .26f : 0f);
            danceCountLabel.rectTransform.anchorMax = new Vector2(1f, playing ? .59f : .45f);
            danceCountLabel.gameObject.SetActive(dancing);
            danceBeatGuide.gameObject.SetActive(playing);
        }
        if (dancing && shownDanceCount != danceHitCount)
        {
            shownDanceCount = danceHitCount;
            danceCountLabel.text = $"已跟上 {danceHitCount} / {RequiredDanceHits} 下";
        }

        string prompt = card == DanceCard.Join ? DanceJoinPrompt : DanceCompletePrompt;
        bool feedback = playing && danceFeedback != null && DanceBeatPosition < danceFeedbackUntilBeat;
        if (playing)
        {
            prompt = feedback ? danceFeedback : danceUsesHeadset ? DanceSwingPrompt : DesktopDancePrompt;
            danceTimingCursor.anchoredPosition = new Vector2(danceBeatGuide.rect.width * DanceCursorAt(DanceBeatPosition), 0f);
        }
        if (danceJoinLabel.text != prompt)
        {
            danceJoinLabel.text = prompt;
            danceJoinLabel.color = !feedback ? new Color(1f, .92f, .74f)
                : prompt == DanceHitPrompt ? new Color(.77f, 1f, .65f) : new Color(1f, .76f, .47f);
        }
    }

    private void CreateDanceBeatGuide(RectTransform panel)
    {
        danceBeatGuide = DanceMeterStrip(panel, "Drum timing", new Vector2(.08f, .09f), new Vector2(.92f, .21f),
            new Color(.32f, .29f, .25f));
        DanceMeterStrip(danceBeatGuide, "On beat", new Vector2(DanceWindowStart, 0f),
            new Vector2(DanceWindowEnd, 1f), new Color(.42f, .76f, .36f));
        danceTimingCursor = DanceMeterStrip(danceBeatGuide, "Timing cursor", Vector2.zero, Vector2.up, Color.white);
        danceTimingCursor.sizeDelta = new Vector2(7f, 8f);
        danceBeatGuide.gameObject.SetActive(false);
    }

    private static RectTransform DanceMeterStrip(RectTransform parent, string label, Vector2 min, Vector2 max, Color color)
    {
        var strip = new GameObject(label, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        strip.raycastTarget = false;
        strip.color = color;
        var rect = strip.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    Chapter1PlayerScale weddingTracking;

    private void ConfigureChapterCanvas(bool vr)
    {
        var mode = vr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
        var rect = (RectTransform)chapterCanvas.transform;
        Transform parent = vr && chapterViewCamera ? chapterViewCamera.transform : null;
        if (chapterCanvas.renderMode != mode || rect.parent != parent || chapterCanvas.worldCamera != chapterViewCamera)
        {
            rect.SetParent(parent, false);
            chapterCanvas.renderMode = mode;
            chapterCanvas.worldCamera = chapterViewCamera;
            if (vr)
            {
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(1600f, 900f);
                rect.localScale = Vector3.one * .0017f;
                rect.SetLocalPositionAndRotation(Vector3.forward * 2.3f, Quaternion.identity);
            }
            RefreshChoicePanel();
        }
        if (choiceUI) choiceUI.PlaceDecision(vr && waitingForChoice, chapterViewCamera, weddingTracking);
    }

    // The board uses world units. Looking to the side moves the hint out of view
    // together with its subject. It never needs viewport coordinates.
    private sealed class WeddingHintBoard
    {
        internal readonly Canvas canvas;
        internal Transform target;
        private Transform attachment;
        private Vector3 localPoint;

        internal WeddingHintBoard(string name, Transform owner, Vector2 size)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(owner, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)root.transform).sizeDelta = size;
            root.SetActive(false);
        }

        internal void Place(Chapter1PerformanceController owner, Transform subject, bool onPerson,
            float scale, float clearance, Vector3 offset = default)
        {
            Camera view = owner.chapterViewCamera;
            bool show = subject && subject.gameObject.activeInHierarchy && view;
            if (canvas.gameObject.activeSelf != show) canvas.gameObject.SetActive(show);
            if (!show) { target = null; return; }
            if (target != subject)
            {
                target = subject;
                attachment = onPerson ? Chapter1WeddingRigBones.Resolve(subject.GetComponentInChildren<Animator>(),
                    HumanBodyBones.Head, "Head") : null;
                localPoint = Vector3.zero;
                if (!attachment)
                {
                    attachment = subject;
                    if (owner.TryGetReceiverVisualBounds(subject, out Bounds bounds))
                        localPoint = subject.InverseTransformPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
                }
            }
            Vector3 point = attachment.TransformPoint(localPoint) + Vector3.up * clearance + offset;
            Transform board = canvas.transform;
            board.position = point;
            Vector3 towardBoard = point - view.transform.position;
            if (towardBoard.sqrMagnitude > .0001f)
                board.rotation = Quaternion.LookRotation(towardBoard,
                    Mathf.Abs(towardBoard.normalized.y) > .998f ? Vector3.forward : Vector3.up);
            Vector3 parentScale = board.parent.lossyScale;
            board.localScale = new Vector3(scale / Mathf.Max(.0001f, Mathf.Abs(parentScale.x)),
                scale / Mathf.Max(.0001f, Mathf.Abs(parentScale.y)), scale / Mathf.Max(.0001f, Mathf.Abs(parentScale.z)));
            if (canvas.worldCamera != view) canvas.worldCamera = view;
        }
    }

    private float WeddingHintHeight => groomPose ? groomPose.Height : Mathf.Max(1.7f, weddingCircleRadius * .65f);

    private Chapter1CircleDancer FindDanceGuide()
    {
        Vector3 player = GetCurrentPlayerPosition();
        // Keep the same host while two moving neighbours are nearly equally close.
        float nearest = joinGuide && joinGuide.IsActivelyDancing
            ? GetFlatDistance(joinGuide.transform.position, player) * .82f : float.MaxValue;
        if (nearest == float.MaxValue) joinGuide = null;
        foreach (var dancer in weddingCrowdDancers)
        {
            if (!dancer || !dancer.IsActivelyDancing) continue;
            float distance = GetFlatDistance(dancer.transform.position, player);
            if (distance >= nearest) continue;
            nearest = distance;
            joinGuide = dancer;
        }
        return joinGuide;
    }

    private void UpdateWeddingDirection(bool exploring)
    {
        bool carrying = carriedWeddingItem != WeddingCarryItem.None;
        Transform target = null, food = null;
        string label = "酒杯";
        bool person = false, canUse = false, canTakeFish = false;
        if (!waitingForChoice && exploring && !WeddingGuidanceQuiet)
        {
            if (carrying)
            {
                target = activeDeliveryTarget;
                person = true;
                bool wine = carriedWeddingItem == WeddingCarryItem.Wine;
                label = (wine ? "送酒給" : "分烤魚給") + WeddingReceiverLabel(target, wine);
                canUse = target && GetFlatDistance(GetCurrentPlayerPosition(), target.position) <= Mathf.Max(.5f, physicalDeliveryRange);
            }
            else if (!AreWineAndFoodTasksComplete())
            {
                if (winePickupLocationMarker && winePickupLocationMarker.activeSelf) target = guidedWinePickupSource;
                if (foodPickupLocationMarker && foodPickupLocationMarker.activeSelf) food = guidedFoodPickupSource;
                WeddingAction action = target || food ? NearbyWeddingAction() : WeddingAction.None;
                canUse = action == WeddingAction.TakeWine;
                canTakeFish = action == WeddingAction.TakeFood;
                if (canUse) label = "拿酒杯";
            }
        }
        UpdateWeddingHint(wineHint, weddingDirection, wineActionBadge, target, label, person, canUse);
        UpdateWeddingHint(foodHint, foodDirection, foodActionBadge, food, canTakeFish ? "拿烤魚" : "烤魚", false, canTakeFish);
    }

    private void UpdateWeddingHint(WeddingHintBoard board, Text caption, Image badge,
        Transform target, string label, bool person, bool actionable)
    {
        float height = WeddingHintHeight;
        board.Place(this, target, person, height * .0016f, height * (person ? .20f : .09f));
        if (!board.canvas.gameObject.activeSelf) return;
        if (caption.text != label) caption.text = label;
        if (badge.gameObject.activeSelf != actionable) badge.gameObject.SetActive(actionable);
    }

    private Image CreateActionBadge(Text caption)
    {
        if (!actionBadgeSprite)
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.name = "VR_A_Circle";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f));
                    // Draw the A directly into the sprite, independent of the UI font.
                    Vector2 point = new Vector2(x, y);
                    bool letterPixel = BadgeStroke(point, new Vector2(43, 38), new Vector2(64, 90))
                        || BadgeStroke(point, new Vector2(64, 90), new Vector2(85, 38))
                        || BadgeStroke(point, new Vector2(51, 57), new Vector2(77, 57));
                    pixels[y * size + x] = letterPixel ? new Color32(255, 238, 174, 255) : r > 61f ? new Color32(0, 0, 0, 0)
                        : r > 54f ? new Color32(255, 255, 255, 255)
                        : new Color32(48, 37, 19, 255);
                }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            actionBadgeSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f),
                100f, 0, SpriteMeshType.FullRect);
        }
        var badge = new GameObject("VR_A_Badge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        badge.transform.SetParent(caption.transform, false);
        badge.sprite = actionBadgeSprite;
        badge.raycastTarget = false;
        var rect = badge.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
        rect.sizeDelta = new Vector2(56f, 56f);
        rect.anchoredPosition = new Vector2(0f, 25f);
        badge.gameObject.SetActive(false);
        return badge;
    }

    private static bool BadgeStroke(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 delta = end - start;
        float t = Mathf.Clamp01(Vector2.Dot(point - start, delta) / delta.sqrMagnitude);
        return (point - (start + t * delta)).sqrMagnitude <= 16f;
    }
}
