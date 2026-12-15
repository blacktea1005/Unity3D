using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum LocationType
{
    Shop,       // 商店（買賣道具）
    Blacksmith, // 鐵匠（升級強化道具）
    Altar,      // 祭壇（接受限制換取祝福）
    Oasis       // 綠洲（休息回血）
}

public class LocationManager : MonoBehaviour
{
    private enum AltarCurse
    {
        ForbidHighCardWin,
        ReduceMaxHpToOne,
        ForbidSpecificItem
    }

    private enum AltarBlessing
    {
        RefillItemsOnBattleStart,
        BlockBossAbility
    }

    [Header("Core References")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private UIManager uiManager;

    [Header("ShopPanel UI References (Shop & Blacksmith)")]
    [SerializeField] private TMP_Text shopTitleText;
    [SerializeField] private TMP_Text shopGoldText;
    [SerializeField] private TMP_Text[] slotNameTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] slotDescTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] slotPriceTexts = new TMP_Text[3];
    [SerializeField] private Button[] slotButtons = new Button[3];
    [SerializeField] private Button healButton;
    [SerializeField] private Button leaveShopButton;

    [Header("EventPanel UI References (Altar & Oasis)")]
    [SerializeField] private TMP_Text eventTitleText;
    [SerializeField] private TMP_Text eventDescText;
    [SerializeField] private Button optionAButton;
    [SerializeField] private TMP_Text optionAText;
    [SerializeField] private Button optionBButton;
    [SerializeField] private TMP_Text optionBText;

    [Header("Location Rules")]
    [SerializeField] private int blacksmithUpgradeCost = 0; // 預設免費強化一次，可於 Inspector 改為收費

    private LocationType currentLocation;

    // 商店狀態
    private readonly List<ItemType> shopStock = new List<ItemType>(3);
    private readonly bool[] shopSold = new bool[3];
    private bool isShopSellMode;

    // 鐵匠狀態
    private readonly List<int> blacksmithSlotInventoryIndices = new List<int>(3);
    private bool blacksmithHasUpgraded;

    // 祭壇狀態
    private AltarCurse currentAltarCurse;
    private ItemType altarForbiddenItem;
    private AltarBlessing currentAltarBlessing;

    private TMP_Text healButtonLabel;
    private TMP_Text leaveShopButtonLabel;
    private TMP_Text[] slotButtonLabels;

    private void Awake()
    {
        CacheButtonLabels();
        BindUIEvents();
    }

    private void OnDestroy()
    {
        UnbindUIEvents();
    }

    private void CacheButtonLabels()
    {
        if (healButton != null)
        {
            healButtonLabel = healButton.GetComponentInChildren<TMP_Text>();
        }

        if (leaveShopButton != null)
        {
            leaveShopButtonLabel = leaveShopButton.GetComponentInChildren<TMP_Text>();
        }

        if (slotButtons != null)
        {
            slotButtonLabels = new TMP_Text[slotButtons.Length];
            for (int i = 0; i < slotButtons.Length; i++)
            {
                if (slotButtons[i] != null)
                {
                    slotButtonLabels[i] = slotButtons[i].GetComponentInChildren<TMP_Text>();
                }
            }
        }
    }

    private void BindUIEvents()
    {
        if (slotButtons != null)
        {
            for (int i = 0; i < slotButtons.Length; i++)
            {
                int slotIdx = i;
                if (slotButtons[i] != null)
                {
                    slotButtons[i].onClick.AddListener(() => OnShopOrBlacksmithSlotClicked(slotIdx));
                }
            }
        }

        if (healButton != null)
        {
            healButton.onClick.AddListener(OnShopModeToggleClicked);
        }

        if (leaveShopButton != null)
        {
            leaveShopButton.onClick.AddListener(LeaveCurrentLocation);
        }

        if (optionAButton != null)
        {
            optionAButton.onClick.AddListener(OnEventOptionAClicked);
        }

        if (optionBButton != null)
        {
            optionBButton.onClick.AddListener(OnEventOptionBClicked);
        }
    }

    private void UnbindUIEvents()
    {
        if (slotButtons != null)
        {
            for (int i = 0; i < slotButtons.Length; i++)
            {
                if (slotButtons[i] != null)
                {
                    slotButtons[i].onClick.RemoveAllListeners();
                }
            }
        }

        if (healButton != null)
        {
            healButton.onClick.RemoveListener(OnShopModeToggleClicked);
        }

        if (leaveShopButton != null)
        {
            leaveShopButton.onClick.RemoveListener(LeaveCurrentLocation);
        }

        if (optionAButton != null)
        {
            optionAButton.onClick.RemoveListener(OnEventOptionAClicked);
        }

        if (optionBButton != null)
        {
            optionBButton.onClick.RemoveListener(OnEventOptionBClicked);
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

    /// <summary>
    /// 進入指定地點（商店 / 鐵匠 / 祭壇 / 綠洲），切換對應 Panel 並初始化內容。
    /// </summary>
    public void EnterLocation(LocationType type)
    {
        currentLocation = type;

        switch (type)
        {
            case LocationType.Shop:
                OpenShop();
                break;

            case LocationType.Blacksmith:
                OpenBlacksmith();
                break;

            case LocationType.Altar:
                OpenAltar();
                break;

            case LocationType.Oasis:
                OpenOasis();
                break;
        }
    }

    #region Shop (買賣道具)

    private void OpenShop()
    {
        isShopSellMode = false;
        shopStock.Clear();

        List<ItemType> pool = ItemData.GetCommonShopItemTypes();
        ShuffleList(pool);

        int shelfCount = Mathf.Min(3, pool.Count);
        for (int i = 0; i < shelfCount; i++)
        {
            shopStock.Add(pool[i]);
            shopSold[i] = false;
        }

        GetUIManager()?.ShowShop();
        RefreshShopUI();
    }

    private void RefreshShopUI()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        if (shopTitleText != null)
        {
            shopTitleText.text = isShopSellMode ? "黑市商店｜出售背包道具" : "黑市商店｜購買道具";
        }

        if (shopGoldText != null)
        {
            string modeTag = isShopSellMode ? "【出售模式】" : "【購買模式】";
            shopGoldText.text = $"{modeTag} 持有金幣：{gm.Gold} 金｜背包：{gm.Inventory.Count} / {gm.MaxInventorySize}";
        }

        if (healButton != null)
        {
            healButton.gameObject.SetActive(true);
            healButton.interactable = isShopSellMode || gm.Inventory.Count > 0;
            if (healButtonLabel != null)
            {
                healButtonLabel.text = isShopSellMode
                    ? "返回購買貨架"
                    : $"出售背包道具（{gm.Inventory.Count} 件）";
            }
        }

        if (leaveShopButtonLabel != null)
        {
            leaveShopButtonLabel.text = "進入下一場對戰";
        }

        if (isShopSellMode)
        {
            RefreshShopSellSlots(gm);
        }
        else
        {
            RefreshShopBuySlots(gm);
        }
    }

    private void RefreshShopBuySlots(GameManager gm)
    {
        int count = GetSlotCount();
        for (int i = 0; i < count; i++)
        {
            if (i >= shopStock.Count)
            {
                SetSlotEmpty(i, "無商品");
                continue;
            }

            ItemType itemType = shopStock[i];
            int price = ItemData.GetPrice(itemType);
            bool sold = shopSold[i];
            bool canBuy = !sold && gm.CanAfford(price) && !gm.IsInventoryFull;

            if (slotNameTexts[i] != null)
                slotNameTexts[i].text = ItemData.GetName(itemType);

            if (slotDescTexts[i] != null)
                slotDescTexts[i].text = ItemData.GetDescription(itemType, isUpgraded: false);

            if (slotPriceTexts[i] != null)
            {
                if (sold)
                    slotPriceTexts[i].text = "已售出";
                else if (gm.IsInventoryFull)
                    slotPriceTexts[i].text = $"{price} 金（背包已滿）";
                else
                    slotPriceTexts[i].text = $"{price} 金";
            }

            if (slotButtons[i] != null)
                slotButtons[i].interactable = canBuy;

            if (slotButtonLabels != null && i < slotButtonLabels.Length && slotButtonLabels[i] != null)
                slotButtonLabels[i].text = sold ? "已購買" : "購買";
        }
    }

    private void RefreshShopSellSlots(GameManager gm)
    {
        int count = GetSlotCount();
        for (int i = 0; i < count; i++)
        {
            if (i >= gm.Inventory.Count)
            {
                SetSlotEmpty(i, "空道具格");
                continue;
            }

            ItemInstance item = gm.Inventory[i];
            int sellPrice = item.GetSellPrice();

            if (slotNameTexts[i] != null)
                slotNameTexts[i].text = item.GetDisplayName();

            if (slotDescTexts[i] != null)
                slotDescTexts[i].text = item.GetDescription();

            if (slotPriceTexts[i] != null)
                slotPriceTexts[i].text = $"可換得 +{sellPrice} 金";

            if (slotButtons[i] != null)
                slotButtons[i].interactable = true;

            if (slotButtonLabels != null && i < slotButtonLabels.Length && slotButtonLabels[i] != null)
                slotButtonLabels[i].text = "出售";
        }
    }

    private void OnShopModeToggleClicked()
    {
        if (currentLocation != LocationType.Shop)
        {
            return;
        }

        isShopSellMode = !isShopSellMode;
        RefreshShopUI();
    }

    #endregion

    #region Blacksmith (強化道具)

    private void OpenBlacksmith()
    {
        blacksmithHasUpgraded = false;
        GetUIManager()?.ShowShop();
        RefreshBlacksmithUI();
    }

    private void RefreshBlacksmithUI()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        if (shopTitleText != null)
        {
            shopTitleText.text = "暗巷鐵匠｜強化道具";
        }

        if (shopGoldText != null)
        {
            string costText = blacksmithUpgradeCost <= 0 ? "免費強化 1 件" : $"強化費用：{blacksmithUpgradeCost} 金";
            shopGoldText.text = $"【鐵匠鍛造】{costText}｜持有金幣：{gm.Gold} 金";
        }

        if (healButton != null)
        {
            healButton.gameObject.SetActive(false);
        }

        if (leaveShopButtonLabel != null)
        {
            leaveShopButtonLabel.text = "進入下一場對戰";
        }

        // 優先顯示尚未強化的「墨的擦拭布」，其次其餘尚未強化的道具，最後補上已強化的道具
        blacksmithSlotInventoryIndices.Clear();
        for (int i = 0; i < gm.Inventory.Count && blacksmithSlotInventoryIndices.Count < 3; i++)
        {
            if (!gm.Inventory[i].IsUpgraded && gm.Inventory[i].Type == ItemType.InkCloth)
            {
                blacksmithSlotInventoryIndices.Add(i);
            }
        }

        for (int i = 0; i < gm.Inventory.Count && blacksmithSlotInventoryIndices.Count < 3; i++)
        {
            if (!gm.Inventory[i].IsUpgraded && !blacksmithSlotInventoryIndices.Contains(i))
            {
                blacksmithSlotInventoryIndices.Add(i);
            }
        }

        for (int i = 0; i < gm.Inventory.Count && blacksmithSlotInventoryIndices.Count < 3; i++)
        {
            if (gm.Inventory[i].IsUpgraded && !blacksmithSlotInventoryIndices.Contains(i))
            {
                blacksmithSlotInventoryIndices.Add(i);
            }
        }

        int count = GetSlotCount();
        for (int i = 0; i < count; i++)
        {
            if (i >= blacksmithSlotInventoryIndices.Count)
            {
                SetSlotEmpty(i, "無可強化道具");
                continue;
            }

            int invIdx = blacksmithSlotInventoryIndices[i];
            ItemInstance item = gm.Inventory[invIdx];
            bool canUpgrade = !blacksmithHasUpgraded && !item.IsUpgraded && gm.CanAfford(blacksmithUpgradeCost);

            if (slotNameTexts[i] != null)
                slotNameTexts[i].text = item.IsUpgraded
                    ? item.GetDisplayName()
                    : $"{item.GetDisplayName()} → {ItemData.GetName(item.Type)}+";

            if (slotDescTexts[i] != null)
                slotDescTexts[i].text = item.IsUpgraded
                    ? $"已強化：{item.GetDescription()}"
                    : $"強化後：{ItemData.GetDescription(item.Type, isUpgraded: true)}";

            if (slotPriceTexts[i] != null)
            {
                if (item.IsUpgraded)
                    slotPriceTexts[i].text = "已強化";
                else if (blacksmithHasUpgraded)
                    slotPriceTexts[i].text = "本次已鍛造";
                else
                    slotPriceTexts[i].text = blacksmithUpgradeCost <= 0 ? "免費強化" : $"{blacksmithUpgradeCost} 金";
            }

            if (slotButtons[i] != null)
                slotButtons[i].interactable = canUpgrade;

            if (slotButtonLabels != null && i < slotButtonLabels.Length && slotButtonLabels[i] != null)
                slotButtonLabels[i].text = item.IsUpgraded ? "已強化" : "強化";
        }
    }

    #endregion

    private void OnShopOrBlacksmithSlotClicked(int slotIdx)
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        if (currentLocation == LocationType.Shop)
        {
            if (isShopSellMode)
            {
                if (slotIdx < 0 || slotIdx >= gm.Inventory.Count) return;

                int sellPrice = gm.Inventory[slotIdx].GetSellPrice();
                if (gm.RemoveItemAt(slotIdx))
                {
                    gm.ModifyGold(sellPrice);
                    if (gm.Inventory.Count == 0)
                    {
                        isShopSellMode = false;
                    }
                    RefreshShopUI();
                }
            }
            else
            {
                if (slotIdx < 0 || slotIdx >= shopStock.Count || shopSold[slotIdx]) return;

                ItemType itemType = shopStock[slotIdx];
                int price = ItemData.GetPrice(itemType);
                if (!gm.CanAfford(price) || gm.IsInventoryFull) return;

                if (gm.TryAddItem(itemType, isUpgraded: false))
                {
                    gm.ModifyGold(-price);
                    shopSold[slotIdx] = true;
                    RefreshShopUI();
                }
            }
        }
        else if (currentLocation == LocationType.Blacksmith)
        {
            if (blacksmithHasUpgraded || slotIdx < 0 || slotIdx >= blacksmithSlotInventoryIndices.Count)
            {
                return;
            }

            int invIdx = blacksmithSlotInventoryIndices[slotIdx];
            if (!gm.CanAfford(blacksmithUpgradeCost)) return;

            if (gm.TryUpgradeItem(invIdx))
            {
                if (blacksmithUpgradeCost > 0)
                {
                    gm.ModifyGold(-blacksmithUpgradeCost);
                }

                blacksmithHasUpgraded = true;
                RefreshBlacksmithUI();
            }
        }
    }

    #region Altar (祭壇：代價換祝福) & Oasis (綠洲：回血)

    private void OpenAltar()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        // 抽取尚未重複的詛咒限制
        List<AltarCurse> cursePool = new List<AltarCurse>();
        if (!gm.forbidHighCardWin)
        {
            cursePool.Add(AltarCurse.ForbidHighCardWin);
        }
        if (gm.MaxPlayerHP > 1)
        {
            cursePool.Add(AltarCurse.ReduceMaxHpToOne);
        }
        if (!gm.hasForbiddenItemType)
        {
            cursePool.Add(AltarCurse.ForbidSpecificItem);
        }

        if (cursePool.Count == 0)
        {
            cursePool.Add(AltarCurse.ForbidHighCardWin);
        }

        currentAltarCurse = cursePool[Random.Range(0, cursePool.Count)];
        altarForbiddenItem = ItemData.GetRandomCommonItem();

        // 抽取祝福
        List<AltarBlessing> blessingPool = new List<AltarBlessing> { AltarBlessing.BlockBossAbility };
        if (!gm.refillItemsOnBattleStart)
        {
            blessingPool.Add(AltarBlessing.RefillItemsOnBattleStart);
        }

        currentAltarBlessing = blessingPool[Random.Range(0, blessingPool.Count)];

        string curseDesc = GetAltarCurseDescription(currentAltarCurse, altarForbiddenItem);
        string blessingDesc = GetAltarBlessingDescription(currentAltarBlessing);

        GetUIManager()?.ShowEvent();

        if (eventTitleText != null)
            eventTitleText.text = "血墨祭壇";

        if (eventDescText != null)
            eventDescText.text =
                $"陰暗祭壇浮現一紙等價交換的契約：\n\n【限制】{curseDesc}\n【祝福】{blessingDesc}\n\n是否接受這份契約？";

        if (optionAText != null)
            optionAText.text = "接受契約（獲得祝福並承擔限制）";

        if (optionBText != null)
            optionBText.text = "放棄離開";

        if (optionAButton != null)
            optionAButton.interactable = true;

        if (optionBButton != null)
            optionBButton.interactable = true;
    }

    private void OpenOasis()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        GetUIManager()?.ShowEvent();

        if (eventTitleText != null)
            eventTitleText.text = "幽暗綠洲";

        if (eventDescText != null)
            eventDescText.text =
                $"霧氣散去，一張無人看守的舊牌桌靜靜佇立在微光之下。\n你可以在此喘息片刻，回復 1 點生命值。\n\n（目前生命：{gm.PlayerHP} / {gm.MaxPlayerHP}）";

        if (optionAText != null)
            optionAText.text = gm.PlayerHP < gm.MaxPlayerHP
                ? "休息回復 1 點生命值"
                : "生命已滿（稍微歇息）";

        if (optionBText != null)
            optionBText.text = "直接離開";

        if (optionAButton != null)
            optionAButton.interactable = true;

        if (optionBButton != null)
            optionBButton.interactable = true;
    }

    private void OnEventOptionAClicked()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        if (currentLocation == LocationType.Altar)
        {
            ApplyAltarContract(gm);
            LeaveCurrentLocation();
        }
        else if (currentLocation == LocationType.Oasis)
        {
            gm.ModifyPlayerHP(+1);
            LeaveCurrentLocation();
        }
    }

    private void OnEventOptionBClicked()
    {
        LeaveCurrentLocation();
    }

    private void ApplyAltarContract(GameManager gm)
    {
        switch (currentAltarCurse)
        {
            case AltarCurse.ForbidHighCardWin:
                gm.forbidHighCardWin = true;
                break;

            case AltarCurse.ReduceMaxHpToOne:
                gm.SetMaxPlayerHP(1);
                break;

            case AltarCurse.ForbidSpecificItem:
                gm.hasForbiddenItemType = true;
                gm.forbiddenItemType = altarForbiddenItem;
                break;
        }

        switch (currentAltarBlessing)
        {
            case AltarBlessing.RefillItemsOnBattleStart:
                gm.refillItemsOnBattleStart = true;
                break;

            case AltarBlessing.BlockBossAbility:
                gm.blockBossAbilityCount += 1;
                break;
        }

        gm.RefreshTopBar();
    }

    private static string GetAltarCurseDescription(AltarCurse curse, ItemType forbiddenItem)
    {
        return curse switch
        {
            AltarCurse.ForbidHighCardWin => "無法靠「高牌」獲勝（以高牌比贏仍算落敗）",
            AltarCurse.ReduceMaxHpToOne => "最大生命上限降為 1",
            AltarCurse.ForbidSpecificItem => $"本輪無法再使用【{ItemData.GetName(forbiddenItem)}】",
            _ => string.Empty
        };
    }

    private static string GetAltarBlessingDescription(AltarBlessing blessing)
    {
        return blessing switch
        {
            AltarBlessing.RefillItemsOnBattleStart => "每場 Boss 戰開局時隨機補滿道具欄",
            AltarBlessing.BlockBossAbility => "每場戰鬥可自動阻擋 1 次 Boss「墨」的能力",
            _ => string.Empty
        };
    }

    #endregion

    private void LeaveCurrentLocation()
    {
        GameManager gm = GetGameManager();
        if (gm != null)
        {
            gm.ProceedToNextBossEncounter();
        }
    }

    private int GetSlotCount()
    {
        int count = 3;
        if (slotNameTexts != null) count = Mathf.Min(count, slotNameTexts.Length);
        if (slotDescTexts != null) count = Mathf.Min(count, slotDescTexts.Length);
        if (slotPriceTexts != null) count = Mathf.Min(count, slotPriceTexts.Length);
        if (slotButtons != null) count = Mathf.Min(count, slotButtons.Length);
        return count;
    }

    private void SetSlotEmpty(int index, string emptyLabel)
    {
        if (slotNameTexts != null && index < slotNameTexts.Length && slotNameTexts[index] != null)
            slotNameTexts[index].text = emptyLabel;

        if (slotDescTexts != null && index < slotDescTexts.Length && slotDescTexts[index] != null)
            slotDescTexts[index].text = string.Empty;

        if (slotPriceTexts != null && index < slotPriceTexts.Length && slotPriceTexts[index] != null)
            slotPriceTexts[index].text = "—";

        if (slotButtons != null && index < slotButtons.Length && slotButtons[index] != null)
            slotButtons[index].interactable = false;

        if (slotButtonLabels != null && index < slotButtonLabels.Length && slotButtonLabels[index] != null)
            slotButtonLabels[index].text = "—";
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
