using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;
using XRMultiplayer;

public class MainMenuUsernameInput : MonoBehaviour
{
    [SerializeField] GameObject m_MainMenu;
    [SerializeField] GameObject m_InputFieldPrefab;
    [SerializeField] GameObject m_GlobalKeyboardManagerPrefab;
    [SerializeField] TMP_FontAsset m_FontAsset;
    [SerializeField] Sprite m_PanelSprite;
    [SerializeField] int m_GameSceneIndex = 1;

    GameObject m_Page;
    TMP_InputField m_InputField;
    TMP_Text m_ValidationText;
    Button m_ContinueButton;
    bool m_IsTransitioning;

    void Awake()
    {
        bool keyboardInitialized = EnsureKeyboardManager();
        BuildPage(keyboardInitialized);
    }

    void OnDestroy()
    {
        if (m_InputField != null)
        {
            m_InputField.onValueChanged.RemoveListener(RefreshValidation);
        }
    }

    public void Open()
    {
        if (m_Page == null)
        {
            Debug.LogError("Username page was not created.", this);
            return;
        }

        m_IsTransitioning = false;
        if (m_MainMenu != null)
        {
            m_MainMenu.SetActive(false);
        }

        m_Page.SetActive(true);
        m_InputField.text = UsernameDraft.InitialUsername;
        RefreshValidation(m_InputField.text);
    }

    public void ReturnToMainMenu()
    {
        if (m_Page != null)
        {
            m_Page.SetActive(false);
        }

        if (m_MainMenu != null)
        {
            m_MainMenu.SetActive(true);
        }
    }

    void Continue()
    {
        if (m_IsTransitioning)
        {
            return;
        }

        if (!UsernameDraft.TryNormalize(
                m_InputField.text,
                out string normalized,
                out string error))
        {
            m_ValidationText.text = error;
            m_ContinueButton.interactable = false;
            return;
        }

        if (SceneTransitionManager.singleton == null)
        {
            Debug.LogError("SceneTransitionManager is missing; cannot continue to BasicScene.", this);
            m_ValidationText.text = "Unable to continue. Please try again.";
            return;
        }

        UsernameDraft.SetPendingUsername(normalized);
        m_IsTransitioning = true;
        m_ContinueButton.interactable = false;
        SceneTransitionManager.singleton.GoToSceneAsync(m_GameSceneIndex);
    }

    void RefreshValidation(string value)
    {
        bool valid = UsernameDraft.TryNormalize(value, out _, out string error);
        m_ValidationText.text = valid ? string.Empty : error;
        m_ContinueButton.interactable = valid && !m_IsTransitioning;
    }

    bool EnsureKeyboardManager()
    {
        GlobalNonNativeKeyboard keyboardManager = GlobalNonNativeKeyboard.instance;
        if (keyboardManager != null)
        {
            if (keyboardManager.keyboard != null)
            {
                return true;
            }

            Debug.LogError(
                "The existing global XR keyboard manager has no XRKeyboard. The username page will remain available for desktop keyboard input.",
                this);
            return false;
        }

        keyboardManager = FindFirstObjectByType<GlobalNonNativeKeyboard>(FindObjectsInactive.Include);
        if (keyboardManager != null)
        {
            if (!keyboardManager.enabled)
            {
                keyboardManager.enabled = true;
            }

            if (!keyboardManager.gameObject.activeSelf)
            {
                keyboardManager.gameObject.SetActive(true);
            }

            if (!keyboardManager.gameObject.activeInHierarchy)
            {
                Debug.LogError(
                    "The existing global XR keyboard manager is under an inactive parent. The username page will remain available for desktop keyboard input.",
                    this);
                return false;
            }

            return true;
        }

        if (m_GlobalKeyboardManagerPrefab == null)
        {
            Debug.LogError(
                "A global XR keyboard manager prefab is required for VR text entry.",
                this);
            return false;
        }

        GlobalNonNativeKeyboard keyboardManagerPrefab =
            m_GlobalKeyboardManagerPrefab.GetComponent<GlobalNonNativeKeyboard>();
        if (keyboardManagerPrefab == null)
        {
            Debug.LogError(
                "The configured keyboard manager prefab does not contain a GlobalNonNativeKeyboard component.",
                this);
            return false;
        }

        try
        {
            keyboardManager = Instantiate(keyboardManagerPrefab);
        }
        catch (InvalidCastException exception)
        {
            Debug.LogError(
                "XR keyboard initialization failed. The username page will still be available for desktop keyboard input.",
                this);
            Debug.LogException(exception, this);
            return false;
        }

        if (keyboardManager == null || keyboardManager.keyboard == null)
        {
            Debug.LogError(
                "The global XR keyboard manager did not initialize its XRKeyboard. The username page will still be available for desktop keyboard input.",
                this);
            return false;
        }

        return true;
    }

    void BuildPage(bool keyboardInitialized)
    {
        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null || m_InputFieldPrefab == null)
        {
            Debug.LogError("Username page requires a Canvas and an input-field prefab.", this);
            return;
        }

        m_Page = new GameObject("Username Page", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform pageTransform = m_Page.GetComponent<RectTransform>();
        pageTransform.SetParent(canvas.transform, false);
        pageTransform.anchorMin = new Vector2(0.5f, 0.5f);
        pageTransform.anchorMax = new Vector2(0.5f, 0.5f);
        pageTransform.pivot = new Vector2(0.5f, 0.5f);
        pageTransform.anchoredPosition = Vector2.zero;
        pageTransform.sizeDelta = new Vector2(1000f, 760f);

        Image pageImage = m_Page.GetComponent<Image>();
        pageImage.sprite = m_PanelSprite;
        pageImage.type = m_PanelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        pageImage.color = new Color(0.09f, 0.12f, 0.09f, 0.98f);

        CreateLabel(
            "Title",
            "ENTER YOUR NAME",
            new Vector2(0f, 245f),
            new Vector2(900f, 100f),
            56f,
            TextAlignmentOptions.Center);
        CreateLabel(
            "Instructions",
            "Your name is shown to other players.",
            new Vector2(0f, 145f),
            new Vector2(900f, 70f),
            30f,
            TextAlignmentOptions.Center);

        GameObject inputObject = Instantiate(m_InputFieldPrefab, m_Page.transform, false);
        inputObject.name = "Username Input";
        RectTransform inputTransform = inputObject.GetComponent<RectTransform>();
        inputTransform.anchorMin = new Vector2(0.5f, 0.5f);
        inputTransform.anchorMax = new Vector2(0.5f, 0.5f);
        inputTransform.pivot = new Vector2(0.5f, 0.5f);
        inputTransform.anchoredPosition = new Vector2(0f, 40f);
        inputTransform.sizeDelta = new Vector2(720f, 100f);

        m_InputField = inputObject.GetComponentInChildren<TMP_InputField>(true);
        if (m_InputField == null)
        {
            Debug.LogError("Username input prefab does not contain a TMP_InputField.", this);
            return;
        }

        m_InputField.characterLimit = UsernameDraft.MaximumLength;
        m_InputField.richText = false;
        m_InputField.text = UsernameDraft.InitialUsername;
        m_InputField.onValueChanged.AddListener(RefreshValidation);
        if (m_InputField.textComponent != null && m_FontAsset != null)
        {
            m_InputField.textComponent.font = m_FontAsset;
        }

        if (m_InputField.placeholder is TMP_Text placeholder)
        {
            placeholder.text = "Enter your name";
            if (m_FontAsset != null)
            {
                placeholder.font = m_FontAsset;
            }
        }

        XRKeyboardDisplay keyboardDisplay = inputObject.GetComponentInChildren<XRKeyboardDisplay>(true);
        if (keyboardDisplay != null)
        {
            if (keyboardInitialized)
            {
                keyboardDisplay.inputField = m_InputField;
                keyboardDisplay.monitorInputFieldCharacterLimit = true;
            }
            else
            {
                keyboardDisplay.enabled = false;
            }
        }

        m_ValidationText = CreateLabel(
            "Validation",
            string.Empty,
            new Vector2(0f, -70f),
            new Vector2(900f, 70f),
            25f,
            TextAlignmentOptions.Center);
        m_ValidationText.color = new Color(1f, 0.45f, 0.45f, 1f);

        CreateButton("Back", new Vector2(-220f, -230f), ReturnToMainMenu);
        m_ContinueButton = CreateButton("Continue", new Vector2(220f, -230f), Continue);

        m_Page.SetActive(false);
    }

    TMP_Text CreateLabel(
        string objectName,
        string text,
        Vector2 position,
        Vector2 size,
        float fontSize,
        TextAlignmentOptions alignment)
    {
        GameObject labelObject = new(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(m_Page.transform, false);

        RectTransform labelTransform = labelObject.GetComponent<RectTransform>();
        labelTransform.anchorMin = new Vector2(0.5f, 0.5f);
        labelTransform.anchorMax = new Vector2(0.5f, 0.5f);
        labelTransform.pivot = new Vector2(0.5f, 0.5f);
        labelTransform.anchoredPosition = position;
        labelTransform.sizeDelta = size;

        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = text;
        label.font = m_FontAsset != null ? m_FontAsset : TMP_Settings.defaultFontAsset;
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.color = new Color(0.92f, 0.53f, 0.53f, 1f);
        label.raycastTarget = false;
        return label;
    }

    Button CreateButton(string label, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        GameObject buttonObject = new(
            $"{label} Button",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        buttonObject.transform.SetParent(m_Page.transform, false);

        RectTransform buttonTransform = buttonObject.GetComponent<RectTransform>();
        buttonTransform.anchorMin = new Vector2(0.5f, 0.5f);
        buttonTransform.anchorMax = new Vector2(0.5f, 0.5f);
        buttonTransform.pivot = new Vector2(0.5f, 0.5f);
        buttonTransform.anchoredPosition = position;
        buttonTransform.sizeDelta = new Vector2(320f, 95f);

        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.sprite = m_PanelSprite;
        buttonImage.type = m_PanelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        buttonImage.color = new Color(0.22f, 0.26f, 0.18f, 1f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = buttonImage;
        button.onClick.AddListener(action);
        TMP_Text buttonText = CreateLabel(
            $"{label} Text",
            label.ToUpperInvariant(),
            Vector2.zero,
            buttonTransform.sizeDelta,
            34f,
            TextAlignmentOptions.Center);
        buttonText.transform.SetParent(buttonObject.transform, false);
        RectTransform textTransform = buttonText.rectTransform;
        textTransform.anchorMin = Vector2.zero;
        textTransform.anchorMax = Vector2.one;
        textTransform.offsetMin = Vector2.zero;
        textTransform.offsetMax = Vector2.zero;
        return button;
    }
}
