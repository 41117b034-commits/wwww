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
    private Vector2 desktopLook;

    private void Awake()
    {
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
