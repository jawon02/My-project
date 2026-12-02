using UnityEngine;

/// <summary>
/// Phase 5-A 자동 테스트: 카드 효과 설명 자동 생성(CardDescription) 확인.
/// Phase 5-B: G 구역(버프 보정 반영 설명) 19개 추가. A~F 32개는 그대로.
/// 아무 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test. (카드 에셋 연결 불필요, 임시 카드를 코드에서 만든다)
/// 기대 결과: PASS 51 / FAIL 0
/// </summary>
public class CardDescriptionTest : MonoBehaviour
{
    private int passCount = 0;
    private int failCount = 0;

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        passCount = 0;
        failCount = 0;
        Debug.Log("===== CardDescriptionTest 시작 =====");

        // 테스트용 임시 카드 (기존 테스트와 같은 수치, 최종 밸런스 아님)
        CardData strike = MakeCard("타격", CardType.Attack, TargetType.SingleEnemy, 6, 9);
        CardData sweep = MakeCard("휩쓸기", CardType.Attack, TargetType.AllEnemies, 4, 6);
        CardData randomShot = MakeCard("난사", CardType.Attack, TargetType.RandomEnemy, 7, 10);
        CardData selfAttack = MakeCard("잘못된공격", CardType.Attack, TargetType.Self, 6, 9);
        CardData guard = MakeCard("수비", CardType.Defend, TargetType.Self, 5, 8);
        CardData focus = MakeBuff("집중", TargetType.Self, StatusEffectType.AttackUp, 2, 3, 2);
        CardData weaken = MakeBuff("약화", TargetType.SingleEnemy, StatusEffectType.AttackDown, 2, 3, 2);
        CardData sturdy = MakeBuff("견고", TargetType.Self, StatusEffectType.DefenseUp, 2, 3, 2);
        CardData crack = MakeBuff("균열", TargetType.SingleEnemy, StatusEffectType.DefenseDown, 2, 3, 2);
        CardData weakenAll = MakeBuff("전체약화", TargetType.AllEnemies, StatusEffectType.AttackDown, 2, 3, 2);
        CardData weakenRandom = MakeBuff("무작위약화", TargetType.RandomEnemy, StatusEffectType.AttackDown, 2, 3, 2);
        CardData noneBuff = MakeBuff("효과없음", TargetType.Self, StatusEffectType.None, 2, 3, 2);
        CardData zeroBuff = MakeBuff("지속0", TargetType.Self, StatusEffectType.AttackUp, 2, 3, 0);
        CardData reorder = MakeCard("재정렬", CardType.Special, TargetType.Self, 2, 3);

        // A. 공격 카드 (대상 유형별, 강화 수치 반영)
        CheckText("A1 단일 공격", Desc(strike, false), "적 1명에게 피해 6");
        CheckText("A2 단일 공격 강화", Desc(strike, true), "적 1명에게 피해 9");
        CheckText("A3 전체 공격", Desc(sweep, false), "모든 적에게 피해 4");
        CheckText("A4 전체 공격 강화", Desc(sweep, true), "모든 적에게 피해 6");
        CheckText("A5 무작위 공격", Desc(randomShot, false), "무작위 적 1명에게 피해 7");
        CheckText("A6 무작위 공격 강화", Desc(randomShot, true), "무작위 적 1명에게 피해 10");
        CheckText("A7 자신 대상 공격(데이터 실수)", Desc(selfAttack, false), "사용 불가: 공격 카드는 자신을 대상으로 할 수 없음");

        // B. 방어 카드
        CheckText("B1 방어", Desc(guard, false), "방어도 5 획득");
        CheckText("B2 방어 강화", Desc(guard, true), "방어도 8 획득");

        // C. Buff 카드 (강화 시 수치만 증가, 지속시간 그대로)
        CheckText("C1 집중", Desc(focus, false), "공격력 +2 (2턴)");
        CheckText("C2 집중 강화 (지속시간 그대로)", Desc(focus, true), "공격력 +3 (2턴)");
        CheckText("C3 약화", Desc(weaken, false), "적 1명의 공격력 -2 (2턴)");
        CheckText("C4 약화 강화", Desc(weaken, true), "적 1명의 공격력 -3 (2턴)");
        CheckText("C5 견고", Desc(sturdy, false), "방어도 +2 (2턴)");
        CheckText("C6 균열", Desc(crack, false), "적 1명의 방어도 -2 (2턴)");
        CheckText("C7 전체 대상 Buff", Desc(weakenAll, false), "모든 적의 공격력 -2 (2턴)");
        CheckText("C8 무작위 대상 Buff", Desc(weakenRandom, false), "무작위 적 1명의 공격력 -2 (2턴)");
        CheckText("C9 효과 미지정 Buff", Desc(noneBuff, false), "사용 불가: 효과 미지정");
        CheckText("C10 지속시간 0 Buff", Desc(zeroBuff, false), "효과 없음");

        // D. 특수 카드 (재정렬 = 드로우)
        CheckText("D1 재정렬", Desc(reorder, false), "카드 2장 드로우");
        CheckText("D2 재정렬 강화", Desc(reorder, true), "카드 3장 드로우");

        // E. 기타
        CheckText("E1 카드 없음(null)", CardDescription.Get(null), "");
        strike.description = "이 메모는 설명에 쓰이지 않는다";
        CheckText("E2 CardData.description을 쓰지 않음", Desc(strike, false), "적 1명에게 피해 6");
        CardInstance upgradedStrike = new CardInstance(strike);
        upgradedStrike.Upgrade();
        CardDescription.Get(upgradedStrike);
        Check("E3 설명 생성 후에도 원본 value 그대로", strike.value, 6);

        // F. 종류 / 대상 문구
        CheckText("F1 종류 공격", CardDescription.GetTypeText(CardType.Attack), "공격");
        CheckText("F2 종류 방어", CardDescription.GetTypeText(CardType.Defend), "방어");
        CheckText("F3 종류 강화", CardDescription.GetTypeText(CardType.Buff), "강화");
        CheckText("F4 종류 특수", CardDescription.GetTypeText(CardType.Special), "특수");
        CheckText("F5 대상 단일", CardDescription.GetTargetText(TargetType.SingleEnemy), "단일");
        CheckText("F6 대상 전체", CardDescription.GetTargetText(TargetType.AllEnemies), "전체");
        CheckText("F7 대상 무작위", CardDescription.GetTargetText(TargetType.RandomEnemy), "무작위");
        CheckText("F8 대상 자신", CardDescription.GetTargetText(TargetType.Self), "자신");

        // G. 보정 반영 설명 (Phase 5-B, Q1) - Get(card, user). 최종 수치는 Combatant.GetFinalAttack/GetFinalBlock과 같은 값
        CheckText("G1 Combatant 없음(null) = 기존 문구", DescWith(strike, false, null), "적 1명에게 피해 6");
        CheckText("G2 효과 없는 Combatant = 기존 문구", DescWith(strike, false, MakeUser()), "적 1명에게 피해 6");
        Combatant attackUp = MakeUser(StatusEffectType.AttackUp, 2);
        CheckText("G3 공격력 +2 단일", DescWith(strike, false, attackUp), "적 1명에게 피해 8 (기본 6 + 보정 2)");
        CheckText("G4 공격력 +2 강화 단일 (강화 수치가 기본)", DescWith(strike, true, attackUp), "적 1명에게 피해 11 (기본 9 + 보정 2)");
        CheckText("G5 공격력 +2 전체", DescWith(sweep, false, attackUp), "모든 적에게 피해 6 (기본 4 + 보정 2)");
        CheckText("G6 공격력 +2 무작위", DescWith(randomShot, false, attackUp), "무작위 적 1명에게 피해 9 (기본 7 + 보정 2)");
        CheckText("G7 공격력 -2", DescWith(strike, false, MakeUser(StatusEffectType.AttackDown, 2)), "적 1명에게 피해 4 (기본 6 - 보정 2)");
        CheckText("G8 공격력 -8 (최소 0)", DescWith(strike, false, MakeUser(StatusEffectType.AttackDown, 8)), "적 1명에게 피해 0 (기본 6 - 보정 8)");
        Combatant cancel = MakeUser(StatusEffectType.AttackUp, 2);
        cancel.ApplyStatus(StatusEffectType.AttackDown, 2, 2);
        CheckText("G9 +2와 -2 상쇄 = 괄호 없음", DescWith(strike, false, cancel), "적 1명에게 피해 6");
        Combatant defenseUp = MakeUser(StatusEffectType.DefenseUp, 2);
        CheckText("G10 방어도 +2", DescWith(guard, false, defenseUp), "방어도 7 획득 (기본 5 + 보정 2)");
        CheckText("G11 방어도 +2 강화", DescWith(guard, true, defenseUp), "방어도 10 획득 (기본 8 + 보정 2)");
        CheckText("G12 방어도 -2", DescWith(guard, false, MakeUser(StatusEffectType.DefenseDown, 2)), "방어도 3 획득 (기본 5 - 보정 2)");
        CheckText("G13 방어도 -9 (최소 0)", DescWith(guard, false, MakeUser(StatusEffectType.DefenseDown, 9)), "방어도 0 획득 (기본 5 - 보정 9)");
        CheckText("G14 공격 카드는 방어 보정 무시", DescWith(strike, false, defenseUp), "적 1명에게 피해 6");
        CheckText("G15 방어 카드는 공격 보정 무시", DescWith(guard, false, attackUp), "방어도 5 획득");
        CheckText("G16 Buff 카드 문구 그대로", DescWith(focus, false, attackUp), "공격력 +2 (2턴)");
        CheckText("G17 특수 카드 문구 그대로", DescWith(reorder, false, attackUp), "카드 2장 드로우");
        CheckText("G18 자신 대상 공격 오류 문구 그대로", DescWith(selfAttack, false, attackUp), "사용 불가: 공격 카드는 자신을 대상으로 할 수 없음");
        int effectCountBefore = attackUp.statusEffects.Count;
        int hpBefore = attackUp.currentHp;
        DescWith(strike, false, attackUp);
        Check("G19 설명 생성 후 Combatant 그대로 (효과 수 + 체력)",
              (attackUp.statusEffects.Count == effectCountBefore && attackUp.currentHp == hpBefore) ? 1 : 0, 1);

        // 임시 카드 정리
        DestroyTemp(strike);
        DestroyTemp(sweep);
        DestroyTemp(randomShot);
        DestroyTemp(selfAttack);
        DestroyTemp(guard);
        DestroyTemp(focus);
        DestroyTemp(weaken);
        DestroyTemp(sturdy);
        DestroyTemp(crack);
        DestroyTemp(weakenAll);
        DestroyTemp(weakenRandom);
        DestroyTemp(noneBuff);
        DestroyTemp(zeroBuff);
        DestroyTemp(reorder);

        Debug.Log("===== CardDescriptionTest 결과: PASS " + passCount + " / FAIL " + failCount + " (기대: PASS 51 / FAIL 0) =====");
    }

    // ---------------------------------------------------------------
    // 도우미 함수
    // ---------------------------------------------------------------

    /// <summary>카드 데이터로 카드 한 장을 만들고(필요하면 강화) 설명을 돌려준다.</summary>
    private string Desc(CardData data, bool upgraded)
    {
        CardInstance card = new CardInstance(data);
        if (upgraded)
        {
            card.Upgrade();
        }
        return CardDescription.Get(card);
    }

    /// <summary>보정 반영 설명 (Get(card, user))</summary>
    private string DescWith(CardData data, bool upgraded, Combatant user)
    {
        CardInstance card = new CardInstance(data);
        if (upgraded)
        {
            card.Upgrade();
        }
        return CardDescription.Get(card, user);
    }

    /// <summary>테스트용 카드 사용자(플레이어 대역). effect가 None이 아니면 그 효과를 amount만큼 2턴 건다.</summary>
    private Combatant MakeUser(StatusEffectType effect = StatusEffectType.None, int amount = 0)
    {
        Combatant user = new Combatant();
        user.Init(70);
        if (effect != StatusEffectType.None)
        {
            user.ApplyStatus(effect, amount, 2);
        }
        return user;
    }

    private CardData MakeCard(string cardName, CardType type, TargetType targetType, int value, int upgradedValue)
    {
        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardName = cardName;
        card.type = type;
        card.targetType = targetType;
        card.cost = 1;
        card.value = value;
        card.upgradedValue = upgradedValue;
        return card;
    }

    private CardData MakeBuff(string cardName, TargetType targetType, StatusEffectType effect, int value, int upgradedValue, int duration)
    {
        CardData card = MakeCard(cardName, CardType.Buff, targetType, value, upgradedValue);
        card.statusEffect = effect;
        card.duration = duration;
        return card;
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
