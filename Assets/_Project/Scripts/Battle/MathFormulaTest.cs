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
/// 6-A에서는 아직 카드 피해·카드 설명에 연결하지 않는다. (6-B에서 구역 추가 예정)
///
/// CombatManager 오브젝트(아무 오브젝트 가능)에 붙이고 컴포넌트 우클릭 → Run Auto Test.
/// 카드·적 에셋 연결 불필요 (임시 데이터를 코드에서 만들고 끝나면 지운다).
/// E 구역에서 "플레이어 전용 효과라 적용하지 않는다" 경고(노란색)가 나오는 것은 정상이다.
/// 기대 결과: PASS 107 / FAIL 0
/// </summary>
public class MathFormulaTest : MonoBehaviour
{
    private int passCount = 0;
    private int failCount = 0;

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

        Debug.Log("===== MathFormulaTest 결과: PASS " + passCount + " / FAIL " + failCount + " (기대: PASS 107 / FAIL 0) =====");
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
