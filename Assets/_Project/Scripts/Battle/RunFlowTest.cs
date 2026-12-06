using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 7-A 자동 테스트: 런 상태 + 보상 없는 연속 전투 (RunManager).
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 방법: 테스트 안에서 RunManager를 임시로 붙이고(전투 3번) 끝나면 지운다. (씬 구성은 바뀌지 않는다)
///       승리는 실제 경로(임시 처치 카드를 손패에 넣고 PlayCard), 패배도 실제 경로(체력 1 + 턴 종료)로 만든다.
///
/// 전제: CombatManager의 Enemies 리스트에 적 2마리(슬라임), 시작 덱 10장 (기존 테스트와 같은 구성)
/// 기대 결과: PASS 75 / FAIL 0  (A 6 / B 6 / C 26 / D 7 / E 9 / F 8 / G 13)
/// </summary>
public class RunFlowTest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private int passCount = 0;
    private int failCount = 0;

    private CardData killer;   // 적 처치용 임시 카드 (0코스트 단일 공격 99)
    private CardData poke;     // 입력 확인용 임시 카드 (0코스트 단일 공격 1)

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        if (!FindReferences())
        {
            return;
        }

        passCount = 0;
        failCount = 0;
        Debug.Log("===== Phase 7-A 런 진행 자동 테스트 시작 =====");

        CombatManager c = combat;
        CardManager cm = c.cardManager;
        PlayerController p = c.player;
        EnemyController enemyA = c.enemies[0];
        EnemyController enemyB = c.enemies[1];

        killer = MakeTempAttack("테스트처치", 99);
        poke = MakeTempAttack("테스트찌르기", 1);

        // 테스트용 RunManager를 임시로 붙인다 (Play 중이 아니므로 Start/Update는 돌지 않는다)
        RunManager run = gameObject.AddComponent<RunManager>();
        run.combat = c;
        run.totalBattles = 3;
        run.startOnPlay = false;

        // ===== A. 새 런 =====
        run.StartNewRun();
        Check("A1 새 런 - 전투 번호 1", run.currentBattle, 1);
        CheckBool("A2 새 런 - 런 상태 InBattle", run.runState == RunState.InBattle, true);
        Check("A3 새 런 - 플레이어 체력 최대", p.combatant.currentHp, p.startMaxHp);
        CheckBool("A4 새 런 - 전투 상태 플레이어 턴", c.state == BattleState.PlayerTurn, true);
        CheckBool("A5 전투 중(InBattle) StartNextBattle 무시", run.StartNextBattle(), false);
        Check("A6 무시 후 전투 번호 그대로 1", run.currentBattle, 1);

        // ===== B. 전투 1을 "지저분한 상태"로 만든 뒤 승리 =====
        CardInstance upgradedCard = cm.GetUpgradableCards()[0];
        cm.UpgradeCard(upgradedCard);
        c.EndPlayerTurn();                       // 한 턴 진행 → 적 행동 순서 1
        p.combatant.currentHp = 40;              // 줄어든 체력
        p.combatant.block = 5;
        p.combatant.ApplyStatus(StatusEffectType.AttackUp, 2, 2);
        CheckBool("B1 준비 - 강화 1장, 적 행동 순서 진행됨",
                  upgradedCard.isUpgraded && enemyA.turnIndex > 0 && enemyB.turnIndex > 0, true);

        CheckBool("B2 실제 경로로 전투 1 승리", WinBattle(), true);
        CheckBool("B3 결과 확인 전에는 런 상태 InBattle 그대로", run.runState == RunState.InBattle, true);
        run.CheckBattleResult();
        CheckBool("B4 전투 1 승리 → BattleWon", run.runState == RunState.BattleWon, true);
        Check("B5 BattleWon - 전투 번호 1 그대로", run.currentBattle, 1);
        run.CheckBattleResult();
        CheckBool("B6 결과를 다시 확인해도 BattleWon 그대로", run.runState == RunState.BattleWon, true);

        int hpBefore = p.combatant.currentHp;
        int deckCountBefore = cm.runDeck.Count;

        // ===== C. 다음 전투 =====
        CheckBool("C1 BattleWon에서 StartNextBattle 성공", run.StartNextBattle(), true);
        Check("C2 전투 번호 2", run.currentBattle, 2);
        CheckBool("C3 런 상태 InBattle", run.runState == RunState.InBattle, true);
        CheckBool("C4 전투 상태 플레이어 턴", c.state == BattleState.PlayerTurn, true);
        Check("C5 턴 수 1", c.turnCount, 1);

        // 플레이어: 체력 유지, 나머지 초기화
        Check("C6 플레이어 체력 유지 (줄어든 체력 그대로)", p.combatant.currentHp, hpBefore);
        Check("C7 플레이어 최대 체력 그대로", p.combatant.maxHp, p.startMaxHp);
        Check("C8 플레이어 방어도 0", p.combatant.block, 0);
        Check("C9 플레이어 상태 효과 0개", p.combatant.statusEffects.Count, 0);
        Check("C10 플레이어 에너지 = 최대 에너지", p.energy, p.maxEnergy);

        // 카드: 런 덱·강화 유지, 더미·손패 초기화
        Check("C11 손패 = 턴 시작 드로우 장수", cm.hand.Count, Mathf.Min(c.drawPerTurn, cm.runDeck.Count));
        Check("C12 버림 더미 0장", cm.discardPile.Count, 0);
        Check("C13 뽑기 더미 + 손패 = 런 덱 장수", cm.drawPile.Count + cm.hand.Count, cm.runDeck.Count);
        Check("C14 런 덱 장수 유지", cm.runDeck.Count, deckCountBefore);
        CheckBool("C15 강화한 카드 객체가 런 덱에 그대로 있음", cm.runDeck.Contains(upgradedCard), true);
        CheckBool("C16 그 카드가 강화 상태 유지", upgradedCard.isUpgraded, true);
        Check("C17 런 덱 강화된 카드 1장", CountUpgraded(cm.runDeck), 1);
        CheckBool("C18 임시 카드가 런 덱·손패·뽑기 더미에 없음",
                  ContainsData(cm.runDeck, killer) || ContainsData(cm.hand, killer) || ContainsData(cm.drawPile, killer), false);

        // 적: 모두 처음 상태로
        CheckBool("C19 두 적 모두 다시 활성화", enemyA.gameObject.activeSelf && enemyB.gameObject.activeSelf, true);
        Check("C20 살아 있는 적 2마리", c.livingEnemies.Count, 2);
        Check("C21 1번 적 체력 최대", enemyA.combatant.currentHp, enemyA.combatant.maxHp);
        Check("C22 2번 적 체력 최대", enemyB.combatant.currentHp, enemyB.combatant.maxHp);
        Check("C23 1번 적 행동 순서 0", enemyA.turnIndex, 0);
        Check("C24 2번 적 행동 순서 0", enemyB.turnIndex, 0);
        Check("C25 적 상태 효과 합계 0", enemyA.combatant.statusEffects.Count + enemyB.combatant.statusEffects.Count, 0);
        Check("C26 적 방어도 합계 0", enemyA.combatant.block + enemyB.combatant.block, 0);

        // ===== D. 다음 전투를 시작한 프레임의 행동 입력 무시 =====
        int handBefore = cm.hand.Count;
        CheckBool("D1 시작 프레임 - 카드 입력 무시", c.InputPlayCard(0), false);
        Check("D2 시작 프레임 - 손패 그대로", cm.hand.Count, handBefore);
        Check("D3 시작 프레임 - 에너지 그대로", p.energy, p.maxEnergy);
        CheckBool("D4 시작 프레임 - 턴 종료 입력 무시", c.InputEndTurn(), false);
        Check("D5 시작 프레임 - 턴 수 그대로 1", c.turnCount, 1);

        // 다음 프레임 흉내: 마지막 입력 프레임을 이전 프레임으로 돌린다
        c.lastActionInputFrame = Time.frameCount - 1;
        cm.hand.Add(new CardInstance(poke));
        c.SelectEnemy(0);
        CheckBool("D6 다음 프레임 - 카드 입력 정상 처리", c.InputPlayCard(cm.hand.Count - 1), true);
        Check("D7 다음 프레임 - 사용한 카드가 손패에서 빠짐", cm.hand.Count, handBefore);

        // ===== E. 전투 2·3 승리 → 런 클리어 =====
        WinBattle();
        run.CheckBattleResult();
        CheckBool("E1 전투 2 승리 → BattleWon", run.runState == RunState.BattleWon, true);
        CheckBool("E2 StartNextBattle → 전투 3", run.StartNextBattle() && run.currentBattle == 3, true);
        CheckBool("E3 실제 경로로 전투 3 승리", WinBattle(), true);
        run.CheckBattleResult();
        CheckBool("E4 마지막 전투 승리 → Cleared", run.runState == RunState.Cleared, true);
        Check("E5 Cleared - 전투 번호 3 그대로", run.currentBattle, 3);
        CheckBool("E6 Cleared에서 StartNextBattle 무시", run.StartNextBattle(), false);
        Check("E7 무시 후 전투 번호 그대로 3", run.currentBattle, 3);
        run.CheckBattleResult();
        CheckBool("E8 결과를 다시 확인해도 Cleared 그대로", run.runState == RunState.Cleared, true);
        CheckBool("E9 Cleared - 강화 카드는 아직 남아 있음 (런 끝까지 유지)", upgradedCard.isUpgraded && cm.runDeck.Contains(upgradedCard), true);

        // ===== F. 클리어 후 새 런 =====
        p.combatant.currentHp = 30;
        run.StartNewRun();
        Check("F1 새 런 - 전투 번호 1", run.currentBattle, 1);
        CheckBool("F2 새 런 - 런 상태 InBattle", run.runState == RunState.InBattle, true);
        Check("F3 새 런 - 플레이어 체력 최대", p.combatant.currentHp, p.startMaxHp);
        Check("F4 새 런 - 강화된 카드 0장", CountUpgraded(cm.runDeck), 0);
        Check("F5 새 런 - 런 덱 장수 = 시작 덱 장수", cm.runDeck.Count, cm.startingDeck.Count);
        CheckBool("F6 새 런 - 이전 런의 카드 객체 없음", cm.runDeck.Contains(upgradedCard), false);
        CheckBool("F7 새 런 시작 프레임 - 턴 종료 입력 무시", c.InputEndTurn(), false);
        Check("F8 새 런 시작 프레임 - 턴 수 그대로 1", c.turnCount, 1);

        // ===== G. 패배 → 런 실패 → 새 런 =====
        CardInstance upgradedCard2 = cm.GetUpgradableCards()[0];
        cm.UpgradeCard(upgradedCard2);
        CheckBool("G1 실제 경로로 패배 (체력 1 + 턴 종료)", LoseBattle(), true);
        CheckBool("G2 결과 확인 전에는 런 상태 InBattle 그대로", run.runState == RunState.InBattle, true);
        run.CheckBattleResult();
        CheckBool("G3 패배 → Failed", run.runState == RunState.Failed, true);
        Check("G4 Failed - 전투 번호 1 그대로", run.currentBattle, 1);
        CheckBool("G5 Failed에서 StartNextBattle 무시", run.StartNextBattle(), false);
        CheckBool("G6 무시 후 런 상태 Failed 그대로", run.runState == RunState.Failed, true);
        run.CheckBattleResult();
        CheckBool("G7 결과를 다시 확인해도 Failed 그대로", run.runState == RunState.Failed, true);

        run.StartNewRun();
        Check("G8 다시 시작(새 런) - 전투 번호 1", run.currentBattle, 1);
        CheckBool("G9 다시 시작 - 런 상태 InBattle", run.runState == RunState.InBattle, true);
        Check("G10 다시 시작 - 플레이어 체력 최대", p.combatant.currentHp, p.startMaxHp);
        Check("G11 다시 시작 - 강화된 카드 0장", CountUpgraded(cm.runDeck), 0);
        CheckBool("G12 다시 시작 - 전투 상태 플레이어 턴", c.state == BattleState.PlayerTurn, true);
        Check("G13 다시 시작 - 두 적 체력 최대",
              enemyA.combatant.currentHp + enemyB.combatant.currentHp, enemyA.combatant.maxHp + enemyB.combatant.maxHp);

        // ===== 정리: 임시 RunManager 제거, 전투를 처음 상태로 =====
        DestroyImmediate(run);
        c.StartRun();
        c.StartBattle();
        DestroyImmediate(killer);
        DestroyImmediate(poke);

        Debug.Log("===== Phase 7-A 런 진행 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
    }

    // ---------------------------------------------------------------
    // 전투 진행 도우미 (실제 경로)
    // ---------------------------------------------------------------

    // 0코스트 단일 공격 임시 카드
    private CardData MakeTempAttack(string cardName, int value)
    {
        CardData data = ScriptableObject.CreateInstance<CardData>();
        data.cardName = cardName;
        data.type = CardType.Attack;
        data.targetType = TargetType.SingleEnemy;
        data.cost = 0;
        data.value = value;
        data.upgradedValue = value;
        return data;
    }

    // 살아 있는 적마다 임시 처치 카드를 손패에 넣고 사용한다. 승리했으면 true.
    private bool WinBattle()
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
        return combat.state == BattleState.Victory;
    }

    // 플레이어 체력을 1로 낮추고 턴을 종료한다. (적이 방어만 하는 턴이 있을 수 있어 최대 10턴 반복) 패배했으면 true.
    private bool LoseBattle()
    {
        for (int turn = 0; turn < 10 && combat.state == BattleState.PlayerTurn; turn++)
        {
            combat.player.combatant.currentHp = 1;
            combat.player.combatant.block = 0;
            combat.EndPlayerTurn();
        }
        return combat.state == BattleState.Defeat;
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
        foreach (CardInstance card in cards)
        {
            if (card.data == data)
            {
                return true;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------
    // 공통 도우미 (RestartTest와 같은 형식)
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
