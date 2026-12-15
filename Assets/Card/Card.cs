using System;

public enum Suit
{
    Clubs,    // 梅花 ♣
    Diamonds, // 方塊 ♦
    Hearts,   // 愛心 ♥
    Spades    // 黑桃 ♠
}

public enum Rank
{
    Two = 2, Three = 3, Four = 4, Five = 5, Six = 6,
    Seven = 7, Eight = 8, Nine = 9, Ten = 10,
    Jack = 11, Queen = 12, King = 13, Ace = 14
}

[Serializable]
public class Card
{
    public Suit Suit;
    public Rank Rank;

    public Card(Suit suit, Rank rank)
    {
        Suit = suit;
        Rank = rank;
    }

    // 給 UI (TextMeshPro) 顯示點數用
    public string GetRankString()
    {
        return Rank switch
        {
            Rank.Ace => "A",
            Rank.King => "K",
            Rank.Queen => "Q",
            Rank.Jack => "J",
            _ => ((int)Rank).ToString()
        };
    }

    // 給 UI 或 Debug 顯示花色用
    public string GetSuitSymbol()
    {
        return Suit switch
        {
            Suit.Spades => "♠",
            Suit.Hearts => "♥",
            Suit.Diamonds => "♦",
            Suit.Clubs => "♣",
            _ => ""
        };
    }

    public bool IsRed => Suit == Suit.Hearts || Suit == Suit.Diamonds;

    public override string ToString() => $"{GetSuitSymbol()}{GetRankString()}";
}