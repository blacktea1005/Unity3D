using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MapGenerator : MonoBehaviour
{
    [Header("Core References")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private LocationManager locationManager;
    [SerializeField] private UIManager uiManager;

    [Header("MapPanel References")]
    [SerializeField] private Transform floorColumnsRow;
    [SerializeField] private GameObject mapNodeBtnPrefab;
    [SerializeField] private TMP_Text mapTitleText;

    [Header("StartMenu & Result Buttons")]
    [SerializeField] private Button startGameButton;
    [SerializeField] private Button[] additionalStartButtons;
    [SerializeField] private Button restartButton;

    [Header("Node Visual Settings")]
    [SerializeField] private Vector2 nodeSize = new Vector2(240f, 240f);
    [SerializeField] private float nodeSpacing = 120f;
    [SerializeField] private Color shopIconColor = new Color(0.95f, 0.76f, 0.28f, 1f);
    [SerializeField] private Color blacksmithIconColor = new Color(0.90f, 0.45f, 0.22f, 1f);
    [SerializeField] private Color altarIconColor = new Color(0.75f, 0.24f, 0.56f, 1f);
    [SerializeField] private Color oasisIconColor = new Color(0.24f, 0.78f, 0.58f, 1f);

    private static readonly LocationType[] AllLocations =
    {
        LocationType.Shop,
        LocationType.Blacksmith,
        LocationType.Altar,
        LocationType.Oasis
    };

    private bool subscribedToGameManager;

    private void Awake()
    {
        BindMenuButtons();
    }

    private void Start()
    {
        SubscribeGameManagerEvents();
    }

    private void OnDestroy()
    {
        UnbindMenuButtons();

        GameManager gm = GetGameManager();
        if (subscribedToGameManager && gm != null)
        {
            gm.OnBossDefeatedEvent -= HandleBossDefeated;
            subscribedToGameManager = false;
        }
    }

    private GameManager GetGameManager()
    {
        return gameManager != null ? gameManager : GameManager.Instance;
    }

    private UIManager GetUIManager()
    {
        if (uiManager != null) return uiManager;
        GameManager gm = GetGameManager();
        return gm != null ? gm.UIManager : null;
    }

    private void SubscribeGameManagerEvents()
    {
        GameManager gm = GetGameManager();
        if (gm != null && !subscribedToGameManager)
        {
            gm.OnBossDefeatedEvent += HandleBossDefeated;
            subscribedToGameManager = true;
        }
    }

    private void BindMenuButtons()
    {
        if (startGameButton != null)
        {
            startGameButton.onClick.AddListener(OnStartGameClicked);
        }

        if (additionalStartButtons != null)
        {
            for (int i = 0; i < additionalStartButtons.Length; i++)
            {
                if (additionalStartButtons[i] != null)
                {
                    additionalStartButtons[i].onClick.AddListener(OnStartGameClicked);
                }
            }
        }

        if (restartButton != null)
        {
            restartButton.onClick.AddListener(OnRestartClicked);
        }
    }

    private void UnbindMenuButtons()
    {
        if (startGameButton != null)
        {
            startGameButton.onClick.RemoveListener(OnStartGameClicked);
        }

        if (additionalStartButtons != null)
        {
            for (int i = 0; i < additionalStartButtons.Length; i++)
            {
                if (additionalStartButtons[i] != null)
                {
                    additionalStartButtons[i].onClick.RemoveListener(OnStartGameClicked);
                }
            }
        }

        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(OnRestartClicked);
        }
    }

    /// <summary>
    /// 主選單點擊開始：重設狀態並直接坐上牌桌，進入第 1 次與 Boss「墨」的對戰。
    /// </summary>
    public void OnStartGameClicked()
    {
        SubscribeGameManagerEvents();
        GameManager gm = GetGameManager();
        if (gm != null)
        {
            gm.StartNewRun();
        }
    }

    /// <summary>
    /// 結算畫面點擊重新開始：直接開啟全新一輪 Boss Rush。
    /// </summary>
    public void OnRestartClicked()
    {
        SubscribeGameManagerEvents();
        GameManager gm = GetGameManager();
        if (gm != null)
        {
            gm.StartNewRun();
        }
    }

    /// <summary>
    /// 第 1 次與第 2 次擊敗「墨」後觸發：打開 MapPanel 並動態生成 2 個不重複地點供二選一。
    /// </summary>
    private void HandleBossDefeated(int clearedEncounter)
    {
        ShowLocationChoices(clearedEncounter);
    }

    public void ShowLocationChoices(int clearedEncounter)
    {
        UIManager ui = GetUIManager();
        if (ui != null)
        {
            ui.ShowMap();
        }

        if (mapTitleText != null)
        {
            mapTitleText.text = $"擊敗墨（第 {clearedEncounter} 次相遇）！請選擇下一個地點";
        }

        if (floorColumnsRow == null || mapNodeBtnPrefab == null)
        {
            Debug.LogWarning("[MapGenerator] floorColumnsRow 或 mapNodeBtnPrefab 尚未於 Inspector 綁定！");
            return;
        }

        ClearExistingNodes();
        ConfigureRowLayout();

        List<LocationType> pool = new List<LocationType>(AllLocations);
        ShuffleList(pool);

        // 動態生成 2 個不重複的隨機地點節點供玩家二選一
        for (int i = 0; i < 2 && i < pool.Count; i++)
        {
            CreateLocationNode(pool[i]);
        }

        RectTransform rowRect = floorColumnsRow as RectTransform;
        if (rowRect != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);
        }
    }

    private void ClearExistingNodes()
    {
        for (int i = floorColumnsRow.childCount - 1; i >= 0; i--)
        {
            Destroy(floorColumnsRow.GetChild(i).gameObject);
        }
    }

    private void ConfigureRowLayout()
    {
        HorizontalLayoutGroup layout = floorColumnsRow.GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
        {
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = nodeSpacing;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }
    }

    private void CreateLocationNode(LocationType locationType)
    {
        GameObject nodeObj = Instantiate(mapNodeBtnPrefab, floorColumnsRow);
        nodeObj.name = $"MapNode_{locationType}";

        RectTransform rect = nodeObj.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.sizeDelta = nodeSize;
        }

        // 關閉預設 Prefab 的 Cleared_Mask 遮罩
        Transform clearedMask = nodeObj.transform.Find("Cleared_Mask");
        if (clearedMask != null)
        {
            clearedMask.gameObject.SetActive(false);
        }

        // 依地點類型替換 NodeIcon 顏色方便白模辨識
        Transform iconTransform = nodeObj.transform.Find("NodeIcon");
        if (iconTransform != null)
        {
            Image iconImg = iconTransform.GetComponent<Image>();
            if (iconImg != null)
            {
                iconImg.color = GetLocationColor(locationType);
            }
        }

        TMP_Text label = nodeObj.GetComponentInChildren<TMP_Text>();
        if (label != null)
        {
            label.text = GetLocationLabel(locationType);
        }

        Button btn = nodeObj.GetComponent<Button>();
        if (btn != null)
        {
            LocationType targetLocation = locationType;
            btn.onClick.AddListener(() => OnLocationNodeSelected(targetLocation));
        }
    }

    private void OnLocationNodeSelected(LocationType locationType)
    {
        if (locationManager != null)
        {
            locationManager.EnterLocation(locationType);
        }
        else
        {
            Debug.LogWarning("[MapGenerator] locationManager 尚未於 Inspector 綁定！將直接進入下一輪 Boss 戰。");
            GetGameManager()?.ProceedToNextBossEncounter();
        }
    }

    private Color GetLocationColor(LocationType type)
    {
        return type switch
        {
            LocationType.Shop => shopIconColor,
            LocationType.Blacksmith => blacksmithIconColor,
            LocationType.Altar => altarIconColor,
            LocationType.Oasis => oasisIconColor,
            _ => Color.white
        };
    }

    private static string GetLocationLabel(LocationType type)
    {
        return type switch
        {
            LocationType.Shop => "商店\n買賣道具",
            LocationType.Blacksmith => "鐵匠\n強化道具",
            LocationType.Altar => "祭壇\n限制換祝福",
            LocationType.Oasis => "綠洲\n回復 1 生命",
            _ => type.ToString()
        };
    }

    private static void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
