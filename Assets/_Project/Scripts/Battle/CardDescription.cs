/// <summary>
/// 카드 효과 설명을 카드의 실제 데이터로 자동 생성한다. (Phase 5-A)
///
/// - 화면에 보여 줄 설명은 CardData.description(메모)이 아니라 이 함수가 만든 문장을 쓴다.
/// - 실제 효과를 적용하는 PlayerController.ApplyCardEffect와 "같은 값"(CardInstance의 Type, TargetType,
///   Value, StatusEffect, Duration)을 읽으므로, 설명과 실제 효과가 어긋나지 않는다.
/// - 강화된 카드는 CardInstance.Value가 강화 수치를 돌려주므로 설명에도 강화 수치가 나온다.
/// - Get(card)는 기본 수치만 보여 준다.
/// - Get(card, user)는 카드를 쓰는 사람(플레이어)의 버프 보정까지 반영한 최종 수치를 보여 준다. (Phase 5-B, Q1)
///   예) "적 1명에게 피해 8 (기본 6 + 보정 2)"
///   Phase 6-B: 덧셈 보정·공격 배수도 반영. 예) "피해 20 ((기본 6 + 보정 4) × 2)"
/// - 수학 카드(mathCategory != None) 자체 설명: "이번 턴 공격 피해 +2" / "이번 턴 공격 피해 ×2" (Phase 6-B)
///
/// 로직 쪽 정적 클래스라서 UI는 결과 문자열만 읽는다.
/// 새 카드 종류가 생기면 Get()의 switch에 한 칸 추가하면 된다.
/// </summary>
public static class CardDescription
{
    /// <summary>
    /// 보정까지 반영한 카드 설명 (Phase 5-B). user = 카드를 쓰는 사람의 Combatant (보통 플레이어).
    /// - 최종 수치는 실제 전투와 "같은 함수"(Combatant.GetFinalAttack / GetFinalBlock)로 구한다.
    /// - 보정이 0이면 괄호 없이 기존 Get(card)와 같은 문장이다.
    /// - 보정 표기: "(기본 6 + 보정 2)" / 음수면 "(기본 6 - 보정 2)"
    /// - 최소 0 규칙: 기본 6, 보정 -8이면 최종은 Max(0, 6 - 8) = 0 → "피해 0 (기본 6 - 보정 8)"
    ///   (보정은 줄이지 않고 실제로 걸린 보정 합계를 그대로 보여 준다)
    /// - 공격·방어 카드만 보정이 붙는다. 강화(Buff)·특수 카드와 데이터 오류 문구는 Get(card)와 같다.
    /// - user가 null이면 Get(card)와 같다.
    /// </summary>
    public static string Get(CardInstance card, Combatant user)
    {
        if (user == null || card == null || card.data == null)
        {
            return Get(card);
        }

        int baseValue = card.Value;   // 강화된 카드면 강화 수치가 "기본" 값

        if (card.Type == CardType.Attack)
        {
            // 공격 카드 문장 (전체·무작위도 같은 보정: 보정은 공격하는 쪽의 효과로만 정해진다)
            string prefix;
            switch (card.TargetType)
            {
                case TargetType.SingleEnemy: prefix = "적 1명에게 피해 "; break;
                case TargetType.AllEnemies: prefix = "모든 적에게 피해 "; break;
                case TargetType.RandomEnemy: prefix = "무작위 적 1명에게 피해 "; break;
                default: return Get(card);   // Self 공격 = 사용 불가 문구 그대로
            }
            // 실제 공격(PlayerController)과 같은 계산: Max(0, (기본 + 보정 + 덧셈 보정) × 배수) (Phase 6-B)
            int finalDamage = user.GetFinalCardAttack(baseValue);
            return prefix + finalDamage
                   + GetAttackFormulaText(baseValue, user.GetCardAttackModifier(), user.GetAttackMultiplier());
        }

        if (card.Type == CardType.Defend)
        {
            int finalBlock = user.GetFinalBlock(baseValue);     // 실제 방어와 같은 계산
            return "방어도 " + finalBlock + " 획득" + ModifierText(baseValue, user.GetDefenseModifier());
        }

        return Get(card);   // Buff / Special은 기존 문장 그대로
    }

    /// <summary>
    /// 공격 카드 계산 근거 괄호 글 (Phase 6-B, 사용자 승인 표기). 카드 설명과 플레이어 공격 로그가 함께 쓴다.
    /// modifier = 공격력 증가 - 공격력 감소 + 덧셈 보정 (합친 숫자 하나), multiplier = 공격 배수 (없으면 1)
    /// - 배수 1: 기존 5-B 표기 그대로 → "" / " (기본 6 + 보정 2)" / " (기본 6 - 보정 2)"
    /// - 배수만: " (기본 6 × 2)"
    /// - 보정 + 배수: " ((기본 6 + 보정 4) × 2)" / " ((기본 6 - 보정 2) × 2)"
    ///   (최소 0이 적용돼도 보정은 실제 값 그대로: " ((기본 6 - 보정 8) × 2)")
    /// </summary>
    public static string GetAttackFormulaText(int baseValue, int modifier, int multiplier)
    {
        if (multiplier == 1)
        {
            return ModifierText(baseValue, modifier);
        }
        if (modifier == 0)
        {
            return " (기본 " + baseValue + " × " + multiplier + ")";
        }
        string inner = (modifier > 0)
            ? "기본 " + baseValue + " + 보정 " + modifier
            : "기본 " + baseValue + " - 보정 " + (-modifier);
        return " ((" + inner + ") × " + multiplier + ")";
    }

    /// <summary>
    /// 마지막 공격 계산 띠 글 (Phase 10-E, Q1). result는 실제 공격이 계산한 값을 그대로 받는다 (여기서 다시 계산하지 않는다).
    /// - 보정 + 배수: "(6 + 2) × 2 = 16" / "(6 - 2) × 2 = 8" / 0으로 잘린 경우 "(3 - 5) × 2 = 0"
    /// - 배수만: "6 × 2 = 12" / 보정만: "6 + 2 = 8", "6 - 2 = 4" / 둘 다 없음: "6"
    /// </summary>
    public static string GetCalcResultText(int baseValue, int modifier, int multiplier, int result)
    {
        bool hasModifier = modifier != 0;
        bool hasMultiplier = multiplier != 1;
        if (!hasModifier && !hasMultiplier)
        {
            return result.ToString();
        }
        // 덧셈 부분: "6 + 2" / "6 - 2" / 보정이 없으면 "6"
        string sum = baseValue.ToString();
        if (hasModifier)
        {
            sum += (modifier > 0) ? " + " + modifier : " - " + (-modifier);
        }
        if (!hasMultiplier)
        {
            return sum + " = " + result;
        }
        if (hasModifier)
        {
            sum = "(" + sum + ")";
        }
        return sum + " × " + multiplier + " = " + result;
    }

    /// <summary>보정 괄호 글. 보정 0 = "" / 2 = " (기본 6 + 보정 2)" / -2 = " (기본 6 - 보정 2)"</summary>
    private static string ModifierText(int baseValue, int modifier)
    {
        if (modifier == 0)
        {
            return "";
        }
        if (modifier > 0)
        {
            return " (기본 " + baseValue + " + 보정 " + modifier + ")";
        }
        return " (기본 " + baseValue + " - 보정 " + (-modifier) + ")";
    }

    /// <summary>카드 한 장의 효과 설명. 예: "적 1명에게 피해 6", "공격력 +2 (2턴)". 카드가 없으면 빈 문자열.</summary>
    public static string Get(CardInstance card)
    {
        if (card == null || card.data == null)
        {
            return "";
        }

        int value = card.Value;   // 강화된 카드면 강화 수치

        switch (card.Type)
        {
            case CardType.Attack:
                // 공격 카드는 대상 유형에 따라 문장이 달라진다. (CombatManager의 대상 결정 규칙과 같음)
                switch (card.TargetType)
                {
                    case TargetType.SingleEnemy: return "적 1명에게 피해 " + value;
                    case TargetType.AllEnemies: return "모든 적에게 피해 " + value;
                    case TargetType.RandomEnemy: return "무작위 적 1명에게 피해 " + value;
                    default: return "사용 불가: 공격 카드는 자신을 대상으로 할 수 없음";   // Self 공격은 로직이 막는다
                }

            case CardType.Defend:
                // 방어 카드는 대상 유형과 상관없이 항상 자신에게 적용된다. (로직 규칙)
                return "방어도 " + value + " 획득";

            case CardType.Buff:
                // 효과가 지정되지 않은 Buff 카드는 로직에서 사용 실패 처리된다.
                if (card.StatusEffect == StatusEffectType.None)
                {
                    return "사용 불가: 효과 미지정";
                }
                // 수치나 지속시간이 0이면 카드는 사용되지만 효과는 걸리지 않는다. (로직 규칙)
                if (value <= 0 || card.Duration <= 0)
                {
                    return "효과 없음";
                }
                // 수학 카드 (Phase 6-B, 사용자 승인 Q7): mathCategory가 None이 아닌 카드만 별도 문구
                //  지속 1 = "이번 턴 공격 피해 +2" / "이번 턴 공격 피해 ×2" (강화 시 강화 수치)
                //  지속 2 이상 = "공격 피해 +2 (2턴)"
                if (card.MathCategory != MathCategory.None)
                {
                    string stat = StatusEffect.GetStatText(card.StatusEffect, value);
                    if (card.Duration == 1)
                    {
                        return GetBuffTargetPrefix(card.TargetType) + "이번 턴 " + stat;
                    }
                    return GetBuffTargetPrefix(card.TargetType) + stat + " (" + card.Duration + "턴)";
                }
                // 예) "공격력 +2 (2턴)" / "적 1명의 공격력 -2 (2턴)"
                return GetBuffTargetPrefix(card.TargetType)
                       + StatusEffect.GetStatText(card.StatusEffect, value)
                       + " (" + card.Duration + "턴)";

            case CardType.Special:
                // 지금 있는 특수 카드는 재정렬뿐: 수치만큼 드로우
                return "카드 " + value + "장 드로우";
        }
        return "";
    }

    /// <summary>카드 종류 이름. 공격 / 방어 / 강화 / 특수</summary>
    public static string GetTypeText(CardType type)
    {
        switch (type)
        {
            case CardType.Attack: return "공격";
            case CardType.Defend: return "방어";
            case CardType.Buff: return "강화";
            case CardType.Special: return "특수";
        }
        return "";
    }

    /// <summary>대상 유형 이름. 단일 / 전체 / 무작위 / 자신 (CombatManager 로그와 같은 표기)</summary>
    public static string GetTargetText(TargetType type)
    {
        switch (type)
        {
            case TargetType.SingleEnemy: return "단일";
            case TargetType.AllEnemies: return "전체";
            case TargetType.RandomEnemy: return "무작위";
            case TargetType.Self: return "자신";
        }
        return "";
    }

    /// <summary>Buff 카드 설명의 앞부분 (끝에 띄어쓰기 포함). 자신 = 없음, 단일 = "적 1명의 ", 전체 = "모든 적의 ", 무작위 = "무작위 적 1명의 "</summary>
    private static string GetBuffTargetPrefix(TargetType type)
    {
        switch (type)
        {
            case TargetType.SingleEnemy: return "적 1명의 ";
            case TargetType.AllEnemies: return "모든 적의 ";
            case TargetType.RandomEnemy: return "무작위 적 1명의 ";
        }
        return "";   // Self
    }
}
