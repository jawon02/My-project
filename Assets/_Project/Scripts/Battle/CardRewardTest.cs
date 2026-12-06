using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 7-B 자동 테스트: 카드 보상 생성 (CardReward) + 보상 선택·건너뛰기 흐름 (RunManager).
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 방법: 카드·카드 풀·RunManager를 테스트 안에서 임시로 만들고 끝나면 지운다. (씬·에셋은 바뀌지 않는다)
///       승리는 RunFlowTest와 같은 실제 경로(임시 처치 카드를 손패에 넣고 PlayCard)로 만든다.
///
/// 전제: CombatManager의 Enemies 리스트에 적 2마리(슬라임), 시작 덱 10장 (기존 테스트와 같은 구성)
/// 기대 결과: PASS 85 / FAIL 0  (A 6 / B 15 / C 32 / D 8 / E 7 / F 1 / G 16 — G는 Phase 7-C 보상 로그·새 런)
/// </summary>
public class CardRewardTest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private int passCount = 0;
    private int failCount = 0;

    private CardData killer;   // 적 처치용 임시 카드 (0코스트 단일 공격 99)
    private RunManager run;
    private readonly List<Object> tempObjects = new List<Object>();   // 끝나고 지울 임시 카드·풀

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        if (!FindReferences())
        {
            return;
        }

        passCount = 0;
        failCount = 0;
        tempObjects.Clear();
        Debug.Log("===== Phase 7-B 카드 보상 자동 테스트 시작 =====");

        CombatManager c = combat;
        CardManager cm = c.cardManager;

        killer = MakeCard("테스트처치", CardRarity.Common, 99, 99);

        // 보상 후보용 임시 카드: 일반 3 / 희귀 3 / 전설 1 (모두 강화 가능: 수치 5 → 8)
        CardData c1 = MakeCard("보상일반1", CardRarity.Common, 5, 8);
        CardData c2 = MakeCard("보상일반2", CardRarity.Common, 5, 8);
        CardData c3 = MakeCard("보상일반3", CardRarity.Common, 5, 8);
        CardData r1 = MakeCard("보상희귀1", CardRarity.Rare, 5, 8);
        CardData r2 = MakeCard("보상희귀2", CardRarity.Rare, 5, 8);
        CardData r3 = MakeCard("보상희귀3", CardRarity.Rare, 5, 8);
        CardData l1 = MakeCard("보상전설1", CardRarity.Legendary, 5, 8);

        // ===== A. 등급 추첨 =====
        System.Random seedA = new System.Random(42);
        System.Random seedB = new System.Random(42);
        bool sameSequence = true;
        for (int i = 0; i < 20; i++)
        {
            if (CardReward.RollRarity(seedA, 70, 25, 5) != CardReward.RollRarity(seedB, 70, 25, 5))
            {
                sameSequence = false;
            }
        }
        CheckBool("A1 같은 시드 → 같은 등급 순서 (20회)", sameSequence, true);

        System.Random rngRatio = new System.Random(2024);
        int commonCount = 0, rareCount = 0, legendaryCount = 0;
        for (int i = 0; i < 1000; i++)
        {
            CardRarity rolled = CardReward.RollRarity(rngRatio, 70, 25, 5);
            if (rolled == CardRarity.Common) commonCount++;
            else if (rolled == CardRarity.Rare) rareCount++;
            else legendaryCount++;
        }
        Debug.Log("등급 추첨 1000회: 일반 " + commonCount + " / 희귀 " + rareCount + " / 전설 " + legendaryCount);
        CheckBool("A2 1000회 일반 비율 약 70% (620~780)", commonCount >= 620 && commonCount <= 780, true);
        CheckBool("A3 1000회 희귀 비율 약 25% (180~320)", rareCount >= 180 && rareCount <= 320, true);
        CheckBool("A4 1000회 전설 비율 약 5% (10~100)", legendaryCount >= 10 && legendaryCount <= 100, true);

        System.Random rngLegend = new System.Random(7);
        bool allLegendary = true;
        for (int i = 0; i < 20; i++)
        {
            if (CardReward.RollRarity(rngLegend, 0, 0, 100) != CardRarity.Legendary)
            {
                allLegendary = false;
            }
        }
        CheckBool("A5 가중치 0/0/100 → 항상 전설", allLegendary, true);
        CheckBool("A6 가중치 합 0 → 일반", CardReward.RollRarity(new System.Random(1), 0, 0, 0) == CardRarity.Common, true);

        // ===== B. 후보 생성 =====
        List<CardData> fullPool = new List<CardData> { c1, c2, c3, r1, r2, l1 };
        List<CardData> offer = CardReward.GenerateOffer(fullPool, new System.Random(100));
        Check("B1 풀 6장 → 후보 3장", offer.Count, 3);
        CheckBool("B2 후보 안 같은 CardData 중복 없음", NoDuplicates(offer), true);
        List<CardData> offerAgain = CardReward.GenerateOffer(fullPool, new System.Random(100));
        CheckBool("B3 같은 시드 → 같은 후보", SameList(offer, offerAgain), true);

        List<CardData> twoPool = new List<CardData> { c1, r1 };
        List<CardData> offerTwo = CardReward.GenerateOffer(twoPool, new System.Random(5));
        Check("B4 풀 2장 → 후보 2장", offerTwo.Count, 2);
        CheckBool("B5 풀 2장 → 두 장이 서로 다름", NoDuplicates(offerTwo), true);
        Check("B6 풀 0장 → 후보 0장", CardReward.GenerateOffer(new List<CardData>(), new System.Random(5)).Count, 0);
        Check("B7 풀 null → 후보 0장", CardReward.GenerateOffer(null, new System.Random(5)).Count, 0);

        // 전설이 없는 풀에서 전설만 뽑히게 → 희귀로 내려간다
        List<CardData> noLegendPool = new List<CardData> { c1, c2, r1, r2 };
        List<CardData> offerNoLegend = CardReward.GenerateOffer(noLegendPool, new System.Random(9), 2, 0, 0, 100);
        Check("B8 전설 비었을 때 후보 2장", offerNoLegend.Count, 2);
        CheckBool("B9 전설 비었을 때 → 모두 희귀", AllRarity(offerNoLegend, CardRarity.Rare), true);

        // 일반만 있는 풀에서 희귀·전설만 뽑히게 → 일반으로 내려간다
        List<CardData> commonOnlyPool = new List<CardData> { c1, c2, c3 };
        List<CardData> offerCommonOnly = CardReward.GenerateOffer(commonOnlyPool, new System.Random(9), 3, 0, 50, 50);
        Check("B10 희귀·전설 비었을 때 후보 3장", offerCommonOnly.Count, 3);
        CheckBool("B11 희귀·전설 비었을 때 → 모두 일반", AllRarity(offerCommonOnly, CardRarity.Common), true);

        // 희귀만 있는 풀에서 일반만 뽑혀도 → 있는 만큼 제시
        List<CardData> rareOnlyPool = new List<CardData> { r2, r3 };
        Check("B12 희귀만 있는 풀 + 일반 추첨 → 있는 2장 제시",
              CardReward.GenerateOffer(rareOnlyPool, new System.Random(9), 3, 100, 0, 0).Count, 2);

        CheckBool("B13 후보 생성 후 원본 목록 그대로 (6장, 순서 같음)",
                  SameList(fullPool, new List<CardData> { c1, c2, c3, r1, r2, l1 }), true);

        cm.StartRun();
        int deckBefore = cm.runDeck.Count;
        CardReward.GenerateOffer(fullPool, new System.Random(3));
        Check("B14 후보 생성만으로 런 덱 변화 없음", cm.runDeck.Count, deckBefore);

        List<CardData> dirtyPool = new List<CardData> { c1, c1, null };
        Check("B15 중복·빈 칸이 있는 풀 → 1장만", CardReward.GenerateOffer(dirtyPool, new System.Random(3)).Count, 1);

        // ===== C. RunManager 보상 흐름 =====
        run = gameObject.AddComponent<RunManager>();
        run.combat = c;
        run.totalBattles = 3;
        run.startOnPlay = false;
        run.rewardPool = MakePool(fullPool);
        run.rewardSeed = 1234;

        run.StartNewRun();
        int deck0 = cm.runDeck.Count;
        CheckBool("C1 전투 중(InBattle) ChooseReward 무시", run.ChooseReward(0), false);
        CheckBool("C2 전투 중(InBattle) SkipReward 무시", run.SkipReward(), false);
        Check("C3 전투 중 보상 후보 0장", run.currentRewardOffer.Count, 0);

        WinAndCheck();
        CheckBool("C4 전투 1 승리 → BattleWon", run.runState == RunState.BattleWon, true);
        Check("C5 승리 → 후보 3장", run.currentRewardOffer.Count, 3);
        CheckBool("C6 후보 중복 없음", NoDuplicates(run.currentRewardOffer), true);
        CheckBool("C7 잘못된 번호(-1) 무시", run.ChooseReward(-1), false);
        CheckBool("C8 잘못된 번호(3) 무시", run.ChooseReward(3), false);
        CheckBool("C9 무시 후 BattleWon 그대로", run.runState == RunState.BattleWon, true);
        Check("C10 무시 후 런 덱 그대로", cm.runDeck.Count, deck0);

        // 기존 카드 한 장을 미리 강화해 둔다 (보상 선택 후에도 유지되는지 확인)
        List<CardInstance> upgradable = cm.GetUpgradableCards();
        if (upgradable.Count > 0)
        {
            cm.UpgradeCard(upgradable[0]);
        }
        int upgradedBefore = CountUpgraded(cm.runDeck);

        CardData chosen = run.currentRewardOffer[0];
        int chosenValue = chosen.value;
        int chosenUpgradedValue = chosen.upgradedValue;
        CheckBool("C11 ChooseReward(0) 성공", run.ChooseReward(0), true);
        Check("C12 런 덱 +1장", cm.runDeck.Count, deck0 + 1);
        CardInstance added = cm.runDeck[cm.runDeck.Count - 1];
        CheckBool("C13 추가된 카드 = 선택한 카드", added.data == chosen, true);
        CheckBool("C14 추가된 카드는 미강화", added.isUpgraded, false);
        Check("C15 다음 전투 번호 2", run.currentBattle, 2);
        CheckBool("C16 런 상태 InBattle", run.runState == RunState.InBattle, true);
        Check("C17 다음 전투 시작 → 후보 비움", run.currentRewardOffer.Count, 0);
        CheckBool("C18 추가된 카드가 다음 전투 더미(뽑기·손패)에 포함",
                  cm.drawPile.Contains(added) || cm.hand.Contains(added), true);
        Check("C19 전투 카드 합계 = 런 덱 장수", cm.TotalCardCount, cm.runDeck.Count);
        Check("C20 기존 카드 강화 상태 유지", CountUpgraded(cm.runDeck), upgradedBefore);
        CheckBool("C21 원본 CardData 수치 불변",
                  chosen.value == chosenValue && chosen.upgradedValue == chosenUpgradedValue, true);

        WinAndCheck();
        CheckBool("C22 전투 2 승리 후 SkipReward 성공", run.SkipReward(), true);
        Check("C23 건너뛰기 → 런 덱 그대로", cm.runDeck.Count, deck0 + 1);
        Check("C24 건너뛰기 → 전투 번호 3", run.currentBattle, 3);
        CheckBool("C25 건너뛰기 → InBattle", run.runState == RunState.InBattle, true);

        WinAndCheck();
        CheckBool("C26 마지막 전투 승리 → Cleared", run.runState == RunState.Cleared, true);
        Check("C27 클리어 → 보상 후보 0장", run.currentRewardOffer.Count, 0);
        CheckBool("C28 클리어 후 ChooseReward 무시", run.ChooseReward(0), false);
        CheckBool("C29 클리어 후 SkipReward 무시", run.SkipReward(), false);

        run.StartNewRun();
        Check("C30 새 런 → 런 덱 시작 장수로", cm.runDeck.Count, deck0);
        CheckBool("C31 새 런 → 획득 카드 사라짐", ContainsData(cm.runDeck, chosen), false);
        Check("C32 새 런 → 보상 후보 0장", run.currentRewardOffer.Count, 0);

        // ===== D. 같은 카드 재획득 (풀에 c1 한 장뿐) =====
        run.rewardPool = MakePool(new List<CardData> { c1 });
        run.StartNewRun();
        WinAndCheck();
        CheckBool("D1 전투 1 보상 후보 = c1 1장", run.currentRewardOffer.Count == 1 && run.currentRewardOffer[0] == c1, true);
        run.ChooseReward(0);
        WinAndCheck();
        CheckBool("D2 전투 2 보상에 같은 카드 다시 등장", run.currentRewardOffer.Count == 1 && run.currentRewardOffer[0] == c1, true);
        run.ChooseReward(0);

        List<CardInstance> copies = FindAll(cm.runDeck, c1);
        Check("D3 같은 카드 2장 보유", copies.Count, 2);
        CheckBool("D4 두 장은 서로 다른 카드 인스턴스", copies.Count == 2 && copies[0] != copies[1], true);
        Check("D5 두 장 모두 전투 3 더미에 포함", CountData(cm.drawPile, c1) + CountData(cm.hand, c1), 2);
        bool upgradedOne = copies.Count == 2 && cm.UpgradeCard(copies[0]);
        CheckBool("D6 한 장 강화 성공", upgradedOne, true);
        CheckBool("D7 다른 한 장은 미강화 그대로", copies.Count == 2 && !copies[1].isUpgraded, true);
        CheckBool("D8 강화 수치는 그 한 장만 (8 / 5), 원본 value 5",
                  copies.Count == 2 && copies[0].Value == 8 && copies[1].Value == 5 && c1.value == 5, true);

        // ===== E. 보상 풀 없음 / 빈 풀 =====
        run.rewardPool = null;
        run.StartNewRun();
        WinAndCheck();
        CheckBool("E1 풀 없음 - 승리 → BattleWon", run.runState == RunState.BattleWon, true);
        Check("E2 풀 없음 → 후보 0장", run.currentRewardOffer.Count, 0);
        CheckBool("E3 풀 없음 → ChooseReward 무시", run.ChooseReward(0), false);
        CheckBool("E4 풀 없음 → SkipReward 성공", run.SkipReward(), true);
        Check("E5 풀 없음 → 전투 번호 2", run.currentBattle, 2);

        run.rewardPool = MakePool(new List<CardData>());
        WinAndCheck();
        Check("E6 빈 풀 → 후보 0장", run.currentRewardOffer.Count, 0);
        CheckBool("E7 빈 풀 → SkipReward 성공", run.SkipReward(), true);

        // ===== F. 시드 재현 (RunManager) =====
        run.rewardPool = MakePool(fullPool);
        run.rewardSeed = 777;
        run.StartNewRun();
        WinAndCheck();
        List<CardData> firstOffer = new List<CardData>(run.currentRewardOffer);
        run.StartNewRun();
        WinAndCheck();
        CheckBool("F1 같은 시드의 새 런 → 같은 첫 보상 후보", SameList(firstOffer, run.currentRewardOffer), true);

        // ===== G. 보상 로그 + 클리어·패배 후 새 런 (Phase 7-C) =====
        // 다음 전투 시작이 화면 로그를 비우므로, 획득/건너뛰기 로그가 "다음 전투가 시작된 뒤에도" 남아 있어야 한다.
        run.rewardPool = MakePool(fullPool);
        run.StartNewRun();
        WinAndCheck();
        CardData gChosen = run.currentRewardOffer.Count > 0 ? run.currentRewardOffer[0] : null;
        CheckBool("G1 전투 1 승리 후 ChooseReward 성공", run.ChooseReward(0), true);
        string gLog = BattleLog.GetRecentText(5);
        CheckBool("G2 다음 전투 시작 뒤 로그에 '카드 이름 획득'", gChosen != null && gLog.Contains(gChosen.cardName + " 획득"), true);
        CheckBool("G3 로그의 덱 장수 = 런 덱 장수", gLog.Contains("(덱 " + cm.runDeck.Count + "장)"), true);
        Check("G4 획득 후 전투 번호 2", run.currentBattle, 2);

        WinAndCheck();
        CheckBool("G5 전투 2 승리 후 SkipReward 성공", run.SkipReward(), true);
        gLog = BattleLog.GetRecentText(5);
        CheckBool("G6 다음 전투 시작 뒤 로그에 '보상을 건너뛰었다'", gLog.Contains("보상을 건너뛰었다"), true);
        CheckBool("G7 이전 전투의 획득 로그는 지워짐", gChosen != null && !gLog.Contains(gChosen.cardName + " 획득"), true);

        // 클리어 → 새 런 (체력을 깎아 두고 최대로 돌아오는지 본다)
        WinAndCheck();
        CheckBool("G8 마지막 전투 승리 → Cleared", run.runState == RunState.Cleared, true);
        c.player.combatant.currentHp = 5;
        run.StartNewRun();
        Check("G9 클리어 후 새 런 → 전투 1", run.currentBattle, 1);
        Check("G10 클리어 후 새 런 → 덱 시작 장수", cm.runDeck.Count, deck0);
        Check("G11 클리어 후 새 런 → 체력 최대", c.player.combatant.currentHp, c.player.combatant.maxHp);
        CheckBool("G12 클리어 후 새 런 → InBattle", run.runState == RunState.InBattle, true);

        // 패배 → 새 런 (패배 상태는 직접 설정해서 만든다. 패배 처리 자체는 RunFlowTest·CombatManagerTest가 확인)
        WinAndCheck();
        run.ChooseReward(0);   // 덱을 1장 늘려 두고, 새 런에서 시작 장수로 돌아오는지 본다
        c.player.combatant.currentHp = 5;
        c.state = BattleState.Defeat;
        run.CheckBattleResult();
        bool failed = run.runState == RunState.Failed;
        run.StartNewRun();
        CheckBool("G13 패배 → Failed 후 새 런 → 전투 1", failed && run.currentBattle == 1, true);
        Check("G14 패배 후 새 런 → 덱 시작 장수", cm.runDeck.Count, deck0);
        Check("G15 패배 후 새 런 → 체력 최대", c.player.combatant.currentHp, c.player.combatant.maxHp);
        CheckBool("G16 패배 후 새 런 → InBattle", run.runState == RunState.InBattle, true);

        // ===== 정리: 임시 RunManager·카드·풀 제거, 전투를 처음 상태로 =====
        DestroyImmediate(run);
        run = null;
        c.StartRun();
        c.StartBattle();
        foreach (Object obj in tempObjects)
        {
            if (obj != null)
            {
                DestroyImmediate(obj);
            }
        }
        tempObjects.Clear();

        Debug.Log("===== Phase 7-B 카드 보상 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
    }

    // ---------------------------------------------------------------
    // 임시 데이터 도우미
    // ---------------------------------------------------------------

    // 0코스트 단일 공격 임시 카드
    private CardData MakeCard(string cardName, CardRarity rarity, int value, int upgradedValue)
    {
        CardData data = ScriptableObject.CreateInstance<CardData>();
        data.cardName = cardName;
        data.type = CardType.Attack;
        data.targetType = TargetType.SingleEnemy;
        data.cost = 0;
        data.value = value;
        data.upgradedValue = upgradedValue;
        data.rarity = rarity;
        tempObjects.Add(data);
        return data;
    }

    private CardPool MakePool(List<CardData> cards)
    {
        CardPool pool = ScriptableObject.CreateInstance<CardPool>();
        pool.cards = new List<CardData>(cards);
        tempObjects.Add(pool);
        return pool;
    }

    // ---------------------------------------------------------------
    // 전투 진행 도우미 (RunFlowTest와 같은 실제 경로)
    // ---------------------------------------------------------------

    // 살아 있는 적마다 임시 처치 카드를 손패에 넣고 사용한 뒤 런 상태를 갱신한다.
    private void WinAndCheck()
    {
        for (int i = 0; i < combat.enemies.Count; i++)
        {
            EnemyController enemy = combat.enemies[i];
            if (enemy == null || !enemy.gameObject.activeSelf || enemy.IsDead)
            {
                continue;
            }
            combat.cardManager.hand.Add(new CardInstance(killer));
            combat.SelectEnemy(i);
            combat.PlayCard(combat.cardManager.hand.Count - 1);
        }
        if (combat.state != BattleState.Victory)
        {
            Debug.LogWarning("[CardRewardTest] 전투 승리를 만들지 못했다. (" + combat.state + ")");
        }
        run.CheckBattleResult();
    }

    // ---------------------------------------------------------------
    // 비교 도우미
    // ---------------------------------------------------------------

    private bool NoDuplicates(List<CardData> cards)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            for (int j = i + 1; j < cards.Count; j++)
            {
                if (cards[i] == cards[j])
                {
                    return false;
                }
            }
        }
        return true;
    }

    private bool SameList(List<CardData> a, List<CardData> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }
        return true;
    }

    private bool AllRarity(List<CardData> cards, CardRarity rarity)
    {
        foreach (CardData card in cards)
        {
            if (card.rarity != rarity)
            {
                return false;
            }
        }
        return true;
    }

    private int CountUpgraded(List<CardInstance> cards)
    {
        int count = 0;
        foreach (CardInstance card in cards)
        {
            if (card.isUpgraded)
            {
                count++;
            }
        }
        return count;
    }

    private bool ContainsData(List<CardInstance> cards, CardData data)
    {
        return CountData(cards, data) > 0;
    }

    private int CountData(List<CardInstance> cards, CardData data)
    {
        int count = 0;
        foreach (CardInstance card in cards)
        {
            if (card.data == data)
            {
                count++;
            }
        }
        return count;
    }

    private List<CardInstance> FindAll(List<CardInstance> cards, CardData data)
    {
        List<CardInstance> result = new List<CardInstance>();
        foreach (CardInstance card in cards)
        {
            if (card.data == data)
            {
                result.Add(card);
            }
        }
        return result;
    }

    // ---------------------------------------------------------------
    // 공통 도우미 (RunFlowTest와 같은 형식)
    // ---------------------------------------------------------------

    private bool FindReferences()
    {
        if (combat == null) combat = GetComponent<CombatManager>();
        if (combat == null)
        {
            Debug.LogError("CombatManager를 찾을 수 없다. 같은 오브젝트에 붙이거나 인스펙터에 연결하자.");
            return false;
        }
        if (combat.player == null)
        {
            Debug.LogError("CombatManager의 Player 칸을 채우자.");
            return false;
        }
        if (combat.cardManager == null)
        {
            combat.cardManager = combat.player.cardManager;
        }
        if (combat.cardManager == null)
        {
            Debug.LogError("CardManager가 연결되지 않았다.");
            return false;
        }
        if (combat.enemies.Count < 2 || combat.enemies[0] == null || combat.enemies[1] == null)
        {
            Debug.LogError("이 테스트는 CombatManager의 Enemies 리스트에 적 2마리가 필요하다.");
            return false;
        }
        return true;
    }

    // 정수 값 비교
    private void Check(string name, int actual, int expected)
    {
        if (actual == expected)
        {
            passCount++;
            Debug.Log("PASS  " + name + " (값: " + actual + ")");
        }
        else
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (기대: " + expected + ", 실제: " + actual + ")");
        }
    }

    // true/false 비교
    private void CheckBool(string name, bool actual, bool expected)
    {
        if (actual == expected)
        {
            passCount++;
            Debug.Log("PASS  " + name);
        }
        else
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (기대: " + expected + ", 실제: " + actual + ")");
        }
    }
}
