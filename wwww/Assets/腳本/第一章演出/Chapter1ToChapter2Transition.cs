using System;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// 第一章 → 第二章轉場器。
/// 不使用 Coroutine、不使用 MonoBehaviour.Update、不受 Time.timeScale 影響。
/// </summary>
public class Chapter1ToChapter2Transition : MonoBehaviour
{
    private static bool transitionStarted;
    private static GameObject transitionRoot;
    private static CanvasGroup fadeGroup;

    private const string ChapterMenu = "\u9078\u64c7\u7ae0\u7bc0\u02ca";

    private const int FadeMilliseconds = 1500;
    private const int HoldMilliseconds = 350;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTransition()
    {
        transitionStarted = false;
        transitionRoot = null;
        fadeGroup = null;
    }

    public static void BeginTransition()
    {
        if (transitionStarted)
        {
            UnityEngine.Debug.Log(
                "[Chapter1 Transition] 已在轉場中，忽略重複要求。");
            return;
        }

        if (!Application.isPlaying) return;
        transitionStarted = true;

        BuildFadeCanvas();

        UnityEngine.Debug.Log(
            "[Chapter1 Transition] Async 轉場啟動：開始淡黑。");

        RunTransitionAsync();
    }

    private static void BuildFadeCanvas()
    {
        transitionRoot =
            new GameObject(
                "Chapter1_To_Chapter2_Transition");

        UnityEngine.Object.DontDestroyOnLoad(
            transitionRoot);

        GameObject canvasObject =
            new GameObject(
                "TransitionCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CanvasGroup));

        canvasObject.transform.SetParent(
            transitionRoot.transform,
            false);

        Canvas canvas =
            canvasObject.GetComponent<Canvas>();

        canvas.renderMode =
            RenderMode.ScreenSpaceOverlay;

        canvas.sortingOrder =
            32767;

        fadeGroup =
            canvasObject.GetComponent<CanvasGroup>();

        fadeGroup.alpha = 0f;
        fadeGroup.interactable = false;
        fadeGroup.blocksRaycasts = true;

        GameObject blackObject =
            new GameObject(
                "Black",
                typeof(RectTransform),
                typeof(Image));

        blackObject.transform.SetParent(
            canvasObject.transform,
            false);

        RectTransform rect =
            blackObject.GetComponent<RectTransform>();

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image =
            blackObject.GetComponent<Image>();

        image.color = Color.black;
        image.raycastTarget = false;
        GameViewFade.Attach(image, canvas);
    }

    private static async void RunTransitionAsync()
    {
        try
        {
            GameObject activeTransition = transitionRoot;
            Stopwatch timer = Stopwatch.StartNew();
            bool halfwayLogged = false;

            while (timer.ElapsedMilliseconds
                   < FadeMilliseconds)
            {
                if (!Application.isPlaying || activeTransition == null) return;
                float progress =
                    Mathf.Clamp01(
                        timer.ElapsedMilliseconds
                        / (float)FadeMilliseconds);

                if (fadeGroup != null)
                {
                    fadeGroup.alpha = progress;
                }

                if (!halfwayLogged
                    && progress >= 0.5f)
                {
                    halfwayLogged = true;

                    UnityEngine.Debug.Log(
                        "[Chapter1 Transition] 淡黑進度 50%。");
                }

                // 不靠 Unity Coroutine / Update。
                await Task.Delay(16);
            }

            if (fadeGroup != null)
            {
                fadeGroup.alpha = 1f;
            }

            UnityEngine.Debug.Log(
                "[Chapter1 Transition] 淡黑完成。");

            await Task.Delay(HoldMilliseconds);

            if (!Application.isPlaying || activeTransition == null) return;
            FinishTransition();
        }
        catch (Exception ex)
        {
            transitionStarted = false;

            UnityEngine.Debug.LogException(ex);
        }
    }

    private static void FinishTransition()
    {
        SceneManager.sceneLoaded += OnMenuLoaded;
        try { SceneManager.LoadScene(ChapterMenu, LoadSceneMode.Single); }
        catch { OnMenuLoaded(default, LoadSceneMode.Single); throw; }
    }

    private static void OnMenuLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnMenuLoaded;
        if (transitionRoot) Destroy(transitionRoot);
        ResetTransition();
    }
}
