using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class Chapter1DialogueUI : MonoBehaviour
{
    public CanvasGroup canvasGroup;
    public TextMeshProUGUI speakerText;
    public TextMeshProUGUI bodyText;

    private Coroutine hideRoutine;
    private Text chapterSpeaker, chapterBody;
    private RectTransform danceCaptionPanel;
    private Text danceCaptionBody;

    public static Chapter1DialogueUI Create(Canvas canvas, Font font)
    {
        var panel = Chapter3Presentation.CreateSubtitlePanel(canvas.transform, font, out Text speaker, out Text body);
        panel.GetComponent<Image>().raycastTarget = false;
        panel.gameObject.AddComponent<CanvasGroup>();
        var ui = panel.gameObject.AddComponent<Chapter1DialogueUI>();
        ui.chapterSpeaker = speaker;
        ui.chapterBody = body;
        return ui;
    }

    internal void PrepareDanceCaption(RectTransform guide, Font font)
    {
        danceCaptionPanel = Chapter3Presentation.CreateSubtitlePanel(guide, font, out Text speaker, out danceCaptionBody);
        danceCaptionPanel.name = "Dance partner subtitle";
        danceCaptionPanel.GetComponent<Image>().raycastTarget = false;
        danceCaptionPanel.anchorMin = Vector2.zero;
        danceCaptionPanel.anchorMax = Vector2.right;
        danceCaptionPanel.pivot = new Vector2(.5f, 1f);
        danceCaptionPanel.sizeDelta = new Vector2(0f, 66f);
        danceCaptionPanel.anchoredPosition = new Vector2(0f, -5f);
        speaker.gameObject.SetActive(false);
        danceCaptionBody.rectTransform.anchorMax = new Vector2(.965f, .92f);
        danceCaptionBody.alignment = TextAnchor.MiddleCenter;
        danceCaptionBody.resizeTextForBestFit = true;
        danceCaptionBody.resizeTextMinSize = 15;
        danceCaptionBody.resizeTextMaxSize = 23;
        danceCaptionPanel.gameObject.SetActive(false);
    }

    private void Awake()
    {
        if (!canvasGroup) canvasGroup = GetComponent<CanvasGroup>();
        GameDialogueOverlay.Ensure(GetComponentInParent<Canvas>());
        HideInstant();
    }

    public void ShowLine(string speaker, string line, float seconds) => ShowLine(speaker, line, seconds, false);

    public void ShowLine(string speaker, string line, float seconds, bool danceInvitation)
    {
        if (hideRoutine != null)
        {
            StopCoroutine(hideRoutine);
        }

        HideInstant();
        if (!GameLanguageSettings.SubtitlesEnabled) return;

        bool showSpeaker = !ShouldHideNarrationLabel(speaker);
        string name = showSpeaker ? GameLanguageSettings.LocalizeSpeaker(speaker) : "";
        string subtitle = GameLanguageSettings.LocalizeSubtitle(line);
        string caption = danceInvitation && showSpeaker ? name + "　" + subtitle : subtitle;
        if (danceInvitation && danceCaptionPanel && UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head).isValid)
        {
            danceCaptionBody.text = caption;
            danceCaptionPanel.gameObject.SetActive(true);
            hideRoutine = StartCoroutine(HideAfter(seconds));
            return;
        }
        if (chapterBody)
        {
            chapterBody.text = caption;
            chapterSpeaker.text = danceInvitation ? "" : name;
            chapterBody.alignment = danceInvitation ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            chapterBody.rectTransform.anchorMax = new Vector2(.965f, showSpeaker && !danceInvitation ? .67f : .92f);
            var panel = (RectTransform)transform;
            panel.anchorMin = new Vector2(.14f, danceInvitation ? .035f : .11f);
            panel.anchorMax = new Vector2(.86f, danceInvitation ? .13f : showSpeaker ? .29f : .21f);
            panel.GetComponent<Image>().color = new Color(.025f, .035f, .03f, danceInvitation ? .76f : .94f);
            panel.offsetMax = Vector2.zero;
            float bodyFraction = chapterBody.rectTransform.anchorMax.y - .08f;
            float requiredHeight = (chapterBody.preferredHeight + 2f) / bodyFraction;
            panel.offsetMax = Vector2.up * Mathf.Max(0f, requiredHeight - panel.rect.height);
        }
        if (speakerText != null)
        {
            speakerText.gameObject.SetActive(showSpeaker);
            speakerText.text = name;
        }

        if (bodyText != null)
        {
            bodyText.text = subtitle;
        }

        ShowInstant();
        hideRoutine = StartCoroutine(HideAfter(seconds));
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

    public void ShowInstant()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    public void HideInstant()
    {
        if (danceCaptionPanel && danceCaptionPanel.gameObject.activeSelf) danceCaptionPanel.gameObject.SetActive(false);
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    private IEnumerator HideAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        HideInstant();
    }
}
