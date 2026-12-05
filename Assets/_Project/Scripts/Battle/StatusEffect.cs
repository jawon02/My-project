/// <summary>
/// 상태 효과(버프·디버프) 종류 (Phase 4 확정).
/// None은 "효과 없음"이다. 카드 데이터의 기본값으로 쓰여서, 실수로 다른 효과가 걸리는 것을 막는다.
/// </summary>
public enum StatusEffectType
{
    None,          // 효과 없음 (Buff 카드가 아닌 카드의 기본값)
    AttackUp,      // 공격력 증가: 이 효과를 가진 쪽의 공격 피해 +수치
    AttackDown,    // 공격력 감소: 이 효과를 가진 쪽의 공격 피해 -수치
    DefenseUp,     // 방어도 증가: 이 효과를 가진 쪽이 얻는 방어도 +수치
    DefenseDown,   // 방어도 감소: 이 효과를 가진 쪽이 얻는 방어도 -수치
    AttackMultiplier,  // 공격 배수 (Phase 6, 수학 효과): 플레이어 공격 카드 피해 ×수치. 플레이어 전용
    MathAttackUp       // 덧셈 보정 (Phase 6, 수학 효과): 플레이어 공격 카드 피해 +수치. 집중(AttackUp)과 따로 유지하고 합산. 플레이어 전용
    // ※ 새 종류는 반드시 맨 뒤에 추가한다. 에셋에는 순서 번호로 저장되므로 중간에 넣으면 기존 데이터가 바뀐다.
}

/// <summary>
/// 지금 걸려 있는 상태 효과 하나 = 종류 + 수치 + 남은 지속시간.
/// Combatant의 statusEffects 리스트에 들어가며,
/// [System.Serializable] 덕분에 인스펙터에서 현재 효과 목록을 눈으로 확인할 수 있다.
/// </summary>
[System.Serializable]
public class StatusEffect
{
    public StatusEffectType type = StatusEffectType.None;
    public int amount = 0;      // 보정 수치. 항상 양수로 저장한다. (증가인지 감소인지는 type이 정한다)
    public int turnsLeft = 0;   // 남은 지속시간 (0이 되면 제거된다)

    /// <summary>인스펙터 직렬화용 기본 생성자 (직접 호출하지 않는다)</summary>
    public StatusEffect()
    {
    }

    public StatusEffect(StatusEffectType type, int amount, int turnsLeft)
    {
        this.type = type;
        this.amount = amount;
        this.turnsLeft = turnsLeft;
    }

    /// <summary>
    /// 최종 계산에 더할 값. 증가 효과는 +수치, 감소 효과는 -수치.
    /// 예) 공격력 감소 2 → -2
    /// </summary>
    public int SignedAmount
    {
        get { return IsDecrease(type) ? -amount : amount; }
    }

    /// <summary>감소(디버프) 효과인지</summary>
    public static bool IsDecrease(StatusEffectType type)
    {
        return type == StatusEffectType.AttackDown || type == StatusEffectType.DefenseDown;
    }

    /// <summary>
    /// 곱셈(배수) 효과인지 (Phase 6). 배수 효과는 더하지 않고 곱하므로 표시도 "+2"가 아니라 "×2"로 한다.
    /// </summary>
    public static bool IsMultiplier(StatusEffectType type)
    {
        return type == StatusEffectType.AttackMultiplier;
    }

    /// <summary>
    /// 수학 카드 효과인지 (Phase 6: 공격 배수, 덧셈 보정).
    /// 수학 효과는 (1) 플레이어에게만 걸리고 (2) 다시 걸면 "더 큰 수치, 더 긴 지속시간"을 유지한다. (ChatGPT Q2·Q3·Q4 결정, Docs/10)
    /// 기존 4종(공격력·방어도 증가/감소)은 해당하지 않는다.
    /// </summary>
    public static bool IsMathEffect(StatusEffectType type)
    {
        return type == StatusEffectType.AttackMultiplier || type == StatusEffectType.MathAttackUp;
    }

    /// <summary>로그와 행동 예고에 쓰는 효과 이름. 예: "공격력 감소"</summary>
    public static string GetDisplayName(StatusEffectType type)
    {
        switch (type)
        {
            case StatusEffectType.AttackUp: return "공격력 증가";
            case StatusEffectType.AttackDown: return "공격력 감소";
            case StatusEffectType.DefenseUp: return "방어도 증가";
            case StatusEffectType.DefenseDown: return "방어도 감소";
            case StatusEffectType.AttackMultiplier: return "공격 배수";   // Phase 6 (사용자 승인 Q6)
            case StatusEffectType.MathAttackUp: return "덧셈 보정";       // Phase 6 (사용자 승인, 집중의 "공격력 증가"와 구분)
            default: return "효과 없음";
        }
    }

    /// <summary>
    /// 적 강화 행동 예고용: "공격력 +2", "방어도 -2"처럼 능력치 이름과 부호 붙은 수치. (Phase 4-B)
    /// 공격 배수(Phase 6)는 "공격 피해 ×2", 덧셈 보정은 "공격 피해 +2".
    /// </summary>
    public static string GetStatText(StatusEffectType type, int amount)
    {
        string stat;
        switch (type)
        {
            case StatusEffectType.AttackMultiplier:
                return "공격 피해 ×" + amount;   // 곱셈은 부호 대신 ×를 쓴다
            case StatusEffectType.MathAttackUp:
                return "공격 피해 +" + amount;   // 덧셈 보정 (수학 카드 설명용)
            case StatusEffectType.AttackUp:
            case StatusEffectType.AttackDown:
                stat = "공격력";
                break;
            case StatusEffectType.DefenseUp:
            case StatusEffectType.DefenseDown:
                stat = "방어도";
                break;
            default:
                return "효과 없음";
        }
        return stat + " " + (IsDecrease(type) ? "-" : "+") + amount;
    }

    /// <summary>"공격력 감소 -2"처럼 이름과 부호 붙은 수치를 함께 돌려준다. 공격 배수는 "공격 배수 ×2".</summary>
    public string ToShortText()
    {
        if (IsMultiplier(type))
        {
            return GetDisplayName(type) + " ×" + amount;
        }
        int signed = SignedAmount;
        return GetDisplayName(type) + " " + (signed >= 0 ? "+" : "") + signed;
    }

    /// <summary>"공격력 감소 -2 (2턴)"처럼 남은 턴까지 붙인 문구. (Phase 5-A 화면 표시·화면 로그용)</summary>
    public string ToTurnText()
    {
        return ToShortText() + " (" + turnsLeft + "턴)";
    }
}
