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

    Canvas decisionBoard;
    ChapterVRMenuPointer decisionPointer;
    Canvas[] labelLayers;
    Transform hud;
    Camera eye;
    int hudIndex;
    bool placed;
    const float BoardDistance = 1.65f;

    internal void PlaceDecision(bool headset, Camera camera, Chapter1PlayerScale space)
    {
        if (!optionAButton || !optionBButton || !questionText) return;
        if (layoutRects == null)
        {
            layoutRects = new[] { (RectTransform)transform, questionText.rectTransform,
                (RectTransform)optionAButton.transform, (RectTransform)optionBButton.transform };
            savedMin = System.Array.ConvertAll(layoutRects, r => r.anchorMin);
            savedMax = System.Array.ConvertAll(layoutRects, r => r.anchorMax);
            hud = transform.parent;
            hudIndex = transform.GetSiblingIndex();
        }
        if (!headset || !camera || !space)
        {
            if (!decisionBoard || transform.parent != decisionBoard.transform) return;
            foreach (var layer in labelLayers) layer.overrideSorting = false;
            transform.SetParent(hud, false);
            transform.SetSiblingIndex(hudIndex);
            for (int i = 0; i < layoutRects.Length; ++i) SetAnchors(layoutRects[i], savedMin[i], savedMax[i]);
            decisionBoard.gameObject.SetActive(false);
            placed = false;
            return;
        }
        eye = camera;
        if (!decisionBoard)
        {
            var board = new GameObject("Doorway decision", typeof(RectTransform), typeof(Canvas));
            decisionBoard = board.GetComponent<Canvas>();
            decisionBoard.renderMode = RenderMode.WorldSpace;
            decisionBoard.sortingOrder = hud.GetComponentInParent<Canvas>().sortingOrder + 2;
            var rect = (RectTransform)board.transform;
            rect.sizeDelta = new Vector2(680f, 350f);
            rect.localScale = Vector3.one * .00135f;
            GameDialogueOverlay.Ensure(decisionBoard);
            // The backing and the labels are coplanar. Sort every label above both
            // buttons even when the selection scene changed the UI material batches.
            labelLayers = new Canvas[3];
            var labels = new[] { questionText, optionAText, optionBText };
            for (int i = 0; i < labels.Length; i++)
                labelLayers[i] = labels[i].gameObject.AddComponent<Canvas>();
            decisionPointer = ChapterVRMenuPointer.For(decisionBoard);
            decisionPointer.UnitsPerMetre = Chapter1PlayerScale.UnitsPerMetre;
        }
        if (decisionBoard.transform.parent != space.transform)
        {
            decisionBoard.transform.SetParent(space.transform, false);
            decisionPointer.PlayerSpace = space;
            placed = false;
        }
        decisionBoard.worldCamera = eye;
        if (transform.parent != decisionBoard.transform)
        {
            decisionBoard.gameObject.SetActive(true);
            transform.SetParent(decisionBoard.transform, false);
            foreach (var layer in labelLayers)
            {
                layer.overrideSorting = true;
                layer.sortingOrder = decisionBoard.sortingOrder + 1;
            }
            SetAnchors(layoutRects[0], Vector2.zero, Vector2.one);
            SetAnchors(layoutRects[1], new Vector2(.06f, .71f), new Vector2(.94f, .96f));
            SetAnchors(layoutRects[2], new Vector2(.06f, .38f), new Vector2(.94f, .66f));
            SetAnchors(layoutRects[3], new Vector2(.06f, .06f), new Vector2(.94f, .34f));
        }
        PositionDecision();
    }

    void OnEnable() => Application.onBeforeRender += PositionDecision;

    [BeforeRenderOrder(200)]
    void PositionDecision()
    {
        if (!decisionBoard || !eye || transform.parent != decisionBoard.transform) return;
        var board = decisionBoard.transform;
        var view = eye.transform;
        var space = board.parent;
        Vector3 head = space.InverseTransformPoint(view.position);
        Vector3 forward = space.InverseTransformDirection(view.forward);
        Vector3 toBoard = board.localPosition - head;
        // Stay still while the player reads or points. Reframe on a larger turn,
        // room-scale step or recenter; a witness cut also moves the shared origin.
        float readingAngle = decisionPointer.HoldingSelection ? 28f : 13f;
        if (placed && Vector3.Angle(forward, toBoard) < readingAngle
            && Mathf.Abs(toBoard.magnitude - BoardDistance) < .23f) return;
        Vector3 up = Mathf.Abs(forward.y) > .97f ? space.InverseTransformDirection(view.up) : Vector3.up;
        board.SetLocalPositionAndRotation(head + forward * BoardDistance, Quaternion.LookRotation(forward, up));
        placed = true;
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

    private void OnDisable()
    {
        Application.onBeforeRender -= PositionDecision;
        HideInstant();
    }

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
