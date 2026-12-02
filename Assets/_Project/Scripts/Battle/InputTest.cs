using UnityEngine;

/// <summary>
/// Phase 5-B 자동 테스트: 입력 함수(InputPlayCard / InputEndTurn / InputSelectEnemy) 확인.
/// 키보드와 마우스 클릭이 모두 이 함수들을 거치므로, 여기서 중복 입력 방지와 입력 무시 조건을 확인한다.
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 전제: CombatManager의 Enemies 리스트에 적 2마리(슬라임: 체력 40). (기존 테스트와 같은 구성)
/// 테스트 카드는 코드에서 임시로 만들고 끝나면 지운다. (카드 에셋 연결 불필요)
///
/// "같은 프레임"은 자동 테스트 한 번이 한 프레임 안에서 실행되는 것을 이용한다.
/// "다음 프레임"은 CombatManager.lastActionInputFrame을 -1로 되돌려서 흉내 낸다.
/// 기대 결과: PASS 30 / FAIL 0
/// </summary>
public class InputTest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private int passCount = 0;
    private int failCount = 0;

    // 테스트 중에만 쓰는 임시 카드
    private CardData single;       // 단일 공격: 비용 1, 피해 6
    private CardData sweep;        // 전체 공격: 비용 1, 피해 4
    private CardData randomShot;   // 무작위 공격: 비용 1, 피해 7
    private CardData focus;        // 자신에게 공격력 +2 (2턴), 비용 1
    private CardData expensive;    // 비용 5 (에너지 부족 확인용), 단일 공격 피해 6

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        if (!FindReferences())
        {
            return;
        }

        passCount = 0;
        failCount = 0;
        Debug.Log("===== Phase 5-B 입력 자동 테스트 시작 =====");
        CreateTempCards();

        CombatManager c = combat;
        EnemyController enemyA = c.enemies[0];
        EnemyController enemyB = c.enemies[1];

        // ===== 1. 카드 입력: 같은 프레임 중복 방지 =====
        Prepare(single, single, single);
        CheckBool("1. 첫 카드 입력 처리됨", c.InputPlayCard(0), true);
        Check("1. 손패 3→2", c.cardManager.hand.Count, 2);
        CheckBool("1. 같은 프레임 두 번째 카드 입력(클릭+숫자키) 무시", c.InputPlayCard(0), false);
        Check("1. 무시 - 손패 그대로 2", c.cardManager.hand.Count, 2);
        Check("1. 무시 - 에너지 그대로 2", c.player.energy, 2);
        int logBefore = BattleLog.Count;
        c.InputPlayCard(9);   // 손패 범위 밖 번호(빈 칸) + 같은 프레임
        Check("1. 같은 프레임 빈 칸 번호 입력 - 화면 로그 추가 없음", BattleLog.Count, logBefore);
        CheckBool("1. 같은 프레임 턴 종료 입력도 무시 (카드+턴 종료 동시)", c.InputEndTurn(), false);
        Check("1. 턴 수 그대로 1", c.turnCount, 1);

        NextFrame();
        CheckBool("1. 다음 프레임 - 카드 입력 다시 처리됨", c.InputPlayCard(0), true);
        Check("1. 손패 2→1", c.cardManager.hand.Count, 1);

        // ===== 2. 턴 종료 입력: 같은 프레임 중복 방지 =====
        // 적 턴은 EndPlayerTurn 한 번 안에서 끝나고 바로 다음 플레이어 턴이 시작된다.
        // 그래서 가드가 없으면 같은 프레임 두 번째 입력이 "다음 턴"까지 종료시킨다.
        NextFrame();
        CheckBool("2. 턴 종료 입력 처리됨", c.InputEndTurn(), true);
        Check("2. 턴 수 1→2", c.turnCount, 2);
        CheckBool("2. 같은 프레임 두 번째 턴 종료(버튼+Space) 무시", c.InputEndTurn(), false);
        Check("2. 턴 수 그대로 2 (연달아 종료되지 않음)", c.turnCount, 2);

        // ===== 3. 적 선택 입력 =====
        Prepare(single);
        CheckBool("3. 2번 적 클릭 - 선택 성공", c.InputSelectEnemy(1), true);
        Check("3. 대상 칸 1", c.selectedEnemyIndex, 1);
        c.InputSelectEnemy(0);
        enemyA.combatant.currentHp = 5;   // 선택된 1번 적을 한 번에 쓰러뜨린다
        c.InputPlayCard(0);
        Check("3. 선택된 적 처치 → 남은 2번 적(칸 1)으로 자동 변경", c.selectedEnemyIndex, 1);
        CheckBool("3. 쓰러진 1번 적 클릭 - 선택 실패", c.InputSelectEnemy(0), false);
        Check("3. 대상 그대로 칸 1", c.selectedEnemyIndex, 1);

        // ===== 4. 대상 유형별 카드 (입력 함수 경유) =====
        Prepare(sweep);
        c.InputPlayCard(0);
        CheckBool("4. 전체 공격 - 두 적 모두 40→36",
                  enemyA.combatant.currentHp == 36 && enemyB.combatant.currentHp == 36, true);

        Prepare(randomShot);
        c.InputPlayCard(0);
        int hitCount = (enemyA.combatant.currentHp < 40 ? 1 : 0) + (enemyB.combatant.currentHp < 40 ? 1 : 0);
        Check("4. 무작위 공격 - 정확히 1명만 피해", hitCount, 1);

        Prepare(focus);
        c.InputPlayCard(0);
        Check("4. Self Buff - 플레이어 공격력 보정 +2", c.player.combatant.GetAttackModifier(), 2);

        // ===== 5. 에너지 부족 (흐린 카드도 클릭은 허용, 실패는 로직이 처리) =====
        Prepare(expensive);
        CheckBool("5. 에너지 부족 카드 입력 - 사용 실패", c.InputPlayCard(0), false);
        CheckBool("5. 실패 - 손패 1장·에너지 3 그대로", c.cardManager.hand.Count == 1 && c.player.energy == 3, true);

        // ===== 6. 입력 함수와 기존 PlayCard가 같은 결과 =====
        Prepare(single);
        c.PlayCard(0);
        int hpDirect = enemyA.combatant.currentHp;
        Prepare(single);
        c.InputPlayCard(0);
        Check("6. 입력 함수 결과 = PlayCard 직접 호출 결과 (1번 적 체력 34)", enemyA.combatant.currentHp, hpDirect);

        // ===== 7. 전투 종료 후 입력 무시 =====
        Prepare(single, single, single);
        enemyA.combatant.currentHp = 5;
        enemyB.combatant.currentHp = 5;
        c.PlayCard(0);
        c.PlayCard(0);   // 두 적 모두 처치 → 승리
        CheckBool("7. 준비 - 승리 상태", c.state == BattleState.Victory, true);
        NextFrame();
        logBefore = BattleLog.Count;
        int handBefore = c.cardManager.hand.Count;
        int turnBefore = c.turnCount;
        CheckBool("7. 승리 후 카드 입력 무시", c.InputPlayCard(0), false);
        CheckBool("7. 승리 후 턴 종료 입력 무시", c.InputEndTurn(), false);
        CheckBool("7. 손패·턴 수·화면 로그 변화 없음",
                  c.cardManager.hand.Count == handBefore && c.turnCount == turnBefore && BattleLog.Count == logBefore, true);

        // 패배 상태: 살아 있는 적이 남아 있어도 선택 입력은 무시한다. (SelectEnemy는 상태를 보지 않으므로 입력 함수가 막는다)
        Prepare(single);
        c.state = BattleState.Defeat;   // 패배 상태를 직접 만든다 (테스트용)
        NextFrame();
        CheckBool("7. 패배 후 적 선택 입력 무시 (대상 칸 0 그대로)",
                  !c.InputSelectEnemy(1) && c.selectedEnemyIndex == 0, true);

        // 정리
        Prepare();   // 상태를 정상 전투로 되돌린다
        c.lastActionInputFrame = -1;
        DestroyTempCards();

        Debug.Log("===== InputTest 결과: PASS " + passCount + " / FAIL " + failCount + " (기대: PASS 30 / FAIL 0) =====");
    }

    // ---------------------------------------------------------------
    // 도우미 함수
    // ---------------------------------------------------------------

    /// <summary>새 런 + 새 전투를 시작하고 손패를 지정한 카드로 바꾼다. 입력 가드도 초기화한다.</summary>
    private void Prepare(params CardData[] handCards)
    {
        combat.StartRun();
        combat.StartBattle();
        combat.cardManager.hand.Clear();
        foreach (CardData card in handCards)
        {
            combat.cardManager.hand.Add(new CardInstance(card));
        }
        NextFrame();
    }

    /// <summary>"다음 프레임"을 흉내 낸다. (한 프레임 1회 가드를 초기화)</summary>
    private void NextFrame()
    {
        combat.lastActionInputFrame = -1;
    }

    private void CreateTempCards()
    {
        single = MakeCard("테스트단일", CardType.Attack, TargetType.SingleEnemy, 1, 6);
        sweep = MakeCard("휩쓸기", CardType.Attack, TargetType.AllEnemies, 1, 4);
        randomShot = MakeCard("난사", CardType.Attack, TargetType.RandomEnemy, 1, 7);
        expensive = MakeCard("비싼공격", CardType.Attack, TargetType.SingleEnemy, 5, 6);
        focus = MakeCard("집중", CardType.Buff, TargetType.Self, 1, 2);
        focus.statusEffect = StatusEffectType.AttackUp;
        focus.duration = 2;
    }

    private CardData MakeCard(string cardName, CardType type, TargetType targetType, int cost, int value)
    {
        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardName = cardName;
        card.type = type;
        card.targetType = targetType;
        card.cost = cost;
        card.value = value;
        card.upgradedValue = value;
        return card;
    }

    private void DestroyTempCards()
    {
        DestroyTemp(single);
        DestroyTemp(sweep);
        DestroyTemp(randomShot);
        DestroyTemp(focus);
        DestroyTemp(expensive);
    }

    // 임시로 만든 ScriptableObject를 지운다.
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
