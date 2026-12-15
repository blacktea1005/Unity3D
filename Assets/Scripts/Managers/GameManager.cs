using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    private enum ItemTargetMode
    {
        None,
        SleeveCard_SelectPlayerCard,
        CardShifterClip_SelectPlayerCard,
        CardShifterClip_SelectCommunityCard,
        RubbingPaper_SelectSourceCard,
        RubbingPaper_SelectTargetCommunity,
        Scissors_SelectCommunityCard,
        InkCloth_SelectInkedCard,
        InkCloth_SelectTargetCard,
        InkCloth_AdjustRank
    }

    private class CommunitySlot
    {
        public Card Card;
        public bool IsInked;
        public bool IsLocked;
        public bool IsTemporaryCopy;
        public bool IsRemoved;
    }

    [Header("Core References")]
    [SerializeField] private UIManager uiManager;

    [Header("Battle Card UIs")]
    [SerializeField] private CardUI[] bossCardUIs = new CardUI[2];
    [SerializeField] private CardUI[] communityCardUIs = new CardUI[5];
    [SerializeField] private CardUI[] playerCardUIs = new CardUI[2];

    [Header("Battle Action Controls")]
    [SerializeField] private Button showdownButton;
    [SerializeField] private Button[] itemSlotButtons = new Button[4];
    [SerializeField] private TMP_Text[] itemSlotTexts = new TMP_Text[4];

    [Header("Ink Cloth (+1 / -1) & Cancel Controls")]
    [SerializeField] private GameObject inkClothAdjustPanel;
    [SerializeField] private Button rankPlusButton;
    [SerializeField] private Button rankMinusButton;
    [SerializeField] private Button cancelItemButton;
    [SerializeField] private TMP_Text inkClothHintText;

    [Header("Rules & Timing")]
    [SerializeField] private int defaultMaxPlayerHP = 2;
    [SerializeField] private int bossMaxHP = 2;
    [SerializeField] private int maxInventorySize = 4;
    [SerializeField] private int bossClearGoldReward = 8;
    [SerializeField] private float abilityResolveDelay = 1.1f;
    [SerializeField] private float showdownResultDelay = 2.2f;

    // 玩家局內狀態
    private int playerHP = 2;
    private int maxPlayerHP = 2;
    private int gold = 0;
    private readonly List<ItemInstance> inventory = new List<ItemInstance>();
    private int inkEncounterCount = 1; // 1 ~ 3（三次相遇）
    private bool hasDroppedInkCloth = false;

    // 祭壇詛咒／祝福狀態旗標（供祭壇系統直接串接）
    public bool forbidHighCardWin = false;
    public bool hasForbiddenItemType = false;
    public ItemType forbiddenItemType = ItemType.DealersBell;
    public int blockBossAbilityCount = 0;
    public bool refillItemsOnBattleStart = false;

    // 戰鬥暫存狀態
    private Deck deck;
    private readonly List<Card> bossHand = new List<Card>(2);
    private readonly List<Card> playerHand = new List<Card>(2);
    private readonly CommunitySlot[] communitySlots = new CommunitySlot[5];

    private int bossHP;
    private int remainingBossAbilityBlocks;
    private bool isPlayerTurn;
    private bool isResolvingShowdown;
    private Coroutine battleRoutine;

    // 道具目標選取狀態
    private ItemTargetMode targetMode = ItemTargetMode.None;
    private int pendingItemSlotIndex = -1;
    private ItemInstance pendingItemInstance;
    private int selectedPlayerIdx = -1;
    private int selectedSourceCommunityIdx = -1;
    private bool inkClothTargetIsPlayerCard;
    private int inkClothTargetIndex = -1;
    private int inkClothRemainingSteps;
    private bool inkClothConsumed;

    // 供地圖與四種地點（商店、祭壇、鐵匠、綠洲）串接的事件
    public event Action OnRunStartedEvent;
    public event Action<int> OnBossDefeatedEvent;

    public int PlayerHP => playerHP;
    public int MaxPlayerHP => maxPlayerHP;
    public int Gold => gold;
    public int InkEncounterCount => inkEncounterCount;
    public int MaxInventorySize => maxInventorySize;
    public IReadOnlyList<ItemInstance> Inventory => inventory;
    public bool IsInventoryFull => inventory.Count >= maxInventorySize;
    public UIManager UIManager => uiManager;

    private const int TotalEncounters = 3;
    private const string InkOpeningQuote =
        "「你有兩條命，我也有兩條。你我各拿兩張，桌上翻五張。有什麼想動的手腳，就在開牌以前動。」";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        deck = new Deck();

        for (int i = 0; i < communitySlots.Length; i++)
        {
            communitySlots[i] = new CommunitySlot();
        }

        BindUIEvents();
    }

    private void Start()
    {
        SetInkClothControlsVisible(false);
        RefreshTopBar();
        RefreshItemBarUI();

        if (uiManager != null)
        {
            uiManager.ShowStartMenu();
        }
    }

    private void OnDestroy()
    {
        UnbindUIEvents();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void BindUIEvents()
    {
        if (showdownButton != null)
        {
            showdownButton.onClick.AddListener(OnShowdownButtonClicked);
        }

        if (rankPlusButton != null)
        {
            rankPlusButton.onClick.AddListener(() => OnInkClothAdjustClicked(+1));
        }

        if (rankMinusButton != null)
        {
            rankMinusButton.onClick.AddListener(() => OnInkClothAdjustClicked(-1));
        }

        if (cancelItemButton != null)
        {
            cancelItemButton.onClick.AddListener(CancelPendingItemAction);
        }

        if (itemSlotButtons != null)
        {
            for (int i = 0; i < itemSlotButtons.Length; i++)
            {
                int slotIdx = i;
                if (itemSlotButtons[i] != null)
                {
                    itemSlotButtons[i].onClick.AddListener(() => OnItemSlotClicked(slotIdx));
                }
            }
        }

        if (playerCardUIs != null)
        {
            for (int i = 0; i < playerCardUIs.Length; i++)
            {
                if (playerCardUIs[i] != null)
                {
                    playerCardUIs[i].OnCardClicked += OnPlayerCardClicked;
                }
            }
        }

        if (communityCardUIs != null)
        {
            for (int i = 0; i < communityCardUIs.Length; i++)
            {
                if (communityCardUIs[i] != null)
                {
                    communityCardUIs[i].OnCardClicked += OnCommunityCardClicked;
                }
            }
        }
    }

    private void UnbindUIEvents()
    {
        if (showdownButton != null)
        {
            showdownButton.onClick.RemoveListener(OnShowdownButtonClicked);
        }

        if (rankPlusButton != null)
        {
            rankPlusButton.onClick.RemoveAllListeners();
        }

        if (rankMinusButton != null)
        {
            rankMinusButton.onClick.RemoveAllListeners();
        }

        if (cancelItemButton != null)
        {
            cancelItemButton.onClick.RemoveListener(CancelPendingItemAction);
        }

        if (itemSlotButtons != null)
        {
            for (int i = 0; i < itemSlotButtons.Length; i++)
            {
                if (itemSlotButtons[i] != null)
                {
                    itemSlotButtons[i].onClick.RemoveAllListeners();
                }
            }
        }

        if (playerCardUIs != null)
        {
            for (int i = 0; i < playerCardUIs.Length; i++)
            {
                if (playerCardUIs[i] != null)
                {
                    playerCardUIs[i].OnCardClicked -= OnPlayerCardClicked;
                }
            }
        }

        if (communityCardUIs != null)
        {
            for (int i = 0; i < communityCardUIs.Length; i++)
            {
                if (communityCardUIs[i] != null)
                {
                    communityCardUIs[i].OnCardClicked -= OnCommunityCardClicked;
                }
            }
        }
    }

    #region Public Run / Economy / Altar APIs

    /// <summary>
    /// 開始新一輪遊戲（重設血量、金幣、道具、祭壇狀態與遭遇次數）。
    /// </summary>
    public void StartNewRun()
    {
        StopBattleRoutineIfRunning();

        maxPlayerHP = defaultMaxPlayerHP;
        playerHP = maxPlayerHP;
        gold = 0;
        inkEncounterCount = 1;
        hasDroppedInkCloth = false;

        // 重設祭壇詛咒與祝福
        forbidHighCardWin = false;
        hasForbiddenItemType = false;
        blockBossAbilityCount = 0;
        refillItemsOnBattleStart = false;

        // 開局配發 2 件基礎道具供第一場即可體驗動手腳
        inventory.Clear();
        inventory.Add(new ItemInstance(ItemType.SleeveCard));
        inventory.Add(new ItemInstance(ItemType.UnderTableMirror));

        ResetItemTargetState();
        RefreshTopBar();
        RefreshItemBarUI();

        if (OnRunStartedEvent != null)
        {
            OnRunStartedEvent.Invoke();
        }
        else
        {
            StartInkBattle(1);
        }
    }

    /// <summary>
    /// 開始與 Boss「墨」的第 encounterNumber 次相遇戰鬥（1～3）。
    /// </summary>
    public void StartInkBattle(int encounterNumber)
    {
        StopBattleRoutineIfRunning();

        inkEncounterCount = Mathf.Clamp(encounterNumber, 1, TotalEncounters);
        bossHP = bossMaxHP;
        remainingBossAbilityBlocks = blockBossAbilityCount;

        // 祭壇祝福：開戰時隨機補滿道具
        if (refillItemsOnBattleStart)
        {
            while (inventory.Count < maxInventorySize)
            {
                inventory.Add(new ItemInstance(ItemData.GetRandomCommonItem()));
            }
        }

        if (uiManager != null)
        {
            uiManager.ShowBattle();
            uiManager.UpdateBossInfo($"墨（第 {inkEncounterCount} 次相遇）", bossHP, bossMaxHP);
            uiManager.UpdateIntentDesc(GetInkEncounterAbilitySummary(inkEncounterCount));
        }

        RefreshTopBar();
        StartNewHand(isFirstHandOfBattle: true);
    }

    /// <summary>
    /// 供地點（商店／祭壇／鐵匠／綠洲）結束後呼叫，進入下一輪 Boss「墨」戰鬥。
    /// </summary>
    public void ProceedToNextBossEncounter()
    {
        int nextEncounter = Mathf.Min(inkEncounterCount + 1, TotalEncounters);
        StartInkBattle(nextEncounter);
    }

    public void ModifyPlayerHP(int delta)
    {
        playerHP = Mathf.Clamp(playerHP + delta, 0, maxPlayerHP);
        RefreshTopBar();

        if (!isResolvingShowdown && playerHP <= 0)
        {
            StopBattleRoutineIfRunning();
            uiManager?.ShowResult(false);
        }
    }

    public void SetMaxPlayerHP(int newMaxHP)
    {
        maxPlayerHP = Mathf.Max(1, newMaxHP);
        playerHP = Mathf.Clamp(playerHP, 0, maxPlayerHP);
        RefreshTopBar();
    }

    public void ModifyGold(int delta)
    {
        gold = Mathf.Max(0, gold + delta);
        RefreshTopBar();
    }

    public bool CanAfford(int cost)
    {
        return gold >= cost;
    }

    public bool TryAddItem(ItemType type, bool isUpgraded = false)
    {
        return TryAddItem(new ItemInstance(type, isUpgraded));
    }

    public bool TryAddItem(ItemInstance item)
    {
        if (item == null || inventory.Count >= maxInventorySize)
        {
            return false;
        }

        inventory.Add(item);
        RefreshItemBarUI();
        return true;
    }

    public bool RemoveItemAt(int index)
    {
        if (index < 0 || index >= inventory.Count)
        {
            return false;
        }

        inventory.RemoveAt(index);
        RefreshItemBarUI();
        return true;
    }

    public bool TryUpgradeItem(int index)
    {
        if (index < 0 || index >= inventory.Count || inventory[index].IsUpgraded)
        {
            return false;
        }

        inventory[index].IsUpgraded = true;
        RefreshItemBarUI();
        return true;
    }

    public void RefreshTopBar()
    {
        uiManager?.UpdateTopBar(playerHP, maxPlayerHP, gold, inkEncounterCount, TotalEncounters);
    }

    #endregion

    #region Battle Hand Flow & Ink Opening Abilities

    private void StartNewHand(bool isFirstHandOfBattle)
    {
        deck.ResetAndShuffle();

        bossHand.Clear();
        playerHand.Clear();
        bossHand.AddRange(deck.DrawCards(2));
        playerHand.AddRange(deck.DrawCards(2));

        for (int i = 0; i < communitySlots.Length; i++)
        {
            communitySlots[i].Card = deck.DrawCard();
            communitySlots[i].IsInked = false;
            communitySlots[i].IsLocked = false;
            communitySlots[i].IsTemporaryCopy = false;
            communitySlots[i].IsRemoved = false;
        }

        ResetItemTargetState();
        isResolvingShowdown = false;
        isPlayerTurn = true;

        // 1. 顯示基本牌面
        for (int i = 0; i < bossCardUIs.Length && i < bossHand.Count; i++)
        {
            if (bossCardUIs[i] != null)
            {
                bossCardUIs[i].Setup(bossHand[i], faceUp: false);
                bossCardUIs[i].SetInteractable(false);
            }
        }

        for (int i = 0; i < playerCardUIs.Length && i < playerHand.Count; i++)
        {
            if (playerCardUIs[i] != null)
            {
                playerCardUIs[i].Setup(playerHand[i], faceUp: true);
            }
        }

        RefreshAllCommunityCardUIs();

        // 2. Boss「墨」開場能力（墨蝕 / 追視）
        string openingAbilityMsg = ApplyInkOpeningAbilities();

        RefreshAllCommunityCardUIs();
        UpdatePlayerHandRankPreview();

        if (uiManager != null)
        {
            uiManager.UpdateBossInfo($"墨（第 {inkEncounterCount} 次相遇）", bossHP, bossMaxHP);
            uiManager.UpdateIntentDesc(GetInkEncounterAbilitySummary(inkEncounterCount));

            if (isFirstHandOfBattle && inkEncounterCount == 1)
            {
                uiManager.UpdatePhaseMsg($"{InkOpeningQuote}\n{openingAbilityMsg}");
            }
            else
            {
                uiManager.UpdatePhaseMsg($"{openingAbilityMsg} 請使用道具動手腳，或按「開牌」。");
            }
        }

        UpdateInteractionStates();
    }

    private string ApplyInkOpeningAbilities()
    {
        List<string> logs = new List<string>();

        // 第 1 次相遇起：墨蝕（隨機 2 張公開牌蓋上墨汁）
        if (inkEncounterCount >= 1)
        {
            if (TryConsumeBossAbilityBlock())
            {
                logs.Add("【祭壇祝福】阻擋了墨的【墨蝕】！");
            }
            else
            {
                List<int> indices = new List<int> { 0, 1, 2, 3, 4 };
                ShuffleList(indices);

                communitySlots[indices[0]].IsInked = true;
                communitySlots[indices[1]].IsInked = true;
                logs.Add("墨發動【墨蝕】，將 2 張公開牌蓋上了墨汁。");
            }
        }

        // 第 2 次相遇起：追視（盯住 1 張可見未沾墨的公開牌鎖定）
        if (inkEncounterCount >= 2)
        {
            if (TryConsumeBossAbilityBlock())
            {
                logs.Add("【祭壇祝福】阻擋了墨的【追視】！");
            }
            else
            {
                List<int> visibleIndices = new List<int>();
                for (int i = 0; i < communitySlots.Length; i++)
                {
                    if (!communitySlots[i].IsRemoved && !communitySlots[i].IsInked)
                    {
                        visibleIndices.Add(i);
                    }
                }

                if (visibleIndices.Count > 0)
                {
                    int lockIdx = visibleIndices[UnityEngine.Random.Range(0, visibleIndices.Count)];
                    communitySlots[lockIdx].IsLocked = true;
                    logs.Add($"墨發動【追視】，鎖定了第 {lockIdx + 1} 張公開牌。");
                }
            }
        }

        return string.Join(" ", logs);
    }

    private bool TryConsumeBossAbilityBlock()
    {
        if (remainingBossAbilityBlocks > 0)
        {
            remainingBossAbilityBlocks--;
            return true;
        }

        return false;
    }

    private void RefreshAllCommunityCardUIs()
    {
        for (int i = 0; i < communityCardUIs.Length && i < communitySlots.Length; i++)
        {
            RefreshCommunityCardUI(i);
        }
    }

    private void RefreshCommunityCardUI(int index)
    {
        if (index < 0 || index >= communityCardUIs.Length || communityCardUIs[index] == null)
        {
            return;
        }

        CommunitySlot slot = communitySlots[index];
        CardUI ui = communityCardUIs[index];

        if (slot.IsRemoved)
        {
            ui.SetRemoved(true);
            return;
        }

        ui.Setup(slot.Card, faceUp: true);
        ui.SetInked(slot.IsInked);
        ui.SetLocked(slot.IsLocked);
        ui.SetTemporaryCopy(slot.IsTemporaryCopy);
    }

    private void UpdatePlayerHandRankPreview()
    {
        if (uiManager == null || playerHand.Count < 2)
        {
            return;
        }

        List<Card> visibleCommunity = new List<Card>(5);
        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot slot = communitySlots[i];
            if (!slot.IsRemoved && !slot.IsInked && slot.Card != null)
            {
                visibleCommunity.Add(slot.Card);
            }
        }

        if (playerHand.Count + visibleCommunity.Count < 5)
        {
            uiManager.UpdateHandRank("目前可見牌型：牌數不足（尚有墨汁牌）");
            return;
        }

        HandResult preview = HandEvaluator.EvaluateHoldEm(playerHand, visibleCommunity);
        uiManager.UpdateHandRank(preview);
    }

    private int GetActiveCommunityCount()
    {
        int count = 0;
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].Card != null)
            {
                count++;
            }
        }

        return count;
    }

    #endregion

    #region 7-Item Interactive Flow

    private void OnItemSlotClicked(int slotIndex)
    {
        if (!isPlayerTurn || isResolvingShowdown)
        {
            return;
        }

        if (slotIndex < 0 || slotIndex >= inventory.Count)
        {
            return;
        }

        // 若正在調整已消耗的擦拭布第 2 格，先忽略點其他道具
        if (targetMode == ItemTargetMode.InkCloth_AdjustRank && inkClothConsumed)
        {
            uiManager?.UpdatePhaseMsg("請先完成【墨的擦拭布】的點數調整，或按取消結束調整。");
            return;
        }

        // 再次點擊同一個尚未執行的道具格 -> 取消選取
        if (targetMode != ItemTargetMode.None && pendingItemSlotIndex == slotIndex)
        {
            CancelPendingItemAction();
            return;
        }

        ItemInstance item = inventory[slotIndex];

        // 祭壇詛咒：禁止使用特定類型道具
        if (hasForbiddenItemType && item.Type == forbiddenItemType)
        {
            uiManager?.UpdatePhaseMsg($"【祭壇詛咒】本輪禁止使用【{ItemData.GetName(forbiddenItemType)}】！");
            return;
        }

        // 切換道具前先清掉上一次未執行的選取狀態
        ResetItemTargetState();

        switch (item.Type)
        {
            case ItemType.DealersBell:
                ExecuteDealersBell(slotIndex, item);
                break;

            case ItemType.UnderTableMirror:
                ExecuteUnderTableMirror(slotIndex, item);
                break;

            case ItemType.SleeveCard:
                BeginTargetMode(slotIndex, item, ItemTargetMode.SleeveCard_SelectPlayerCard,
                    $"【{item.GetDisplayName()}】請點選 1 張自己的手牌丟棄並重抽。");
                break;

            case ItemType.CardShifterClip:
                BeginTargetMode(slotIndex, item, ItemTargetMode.CardShifterClip_SelectPlayerCard,
                    $"【{item.GetDisplayName()}】步驟 1/2：請點選 1 張自己的手牌。");
                break;

            case ItemType.RubbingPaper:
                BeginTargetMode(slotIndex, item, ItemTargetMode.RubbingPaper_SelectSourceCard,
                    $"【{item.GetDisplayName()}】步驟 1/2：請點選來源牌（自己手牌或可見公開牌）。");
                break;

            case ItemType.Scissors:
                if (GetActiveCommunityCount() <= 4)
                {
                    uiManager?.UpdatePhaseMsg("桌上公開牌已剩 4 張，本手無法再使用【碎牌剪】！");
                    return;
                }
                BeginTargetMode(slotIndex, item, ItemTargetMode.Scissors_SelectCommunityCard,
                    $"【{item.GetDisplayName()}】請點選 1 張未鎖定的公開牌直接剪除。");
                break;

            case ItemType.InkCloth:
                HandleInkClothSelected(slotIndex, item);
                break;
        }
    }

    private void BeginTargetMode(int slotIndex, ItemInstance item, ItemTargetMode mode, string promptMessage)
    {
        pendingItemSlotIndex = slotIndex;
        pendingItemInstance = item;
        targetMode = mode;

        uiManager?.UpdatePhaseMsg(promptMessage);
        UpdateInteractionStates();
    }

    private void HandleInkClothSelected(int slotIndex, ItemInstance item)
    {
        // 優先效果：場上有被墨汁蓋住的公開牌時，執行擦除墨汁功能
        if (HasAnyInkedCommunityCard())
        {
            if (item.IsUpgraded)
            {
                // 鐵匠升級效果：直接擦除場上所有公開牌的墨汁
                int erasedCount = 0;
                for (int i = 0; i < communitySlots.Length; i++)
                {
                    if (!communitySlots[i].IsRemoved && communitySlots[i].IsInked)
                    {
                        communitySlots[i].IsInked = false;
                        if (i < communityCardUIs.Length && communityCardUIs[i] != null)
                        {
                            communityCardUIs[i].SetInked(false);
                        }
                        erasedCount++;
                    }
                }

                inventory.RemoveAt(slotIndex);
                UpdatePlayerHandRankPreview();
                uiManager?.UpdatePhaseMsg($"使用【{item.GetDisplayName()}】！一次擦除了場上所有 {erasedCount} 張公開牌的墨汁！");
                UpdateInteractionStates();
                return;
            }

            BeginTargetMode(
                slotIndex,
                item,
                ItemTargetMode.InkCloth_SelectInkedCard,
                $"【{item.GetDisplayName()}】請點選場上 1 張沾有墨汁的公開牌，將墨汁擦除並顯示原牌面。");
            return;
        }

        // 備用效果：場上完全沒有墨汁牌時，改為調整 1 張可見未鎖定牌的點數（+1 / -1）
        // 若 inkClothAdjustPanel 未在 Inspector 綁定，安全略過備用面板避免報錯
        if (inkClothAdjustPanel == null || rankPlusButton == null || rankMinusButton == null)
        {
            uiManager?.UpdatePhaseMsg("場上已無墨汁牌，且未綁定點數調整面板，已略過【墨的擦拭布】備用效果。");
            return;
        }

        BeginTargetMode(
            slotIndex,
            item,
            ItemTargetMode.InkCloth_SelectTargetCard,
            $"【{item.GetDisplayName()}（備用效果）】場上已無墨汁，請點選 1 張可見且未鎖定的牌調整點數（+1 / -1）。");
    }

    private void ExecuteDealersBell(int slotIndex, ItemInstance item)
    {
        int keptLockedCount = 0;
        List<int> redealtIndices = new List<int>(5);

        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (communitySlots[i].IsLocked && !communitySlots[i].IsRemoved)
            {
                keptLockedCount++;
                continue;
            }

            communitySlots[i].Card = deck.DrawCard();
            communitySlots[i].IsInked = false;
            communitySlots[i].IsLocked = false;
            communitySlots[i].IsTemporaryCopy = false;
            communitySlots[i].IsRemoved = false;
            redealtIndices.Add(i);
        }

        string extraLog = string.Empty;
        if (item.IsUpgraded && playerHand.Count > 0 && redealtIndices.Count > 0)
        {
            Suit targetSuit = playerHand[UnityEngine.Random.Range(0, playerHand.Count)].Suit;
            bool alreadyHasSuit = redealtIndices.Any(idx => communitySlots[idx].Card.Suit == targetSuit);

            if (!alreadyHasSuit)
            {
                int replaceSlot = redealtIndices[0];
                Card guaranteed = DrawMatchingSuitOrKeep(targetSuit, communitySlots[replaceSlot].Card);
                communitySlots[replaceSlot].Card = guaranteed;
            }

            extraLog = $"（強化保底同花色 {new Card(targetSuit, Rank.Ace).GetSuitSymbol()}！）";
        }

        inventory.RemoveAt(slotIndex);
        RefreshAllCommunityCardUIs();
        UpdatePlayerHandRankPreview();

        string lockedNote = keptLockedCount > 0 ? "（被【追視】鎖定的牌保留不動）" : string.Empty;
        uiManager?.UpdatePhaseMsg($"使用【{item.GetDisplayName()}】！已重發公開牌並洗淨墨汁{lockedNote}。{extraLog}");
        UpdateInteractionStates();
    }

    private Card DrawMatchingSuitOrKeep(Suit targetSuit, Card fallback)
    {
        int attempts = Mathf.Min(12, deck.RemainingCount);
        for (int i = 0; i < attempts; i++)
        {
            Card candidate = deck.DrawCard();
            if (candidate.Suit == targetSuit)
            {
                return candidate;
            }
        }

        // 若牌堆暫時未抽到目標花色，直接將該牌花色轉化為保底花色
        return new Card(targetSuit, fallback.Rank);
    }

    private void ExecuteUnderTableMirror(int slotIndex, ItemInstance item)
    {
        List<int> hiddenIndices = new List<int>(2);
        for (int i = 0; i < bossCardUIs.Length && i < bossHand.Count; i++)
        {
            if (bossCardUIs[i] != null && !bossCardUIs[i].IsFaceUp)
            {
                hiddenIndices.Add(i);
            }
        }

        if (hiddenIndices.Count == 0)
        {
            uiManager?.UpdatePhaseMsg("墨的手牌已全數公開，無需使用【桌底鏡】！");
            return;
        }

        int revealCount = item.IsUpgraded ? Mathf.Min(2, hiddenIndices.Count) : 1;
        ShuffleList(hiddenIndices);

        List<string> revealedNames = new List<string>();
        for (int i = 0; i < revealCount; i++)
        {
            int idx = hiddenIndices[i];
            bossCardUIs[idx].SetFaceUp(true);
            revealedNames.Add(bossHand[idx].ToString());
        }

        inventory.RemoveAt(slotIndex);
        uiManager?.UpdatePhaseMsg($"使用【{item.GetDisplayName()}】！窺見墨的手牌：{string.Join("、", revealedNames)}");
        UpdateInteractionStates();
    }

    private void OnPlayerCardClicked(CardUI clickedCard)
    {
        if (!isPlayerTurn || isResolvingShowdown || targetMode == ItemTargetMode.None)
        {
            return;
        }

        int idx = Array.IndexOf(playerCardUIs, clickedCard);
        if (idx < 0 || idx >= playerHand.Count)
        {
            return;
        }

        switch (targetMode)
        {
            case ItemTargetMode.SleeveCard_SelectPlayerCard:
            {
                Card newCard = deck.DrawCard();
                if (pendingItemInstance.IsUpgraded)
                {
                    Card secondDraw = deck.DrawCard();
                    if ((int)secondDraw.Rank > (int)newCard.Rank)
                    {
                        newCard = secondDraw;
                    }
                }

                string itemName = pendingItemInstance.GetDisplayName();
                playerHand[idx] = newCard;
                playerCardUIs[idx].Setup(newCard, faceUp: true);
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已將第 {idx + 1} 張手牌替換為 {newCard}。");
                break;
            }

            case ItemTargetMode.CardShifterClip_SelectPlayerCard:
                ClearAllCardSelections();
                selectedPlayerIdx = idx;
                playerCardUIs[idx].SetSelected(true);
                targetMode = ItemTargetMode.CardShifterClip_SelectCommunityCard;
                uiManager?.UpdatePhaseMsg($"【{pendingItemInstance.GetDisplayName()}】步驟 2/2：請點選場上 1 張未鎖定的公開牌進行互換。");
                UpdateInteractionStates();
                break;

            case ItemTargetMode.RubbingPaper_SelectSourceCard:
                ClearAllCardSelections();
                selectedPlayerIdx = idx;
                selectedSourceCommunityIdx = -1;
                playerCardUIs[idx].SetSelected(true);
                targetMode = ItemTargetMode.RubbingPaper_SelectTargetCommunity;
                uiManager?.UpdatePhaseMsg($"【{pendingItemInstance.GetDisplayName()}】步驟 2/2：請點選 1 張未鎖定的公開牌位覆蓋為 {playerHand[idx]}（臨時牌）。");
                UpdateInteractionStates();
                break;

            case ItemTargetMode.InkCloth_SelectTargetCard:
                BeginInkClothAdjust(isPlayerCard: true, idx: idx);
                break;
        }
    }

    private void OnCommunityCardClicked(CardUI clickedCard)
    {
        if (!isPlayerTurn || isResolvingShowdown || targetMode == ItemTargetMode.None)
        {
            return;
        }

        int idx = Array.IndexOf(communityCardUIs, clickedCard);
        if (idx < 0 || idx >= communitySlots.Length)
        {
            return;
        }

        CommunitySlot slot = communitySlots[idx];

        if (slot.IsRemoved)
        {
            uiManager?.UpdatePhaseMsg("該公開牌位已被剪除，無法互動！");
            return;
        }

        switch (targetMode)
        {
            case ItemTargetMode.CardShifterClip_SelectCommunityCard:
            {
                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法移走！");
                    return;
                }

                if (slot.IsInked && !pendingItemInstance.IsUpgraded)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法被【移牌夾】指定！");
                    return;
                }

                Card handCard = playerHand[selectedPlayerIdx];
                Card boardCard = slot.Card;

                playerHand[selectedPlayerIdx] = boardCard;
                slot.Card = handCard;
                slot.IsInked = false;
                slot.IsTemporaryCopy = false;

                playerCardUIs[selectedPlayerIdx].Setup(boardCard, faceUp: true);
                RefreshCommunityCardUI(idx);

                string itemName = pendingItemInstance.GetDisplayName();
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已將手牌 {handCard} 與場上 {boardCard} 互換。");
                break;
            }

            case ItemTargetMode.RubbingPaper_SelectSourceCard:
                if (slot.IsInked)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌看不清花色點數，無法作為拓印來源！");
                    return;
                }

                ClearAllCardSelections();
                selectedPlayerIdx = -1;
                selectedSourceCommunityIdx = idx;
                communityCardUIs[idx].SetSelected(true);
                targetMode = ItemTargetMode.RubbingPaper_SelectTargetCommunity;
                uiManager?.UpdatePhaseMsg($"【{pendingItemInstance.GetDisplayName()}】步驟 2/2：請點選另 1 張未鎖定的公開牌位覆蓋為 {slot.Card}（臨時牌）。");
                UpdateInteractionStates();
                break;

            case ItemTargetMode.RubbingPaper_SelectTargetCommunity:
            {
                if (selectedSourceCommunityIdx == idx)
                {
                    uiManager?.UpdatePhaseMsg("請選擇與來源不同的公開牌位！");
                    return;
                }

                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法覆蓋！");
                    return;
                }

                if (slot.IsInked && !pendingItemInstance.IsUpgraded)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法直接以【拓印紙】覆蓋！");
                    return;
                }

                Card sourceCard = selectedPlayerIdx >= 0
                    ? playerHand[selectedPlayerIdx]
                    : communitySlots[selectedSourceCommunityIdx].Card;

                slot.Card = new Card(sourceCard.Suit, sourceCard.Rank);
                slot.IsInked = false;
                slot.IsTemporaryCopy = true;

                RefreshCommunityCardUI(idx);

                string itemName = pendingItemInstance.GetDisplayName();
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已將第 {idx + 1} 張公開牌拓印為臨時牌 {slot.Card}（結算後消失）。");
                break;
            }

            case ItemTargetMode.Scissors_SelectCommunityCard:
            {
                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法剪除！");
                    return;
                }

                if (slot.IsInked && !pendingItemInstance.IsUpgraded)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法被【碎牌剪】指定！");
                    return;
                }

                slot.IsRemoved = true;
                slot.Card = null;
                slot.IsInked = false;
                slot.IsTemporaryCopy = false;
                RefreshCommunityCardUI(idx);

                string itemName = pendingItemInstance.GetDisplayName();
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已剪除第 {idx + 1} 張公開牌，本手剩餘 {GetActiveCommunityCount()} 張公開牌比牌。");
                break;
            }

            case ItemTargetMode.InkCloth_SelectInkedCard:
            {
                if (!slot.IsInked)
                {
                    uiManager?.UpdatePhaseMsg("這張公開牌沒有沾墨汁，請點選顯示「墨」的公開牌來擦除！");
                    return;
                }

                slot.IsInked = false;
                if (idx < communityCardUIs.Length && communityCardUIs[idx] != null)
                {
                    communityCardUIs[idx].SetInked(false);
                }

                string itemName = pendingItemInstance.GetDisplayName();
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已擦除第 {idx + 1} 張公開牌的墨汁，顯露出 {slot.Card}！");
                break;
            }

            case ItemTargetMode.InkCloth_SelectTargetCard:
                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法擦拭修改！");
                    return;
                }

                if (slot.IsInked)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法以【墨的擦拭布】調整點數！");
                    return;
                }

                BeginInkClothAdjust(isPlayerCard: false, idx: idx);
                break;
        }
    }

    private void BeginInkClothAdjust(bool isPlayerCard, int idx)
    {
        if (inkClothAdjustPanel == null || rankPlusButton == null || rankMinusButton == null)
        {
            ResetItemTargetState();
            uiManager?.UpdatePhaseMsg("未綁定點數調整面板，已略過【墨的擦拭布】備用調整。");
            UpdateInteractionStates();
            return;
        }

        ClearAllCardSelections();
        inkClothTargetIsPlayerCard = isPlayerCard;
        inkClothTargetIndex = idx;
        inkClothRemainingSteps = pendingItemInstance.IsUpgraded ? 2 : 1;
        inkClothConsumed = false;
        targetMode = ItemTargetMode.InkCloth_AdjustRank;

        if (isPlayerCard)
        {
            playerCardUIs[idx].SetSelected(true);
        }
        else
        {
            communityCardUIs[idx].SetSelected(true);
        }

        Card targetCard = GetInkClothTargetCard();
        SetInkClothControlsVisible(true);
        UpdateInkClothAdjustHint($"已選取 {targetCard}，請按「+1」或「-1」調整點數（剩餘可調 {inkClothRemainingSteps} 格）。");
        UpdateInteractionStates();
    }

    private void OnInkClothAdjustClicked(int delta)
    {
        if (!isPlayerTurn || isResolvingShowdown || targetMode != ItemTargetMode.InkCloth_AdjustRank)
        {
            return;
        }

        Card targetCard = GetInkClothTargetCard();
        if (targetCard == null)
        {
            ResetItemTargetState();
            UpdateInteractionStates();
            return;
        }

        int currentRankVal = (int)targetCard.Rank;
        int nextRankVal = currentRankVal + delta;

        if (nextRankVal < (int)Rank.Two || nextRankVal > (int)Rank.Ace)
        {
            string boundMsg = delta > 0 ? "點數已達最大（A），無法再 +1！" : "點數已達最小（2），無法再 -1！";
            UpdateInkClothAdjustHint(boundMsg);
            return;
        }

        string oldText = targetCard.ToString();
        targetCard.Rank = (Rank)nextRankVal;

        if (inkClothTargetIsPlayerCard)
        {
            playerCardUIs[inkClothTargetIndex].Setup(targetCard, faceUp: true);
            playerCardUIs[inkClothTargetIndex].SetSelected(true);
        }
        else
        {
            RefreshCommunityCardUI(inkClothTargetIndex);
            communityCardUIs[inkClothTargetIndex].SetSelected(true);
        }

        // 首次點選 +1/-1 時即消耗該擦身布
        if (!inkClothConsumed && pendingItemSlotIndex >= 0 && pendingItemSlotIndex < inventory.Count)
        {
            inventory.RemoveAt(pendingItemSlotIndex);
            pendingItemSlotIndex = -1;
            inkClothConsumed = true;
        }

        inkClothRemainingSteps--;
        UpdatePlayerHandRankPreview();

        if (inkClothRemainingSteps <= 0)
        {
            string itemName = pendingItemInstance != null ? pendingItemInstance.GetDisplayName() : "墨的擦拭布";
            ResetItemTargetState();
            uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已將 {oldText} 改寫為 {targetCard}。");
            UpdateInteractionStates();
        }
        else
        {
            UpdateInkClothAdjustHint($"已改寫為 {targetCard}！強化效果尚可再調 {inkClothRemainingSteps} 格（或按取消結束）。");
            UpdateInteractionStates();
        }
    }

    private Card GetInkClothTargetCard()
    {
        if (inkClothTargetIndex < 0)
        {
            return null;
        }

        if (inkClothTargetIsPlayerCard)
        {
            return inkClothTargetIndex < playerHand.Count ? playerHand[inkClothTargetIndex] : null;
        }

        return inkClothTargetIndex < communitySlots.Length ? communitySlots[inkClothTargetIndex].Card : null;
    }

    private void ConsumePendingItem()
    {
        if (pendingItemSlotIndex >= 0 && pendingItemSlotIndex < inventory.Count)
        {
            inventory.RemoveAt(pendingItemSlotIndex);
        }

        ResetItemTargetState();
        UpdateInteractionStates();
    }

    public void CancelPendingItemAction()
    {
        if (targetMode == ItemTargetMode.None)
        {
            return;
        }

        bool wasFinishedUpgradedCloth = targetMode == ItemTargetMode.InkCloth_AdjustRank && inkClothConsumed;
        ResetItemTargetState();
        uiManager?.UpdatePhaseMsg(wasFinishedUpgradedCloth ? "已完成【墨的擦拭布+】調整。" : "已取消道具操作。");
        UpdateInteractionStates();
    }

    private void ResetItemTargetState()
    {
        ClearAllCardSelections();
        targetMode = ItemTargetMode.None;
        pendingItemSlotIndex = -1;
        pendingItemInstance = null;
        selectedPlayerIdx = -1;
        selectedSourceCommunityIdx = -1;
        inkClothTargetIndex = -1;
        inkClothRemainingSteps = 0;
        inkClothConsumed = false;
        SetInkClothControlsVisible(false);
    }

    private void ClearAllCardSelections()
    {
        if (playerCardUIs != null)
        {
            for (int i = 0; i < playerCardUIs.Length; i++)
            {
                playerCardUIs[i]?.SetSelected(false);
            }
        }

        if (communityCardUIs != null)
        {
            for (int i = 0; i < communityCardUIs.Length; i++)
            {
                communityCardUIs[i]?.SetSelected(false);
            }
        }
    }

    private void SetInkClothControlsVisible(bool visible)
    {
        if (inkClothAdjustPanel == null)
        {
            return;
        }

        inkClothAdjustPanel.SetActive(visible);

        if (inkClothHintText != null)
        {
            inkClothHintText.gameObject.SetActive(visible);
        }
    }

    private void UpdateInkClothAdjustHint(string message)
    {
        if (inkClothHintText != null)
        {
            inkClothHintText.text = message;
        }

        uiManager?.UpdatePhaseMsg(message);
    }

    private void UpdateInteractionStates()
    {
        bool activeTurn = isPlayerTurn && !isResolvingShowdown;
        bool inTargetMode = targetMode != ItemTargetMode.None;
        bool inAdjustMode = targetMode == ItemTargetMode.InkCloth_AdjustRank;

        if (showdownButton != null)
        {
            showdownButton.interactable = activeTurn && !inTargetMode;
        }

        if (cancelItemButton != null)
        {
            cancelItemButton.gameObject.SetActive(activeTurn && inTargetMode);
            cancelItemButton.interactable = activeTurn && inTargetMode;
        }

        if (inAdjustMode)
        {
            Card targetCard = GetInkClothTargetCard();
            if (rankPlusButton != null)
            {
                rankPlusButton.interactable = activeTurn && targetCard != null && targetCard.Rank < Rank.Ace;
            }

            if (rankMinusButton != null)
            {
                rankMinusButton.interactable = activeTurn && targetCard != null && targetCard.Rank > Rank.Two;
            }
        }

        bool allowPlayerCardClick = activeTurn && (
            targetMode == ItemTargetMode.SleeveCard_SelectPlayerCard ||
            targetMode == ItemTargetMode.CardShifterClip_SelectPlayerCard ||
            targetMode == ItemTargetMode.RubbingPaper_SelectSourceCard ||
            targetMode == ItemTargetMode.InkCloth_SelectTargetCard);

        if (playerCardUIs != null)
        {
            for (int i = 0; i < playerCardUIs.Length; i++)
            {
                playerCardUIs[i]?.SetInteractable(allowPlayerCardClick);
            }
        }

        bool allowCommunityCardClick = activeTurn && (
            targetMode == ItemTargetMode.CardShifterClip_SelectCommunityCard ||
            targetMode == ItemTargetMode.RubbingPaper_SelectSourceCard ||
            targetMode == ItemTargetMode.RubbingPaper_SelectTargetCommunity ||
            targetMode == ItemTargetMode.Scissors_SelectCommunityCard ||
            targetMode == ItemTargetMode.InkCloth_SelectInkedCard ||
            targetMode == ItemTargetMode.InkCloth_SelectTargetCard);

        if (communityCardUIs != null)
        {
            for (int i = 0; i < communityCardUIs.Length && i < communitySlots.Length; i++)
            {
                bool clickable = allowCommunityCardClick && !communitySlots[i].IsRemoved;
                communityCardUIs[i]?.SetInteractable(clickable);
            }
        }

        RefreshItemBarUI();
    }

    private void RefreshItemBarUI()
    {
        if (itemSlotButtons == null || itemSlotTexts == null)
        {
            return;
        }

        bool canClickSlots = isPlayerTurn && !isResolvingShowdown &&
            !(targetMode == ItemTargetMode.InkCloth_AdjustRank && inkClothConsumed);

        int count = Mathf.Min(itemSlotButtons.Length, itemSlotTexts.Length);
        for (int i = 0; i < count; i++)
        {
            bool hasItem = i < inventory.Count;

            if (itemSlotTexts[i] != null)
            {
                if (hasItem)
                {
                    bool isSelectedSlot = i == pendingItemSlotIndex && targetMode != ItemTargetMode.None;
                    itemSlotTexts[i].text = isSelectedSlot
                        ? $"[選中] {inventory[i].GetDisplayName()}"
                        : inventory[i].GetDisplayName();
                }
                else
                {
                    itemSlotTexts[i].text = "空";
                }
            }

            if (itemSlotButtons[i] != null)
            {
                itemSlotButtons[i].interactable = hasItem && canClickSlots;
            }
        }
    }

    #endregion

    #region Showdown, False Visage & Settlement

    private void OnShowdownButtonClicked()
    {
        if (!isPlayerTurn || isResolvingShowdown || targetMode != ItemTargetMode.None)
        {
            return;
        }

        battleRoutine = StartCoroutine(ShowdownCoroutine());
    }

    private IEnumerator ShowdownCoroutine()
    {
        isPlayerTurn = false;
        isResolvingShowdown = true;
        ResetItemTargetState();
        UpdateInteractionStates();

        // 1. 翻開 Boss 2 張手牌
        for (int i = 0; i < bossCardUIs.Length; i++)
        {
            bossCardUIs[i]?.SetFaceUp(true);
        }

        // 2. 第 3 次相遇能力：偽相（比牌前將仍沾墨汁的公開牌換成最利於墨湊三條／對子的牌）
        if (inkEncounterCount >= 3 && HasAnyInkedCommunityCard())
        {
            if (TryConsumeBossAbilityBlock())
            {
                uiManager?.UpdatePhaseMsg("【祭壇祝福】成功阻擋了墨的【偽相】！");
                yield return new WaitForSeconds(abilityResolveDelay);
            }
            else
            {
                int replacedCount = ExecuteInkFalseVisage();
                uiManager?.UpdatePhaseMsg($"墨發動【偽相】！{replacedCount} 張墨汁公開牌化作了墨最渴望的牌！");
                yield return new WaitForSeconds(abilityResolveDelay);
            }
        }

        // 3. 揭開所有仍蓋墨汁的公開牌參與結算
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].IsInked)
            {
                communitySlots[i].IsInked = false;
                RefreshCommunityCardUI(i);
            }
        }

        // 4. 蒐集有效公開牌（4 張或 5 張）並呼叫 HandEvaluator.EvaluateHoldEm 判定牌型
        List<Card> activeCommunity = new List<Card>(5);
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].Card != null)
            {
                activeCommunity.Add(communitySlots[i].Card);
            }
        }

        HandResult playerResult = HandEvaluator.EvaluateHoldEm(playerHand, activeCommunity);
        HandResult bossResult = HandEvaluator.EvaluateHoldEm(bossHand, activeCommunity);
        uiManager?.UpdateHandRank(playerResult);

        int cmp = playerResult.CompareTo(bossResult);
        bool bossLostThisHand = false;

        // 5. 扣血規則（含平手雙方各扣 1 血、以及祭壇「禁止高牌獲勝」詛咒）
        if (cmp > 0 && forbidHighCardWin && playerResult.Rank == HandRank.HighCard)
        {
            playerHP = Mathf.Max(0, playerHP - 1);
            RefreshTopBar();
            uiManager?.UpdatePhaseMsg(
                $"【祭壇詛咒】無法靠高牌獲勝！你（{playerResult.GetRankNameTW()}）仍被判定落敗，生命 -1！");
        }
        else if (cmp > 0)
        {
            bossHP = Mathf.Max(0, bossHP - 1);
            bossLostThisHand = true;
            uiManager?.UpdateBossHP(bossHP, bossMaxHP);
            uiManager?.UpdatePhaseMsg(
                $"你勝出！你（{playerResult.GetRankNameTW()}）擊敗墨（{bossResult.GetRankNameTW()}），墨生命 -1！");
        }
        else if (cmp < 0)
        {
            playerHP = Mathf.Max(0, playerHP - 1);
            RefreshTopBar();
            uiManager?.UpdatePhaseMsg(
                $"落敗！你（{playerResult.GetRankNameTW()}）負於墨（{bossResult.GetRankNameTW()}），你的生命 -1！");
        }
        else
        {
            // 平手時，玩家和 Boss 各扣 1 HP
            playerHP = Mathf.Max(0, playerHP - 1);
            bossHP = Mathf.Max(0, bossHP - 1);
            RefreshTopBar();
            uiManager?.UpdateBossHP(bossHP, bossMaxHP);
            uiManager?.UpdatePhaseMsg(
                $"平手（雙方皆為 {playerResult.GetRankNameTW()}）！墨與你各扣 1 點生命！");
        }

        yield return new WaitForSeconds(showdownResultDelay);

        // 6. 第 1 次相遇劇情掉落：墨首次輸掉一手時贈送「墨的擦拭布」
        if (bossLostThisHand && inkEncounterCount == 1 && !hasDroppedInkCloth)
        {
            hasDroppedInkCloth = true;
            GrantStoryInkCloth();
            uiManager?.UpdatePhaseMsg(
                "墨擦拭觸手並將灰布推向你：「給你。你那邊也沾到了。」（獲得專屬道具【墨的擦拭布】！）");
            yield return new WaitForSeconds(showdownResultDelay);
        }

        // 7. 清理拓印紙產生的臨時複製牌
        ClearTemporaryCopyCards();

        // 8. 勝負判定
        if (playerHP <= 0)
        {
            isResolvingShowdown = false;
            battleRoutine = null;
            uiManager?.ShowResult(false);
            yield break;
        }

        if (bossHP <= 0)
        {
            ModifyGold(bossClearGoldReward);
            uiManager?.UpdatePhaseMsg($"擊敗墨（第 {inkEncounterCount} 次相遇）！獲得 {bossClearGoldReward} 金幣！");
            yield return new WaitForSeconds(1.4f);

            isResolvingShowdown = false;
            battleRoutine = null;

            if (inkEncounterCount >= TotalEncounters)
            {
                uiManager?.ShowResult(true);
            }
            else if (OnBossDefeatedEvent != null)
            {
                OnBossDefeatedEvent.Invoke(inkEncounterCount);
            }
            else
            {
                uiManager?.ShowMap();
            }

            yield break;
        }

        battleRoutine = null;
        StartNewHand(isFirstHandOfBattle: false);
    }

    private bool HasAnyInkedCommunityCard()
    {
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].IsInked)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 墨第 3 次相遇能力【偽相】：
    /// 從剩餘牌堆中為每個仍沾墨汁的公開牌尋找最能幫墨湊出三條、其次對子的牌。
    /// </summary>
    private int ExecuteInkFalseVisage()
    {
        List<Card> remainingPool = deck.DrawCards(deck.RemainingCount);
        int replacedCount = 0;

        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot slot = communitySlots[i];
            if (slot.IsRemoved || !slot.IsInked)
            {
                continue;
            }

            // 統計目前墨手牌 + 其餘已知（非移除、非待替換墨汁）公開牌的各點數出現次數
            Dictionary<Rank, int> rankCounts = new Dictionary<Rank, int>();
            foreach (Card c in bossHand)
            {
                IncrementRankCount(rankCounts, c.Rank);
            }

            for (int j = 0; j < communitySlots.Length; j++)
            {
                if (j == i) continue;
                CommunitySlot other = communitySlots[j];
                if (!other.IsRemoved && !other.IsInked && other.Card != null)
                {
                    IncrementRankCount(rankCounts, other.Card.Rank);
                }
            }

            Card chosen = PickBestFalseVisageCard(remainingPool, rankCounts);
            if (chosen != null)
            {
                remainingPool.Remove(chosen);
                slot.Card = chosen;
            }

            slot.IsInked = false;
            RefreshCommunityCardUI(i);
            replacedCount++;
        }

        return replacedCount;
    }

    private Card PickBestFalseVisageCard(List<Card> pool, Dictionary<Rank, int> currentCounts)
    {
        if (pool == null || pool.Count == 0)
        {
            return null;
        }

        // 優先 1：能湊成三條（目前已有 2 張同點數）且點數最大
        Card bestTrips = pool
            .Where(c => currentCounts.TryGetValue(c.Rank, out int count) && count == 2)
            .OrderByDescending(c => (int)c.Rank)
            .FirstOrDefault();

        if (bestTrips != null)
        {
            return bestTrips;
        }

        // 優先 2：與墨手牌湊成對子（優先匹配 Boss 手牌）且點數最大
        HashSet<Rank> bossHoleRanks = new HashSet<Rank>(bossHand.Select(c => c.Rank));
        Card bestHolePair = pool
            .Where(c => bossHoleRanks.Contains(c.Rank))
            .OrderByDescending(c => (int)c.Rank)
            .FirstOrDefault();

        if (bestHolePair != null)
        {
            return bestHolePair;
        }

        // 優先 3：與場上其他公開牌湊成對子，否則取牌堆最高點數
        Card bestAnyPair = pool
            .Where(c => currentCounts.TryGetValue(c.Rank, out int count) && count >= 1)
            .OrderByDescending(c => (int)c.Rank)
            .FirstOrDefault();

        return bestAnyPair ?? pool.OrderByDescending(c => (int)c.Rank).First();
    }

    private static void IncrementRankCount(Dictionary<Rank, int> counts, Rank rank)
    {
        if (counts.ContainsKey(rank))
        {
            counts[rank]++;
        }
        else
        {
            counts[rank] = 1;
        }
    }

    private void GrantStoryInkCloth()
    {
        // 劇情關鍵道具必給；若背包已滿則仍加入（或確保上限容納）
        inventory.Add(new ItemInstance(ItemType.InkCloth, isUpgraded: false));
        RefreshItemBarUI();
    }

    private void ClearTemporaryCopyCards()
    {
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (communitySlots[i].IsTemporaryCopy)
            {
                communitySlots[i].IsTemporaryCopy = false;
                communitySlots[i].IsRemoved = true;
                communitySlots[i].Card = null;
                RefreshCommunityCardUI(i);
            }
        }
    }

    private static string GetInkEncounterAbilitySummary(int encounter)
    {
        return encounter switch
        {
            1 => "墨的能力：【墨蝕】發牌時隨機蓋住 2 張公開牌。",
            2 => "墨的能力：【墨蝕】蓋住 2 張公開牌 ＋【追視】鎖定 1 張可見公開牌。",
            _ => "墨的能力：【墨蝕】＋【追視】＋【偽相】開牌前將墨汁牌替換為對墨有利的牌！"
        };
    }

    private static void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void StopBattleRoutineIfRunning()
    {
        if (battleRoutine != null)
        {
            StopCoroutine(battleRoutine);
            battleRoutine = null;
        }
    }

    #endregion
}
