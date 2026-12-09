using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;

/// <summary>Controls the three views inside the standalone menu background preview.</summary>
public sealed class MenuVistaPreview : MonoBehaviour
{
    private enum Page { Landscape, Home, Chapters }

    [SerializeField] private GameObject homePage;
    [SerializeField] private GameObject chapterPage;
    [SerializeField] private Text nextViewLabel;
    [SerializeField] private Camera desktopCamera;

    private readonly ChapterVRButtons buttons = new ChapterVRButtons();
    private Page page;
    private Button pageButton;
    private bool landscapeClick;
    private Quaternion initialRotation;
    private Vector3 authoredScale;
    private Vector3 desktopViewPosition;
    private Vector3 desktopMenuPosition;
    private float framedAspect = -1f;
    private Vector2 desktopLook;

    private void Awake()
    {
        authoredScale = transform.localScale;
        desktopViewPosition = desktopCamera.transform.position;
        desktopMenuPosition = transform.position;
        pageButton = nextViewLabel.GetComponentInParent<Button>(true);
        initialRotation = desktopCamera.transform.localRotation;
        Show(Page.Landscape);
    }

    public void ShowHome() => Show(Page.Home);
    public void ShowChapters() => Show(Page.Chapters);

    public void NextView()
    {
        Show(page == Page.Landscape ? Page.Home : page == Page.Home ? Page.Chapters : Page.Landscape);
    }

    private void Show(Page selection)
    {
        page = selection;
        homePage.SetActive(page == Page.Home);
        chapterPage.SetActive(page == Page.Chapters);
        pageButton.gameObject.SetActive(page != Page.Landscape);
        nextViewLabel.text = page == Page.Home ? "預覽選章" : "只看背景";
        landscapeClick = false;
        desktopLook = Vector2.zero;
        desktopCamera.transform.localRotation = initialRotation;
    }

    private void LateUpdate()
    {
        if (!desktopCamera.enabled)
        {
            framedAspect = -1f;
            return;
        }

        float aspect = desktopCamera.aspect;
        if (Mathf.Abs(framedAspect - aspect) > .001f)
        {
            // Keep the exhibition table in frame beside the menu in a narrow Game view.
            float narrow = 1f - Mathf.InverseLerp(.68f, 1.45f, aspect);
            Vector3 shift = new Vector3(-.85f, 0f, -.55f) * narrow;
            desktopCamera.transform.position = desktopViewPosition + shift;
            transform.position = desktopMenuPosition + shift;
            framedAspect = aspect;
        }

        if (page == Page.Landscape) return;
        float distance = Vector3.Dot(transform.position - desktopCamera.transform.position, desktopCamera.transform.forward);
        float visibleWidth = 2f * distance * Mathf.Tan(.5f * Mathf.Deg2Rad * desktopCamera.fieldOfView) * aspect;
        // The chapter panel extends twelve layout units beyond either edge of the canvas.
        float panelWidth = (((RectTransform)transform).rect.width + 24f) * authoredScale.x;
        transform.localScale = authoredScale * Mathf.Clamp01(.9f * visibleWidth / panelWidth);
    }

    private void Update()
    {
        bool headset = InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
        buttons.Read(headset && OpenXRUtility.IsSessionFocused,
            InputDevices.GetDeviceAtXRNode(XRNode.LeftHand), InputDevices.GetDeviceAtXRNode(XRNode.RightHand));
        if (buttons.XPressed || (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame))
            NextView();

        var mouse = Mouse.current;
        if (headset || page != Page.Landscape || mouse == null) return;
        if (mouse.leftButton.wasPressedThisFrame) landscapeClick = true;
        if (landscapeClick && mouse.leftButton.wasReleasedThisFrame)
        {
            ShowHome();
            return;
        }
        if (!mouse.rightButton.isPressed) return;
        Vector2 delta = mouse.delta.ReadValue() * .16f;
        desktopLook.x += delta.x;
        desktopLook.y = Mathf.Clamp(desktopLook.y - delta.y, -68f, 68f);
        desktopCamera.transform.localRotation = Quaternion.Euler(0f, desktopLook.x, 0f)
            * initialRotation * Quaternion.Euler(desktopLook.y, 0f, 0f);
    }
}