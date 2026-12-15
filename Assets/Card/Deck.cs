using System.Collections.Generic;
using UnityEngine;

public class Deck
{
    private readonly List<Card> cards = new List<Card>();

    public int RemainingCount => cards.Count;

    public Deck()
    {
        ResetAndShuffle();
    }

    /// <summary>
    /// 重建 52 張標準撲克牌並洗牌（每回合開始時呼叫）
    /// </summary>
    public void ResetAndShuffle()
    {
        cards.Clear();
        foreach (Suit suit in System.Enum.GetValues(typeof(Suit)))
        {
            foreach (Rank rank in System.Enum.GetValues(typeof(Rank)))
            {
                cards.Add(new Card(suit, rank));
            }
        }
        Shuffle();
    }

    public void Shuffle()
    {
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }

    /// <summary>
    /// 抽一張牌（換牌、NPC 能力強制換牌時呼叫）
    /// </summary>
    public Card DrawCard()
    {
        if (cards.Count == 0)
        {
            ResetAndShuffle();
        }

        int lastIndex = cards.Count - 1;
        Card drawn = cards[lastIndex];
        cards.RemoveAt(lastIndex);
        return drawn;
    }

    /// <summary>
    /// 一次抽多張牌（開局發 5 張手牌用）
    /// </summary>
    public List<Card> DrawCards(int count)
    {
        List<Card> hand = new List<Card>(count);
        for (int i = 0; i < count; i++)
        {
            hand.Add(DrawCard());
        }
        return hand;
    }
}
