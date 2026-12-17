using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class GameStartMenu : MonoBehaviour
{
    [Header("UI Pages")]
    public GameObject mainMenu;
    public GameObject howToPlay;
    public GameObject cosmetics;

    [Header("Scene Build Index")]
    public int gameSceneIndex = 1;
    public int howToPlaySceneIndex = 2;

    [Header("Main Menu Buttons")]
    public Button startButton;
    public Button howToPlayButton;
    public Button cosmeticsButton;
    public Button quitButton;

    public List<Button> returnButtons;

    MainMenuUsernameInput m_UsernameInput;

    void Start()
    {
        EnableMainMenu();

        m_UsernameInput = GetComponent<MainMenuUsernameInput>();
        if (startButton != null)
        {
            startButton.onClick.AddListener(StartGame);
        }

        if (howToPlayButton != null &&
            howToPlayButton.onClick.GetPersistentEventCount() == 0)
        {
            howToPlayButton.onClick.AddListener(StartHowToPlay);
        }

        if (cosmeticsButton != null && cosmetics != null)
        {
            cosmeticsButton.onClick.AddListener(EnableCosmetics);
        }

        if (quitButton != null && quitButton.onClick.GetPersistentEventCount() == 0)
        {
            quitButton.onClick.AddListener(QuitGame);
        }

        if (returnButtons != null)
        {
            foreach (var item in returnButtons)
            {
                if (item != null)
                {
                    item.onClick.AddListener(EnableMainMenu);
                }
            }
        }
    }

    void OnDestroy()
    {
        if (startButton != null)
        {
            startButton.onClick.RemoveListener(StartGame);
        }

        if (howToPlayButton != null)
        {
            howToPlayButton.onClick.RemoveListener(StartHowToPlay);
        }

        if (cosmeticsButton != null)
        {
            cosmeticsButton.onClick.RemoveListener(EnableCosmetics);
        }

        if (quitButton != null)
        {
            quitButton.onClick.RemoveListener(QuitGame);
        }

        if (returnButtons != null)
        {
            foreach (var item in returnButtons)
            {
                if (item != null)
                {
                    item.onClick.RemoveListener(EnableMainMenu);
                }
            }
        }
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    public void StartGame()
    {
        if (m_UsernameInput == null)
        {
            Debug.LogError("MainMenuUsernameInput is missing from the Game Menu UI.", this);
            return;
        }

        HideAll();
        m_UsernameInput.Open();
    }

    public void StartHowToPlay()
    {
        HideAll();
        SceneTransitionManager.singleton.GoToSceneAsync(howToPlaySceneIndex);
    }

    public void HideAll()
    {
        mainMenu.SetActive(false);

        if (howToPlay != null)
        {
            howToPlay.SetActive(false);
        }

        if (cosmetics != null)
        {
            cosmetics.SetActive(false);
        }
    }

    public void EnableMainMenu()
    {
        mainMenu.SetActive(true);

        if (howToPlay != null)
        {
            howToPlay.SetActive(false);
        }

        if (cosmetics != null)
        {
            cosmetics.SetActive(false);
        }
    }

    public void EnableHowToPlayPanel()
    {
        mainMenu.SetActive(false);

        if (howToPlay != null)
        {
            howToPlay.SetActive(true);
        }

        if (cosmetics != null)
        {
            cosmetics.SetActive(false);
        }
    }

    public void EnableCosmetics()
    {
        mainMenu.SetActive(false);

        if (howToPlay != null)
        {
            howToPlay.SetActive(false);
        }

        if (cosmetics != null)
        {
            cosmetics.SetActive(true);
        }
    }
}