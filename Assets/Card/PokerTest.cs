using System.Collections.Generic;
using UnityEngine;

public class PokerTest : MonoBehaviour
{
    void Start()
    {
        Deck deck = new Deck();
        List<Card> playerHole = deck.DrawCards(2);
        List<Card> bossHole = deck.DrawCards(2);
        List<Card> community = deck.DrawCards(5);

        HandResult playerBest = HandEvaluator.EvaluateHoldEm(playerHole, community);
        HandResult bossBest = HandEvaluator.EvaluateHoldEm(bossHole, community);

        Debug.Log($"公牌：{string.Join(" ", community)}");
        Debug.Log($"玩家手牌：{string.Join(" ", playerHole)} → 最強牌型：{playerBest.GetRankNameTW()}");
        Debug.Log($"Boss手牌：{string.Join(" ", bossHole)} → 最強牌型：{bossBest.GetRankNameTW()}");

        int compare = playerBest.CompareTo(bossBest);
        if (compare > 0) Debug.Log("結果：玩家獲勝！");
        else if (compare < 0) Debug.Log("結果：Boss 獲勝！");
        else Debug.Log("結果：平手！");
    }
}
