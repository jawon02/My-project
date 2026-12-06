using System.Collections.Generic;
using UnityEngine;

/// <summary>런(한 판 전체)의 진행 상태</summary>
public enum RunState
{
    NotStarted,   // 아직 런을 시작하지 않음
    InBattle,     // 전투 중
    BattleWon,    // 전투에서 이겼고, 카드 보상 선택(또는 건너뛰기)과 다음 전투를 기다리는 중 (Phase 7-B)
    Cleared,      // 마지막 전투까지 이김 = 런 클리어
    Failed        // 전투에서 짐 = 런 실패
}

/// <summary>
/// 런 관리자 (Phase 7-A, 7-B 카드 보상 추가): 여러 전투를 이어서 진행하는 "런 진행"만 담당한다.
/// 전투 계산은 하지 않는다. 기존 CombatManager의 StartRun()(새 런) / StartBattle()(새 전투)를 그대로 부른다.
///  - 전투 사이에 유지: 플레이어 체력, 런 덱(카드 강화 상태 포함)  ← StartBattle()이 건드리지 않음
///  - 전투 사이에 초기화: 방어도, 상태 효과, 에너지, 더미·손패, 적, 로그, 대상 선택 ← StartBattle()이 처리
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

    [Header("현재 상태 (확인용)")]
    public RunState runState = RunState.NotStarted;
    public int currentBattle = 0;      // 지금 몇 번째 전투인지 (1부터, 런 시작 전 0)
    public List<CardData> currentRewardOffer = new List<CardData>();   // 지금 제시 중인 보상 후보 (BattleWon일 때만 채워짐)

    private System.Random rewardRng;   // 보상 추첨용 난수 (새 런마다 rewardSeed로 새로 만든다)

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
    /// </summary>
    public bool StartNextBattle()
    {
        if (runState != RunState.BattleWon || combat == null)
        {
            Debug.Log("[Run] 다음 전투를 시작할 수 없는 상태다. (" + runState + ")");
            return false;
        }

        currentBattle++;
        currentRewardOffer.Clear();   // 지난 전투의 보상 후보는 버린다
        combat.StartBattle();
        runState = RunState.InBattle;
        IgnoreActionInputThisFrame();
        Debug.Log("[Run] 전투 " + currentBattle + "/" + totalBattles + " 시작");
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
