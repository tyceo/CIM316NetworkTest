using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class NPCNameTag : NetworkBehaviour
{
    [SerializeField] Sprite m_BackgroundSprite;
    [SerializeField] TMP_FontAsset m_FontAsset;
    [SerializeField] float m_HeightAboveRoot = 2.05f;
    [SerializeField] float m_MaxVisibleDistance = 15f;

    readonly NetworkVariable<int> m_DisplayNumber = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner);

    NPCCompetitor m_Competitor;
    GameObject m_TagCanvas;
    TextMeshProUGUI m_Label;
    Camera m_Camera;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        m_Competitor = GetComponent<NPCCompetitor>();
        m_Camera = Camera.main;
        m_DisplayNumber.OnValueChanged += OnDisplayNumberChanged;
        CreateTagCanvas();
        UpdateLabel(m_DisplayNumber.Value);
    }

    public override void OnNetworkDespawn()
    {
        m_DisplayNumber.OnValueChanged -= OnDisplayNumberChanged;
        if (m_TagCanvas != null)
        {
            Destroy(m_TagCanvas);
        }

        base.OnNetworkDespawn();
    }

    public void SetDisplayNumber(int displayNumber)
    {
        if (displayNumber < 1)
        {
            Debug.LogError("NPC display numbers must be positive.", this);
            return;
        }

        if (!HasDisplayAuthority())
        {
            Debug.LogError(
                "Only the NPC owner or server can set the NPC display number.",
                this);
            return;
        }

        m_DisplayNumber.Value = displayNumber;
    }

    void LateUpdate()
    {
        if (m_TagCanvas == null)
        {
            return;
        }

        if (m_Camera == null)
        {
            m_Camera = Camera.main;
            if (m_Camera == null)
            {
                return;
            }
        }

        Transform tagTransform = m_TagCanvas.transform;
        tagTransform.position = transform.position + Vector3.up * m_HeightAboveRoot;
        tagTransform.rotation = Quaternion.LookRotation(
            m_Camera.transform.position - tagTransform.position,
            Vector3.up);

        bool visible = m_DisplayNumber.Value > 0 &&
                       (m_Competitor == null || !m_Competitor.IsEliminated) &&
                       Vector3.Distance(tagTransform.position, m_Camera.transform.position) <=
                       m_MaxVisibleDistance;
        if (m_TagCanvas.activeSelf != visible)
        {
            m_TagCanvas.SetActive(visible);
        }
    }

    void CreateTagCanvas()
    {
        m_TagCanvas = new GameObject("NPC Name Tag", typeof(RectTransform), typeof(Canvas));
        m_TagCanvas.transform.SetParent(transform, false);

        RectTransform canvasTransform = m_TagCanvas.GetComponent<RectTransform>();
        canvasTransform.sizeDelta = new Vector2(640f, 160f);
        canvasTransform.localScale = Vector3.one * 0.0015f;

        Canvas canvas = m_TagCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = m_Camera;
        canvas.sortingOrder = 10;

        GameObject backgroundObject = new(
            "Rounded Background",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        backgroundObject.transform.SetParent(m_TagCanvas.transform, false);
        RectTransform backgroundTransform = backgroundObject.GetComponent<RectTransform>();
        backgroundTransform.anchorMin = Vector2.zero;
        backgroundTransform.anchorMax = Vector2.one;
        backgroundTransform.offsetMin = Vector2.zero;
        backgroundTransform.offsetMax = Vector2.zero;

        Image background = backgroundObject.GetComponent<Image>();
        background.sprite = m_BackgroundSprite;
        background.type = m_BackgroundSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        background.color = new Color(0.992f, 0.325f, 0.325f, 1f);
        background.raycastTarget = false;

        GameObject textObject = new(
            "NPC Name",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.transform.SetParent(m_TagCanvas.transform, false);

        RectTransform textTransform = textObject.GetComponent<RectTransform>();
        textTransform.anchorMin = new Vector2(0.06f, 0.12f);
        textTransform.anchorMax = new Vector2(0.94f, 0.88f);
        textTransform.offsetMin = Vector2.zero;
        textTransform.offsetMax = Vector2.zero;

        m_Label = textObject.GetComponent<TextMeshProUGUI>();
        m_Label.font = m_FontAsset != null ? m_FontAsset : TMP_Settings.defaultFontAsset;
        m_Label.fontSize = 70f;
        m_Label.enableAutoSizing = true;
        m_Label.fontSizeMin = 36f;
        m_Label.fontSizeMax = 70f;
        m_Label.alignment = TextAlignmentOptions.Center;
        m_Label.color = Color.white;
        m_Label.raycastTarget = false;
    }

    void OnDisplayNumberChanged(int previousValue, int currentValue)
    {
        UpdateLabel(currentValue);
    }

    void UpdateLabel(int displayNumber)
    {
        if (m_Label != null)
        {
            m_Label.text = displayNumber > 0 ? $"NPC {displayNumber}" : string.Empty;
        }
    }

    bool HasDisplayAuthority()
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null)
        {
            return false;
        }

        if (networkManager.DistributedAuthorityMode)
        {
            return IsOwner &&
                   networkManager.LocalClient.IsSessionOwner &&
                   OwnerClientId == networkManager.CurrentSessionOwner;
        }

        return networkManager.IsServer;
    }
}
