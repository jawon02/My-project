using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 7-B 정식 카드 데이터 설정 메뉴: Tools > Math Roguelike > Setup Standard Card Data
/// (.asset 파일을 직접 편집하지 않고, Unity 안에서 이 메뉴가 에셋을 만들고 고친다)
///
///  1) Data/Cards에 정식 수학 카드 2장 생성 (이미 있으면 새로 만들지도, 수치를 바꾸지도 않는다)
///     - 덧셈 강화 (MathAdd)      : Phase 6 확정값 = Data/Test 수학 카드와 같은 값, 등급 일반
///     - 곱셈 증폭 (MathMultiply) : Phase 6 확정값 = Data/Test 수학 카드와 같은 값, 등급 희귀
///  2) 기존 정식 카드의 "등급만" 설정 (다른 값은 건드리지 않는다)
///     - 속공·강타·타격·수비 = 일반 / 재정렬 = 희귀
///  3) Data/Pools/StandardCardPool 생성: 속공, 강타, 덧셈 강화, 재정렬, 곱셈 증폭 (타격·수비는 시작 덱 전용이라 제외)
///  Data/Test 에셋은 건드리지 않는다. 여러 번 실행해도 결과는 같다.
/// </summary>
public static class StandardCardDataSetup
{
    private const string DataFolder = "Assets/_Project/Data";
    private const string CardsFolder = DataFolder + "/Cards";
    private const string PoolsFolder = DataFolder + "/Pools";
    private const string PoolPath = PoolsFolder + "/StandardCardPool.asset";

    [MenuItem("Tools/Math Roguelike/Setup Standard Card Data")]
    public static void Setup()
    {
        // 1) 정식 수학 카드 (없을 때만 생성)
        CardData mathAdd = GetOrCreateMathCard("MathAdd", "덧셈 강화", StatusEffectType.MathAttackUp, 2, 3, "+2", "+3", CardRarity.Common);
        CardData mathMultiply = GetOrCreateMathCard("MathMultiply", "곱셈 증폭", StatusEffectType.AttackMultiplier, 2, 3, "×2", "×3", CardRarity.Rare);

        // 2) 기존 정식 카드 등급만 설정
        CardData quickJab = SetRarity("QuickJab", CardRarity.Common);      // 속공
        CardData heavyStrike = SetRarity("HeavyStrike", CardRarity.Common); // 강타
        SetRarity("Strike", CardRarity.Common);                             // 타격 (시작 덱 전용, 풀 제외)
        SetRarity("Guard", CardRarity.Common);                              // 수비 (시작 덱 전용, 풀 제외)
        CardData reorder = SetRarity("TestSpecial", CardRarity.Rare);       // 재정렬

        // 3) 정식 카드 풀
        List<CardData> poolCards = new List<CardData>();
        foreach (CardData card in new CardData[] { quickJab, heavyStrike, mathAdd, reorder, mathMultiply })
        {
            if (card != null)
            {
                poolCards.Add(card);
            }
        }
        CreateOrUpdatePool(poolCards);

        AssetDatabase.SaveAssets();
        Debug.Log("[StandardCardDataSetup] 정식 카드 데이터 설정 완료 - 풀 " + poolCards.Count + "장 (기대 5장): " + PoolPath);
    }

    /// <summary>정식 수학 카드. Buff / Self / 비용 1 / 지속 1 / Arithmetic. 이미 있으면 그대로 돌려준다.</summary>
    private static CardData GetOrCreateMathCard(string fileName, string cardName, StatusEffectType effect,
                                                int value, int upgradedValue, string formula, string upgradedFormula,
                                                CardRarity rarity)
    {
        string path = CardsFolder + "/" + fileName + ".asset";
        CardData existing = AssetDatabase.LoadAssetAtPath<CardData>(path);
        if (existing != null)
        {
            Debug.Log("[StandardCardDataSetup] 이미 있음(그대로 둠): " + path);
            return existing;
        }

        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardName = cardName;
        card.type = CardType.Buff;
        card.targetType = TargetType.Self;
        card.cost = 1;
        card.value = value;
        card.upgradedValue = upgradedValue;
        card.statusEffect = effect;
        card.duration = 1;
        card.mathCategory = MathCategory.Arithmetic;
        card.formulaText = formula;
        card.upgradedFormulaText = upgradedFormula;
        card.rarity = rarity;
        card.description = "정식 수학 카드 (Phase 7-B 메뉴가 생성). 수치는 Phase 6 확정값.";
        AssetDatabase.CreateAsset(card, path);
        Debug.Log("[StandardCardDataSetup] 정식 카드 생성: " + path);
        return card;
    }

    /// <summary>기존 정식 카드의 등급만 바꾼다. 카드가 없으면 경고만 하고 null.</summary>
    private static CardData SetRarity(string fileName, CardRarity rarity)
    {
        string path = CardsFolder + "/" + fileName + ".asset";
        CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
        if (card == null)
        {
            Debug.LogWarning("[StandardCardDataSetup] 카드를 찾을 수 없다: " + path);
            return null;
        }

        if (card.rarity != rarity)
        {
            card.rarity = rarity;
            EditorUtility.SetDirty(card);   // 바뀐 값을 저장하라고 표시
        }
        return card;
    }

    /// <summary>정식 카드 풀 에셋을 만들거나, 있으면 카드 목록만 맞춘다.</summary>
    private static void CreateOrUpdatePool(List<CardData> cards)
    {
        if (!AssetDatabase.IsValidFolder(PoolsFolder))
        {
            AssetDatabase.CreateFolder(DataFolder, "Pools");
        }

        CardPool pool = AssetDatabase.LoadAssetAtPath<CardPool>(PoolPath);
        if (pool == null)
        {
            pool = ScriptableObject.CreateInstance<CardPool>();
            pool.cards = new List<CardData>(cards);
            AssetDatabase.CreateAsset(pool, PoolPath);
            Debug.Log("[StandardCardDataSetup] 카드 풀 생성: " + PoolPath);
        }
        else
        {
            pool.cards = new List<CardData>(cards);
            EditorUtility.SetDirty(pool);
            Debug.Log("[StandardCardDataSetup] 카드 풀 목록 갱신: " + PoolPath);
        }
    }
}
