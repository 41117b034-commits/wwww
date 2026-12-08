using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

public partial class Chapter1PerformanceController
{
    [Header("開場與章節目標")]
    public Chapter1EyeOpening openingSequence;
    [SerializeField] private Text chapterObjective;
    private Canvas chapterCanvas;
    private Camera chapterViewCamera;
    private Text weddingDirection;
    private Text foodDirection;
    private Text brideName, groomName;
    private Button danceJoinButton;
    private Text danceJoinLabel, danceTapLabel;
    private enum DanceCard { Unset, Join, Instructions, Hit, Counts, Complete }
    private DanceCard shownDanceCard;
    private RectTransform danceBeatGuide;
    private readonly Image[] danceCounts = new Image[4];
    private int paintedDanceBeat, paintedDanceHit;
    private bool paintedPickup;
    private Image wineActionBadge, foodActionBadge;
    private Sprite actionBadgeSprite;
    private WeddingHintBoard wineHint, foodHint, danceHint;
    private ChapterVRMenuPointer dancePointer;
    private Chapter1CircleDancer joinGuide;
    internal bool HasWeddingWorldPrompts => wineHint != null;
    private string WatchChoiceLabel => HasWeddingWorldPrompts ? optionBLabel : "右手 A　" + optionBLabel;


    private void PrepareChapterPresentation()
    {
        EnsureFadeCanvas();
        if (!chapterObjective) return;
        chapterCanvas = chapterObjective.GetComponentInParent<Canvas>(true);
        chapterViewCamera = chapterCanvas && chapterCanvas.worldCamera ? chapterCanvas.worldCamera : Camera.main;
        if (chapterCanvas && !dialogueUI) dialogueUI = Chapter1DialogueUI.Create(chapterCanvas, chapterObjective.font);
        chapterObjective.transform.parent.gameObject.SetActive(false);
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

            var buttonObject = new GameObject("JoinWeddingDance", typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform rect = (RectTransform)buttonObject.transform;
            rect.SetParent(danceHint.canvas.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(326f, 56f);
            var background = buttonObject.GetComponent<Image>();
            background.color = new Color(.14f, .10f, .065f, .95f);
            danceJoinButton = buttonObject.GetComponent<Button>();
            danceJoinButton.targetGraphic = background;
            danceJoinButton.onClick.AddListener(() =>
            {
                if (CanUseDanceInteraction()) JoinDance(null, playerRoot);
            });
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

            danceTapLabel = Instantiate(danceJoinLabel, rect, false);
            danceTapLabel.name = "DanceButtonAlternative";
            danceTapLabel.rectTransform.anchorMax = new Vector2(1f, .47f);
            danceTapLabel.fontStyle = FontStyle.Normal;
            danceTapLabel.resizeTextMaxSize = 26;
            danceTapLabel.text = DanceTapPrompt;
            danceTapLabel.gameObject.SetActive(false);
            CreateDanceBeatGuide(rect);
            buttonObject.SetActive(false);
            wineActionBadge = CreateActionBadge(weddingDirection);
            foodActionBadge = CreateActionBadge(foodDirection);
            danceHint.canvas.gameObject.AddComponent<GraphicRaycaster>();
            dancePointer = ChapterVRMenuPointer.For(danceHint.canvas);
            dancePointer.RegisterContextButton(danceJoinButton);
        }
        GameDialogueOverlay.Ensure(chapterCanvas);
        if (chapterCanvas) ChapterVRMenuPointer.For(chapterCanvas);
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
            }
        }
        if (caption.gameObject.activeSelf != visible) caption.gameObject.SetActive(visible);
    }

    private void UpdateChapterPresentation()
    {
        if (!chapterCanvas) return;
        bool xrActive = InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
        if (xrActive && Camera.main) chapterViewCamera = Camera.main;
        ConfigureChapterCanvas(xrActive);
        if (!weddingDirection) return;
        bool exploring = IsFreeExplorationActive() && !openingStoryPlaying && !danceRoutineRunning
            && !(cinematicStoryPlaying && hideGameplayHudDuringCinematic)
            && !(interactionAnimationRunning || physicalDeliveryAnimating);
        UpdateDancePrompt(exploring && CanUseDanceInteraction());
        bool introducing = !policeSequenceStarted && ((openingStoryPlaying && (!fadeCanvas || fadeCanvas.alpha < .15f))
            || (exploring && Time.time < greetingUntil && !WeddingActionPlaying));
        UpdateWeddingName(groomName, groomPose, introducing);
        UpdateWeddingName(brideName, bridePose, introducing);
        UpdateWeddingDirection(exploring);
    }

    private void UpdateDancePrompt(bool canJoin)
    {
        bool dancing = danceRoutineRunning && !policeSequenceStarted && !chapterCompleted;
        var guide = dancing && dancePartner ? dancePartner : canJoin || dancing ? FindDanceGuide() : null;
        Transform host = guide ? guide.transform : (canJoin || dancing ? groomActor : null);
        float height = WeddingHintHeight;
        // Hang the card above the inner shoulder. It stays with this dancer as
        // the circle moves and clears their head during the invitation.
        Vector3 inward = host && danceCenter ? Vector3.ProjectOnPlane(danceCenter.position - host.position, Vector3.up).normalized : Vector3.zero;
        danceHint.Place(this, host, true, height * .00088f, height * (dancing ? .105f : .20f),
            inward * (height * (dancing ? .27f : .08f)));
        bool visible = host && danceHint.canvas.gameObject.activeSelf;
        if (danceJoinButton.gameObject.activeSelf != visible) danceJoinButton.gameObject.SetActive(visible);
        if (!visible) return;
        if (canJoin)
            dancePointer.Reach = Mathf.Max(5f, Vector3.Distance(chapterViewCamera.transform.position,
                danceHint.canvas.transform.position) + 2f);

        // During the dance this same panel presents instructions. It must not catch another click.
        if (danceJoinButton.enabled != canJoin)
        {
            danceJoinButton.enabled = canJoin;
            danceJoinButton.targetGraphic.raycastTarget = canJoin;
        }
        bool activeDance = dancing && !danceFinished;
        bool hit = activeDance && Time.time < danceHitVisibleUntil;
        bool following = activeDance && DanceBeatPosition >= 4f && lastDanceHit >= 0 && DanceBeatPosition - lastDanceHit < 4f;
        DanceCard card = !dancing ? DanceCard.Join : danceFinished ? DanceCard.Complete
            : hit ? DanceCard.Hit : following ? DanceCard.Counts : DanceCard.Instructions;
        if (card != shownDanceCard)
        {
            shownDanceCard = card;
            bool instructions = card == DanceCard.Instructions;
            bool compact = card == DanceCard.Hit || card == DanceCard.Counts;
            var panel = (RectTransform)danceJoinButton.transform;
            panel.sizeDelta = instructions ? new Vector2(560f, 96f)
                : compact ? new Vector2(210f, 48f) : new Vector2(dancing ? 410f : 262f, 56f);
            panel.anchoredPosition = Vector2.zero;
            danceJoinButton.targetGraphic.color = new Color(.14f, .10f, .065f, card == DanceCard.Counts ? 0f : dancing ? .72f : .95f);
            danceJoinLabel.gameObject.SetActive(card != DanceCard.Counts);
            danceJoinLabel.rectTransform.anchorMin = new Vector2(0f, instructions ? .47f : 0f);
            danceTapLabel.gameObject.SetActive(instructions);
            danceBeatGuide.anchoredPosition = new Vector2(0f, card == DanceCard.Counts ? 24f : -12f);
        }
        string prompt = !dancing ? DanceJoinPrompt : danceFinished ? DanceCompletePrompt : hit ? DanceHitPrompt : DanceSwingPrompt;
        if (danceJoinLabel.text != prompt) danceJoinLabel.text = prompt;
        UpdateDanceBeatGuide(activeDance && danceBeatPeriod > 0d);
    }

    private void CreateDanceBeatGuide(RectTransform panel)
    {
        danceBeatGuide = new GameObject("Four drum beats", typeof(RectTransform)).GetComponent<RectTransform>();
        danceBeatGuide.SetParent(panel, false);
        danceBeatGuide.anchorMin = danceBeatGuide.anchorMax = new Vector2(.5f, 0f);
        danceBeatGuide.anchoredPosition = new Vector2(0f, -14f);
        danceBeatGuide.sizeDelta = new Vector2(132f, 18f);
        for (int i = 0; i < danceCounts.Length; i++)
        {
            var mark = new GameObject("Beat " + (i + 1), typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            mark.rectTransform.SetParent(danceBeatGuide, false);
            mark.rectTransform.anchoredPosition = new Vector2((i - 1.5f) * 31f, 0f);
            mark.rectTransform.sizeDelta = new Vector2(13f, 13f);
            mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            mark.raycastTarget = false;
            danceCounts[i] = mark;
        }
        danceBeatGuide.gameObject.SetActive(false);
    }

    private void UpdateDanceBeatGuide(bool visible)
    {
        bool wasVisible = danceBeatGuide.gameObject.activeSelf;
        if (visible != wasVisible) danceBeatGuide.gameObject.SetActive(visible);
        if (!visible) return;
        int beat = Mathf.Max(-1, Mathf.FloorToInt(DanceBeatPosition));
        bool pickup = beat < 0 || DanceBeatPosition - beat >= .65f;
        if (wasVisible && beat == paintedDanceBeat && pickup == paintedPickup && lastDanceHit == paintedDanceHit) return;
        paintedDanceBeat = beat;
        paintedPickup = pickup;
        paintedDanceHit = lastDanceHit;
        for (int i = 0; i < danceCounts.Length; i++)
        {
            bool current = beat >= 0 && i == (beat & 3);
            bool next = pickup && i == ((beat + 1) & 3);
            var mark = danceCounts[i];
            mark.color = current ? (lastDanceHit == beat ? new Color(1f,.78f,.33f) : new Color(1f,.94f,.79f))
                : next ? new Color(.97f,.70f,.39f) : new Color(.42f,.32f,.21f,.95f);
            mark.rectTransform.localScale = Vector3.one * (current ? 1.4f : next ? 1.15f : 1f);
        }
    }

    private void ConfigureChapterCanvas(bool vr)
    {
        RenderMode mode = vr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
        if (chapterCanvas.renderMode == mode) return;
        RectTransform rect = (RectTransform)chapterCanvas.transform;
        // Desktop glyphs need pixel coordinates, especially in this village at
        // (3700, -5800). A tiny camera-space canvas loses precision there.
        rect.SetParent(vr && chapterViewCamera ? chapterViewCamera.transform : null, false);
        chapterCanvas.renderMode = mode;
        chapterCanvas.worldCamera = chapterViewCamera;
        RefreshChoicePanel();
        if (!vr) return;

        // Keep the chapter UI and fade aligned with the tracked camera.
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(1600f, 900f);
        rect.localScale = Vector3.one * .0017f;
        rect.localRotation = Quaternion.identity;
        rect.localPosition = Vector3.forward * 2.3f;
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
        if (waitingForChoice)
        {
            target = doorwayVictim ? doorwayVictim.transform : femaleVillagerActor ? femaleVillagerActor : groomActor;
            label = optionBLabel;
            person = canUse = true;
        }
        else if (exploring && !WeddingGuidanceQuiet)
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
