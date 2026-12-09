using UnityEngine;

/// <summary>
/// Phase 10-E 자동 테스트: 마지막 공격 계산 글 (Docs/16 Q1).
///  A. CardDescription.GetCalcResultText 형식 (보정·배수 조합, 음수 보정, 0 잘림, 결과값을 다시 계산하지 않음) - 8개
///  B. 실제 카드 사용 후 PlayerController.lastAttackFormulaText (CombatManager.PlayCard 경로) - 26개
///     - 전투 시작 직후 "" / 타격 · 덧셈 · 곱셈 · 덧셈+곱셈 조합별 글과 실제 피해 일치
///     - 방어·버프 카드와 실패한 공격은 값을 바꾸지 않음 / 적 방어도가 있어도 방어도 적용 전 값 / 전체 공격 / 강화 카드
///     - 새 전투·새 런 시작 시 ""
///
/// CombatManager 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test. (MathFormulaTest와 같은 준비 방식)
/// B는 같은 오브젝트의 CombatManager(SampleScene: 슬라임 2마리, HP 40)로 실제 전투를 진행한다.
/// 카드는 코드에서 임시로 만들고 끝나면 지운다. (에셋 연결 불필요)
/// 기대 결과: PASS 34 / FAIL 0
/// </summary>
public class LastCalcTest : MonoBehaviour
{
    private const int ExpectedPass = 34;

    private int passCount = 0;
    private int failCount = 0;

    private CombatManager combat;
    private PlayerController p;
    private EnemyController enemyA;   // 1번 적 (가장 왼쪽)
    private EnemyController enemyB;   // 2번 적

    // 임시 카드 (MathFormulaTest와 같은 수치)
    private CardData addCard, mulCard, strikeCard, sweepCard, guardCard;

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        passCount = 0;
        failCount = 0;
        Debug.Log("===== LastCalcTest 시작 =====");

        TestFormat();

        CreatePlayCards();
        if (SetupCombat())
        {
            TestRealPlay();
        }
        DestroyPlayCards();

        string result = "===== LastCalcTest 결과: PASS " + passCount + " / FAIL " + failCount + " (기대: PASS " + ExpectedPass + " / FAIL 0) =====";
        if (failCount == 0 && passCount == ExpectedPass)
        {
            Debug.Log(result);
        }
        else
        {
            Debug.LogError(result);
        }
    }

    // ---------------------------------------------------------------
    // A. 글 형식 (8)
    // ---------------------------------------------------------------
    private void TestFormat()
    {
        CheckText("A1 둘 다 없음", CardDescription.GetCalcResultText(6, 0, 1, 6), "6");
        CheckText("A2 보정만", CardDescription.GetCalcResultText(6, 2, 1, 8), "6 + 2 = 8");
        CheckText("A3 음수 보정만", CardDescription.GetCalcResultText(6, -2, 1, 4), "6 - 2 = 4");
        CheckText("A4 배수만", CardDescription.GetCalcResultText(6, 0, 2, 12), "6 × 2 = 12");
        CheckText("A5 보정 + 배수", CardDescription.GetCalcResultText(6, 2, 2, 16), "(6 + 2) × 2 = 16");
        CheckText("A6 음수 보정 + 배수", CardDescription.GetCalcResultText(6, -2, 2, 8), "(6 - 2) × 2 = 8");
        CheckText("A7 0으로 잘린 결과도 받은 값 그대로", CardDescription.GetCalcResultText(3, -5, 2, 0), "(3 - 5) × 2 = 0");
        // 함수가 결과를 다시 계산하지 않는다는 확인: 일부러 다른 값을 넘기면 그 값이 그대로 나온다
        CheckText("A8 결과는 넘겨받은 값 그대로 (재계산 없음)", CardDescription.GetCalcResultText(6, 2, 1, 99), "6 + 2 = 99");
    }

    // ---------------------------------------------------------------
    // B. 실제 카드 사용 (26)
    // ---------------------------------------------------------------
    private void TestRealPlay()
    {
        // 전투 시작 직후에는 마지막 계산이 없다
        Prepare(strikeCard);
        CheckText("B1 전투 시작 직후 \"\"", p.lastAttackFormulaText, "");

        // 타격만
        CheckText("B2 타격 → \"6\"", PlayAndText(out int lost), "6");
        Check("B3 타격 실제 피해 6", lost, 6);

        // 덧셈 강화 → 타격
        Prepare(addCard, strikeCard);
        combat.PlayCard(0);
        CheckText("B4 덧셈 강화 후 타격", PlayAndText(out lost), "6 + 2 = 8");
        Check("B5 실제 피해 8", lost, 8);

        // 곱셈 증폭 → 타격
        Prepare(mulCard, strikeCard);
        combat.PlayCard(0);
        CheckText("B6 곱셈 증폭 후 타격", PlayAndText(out lost), "6 × 2 = 12");
        Check("B7 실제 피해 12", lost, 12);

        // 덧셈 강화 → 곱셈 증폭 → 타격
        Prepare(addCard, mulCard, strikeCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        CheckText("B8 덧셈 + 곱셈 후 타격", PlayAndText(out lost), "(6 + 2) × 2 = 16");
        Check("B9 실제 피해 16", lost, 16);

        // 방어 카드는 값을 바꾸지 않는다
        Prepare(strikeCard, guardCard);
        combat.PlayCard(0);
        Check("B10 수비 사용 성공", combat.PlayCard(0) ? 1 : 0, 1);
        CheckText("B11 수비 사용 후에도 \"6\" 유지", p.lastAttackFormulaText, "6");

        // 버프 카드도 값을 바꾸지 않는다 (다음 공격부터 반영)
        Prepare(strikeCard, addCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        CheckText("B12 덧셈 강화 사용 후에도 \"6\" 유지", p.lastAttackFormulaText, "6");

        // 적 방어도 5: 글은 방어도 적용 전 값, 실제 체력 피해는 1
        Prepare(strikeCard);
        enemyA.combatant.GainBlock(5);
        CheckText("B13 방어도 있는 적 → 방어도 적용 전 \"6\"", PlayAndText(out lost), "6");
        Check("B14 체력 피해 1 (방어도 5 막음)", lost, 1);

        // 전체 공격: 대상마다 같은 계산, 마지막 대상 값
        Prepare(sweepCard);
        int hpA = enemyA.combatant.currentHp;
        int hpB = enemyB.combatant.currentHp;
        combat.PlayCard(0);
        CheckText("B15 휩쓸기 → \"4\"", p.lastAttackFormulaText, "4");
        Check("B16 1번 적 피해 4", hpA - enemyA.combatant.currentHp, 4);
        Check("B17 2번 적 피해 4 (마지막 대상)", hpB - enemyB.combatant.currentHp, 4);

        // 강화 카드: 강화 수치가 기본값
        Prepare();
        CardInstance upgraded = new CardInstance(strikeCard);
        upgraded.Upgrade();
        combat.cardManager.hand.Add(upgraded);
        CheckText("B18 강화 타격 → \"9\"", PlayAndText(out lost), "9");
        Check("B19 실제 피해 9", lost, 9);

        // 덧셈 강화 → 강화 타격
        Prepare(addCard);
        CardInstance upgraded2 = new CardInstance(strikeCard);
        upgraded2.Upgrade();
        combat.cardManager.hand.Add(upgraded2);
        combat.PlayCard(0);
        CheckText("B20 덧셈 후 강화 타격", PlayAndText(out lost), "9 + 2 = 11");
        Check("B21 실제 피해 11", lost, 11);

        // 공격 카드 사용 실패(에너지 부족)는 값을 바꾸지 않는다
        Prepare(strikeCard, strikeCard, strikeCard, strikeCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        combat.PlayCard(0);
        p.combatant.statusEffects.Add(new StatusEffect(StatusEffectType.MathAttackUp, 2, 1));   // 다음 공격이 됐다면 글이 바뀌었을 것
        Check("B22 에너지 0에서 공격 실패", combat.PlayCard(0) ? 1 : 0, 0);
        CheckText("B23 실패한 공격은 값을 바꾸지 않음", p.lastAttackFormulaText, "6");

        // 새 전투 시작 → ""
        combat.StartBattle();
        CheckText("B24 새 전투 시작 → \"\"", p.lastAttackFormulaText, "");

        // 새 런 + 새 전투 시작 → ""
        Prepare(strikeCard);
        combat.PlayCard(0);
        combat.StartRun();
        combat.StartBattle();
        CheckText("B25 새 런 시작 → \"\"", p.lastAttackFormulaText, "");
        Check("B26 공격 글은 플레이어 체력에 영향 없음 (체력 = 최대)", p.combatant.currentHp, p.combatant.maxHp);
    }

    // 손패 0번 카드를 1번 적에게 쓰고, 글과 1번 적 체력 피해를 돌려준다
    private string PlayAndText(out int hpLost)
    {
        int before = enemyA.combatant.currentHp;
        combat.PlayCard(0);
        hpLost = before - enemyA.combatant.currentHp;
        return p.lastAttackFormulaText;
    }

    // ---------------------------------------------------------------
    // 준비 도우미 (MathFormulaTest와 같은 방식)
    // ---------------------------------------------------------------
    private void CreatePlayCards()
    {
        addCard = MakeMathCard("덧셈 강화", StatusEffectType.MathAttackUp, 2, 3);
        mulCard = MakeMathCard("곱셈 증폭", StatusEffectType.AttackMultiplier, 2, 3);
        strikeCard = MakePlayCard("타격", CardType.Attack, TargetType.SingleEnemy, 6, 9);
        sweepCard = MakePlayCard("휩쓸기", CardType.Attack, TargetType.AllEnemies, 4, 6);
        guardCard = MakePlayCard("수비", CardType.Defend, TargetType.Self, 5, 8);
    }

    private void DestroyPlayCards()
    {
        DestroyTemp(addCard);
        DestroyTemp(mulCard);
        DestroyTemp(strikeCard);
        DestroyTemp(sweepCard);
        DestroyTemp(guardCard);
    }

    private CardData MakePlayCard(string cardName, CardType type, TargetType target, int value, int upgradedValue)
    {
        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardName = cardName;
        card.type = type;
        card.targetType = target;
        card.cost = 1;
        card.value = value;
        card.upgradedValue = upgradedValue;
        return card;
    }

    private CardData MakeMathCard(string cardName, StatusEffectType effect, int value, int upgradedValue)
    {
        CardData card = MakePlayCard(cardName, CardType.Buff, TargetType.Self, value, upgradedValue);
        card.statusEffect = effect;
        card.duration = 1;
        card.mathCategory = MathCategory.Arithmetic;
        return card;
    }

    /// <summary>같은 오브젝트의 CombatManager와 적 2마리를 확인한다. 없으면 FAIL 1개를 남기고 B 구역을 건너뛴다.</summary>
    private bool SetupCombat()
    {
        combat = GetComponent<CombatManager>();
        if (combat == null || combat.player == null || combat.cardManager == null || combat.enemies == null || combat.enemies.Count < 2)
        {
            failCount++;
            Debug.LogError("FAIL  준비 실패: 같은 오브젝트에 CombatManager(Player·CardManager 연결, 적 2마리)가 필요하다. (SampleScene의 CombatManager 오브젝트에 붙이자)");
            return false;
        }
        p = combat.player;
        enemyA = combat.enemies[0];
        enemyB = combat.enemies[1];
        return true;
    }

    // 새 런 + 새 전투를 시작하고(적 체력 40, 에너지 3), 손패를 지정한 카드들로 바꾼 뒤 1번 적을 대상으로 고른다.
    private void Prepare(params CardData[] handCards)
    {
        combat.StartRun();
        combat.StartBattle();
        combat.cardManager.hand.Clear();
        foreach (CardData card in handCards)
        {
            combat.cardManager.hand.Add(new CardInstance(card));
        }
        combat.SelectEnemy(0);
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

    // 문자열 비교
    private void CheckText(string name, string actual, string expected)
    {
        if (actual == expected)
        {
            passCount++;
            Debug.Log("PASS  " + name + " (\"" + actual + "\")");
        }
        else
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (기대: \"" + expected + "\", 실제: \"" + actual + "\")");
        }
    }
}
