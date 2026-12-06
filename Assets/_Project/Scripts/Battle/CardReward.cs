using System.Collections.Generic;

/// <summary>
/// 카드 보상 후보 생성 (Phase 7-B). 계산만 하는 정적 클래스라 컴포넌트로 붙이지 않는다.
///
/// 규칙 (Docs/11 C3·Q1·Q2 확정):
///  - 슬롯마다 등급을 가중치로 추첨한다. 기본 일반 70 / 희귀 25 / 전설 5
///  - 같은 보상 안에서 같은 CardData는 한 번만 나온다
///  - 뽑힌 등급에 남은 카드가 없으면 한 단계 아래 등급에서 뽑는다 (전설 → 희귀 → 일반)
///  - 일반까지 내려가도 없으면 남은 아무 카드에서 뽑는다. 남은 카드가 아예 없으면 있는 만큼만 제시한다
///  - 난수(System.Random)는 밖에서 받는다 → 자동 테스트에서 같은 시드로 같은 결과를 재현할 수 있다
///  - 후보를 만들기만 한다. 카드 목록·런 덱은 바꾸지 않는다
/// </summary>
public static class CardReward
{
    public const int DefaultCommonWeight = 70;
    public const int DefaultRareWeight = 25;
    public const int DefaultLegendaryWeight = 5;

    /// <summary>
    /// 가중치에 따라 등급 하나를 추첨한다. 음수 가중치는 0으로 본다. 가중치 합이 0이면 일반.
    /// 예) 70/25/5 → 0~99 중 하나를 뽑아 0~69 일반, 70~94 희귀, 95~99 전설
    /// </summary>
    public static CardRarity RollRarity(System.Random rng, int commonWeight, int rareWeight, int legendaryWeight)
    {
        int common = commonWeight > 0 ? commonWeight : 0;
        int rare = rareWeight > 0 ? rareWeight : 0;
        int legendary = legendaryWeight > 0 ? legendaryWeight : 0;

        int total = common + rare + legendary;
        if (total <= 0)
        {
            return CardRarity.Common;
        }

        int roll = rng.Next(total);   // 0 ~ total-1
        if (roll < common)
        {
            return CardRarity.Common;
        }
        if (roll < common + rare)
        {
            return CardRarity.Rare;
        }
        return CardRarity.Legendary;
    }

    /// <summary>
    /// 보상 후보를 최대 count장 만들어 새 목록으로 돌려준다. cards가 null이거나 비어 있으면 빈 목록.
    /// </summary>
    public static List<CardData> GenerateOffer(List<CardData> cards, System.Random rng, int count = 3,
                                               int commonWeight = DefaultCommonWeight,
                                               int rareWeight = DefaultRareWeight,
                                               int legendaryWeight = DefaultLegendaryWeight)
    {
        List<CardData> offer = new List<CardData>();
        if (cards == null || rng == null)
        {
            return offer;
        }

        // 1) 아직 뽑히지 않은 카드 목록 (빈 칸·중복은 뺀다). 원본 cards는 건드리지 않는다.
        List<CardData> remaining = new List<CardData>();
        foreach (CardData card in cards)
        {
            if (card != null && !remaining.Contains(card))
            {
                remaining.Add(card);
            }
        }

        // 2) 슬롯마다 등급 추첨 → 카드 하나 뽑기 → 남은 목록에서 빼기 (= 중복 금지)
        while (offer.Count < count && remaining.Count > 0)
        {
            CardRarity rarity = RollRarity(rng, commonWeight, rareWeight, legendaryWeight);
            CardData picked = PickWithFallback(remaining, rarity, rng);
            offer.Add(picked);
            remaining.Remove(picked);
        }

        return offer;
    }

    /// <summary>
    /// 뽑힌 등급에서 카드 하나를 고른다. 없으면 한 단계씩 아래 등급으로, 일반까지 없으면 남은 아무 카드.
    /// remaining이 비어 있지 않을 때만 부른다.
    /// </summary>
    private static CardData PickWithFallback(List<CardData> remaining, CardRarity rarity, System.Random rng)
    {
        for (int r = (int)rarity; r >= 0; r--)
        {
            List<CardData> candidates = new List<CardData>();
            foreach (CardData card in remaining)
            {
                if ((int)card.rarity == r)
                {
                    candidates.Add(card);
                }
            }

            if (candidates.Count > 0)
            {
                return candidates[rng.Next(candidates.Count)];
            }
        }

        // 아래 등급에도 없음 → 남은 카드 중 아무거나 (있는 만큼 최대한 제시)
        return remaining[rng.Next(remaining.Count)];
    }
}
