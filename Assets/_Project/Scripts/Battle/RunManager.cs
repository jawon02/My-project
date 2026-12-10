using System.Collections.Generic;
using UnityEngine;

/// <summary>런(한 판 전체)의 진행 상태</summary>
public enum RunState
{
    NotStarted,   // 아직 런을 시작하지 않음
    InBattle,     // 전투 중
    BattleWon,    // 전투에서 이겼고, 카드 보상 선택(또는 건너뛰기)과 다음 전투를 기다리는 중 (Phase 7-B)
    Cleared,      // 마지막 전투까지 이김 = 런 클리어
    Failed,       // 전투에서 짐 = 런 실패
    Resting       // 휴식 중: 체력 회복 또는 카드 1장 강화 중 하나를 고르기를 기다림 (Phase 8). 고르면 다음 전투 시작
}

/// <summary>
/// 런 관리자 (Phase 7-A, 7-B 카드 보상 추가): 여러 전투를 이어서 진행하는 "런 진행"만 담당한다.
/// 전투 계산은 하지 않는다. 기존 CombatManager의 StartRun()(새 런) / StartBattle()(새 전투)를 그대로 부른다.
///  - 전투 사이에 유지: 플레이어 체력, 런 덱(카드 강화 상태 포함)  ← StartBattle()이 건드리지 않음
///  - 전투 사이에 초기화: 방어도, 상태 효과, 에너지, 더미·손패, 적, 로그, 대상 선택 ← StartBattle()이 처리
///
/// 휴식 (Phase 8): restAfterBattle 번호의 전투 보상이 끝나면 Resting → RestHeal(회복) 또는 RestUpgrade(카드 1장 강화) 중 하나 → 다음 전투.
///
/// 사용법: CombatManager와 같은 씬에 두고 Combat 칸을 연결한다.
///         이 컴포넌트가 있는 씬에서는 CombatManager의 Start On Play를 꺼야 한다. (런 시작은 RunManager가 한다)
///         RunManager가 없는 씬은 지금까지와 똑같이 동작한다.
/// </summary>
public class RunManager : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    [Header("설정")]
    public int totalBattles = 3;       // 런 하나의 전투 수 (임시 테스트값)
    public bool startOnPlay = true;    // 플레이 버튼을 누르면 자동으로 새 런을 시작할지

    [Header("카드 보상 (Phase 7-B)")]
    public CardPool rewardPool;        // 보상 후보를 뽑을 카드 풀 (비어 있으면 후보 0장, 건너뛰기만 가능)
    public int rewardSeed = 0;         // 난수 시드. 0이면 매번 무작위, 다른 값이면 같은 런에서 같은 후보가 나온다
    public int rewardCount = 3;        // 보상 후보 장수
    public int commonWeight = CardReward.DefaultCommonWeight;         // 일반 등급 가중치 (기본 70)
    public int rareWeight = CardReward.DefaultRareWeight;             // 희귀 등급 가중치 (기본 25)
    public int legendaryWeight = CardReward.DefaultLegendaryWeight;   // 전설 등급 가중치 (기본 5)

    [Header("휴식 (Phase 8)")]
    public int restAfterBattle = 0;    // 0 = 휴식 없음. 이 번호의 전투 보상이 끝난 뒤에 휴식 (마지막 전투 뒤에는 휴식 없음)
    public int restHealPercent = 30;   // 휴식 회복량 = 최대 체력의 몇 % (정수. 소수 계산 오차를 피하려고 float를 쓰지 않는다)

    [Header("현재 상태 (확인용)")]
    public RunState runState = RunState.NotStarted;
    public int currentBattle = 0;      // 지금 몇 번째 전투인지 (1부터, 런 시작 전 0)
    public List<CardData> currentRewardOffer = new List<CardData>();   // 지금 제시 중인 보상 후보 (BattleWon일 때만 채워짐)

    private System.Random rewardRng;   // 보상 추첨용 난수 (새 런마다 rewardSeed로 새로 만든다)

    // (Phase 8.5) 기록용 알림: 보상·휴식 선택이 성공했을 때만 1번
    public event System.Action<CardData> RewardChosen;                // 고른 카드
    public event System.Action RewardSkipped;
    public event System.Action<int> RestHealed;                       // 실제 회복된 HP (가득 차 있었으면 0)
    public event System.Action<CardInstance, int, int> RestUpgraded;  // 강화한 카드, 강화 전 수치, 강화 후 수치

    // ---------------------------------------------------------------
    // Unity 기본 함수
    // ---------------------------------------------------------------

    private void Start()
    {
        if (startOnPlay)
        {
            StartNewRun();
        }
    }

    private void Update()
    {
        // 전투가 끝났는지 매 프레임 확인한다. (자동 테스트는 CheckBattleResult를 직접 부른다)
        CheckBattleResult();
    }

    // ---------------------------------------------------------------
    // 런 진행
    // ---------------------------------------------------------------

    /// <summary>
    /// 새 런을 시작한다: 새 런(체력 최대, 런 덱 새로 만들기) → 전투 1 시작.
    /// 패배 후 "다시 시작"과 런 클리어 후 "새 런" 버튼도 이 함수를 부르게 된다. (UI 연결은 Phase 7-C)
    /// </summary>
    public void StartNewRun()
    {
        if (combat == null)
        {
            Debug.LogError("[Run] Combat 칸이 비어 있다. CombatManager를 연결하자.");
            return;
        }

        // 보상 난수를 새로 만든다. 시드 0이면 시계 값으로 무작위
        rewardRng = new System.Random(rewardSeed != 0 ? rewardSeed : System.Environment.TickCount);
        currentRewardOffer.Clear();

        combat.StartRun();
        combat.StartBattle();
        currentBattle = 1;
        runState = RunState.InBattle;
        IgnoreActionInputThisFrame();
        Debug.Log("[Run] 새 런 시작 - 전투 " + currentBattle + "/" + totalBattles);
    }

    /// <summary>
    /// 전투 결과를 확인해서 런 상태를 바꾼다. 전투 중(InBattle)일 때만 확인한다.
    /// 승리 → 마지막 전투면 Cleared(보상 없음), 아니면 BattleWon + 보상 후보 생성 / 패배 → Failed
    /// </summary>
    public void CheckBattleResult()
    {
        if (runState != RunState.InBattle || combat == null)
        {
            return;
        }

        if (combat.state == BattleState.Victory)
        {
            if (currentBattle >= totalBattles)
            {
                runState = RunState.Cleared;
                currentRewardOffer.Clear();   // 마지막 전투 승리는 보상 없음
                Debug.Log("[Run] 런 클리어! (전투 " + currentBattle + "/" + totalBattles + ")");
            }
            else
            {
                runState = RunState.BattleWon;
                GenerateRewardOffer();
                Debug.Log("[Run] 전투 " + currentBattle + " 승리 - 보상 후보 " + currentRewardOffer.Count + "장, 선택 대기");
            }
        }
        else if (combat.state == BattleState.Defeat)
        {
            runState = RunState.Failed;
            currentRewardOffer.Clear();
            Debug.Log("[Run] 런 실패 (전투 " + currentBattle + "에서 패배)");
        }
    }

    /// <summary>
    /// 다음 전투를 시작한다. 전투에서 이긴 상태(BattleWon)일 때만 동작하고, 그 외에는 무시한다(false).
    /// 플레이어 체력과 런 덱은 그대로 두고, 전투 상태만 새로 시작한다.
    /// 보상을 고르지 않고 부르면 "건너뛰기"와 같다. (SkipReward가 이 함수를 그대로 부른다)
    /// (Phase 8) 휴식 조건이면 전투를 시작하지 않고 Resting으로 바꾸고 true 반환(보상 단계가 끝났다는 뜻).
    ///  다음 전투는 휴식에서 RestHeal / RestUpgrade 중 하나를 고를 때 시작된다.
    ///  Resting 상태에서 이 함수를 부르면 BattleWon이 아니므로 무시(false) → 휴식을 건너뛸 수 없다.
    /// </summary>
    public bool StartNextBattle()
    {
        if (runState != RunState.BattleWon || combat == null)
        {
            Debug.Log("[Run] 다음 전투를 시작할 수 없는 상태다. (" + runState + ")");
            return false;
        }

        if (ShouldRestNow())
        {
            currentRewardOffer.Clear();   // 보상 단계는 끝났으니 후보는 버린다
            runState = RunState.Resting;
            Debug.Log("[Run] 전투 " + currentBattle + " 보상 끝 - 휴식");
            return true;
        }

        BeginNextBattle();
        return true;
    }

    /// <summary>
    /// 다음 전투를 실제로 시작하는 공통 부분. (보상 뒤 StartNextBattle, 휴식 뒤 RestHeal·RestUpgrade가 부른다)
    /// 상태 검사는 부르는 쪽이 이미 했다고 보고 여기서는 하지 않는다.
    /// </summary>
    private void BeginNextBattle()
    {
        currentBattle++;
        currentRewardOffer.Clear();   // 지난 전투의 보상 후보는 버린다
        combat.StartBattle();
        runState = RunState.InBattle;
        IgnoreActionInputThisFrame();
        Debug.Log("[Run] 전투 " + currentBattle + "/" + totalBattles + " 시작");
    }

    /// <summary>
    /// 지금 끝난 전투의 보상 뒤에 휴식할 차례인지. (Phase 8)
    /// restAfterBattle이 0이면 휴식 없음, 마지막 전투 뒤에는 휴식 없음(어차피 런 클리어).
    /// 새 런은 currentBattle을 1로 되돌리므로 휴식 진행도도 따로 초기화할 필요가 없다.
    /// </summary>
    private bool ShouldRestNow()
    {
        return restAfterBattle > 0 && currentBattle == restAfterBattle && currentBattle < totalBattles;
    }

    // ---------------------------------------------------------------
    // 휴식 (Phase 8) — 휴식 화면(Phase 8-B)의 버튼·카드 칸이 이 함수들을 부른다
    // 회복 또는 강화 중 "하나만" 고를 수 있다. 고르면 바로 다음 전투가 시작된다.
    // ---------------------------------------------------------------

    /// <summary>
    /// 휴식에서 회복할 체력. = Min(최대 체력 × 퍼센트 / 100 (정수 나눗셈, 버림), 잃은 체력). 0 미만이면 0.
    /// 휴식 중이 아니어도 계산만 해서 돌려준다. (화면 표시용)
    /// </summary>
    public int GetRestHealAmount()
    {
        if (combat == null || combat.player == null)
        {
            return 0;
        }
        Combatant player = combat.player.combatant;
        int heal = player.maxHp * restHealPercent / 100;   // 70 × 30 / 100 = 21
        int missing = player.maxHp - player.currentHp;     // 최대 체력을 넘지 않게 잃은 만큼까지만
        return Mathf.Max(0, Mathf.Min(heal, missing));
    }

    /// <summary>휴식에서 강화할 수 있는 런 덱 카드 목록. 휴식 중이 아니면 빈 목록.</summary>
    public List<CardInstance> GetRestUpgradeCandidates()
    {
        if (runState != RunState.Resting || combat == null || combat.cardManager == null)
        {
            return new List<CardInstance>();
        }
        return combat.cardManager.GetUpgradableCards();
    }

    /// <summary>휴식 중이고 강화할 카드가 1장 이상 있으면 true. (없으면 회복만 고를 수 있다)</summary>
    public bool CanRestUpgrade()
    {
        return runState == RunState.Resting && GetRestUpgradeCandidates().Count > 0;
    }

    /// <summary>
    /// 휴식: 체력 회복을 고른다 → 회복 → 다음 전투 시작. 휴식 중이 아니면 무시(false).
    /// 체력이 가득 차 있어도 고를 수 있다 (회복량 0).
    /// </summary>
    public bool RestHeal()
    {
        if (runState != RunState.Resting || combat == null || combat.player == null)
        {
            Debug.Log("[Run] 휴식 중이 아니라서 회복할 수 없다. (" + runState + ")");
            return false;
        }

        int amount = GetRestHealAmount();
        Combatant player = combat.player.combatant;
        player.Heal(amount);   // 0이면 아무 일도 없다
        Debug.Log("[Run] 휴식 - 체력 " + amount + " 회복 (" + player.currentHp + "/" + player.maxHp + ")");

        BeginNextBattle();
        // 다음 전투 시작(StartBattle)이 화면 로그를 비우므로, 휴식 로그는 시작한 "뒤에" 남긴다
        if (amount > 0)
        {
            BattleLog.Add("휴식: 체력 " + amount + " 회복 (" + player.currentHp + "/" + player.maxHp + ")");
        }
        else
        {
            BattleLog.Add("휴식: 체력이 가득 참 (" + player.currentHp + "/" + player.maxHp + ")");
        }
        RestHealed?.Invoke(amount);   // 기록용 알림
        return true;
    }

    /// <summary>
    /// 휴식: 런 덱 카드 1장 강화를 고른다 → 강화 → 다음 전투 시작. 성공하면 true.
    /// 휴식 중이 아니거나, 카드가 없거나(null), 런 덱에 없는 카드거나, 강화할 수 없는 카드면 false.
    /// 실패하면 상태는 Resting 그대로라서 다시 고를 수 있다.
    /// </summary>
    public bool RestUpgrade(CardInstance card)
    {
        if (runState != RunState.Resting || combat == null || combat.cardManager == null)
        {
            Debug.Log("[Run] 휴식 중이 아니라서 강화할 수 없다. (" + runState + ")");
            return false;
        }
        if (card == null || !combat.cardManager.runDeck.Contains(card))
        {
            Debug.Log("[Run] 휴식 강화: 런 덱에 없는 카드다.");
            return false;
        }
        if (!card.CanUpgrade)
        {
            Debug.Log("[Run] 휴식 강화: '" + card.Name + "'은(는) 강화할 수 없다.");
            return false;
        }

        int before = card.Value;   // 로그용: 강화 전 수치
        if (!combat.cardManager.UpgradeCard(card))   // 실제 강화는 기존 함수가 한다 (이 카드 한 장만)
        {
            return false;
        }

        BeginNextBattle();
        // 이름은 "+" 없는 원래 이름으로 남긴다
        BattleLog.Add("휴식: " + card.data.cardName + " 강화 (" + before + " → " + card.Value + ")");
        RestUpgraded?.Invoke(card, before, card.Value);   // 기록용 알림
        return true;
    }

    // ---------------------------------------------------------------
    // 카드 보상 (Phase 7-B) — 화면(보상 UI, Phase 7-C)의 보상 카드 칸·건너뛰기 버튼이 이 함수들을 부른다
    // ---------------------------------------------------------------

    /// <summary>
    /// 보상 후보 중 index번(0부터) 카드 1장만 런 덱에 넣고 다음 전투를 시작한다. 성공하면 true.
    /// BattleWon이 아니거나 번호가 후보 범위 밖이면 아무것도 하지 않는다(false).
    /// </summary>
    public bool ChooseReward(int index)
    {
        if (runState != RunState.BattleWon || combat == null)
        {
            Debug.Log("[Run] 보상을 고를 수 없는 상태다. (" + runState + ")");
            return false;
        }
        if (index < 0 || index >= currentRewardOffer.Count)
        {
            Debug.Log("[Run] 잘못된 보상 번호: " + index + " (후보 " + currentRewardOffer.Count + "장)");
            return false;
        }

        CardData chosen = currentRewardOffer[index];
        combat.cardManager.AddCardToRunDeck(chosen);   // 미강화 새 카드 1장
        Debug.Log("[Run] 보상 선택: " + chosen.cardName);
        bool started = StartNextBattle();
        if (started)
        {
            // Phase 7-C: 다음 전투 시작(StartBattle)이 화면 로그를 비우므로, 획득 로그는 시작한 "뒤에" 남긴다
            BattleLog.Add(chosen.cardName + " 획득 (덱 " + combat.cardManager.runDeck.Count + "장)");
            RewardChosen?.Invoke(chosen);   // 기록용 알림
        }
        return started;
    }

    /// <summary>
    /// 보상을 건너뛴다: 카드 없이(다른 보상도 없음) 바로 다음 전투. BattleWon이 아니면 무시(false).
    /// </summary>
    public bool SkipReward()
    {
        bool wasWaiting = runState == RunState.BattleWon;
        if (wasWaiting)
        {
            Debug.Log("[Run] 보상 건너뛰기");
        }
        bool started = StartNextBattle();
        if (started && wasWaiting)
        {
            // Phase 7-C: 다음 전투가 시작된 뒤에 남겨야 화면 로그에 보인다
            BattleLog.Add("보상을 건너뛰었다");
            RewardSkipped?.Invoke();   // 기록용 알림
        }
        return started;
    }

    /// <summary>보상 풀에서 후보를 만든다. 풀이 없거나 비어 있으면 0장 (에러 없음).</summary>
    private void GenerateRewardOffer()
    {
        currentRewardOffer.Clear();
        if (rewardPool == null || rewardPool.cards == null)
        {
            return;
        }
        if (rewardRng == null)
        {
            rewardRng = new System.Random(rewardSeed != 0 ? rewardSeed : System.Environment.TickCount);
        }

        currentRewardOffer.AddRange(CardReward.GenerateOffer(rewardPool.cards, rewardRng, rewardCount,
                                                             commonWeight, rareWeight, legendaryWeight));
    }

    /// <summary>
    /// 이 프레임의 행동 입력(카드 사용·턴 종료)을 무시하게 한다. (CombatManager.RestartRun과 같은 방식)
    /// 버튼 클릭과 같은 프레임에 눌린 Space가 새 전투의 1턴을 바로 끝내는 것을 막는다. 다음 프레임부터는 정상이다.
    /// </summary>
    private void IgnoreActionInputThisFrame()
    {
        combat.lastActionInputFrame = Time.frameCount;
    }
}
