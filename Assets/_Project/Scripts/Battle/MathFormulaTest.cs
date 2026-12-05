using UnityEngine;

/// <summary>
/// Phase 6-A 자동 테스트: 수학 공식 시스템 1차의 "규칙과 데이터 구조" 확인.
/// (ChatGPT Q1~Q4 결정 Docs/10 + 사용자 승인 반영)
///  A. 피해 계산식 Max(0, (기본 + 공격력 증가 - 공격력 감소 + 덧셈 보정) × 배수)  (Combatant.GetFinalCardAttack)
///  B. 수학 효과(공격 배수·덧셈 보정) 상태 효과 규칙, 집중(AttackUp)과 따로 유지·합산 (Q1)
///  R. 수학 효과 재적용: 더 큰 수치·더 긴 지속시간을 각각 따로 유지 (Q2) / 기존 AttackUp은 기존 규칙 (Q3)
///  C. 표시 문구 ("덧셈 보정 +2 (1턴)", "공격 배수 ×2 (1턴)")와 enum 번호 보존
///  D. 카드 수학 데이터 (mathCategory / formulaText / upgradedFormulaText)
///  E. 적 경로 보호: 수학 효과는 적에게 걸리지 않음(경고 로그), 적 공격·예고·기존 적 버프는 그대로 (Q4)
/// Phase 6-B (실제 카드 사용 경로: CombatManager.PlayCard → PlayerController, 카드 설명, 전투 로그)
///  F. 실제 공격 피해 (단일·전체·무작위, 방어 카드는 미적용, 턴 종료 후 만료)
///  G. 카드 설명 숫자 = 실제 피해 (Docs/10 추가 요청 2: 집중 + 덧셈 보정 합산 포함)
///  H. 수학 Buff 카드 자체 설명 ("이번 턴 공격 피해 +2" / "×2")
///  I. 카드로 재적용 (덧셈 강화 → 덧셈 강화+ 등)
///  J. 전투 로그 (피해 숫자, Buff 로그의 실제 걸린 효과, 적 대상 수학 카드 데이터 실수)
///
/// CombatManager 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
/// F~J는 같은 오브젝트의 CombatManager(SampleScene: 슬라임 2마리, HP 40)로 실제 전투를 진행한다.
/// 카드·적 에셋 연결 불필요 (임시 데이터를 코드에서 만들고 끝나면 지운다).
/// E·J 구역에서 "플레이어 전용 효과라 적용하지 않는다" 경고(노란색)가 나오는 것은 정상이다.
/// 기대 결과: PASS 178 / FAIL 0 (6-A 107 + 6-B 71)
/// </summary>
public class MathFormulaTest : MonoBehaviour
{
    private int passCount = 0;
    private int failCount = 0;

    // 6-B 실제 전투용 (같은 오브젝트의 CombatManager를 쓴다)
    private CombatManager combat;
    private PlayerController p;
    private EnemyController enemyA;   // 1번 적 (가장 왼쪽)
    private EnemyController enemyB;   // 2번 적

    // 6-B 임시 카드 (기존 테스트와 같은 수치, 최종 밸런스 아님)
    private CardData addCard, mulCard, focusCard, strikeCard, sweepCard, randomCard, guardCard, enemyMulCard;

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        passCount = 0;
        failCount = 0;
        Debug.Log("===== MathFormulaTest 시작 =====");

        TestCalculation();
        TestStatusRules();
        TestReapply();
        TestTexts();
        TestCardData();
        TestEnemyPath();

        // ----- Phase 6-B -----
        CreatePlayCards();
        TestMathBuffDescription();
        if (SetupCombat())
        {
            TestCardPlay();
            TestDescriptionMatch();
            TestCardReapply();
            TestBattleLog();
        }
        DestroyPlayCards();

        Debug.Log("===== MathFormulaTest 결과: PASS " + passCount + " / FAIL " + failCount + " (기대: PASS 178 / FAIL 0) =====");
    }

    // ---------------------------------------------------------------
    // F. 실제 공격 피해 (Phase 6-B) - 17개
    // ---------------------------------------------------------------
    private void TestCardPlay()
    {
        Prepare(addCard, strikeCard);
        Check("F1 덧셈 강화 사용 성공", combat.PlayCard(0) ? 1 : 0, 1);
        Check("F2 덧셈 보정 +2", Amount(p.combatant, StatusEffectType.MathAttackUp), 2);
        Check("F3 덧셈 보정 지속 1", Turns(p.combatant, StatusEffectType.MathAttackUp), 1);
        Check("F4 덧셈 후 타격 = 8", Hit(0), 8);

        Prepare(mulCard, strikeCard);
        combat.PlayCard(0);
        Check("F5 곱셈 후 타격 = 12", Hit(0), 12);

        Prepare(addCard, mulCard, strikeCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        Check("F6 덧셈 + 곱셈 후 타격 = 16", Hit(0), 16);
        Check("F7 카드 3장 사용 - 에너지 3 → 0", p.energy, 0);

        Prepare(addCard, mulCard);
        AddUpgraded(strikeCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        Check("F8 덧셈 + 곱셈 후 강화 타격 = 22", Hit(0), 22);

        Prepare(focusCard, addCard, strikeCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        Check("F9 집중 + 덧셈 후 타격 = 10 (Q1 합산)", Hit(0), 10);

        Prepare(focusCard, addCard, mulCard, strikeCard);
        p.energy = 4;
        combat.PlayCard(0);
        combat.PlayCard(0);
        combat.PlayCard(0);
        Check("F10 집중 + 덧셈 + 곱셈 후 타격 = 20", Hit(0), 20);

        Prepare(mulCard, sweepCard);
        combat.PlayCard(0);
        int hpA = enemyA.combatant.currentHp;
        int hpB = enemyB.combatant.currentHp;
        combat.PlayCard(0);
        Check("F11 곱셈 후 휩쓸기 - 1번 적 8", hpA - enemyA.combatant.currentHp, 8);
        Check("F12 곱셈 후 휩쓸기 - 2번 적 8", hpB - enemyB.combatant.currentHp, 8);

        Prepare(mulCard, randomCard);
        combat.PlayCard(0);
        int sumBefore = enemyA.combatant.currentHp + enemyB.combatant.currentHp;
        combat.PlayCard(0);
        Check("F13 곱셈 후 난사 - 맞은 적에게 14", sumBefore - (enemyA.combatant.currentHp + enemyB.combatant.currentHp), 14);

        Prepare(addCard, mulCard, guardCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        combat.PlayCard(0);
        Check("F14 방어 카드는 덧셈·배수 미적용 - 방어도 5", p.combatant.block, 5);

        Prepare(mulCard, strikeCard);
        combat.PlayCard(0);
        combat.EndPlayerTurn();   // 플레이어 턴 종료 → 배수 만료 → 적 턴(공격 7, 7) → 다음 플레이어 턴
        Check("F15 턴 종료 후 배수 만료 (배수 1)", p.combatant.GetAttackMultiplier(), 1);
        Check("F16 적 공격은 그대로 7 + 7 (체력 70 → 56)", p.combatant.currentHp, 56);
        SetHand(strikeCard);
        Check("F17 다음 턴 타격 = 6", Hit(0), 6);
    }

    // ---------------------------------------------------------------
    // G. 카드 설명 숫자 = 실제 피해 (Phase 6-B, Docs/10 추가 요청 2) - 26개
    // ---------------------------------------------------------------
    private void TestDescriptionMatch()
    {
        Prepare(strikeCard);
        DescAndHit("G1 보정 없음", "적 1명에게 피해 6", 6);

        Prepare(strikeCard);
        Buff(StatusEffectType.MathAttackUp, 2);
        DescAndHit("G2 덧셈 +2", "적 1명에게 피해 8 (기본 6 + 보정 2)", 8);

        Prepare(strikeCard);
        Buff(StatusEffectType.AttackMultiplier, 2);
        DescAndHit("G3 곱셈 ×2", "적 1명에게 피해 12 (기본 6 × 2)", 12);

        Prepare(strikeCard);
        Buff(StatusEffectType.MathAttackUp, 2);
        Buff(StatusEffectType.AttackMultiplier, 2);
        DescAndHit("G4 덧셈 +2, 곱셈 ×2", "적 1명에게 피해 16 ((기본 6 + 보정 2) × 2)", 16);

        Prepare(strikeCard);
        Buff(StatusEffectType.AttackUp, 2);
        Buff(StatusEffectType.MathAttackUp, 2);
        DescAndHit("G5 집중 +2, 덧셈 +2 (합산 보정 4)", "적 1명에게 피해 10 (기본 6 + 보정 4)", 10);

        Prepare(strikeCard);
        Buff(StatusEffectType.AttackUp, 2);
        Buff(StatusEffectType.MathAttackUp, 2);
        Buff(StatusEffectType.AttackMultiplier, 2);
        DescAndHit("G6 집중 +2, 덧셈 +2, 곱셈 ×2", "적 1명에게 피해 20 ((기본 6 + 보정 4) × 2)", 20);

        Prepare();
        AddUpgraded(strikeCard);
        Buff(StatusEffectType.MathAttackUp, 2);
        Buff(StatusEffectType.AttackMultiplier, 2);
        DescAndHit("G7 강화 타격, 덧셈 +2, 곱셈 ×2", "적 1명에게 피해 22 ((기본 9 + 보정 2) × 2)", 22);

        Prepare(strikeCard);
        Buff(StatusEffectType.AttackDown, 2);
        Buff(StatusEffectType.AttackMultiplier, 2);
        DescAndHit("G8 감소 -2, 곱셈 ×2", "적 1명에게 피해 8 ((기본 6 - 보정 2) × 2)", 8);

        Prepare(strikeCard);
        Buff(StatusEffectType.AttackDown, 8);
        Buff(StatusEffectType.AttackMultiplier, 2);
        DescAndHit("G9 감소 -8, 곱셈 ×2 (최소 0)", "적 1명에게 피해 0 ((기본 6 - 보정 8) × 2)", 0);

        Prepare(strikeCard);
        Buff(StatusEffectType.AttackMultiplier, 3);
        DescAndHit("G10 곱셈 ×3", "적 1명에게 피해 18 (기본 6 × 3)", 18);

        Prepare(sweepCard);
        Buff(StatusEffectType.AttackMultiplier, 2);
        CheckText("G11 전체 공격 설명", HandDesc(0), "모든 적에게 피해 8 (기본 4 × 2)");
        int hpB = enemyB.combatant.currentHp;
        combat.PlayCard(0);
        Check("G12 전체 공격 실제 - 2번 적 8", hpB - enemyB.combatant.currentHp, 8);

        Prepare(randomCard);
        Buff(StatusEffectType.MathAttackUp, 2);
        Buff(StatusEffectType.AttackMultiplier, 2);
        CheckText("G13 무작위 공격 설명", HandDesc(0), "무작위 적 1명에게 피해 18 ((기본 7 + 보정 2) × 2)");
        int sumBefore = enemyA.combatant.currentHp + enemyB.combatant.currentHp;
        combat.PlayCard(0);
        Check("G14 무작위 공격 실제 18", sumBefore - (enemyA.combatant.currentHp + enemyB.combatant.currentHp), 18);

        Prepare(guardCard);
        Buff(StatusEffectType.MathAttackUp, 2);
        Buff(StatusEffectType.AttackMultiplier, 2);
        CheckText("G15 방어 카드 설명 그대로", HandDesc(0), "방어도 5 획득");
        combat.PlayCard(0);
        Check("G16 방어 카드 실제 방어도 5", p.combatant.block, 5);
    }

    // ---------------------------------------------------------------
    // H. 수학 Buff 카드 자체 설명 (Phase 6-B, 사용자 승인 Q7) - 10개
    // ---------------------------------------------------------------
    private void TestMathBuffDescription()
    {
        CheckText("H1 덧셈 강화", CardDescription.Get(new CardInstance(addCard)), "이번 턴 공격 피해 +2");
        CheckText("H2 덧셈 강화+", CardDescription.Get(Upgraded(addCard)), "이번 턴 공격 피해 +3");
        CheckText("H3 곱셈 증폭", CardDescription.Get(new CardInstance(mulCard)), "이번 턴 공격 피해 ×2");
        CheckText("H4 곱셈 증폭+", CardDescription.Get(Upgraded(mulCard)), "이번 턴 공격 피해 ×3");

        CardData twoTurn = MakeMathCard("2턴덧셈", StatusEffectType.MathAttackUp, 2, 3, "+2", "+3");
        twoTurn.duration = 2;
        CheckText("H5 지속 2턴 수학 카드", CardDescription.Get(new CardInstance(twoTurn)), "공격 피해 +2 (2턴)");
        CardData noneMath = MakeMathCard("효과없음수학", StatusEffectType.None, 2, 3, "+2", "+3");
        CheckText("H6 효과 미지정 수학 카드 - 기존 오류 문구", CardDescription.Get(new CardInstance(noneMath)), "사용 불가: 효과 미지정");
        CardData zeroMath = MakeMathCard("지속0수학", StatusEffectType.MathAttackUp, 2, 3, "+2", "+3");
        zeroMath.duration = 0;
        CheckText("H7 지속 0 수학 카드 - 기존 문구", CardDescription.Get(new CardInstance(zeroMath)), "효과 없음");

        CheckText("H8 집중(수학 카드 아님) 문구 그대로", CardDescription.Get(new CardInstance(focusCard)), "공격력 +2 (2턴)");
        Combatant user = MakePlayer();
        user.ApplyStatus(StatusEffectType.MathAttackUp, 3, 1);
        user.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        CheckText("H9 보정이 있어도 덧셈 강화 문구 그대로", CardDescription.Get(new CardInstance(addCard), user), "이번 턴 공격 피해 +2");
        CheckText("H10 보정이 있어도 곱셈 증폭+ 문구 그대로", CardDescription.Get(Upgraded(mulCard), user), "이번 턴 공격 피해 ×3");

        DestroyTemp(twoTurn);
        DestroyTemp(noneMath);
        DestroyTemp(zeroMath);
    }

    // ---------------------------------------------------------------
    // I. 카드로 재적용 (Phase 6-B, Q2) - 8개
    // ---------------------------------------------------------------
    private void TestCardReapply()
    {
        Prepare(addCard);
        AddUpgraded(addCard);
        combat.PlayCard(0);   // +2
        combat.PlayCard(0);   // +3
        Check("I1 덧셈 강화 → 덧셈 강화+ = +3", Amount(p.combatant, StatusEffectType.MathAttackUp), 3);
        Check("I2 지속시간 1", Turns(p.combatant, StatusEffectType.MathAttackUp), 1);

        Prepare();
        AddUpgraded(addCard);
        combat.cardManager.hand.Add(new CardInstance(addCard));
        combat.PlayCard(0);   // +3
        combat.PlayCard(0);   // +2
        Check("I3 덧셈 강화+ → 덧셈 강화 = +3 유지", Amount(p.combatant, StatusEffectType.MathAttackUp), 3);

        Prepare(mulCard);
        AddUpgraded(mulCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        Check("I4 곱셈 증폭 → 곱셈 증폭+ = ×3", p.combatant.GetAttackMultiplier(), 3);

        Prepare();
        AddUpgraded(mulCard);
        combat.cardManager.hand.Add(new CardInstance(mulCard));
        combat.PlayCard(0);
        combat.PlayCard(0);
        Check("I5 곱셈 증폭+ → 곱셈 증폭 = ×3 유지", p.combatant.GetAttackMultiplier(), 3);

        Prepare(focusCard, addCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        Check("I6 집중 위에 덧셈 강화 - 집중 지속 2 그대로", Turns(p.combatant, StatusEffectType.AttackUp), 2);
        Check("I7 덧셈 보정 지속 1", Turns(p.combatant, StatusEffectType.MathAttackUp), 1);
        Check("I8 효과 2개 (따로 유지)", p.combatant.statusEffects.Count, 2);
    }

    // ---------------------------------------------------------------
    // J. 전투 로그 (Phase 6-B) - 10개
    // ---------------------------------------------------------------
    private void TestBattleLog()
    {
        Prepare(addCard, mulCard, strikeCard);
        combat.PlayCard(0);
        CheckText("J1 덧셈 강화 로그", LastLog(), "플레이어가 덧셈 강화 사용: 덧셈 보정 +2 (1턴)");
        combat.PlayCard(0);
        CheckText("J2 곱셈 증폭 로그", LastLog(), "플레이어가 곱셈 증폭 사용: 공격 배수 ×2 (1턴)");
        combat.PlayCard(0);
        Check("J3 공격 로그 피해 16 (" + LastLog() + ")", LastLog().EndsWith("에게 피해 16") ? 1 : 0, 1);

        Prepare(focusCard, addCard, mulCard, strikeCard);
        p.energy = 4;
        combat.PlayCard(0);
        combat.PlayCard(0);
        combat.PlayCard(0);
        combat.PlayCard(0);
        Check("J4 집중 + 덧셈 + 곱셈 공격 로그 피해 20 (" + LastLog() + ")", LastLog().EndsWith("에게 피해 20") ? 1 : 0, 1);

        Prepare(addCard);
        AddUpgraded(addCard);
        combat.PlayCard(0);
        combat.PlayCard(0);
        CheckText("J5 재적용 로그는 실제 걸린 값", LastLog(), "플레이어가 덧셈 강화+ 사용: 덧셈 보정 +3 (1턴)");

        // 데이터 실수: 적 대상 곱셈 카드 → 카드는 사용되지만 적에게 효과는 걸리지 않음 (경고 로그)
        Prepare(enemyMulCard);
        Check("J6 적 대상 곱셈 카드 - 카드 사용은 성공", combat.PlayCard(0) ? 1 : 0, 1);
        Check("J7 에너지는 지불 (3 → 2)", p.energy, 2);
        Check("J8 1번 적 효과 0개", enemyA.combatant.statusEffects.Count, 0);
        Check("J9 로그 '효과 없음' (" + LastLog() + ")", LastLog().EndsWith("효과 없음") ? 1 : 0, 1);
        Check("J10 카드는 버림 더미로", combat.cardManager.discardPile.Count, 1);
    }

    // ----- 6-B 도우미 -----

    private void CreatePlayCards()
    {
        addCard = MakeMathCard("덧셈 강화", StatusEffectType.MathAttackUp, 2, 3, "+2", "+3");
        mulCard = MakeMathCard("곱셈 증폭", StatusEffectType.AttackMultiplier, 2, 3, "×2", "×3");
        enemyMulCard = MakeMathCard("적대상곱셈", StatusEffectType.AttackMultiplier, 2, 3, "×2", "×3");
        enemyMulCard.targetType = TargetType.SingleEnemy;   // 데이터 실수 재현용
        focusCard = MakePlayCard("집중", CardType.Buff, TargetType.Self, 2, 3);
        focusCard.statusEffect = StatusEffectType.AttackUp;
        focusCard.duration = 2;
        strikeCard = MakePlayCard("타격", CardType.Attack, TargetType.SingleEnemy, 6, 9);
        sweepCard = MakePlayCard("휩쓸기", CardType.Attack, TargetType.AllEnemies, 4, 6);
        randomCard = MakePlayCard("난사", CardType.Attack, TargetType.RandomEnemy, 7, 10);
        guardCard = MakePlayCard("수비", CardType.Defend, TargetType.Self, 5, 8);
    }

    private void DestroyPlayCards()
    {
        DestroyTemp(addCard);
        DestroyTemp(mulCard);
        DestroyTemp(enemyMulCard);
        DestroyTemp(focusCard);
        DestroyTemp(strikeCard);
        DestroyTemp(sweepCard);
        DestroyTemp(randomCard);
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

    /// <summary>같은 오브젝트의 CombatManager와 적 2마리를 확인한다. 없으면 FAIL 1개를 남기고 6-B 실전 구역을 건너뛴다.</summary>
    private bool SetupCombat()
    {
        combat = GetComponent<CombatManager>();
        if (combat == null || combat.player == null || combat.cardManager == null || combat.enemies == null || combat.enemies.Count < 2)
        {
            failCount++;
            Debug.LogError("FAIL  6-B 준비 실패: 같은 오브젝트에 CombatManager(Player·CardManager 연결, 적 2마리)가 필요하다. (SampleScene의 CombatManager 오브젝트에 붙이자)");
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
        SetHand(handCards);
        combat.SelectEnemy(0);
    }

    private void SetHand(params CardData[] handCards)
    {
        combat.cardManager.hand.Clear();
        foreach (CardData card in handCards)
        {
            combat.cardManager.hand.Add(new CardInstance(card));
        }
    }

    private void AddUpgraded(CardData data)
    {
        combat.cardManager.hand.Add(Upgraded(data));
    }

    private CardInstance Upgraded(CardData data)
    {
        CardInstance card = new CardInstance(data);
        card.Upgrade();
        return card;
    }

    // 플레이어에게 효과를 직접 건다 (지속 1). 플레이어에게 공격력 감소가 걸리는 수단이 게임에 없어서 테스트에서 직접 건다.
    private void Buff(StatusEffectType type, int amount)
    {
        p.combatant.ApplyStatus(type, amount, 1);
    }

    // 손패 handIndex번째 카드의 보정 반영 설명 (UI와 같은 호출)
    private string HandDesc(int handIndex)
    {
        return CardDescription.Get(combat.cardManager.hand[handIndex], p.combatant);
    }

    // 1번 적을 대상으로 손패 handIndex번째 카드를 쓰고, 1번 적이 잃은 체력을 돌려준다. (방어도 0 전제)
    private int Hit(int handIndex)
    {
        combat.SelectEnemy(0);
        int before = enemyA.combatant.currentHp;
        combat.PlayCard(handIndex);
        return before - enemyA.combatant.currentHp;
    }

    // 손패 첫 카드의 설명을 확인한 뒤 실제로 써서, 설명 숫자와 같은 피해가 들어가는지 확인한다. (2개 검사)
    private void DescAndHit(string name, string expectedDesc, int expectedDamage)
    {
        CheckText(name + " - 설명", HandDesc(0), expectedDesc);
        Check(name + " - 실제 피해 = 설명 숫자", Hit(0), expectedDamage);
    }

    private string LastLog()
    {
        return BattleLog.GetRecentText(1);
    }

    private int Amount(Combatant target, StatusEffectType type)
    {
        StatusEffect effect = target.FindStatus(type);
        return effect != null ? effect.amount : 0;
    }

    private int Turns(Combatant target, StatusEffectType type)
    {
        StatusEffect effect = target.FindStatus(type);
        return effect != null ? effect.turnsLeft : 0;
    }

    // ---------------------------------------------------------------
    // A. 피해 계산식 (결정서 09 3장 예시 + Q1 합산) - 18개
    // ---------------------------------------------------------------
    private void TestCalculation()
    {
        Combatant none = MakePlayer();
        Check("A1 효과 없음 - 배수 1", none.GetAttackMultiplier(), 1);
        Check("A2 기본 6 = 6", none.GetFinalCardAttack(6), 6);

        Combatant add = MakePlayer();
        add.ApplyStatus(StatusEffectType.AttackUp, 2, 1);
        Check("A3 기본 6 + 집중 2 = 8", add.GetFinalCardAttack(6), 8);
        Check("A4 수학 효과 없으면 기존 GetFinalAttack과 같음", add.GetFinalCardAttack(6), add.GetFinalAttack(6));

        Combatant mul = MakePlayer();
        mul.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        Check("A5 기본 6 × 2 = 12", mul.GetFinalCardAttack(6), 12);

        Combatant both = MakePlayer();
        both.ApplyStatus(StatusEffectType.AttackUp, 2, 1);
        both.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        Check("A6 (기본 6 + 보정 2) × 2 = 16", both.GetFinalCardAttack(6), 16);
        Check("A7 강화 기본 9, 보정 2, 배수 2 = 22", both.GetFinalCardAttack(9), 22);

        Combatant mul3 = MakePlayer();
        mul3.ApplyStatus(StatusEffectType.AttackMultiplier, 3, 1);
        Check("A8 기본 6 × 3 = 18", mul3.GetFinalCardAttack(6), 18);
        Check("A9 기본 0 × 3 = 0", mul3.GetFinalCardAttack(0), 0);

        Combatant down = MakePlayer();
        down.ApplyStatus(StatusEffectType.AttackDown, 2, 1);
        down.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        Check("A10 (기본 6 - 보정 2) × 2 = 8", down.GetFinalCardAttack(6), 8);

        Combatant zero = MakePlayer();
        zero.ApplyStatus(StatusEffectType.AttackDown, 8, 1);
        zero.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        Check("A11 (기본 6 - 보정 8) × 2 → 최소 0", zero.GetFinalCardAttack(6), 0);

        Combatant cancel = MakePlayer();
        cancel.ApplyStatus(StatusEffectType.AttackUp, 2, 1);
        cancel.ApplyStatus(StatusEffectType.AttackDown, 2, 1);
        cancel.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        Check("A12 (+2와 -2 상쇄) × 2 = 12", cancel.GetFinalCardAttack(6), 12);

        Combatant math = MakePlayer();
        math.ApplyStatus(StatusEffectType.MathAttackUp, 2, 1);
        Check("A13 기본 6 + 덧셈 보정 2 = 8", math.GetFinalCardAttack(6), 8);

        // Q1 예시: 집중 +2 (2턴) + 덧셈 강화 +2 (1턴) → 이번 턴 총 +4
        Combatant sum = MakePlayer();
        sum.ApplyStatus(StatusEffectType.AttackUp, 2, 2);
        sum.ApplyStatus(StatusEffectType.MathAttackUp, 2, 1);
        Check("A14 집중 +2와 덧셈 보정 +2 합산 보정 = 4", sum.GetCardAttackModifier(), 4);
        Check("A15 기본 6 + 보정 4 = 10", sum.GetFinalCardAttack(6), 10);
        sum.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        Check("A16 (기본 6 + 보정 4) × 2 = 20", sum.GetFinalCardAttack(6), 20);
        Check("A17 (강화 기본 9 + 보정 4) × 2 = 26", sum.GetFinalCardAttack(9), 26);

        Combatant mixDown = MakePlayer();
        mixDown.ApplyStatus(StatusEffectType.AttackDown, 4, 1);
        mixDown.ApplyStatus(StatusEffectType.MathAttackUp, 3, 1);
        mixDown.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        Check("A18 (기본 6 - 감소 4 + 덧셈 3) × 2 = 10", mixDown.GetFinalCardAttack(6), 10);
    }

    // ---------------------------------------------------------------
    // B. 수학 효과 상태 규칙, 기존 AttackUp과 충돌 없음 (추가 요청 1) - 28개
    // ---------------------------------------------------------------
    private void TestStatusRules()
    {
        Combatant unit = MakePlayer();
        Check("B1 배수 ×2 적용 성공", unit.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1) ? 1 : 0, 1);
        Check("B2 적용 후 배수 2", unit.GetAttackMultiplier(), 2);

        Combatant ignore = MakePlayer();
        Check("B3 수치 0 무시", ignore.ApplyStatus(StatusEffectType.AttackMultiplier, 0, 1) ? 1 : 0, 0);
        Check("B4 수치 음수 무시", ignore.ApplyStatus(StatusEffectType.MathAttackUp, -2, 1) ? 1 : 0, 0);
        Check("B5 지속시간 0 무시", ignore.ApplyStatus(StatusEffectType.MathAttackUp, 2, 0) ? 1 : 0, 0);
        Check("B6 무시된 뒤 배수 1, 덧셈 0, 효과 0개",
              (ignore.GetAttackMultiplier() == 1 && ignore.GetMathAttackBonus() == 0 && ignore.statusEffects.Count == 0) ? 1 : 0, 1);

        // 덧셈 보정은 기존 공격력 보정(적 경로 공용)에 섞이지 않는다
        Combatant math = MakePlayer();
        math.ApplyStatus(StatusEffectType.MathAttackUp, 2, 1);
        Check("B7 덧셈 보정 수치 2", math.GetMathAttackBonus(), 2);
        Check("B8 덧셈 보정만 있으면 GetAttackModifier 0", math.GetAttackModifier(), 0);
        Check("B9 덧셈 보정만 있으면 기존 GetFinalAttack(6) = 6", math.GetFinalAttack(6), 6);

        Combatant mix = MakePlayer();
        mix.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        Check("B10 배수만 있으면 GetAttackModifier 0", mix.GetAttackModifier(), 0);
        mix.ApplyStatus(StatusEffectType.AttackUp, 2, 1);
        mix.ApplyStatus(StatusEffectType.MathAttackUp, 3, 1);
        Check("B11 집중·덧셈 보정·배수 공존 - 효과 3개", mix.statusEffects.Count, 3);
        Check("B12 GetAttackModifier는 집중 +2만", mix.GetAttackModifier(), 2);
        Check("B13 방어도 보정에 섞이지 않음", mix.GetDefenseModifier(), 0);
        Check("B14 방어도는 곱하지도 더하지도 않음 (5 → 5)", mix.GetFinalBlock(5), 5);

        Check("B15 배수는 감소 효과 아님", StatusEffect.IsDecrease(StatusEffectType.AttackMultiplier) ? 1 : 0, 0);
        Check("B16 덧셈 보정은 감소 효과 아님", StatusEffect.IsDecrease(StatusEffectType.MathAttackUp) ? 1 : 0, 0);
        Check("B17 AttackUp은 수학 효과 아님", StatusEffect.IsMathEffect(StatusEffectType.AttackUp) ? 1 : 0, 0);
        bool othersNotMath = !StatusEffect.IsMathEffect(StatusEffectType.None)
                             && !StatusEffect.IsMathEffect(StatusEffectType.AttackDown)
                             && !StatusEffect.IsMathEffect(StatusEffectType.DefenseUp)
                             && !StatusEffect.IsMathEffect(StatusEffectType.DefenseDown);
        Check("B18 None·AttackDown·DefenseUp·DefenseDown은 수학 효과 아님", othersNotMath ? 1 : 0, 1);
        bool bothMath = StatusEffect.IsMathEffect(StatusEffectType.AttackMultiplier)
                        && StatusEffect.IsMathEffect(StatusEffectType.MathAttackUp);
        Check("B19 공격 배수·덧셈 보정은 수학 효과", bothMath ? 1 : 0, 1);

        // Q1 예시: 집중 +2 (2턴) 위에 덧셈 강화 +2 (1턴) → 집중은 그대로, 턴 종료 후 덧셈만 만료
        Combatant q1 = MakePlayer();
        q1.ApplyStatus(StatusEffectType.AttackUp, 2, 2);
        q1.ApplyStatus(StatusEffectType.MathAttackUp, 2, 1);
        Check("B20 Q1 - 덧셈 보정을 걸어도 집중 지속시간 2 그대로", q1.FindStatus(StatusEffectType.AttackUp).turnsLeft, 2);
        Check("B21 Q1 - 집중 수치 2 그대로", q1.FindStatus(StatusEffectType.AttackUp).amount, 2);
        Check("B22 Q1 - 이번 턴 합산 보정 +4", q1.GetCardAttackModifier(), 4);
        q1.TickStatusEffects();   // 플레이어 턴 종료
        Check("B23 Q1 - 턴 종료 후 효과 1개", q1.statusEffects.Count, 1);
        StatusEffect focusLeft = q1.FindStatus(StatusEffectType.AttackUp);
        Check("B24 Q1 - 집중 +2 남은 1턴 유지", (focusLeft != null && focusLeft.amount == 2) ? focusLeft.turnsLeft : -1, 1);
        Check("B25 Q1 - 덧셈 보정 만료 (0)", q1.GetMathAttackBonus(), 0);

        Combatant tick = MakePlayer();
        tick.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        tick.TickStatusEffects();
        Check("B26 배수 지속 1 - 턴 종료 시 만료 (효과 0개)", tick.statusEffects.Count, 0);

        Combatant clear = MakePlayer();
        clear.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        clear.ApplyStatus(StatusEffectType.MathAttackUp, 2, 1);
        clear.ClearStatusEffects();
        Check("B27 ClearStatusEffects 후 배수 1·덧셈 0",
              (clear.GetAttackMultiplier() == 1 && clear.GetMathAttackBonus() == 0) ? 1 : 0, 1);
        clear.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        clear.ApplyStatus(StatusEffectType.MathAttackUp, 2, 1);
        clear.Init(70);
        Check("B28 Init 후 배수 1·덧셈 0",
              (clear.GetAttackMultiplier() == 1 && clear.GetMathAttackBonus() == 0) ? 1 : 0, 1);
    }

    // ---------------------------------------------------------------
    // R. 재적용: 수치와 지속시간을 따로 갱신 (Q2, 추가 요청 3) / 기존 AttackUp 대조 (Q3) - 18개
    // ---------------------------------------------------------------
    private void TestReapply()
    {
        // 덧셈 보정
        Reapply("R1 덧셈", StatusEffectType.MathAttackUp, 2, 2, 3, 1, 3, 2);   // 수치만 커짐
        Reapply("R2 덧셈", StatusEffectType.MathAttackUp, 3, 1, 2, 2, 3, 2);   // 지속시간만 길어짐
        Reapply("R3 덧셈", StatusEffectType.MathAttackUp, 2, 1, 3, 1, 3, 1);   // 수치만 커짐 (지속 같음)
        Reapply("R4 덧셈", StatusEffectType.MathAttackUp, 3, 2, 2, 1, 3, 2);   // 둘 다 작음 → 변화 없음
        // 공격 배수
        Reapply("R5 배수", StatusEffectType.AttackMultiplier, 2, 2, 3, 1, 3, 2);
        Reapply("R6 배수", StatusEffectType.AttackMultiplier, 3, 1, 2, 2, 3, 2);
        Reapply("R7 배수", StatusEffectType.AttackMultiplier, 2, 1, 3, 1, 3, 1);
        Reapply("R8 배수", StatusEffectType.AttackMultiplier, 3, 2, 2, 1, 3, 2);
        // 대조군: 기존 AttackUp(집중)은 Phase 4-B 규칙 그대로 (기존 수치 유지, 지속시간은 새 값 = 줄어들 수도 있음)
        Reapply("R9 기존 공격력 증가", StatusEffectType.AttackUp, 2, 2, 3, 1, 2, 1);
    }

    /// <summary>(수치 a1, 지속 d1) 위에 (a2, d2)를 다시 걸었을 때 결과 수치·지속시간 확인 (2개 검사)</summary>
    private void Reapply(string name, StatusEffectType type, int a1, int d1, int a2, int d2, int expectedAmount, int expectedTurns)
    {
        Combatant unit = MakePlayer();
        unit.ApplyStatus(type, a1, d1);
        unit.ApplyStatus(type, a2, d2);
        StatusEffect effect = unit.FindStatus(type);
        string label = name + " (" + a1 + ", " + d1 + "턴) 위에 (" + a2 + ", " + d2 + "턴)";
        Check(label + " → 수치 " + expectedAmount, effect != null ? effect.amount : -1, expectedAmount);
        Check(label + " → 지속 " + expectedTurns + "턴", effect != null ? effect.turnsLeft : -1, expectedTurns);
    }

    // ---------------------------------------------------------------
    // C. 표시 문구 (사용자 승인) - 17개
    // ---------------------------------------------------------------
    private void TestTexts()
    {
        StatusEffect mul = new StatusEffect(StatusEffectType.AttackMultiplier, 2, 1);
        CheckText("C1 배수 이름", StatusEffect.GetDisplayName(StatusEffectType.AttackMultiplier), "공격 배수");
        CheckText("C2 배수 짧은 문구", mul.ToShortText(), "공격 배수 ×2");
        CheckText("C3 배수 화면 문구", mul.ToTurnText(), "공격 배수 ×2 (1턴)");
        CheckText("C4 배수 능력치 문구", StatusEffect.GetStatText(StatusEffectType.AttackMultiplier, 3), "공격 피해 ×3");

        StatusEffect add = new StatusEffect(StatusEffectType.MathAttackUp, 2, 1);
        CheckText("C5 덧셈 보정 이름", StatusEffect.GetDisplayName(StatusEffectType.MathAttackUp), "덧셈 보정");
        CheckText("C6 덧셈 보정 짧은 문구", add.ToShortText(), "덧셈 보정 +2");
        CheckText("C7 덧셈 보정 화면 문구", add.ToTurnText(), "덧셈 보정 +2 (1턴)");
        CheckText("C8 덧셈 보정 능력치 문구", StatusEffect.GetStatText(StatusEffectType.MathAttackUp, 3), "공격 피해 +3");

        Combatant unit = MakePlayer();
        unit.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        unit.ApplyStatus(StatusEffectType.MathAttackUp, 2, 1);
        CheckText("C9 화면 로그용 상태 문구 (배수)", unit.GetStatusText(StatusEffectType.AttackMultiplier), "공격 배수 ×2 (1턴)");
        CheckText("C10 화면 로그용 상태 문구 (덧셈)", unit.GetStatusText(StatusEffectType.MathAttackUp), "덧셈 보정 +2 (1턴)");

        // 기존 문구는 그대로
        CheckText("C11 기존 공격력 증가 문구", new StatusEffect(StatusEffectType.AttackUp, 2, 2).ToShortText(), "공격력 증가 +2");
        CheckText("C12 기존 공격력 감소 문구", new StatusEffect(StatusEffectType.AttackDown, 2, 2).ToTurnText(), "공격력 감소 -2 (2턴)");
        CheckText("C13 기존 능력치 문구", StatusEffect.GetStatText(StatusEffectType.AttackUp, 2), "공격력 +2");

        // enum 순서 번호 보존 (에셋에 저장된 숫자가 바뀌지 않음)
        Check("C14 DefenseDown 번호 4 그대로", (int)StatusEffectType.DefenseDown, 4);
        Check("C15 AttackMultiplier 번호 5", (int)StatusEffectType.AttackMultiplier, 5);
        Check("C16 MathAttackUp 번호 6 (맨 뒤)", (int)StatusEffectType.MathAttackUp, 6);

        // 예고용 보정 글(GetModifierText)에는 기존 공격력 효과만 나온다
        Combatant preview = MakePlayer();
        preview.ApplyStatus(StatusEffectType.AttackUp, 2, 2);
        preview.ApplyStatus(StatusEffectType.MathAttackUp, 2, 1);
        preview.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 1);
        CheckText("C17 GetModifierText는 공격력 증가만 (수학 효과 제외)", preview.GetModifierText(true), "공격력 증가 +2");
    }

    // ---------------------------------------------------------------
    // D. 카드 수학 데이터 (사용자 승인 Q9: upgradedFormulaText 필드) - 12개
    // ---------------------------------------------------------------
    private void TestCardData()
    {
        CardData plain = ScriptableObject.CreateInstance<CardData>();
        Check("D1 새 카드 기본 수학 분류 None", (int)plain.mathCategory, (int)MathCategory.None);
        CheckText("D2 새 카드 기본 공식 문자열 빈칸", plain.formulaText, "");
        CheckText("D3 새 카드 기본 강화 공식 문자열 빈칸", plain.upgradedFormulaText, "");
        CardInstance plainCard = new CardInstance(plain);
        CheckText("D4 일반 카드 FormulaText 빈칸", plainCard.FormulaText, "");

        CardData addCard = MakeMathCard("덧셈 강화", StatusEffectType.MathAttackUp, 2, 3, "+2", "+3");
        CardInstance add = new CardInstance(addCard);
        Check("D5 수학 분류 Arithmetic (CardInstance)", (int)add.MathCategory, (int)MathCategory.Arithmetic);
        CheckText("D6 덧셈 강화 공식 +2", add.FormulaText, "+2");
        add.Upgrade();
        CheckText("D7 덧셈 강화+ 공식 +3", add.FormulaText, "+3");
        CheckText("D8 강화 후에도 원본 formulaText 그대로", addCard.formulaText, "+2");

        CardData mulCard = MakeMathCard("곱셈 증폭", StatusEffectType.AttackMultiplier, 2, 3, "×2", "×3");
        CardInstance mul = new CardInstance(mulCard);
        CheckText("D9 곱셈 증폭 공식 ×2", mul.FormulaText, "×2");
        mul.Upgrade();
        CheckText("D10 곱셈 증폭+ 공식 ×3", mul.FormulaText, "×3");

        CardData noUpgradeText = MakeMathCard("강화문구없음", StatusEffectType.MathAttackUp, 2, 3, "+2", "");
        CardInstance fallback = new CardInstance(noUpgradeText);
        fallback.Upgrade();
        CheckText("D11 강화 공식이 비어 있으면 기본 공식 사용", fallback.FormulaText, "+2");
        Check("D12 Arithmetic 번호 1 (None 다음)", (int)MathCategory.Arithmetic, 1);

        DestroyTemp(plain);
        DestroyTemp(addCard);
        DestroyTemp(mulCard);
        DestroyTemp(noUpgradeText);
    }

    // ---------------------------------------------------------------
    // E. 적 경로 보호 (Q4 + 추가 요청 5) - 14개
    // ---------------------------------------------------------------
    private void TestEnemyPath()
    {
        // 적 Combatant(isPlayer = false)에는 수학 효과가 걸리지 않는다 (경고 로그)
        Combatant enemyUnit = new Combatant();
        enemyUnit.Init(40);
        enemyUnit.displayName = "테스트 적";
        Check("E1 적에게 공격 배수 - 적용 안 됨", enemyUnit.ApplyStatus(StatusEffectType.AttackMultiplier, 2, 2) ? 1 : 0, 0);
        Check("E2 적에게 덧셈 보정 - 적용 안 됨", enemyUnit.ApplyStatus(StatusEffectType.MathAttackUp, 2, 2) ? 1 : 0, 0);
        Check("E3 적 효과 0개", enemyUnit.statusEffects.Count, 0);
        Check("E4 적에게 기존 공격력 증가는 그대로 적용", enemyUnit.ApplyStatus(StatusEffectType.AttackUp, 2, 2) ? 1 : 0, 1);

        // 적 행동 데이터 실수: SelfBuff에 수학 효과 → 효과 없음, 적 공격은 그대로
        EnemyActionData mathBuff = MakeAction(EnemyActionType.SelfBuff, 2, StatusEffectType.MathAttackUp, 2);
        EnemyActionData mulBuff = MakeAction(EnemyActionType.SelfBuff, 2, StatusEffectType.AttackMultiplier, 2);
        EnemyActionData attack = MakeAction(EnemyActionType.Attack, 7, StatusEffectType.None, 0);
        EnemyData wrongData = MakeEnemyData("배수테스트적", mathBuff, mulBuff, attack);

        GameObject enemyObject = new GameObject("MathFormulaTest_TempEnemy");
        EnemyController enemy = enemyObject.AddComponent<EnemyController>();
        enemy.data = wrongData;
        enemy.InitBattle();
        // 사용자 승인: 데이터 실수일 때 예고 문구는 바꾸지 않는다 (경고 로그로 발견)
        CheckText("E5 데이터 실수 예고 문구는 그대로", enemy.nextActionPreview, "자기 강화: 공격 피해 +2 (2턴)");

        Combatant player = MakePlayer();
        enemy.ExecuteAction(player);   // SelfBuff 덧셈 보정 → 막힘
        Check("E6 적 SelfBuff 덧셈 보정 - 효과 0개", enemy.combatant.statusEffects.Count, 0);
        CheckText("E7 화면 로그 '효과 없음'", BattleLog.GetRecentText(1), "배수테스트적의 자기 강화: 효과 없음");
        enemy.ExecuteAction(player);   // SelfBuff 공격 배수 → 막힘
        Check("E8 적 SelfBuff 공격 배수 - 효과 0개", enemy.combatant.statusEffects.Count, 0);
        CheckText("E9 다음 공격 예고 '공격 7' 그대로", enemy.nextActionPreview, "공격 7");
        Check("E10 적 공격 최종 수치 7 그대로", enemy.GetFinalValue(attack), 7);
        enemy.ExecuteAction(player);   // 공격 7
        Check("E11 실제 적 공격 7 (체력 70 → 63)", player.currentHp, 63);

        // 기존 적 버프(SelfBuff 공격력 +2)는 그대로 동작
        EnemyActionData focusBuff = MakeAction(EnemyActionType.SelfBuff, 2, StatusEffectType.AttackUp, 2);
        EnemyData normalData = MakeEnemyData("기존버프적", focusBuff, attack);
        enemy.data = normalData;
        enemy.InitBattle();
        enemy.ExecuteAction(player);
        StatusEffect enemyFocus = enemy.combatant.FindStatus(StatusEffectType.AttackUp);
        Check("E12 기존 적 SelfBuff 공격력 +2 적용", enemyFocus != null ? enemyFocus.amount : -1, 2);
        CheckText("E13 기존 적 예고 '공격 9 (기본 7, 공격력 증가 +2)'", enemy.nextActionPreview, "공격 9 (기본 7, 공격력 증가 +2)");
        Check("E14 기존 적 공격 최종 수치 9", enemy.GetFinalValue(attack), 9);

        DestroyTemp(enemyObject);
        DestroyTemp(wrongData);
        DestroyTemp(normalData);
    }

    // ---------------------------------------------------------------
    // 도우미 함수
    // ---------------------------------------------------------------

    /// <summary>체력 70의 테스트용 플레이어 Combatant (isPlayer = true, 효과 없음)</summary>
    private Combatant MakePlayer()
    {
        Combatant unit = new Combatant();
        unit.Init(70);
        unit.displayName = "테스트 플레이어";
        unit.isPlayer = true;
        return unit;
    }

    /// <summary>수학 Buff 카드 (결정서 09 6장 형식: 비용 1, Buff, Self, 지속 1, Arithmetic)</summary>
    private CardData MakeMathCard(string cardName, StatusEffectType effect, int value, int upgradedValue,
                                  string formula, string upgradedFormula)
    {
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
        return card;
    }

    private EnemyActionData MakeAction(EnemyActionType type, int value, StatusEffectType effect, int duration)
    {
        EnemyActionData action = new EnemyActionData();
        action.type = type;
        action.value = value;
        action.statusEffect = effect;
        action.duration = duration;
        return action;
    }

    private EnemyData MakeEnemyData(string enemyName, params EnemyActionData[] pattern)
    {
        EnemyData data = ScriptableObject.CreateInstance<EnemyData>();
        data.enemyName = enemyName;
        data.maxHp = 40;
        data.actionPattern.AddRange(pattern);
        return data;
    }

    // 임시로 만든 오브젝트·ScriptableObject를 지운다.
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
