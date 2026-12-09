using UnityEngine;

public class SceneChange : MonoBehaviour
{
    public void GoToSettingScene()
    {
        MenuPresentationController.ShowPage(MenuPage.Settings);
    }

    public void GoToMenuScene()
    {
        MenuPresentationController.ShowPage(MenuPage.Home);
    }

    public void GoToSubtitleScene()
    {
        MenuPresentationController.ShowPage(MenuPage.Language);
    }
}
