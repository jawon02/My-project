using UnityEngine;

/// <summary>
/// Phase 5-C 자동 테스트: 다시 시작(CombatManager.RestartRun) 초기화 확인.
/// 승리·패배 화면의 "다시 시작" 버튼이 부르는 함수와 같은 함수를 직접 부른다.
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 방법: 전투를 "지저분한 상태"로 만든 뒤(강화, 피해, 상태 효과, 적 처치, 턴 진행, 로그, 패배 상태)
///       RestartRun()을 부르고, 결정서(08) 4번의 초기화 목록이 모두 처음으로 돌아왔는지 확인한다.
/// 새 런 카드 강화 초기화도 실제 경로(CombatManager.StartRun)로 여기서 함께 확인한다.
///
/// 전제: CombatManager의 Enemies 리스트에 적 2마리(슬라임), 시작 덱 10장 (기존 테스트와 같은 구성)
/// 기대 결과: PASS 25 / FAIL 0
/// </summary>
public class RestartTest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private int passCount = 0;
    private int failCount = 0;

    private const string Marker = "[RestartTest] 이전 전투 로그 표시";

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        if (!FindReferences())
        {
            return;
        }

        passCount = 0;
        failCount = 0;
        Debug.Log("===== Phase 5-C 다시 시작 자동 테스트 시작 =====");

        CombatManager c = combat;
        CardManager cm = c.cardManager;
        PlayerController p = c.player;
        EnemyController enemyA = c.enemies[0];
        EnemyController enemyB = c.enemies[1];

        // 테스트용 임시 카드 (적 처치용 단일 공격)
        CardData killer = ScriptableObject.CreateInstance<CardData>();
        killer.cardName = "테스트처치";
        killer.type = CardType.Attack;
        killer.targetType = TargetType.SingleEnemy;
        killer.cost = 0;
        killer.value = 99;
        killer.upgradedValue = 99;

        // ===== 1. 지저분한 상태 만들기 =====
        c.StartRun();
        c.StartBattle();

        // 카드 한 장 강화 (이전 런의 카드 객체)
        CardInstance upgradedCard = cm.GetUpgradableCards()[0];
        cm.UpgradeCard(upgradedCard);

        // 한 턴 진행 → 적 행동 순서 1, 턴 수 2
        c.EndPlayerTurn();

        // 1번 적 처치 (오브젝트가 숨겨지고, 대상이 2번 적으로 자동 변경된다)
        cm.hand.Add(new CardInstance(killer));
        c.SelectEnemy(0);
        c.PlayCard(cm.hand.Count - 1);

        // 플레이어·2번 적 상태를 바꾼다
        p.combatant.currentHp = 5;
        p.combatant.block = 7;
        p.energy = 1;
        p.combatant.ApplyStatus(StatusEffectType.AttackUp, 2, 2);
        enemyB.combatant.currentHp = 11;
        enemyB.combatant.ApplyStatus(StatusEffectType.AttackDown, 2, 2);
        BattleLog.Add(Marker);
        c.state = BattleState.Defeat;   // 패배 화면 상태로 (테스트용)

        CheckBool("준비 - 1번 적 처치·숨김, 대상 칸 1, 강화 1장, 턴 수 2",
                  !enemyA.gameObject.activeSelf && c.selectedEnemyIndex == 1 && upgradedCard.isUpgraded && c.turnCount == 2, true);

        // ===== 2. 다시 시작 =====
        c.RestartRun();

        // 전투 진행 상태
        CheckBool("전투 상태 - 플레이어 턴", c.state == BattleState.PlayerTurn, true);
        Check("전투 상태 - 턴 수 1", c.turnCount, 1);

        // 플레이어
        Check("플레이어 체력 = 시작 최대 체력", p.combatant.currentHp, p.startMaxHp);
        Check("플레이어 최대 체력 = 시작 최대 체력", p.combatant.maxHp, p.startMaxHp);
        Check("플레이어 에너지 = 최대 에너지", p.energy, p.maxEnergy);
        Check("플레이어 방어도 0", p.combatant.block, 0);
        Check("플레이어 상태 효과 0개", p.combatant.statusEffects.Count, 0);

        // 카드 강화·더미·손패
        Check("런 덱 - 강화된 카드 0장", CountUpgraded(cm.runDeck), 0);
        CheckBool("런 덱 - 이전 런의 카드 객체 없음", cm.runDeck.Contains(upgradedCard), false);
        Check("런 덱 장수 = 시작 덱 장수", cm.runDeck.Count, cm.startingDeck.Count);
        Check("손패 = 턴 시작 드로우 장수", cm.hand.Count, Mathf.Min(c.drawPerTurn, cm.runDeck.Count));
        Check("뽑기 더미 + 손패 = 런 덱 장수", cm.drawPile.Count + cm.hand.Count, cm.runDeck.Count);
        Check("버림 더미 0장", cm.discardPile.Count, 0);
        Check("뽑기 더미·손패 - 강화된 카드 0장", CountUpgraded(cm.drawPile) + CountUpgraded(cm.hand), 0);
        CheckBool("손패에 임시 카드 없음", ContainsData(cm.hand, killer), false);

        // 적
        CheckBool("적 체력 - 두 적 모두 최대",
                  enemyA.combatant.currentHp == enemyA.data.maxHp && enemyB.combatant.currentHp == enemyB.data.maxHp, true);
        Check("적 상태 효과 - 두 적 합계 0개", enemyA.combatant.statusEffects.Count + enemyB.combatant.statusEffects.Count, 0);
        CheckBool("적 행동 순서 - 두 적 모두 처음(0)", enemyA.turnIndex == 0 && enemyB.turnIndex == 0, true);
        Check("살아 있는 적 2마리", c.livingEnemies.Count, 2);
        CheckBool("처치됐던 1번 적 오브젝트 다시 켜짐", enemyA.gameObject.activeSelf, true);

        // 전투 로그·대상 선택
        CheckBool("전투 로그 - 이전 전투 문장 없음", BattleLog.GetRecentText(BattleLog.MaxLines).Contains(Marker), false);
        Check("대상 선택 - 가장 왼쪽 적(칸 0)", c.selectedEnemyIndex, 0);

        // 입력 가드: 다시 시작한 프레임의 행동 입력은 무시, 다음 프레임부터 정상
        int handBefore = cm.hand.Count;
        CheckBool("다시 시작한 프레임의 카드 입력 무시 (손패 그대로)",
                  !c.InputPlayCard(0) && cm.hand.Count == handBefore, true);
        c.lastActionInputFrame = -1;   // 다음 프레임 흉내
        CheckBool("다음 프레임 첫 카드 입력 처리됨", c.InputPlayCard(0), true);

        // 정리
        c.RestartRun();
        c.lastActionInputFrame = -1;
        DestroyTemp(killer);

        Debug.Log("===== RestartTest 결과: PASS " + passCount + " / FAIL " + failCount + " (기대: PASS 25 / FAIL 0) =====");
    }

    // ---------------------------------------------------------------
    // 도우미 함수
    // ---------------------------------------------------------------

    private int CountUpgraded(System.Collections.Generic.List<CardInstance> cards)
    {
        int count = 0;
        foreach (CardInstance card in cards)
        {
            if (card != null && card.isUpgraded)
            {
                count++;
            }
        }
        return count;
    }

    private bool ContainsData(System.Collections.Generic.List<CardInstance> cards, CardData data)
    {
        foreach (CardInstance card in cards)
        {
            if (card != null && card.data == data)
            {
                return true;
            }
        }
        return false;
    }

    private void DestroyTemp(Object obj)
    {
        if (obj == null)
        {
            return;
        }
        if (Application.isPlaying)
        {
            Destroy(obj);
        }
        else
        {
            DestroyImmediate(obj);
        }
    }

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
