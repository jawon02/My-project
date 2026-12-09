using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어 관리자: 체력/방어도(Combatant) + 에너지 + 카드 사용 처리.
/// 빈 오브젝트(예: "Player")에 붙여서 사용한다.
/// 턴 진행 순서(드로우 포함)는 나중에 만들 CombatManager가 담당하고,
/// 이 클래스는 "플레이어 쪽 상태 변화"만 책임진다.
/// </summary>
public class PlayerController : MonoBehaviour
{
    [Header("기본 설정 (명세 초기값)")]
    public int startMaxHp = 70;    // 런 시작 시 최대 체력
    public int maxEnergy = 3;      // 기본 최대 에너지

    [Header("연결")]
    public CardManager cardManager;   // 손패를 가진 CardManager를 인스펙터에서 연결

    [Header("현재 상태 (확인용)")]
    public Combatant combatant = new Combatant();   // 체력, 방어도
    public int energy = 0;                          // 현재 에너지

    /// <summary>
    /// 마지막 공격 계산 글 (Phase 10-E, Q1). 예: "(6 + 2) × 2 = 16". 화면 계산 띠가 읽기만 한다.
    /// 공격 카드의 실제 피해 계산 직후 그 값으로 만든다 (재계산 없음, 적 방어도 적용 전 값).
    /// 전투 시작 시 "" 로 초기화. 공격이 아닌 카드는 이 값을 바꾸지 않는다.
    /// </summary>
    public string lastAttackFormulaText { get; private set; } = "";

    /// <summary>플레이어가 죽었는지 (체력 0 이하)</summary>
    public bool IsDead
    {
        get { return combatant.IsDead; }
    }

    // ---------------------------------------------------------------
    // 런 / 전투 / 턴 시작과 종료
    // ---------------------------------------------------------------

    /// <summary>
    /// 런(한 판 전체)이 시작될 때 딱 한 번 호출. 체력을 최대로 채운다.
    /// 전투가 끝나도 체력은 자동으로 회복되지 않으므로, 전투마다 호출하면 안 된다.
    /// </summary>
    public void InitRun()
    {
        combatant.Init(startMaxHp);   // 체력 최대 + 상태 효과도 모두 지워진다
        combatant.displayName = "플레이어";
        combatant.isPlayer = true;    // 수학 효과(공격 배수·덧셈 보정)는 플레이어에게만 걸린다 (Phase 6)
        energy = 0;
        Debug.Log("[Player] 런 시작 - 체력 " + combatant.currentHp + "/" + combatant.maxHp);
    }

    /// <summary>전투 시작 시 호출. 방어도를 0으로 만들고 상태 효과를 모두 지운다. (체력은 유지)</summary>
    public void StartBattle()
    {
        combatant.displayName = "플레이어";
        combatant.isPlayer = true;    // (Phase 6) InitRun 없이 전투만 시작하는 경우 대비
        combatant.ResetBlock();
        combatant.ClearStatusEffects();   // 이전 전투의 효과가 남아 있지 않게 (안전장치)
        energy = 0;
        lastAttackFormulaText = "";       // (Phase 10-E) 새 전투에는 마지막 계산이 없다 → 계산 띠 숨김
    }

    /// <summary>
    /// 플레이어 턴 시작 시 호출. 순서(확정): 방어도 초기화 → 에너지 최대치까지 회복.
    /// (카드 5장 드로우는 CombatManager가 이 다음에 호출한다.)
    /// </summary>
    public void StartTurn()
    {
        combatant.ResetBlock();   // 지난 턴에 얻은 방어도는 여기서 사라진다
        energy = maxEnergy;       // 에너지 최대치까지 회복
        Debug.Log("[Player] 턴 시작 - 방어도 초기화, 에너지 " + energy + "/" + maxEnergy);
    }

    /// <summary>
    /// 플레이어 턴 종료 시 호출. 남은 에너지는 소멸하고,
    /// 플레이어에게 걸린 상태 효과의 지속시간이 1 줄어든다. (0이 되면 만료)
    /// 예) 지속시간 2인 효과를 1턴에 쓰면: 1턴 종료 → 1, 2턴 종료 → 0(만료). 사용한 턴 포함 2턴 동안 적용.
    /// </summary>
    public void EndTurn()
    {
        Debug.Log("[Player] 턴 종료 - 남은 에너지 " + energy + " 소멸");
        energy = 0;
        combatant.TickStatusEffects();
    }

    /// <summary>
    /// 최대 에너지를 올린다. (카드/유물 효과용)
    /// 지금은 최대치만 올라가고, 늘어난 에너지는 다음 턴 시작부터 적용된다.
    /// </summary>
    public void IncreaseMaxEnergy(int amount)
    {
        if (amount <= 0)
        {
            return;
        }
        maxEnergy += amount;
    }

    // ---------------------------------------------------------------
    // 에너지 사용 (카드와 스킬이 똑같이 사용 - 스킬은 나중에 이 함수를 재사용)
    // ---------------------------------------------------------------

    /// <summary>현재 에너지로 cost를 낼 수 있으면 true</summary>
    public bool CanAfford(int cost)
    {
        return energy >= cost;
    }

    /// <summary>에너지가 충분하면 cost만큼 차감하고 true, 부족하면 아무것도 안 하고 false</summary>
    public bool TrySpendEnergy(int cost)
    {
        if (!CanAfford(cost))
        {
            return false;
        }
        energy -= cost;
        return true;
    }

    // ---------------------------------------------------------------
    // 카드 사용
    // ---------------------------------------------------------------

    /// <summary>
    /// 손패의 handIndex번째 카드를 사용한다. (대상이 1명인 경우의 간단한 버전)
    /// target: 공격 카드가 때릴 대상의 Combatant (적). 방어 카드에는 null을 넘겨도 된다.
    /// 내부에서는 아래의 대상 목록 버전(TryPlayCardOnTargets)을 그대로 호출한다. (Phase 1~2 코드와 테스트 호환용)
    /// </summary>
    public bool TryPlayCard(int handIndex, Combatant target)
    {
        List<Combatant> targets = new List<Combatant>();
        if (target != null)
        {
            targets.Add(target);
        }
        return TryPlayCardOnTargets(handIndex, targets);
    }

    /// <summary>
    /// 손패의 handIndex번째 카드를 사용한다. 성공하면 true, 실패하면 false.
    /// 순서(확정): 에너지 확인 및 지불 → 효과 적용 → 버림 더미로 이동.
    /// targets: 공격 카드가 때릴 대상 목록 (누구를 때릴지는 CombatManager가 카드의 대상 유형을 보고 정해서 넘겨준다)
    ///          단일·무작위 공격 = 1명, 전체 공격 = 살아 있는 적 전부(왼쪽부터). 방어 카드는 빈 목록이면 된다.
    ///          Buff 카드도 같다: 적에게 거는 카드는 대상 목록, 자신에게 거는(Self) 카드는 빈 목록.
    /// 실패하면(에너지 부족, 잘못된 번호, 대상 없음, 효과가 지정되지 않은 Buff 카드 등) 에너지도 카드도 그대로다.
    /// </summary>
    public bool TryPlayCardOnTargets(int handIndex, List<Combatant> targets)
    {
        if (cardManager == null)
        {
            Debug.LogError("[Player] CardManager가 연결되지 않았다.");
            return false;
        }
        if (targets == null)
        {
            targets = new List<Combatant>();   // null이 오면 "대상 없음"으로 취급
        }

        // 1) 손패에 그 카드가 있는지 확인
        if (handIndex < 0 || handIndex >= cardManager.hand.Count)
        {
            Debug.LogWarning("[Player] 손패에 " + handIndex + "번 카드가 없다.");
            BattleLog.Add("손패에 그 카드가 없습니다.");   // 화면 로그
            return false;
        }
        CardInstance card = cardManager.hand[handIndex];   // 손패의 카드 한 장 (강화 상태 포함)

        // 2) Buff 카드인데 걸어 줄 효과가 지정되지 않았으면(데이터 실수) 사용할 수 없다.
        //    에너지를 쓰기 전에 막으므로 에너지도 그대로, 카드도 손패에 그대로 남는다.
        if (card.Type == CardType.Buff && card.StatusEffect == StatusEffectType.None)
        {
            Debug.LogWarning("[Player] '" + card.Name + "': Buff 카드에 Status Effect가 지정되지 않았다. (카드 데이터 확인)");
            BattleLog.Add("카드 데이터 오류: " + card.Name + "에 효과가 지정되지 않았습니다.");   // 화면 로그
            return false;
        }

        // 2-1) 적에게 거는 Buff 카드(약화 등)인데 대상이 없으면 사용할 수 없다. (공격 카드와 같은 규칙)
        if (card.Type == CardType.Buff && card.TargetType != TargetType.Self && CountTargets(targets) == 0)
        {
            Debug.LogWarning("[Player] '" + card.Name + "': 적에게 거는 카드는 대상이 필요하다.");
            BattleLog.Add("사용할 수 있는 대상이 없습니다. (" + card.Name + ")");   // 화면 로그
            return false;
        }

        // 3) 공격 카드인데 대상 유형이 Self(자신)이면 사용할 수 없다. (MVP 확정 규칙: 자기 자신 공격 금지)
        if (card.Type == CardType.Attack && card.TargetType == TargetType.Self)
        {
            Debug.LogWarning("[Player] '" + card.Name + "': 공격 카드는 자신을 대상으로 할 수 없다. (카드 데이터의 Target Type 확인)");
            BattleLog.Add("카드 데이터 오류: 공격 카드는 자신을 대상으로 할 수 없습니다. (" + card.Name + ")");   // 화면 로그
            return false;
        }

        // 4) 공격 카드인데 대상이 없으면 사용할 수 없다. (에너지를 쓰기 전에 막는다)
        if (card.Type == CardType.Attack && CountTargets(targets) == 0)
        {
            Debug.LogWarning("[Player] 공격 카드는 대상이 필요하다.");
            BattleLog.Add("사용할 수 있는 대상이 없습니다. (" + card.Name + ")");   // 화면 로그
            return false;
        }

        // 5) 에너지 확인 및 지불 (전체 공격이어도 에너지는 한 번만 낸다)
        if (!TrySpendEnergy(card.Cost))
        {
            Debug.Log("[Player] 에너지 부족 - '" + card.Name + "' (비용 " + card.Cost + ") / 현재 에너지 " + energy);
            BattleLog.Add("에너지가 부족합니다. (" + card.Name + " 비용 " + card.Cost + ", 현재 에너지 " + energy + ")");   // 화면 로그
            return false;
        }

        // 6) 효과 적용
        ApplyCardEffect(card, targets);

        // 7) 사용한 카드를 버림 더미로 이동 (소멸 없음)
        cardManager.DiscardFromHand(handIndex);

        Debug.Log("[Player] 카드 사용: " + card.Name + " (비용 " + card.Cost + ") → 에너지 " + energy + "/" + maxEnergy);
        return true;
    }

    /// <summary>카드 종류에 따라 효과를 적용한다.</summary>
    private void ApplyCardEffect(CardInstance card, List<Combatant> targets)
    {
        switch (card.Type)
        {
            case CardType.Attack:
                // 받은 대상 목록의 순서대로(전체 공격이면 왼쪽 적부터) 한 명씩 피해를 준다.
                // 대상의 방어도가 먼저 깎이고, 막지 못한 피해만 체력에 들어간다. (Combatant가 처리)
                foreach (Combatant target in targets)
                {
                    if (target == null)
                    {
                        continue;
                    }
                    // 최종 피해 = Max(0, (카드 피해 + 공격력 보정 + 덧셈 보정) × 공격 배수). 대상마다 따로 계산한다. (Phase 6-B)
                    // 카드 설명(CardDescription)도 같은 함수를 쓰므로 설명 숫자와 실제 피해가 항상 같다.
                    int damage = combatant.GetFinalCardAttack(card.Value);   // 강화된 카드면 강화 수치가 기본값
                    // (Phase 10-E) 방금 계산한 damage를 그대로 글로 남긴다 (방어도 적용 전. 여러 대상이면 마지막 대상 값)
                    lastAttackFormulaText = CardDescription.GetCalcResultText(card.Value, combatant.GetCardAttackModifier(),
                                                                              combatant.GetAttackMultiplier(), damage);
                    int hpLost = target.TakeDamage(damage);
                    Debug.Log("[Player] 공격 " + damage + AttackBonusText(card.Value, damage) + " → " + TargetName(target)
                              + " 체력 -" + hpLost + " (남은 체력 " + target.currentHp + ", 남은 방어도 " + target.block + ")");
                    BattleLog.Add("플레이어가 " + card.Name + " 사용: " + TargetName(target) + "에게 피해 " + damage
                                  + BlockedText(damage, hpLost));   // 화면 로그
                }
                break;

            case CardType.Defend:
                // 방어 카드는 항상 플레이어 자신에게 적용된다.
                if (card.TargetType != TargetType.Self)
                {
                    // 데이터 실수 알림 (확정: 경고만 남기고 자신에게 적용)
                    Debug.LogWarning("[Player] '" + card.Name + "': 방어 카드의 Target Type이 Self가 아니다. 자신에게 적용한다. (카드 데이터 확인)");
                }
                // 최종 방어도 = Max(0, 카드 방어도 + 플레이어의 방어도 보정)
                int blockGain = combatant.GetFinalBlock(card.Value);   // 강화된 카드면 강화 수치가 기본값
                combatant.GainBlock(blockGain);
                Debug.Log("[Player] 방어도 +" + blockGain + BonusText(card.Value, blockGain) + " → 현재 방어도 " + combatant.block);
                BattleLog.Add("플레이어가 " + card.Name + " 사용: 방어도 " + blockGain + " 획득");   // 화면 로그
                break;

            case CardType.Buff:
                // 상태 효과를 건다. 수치 = 카드 수치(강화 시 강화 수치), 지속시간 = 카드의 지속시간(강화해도 그대로)
                if (card.TargetType == TargetType.Self)
                {
                    bool applied = combatant.ApplyStatus(card.StatusEffect, card.Value, card.Duration);   // 자신에게 (집중, 견고)
                    // 화면 로그: 재적용이면 기존 수치가 유지되므로, 카드 수치가 아니라 실제로 걸린 효과를 보여 준다.
                    BattleLog.Add("플레이어가 " + card.Name + " 사용: "
                                  + (applied ? combatant.GetStatusText(card.StatusEffect) : "효과 없음"));
                }
                else
                {
                    // 적에게 (약화, 균열). 대상 목록은 CombatManager가 카드의 Target Type을 보고 정해 준다.
                    foreach (Combatant target in targets)
                    {
                        if (target != null)
                        {
                            bool applied = target.ApplyStatus(card.StatusEffect, card.Value, card.Duration);
                            BattleLog.Add("플레이어가 " + card.Name + " 사용: " + TargetName(target) + " "
                                          + (applied ? target.GetStatusText(card.StatusEffect) : "효과 없음"));   // 화면 로그
                        }
                    }
                }
                break;

            case CardType.Special:
                // 지금 있는 특수 카드는 재정렬뿐이다: 카드 수치만큼 드로우 (기본 2장, 강화 3장)
                // 손패 10장 제한과 뽑기 더미 재셔플은 CardManager.DrawCards가 기존 규칙대로 처리한다.
                // 확정 순서(효과 → 버림)대로, 재정렬 카드가 아직 손패에 있는 상태에서 드로우한다.
                if (card.TargetType != TargetType.Self)
                {
                    Debug.LogWarning("[Player] '" + card.Name + "': 특수 카드의 Target Type이 Self가 아니다. 그대로 적용한다. (카드 데이터 확인)");
                }
                int drawn = cardManager.DrawCards(card.Value);   // 반환값 = 뽑기 더미에서 실제로 꺼낸 장수
                Debug.Log("[Player] '" + card.Name + "': 카드 " + card.Value + "장 드로우 (뽑기 더미에서 꺼낸 카드 " + drawn + "장)");
                BattleLog.Add("플레이어가 " + card.Name + " 사용: 카드 " + card.Value + "장 드로우");   // 화면 로그
                break;
        }
    }

    /// <summary>보정이 있으면 "(기본 6, 보정 +2)" 같은 글을, 없으면 빈 문자열을 돌려준다. (로그용)</summary>
    private string BonusText(int baseValue, int finalValue)
    {
        if (baseValue == finalValue)
        {
            return "";
        }
        int diff = finalValue - baseValue;
        return " (기본 " + baseValue + ", 보정 " + (diff >= 0 ? "+" : "") + diff + ")";
    }

    /// <summary>
    /// 공격 로그용 보정 글 (Phase 6-B). 공격 배수가 없으면 기존 BonusText 그대로 "(기본 6, 보정 +4)",
    /// 배수가 있으면 카드 설명과 같은 공식 글 "((기본 6 + 보정 2) × 2)".
    /// </summary>
    private string AttackBonusText(int baseValue, int finalValue)
    {
        int multiplier = combatant.GetAttackMultiplier();
        if (multiplier == 1)
        {
            return BonusText(baseValue, finalValue);
        }
        return CardDescription.GetAttackFormulaText(baseValue, combatant.GetCardAttackModifier(), multiplier);
    }

    /// <summary>화면 로그용: 방어도에 막힌 피해가 있으면 " (방어도로 3 막음)", 없으면 빈 문자열</summary>
    private string BlockedText(int damage, int hpLost)
    {
        int blocked = damage - hpLost;
        return (blocked > 0) ? " (방어도로 " + blocked + " 막음)" : "";
    }

    /// <summary>로그에 쓸 대상 이름</summary>
    private string TargetName(Combatant target)
    {
        return string.IsNullOrEmpty(target.displayName) ? "적" : target.displayName;
    }

    /// <summary>대상 목록에서 비어 있지 않은(null이 아닌) 대상의 수</summary>
    private int CountTargets(List<Combatant> targets)
    {
        int count = 0;
        foreach (Combatant target in targets)
        {
            if (target != null)
            {
                count++;
            }
        }
        return count;
    }

    // ---------------------------------------------------------------
    // 디버그
    // ---------------------------------------------------------------

    /// <summary>현재 상태를 콘솔에 출력한다. (테스트용)</summary>
    public void LogState()
    {
        Debug.Log("[Player 상태] 체력 " + combatant.currentHp + "/" + combatant.maxHp
                  + " / 방어도 " + combatant.block
                  + " / 에너지 " + energy + "/" + maxEnergy);
    }
}
