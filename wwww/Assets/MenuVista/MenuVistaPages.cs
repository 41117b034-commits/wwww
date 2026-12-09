using UnityEngine;
using UnityEngine.EventSystems;

public enum MenuPage { Home, Chapters, Settings, Language }

/// <summary>The four panels share one world-space canvas, camera and XR origin.</summary>
[DisallowMultipleComponent]
public sealed class MenuVistaPages : MonoBehaviour
{
    [SerializeField] private RectTransform home, chapters, settings, language;

    public RectTransform Current { get; private set; }
    public RectTransform ChapterPanel => chapters;
    public float WidestPage => chapters.rect.width;

    private void Start() => MenuPresentationController.OpenMenu(this);

    public void Show(MenuPage page)
    {
        RectTransform next = page switch
        {
            MenuPage.Chapters => chapters,
            MenuPage.Settings => settings,
            MenuPage.Language => language,
            _ => home
        };
        if (Current == next) return;

        var events = EventSystem.current;
        if (events && events.currentSelectedGameObject && Current
            && events.currentSelectedGameObject.transform.IsChildOf(Current))
            events.SetSelectedGameObject(null);

        Current = next;
        home.gameObject.SetActive(next == home);
        chapters.gameObject.SetActive(next == chapters);
        settings.gameObject.SetActive(next == settings);
        language.gameObject.SetActive(next == language);
    }
}
