using UnityEngine;

/// <summary>런(한 판 전체)의 진행 상태</summary>
public enum RunState
{
    NotStarted,   // 아직 런을 시작하지 않음
    InBattle,     // 전투 중
    BattleWon,    // 전투에서 이겼고, 다음 전투를 기다리는 중 (Phase 7-B에서 이 자리에 카드 보상 선택이 들어간다)
    Cleared,      // 마지막 전투까지 이김 = 런 클리어
    Failed        // 전투에서 짐 = 런 실패
}

/// <summary>
/// 런 관리자 (Phase 7-A): 여러 전투를 이어서 진행하는 "런 진행"만 담당한다.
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

    [Header("현재 상태 (확인용)")]
    public RunState runState = RunState.NotStarted;
    public int currentBattle = 0;      // 지금 몇 번째 전투인지 (1부터, 런 시작 전 0)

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

        combat.StartRun();
        combat.StartBattle();
        currentBattle = 1;
        runState = RunState.InBattle;
        IgnoreActionInputThisFrame();
        Debug.Log("[Run] 새 런 시작 - 전투 " + currentBattle + "/" + totalBattles);
    }

    /// <summary>
    /// 전투 결과를 확인해서 런 상태를 바꾼다. 전투 중(InBattle)일 때만 확인한다.
    /// 승리 → 마지막 전투면 Cleared, 아니면 BattleWon / 패배 → Failed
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
                Debug.Log("[Run] 런 클리어! (전투 " + currentBattle + "/" + totalBattles + ")");
            }
            else
            {
                runState = RunState.BattleWon;
                Debug.Log("[Run] 전투 " + currentBattle + " 승리 - 다음 전투 대기");
            }
        }
        else if (combat.state == BattleState.Defeat)
        {
            runState = RunState.Failed;
            Debug.Log("[Run] 런 실패 (전투 " + currentBattle + "에서 패배)");
        }
    }

    /// <summary>
    /// 다음 전투를 시작한다. 전투에서 이긴 상태(BattleWon)일 때만 동작하고, 그 외에는 무시한다(false).
    /// 플레이어 체력과 런 덱은 그대로 두고, 전투 상태만 새로 시작한다.
    /// </summary>
    public bool StartNextBattle()
    {
        if (runState != RunState.BattleWon || combat == null)
        {
            Debug.Log("[Run] 다음 전투를 시작할 수 없는 상태다. (" + runState + ")");
            return false;
        }

        currentBattle++;
        combat.StartBattle();
        runState = RunState.InBattle;
        IgnoreActionInputThisFrame();
        Debug.Log("[Run] 전투 " + currentBattle + "/" + totalBattles + " 시작");
        return true;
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
