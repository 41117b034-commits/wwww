using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class Chapter1ChoiceUI : MonoBehaviour
{
    public CanvasGroup canvasGroup;
    public TextMeshProUGUI questionText;
    public TextMeshProUGUI optionAText;
    public TextMeshProUGUI optionBText;
    public Button optionAButton;
    public Button optionBButton;

    private Chapter1PerformanceController controller;
    private bool ownsPointer;
    private CursorLockMode previousLock;
    private bool previousVisibility;

    private void Awake()
    {
        GameDialogueOverlay.Ensure(GetComponentInParent<Canvas>());
        HideInstant();
    }

    RectTransform[] layoutRects;
    Vector2[] savedMin, savedMax;

    public void SetHeadsetLayout(bool headset)
    {
        if (!optionAButton || !optionBButton || !questionText) return;
        if (layoutRects == null)
        {
            layoutRects = new[] { (RectTransform)transform, questionText.rectTransform,
                (RectTransform)optionAButton.transform, (RectTransform)optionBButton.transform };
            savedMin = System.Array.ConvertAll(layoutRects, r => r.anchorMin);
            savedMax = System.Array.ConvertAll(layoutRects, r => r.anchorMax);
        }
        if (!headset)
        {
            for (int i = 0; i < layoutRects.Length; ++i)
                SetAnchors(layoutRects[i], savedMin[i], savedMax[i]);
            return;
        }
        SetAnchors(layoutRects[0], new Vector2(.29f, .27f), new Vector2(.71f, .70f));
        SetAnchors(layoutRects[1], new Vector2(.06f, .71f), new Vector2(.94f, .96f));
        SetAnchors(layoutRects[2], new Vector2(.09f, .39f), new Vector2(.91f, .66f));
        SetAnchors(layoutRects[3], new Vector2(.09f, .07f), new Vector2(.91f, .34f));
    }

    static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
    }

    public void Bind(Chapter1PerformanceController target)
    {
        controller = target;

        if (optionAButton != null)
        {
            optionAButton.onClick.RemoveListener(OnOptionA);
            optionAButton.onClick.AddListener(OnOptionA);
        }

        if (optionBButton != null)
        {
            optionBButton.onClick.RemoveListener(OnOptionB);
            optionBButton.onClick.AddListener(OnOptionB);
        }
    }

    public void Show(string question, string optionA, string optionB, bool releasePointer = false)
    {
        if (!releasePointer) RestorePointer();
        if (releasePointer && !ownsPointer)
        {
            previousLock = Cursor.lockState;
            previousVisibility = Cursor.visible;
            ownsPointer = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (questionText != null)
        {
            questionText.text = question;
        }

        if (optionAText != null)
        {
            optionAText.text = optionA;
        }

        if (optionBText != null)
        {
            optionBText.text = optionB;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }
    }

    public void Hide()
    {
        HideInstant();
    }

    public void HideInstant()
    {
        RestorePointer();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    private void RestorePointer()
    {
        if (!ownsPointer) return;
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisibility;
        ownsPointer = false;
    }

    private void OnDisable() => HideInstant();

    private void OnOptionA()
    {
        if (controller != null)
        {
            controller.ChooseIntervene();
        }
    }

    private void OnOptionB()
    {
        if (controller != null)
        {
            controller.ChooseWatch();
        }
    }
}
