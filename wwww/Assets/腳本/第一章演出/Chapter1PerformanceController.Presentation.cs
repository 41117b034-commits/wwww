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
    private Image wineActionBadge, foodActionBadge;
    private Sprite actionBadgeSprite;
    private SpriteRenderer wineWorldHint, foodWorldHint;


    private void PrepareChapterPresentation()
    {
        EnsureFadeCanvas();
        if (!chapterObjective) return;
        chapterCanvas = chapterObjective.GetComponentInParent<Canvas>(true);
        chapterViewCamera = chapterCanvas && chapterCanvas.worldCamera ? chapterCanvas.worldCamera : Camera.main;
        if (chapterCanvas && !dialogueUI) dialogueUI = Chapter1DialogueUI.Create(chapterCanvas, chapterObjective.font);
        RectTransform quest = (RectTransform)chapterObjective.transform.parent;
        quest.anchorMin = new Vector2(.23f,.79f);
        quest.anchorMax = new Vector2(.77f,.93f);
        chapterObjective.resizeTextForBestFit = true;
        chapterObjective.resizeTextMinSize = 23;
        chapterObjective.resizeTextMaxSize = 32;
        chapterObjective.fontStyle = FontStyle.Bold;
        quest.gameObject.SetActive(false);
        if (weddingElder && chapterCanvas)
        {
            weddingDirection = new GameObject("WeddingDirection", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
            weddingDirection.transform.SetParent(chapterCanvas.transform, false);
            weddingDirection.font = chapterObjective.font;
            weddingDirection.fontSize = 30;
            weddingDirection.alignment = TextAnchor.MiddleCenter;
            weddingDirection.raycastTarget = false;
            weddingDirection.rectTransform.sizeDelta = new Vector2(154f, 44f);
            var outline = weddingDirection.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, .85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            weddingDirection.gameObject.SetActive(false);
            foodDirection = Instantiate(weddingDirection, chapterCanvas.transform, false);
            foodDirection.name = "WeddingFoodDirection";

            var buttonObject = new GameObject("JoinWeddingDance", typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform rect = (RectTransform)buttonObject.transform;
            rect.SetParent(chapterCanvas.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .22f);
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
            buttonObject.SetActive(false);
            wineActionBadge = CreateActionBadge(weddingDirection);
            foodActionBadge = CreateActionBadge(foodDirection);
        }
        GameDialogueOverlay.Ensure(chapterCanvas);
        if (chapterCanvas) ChapterVRMenuPointer.For(chapterCanvas).RegisterContextButton(danceJoinButton);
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
        var quest = chapterObjective.transform.parent.gameObject;
        if (quest.activeSelf != exploring) quest.SetActive(exploring);
        if (exploring)
        {
            string task = string.IsNullOrEmpty(missionText) ? GetWeddingQuestMissionText() : missionText;
            if (chapterObjective.text != task) chapterObjective.text = task;
        }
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
        bool visible = canJoin || dancing;
        if (danceJoinButton.gameObject.activeSelf != visible) danceJoinButton.gameObject.SetActive(visible);
        if (!visible) return;

        // During the dance this same panel presents instructions. It must not catch another click.
        if (danceJoinButton.enabled != canJoin)
        {
            danceJoinButton.enabled = canJoin;
            danceJoinButton.targetGraphic.raycastTarget = canJoin;
            RectTransform panel = (RectTransform)danceJoinButton.transform;
            panel.anchorMin = dancing ? new Vector2(.13f, .71f) : new Vector2(.5f, .22f);
            panel.anchorMax = dancing ? new Vector2(.87f, .85f) : panel.anchorMin;
            panel.sizeDelta = dancing ? Vector2.zero : new Vector2(326f, 56f);
            panel.anchoredPosition = Vector2.zero;
        }
        bool showAlternative = dancing && !danceFinished;
        if (danceTapLabel.gameObject.activeSelf != showAlternative)
        {
            danceTapLabel.gameObject.SetActive(showAlternative);
            danceJoinLabel.rectTransform.anchorMin = new Vector2(0f, showAlternative ? .47f : 0f);
        }
        string prompt = DanceJoinPrompt;
        if (dancing)
        {
            prompt = danceFinished ? DanceCompletePrompt : DanceSwingPrompt;
            if (!danceFinished && Time.time < danceHitVisibleUntil) prompt = DanceHitPrompt;
        }
        if (danceJoinLabel.text != prompt) danceJoinLabel.text = prompt;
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

    private void UpdateWeddingDirection(bool exploring)
    {
        Transform target = null;
        string label = "";
        Transform food = null;
        if (exploring && !WeddingGuidanceQuiet)
        {
            if (carriedWeddingItem != WeddingCarryItem.None)
            {
                target = activeDeliveryTarget;
                label = WeddingReceiverLabel(target, carriedWeddingItem == WeddingCarryItem.Wine);
            }
            else if (!AreWineAndFoodTasksComplete())
            {
                if (winePickupLocationMarker && winePickupLocationMarker.activeSelf)
                    target = winePickupLocationMarker.transform;
                if (foodPickupLocationMarker && foodPickupLocationMarker.activeSelf)
                    food = foodPickupLocationMarker.transform;
                label = "酒";
            }
            else if (!danceFinished && !danceJoinButton.gameObject.activeSelf)
            {
                target = danceCenter;
                label = "舞圈";
            }
        }
        bool carrying = carriedWeddingItem != WeddingCarryItem.None;
        PlaceWeddingDirection(weddingDirection, target, label, carrying ? activeDeliveryMarkerHeight : pickupLocationMarkerHeight);
        PlaceWeddingDirection(foodDirection, food, "烤魚", pickupLocationMarkerHeight);
        UpdateActionBadge(wineActionBadge, weddingDirection, target, carrying ? activeDeliveryMarkerHeight : pickupLocationMarkerHeight, carrying || label == "酒", label);
        UpdateActionBadge(foodActionBadge, foodDirection, food, pickupLocationMarkerHeight, true, "食物");
        if (chapterCanvas.renderMode == RenderMode.WorldSpace) return;
        if (!weddingDirection.gameObject.activeSelf || !foodDirection.gameObject.activeSelf) return;
        RectTransform foodRect = foodDirection.rectTransform;
        Vector2 canvasSize = ((RectTransform)chapterCanvas.transform).rect.size;
        Vector2 gap = Vector2.Scale(foodRect.anchorMin - weddingDirection.rectTransform.anchorMin, canvasSize);
        float line = foodRect.sizeDelta.y;
        if (Mathf.Abs(gap.x) < (weddingDirection.preferredWidth + foodDirection.preferredWidth) * .5f + 8f && Mathf.Abs(gap.y) < line)
            foodRect.anchoredPosition = Vector2.up * ((foodRect.anchorMin.y < .5f ? line : -line) - gap.y);

    }

    private Image CreateActionBadge(Text caption)
    {
        if (!actionBadgeSprite)
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "VR_A_Circle";
            texture.wrapMode = TextureWrapMode.Clamp;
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
            texture.Apply();
            actionBadgeSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
        }
        var badge = new GameObject("VR_A_Badge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        badge.transform.SetParent(caption.transform, false);
        badge.sprite = actionBadgeSprite;
        badge.raycastTarget = false;
        var rect = badge.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
        rect.sizeDelta = new Vector2(64f, 64f);
        rect.anchoredPosition = new Vector2(0f, 35f);
        badge.gameObject.SetActive(false);
        return badge;
    }

    private static bool BadgeStroke(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 delta = end - start;
        float t = Mathf.Clamp01(Vector2.Dot(point - start, delta) / delta.sqrMagnitude);
        return (point - (start + t * delta)).sqrMagnitude <= 16f;
    }

    private void UpdateActionBadge(Image badge, Text caption, Transform target, float height, bool actionable, string label)
    {
        if (!badge) return;
        bool onscreen = target && chapterViewCamera && actionable && caption.gameObject.activeSelf;
        if (onscreen)
        {
            var point = chapterViewCamera.WorldToViewportPoint(target.position + Vector3.up * height);
            onscreen = point.z > 0 && point.x > .16f && point.x < .84f && point.y > .18f && point.y < .78f;
        }
        if (badge.gameObject.activeSelf != onscreen) badge.gameObject.SetActive(onscreen);
        if (badge == wineActionBadge)
            UpdateWorldHint(ref wineWorldHint, target, height, actionable, label);
        else
            UpdateWorldHint(ref foodWorldHint, target, height, actionable, label);
    }

    private void UpdateWorldHint(ref SpriteRenderer hint, Transform target, float height, bool actionable, string label)
    {
        if (!target || !chapterViewCamera || !actionable)
        {
            if (hint) hint.gameObject.SetActive(false);
            return;
        }
        if (!hint)
        {
            var root = new GameObject("WeddingWorldAButton", typeof(SpriteRenderer));
            root.transform.SetParent(transform, true);
            hint = root.GetComponent<SpriteRenderer>();
            hint.sprite = actionBadgeSprite;
            hint.sortingOrder = 100;
        }
        // Use a layer visible to the XR camera, preferring Default.
        int mask = chapterViewCamera.cullingMask;
        int layer = 0;
        if ((mask & 1) == 0)
        {
            layer = chapterCanvas.gameObject.layer;
            if ((mask & (1 << layer)) == 0)
                for (int i = 0; i < 32; i++)
                    if ((mask & (1 << i)) != 0) { layer = i; break; }
        }
        hint.gameObject.layer = layer;
        hint.gameObject.SetActive(true);
        // Raise the icon above the existing beacon, avoiding overlap.
        hint.transform.position = target.position + Vector3.up * (height + .45f);
        hint.transform.rotation = chapterViewCamera.transform.rotation;
        float diameter = Mathf.Clamp(Vector3.Distance(chapterViewCamera.transform.position, hint.transform.position) * .052f, .75f, 3.5f);
        float size = diameter / Mathf.Max(.001f, hint.sprite.bounds.size.x);
        Vector3 scale = transform.lossyScale;
        hint.transform.localScale = new Vector3(size / Mathf.Max(.0001f, Mathf.Abs(scale.x)), size / Mathf.Max(.0001f, Mathf.Abs(scale.y)), size / Mathf.Max(.0001f, Mathf.Abs(scale.z)));
    }

    private void PlaceWeddingDirection(Text caption, Transform target, string label, float height)
    {
        bool show = target && chapterViewCamera;
        if (caption.gameObject.activeSelf != show) caption.gameObject.SetActive(show);
        if (!show) return;
        Vector3 point = chapterViewCamera.WorldToViewportPoint(target.position + Vector3.up * height);
        Vector2 offset = new Vector2(point.x - .5f, point.y - .5f);
        if (point.z < 0f) offset = -offset;
        bool offscreen = point.z <= 0f || Mathf.Abs(offset.x) > .43f || Mathf.Abs(offset.y) > .22f;
        if (offscreen)
        {
            if (offset.sqrMagnitude < .0001f) offset = Vector2.left;
            offset /= Mathf.Max(Mathf.Abs(offset.x) / .43f, Mathf.Abs(offset.y) / .22f);
            label = GetPickupIndicatorDirection(new Vector2(offset.x, -offset.y)) + " " + label;
        }
        Vector2 anchor = new Vector2(.5f, .5f) + offset;
        caption.rectTransform.anchorMin = caption.rectTransform.anchorMax = anchor;
        caption.rectTransform.anchoredPosition = Vector2.zero;
        if (caption.text != label) caption.text = label;
    }
}
