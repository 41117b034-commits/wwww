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
    private Text danceJoinLabel;
    private WeddingAction displayedAction;
    private float nextActionCheck;
    private bool objectiveLayoutReady, objectiveLayoutVR;
    private Vector2 objectiveLayoutSize;
    private Image wineActionBadge, foodActionBadge;
    private Sprite actionBadgeSprite;
    private Canvas wineWorldHint, foodWorldHint;


    private void PrepareChapterPresentation()
    {
        if (!chapterObjective) return;
        chapterCanvas = chapterObjective.GetComponentInParent<Canvas>(true);
        chapterViewCamera = chapterCanvas && chapterCanvas.worldCamera ? chapterCanvas.worldCamera : Camera.main;
        if (chapterCanvas && !dialogueUI) dialogueUI = Chapter1DialogueUI.Create(chapterCanvas, chapterObjective.font);
        chapterObjective.transform.parent.gameObject.SetActive(false);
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
            danceJoinLabel.fontSize = 24;
            danceJoinLabel.color = new Color(1f, .92f, .74f);
            danceJoinLabel.gameObject.SetActive(true);
            buttonObject.SetActive(false);
            wineActionBadge = CreateActionBadge(weddingDirection);
            foodActionBadge = CreateActionBadge(foodDirection);
        }
        GameDialogueOverlay.Ensure(chapterCanvas);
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
        ConfigureChapterCanvas(InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid);
        LayoutChapterObjective();
        bool visible = !openingStoryPlaying && !chapterCompleted
            && !(weddingElder && (interactionAnimationRunning || physicalDeliveryAnimating))
            && (waitingForChoice || (!(cinematicStoryPlaying && hideGameplayHudDuringCinematic)
                && (IsFreeExplorationActive() || (policeSequenceStarted && !doorwayStaged))));
        GameObject heading = chapterObjective.transform.parent.gameObject;
        if (heading.activeSelf != visible)
        {
            heading.SetActive(visible);
            if (visible) RefreshChapterObjective();
        }
        if (!weddingDirection) return;
        bool exploring = visible && IsFreeExplorationActive();
        bool canJoin = exploring && CanUseDanceInteraction();
        if (danceJoinButton.gameObject.activeSelf != canJoin) danceJoinButton.gameObject.SetActive(canJoin);
        if (canJoin) danceJoinLabel.text = "加入舞蹈　［A］";
        bool introducing = !policeSequenceStarted && ((openingStoryPlaying && (!fadeCanvas || fadeCanvas.alpha < .15f))
            || (exploring && Time.time < greetingUntil && !WeddingActionPlaying));
        UpdateWeddingName(groomName, groomPose, introducing);
        UpdateWeddingName(brideName, bridePose, introducing);
        if (exploring && Time.unscaledTime >= nextActionCheck)
        {
            nextActionCheck = Time.unscaledTime + .1f;
            WeddingAction action = NearbyWeddingAction();
            if (action != displayedAction) RefreshChapterObjective();
        }
        UpdateWeddingDirection(exploring);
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

        // The scene parents this canvas to the player camera, so head tracking
        // also positions the heading and the full-field curtain between frames.
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(1600f, 900f);
        rect.localScale = Vector3.one * .0017f;
        rect.localRotation = Quaternion.identity;
        rect.localPosition = Vector3.forward * 2.3f;
    }

    // Keep the mission in the comfortable central region of the VR view.
    private void LayoutChapterObjective()
    {
        if (!chapterObjective || !chapterCanvas) return;
        RectTransform panel = chapterObjective.transform.parent as RectTransform;
        if (!panel || panel == chapterCanvas.transform) return;
        RectTransform parent = panel.parent as RectTransform;
        if (!parent) return;

        float width = parent.rect.width;
        float height = parent.rect.height;
        if (width <= 0f || height <= 0f) return;

        bool vr = chapterCanvas.renderMode == RenderMode.WorldSpace;
        Vector2 size = new Vector2(width, height);
        if (objectiveLayoutReady && objectiveLayoutSize == size && objectiveLayoutVR == vr) return;
        objectiveLayoutReady = true;
        objectiveLayoutSize = size;
        objectiveLayoutVR = vr;
        float unit = Mathf.Min(width / 1600f, height / 900f);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f, vr ? .76f : .84f);
        panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = Vector2.zero;
        panel.localScale = Vector3.one;
        panel.sizeDelta = new Vector2(920f, 150f) * unit;

        Image background = panel.GetComponent<Image>();
        if (!background) background = panel.gameObject.AddComponent<Image>();
        background.color = new Color(.035f, .025f, .015f, .88f);
        background.raycastTarget = false;

        Text[] labels = panel.GetComponentsInChildren<Text>(true);
        Text title = null;
        foreach (Text label in labels)
        {
            if (label != chapterObjective && label.transform.parent == panel)
            {
                title = label;
                break;
            }
        }

        if (title)
        {
            LayoutObjectiveLabel(title, .66f, .96f, 32f, unit);
            title.color = new Color(1f, .87f, .59f);
        }
        LayoutObjectiveLabel(chapterObjective, .04f, title ? .66f : .96f, 44f, unit);
        chapterObjective.color = Color.white;
    }

    private static void LayoutObjectiveLabel(Text label, float bottom, float top, float fontSize, float unit)
    {
        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(.035f, bottom);
        rect.anchorMax = new Vector2(.965f, top);
        rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        label.alignment = TextAnchor.MiddleCenter;
        label.fontStyle = FontStyle.Bold;
        label.fontSize = Mathf.Max(1, Mathf.RoundToInt(fontSize * unit));
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = Mathf.Max(1, Mathf.RoundToInt(28f * unit));
        label.resizeTextMaxSize = label.fontSize;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.raycastTarget = false;
        Outline outline = label.GetComponent<Outline>();
        if (!outline) outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, .9f);
        outline.effectDistance = Vector2.one * Mathf.Max(1f, 1.5f * unit);
    }

    private void RefreshChapterObjective()
    {
        if (chapterObjective && chapterObjective.transform.parent.gameObject.activeSelf)
            chapterObjective.text = CurrentChapterObjective();
    }

    private string CurrentChapterObjective()
    {
        if (waitingForChoice) return doorwayStaged ? "回應木屋前的衝突" : "選擇上前阻止，或沉默觀望";
        if (!IsFreeExplorationActive()) return missionText;
        if (danceRoutineRunning) return "跟著鼓聲，與族人一起跳舞";

        int wine = Mathf.Max(1, wineTargetCount);
        int food = Mathf.Max(1, foodTargetCount);
        if (weddingElder)
        {
            displayedAction = NearbyWeddingAction();
            string press = "按手把 A ";
            switch (displayedAction)
            {
                case WeddingAction.TakeWine: return press + (FirstCupPending ? "拿起第一杯酒" : "拿酒");
                case WeddingAction.TakeFood: return press + "拿取烤魚";
                case WeddingAction.GiveWine: return press + "把酒交給" + WeddingReceiverLabel(GetDesignatedPhysicalDeliveryTarget(true), true);
                case WeddingAction.GiveFood: return press + "把烤魚交給" + WeddingReceiverLabel(GetDesignatedPhysicalDeliveryTarget(false), false);
                case WeddingAction.JoinDance: return $"送酒 {wine}/{wine}、分烤魚 {food}/{food}";
            }
            if (carriedWeddingItem != WeddingCarryItem.None)
            {
                string putBack = "（手把 B 放回）";
                bool carryingWine = carriedWeddingItem == WeddingCarryItem.Wine;
                string name = WeddingReceiverLabel(GetDesignatedPhysicalDeliveryTarget(carryingWine), carryingWine);
                if (!carryingWine) return $"把烤魚送給{name} {sharedFoodCount}/{food}" + putBack;
                return (FirstCupPending ? "把第一杯酒送給" + ElderName : $"把酒送給{name} {deliveredWineCount}/{wine}") + putBack;
            }
        }
        if (carriedWeddingItem == WeddingCarryItem.Wine)
            return $"把酒送給有黃色標記的賓客（{deliveredWineCount}/{wine}）";
        if (carriedWeddingItem == WeddingCarryItem.Food)
            return $"把食物送給有黃色標記的族人（{sharedFoodCount}/{food}）";

        if (deliveredWineCount < wine && sharedFoodCount < food)
            return $"送酒 {deliveredWineCount}/{wine}、分烤魚 {sharedFoodCount}/{food}";
        if (deliveredWineCount < wine)
            return $"循標記取酒，送給賓客（{deliveredWineCount}/{wine}）";
        if (sharedFoodCount < food)
            return $"循標記取烤魚，分給族人（{sharedFoodCount}/{food}）";
        return danceFinished ? "婚禮任務已完成" : "靠近跳舞的族人，加入舞圈";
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
        PlaceWeddingDirection(foodDirection, food, "食物", pickupLocationMarkerHeight);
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
                    pixels[y * size + x] = letterPixel ? new Color32(255, 255, 255, 255) : r > 61f ? new Color32(0, 0, 0, 0)
                        : r > 54f ? new Color32(255, 255, 255, 255)
                        : new Color32(15, 15, 15, 235);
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
        rect.sizeDelta = new Vector2(54f, 54f);
        rect.anchoredPosition = new Vector2(0f, 29f);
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
        bool vr = chapterCanvas.renderMode == RenderMode.WorldSpace;
        if (vr)
        {
            badge.gameObject.SetActive(false);
            caption.gameObject.SetActive(false);
            if (badge == wineActionBadge)
                UpdateWorldHint(ref wineWorldHint, target, height, actionable, label);
            else
                UpdateWorldHint(ref foodWorldHint, target, height, actionable, label);
            return;
        }
        if (wineWorldHint) wineWorldHint.gameObject.SetActive(false);
        if (foodWorldHint) foodWorldHint.gameObject.SetActive(false);
        bool show = actionable && target && chapterViewCamera && caption.gameObject.activeSelf;
        if (show)
        {
            Vector3 point = chapterViewCamera.WorldToViewportPoint(target.position + Vector3.up * height);
            show = point.z > 0f && Mathf.Abs(point.x - .5f) <= .43f && Mathf.Abs(point.y - .5f) <= .22f;
        }
        if (badge.gameObject.activeSelf != show) badge.gameObject.SetActive(show);
    }

    private void UpdateWorldHint(ref Canvas hint, Transform target, float height, bool actionable, string label)
    {
        if (!target || !chapterViewCamera)
        {
            if (hint) hint.gameObject.SetActive(false);
            return;
        }
        if (!hint)
        {
            var root = new GameObject("WeddingWorldHint", typeof(RectTransform), typeof(Canvas));
            hint = root.GetComponent<Canvas>();
            hint.renderMode = RenderMode.WorldSpace;
            root.transform.SetParent(transform, false);
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(160f, 110f);
            var icon = new GameObject("A", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(rect, false);
            icon.sprite = actionBadgeSprite;
            icon.raycastTarget = false;
            icon.rectTransform.sizeDelta = new Vector2(64f, 64f);
            icon.rectTransform.anchoredPosition = new Vector2(0f, 22f);
            var text = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
            text.transform.SetParent(rect, false);
            text.font = chapterObjective.font;
            text.fontSize = 30;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(160f, 44f);
            text.rectTransform.anchoredPosition = new Vector2(0f, -32f);
            text.GetComponent<Outline>().effectColor = Color.black;
        }
        hint.worldCamera = chapterViewCamera;
        hint.gameObject.SetActive(true);
        // Anchor to the actual world target; only the orientation faces the viewer.
        hint.transform.position = target.position + Vector3.up * height;
        hint.transform.rotation = chapterViewCamera.transform.rotation;
        Vector3 scale = transform.lossyScale;
        hint.transform.localScale = new Vector3(.004f / Mathf.Max(.0001f, Mathf.Abs(scale.x)), .004f / Mathf.Max(.0001f, Mathf.Abs(scale.y)), .004f / Mathf.Max(.0001f, Mathf.Abs(scale.z)));
        hint.transform.Find("A").gameObject.SetActive(actionable);
        hint.transform.Find("Label").GetComponent<Text>().text = label;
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
