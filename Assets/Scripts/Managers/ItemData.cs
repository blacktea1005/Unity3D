using System;
using System.Collections.Generic;
using UnityEngine;

public enum ItemType
{
    DealersBell,      // 莊家的鈴
    SleeveCard,       // 袖中備牌
    UnderTableMirror, // 桌底鏡
    CardShifterClip,  // 移牌夾
    RubbingPaper,     // 拓印紙
    Scissors,         // 碎牌剪
    InkCloth          // 墨的擦拭布（Boss「墨」掉落）
}

[Serializable]
public class ItemInstance
{
    public ItemType Type;
    public bool IsUpgraded;

    public ItemInstance(ItemType type, bool isUpgraded = false)
    {
        Type = type;
        IsUpgraded = isUpgraded;
    }

    public string GetDisplayName()
    {
        string baseName = ItemData.GetName(Type);
        return IsUpgraded ? $"{baseName}+" : baseName;
    }

    public string GetDescription()
    {
        return ItemData.GetDescription(Type, IsUpgraded);
    }

    public int GetPrice()
    {
        return ItemData.GetPrice(Type);
    }

    public int GetSellPrice()
    {
        return Mathf.Max(1, ItemData.GetPrice(Type) / 2 + (IsUpgraded ? 2 : 0));
    }
}

public readonly struct ItemDefinition
{
    public ItemType Type { get; }
    public string Name { get; }
    public string Description { get; }
    public string UpgradedDescription { get; }
    public int ShopPrice { get; }
    public bool IsCommonShopItem { get; }

    public ItemDefinition(
        ItemType type,
        string name,
        string description,
        string upgradedDescription,
        int shopPrice,
        bool isCommonShopItem)
    {
        Type = type;
        Name = name;
        Description = description;
        UpgradedDescription = upgradedDescription;
        ShopPrice = shopPrice;
        IsCommonShopItem = isCommonShopItem;
    }
}

public static class ItemData
{
    private static readonly Dictionary<ItemType, ItemDefinition> Database = new Dictionary<ItemType, ItemDefinition>
    {
        {
            ItemType.DealersBell,
            new ItemDefinition(
                ItemType.DealersBell,
                "莊家的鈴",
                "保留雙方手牌，重發桌上未鎖定的公開牌（連同墨汁一併清除）。",
                "【強化】重發桌上未鎖定的公開牌（清除墨汁），並保底 1 張與自己手牌同花色的牌。",
                5,
                isCommonShopItem: true)
        },
        {
            ItemType.SleeveCard,
            new ItemDefinition(
                ItemType.SleeveCard,
                "袖中備牌",
                "點選自己 1 張手牌丟棄，從牌堆抽 1 張新牌替換。",
                "【強化】點選自己 1 張手牌丟棄，連抽 2 張自動保留點數較高者替換。",
                3,
                isCommonShopItem: true)
        },
        {
            ItemType.UnderTableMirror,
            new ItemDefinition(
                ItemType.UnderTableMirror,
                "桌底鏡",
                "翻開偷看對手 1 張未公開的手牌（持續至本手結束）。",
                "【強化】一次翻開偷看對手 2 張未公開的手牌（持續至本手結束）。",
                4,
                isCommonShopItem: true)
        },
        {
            ItemType.CardShifterClip,
            new ItemDefinition(
                ItemType.CardShifterClip,
                "移牌夾",
                "依序點選自己 1 張手牌與場上 1 張可見且未鎖定的公開牌互換位置。",
                "【強化】可與場上未鎖定的公開牌互換位置（即使沾有墨汁也能洗去墨汁並互換）。",
                4,
                isCommonShopItem: true)
        },
        {
            ItemType.RubbingPaper,
            new ItemDefinition(
                ItemType.RubbingPaper,
                "拓印紙",
                "依序點選來源牌（手牌或可見公開牌）與目標未鎖定公開牌位，複製為臨時牌（結算後消失）。",
                "【強化】可覆蓋未鎖定的公開牌位（含墨汁牌並清除墨汁），複製為臨時牌（結算後消失）。",
                5,
                isCommonShopItem: true)
        },
        {
            ItemType.Scissors,
            new ItemDefinition(
                ItemType.Scissors,
                "碎牌剪",
                "點選場上 1 張可見且未鎖定的公開牌直接丟棄，本手僅剩 4 張公開牌比牌。",
                "【強化】可剪除場上任 1 張未鎖定的公開牌（含沾有墨汁的牌），直接破除偽相。",
                4,
                isCommonShopItem: true)
        },
        {
            ItemType.InkCloth,
            new ItemDefinition(
                ItemType.InkCloth,
                "墨的擦拭布",
                "【優先】點擊場上 1 張沾有墨汁的公開牌擦除墨汁並顯示原牌面；【場上無墨汁時】點選 1 張可見未鎖定的牌，點數 +1 或 -1。",
                "【強化】直接擦除場上所有公開牌的墨汁；若場上已無墨汁，改為對 1 張可見未鎖定的牌調整點數最多 2 格。",
                6,
                isCommonShopItem: false)
        }
    };

    private static readonly ItemType[] CommonShopTypes =
    {
        ItemType.DealersBell,
        ItemType.SleeveCard,
        ItemType.UnderTableMirror,
        ItemType.CardShifterClip,
        ItemType.RubbingPaper,
        ItemType.Scissors
    };

    public static ItemDefinition GetDefinition(ItemType type)
    {
        return Database.TryGetValue(type, out ItemDefinition def)
            ? def
            : new ItemDefinition(type, type.ToString(), string.Empty, string.Empty, 4, true);
    }

    public static string GetName(ItemType type) => GetDefinition(type).Name;

    public static string GetDescription(ItemType type, bool isUpgraded = false)
    {
        ItemDefinition def = GetDefinition(type);
        return isUpgraded ? def.UpgradedDescription : def.Description;
    }

    public static int GetPrice(ItemType type) => GetDefinition(type).ShopPrice;

    public static List<ItemType> GetCommonShopItemTypes()
    {
        return new List<ItemType>(CommonShopTypes);
    }

    public static ItemType GetRandomCommonItem()
    {
        int index = UnityEngine.Random.Range(0, CommonShopTypes.Length);
        return CommonShopTypes[index];
    }
}
