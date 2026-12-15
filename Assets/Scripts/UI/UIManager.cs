using TMPro;
using UnityEngine;

public class UIManager : MonoBehaviour
{
    [Header("Main Panels")]
    [SerializeField] private GameObject startMenuPanel;
    [SerializeField] private GameObject mapPanel;
    [SerializeField] private GameObject battlePanel;
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private GameObject eventPanel;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private GameObject topBarHUD;

    [Header("TopBar HUD Texts")]
    [SerializeField] private TMP_Text playerHpText;
    [SerializeField] private TMP_Text goldText;
    [SerializeField] private TMP_Text floorText;

    [Header("Battle Info Texts")]
    [SerializeField] private TMP_Text bossNameText;
    [SerializeField] private TMP_Text bossHpText;
    [SerializeField] private TMP_Text intentDescText;
    [SerializeField] private TMP_Text phaseMsgText;
    [SerializeField] private TMP_Text handRankText;

    [Header("Result Panel Text")]
    [SerializeField] private TMP_Text resultTitleText;
    [SerializeField] private Color winTitleColor = new Color(1.0f, 0.82f, 0.40f, 1f);
    [SerializeField] private Color loseTitleColor = new Color(1.0f, 0.42f, 0.42f, 1f);

    #region Panel Switching

    public void ShowStartMenu()
    {
        SetActivePanel(startMenuPanel, showTopBar: false);
    }

    public void ShowMap()
    {
        SetActivePanel(mapPanel, showTopBar: true);
    }

    public void ShowBattle()
    {
        SetActivePanel(battlePanel, showTopBar: true);
    }

    public void ShowShop()
    {
        SetActivePanel(shopPanel, showTopBar: true);
    }

    public void ShowEvent()
    {
        SetActivePanel(eventPanel, showTopBar: true);
    }

    public void ShowResult(bool isWin)
    {
        SetActivePanel(resultPanel, showTopBar: false);

        if (resultTitleText != null)
        {
            resultTitleText.text = isWin ? "勝利！通關成功" : "落敗⋯⋯命運終結";
            resultTitleText.color = isWin ? winTitleColor : loseTitleColor;
        }
    }

    private void SetActivePanel(GameObject targetPanel, bool showTopBar)
    {
        SetPanelActive(startMenuPanel, startMenuPanel == targetPanel);
        SetPanelActive(mapPanel, mapPanel == targetPanel);
        SetPanelActive(battlePanel, battlePanel == targetPanel);
        SetPanelActive(shopPanel, shopPanel == targetPanel);
        SetPanelActive(eventPanel, eventPanel == targetPanel);
        SetPanelActive(resultPanel, resultPanel == targetPanel);
        SetPanelActive(topBarHUD, showTopBar);
    }

    private static void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null)
        {
            panel.SetActive(active);
        }
    }

    #endregion

    #region TopBar HUD Updates

    public void UpdateTopBar(int currentHp, int maxHp, int gold, int currentFloor, int totalFloors)
    {
        UpdatePlayerHP(currentHp, maxHp);
        UpdateGold(gold);
        UpdateFloor(currentFloor, totalFloors);
    }

    public void UpdatePlayerHP(int currentHp, int maxHp)
    {
        if (playerHpText != null)
        {
            playerHpText.text = $"生命：{currentHp} / {maxHp}";
        }
    }

    public void UpdateGold(int gold)
    {
        if (goldText != null)
        {
            goldText.text = $"金幣：{gold}";
        }
    }

    public void UpdateFloor(int currentFloor, int totalFloors)
    {
        if (floorText != null)
        {
            floorText.text = $"樓層：{currentFloor} / {totalFloors}";
        }
    }

    #endregion

    #region Battle Info Updates

    public void UpdateBossInfo(string bossName, int currentHp, int maxHp)
    {
        UpdateBossName(bossName);
        UpdateBossHP(currentHp, maxHp);
    }

    public void UpdateBossName(string bossName)
    {
        if (bossNameText != null)
        {
            bossNameText.text = bossName;
        }
    }

    public void UpdateBossHP(int currentHp, int maxHp)
    {
        if (bossHpText != null)
        {
            bossHpText.text = $"HP：{currentHp} / {maxHp}";
        }
    }

    public void UpdateIntentDesc(string intentDesc)
    {
        if (intentDescText != null)
        {
            intentDescText.text = intentDesc;
        }
    }

    public void UpdatePhaseMsg(string message)
    {
        if (phaseMsgText != null)
        {
            phaseMsgText.text = message;
        }
    }

    public void UpdateHandRank(string rankText)
    {
        if (handRankText != null)
        {
            handRankText.text = rankText;
        }
    }

    public void UpdateHandRank(HandResult handResult)
    {
        if (handRankText != null)
        {
            handRankText.text = handResult != null
                ? $"目前牌型：{handResult.GetRankNameTW()}"
                : "目前牌型：—";
        }
    }

    #endregion
}
