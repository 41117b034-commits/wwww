using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;

public sealed class MenuPresentationController : MonoBehaviour
{
    private static MenuPresentationController instance;
    private static bool HeadsetConnected => InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;

#if UNITY_EDITOR
    // Scope the presentation PC's workaround to this checkout and Windows user.
    private const string PresentationMenu = "Tools/霧社事件/發表機相容模式";
    private static string PresentationKey => "Wushe.PresentationMode." + Application.dataPath;
    private static bool PresentationEnabled => UnityEditor.EditorPrefs.GetBool(PresentationKey, false);

    [UnityEditor.MenuItem(PresentationMenu)]
    private static void TogglePresentationMode()
    {
        bool enabled = !PresentationEnabled;
        UnityEditor.EditorPrefs.SetBool(PresentationKey, enabled);
        UnityEditor.Menu.SetChecked(PresentationMenu, enabled);
        Debug.Log(enabled
            ? "發表機相容模式已開啟。下次播放會降低貼圖解析度，使用即時山村畫面載入章節。"
            : "發表機相容模式已關閉。下次播放會使用原本的畫質與載入方式。");
    }

    [UnityEditor.MenuItem(PresentationMenu, true)]
    private static bool ValidatePresentationMode()
    {
        UnityEditor.Menu.SetChecked(PresentationMenu, PresentationEnabled);
        return !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode;
    }
#else
    private static bool PresentationEnabled => false;
#endif
    private bool presentationMode;

    private readonly HashSet<int> boundLanguageButtons = new HashSet<int>();
    private readonly HashSet<int> boundVolumeButtons = new HashSet<int>();
    private readonly HashSet<int> boundExitButtons = new HashSet<int>();
    private TextMeshProUGUI volumeLabel;
    private AudioSource volumePreviewSource;
    private AudioClip volumePreviewClip;
    private MenuVistaPages pages;
    private readonly HashSet<MenuPage> preparedPages = new HashSet<MenuPage>();
    private GameObject exitConfirmationOverlay;
    private bool quitPending;
    private bool enteringChapter;
    // Finishing or skipping the tutorial unlocks chapters for this run only.
    private bool chaptersUnlocked;
    private VillageTutorial practice;
    // This choice belongs to one uninterrupted visit through the chapter menu.
    private enum WeaponHandoff { None, ReturningToMenu, InChapterMenu, OpeningFourth }
    private WeaponHandoff weaponHandoff;
    private Chapter3Weapons.Weapon completedWeapon;

    public static void RememberChapter3Weapon(Chapter3Weapons.Weapon weapon)
    {
        if (!instance) return;
        instance.completedWeapon = weapon;
        instance.weaponHandoff = WeaponHandoff.ReturningToMenu;
    }

    public static Chapter3Weapons.Weapon TakeChapter4Weapon()
    {
        if (!instance || instance.weaponHandoff != WeaponHandoff.OpeningFourth)
            return Chapter3Weapons.Weapon.Rifle;
        instance.weaponHandoff = WeaponHandoff.None;
        return instance.completedWeapon;
    }
    private readonly List<ChapterEntryMesh> preparedMeshes = new List<ChapterEntryMesh>();
    private ResourceRequest preparingMesh;
    private bool skipMeshPreparation;
    private static readonly string[] SharedBodies =
        { "f32c0c9b", "4931ae9c", "9c8dfc1a", "3a511942", "e2dbffa6" };

    private static readonly string[] ChapterPrefixes =
    {
        "第一章",
        "第二章",
        "第三章",
        "第四章"
    };

    private static readonly (string title, string duration, string description)[] Chapters =
    {
        ("第一章\n婚禮與導火線", "約 4～7 分鐘",
            "替新人招待賓客，和族人一起跳舞。\n當日本警察闖入婚宴、踢翻酒杯，\n甚至動手拉扯新娘，\n你會上前阻止，還是沉默觀望？"),
        ("第二章\n新規定與秘密會議", "約 3～6 分鐘",
            "日本警察命令你和族人上山，\n砍下聖地裡的巨木。\n面對一次又一次的壓迫，\n你會選擇反抗嗎？"),
        ("第三章\n霧社突襲與戰鬥", "約 6～10 分鐘",
            "帶上武器，與同伴攻進霧社公學校。\n戰鬥過後，與其他族人會合，一起撤離。"),
        ("第四章\n日軍鎮壓與毒氣攻擊", "約 4～6 分鐘",
            "與同伴躲避日軍的追擊，\n努力存活下去。")
    };

    private static readonly Vector2[] ChapterPositions =
    {
        new Vector2(-27f, 7f),
        new Vector2(27f, 7f),
        new Vector2(-27f, -29f),
        new Vector2(27f, -29f)
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateRuntimeController()
    {
        if (instance != null)
        {
            return;
        }

        GameObject controllerObject = new GameObject("Menu Presentation Controller");
        instance = controllerObject.AddComponent<MenuPresentationController>();
        DontDestroyOnLoad(controllerObject);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        presentationMode = PresentationEnabled;
        skipMeshPreparation = Application.isMobilePlatform || presentationMode;
        if (presentationMode)
        {
            // Set the limit once before the first scene, never during XR handoff.
            QualitySettings.globalTextureMipmapLimit = Mathf.Max(2, QualitySettings.globalTextureMipmapLimit);
            Debug.Log($"[WusheLoad] Presentation mode, mip limit {QualitySettings.globalTextureMipmapLimit}, " +
                $"RAM {SystemInfo.systemMemorySize} MB, GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB)");
        }
        Application.lowMemory += ReleasePreparedMeshes;
        GameSubtitleLanguage unused = GameLanguageSettings.CurrentLanguage;
        GameAudioSettings.Apply();
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Application.lowMemory -= ReleasePreparedMeshes;
            instance = null;
        }
    }

    private void Update()
    {
        if (exitConfirmationOverlay != null
            && exitConfirmationOverlay.activeSelf
            && !quitPending
            && Input.GetKeyDown(KeyCode.Escape))
        {
            HideExitConfirmation();
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive && scene != SceneManager.GetActiveScene()) return;
        if (mode == LoadSceneMode.Single && scene.name != "第二章") Chapter2LocalDialogue.ReleasePreload();
        ChapterExitMenu.Attach(scene);
        if (mode == LoadSceneMode.Single)
        {
            if (weaponHandoff == WeaponHandoff.ReturningToMenu && scene.name.Contains("選擇章節"))
                weaponHandoff = WeaponHandoff.InChapterMenu;
            else if (weaponHandoff != WeaponHandoff.OpeningFourth || scene.name != ChapterPrefixes[3])
                weaponHandoff = WeaponHandoff.None;
        }
        boundLanguageButtons.Clear();
        boundVolumeButtons.Clear();
        boundExitButtons.Clear();
        volumeLabel = null;
        pages = null;
        practice = null;
        preparedPages.Clear();
        exitConfirmationOverlay = null;
        quitPending = false;
        GameAudioSettings.Apply();
        StartCoroutine(ApplyScenePresentationAfterLayout(scene));
        if (!skipMeshPreparation && (scene.name == "點選介面" || scene.name.Contains("選擇章節")))
            StartCoroutine(PrepareSharedBodies(scene));
        else
        {
            preparingMesh = null;
            preparedMeshes.Clear();
        }
    }

    internal static void OpenMenu(MenuVistaPages menu)
    {
        if (!TryGetMenuPage(menu.gameObject.scene.name, out var entry)) return;
        if (!instance) CreateRuntimeController();
        instance.pages = menu;
        instance.practice = menu.GetComponent<VillageTutorial>();
        instance.practice.SetChapterAccess(instance.chaptersUnlocked);
        instance.DisplayPage(entry);
    }

    internal static void UnlockChapters(VillageTutorial source)
    {
        if (!instance || instance.practice != source) return;
        instance.chaptersUnlocked = true;
        source.SetChapterAccess(true);
        ShowPage(MenuPage.Chapters);
    }

    private void ReleasePreparedMeshes()
    {
        skipMeshPreparation = true;
        bool hadPreparedMeshes = preparingMesh != null || preparedMeshes.Count != 0;
        preparingMesh = null;
        preparedMeshes.Clear();
        // A Single chapter load already releases unused assets at its handoff.
        if (hadPreparedMeshes && !enteringChapter) Resources.UnloadUnusedAssets();
    }

    private IEnumerator PrepareSharedBodies(Scene menu)
    {
        // Let the menu accept input first. Only one low-priority mesh may be
        // in flight if a player chooses immediately or moves to another screen.
        yield return new WaitForSecondsRealtime(.55f);
        while (!HeadsetConnected && !skipMeshPreparation && !enteringChapter && menu.IsValid() && menu.isLoaded && SceneManager.GetActiveScene() == menu
            && preparedMeshes.Count < SharedBodies.Length)
        {
            if (preparingMesh == null)
            {
                string path = "ChapterEntryMeshes/" + SharedBodies[preparedMeshes.Count];
                preparingMesh = Resources.LoadAsync<ChapterEntryMesh>(path);
                preparingMesh.priority = -10;
            }
            yield return preparingMesh;
            if (skipMeshPreparation || enteringChapter || !menu.IsValid() || !menu.isLoaded || SceneManager.GetActiveScene() != menu) yield break;
            preparedMeshes.Add(preparingMesh.asset as ChapterEntryMesh);
            preparingMesh = null;
            yield return null;
        }
    }

    private IEnumerator ApplyScenePresentationAfterLayout(Scene scene)
    {
        yield return null;
        // A quick menu-to-chapter transition can unload this scene during the
        // layout wait. Do not inspect its name or apply its layout to the next scene.
        if (!scene.IsValid() || !scene.isLoaded || SceneManager.GetActiveScene() != scene)
            yield break;
        // Some older scene debug components set AudioListener.volume in Start().
        // Reapply the saved master volume after all scene Start methods have run.
        GameAudioSettings.Apply();
        if (enteringChapter || pages || !TryGetMenuPage(scene.name, out var page)) yield break;
        DisplayPage(page);
    }

    private static bool TryGetMenuPage(string sceneName, out MenuPage page)
    {
        switch (sceneName)
        {
            case "點選介面": page = MenuPage.Home; return true;
            case "選擇章節ˊ": page = MenuPage.Chapters; return true;
            case "設定內容": page = MenuPage.Settings; return true;
            case "字幕選單": page = MenuPage.Language; return true;
            default: page = default; return false;
        }
    }

    public static void ShowPage(MenuPage page)
    {
        if (instance && instance.pages)
        {
            if (instance.enteringChapter || instance.quitPending || instance.practice.Active) return;
            if (page != MenuPage.Chapters) instance.weaponHandoff = WeaponHandoff.None;
            instance.DisplayPage(page);
            return;
        }
        // Older standalone scenes can still enter the four public menu scenes.
        SceneManager.LoadScene(page switch
        {
            MenuPage.Chapters => "選擇章節ˊ",
            MenuPage.Settings => "設定內容",
            MenuPage.Language => "字幕選單",
            _ => "點選介面"
        });
    }

    private void DisplayPage(MenuPage page)
    {
        if (page == MenuPage.Chapters && !chaptersUnlocked) page = MenuPage.Home;
        if (pages)
        {
            pages.Show(page);
            if (!preparedPages.Add(page))
            {
                if (page == MenuPage.Settings) UpdateVolumeLabel();
                return;
            }
        }
        Canvas.ForceUpdateCanvases();
        EnlargeBrownMenuPanels();
        if (page == MenuPage.Home)
        {
            CenterMainMenuCanvas();
            BindMainMenuExitButton();
        }
        else if (page == MenuPage.Language)
        {
            BindLanguageButtons();
        }
        else if (page == MenuPage.Settings)
        {
            BindVolumeControls();
        }
        else if (page == MenuPage.Chapters)
        {
            ArrangeChapterSelection();
        }
    }

    private void CenterMainMenuCanvas()
    {
        TextMeshProUGUI title = FindTextStartingWith("霧社事件");
        if (title == null)
        {
            return;
        }

        ConfigureMainMenuTitle(title);
        Canvas canvas = title.GetComponentInParent<Canvas>();
        CenterCanvasVertically(canvas);
    }

    public static void EnterChapter(int chapterIndex)
    {
        if (!instance || instance.enteringChapter || !instance.chaptersUnlocked ||
            (instance.practice && instance.practice.Active)) return;
        string sceneName = chapterIndex == 0 ? "第一章新版警察" : ChapterPrefixes[chapterIndex];
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("無法載入章節：" + sceneName);
            return;
        }
        // In presentation mode Chapter2Controller starts the same service after load.
        if (chapterIndex == 1 && !instance.presentationMode) Chapter2LocalDialogue.PreloadForest();
        instance.enteringChapter = true;
        instance.weaponHandoff = chapterIndex == 3 && instance.weaponHandoff == WeaponHandoff.InChapterMenu
            ? WeaponHandoff.OpeningFourth : WeaponHandoff.None;
        instance.StartCoroutine(instance.OpenChapter(sceneName, chapterIndex));
    }

    private IEnumerator OpenChapter(string sceneName, int chapterIndex)
    {
        TextMeshProUGUI title = FindTextStartingWith("霧社事件");
        Canvas canvas = pages ? pages.GetComponentInParent<Canvas>() : title ? title.GetComponentInParent<Canvas>() : null;
        RectTransform content = pages ? pages.Current : canvas ? (RectTransform)canvas.transform : null;
        var hidden = new List<GameObject>();
        if (content)
        {
            foreach (Transform child in content)
            {
                if (!child.gameObject.activeSelf) continue;
                hidden.Add(child.gameObject);
                child.gameObject.SetActive(false);
            }
        }
        Camera view = canvas && canvas.worldCamera ? canvas.worldCamera : Camera.main;
        bool stereo = view && (HeadsetConnected || view.stereoEnabled || XRSettings.isDeviceActive);
        if (presentationMode) Debug.Log($"[WusheLoad] {sceneName} briefing, stereo={stereo}");
        var pointers = stereo ? view.GetComponentInParent<MenuPointerVisuals>() : null;
        if (pointers) pointers.HideForLoading();
        GameObject loading = ShowChapterLoading(content, view, title, chapterIndex, stereo);
        // Finish the first stereo frame (including all TMP atlases) before
        // capturing the village for the compositor.
        yield return null;
        // The live stereo camera and world-space text work without extra OpenXR layers.
        var surround = stereo && loading && !presentationMode
            ? MenuLoadingSurround.Begin(transform, view, loading.transform, sceneName) : null;
        var previousPriority = Application.backgroundLoadingPriority;
        bool chapterLoaded = false;
        try
        {
            if (surround) yield return surround.Capture(view);
            else if (stereo) yield return null;
            Application.backgroundLoadingPriority = stereo
                ? UnityEngine.ThreadPriority.Normal : UnityEngine.ThreadPriority.High;
            if (presentationMode) Debug.Log($"[WusheLoad] {sceneName} loading scene");
            AsyncOperation opening = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (opening == null)
            {
                Debug.LogError("無法載入章節：" + sceneName);
                yield break;
            }
            opening.priority = 10;
            yield return opening;
            chapterLoaded = true;
            if (presentationMode) Debug.Log($"[WusheLoad] {sceneName} scene activated");
        }
        finally
        {
            Application.backgroundLoadingPriority = previousPriority;
            if (!chapterLoaded && surround) Destroy(surround.gameObject);
            enteringChapter = false;
            // On success the source scene has already destroyed these objects.
            if (loading) Destroy(loading);
            if (pointers) pointers.RestoreAfterLoading();
            foreach (var child in hidden) if (child) child.SetActive(true);
        }
    }

    private static GameObject ShowChapterLoading(RectTransform page, Camera view, TextMeshProUGUI title, int chapterIndex, bool stereo)
    {
        var root = new GameObject("Chapter Loading Text", typeof(RectTransform));
        root.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)root.transform;
        var menuCanvas = page ? page.GetComponentInParent<Canvas>() : null;
        if (menuCanvas && (!stereo || (menuCanvas.rootCanvas.renderMode == RenderMode.WorldSpace && !page.IsChildOf(view.transform))))
        {
            // Keep the briefing at the menu location while the same camera renders the village.
            root.layer = page.gameObject.layer;
            rect.SetParent(page, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (stereo)
            {
                // Inherit the chapter panel's pose, scale and eye camera. Only
                // the briefing needs to render over nearby village geometry.
                var overlay = root.AddComponent<Canvas>();
                overlay.overrideSorting = true;
                overlay.sortingOrder = 1000;
            }
        }
        else
        {
            var canvas = root.AddComponent<Canvas>();
            canvas.sortingOrder = 1000;
            if (stereo)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = view;
                rect.sizeDelta = new Vector2(160f, 90f);
                rect.localScale = Vector3.one * .017f;
                rect.SetPositionAndRotation(view.transform.position + view.transform.forward * 2.5f, view.transform.rotation);
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(160f, 90f);
                scaler.matchWidthOrHeight = .5f;
            }
        }
        CreateChapterBriefing(rect, title, chapterIndex);
        Canvas.ForceUpdateCanvases();
        if (stereo)
        {
            // TMP creates submeshes for fallback Chinese glyphs during layout.
            // They bypass GraphicRegistry, so include them explicitly with the
            // backing and main font in the same render queue before the first eye frame.
            foreach (var graphic in root.GetComponentsInChildren<Graphic>())
                if (!graphic.TryGetComponent<GameDialogueOverlayGraphic>(out _))
                    graphic.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        }
        return root;
    }

    private static void CreateChapterBriefing(RectTransform panel, TextMeshProUGUI fontTemplate, int chapterIndex)
    {
        // Keep the menu's world-space size and typeface. The village remains visible around the panel.
        var backing = panel.gameObject.AddComponent<Image>();
        backing.raycastTarget = false;
        backing.color = new Color(.055f, .105f, .095f, .91f);
        Color ink = new Color(1f, .97f, .91f);
        Color accent = new Color(1f, .88f, .65f);
        var chapter = Chapters[chapterIndex];
        var heading = CreateDialogText("Chapter", panel, fontTemplate, chapter.title.Replace("\n", "　"),
            Vector2.zero, Vector2.zero, 10.2f, accent);
        var duration = CreateDialogText("Estimated Duration", panel, fontTemplate, "預估遊玩時間　" + chapter.duration,
            Vector2.zero, Vector2.zero, 6.4f, ink);
        var description = CreateDialogText("Description", panel, fontTemplate, chapter.description,
            Vector2.zero, Vector2.zero, 7.2f, ink);
        var status = CreateDialogText("Status", panel, fontTemplate, "載入中…",
            Vector2.zero, Vector2.zero, 8f, accent);
        description.alignment = TextAlignmentOptions.Midline;
        description.lineSpacing = 8f;
        SetTextArea(heading, .04f, .76f, .96f, .95f);
        SetTextArea(duration, .05f, .65f, .95f, .76f);
        SetTextArea(description, .065f, .22f, .935f, .62f);
        SetTextArea(status, .1f, .04f, .9f, .20f);
    }

    private static void SetTextArea(TextMeshProUGUI text, float left, float bottom, float right, float top)
    {
        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void EnlargeBrownMenuPanels()
    {
        Image[] images = PageComponents<Image>();

        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image == null
                || image.gameObject.name != "Panel"
                || !IsBrownMenuPanel(image.color))
            {
                continue;
            }

            RectTransform panelRect = image.rectTransform;
            bool stretchesHorizontally = Mathf.Approximately(
                panelRect.anchorMax.x - panelRect.anchorMin.x,
                1f);
            bool stretchesVertically = Mathf.Approximately(
                panelRect.anchorMax.y - panelRect.anchorMin.y,
                1f);

            if (stretchesHorizontally && stretchesVertically)
            {
                panelRect.anchoredPosition = Vector2.zero;
                panelRect.offsetMin = new Vector2(-8f, -6f);
                panelRect.offsetMax = new Vector2(8f, 6f);
            }
            else
            {
                panelRect.sizeDelta = new Vector2(
                    panelRect.sizeDelta.x + 16f,
                    panelRect.sizeDelta.y + 12f);
            }
        }
    }

    private static bool IsBrownMenuPanel(Color color)
    {
        return color.r >= 0.60f
            && color.r <= 0.76f
            && color.g >= 0.45f
            && color.g <= 0.62f
            && color.b <= 0.18f;
    }

    private static void ConfigureMainMenuTitle(TextMeshProUGUI title)
    {
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.anchoredPosition = new Vector2(0f, 35f);
        titleRect.sizeDelta = new Vector2(108f, 24f);
        titleRect.localScale = Vector3.one;

        title.alignment = TextAlignmentOptions.Center;
        title.enableAutoSizing = true;
        title.fontSizeMin = 15f;
        title.fontSizeMax = 24f;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.margin = new Vector4(3f, 1f, 3f, 1f);
        title.raycastTarget = false;
    }

    private void BindMainMenuExitButton()
    {
        Button[] buttons = PageComponents<Button>();

        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            TextMeshProUGUI label = button != null
                ? button.GetComponentInChildren<TextMeshProUGUI>(true)
                : null;
            if (label == null || Compact(label.text) != "退出")
            {
                continue;
            }

            Canvas canvas = button.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                continue;
            }

            EnsureExitConfirmationDialog(
                canvas,
                label,
                button.targetGraphic as Image);

            if (boundExitButtons.Add(button.GetInstanceID()))
            {
                button.onClick.AddListener(ShowExitConfirmation);
            }
        }
    }

    private void EnsureExitConfirmationDialog(
        Canvas canvas,
        TextMeshProUGUI fontTemplate,
        Image buttonImageTemplate)
    {
        if (exitConfirmationOverlay != null || canvas == null || fontTemplate == null)
        {
            return;
        }

        exitConfirmationOverlay = new GameObject(
            "Exit Confirmation Overlay",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(CanvasGroup),
            typeof(Image));
        exitConfirmationOverlay.layer = canvas.gameObject.layer;

        RectTransform overlayRect = exitConfirmationOverlay.GetComponent<RectTransform>();
        overlayRect.SetParent(pages ? pages.Current : canvas.transform, false);
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.pivot = new Vector2(0.5f, 0.5f);
        overlayRect.anchoredPosition = Vector2.zero;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        overlayRect.localScale = Vector3.one;

        Image overlayImage = exitConfirmationOverlay.GetComponent<Image>();
        overlayImage.color = pages ? Color.clear : new Color(0.035f, 0.025f, 0.018f, 0.76f);
        overlayImage.raycastTarget = true;

        CanvasGroup overlayGroup = exitConfirmationOverlay.GetComponent<CanvasGroup>();
        overlayGroup.interactable = true;
        overlayGroup.blocksRaycasts = true;

        GameObject panelObject = new GameObject(
            "Exit Confirmation Panel",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Outline));
        panelObject.layer = canvas.gameObject.layer;
        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.SetParent(overlayRect, false);
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(88f, 32f);
        panelRect.localScale = Vector3.one;

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.color = new Color(0.25f, 0.17f, 0.105f, 0.98f);
        panelImage.raycastTarget = true;

        Outline panelOutline = panelObject.GetComponent<Outline>();
        panelOutline.effectColor = new Color(0.78f, 0.60f, 0.24f, 0.92f);
        panelOutline.effectDistance = new Vector2(0.55f, -0.55f);
        panelOutline.useGraphicAlpha = true;

        Image accent = CreateDialogImage(
            "Top Accent",
            panelRect,
            new Color(0.58f, 0.22f, 0.14f, 1f));
        RectTransform accentRect = accent.rectTransform;
        accentRect.anchorMin = new Vector2(0f, 1f);
        accentRect.anchorMax = new Vector2(1f, 1f);
        accentRect.pivot = new Vector2(0.5f, 1f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(-1.2f, 1.25f);

        CreateDialogText(
            "Question",
            panelRect,
            fontTemplate,
            "確定要退出遊戲嗎？",
            new Vector2(0f, 5.5f),
            new Vector2(88f, 9f),
            5.4f,
            new Color(0.98f, 0.93f, 0.79f, 1f));

        Image divider = CreateDialogImage(
            "Divider",
            panelRect,
            new Color(0.78f, 0.60f, 0.24f, 0.52f));
        RectTransform dividerRect = divider.rectTransform;
        dividerRect.anchorMin = new Vector2(0.5f, 0.5f);
        dividerRect.anchorMax = new Vector2(0.5f, 0.5f);
        dividerRect.pivot = new Vector2(0.5f, 0.5f);
        dividerRect.anchoredPosition = new Vector2(0f, 0.2f);
        dividerRect.sizeDelta = new Vector2(74f, 0.45f);

        CreateExitDialogButton(
            "Confirm Exit",
            panelRect,
            fontTemplate,
            buttonImageTemplate,
            "確定",
            new Vector2(-18f, -8.2f),
            new Color(0.48f, 0.18f, 0.13f, 1f),
            ConfirmExit);

        CreateExitDialogButton(
            "Cancel Exit",
            panelRect,
            fontTemplate,
            buttonImageTemplate,
            "取消",
            new Vector2(18f, -8.2f),
            new Color(0.32f, 0.25f, 0.16f, 1f),
            HideExitConfirmation);

        exitConfirmationOverlay.transform.SetAsLastSibling();
        exitConfirmationOverlay.SetActive(false);
    }

    private static Image CreateDialogImage(
        string objectName,
        Transform parent,
        Color color)
    {
        GameObject imageObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        imageObject.layer = parent.gameObject.layer;
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localScale = Vector3.one;

        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI CreateDialogText(
        string objectName,
        Transform parent,
        TextMeshProUGUI fontTemplate,
        string value,
        Vector2 position,
        Vector2 size,
        float maximumFontSize,
        Color color)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = parent.gameObject.layer;
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (fontTemplate) text.font = fontTemplate.font;
        text.text = value;
        text.color = color;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = Mathf.Max(2f, maximumFontSize * 0.72f);
        text.fontSizeMax = maximumFontSize;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private static Button CreateExitDialogButton(
        string objectName,
        Transform parent,
        TextMeshProUGUI fontTemplate,
        Image imageTemplate,
        string label,
        Vector2 position,
        Color normalColor,
        UnityAction action)
    {
        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(Outline));
        buttonObject.layer = parent.gameObject.layer;
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(30f, 7.8f);
        rect.localScale = Vector3.one;

        Image image = buttonObject.GetComponent<Image>();
        image.color = normalColor;
        image.raycastTarget = true;
        if (imageTemplate != null && imageTemplate.sprite != null)
        {
            image.sprite = imageTemplate.sprite;
            image.type = Image.Type.Sliced;
        }

        Outline outline = buttonObject.GetComponent<Outline>();
        outline.effectColor = new Color(0.82f, 0.66f, 0.35f, 0.85f);
        outline.effectDistance = new Vector2(0.35f, -0.35f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = normalColor;
        colors.highlightedColor = Color.Lerp(normalColor, Color.white, 0.16f);
        colors.pressedColor = Color.Lerp(normalColor, Color.black, 0.28f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(normalColor.r, normalColor.g, normalColor.b, 0.45f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        CreateDialogText(
            "Label",
            rect,
            fontTemplate,
            label,
            Vector2.zero,
            new Vector2(27f, 6.4f),
            4.8f,
            new Color(1f, 0.95f, 0.82f, 1f));

        UIButtonSound.RegisterButton(button);
        button.onClick.AddListener(action);
        return button;
    }

    private void ShowExitConfirmation()
    {
        if (exitConfirmationOverlay == null || quitPending)
        {
            return;
        }

        if (pages) pages.Current.Find("Panel").gameObject.SetActive(false);
        exitConfirmationOverlay.SetActive(true);
        exitConfirmationOverlay.transform.SetAsLastSibling();
    }

    private void HideExitConfirmation()
    {
        if (exitConfirmationOverlay != null && !quitPending)
        {
            exitConfirmationOverlay.SetActive(false);
            if (pages) pages.Current.Find("Panel").gameObject.SetActive(true);
        }
    }

    private void ConfirmExit()
    {
        if (!quitPending)
        {
            quitPending = true;
            StartCoroutine(QuitAfterClickSound());
        }
    }

    private IEnumerator QuitAfterClickSound()
    {
        yield return new WaitForSecondsRealtime(0.16f);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void BindLanguageButtons()
    {
        var vrMenu = FindFirstObjectByType<SettingsMenuVR>();
        Button[] buttons = PageComponents<Button>();
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if(label!=null&&(Compact(label.text)=="日文"||Compact(label.text)=="無字幕"))
            {
                button.gameObject.SetActive(false);
                continue;
            }
            if (label == null || !TryGetLanguage(label.text, out GameSubtitleLanguage language))
            {
                continue;
            }

            var rect=button.transform as RectTransform;
            if(rect)
            {
                rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                rect.anchoredPosition=new Vector2(0,language==GameSubtitleLanguage.Chinese?11:-11);
            }
            int instanceId = button.GetInstanceID();
            if (!boundLanguageButtons.Add(instanceId))
            {
                continue;
            }

            GameSubtitleLanguage capturedLanguage = language;
            button.onClick.AddListener(() => SelectLanguage(capturedLanguage));
            if (vrMenu) vrMenu.BindLanguageButton(language, button, label);
        }
        foreach(var label in PageComponents<TextMeshProUGUI>())
        {
            if(label.name=="VoiceLanguageHint")label.gameObject.SetActive(false);
            else if(Compact(label.text)=="配音語言（字幕固定中文）")label.text="語言";
        }
    }

    private static bool TryGetLanguage(string label, out GameSubtitleLanguage language)
    {
        string compact = Compact(label);
        if (compact == "中文")
        {
            language = GameSubtitleLanguage.Chinese;
            return true;
        }

        if (compact == "日文")
        {
            language = GameSubtitleLanguage.Japanese;
            return true;
        }

        if (compact == "賽德克語")
        {
            language = GameSubtitleLanguage.Seediq;
            return true;
        }

        if (compact == "無字幕")
        {
            language = GameSubtitleLanguage.None;
            return true;
        }

        language = GameSubtitleLanguage.Chinese;
        return false;
    }

    private void BindVolumeControls()
    {
        ConfigureSettingsOptionFrames();
        volumeLabel = FindTextStartingWith("音量");
        ConfigureVolumeLayout();
        EnsureVolumePreviewAudio();

        Button[] buttons = PageComponents<Button>();
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label == null)
            {
                continue;
            }

            string compact = Compact(label.text);
            if (compact != "+" && compact != "-")
            {
                continue;
            }

            int instanceId = button.GetInstanceID();
            if (!boundVolumeButtons.Add(instanceId))
            {
                continue;
            }

            if (compact == "+")
            {
                ConfigureVolumeStepButton(button, 1f);
                button.onClick.AddListener(IncreaseVolume);
            }
            else
            {
                ConfigureVolumeStepButton(button, -1f);
                button.onClick.AddListener(DecreaseVolume);
            }
        }

        UpdateVolumeLabel();
    }

    private static void ConfigureSettingsOptionFrames()
    {
        Button[] buttons = PageComponents<Button>();

        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label == null)
            {
                continue;
            }

            string compact = Compact(label.text);
            bool isMainSettingsOption = compact == "語言" || compact == "配音語言"
                || compact == "返回"
                || compact.StartsWith("音量", System.StringComparison.Ordinal);
            if (!isMainSettingsOption)
            {
                continue;
            }

            RectTransform buttonRect = button.transform as RectTransform;
            if (buttonRect != null)
            {
                buttonRect.sizeDelta = new Vector2(
                    Mathf.Max(200f, buttonRect.sizeDelta.x),
                    Mathf.Max(38f, buttonRect.sizeDelta.y));
            }

            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.anchoredPosition = Vector2.zero;
            labelRect.offsetMin = new Vector2(12f, 4f);
            labelRect.offsetMax = new Vector2(-12f, -4f);

            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12f;
            label.fontSizeMax = 21f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }

    private void IncreaseVolume()
    {
        GameAudioSettings.Increase();
        UpdateVolumeLabel();
        PlayVolumePreview();
    }

    private void DecreaseVolume()
    {
        GameAudioSettings.Decrease();
        UpdateVolumeLabel();
        PlayVolumePreview();
    }

    private void UpdateVolumeLabel()
    {
        if (volumeLabel != null)
        {
            volumeLabel.text = "音量 " + GameAudioSettings.Level + " / 10";
        }
    }

    private void ConfigureVolumeLayout()
    {
        if (volumeLabel == null)
        {
            return;
        }

        RectTransform rowRect = volumeLabel.GetComponentInParent<Button>()?.transform as RectTransform;
        if (rowRect != null)
        {
            rowRect.sizeDelta = new Vector2(
                Mathf.Max(200f, rowRect.sizeDelta.x),
                Mathf.Max(38f, rowRect.sizeDelta.y));
        }

        RectTransform labelRect = volumeLabel.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.anchoredPosition = Vector2.zero;
        labelRect.offsetMin = new Vector2(27f, 1f);
        labelRect.offsetMax = new Vector2(-27f, -1f);

        volumeLabel.alignment = TextAlignmentOptions.Center;
        volumeLabel.enableAutoSizing = true;
        volumeLabel.fontSizeMin = 13f;
        volumeLabel.fontSizeMax = 21f;
        volumeLabel.textWrappingMode = TextWrappingModes.NoWrap;
        volumeLabel.raycastTarget = false;
    }

    private static void ConfigureVolumeStepButton(Button button, float direction)
    {
        RectTransform buttonRect = button.transform as RectTransform;
        if (buttonRect == null)
        {
            return;
        }

        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(78f * direction, 0f);
        buttonRect.sizeDelta = new Vector2(14f, 14f);

        TextMeshProUGUI symbol = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (symbol != null)
        {
            RectTransform symbolRect = symbol.rectTransform;
            symbolRect.anchorMin = Vector2.zero;
            symbolRect.anchorMax = Vector2.one;
            symbolRect.pivot = new Vector2(0.5f, 0.5f);
            symbolRect.anchoredPosition = Vector2.zero;
            symbolRect.offsetMin = Vector2.zero;
            symbolRect.offsetMax = Vector2.zero;

            symbol.alignment = TextAlignmentOptions.Center;
            symbol.enableAutoSizing = true;
            symbol.fontSizeMin = 8f;
            symbol.fontSizeMax = 14f;
            symbol.textWrappingMode = TextWrappingModes.NoWrap;
            symbol.raycastTarget = false;
        }
    }

    private void EnsureVolumePreviewAudio()
    {
        if (volumePreviewClip == null)
        {
            volumePreviewClip = Resources.Load<AudioClip>("VolumePreview");
        }

        if (volumePreviewSource == null)
        {
            volumePreviewSource = gameObject.GetComponent<AudioSource>();
            if (volumePreviewSource == null)
            {
                volumePreviewSource = gameObject.AddComponent<AudioSource>();
            }

            volumePreviewSource.playOnAwake = false;
            volumePreviewSource.loop = false;
            volumePreviewSource.spatialBlend = 0f;
            volumePreviewSource.ignoreListenerPause = true;
        }
    }

    private void PlayVolumePreview()
    {
        EnsureVolumePreviewAudio();
        if (volumePreviewSource == null || volumePreviewClip == null)
        {
            return;
        }

        volumePreviewSource.Stop();
        volumePreviewSource.clip = volumePreviewClip;
        volumePreviewSource.volume = 1f;
        volumePreviewSource.Play();
    }

    private void SelectLanguage(GameSubtitleLanguage language)
    {
        GameLanguageSettings.SetLanguage(language);
        ShowPage(MenuPage.Settings);
    }

    public static void ArrangeChapterSelection(RectTransform page = null)
    {
        if (!page && instance && instance.pages) page = instance.pages.ChapterPanel;
        TextMeshProUGUI[] allTexts = page ? page.GetComponentsInChildren<TextMeshProUGUI>(true) : PageComponents<TextMeshProUGUI>();
        TextMeshProUGUI[] chapterLabels = new TextMeshProUGUI[ChapterPrefixes.Length];

        for (int i = 0; i < allTexts.Length; i++)
        {
            string compact = Compact(allTexts[i].text);
            for (int chapterIndex = 0; chapterIndex < ChapterPrefixes.Length; chapterIndex++)
            {
                if (compact.StartsWith(ChapterPrefixes[chapterIndex]))
                {
                    chapterLabels[chapterIndex] = allTexts[i];
                    break;
                }
            }
        }

        if (chapterLabels[0] == null)
        {
            return;
        }

        Canvas canvas = chapterLabels[0].GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            return;
        }

        RectTransform canvasRect = page ? page : (RectTransform)canvas.transform;
        if (canvasRect == null)
        {
            return;
        }

        canvasRect.sizeDelta = new Vector2(
            Mathf.Max(150f, canvasRect.sizeDelta.x),
            Mathf.Max(112f, canvasRect.sizeDelta.y));
        EnlargeChapterSelectionPanel(canvasRect);

        Button[] allButtons = canvasRect.GetComponentsInChildren<Button>(true);
        Button[] chapterButtons = new Button[ChapterPrefixes.Length];
        HashSet<Button> usedButtons = new HashSet<Button>();

        for (int i = 0; i < chapterLabels.Length; i++)
        {
            if (chapterLabels[i] == null)
            {
                continue;
            }

            Button parentButton = chapterLabels[i].GetComponentInParent<Button>();
            if (parentButton != null && parentButton.GetComponentInParent<Canvas>() == canvas)
            {
                chapterButtons[i] = parentButton;
                usedButtons.Add(parentButton);
            }
        }

        for (int i = 0; i < chapterLabels.Length; i++)
        {
            if (chapterLabels[i] == null || chapterButtons[i] != null)
            {
                continue;
            }

            float closestDistance = float.MaxValue;
            Button closestButton = null;
            for (int buttonIndex = 0; buttonIndex < allButtons.Length; buttonIndex++)
            {
                Button candidate = allButtons[buttonIndex];
                if (usedButtons.Contains(candidate))
                {
                    continue;
                }

                float distance = (candidate.transform.position - chapterLabels[i].transform.position).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestButton = candidate;
                }
            }

            if (closestButton != null)
            {
                chapterButtons[i] = closestButton;
                usedButtons.Add(closestButton);
            }
        }

        for (int i = 0; i < chapterButtons.Length; i++)
        {
            Button button = chapterButtons[i];
            TextMeshProUGUI label = chapterLabels[i];
            if (button == null || label == null)
            {
                continue;
            }

            RectTransform buttonRect = button.transform as RectTransform;
            RectTransform labelRect = label.rectTransform;

            buttonRect.SetParent(canvasRect, false);
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.pivot = new Vector2(0.5f, 0.5f);
            buttonRect.localScale = Vector3.one;
            buttonRect.sizeDelta = new Vector2(48f, 31.5f);
            buttonRect.anchoredPosition = ChapterPositions[i];
            buttonRect.SetSiblingIndex(canvasRect.childCount - 1);

            labelRect.SetParent(buttonRect, false);
            var chapter = Chapters[i];
            labelRect.anchorMin = new Vector2(0f, .60f);
            labelRect.anchorMax = Vector2.one;
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.localScale = Vector3.one;
            labelRect.offsetMin = new Vector2(2.5f, 0f);
            labelRect.offsetMax = new Vector2(-2.5f, -1.2f);

            label.text = ChapterPrefixes[i];
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = false;
            label.fontSize = 7.4f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.margin = Vector4.zero;
            label.raycastTarget = false;

            ConfigureChapterSubtitle(buttonRect, label, chapter.title, chapter.duration);
        }

        CenterCanvasVertically(canvas, true);
        ConfigureChapterBackButton(canvasRect, chapterLabels[0]);
        if (Application.isPlaying && canvas.worldCamera)
        {
            var view = canvas.worldCamera;
            var corners = new Vector3[4];
            canvasRect.GetWorldCorners(corners);
            float distance = 0f;
            foreach (var corner in corners) distance = Mathf.Max(distance, Vector3.Distance(view.transform.position, corner));
            MenuPointerVisuals.Attach(view.GetComponentInParent<XROrigin>(), canvas, distance + 1f);
        }
        Canvas.ForceUpdateCanvases();
    }

    private static void ConfigureChapterBackButton(RectTransform canvas, TextMeshProUGUI reference)
    {
        Image panel=null;
        foreach(var candidate in canvas.GetComponentsInChildren<Image>(true))
            if(candidate.name=="Panel"&&IsBrownMenuPanel(candidate.color)){panel=candidate;break;}
        Transform existing=null;
        foreach(var candidate in canvas.GetComponentsInChildren<Button>(true))
            if(candidate.name=="Chapter Selection Back"){existing=candidate.transform;break;}
        GameObject go=existing?existing.gameObject:new GameObject("Chapter Selection Back",typeof(RectTransform),typeof(Image),typeof(Button));
        go.layer=canvas.gameObject.layer;
        RectTransform rect=go.GetComponent<RectTransform>();
        // Anchor to the visible panel, whose edges extend beyond the canvas.
        // Sharing its sliced corner keeps the tab flush as the panel resizes.
        rect.SetParent(panel?panel.transform:canvas.transform,false);
        rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);
        rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(36,14);rect.localScale=Vector3.one;
        rect.SetAsLastSibling();
        Image image=go.GetComponent<Image>();image.color=new Color(.95f,.91f,.80f,1);
        image.sprite=panel?panel.sprite:null;image.type=Image.Type.Sliced;
        if(panel)image.pixelsPerUnitMultiplier=panel.pixelsPerUnitMultiplier;
        Button button=go.GetComponent<Button>();button.targetGraphic=image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color32(255, 159, 53, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(.85f,.76f,.57f);
        colors.fadeDuration = .1f;
        button.colors = colors;
        var label=go.GetComponentInChildren<TextMeshProUGUI>();
        if(!label)
        {
            var textObject=new GameObject("返回",typeof(RectTransform),typeof(TextMeshProUGUI));
            textObject.layer=go.layer;textObject.transform.SetParent(rect,false);label=textObject.GetComponent<TextMeshProUGUI>();
        }
        label.font=reference.font;label.fontSize=7f;label.fontStyle=FontStyles.Bold;
        label.text="返回";label.color=new Color(.30f,.10f,.06f);label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;
        label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(()=>
        {
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            ShowPage(MenuPage.Home);
        });
        UIButtonSound.RegisterButton(button);
    }

    private static void EnlargeChapterSelectionPanel(RectTransform canvas)
    {
        Image[] images = canvas.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image image = images[i];
            if (image == null
                || image.gameObject.name != "Panel"
                || !IsBrownMenuPanel(image.color))
            {
                continue;
            }

            RectTransform panelRect = image.rectTransform;
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.offsetMin = new Vector2(-12f, -9f);
            panelRect.offsetMax = new Vector2(12f, 9f);
            return;
        }
    }

    private static void ConfigureChapterSubtitle(
        RectTransform buttonRect,
        TextMeshProUGUI heading,
        string fullTitle,
        string duration)
    {
        Transform existing = buttonRect.Find("Chapter Subtitle");
        TextMeshProUGUI subtitle = existing != null
            ? existing.GetComponent<TextMeshProUGUI>()
            : null;

        if (subtitle == null)
        {
            GameObject subtitleObject = new GameObject(
                "Chapter Subtitle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            subtitleObject.layer = buttonRect.gameObject.layer;
            RectTransform subtitleRect = subtitleObject.GetComponent<RectTransform>();
            subtitleRect.SetParent(buttonRect, false);
            subtitle = subtitleObject.GetComponent<TextMeshProUGUI>();
        }

        int lineBreak = fullTitle.IndexOf('\n');
        subtitle.text = lineBreak >= 0 && lineBreak + 1 < fullTitle.Length
            ? fullTitle.Substring(lineBreak + 1)
            : fullTitle;
        subtitle.font = heading.font;
        subtitle.fontSharedMaterial = heading.fontSharedMaterial;
        subtitle.color = heading.color;
        subtitle.fontStyle = FontStyles.Bold;
        subtitle.alignment = TextAlignmentOptions.Center;
        subtitle.enableAutoSizing = true;
        subtitle.fontSizeMin = 4.6f;
        subtitle.fontSizeMax = 5.8f;
        subtitle.textWrappingMode = TextWrappingModes.NoWrap;
        subtitle.margin = Vector4.zero;
        subtitle.raycastTarget = false;

        RectTransform rect = subtitle.rectTransform;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;
        rect.SetAsLastSibling();
        SetTextArea(subtitle, .04f, .30f, .96f, .62f);

        var time = buttonRect.Find("Estimated Duration")?.GetComponent<TextMeshProUGUI>();
        if (!time)
            time = CreateDialogText("Estimated Duration", buttonRect, heading, duration,
                Vector2.zero, Vector2.zero, 5f, heading.color);
        time.text = duration;
        time.fontSharedMaterial = heading.fontSharedMaterial;
        time.fontStyle = FontStyles.Bold;
        SetTextArea(time, .04f, .045f, .96f, .30f);
    }

    private static void CenterCanvasVertically(Canvas canvas, bool horizontal = false)
    {
        if (canvas == null || canvas.GetComponent<MenuVistaFraming>())
        {
            return;
        }

        RectTransform canvasRect = canvas.transform as RectTransform;
        if (canvasRect == null)
        {
            return;
        }

        if (canvas.renderMode == RenderMode.WorldSpace)
        {
            Camera camera = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
            if (camera == null)
            {
                return;
            }

            Vector3 screenPosition = camera.WorldToScreenPoint(canvasRect.position);
            if (screenPosition.z <= 0f)
            {
                return;
            }

            screenPosition.y = Screen.height * 0.5f;
            if (horizontal) screenPosition.x = Screen.width * 0.5f;
            canvasRect.position = camera.ScreenToWorldPoint(screenPosition);
        }
        else
        {
            Vector2 anchoredPosition = canvasRect.anchoredPosition;
            anchoredPosition.y = 0f;
            if (horizontal) anchoredPosition.x = 0f;
            canvasRect.anchoredPosition = anchoredPosition;
        }
    }

    private static T[] PageComponents<T>() where T : Component
    {
        if (instance && instance.pages && instance.pages.Current)
            return instance.pages.Current.GetComponentsInChildren<T>(true);
        return FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private static TextMeshProUGUI FindTextStartingWith(string prefix)
    {
        TextMeshProUGUI[] texts = PageComponents<TextMeshProUGUI>();
        for (int i = 0; i < texts.Length; i++)
        {
            if (Compact(texts[i].text).StartsWith(prefix))
            {
                return texts[i];
            }
        }

        return null;
    }

    private static string Compact(string value)
    {
        return string.IsNullOrEmpty(value)
            ? string.Empty
            : value.Replace(" ", string.Empty).Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
    }
}
