/// <summary>
/// 카드 효과 설명을 카드의 실제 데이터로 자동 생성한다. (Phase 5-A)
///
/// - 화면에 보여 줄 설명은 CardData.description(메모)이 아니라 이 함수가 만든 문장을 쓴다.
/// - 실제 효과를 적용하는 PlayerController.ApplyCardEffect와 "같은 값"(CardInstance의 Type, TargetType,
///   Value, StatusEffect, Duration)을 읽으므로, 설명과 실제 효과가 어긋나지 않는다.
/// - 강화된 카드는 CardInstance.Value가 강화 수치를 돌려주므로 설명에도 강화 수치가 나온다.
/// - 지금은 플레이어 버프(집중 등)로 바뀌는 최종 수치는 반영하지 않는다. (기본 수치만, 이후 개선)
///
/// 로직 쪽 정적 클래스라서 UI는 결과 문자열만 읽는다.
/// 새 카드 종류가 생기면 Get()의 switch에 한 칸 추가하면 된다.
/// </summary>
public static class CardDescription
{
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
