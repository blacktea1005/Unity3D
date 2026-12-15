using System;
using System.Collections.Generic;
using System.Linq;

public enum HandRank
{
    HighCard = 0,       // 高牌
    OnePair = 1,        // 一對
    TwoPair = 2,        // 兩對
    ThreeOfAKind = 3,   // 三條
    Straight = 4,       // 順子
    Flush = 5,          // 同花
    FullHouse = 6,      // 葫蘆
    FourOfAKind = 7,    // 四條
    StraightFlush = 8,  // 同花順
    RoyalFlush = 9      // 皇家同花順
}

public class HandResult : IComparable<HandResult>
{
    public HandRank Rank { get; }
    public List<int> TieBreakers { get; }

    public HandResult(HandRank rank, List<int> tieBreakers)
    {
        Rank = rank;
        TieBreakers = tieBreakers;
    }

    public string GetRankNameTW()
    {
        return Rank switch
        {
            HandRank.RoyalFlush => "皇家同花順",
            HandRank.StraightFlush => "同花順",
            HandRank.FourOfAKind => "四條",
            HandRank.FullHouse => "葫蘆",
            HandRank.Flush => "同花",
            HandRank.Straight => "順子",
            HandRank.ThreeOfAKind => "三條",
            HandRank.TwoPair => "兩對",
            HandRank.OnePair => "一對",
            _ => "高牌"
        };
    }

    public int CompareTo(HandResult other)
    {
        if (Rank != other.Rank)
            return Rank.CompareTo(other.Rank);

        int count = Math.Min(TieBreakers.Count, other.TieBreakers.Count);
        for (int i = 0; i < count; i++)
        {
            if (TieBreakers[i] != other.TieBreakers[i])
                return TieBreakers[i].CompareTo(other.TieBreakers[i]);
        }

        return 0;
    }
}

public static class HandEvaluator
{
    /// <summary>
    /// 德州撲克專用：從「手牌 + 公牌」（5～7張）找出最強的 5 張牌型
    /// </summary>
    public static HandResult EvaluateHoldEm(List<Card> holeCards, List<Card> communityCards)
    {
        List<Card> allCards = new List<Card>(holeCards.Count + communityCards.Count);
        allCards.AddRange(holeCards);
        allCards.AddRange(communityCards);

        if (allCards.Count < 5)
            throw new ArgumentException("手牌加公牌至少要有 5 張才能判定牌型。");

        HandResult bestResult = null;
        int n = allCards.Count;

        for (int a = 0; a < n - 4; a++)
        for (int b = a + 1; b < n - 3; b++)
        for (int c = b + 1; c < n - 2; c++)
        for (int d = c + 1; d < n - 1; d++)
        for (int e = d + 1; e < n; e++)
        {
            List<Card> combo = new List<Card>(5)
            {
                allCards[a], allCards[b], allCards[c], allCards[d], allCards[e]
            };

            HandResult current = Evaluate(combo);
            if (bestResult == null || current.CompareTo(bestResult) > 0)
            {
                bestResult = current;
            }
        }

        return bestResult;
    }

    /// <summary>
    /// 基礎 5 張撲克牌型判定（含 A-2-3-4-5 最小順與完整平手踢腳牌）
    /// </summary>
    public static HandResult Evaluate(List<Card> hand)
    {
        if (hand == null || hand.Count != 5)
            throw new ArgumentException("手牌必須剛好是 5 張牌。");

        List<int> ranksDesc = hand
            .Select(c => (int)c.Rank)
            .OrderByDescending(r => r)
            .ToList();

        bool isFlush = hand.All(c => c.Suit == hand[0].Suit);

        bool isStraight = false;
        int straightHigh = 0;

        bool allDistinct = ranksDesc.Distinct().Count() == 5;
        if (allDistinct)
        {
            if (ranksDesc[0] - ranksDesc[4] == 4)
            {
                isStraight = true;
                straightHigh = ranksDesc[0];
            }
            else if (ranksDesc[0] == 14 && ranksDesc[1] == 5 &&
                     ranksDesc[2] == 4 && ranksDesc[3] == 3 && ranksDesc[4] == 2)
            {
                isStraight = true;
                straightHigh = 5;
            }
        }

        var groups = ranksDesc
            .GroupBy(r => r)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Key)
            .ToList();

        List<int> groupKeys = groups.Select(g => g.Key).ToList();

        if (isStraight && isFlush)
        {
            HandRank rank = (straightHigh == 14) ? HandRank.RoyalFlush : HandRank.StraightFlush;
            return new HandResult(rank, new List<int> { straightHigh });
        }

        if (groups[0].Count() == 4)
            return new HandResult(HandRank.FourOfAKind, groupKeys);

        if (groups[0].Count() == 3 && groups[1].Count() == 2)
            return new HandResult(HandRank.FullHouse, groupKeys);

        if (isFlush)
            return new HandResult(HandRank.Flush, ranksDesc);

        if (isStraight)
            return new HandResult(HandRank.Straight, new List<int> { straightHigh });

        if (groups[0].Count() == 3)
            return new HandResult(HandRank.ThreeOfAKind, groupKeys);

        if (groups[0].Count() == 2 && groups[1].Count() == 2)
            return new HandResult(HandRank.TwoPair, groupKeys);

        if (groups[0].Count() == 2)
            return new HandResult(HandRank.OnePair, groupKeys);

        return new HandResult(HandRank.HighCard, ranksDesc);
    }
}
