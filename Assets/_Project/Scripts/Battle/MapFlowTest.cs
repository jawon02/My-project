using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Phase 11-2 자동 테스트: RunManager 맵 모드 (노드 선택 → 전투/휴식 → 맵 복귀 → 구역 전환 → 최종 보스 클리어).
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 방법: 카드·카드 풀·맵(MapData)·RunManager·RunStatsRecorder를 임시로 만들고 끝나면 지운다. (씬·에셋은 바뀌지 않는다)
///       승리는 임시 처치 카드(0코스트 99)를 손패에 넣고 PlayCard, 패배는 체력 1로 두고 턴을 넘긴다. (RunStatsTest와 같은 방식)
///       CSV는 임시 폴더(temporaryCachePath)에만 저장하고 끝나면 폴더째 지운다.
///
/// 주의: L 구간은 일부러 잘못된 맵을 넣는다. "[Run] 맵 오류" / "[Run] 맵이 올바르지 않아" 빨간 로그가 나오는 것이 정상이다.
/// 전제: CombatManager의 Enemies 리스트에 적 2마리 (기존 테스트와 같은 구성)
/// 기대 결과: PASS 123 / FAIL 0
///  (A 10 / B 9 / C 13 / D 11 / E 18 / F 3 / G 13 / H 11 / I 3 / J 7 / K 11 / L 4 / M 10)
///
/// 테스트 맵
///  mapA (구역 1): 0 전투 → [1 전투, 2 휴식] → 3 휴식 → 4 보스
///  mapB (구역 2): 10 엘리트 → 11 보스
///  mapC (기록 확인용 1구역): 0 전투 → 1 휴식 → 2 보스
/// </summary>
public class MapFlowTest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private int passCount = 0;
    private int failCount = 0;

    private CardData killer;     // 적 처치용 (0코스트 99)
    private CardData restCard;   // 휴식 강화 확인용 (6 → 9)
    private RunManager run;
    private RunStatsRecorder recorder;
    private string folder;
    private MapData mapA, mapB, mapC, badMap;
    private readonly List<Object> tempObjects = new List<Object>();

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        if (!FindReferences())
        {
            return;
        }

        passCount = 0;
        failCount = 0;
        tempObjects.Clear();
        Debug.Log("===== Phase 11-2 맵 진행 자동 테스트 시작 =====");

        folder = Path.Combine(Application.temporaryCachePath, "MapFlowTest_" + System.Guid.NewGuid().ToString("N"));
        killer = MakeCard("테스트처치", 99, 99);
        restCard = MakeCard("휴식타격", 6, 9);
        List<CardData> poolCards = new List<CardData>();
        poolCards.Add(MakeCard("보상카드1", 5, 8));
        poolCards.Add(MakeCard("보상카드2", 5, 8));
        poolCards.Add(MakeCard("보상카드3", 5, 8));

        MakeMaps();

        run = gameObject.AddComponent<RunManager>();
        run.startOnPlay = false;
        run.combat = combat;
        run.rewardPool = MakePool(poolCards);
        run.rewardSeed = 7;
        run.rewardCount = 3;

        try
        {
            TestNewRunAndSelection();   // A ~ E
            TestRestAfterBattleIgnored();   // F
            TestZonesAndClear();        // G, H
            TestDefeat();               // I
            TestRestartMidRun();        // J
            TestLinearCompat();         // K
            TestInvalidMap();           // L
            TestRecorder();             // M
        }
        finally
        {
            CleanUp();
        }

        Debug.Log("===== Phase 11-2 맵 진행 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
    }

    // ---------------------------------------------------------------
    // A ~ E: 새 런, 선택 제한, 전투 노드, 건너뛰기, 휴식 노드
    // ---------------------------------------------------------------

    private void TestNewRunAndSelection()
    {
        Combatant player = combat.player.combatant;
        List<CardInstance> deck = combat.cardManager.runDeck;

        // ===== A. 새 런 =====
        Debug.Log("--- A. 새 런 (맵 모드) ---");
        player.currentHp = 10;   // 새 런이 체력을 최대로 되돌리는지 보려고 일부러 깎아 둔다
        CardInstance oldFirst = deck.Count > 0 ? deck[0] : null;
        NewMapRun(0, mapA);
        CheckBool("A1 맵 모드", run.IsMapMode, true);
        CheckBool("A2 OnMap", run.runState == RunState.OnMap, true);
        Check("A3 currentBattle 0 (전투 시작 전)", run.currentBattle, 0);
        Check("A4 currentNodeId -1", run.currentNodeId, -1);
        Check("A5 currentZone 0", run.currentZone, 0);
        CheckText("A6 선택 가능 = 시작 노드만", Ids(), "0");
        Check("A7 플레이어 HP 최대", player.currentHp, player.maxHp);
        CheckBool("A8 런 덱 새로 만듦", combat.cardManager.runDeck.Count > 0 && combat.cardManager.runDeck[0] != oldFirst, true);
        Check("A9 방문 노드 없음", run.visitedNodeIds.Count, 0);
        CheckBool("A10 CurrentMap = 구역 1", run.CurrentMap == mapA, true);

        // ===== B. 선택 제한 =====
        Debug.Log("--- B. 선택 제한 ---");
        CheckBool("B1 시작 아닌 노드 거부", run.SelectNode(1), false);
        CheckBool("B2 없는 id 거부", run.SelectNode(99), false);
        CheckBool("B3 -1 선택 불가", run.CanSelectNode(-1), false);
        CheckBool("B4 거부 후 상태 그대로", run.runState == RunState.OnMap && run.currentNodeId == -1 && run.visitedNodeIds.Count == 0, true);
        CheckBool("B5 시작 노드 선택 성공", run.SelectNode(0), true);
        CheckText("B6 현재 노드 / 방문 목록", run.currentNodeId + "|" + Visited(), "0|0");
        CheckBool("B7 전투 중(OnMap 아님) 선택 거부", run.SelectNode(1), false);
        Check("B8 전투 중 선택 가능 목록 비어 있음", run.GetSelectableNodeIds().Count, 0);
        CheckBool("B9 진행 중인 노드 선택 불가", run.CanSelectNode(0), false);

        // ===== C. 전투 노드 → 보상 선택 → 맵 복귀 =====
        Debug.Log("--- C. 전투 노드 ---");
        CheckBool("C1 전투 노드 → InBattle", run.runState == RunState.InBattle, true);
        Check("C2 currentBattle 1", run.currentBattle, 1);
        Win();
        CheckBool("C3 승리 → BattleWon", run.runState == RunState.BattleWon, true);
        Check("C4 보상 후보 3장", run.currentRewardOffer.Count, 3);
        int deckCount = combat.cardManager.runDeck.Count;
        CheckBool("C5 보상 선택 성공", run.ChooseReward(0), true);
        CheckBool("C6 보상 뒤 맵으로 (OnMap)", run.runState == RunState.OnMap, true);
        Check("C7 덱 +1", combat.cardManager.runDeck.Count, deckCount + 1);
        CheckText("C8 선택 가능 = 노드 0의 nextIds", Ids(), "1,2");
        Check("C9 currentBattle 그대로 1", run.currentBattle, 1);
        Check("C10 currentNodeId 그대로 0", run.currentNodeId, 0);
        Check("C11 보상 후보 비움", run.currentRewardOffer.Count, 0);
        CheckBool("C12 지나온 노드 0 선택 불가", run.CanSelectNode(0), false);
        CheckBool("C13 지나온 노드 0 선택 거부", run.SelectNode(0), false);

        // ===== D. 건너뛰기 + 고르지 않은 분기 =====
        Debug.Log("--- D. 건너뛰기 / 분기 ---");
        CheckBool("D1 노드 1 선택 → InBattle", run.SelectNode(1) && run.runState == RunState.InBattle, true);
        Check("D2 currentBattle 2", run.currentBattle, 2);
        CheckText("D3 방문 목록", Visited(), "0,1");
        Win();
        deckCount = combat.cardManager.runDeck.Count;
        CheckBool("D4 승리 → BattleWon", run.runState == RunState.BattleWon, true);
        CheckBool("D5 건너뛰기 성공", run.SkipReward(), true);
        CheckBool("D6 건너뛰기 뒤 OnMap", run.runState == RunState.OnMap, true);
        Check("D7 덱 변화 없음", combat.cardManager.runDeck.Count, deckCount);
        CheckText("D8 선택 가능 = 노드 1의 nextIds", Ids(), "3");
        CheckBool("D9 고르지 않은 분기(휴식 2) 선택 불가", run.CanSelectNode(2), false);
        CheckBool("D10 고르지 않은 분기 선택 거부", run.SelectNode(2), false);
        CheckBool("D11 지나온 노드 1 선택 불가", run.CanSelectNode(1), false);

        // ===== E. 휴식 노드 (강화 / 회복) =====
        Debug.Log("--- E. 휴식 노드 ---");
        combat.cardManager.AddCardToRunDeck(restCard);
        CardInstance card = combat.cardManager.runDeck[combat.cardManager.runDeck.Count - 1];
        CheckBool("E1 휴식 노드 3 선택", run.SelectNode(3), true);
        CheckBool("E2 Resting", run.runState == RunState.Resting, true);
        Check("E3 휴식은 currentBattle 그대로 2", run.currentBattle, 2);
        CheckText("E4 방문 목록", Visited(), "0,1,3");
        CheckBool("E5 강화 가능", run.CanRestUpgrade(), true);
        CheckBool("E6 휴식 강화 성공", run.RestUpgrade(card), true);
        CheckBool("E7 카드 강화됨", card.isUpgraded, true);
        CheckBool("E8 강화 뒤 OnMap", run.runState == RunState.OnMap, true);
        Check("E9 currentBattle 그대로 2", run.currentBattle, 2);
        CheckText("E10 선택 가능 = 보스 4", Ids(), "4");
        CheckBool("E11 맵에서 StartNextBattle 거부", run.StartNextBattle(), false);

        // 회복: 새 런에서 0 → 2(휴식)
        NewMapRun(0, mapA);
        run.SelectNode(0);
        Win();
        run.SkipReward();
        player.currentHp = 10;
        int expected = Mathf.Min(player.maxHp * run.restHealPercent / 100, player.maxHp - 10);   // 기존 회복 계산과 같은 식
        CheckBool("E12 휴식 노드 2 선택 → Resting", run.SelectNode(2) && run.runState == RunState.Resting, true);
        Check("E13 currentBattle 그대로 1", run.currentBattle, 1);
        CheckBool("E14 휴식 회복 성공", run.RestHeal(), true);
        Check("E15 회복량 = 기존 계산", player.currentHp, 10 + expected);
        CheckBool("E16 회복 뒤 OnMap", run.runState == RunState.OnMap, true);
        CheckText("E17 선택 가능 = 노드 2의 nextIds", Ids(), "3");
        Check("E18 currentBattle 그대로 1", run.currentBattle, 1);
    }

    // ===== F. restAfterBattle이 있어도 맵 모드는 추가 휴식 없음 =====
    private void TestRestAfterBattleIgnored()
    {
        Debug.Log("--- F. restAfterBattle 무시 ---");
        NewMapRun(2, mapA);
        run.SelectNode(0);
        Win();
        run.SkipReward();
        run.SelectNode(1);
        Win();
        run.SkipReward();
        CheckBool("F1 전투 2 보상 뒤 OnMap (Resting 아님)", run.runState == RunState.OnMap, true);
        Check("F2 currentBattle 2", run.currentBattle, 2);
        CheckText("F3 선택 가능 = 노드 3", Ids(), "3");
    }

    // ===== G, H. 구역 전환과 최종 보스 =====
    private void TestZonesAndClear()
    {
        Debug.Log("--- G. 구역 진행 ---");
        NewMapRun(0, mapA, mapB);
        GoToZone1Boss();
        CheckBool("G1 구역 1은 최종 구역 아님", run.IsFinalZone, false);
        run.SelectNode(4);
        CheckBool("G2 보스 전투 3 시작", run.runState == RunState.InBattle && run.currentBattle == 3, true);
        Win();
        CheckBool("G3 구역 보스 승리 → BattleWon", run.runState == RunState.BattleWon, true);
        Check("G4 구역 보스 보상 후보 3장", run.currentRewardOffer.Count, 3);
        CheckBool("G5 보상 선택 성공", run.ChooseReward(0), true);
        CheckBool("G6 OnMap", run.runState == RunState.OnMap, true);
        Check("G7 currentZone 1", run.currentZone, 1);
        Check("G8 currentNodeId -1", run.currentNodeId, -1);
        Check("G9 방문 목록 비움", run.visitedNodeIds.Count, 0);
        CheckText("G10 선택 가능 = 구역 2 시작 노드만", Ids(), "10");
        CheckBool("G11 CurrentMap = 구역 2", run.CurrentMap == mapB, true);
        CheckBool("G12 구역 2는 최종 구역", run.IsFinalZone, true);
        CheckBool("G13 구역 2의 시작 아닌 노드 선택 불가", run.CanSelectNode(11), false);

        Debug.Log("--- H. 최종 보스 ---");
        CheckBool("H1 엘리트 10 선택 → InBattle", run.SelectNode(10) && run.runState == RunState.InBattle, true);
        Check("H2 currentBattle 4", run.currentBattle, 4);
        Win();
        CheckBool("H3 엘리트 승리 → BattleWon (보상 있음)", run.runState == RunState.BattleWon && run.currentRewardOffer.Count == 3, true);
        run.SkipReward();
        CheckText("H4 OnMap, 선택 가능 = 최종 보스", run.runState + "|" + Ids(), "OnMap|11");
        CheckBool("H5 최종 보스 선택 → 전투 5", run.SelectNode(11) && run.currentBattle == 5, true);
        Win();
        CheckBool("H6 최종 보스 승리 → Cleared", run.runState == RunState.Cleared, true);
        Check("H7 보상 후보 0", run.currentRewardOffer.Count, 0);
        CheckBool("H8 클리어 후 노드 11 선택 거부", run.SelectNode(11), false);
        CheckBool("H9 클리어 후 노드 10 선택 거부", run.SelectNode(10), false);
        Check("H10 선택 가능 목록 비어 있음", run.GetSelectableNodeIds().Count, 0);
        CheckBool("H11 보상·다음 진행 거부, 구역 그대로",
                  !run.ChooseReward(0) && !run.StartNextBattle() && run.currentZone == 1 && run.runState == RunState.Cleared, true);
    }

    // ===== I. 패배 =====
    private void TestDefeat()
    {
        Debug.Log("--- I. 패배 ---");
        NewMapRun(0, mapA);
        run.SelectNode(0);
        Lose();
        CheckBool("I1 패배 → Failed", run.runState == RunState.Failed, true);
        Check("I2 보상 후보 0", run.currentRewardOffer.Count, 0);
        CheckBool("I3 패배 후 노드 선택 불가", !run.SelectNode(1) && run.GetSelectableNodeIds().Count == 0, true);
    }

    // ===== J. 진행 중 새 런 =====
    private void TestRestartMidRun()
    {
        Debug.Log("--- J. 진행 중 새 런 ---");
        NewMapRun(0, mapA, mapB);
        GoToZone1Boss();
        run.SelectNode(4);
        Win();
        run.ChooseReward(0);
        run.SelectNode(10);   // 구역 2 전투 중
        run.StartNewRun();
        CheckBool("J1 OnMap", run.runState == RunState.OnMap, true);
        Check("J2 currentBattle 0", run.currentBattle, 0);
        Check("J3 currentNodeId -1", run.currentNodeId, -1);
        Check("J4 방문 목록 비움", run.visitedNodeIds.Count, 0);
        CheckText("J5 선택 가능 = 구역 1 시작 노드", Ids(), "0");
        CheckBool("J6 구역 1로 돌아감", run.currentZone == 0 && run.CurrentMap == mapA, true);
        Check("J7 보상 후보 0", run.currentRewardOffer.Count, 0);
    }

    // ===== K. 하위 호환 (직선 진행) =====
    private void TestLinearCompat()
    {
        Debug.Log("--- K. 하위 호환 ---");
        run.zones.Clear();
        run.forceLinearMode = false;
        run.restAfterBattle = 0;
        run.totalBattles = 3;
        run.StartNewRun();
        CheckBool("K1 zones 비어 있음 → 맵 모드 아님", run.IsMapMode, false);
        CheckBool("K2 새 런 직후 InBattle", run.runState == RunState.InBattle, true);
        Check("K3 currentBattle 1", run.currentBattle, 1);

        run.zones.Add(mapA);
        run.forceLinearMode = true;
        run.restAfterBattle = 1;
        run.StartNewRun();
        CheckBool("K4 forceLinearMode → 맵 모드 아님", run.IsMapMode, false);
        CheckBool("K5 직선 진행: InBattle, 전투 1", run.runState == RunState.InBattle && run.currentBattle == 1, true);
        Win();
        CheckBool("K6 승리 → BattleWon", run.runState == RunState.BattleWon, true);
        run.SkipReward();
        CheckBool("K7 restAfterBattle 1 → Resting", run.runState == RunState.Resting, true);
        run.RestHeal();
        CheckBool("K8 휴식 뒤 바로 전투 2", run.runState == RunState.InBattle && run.currentBattle == 2, true);
        Check("K9 currentNodeId 쓰지 않음 (-1)", run.currentNodeId, -1);
        Check("K10 선택 가능 목록 비어 있음", run.GetSelectableNodeIds().Count, 0);
        CheckBool("K11 직선 모드에서 노드 선택 거부", run.SelectNode(0), false);

        run.forceLinearMode = false;
        run.restAfterBattle = 0;
    }

    // ===== L. 잘못된 맵 → 런 시작 안 함 =====
    private void TestInvalidMap()
    {
        Debug.Log("--- L. 잘못된 맵 (빨간 [Run] 로그가 나오는 것이 정상) ---");
        run.zones.Clear();
        run.StartNewRun();   // 직선 진행으로 전투 1 상태를 만들어 둔다
        CardInstance first = combat.cardManager.runDeck[0];

        run.zones.Add(badMap);
        run.StartNewRun();
        CheckBool("L1 시작 노드 2개 → 상태 그대로 (InBattle, 전투 1)", run.runState == RunState.InBattle && run.currentBattle == 1, true);
        CheckBool("L2 런 덱 그대로 (StartRun 안 함)", combat.cardManager.runDeck[0] == first, true);

        run.zones.Clear();
        run.zones.Add(mapA);
        run.zones.Add(null);
        run.StartNewRun();
        CheckBool("L3 구역 null → 상태 그대로", run.runState == RunState.InBattle && run.currentBattle == 1, true);
        CheckBool("L4 런 덱 그대로", combat.cardManager.runDeck[0] == first, true);
        run.zones.Clear();
    }

    // ===== M. 기록기 호환 =====
    private void TestRecorder()
    {
        Debug.Log("--- M. 기록기 호환 ---");
        NewMapRun(0, mapC);
        recorder = gameObject.AddComponent<RunStatsRecorder>();
        recorder.outputFolderOverride = folder;
        recorder.combat = combat;
        recorder.runManager = run;
        recorder.OnEnable();   // Play 모드가 아니면 Unity가 부르지 않으므로 직접 부른다
        Observe();
        CheckBool("M1 맵 대기 중에는 기록 시작 안 함", recorder.IsRecording, false);
        run.SelectNode(0);
        Observe();
        CheckBool("M2 첫 전투에서 기록 시작", recorder.IsRecording, true);
        Win();
        run.ChooseReward(0);
        Observe();
        run.SelectNode(1);
        Observe();
        run.RestHeal();
        Observe();
        run.SelectNode(2);
        Observe();
        Win();
        CheckBool("M3 클리어 → 기록 끝", run.runState == RunState.Cleared && !recorder.IsRecording, true);
        string path = recorder.LastSavedPath;
        bool exists = !string.IsNullOrEmpty(path) && File.Exists(path);
        CheckBool("M4 CSV 파일 생성", exists, true);
        if (!exists)
        {
            for (int i = 0; i < 6; i++)
            {
                CheckBool("M" + (5 + i) + " (파일 없음)", false, true);
            }
            return;
        }

        List<string[]> summary = ReadRows(path, "RunSummary");
        CheckText("M5 RunSummary 결과/도달 전투", summary.Count > 0 ? summary[0][2] + "|" + summary[0][3] : "없음", "Cleared|2");
        List<string[]> battles = ReadRows(path, "Battle");
        Check("M6 Battle 2줄", battles.Count, 2);
        CheckText("M7 두 번째 전투 번호", battles.Count > 1 ? battles[1][2] : "없음", "2");
        CheckText("M8 전투 결과", battles.Count > 1 ? battles[0][15] + "|" + battles[1][15] : "없음", "Victory|Victory");
        List<string[]> choices = ReadRows(path, "Choice");
        Check("M9 Choice 2줄 (보상 + 휴식)", choices.Count, 2);
        CheckText("M10 휴식 기록", choices.Count > 1 ? choices[1][3] : "없음", "RestHeal");
    }

    // ---------------------------------------------------------------
    // 진행 도우미
    // ---------------------------------------------------------------

    // 맵 모드로 새 런을 시작한다
    private void NewMapRun(int restAfter, params MapData[] maps)
    {
        run.zones.Clear();
        run.zones.AddRange(maps);
        run.forceLinearMode = false;
        run.restAfterBattle = restAfter;
        run.StartNewRun();
    }

    // 구역 1에서 0 → 1 → 3(휴식) 까지 진행해 보스 4를 고를 수 있게 한다 (전투 2번)
    private void GoToZone1Boss()
    {
        run.SelectNode(0);
        Win();
        run.SkipReward();
        run.SelectNode(1);
        Win();
        run.SkipReward();
        run.SelectNode(3);
        run.RestHeal();
    }

    // 처치 카드로 이기고 결과를 확인한다
    private void Win()
    {
        for (int i = 0; i < 20 && combat.state == BattleState.PlayerTurn; i++)
        {
            AddToHand(killer);
            combat.SelectEnemy(combat.enemies.IndexOf(combat.livingEnemies[0]));
            combat.PlayCard(combat.cardManager.hand.Count - 1);
        }
        if (combat.state != BattleState.Victory)
        {
            Debug.LogWarning("[MapFlowTest] 전투 승리를 만들지 못했다. (" + combat.state + ")");
        }
        run.CheckBattleResult();
        Observe();
    }

    // 체력을 1로 두고 적이 공격할 때까지 턴을 넘긴다
    private void Lose()
    {
        for (int i = 0; i < 20 && combat.state == BattleState.PlayerTurn; i++)
        {
            combat.player.combatant.currentHp = 1;
            combat.EndPlayerTurn();
        }
        if (combat.state != BattleState.Defeat)
        {
            Debug.LogWarning("[MapFlowTest] 패배를 만들지 못했다. (" + combat.state + ")");
        }
        run.CheckBattleResult();
        Observe();
    }

    private void Observe()
    {
        if (recorder != null)
        {
            recorder.ObserveRunState();
        }
    }

    private void AddToHand(CardData data)
    {
        combat.cardManager.hand.Add(new CardInstance(data));
    }

    // 선택 가능 노드 id를 "1,2" 형태로
    private string Ids()
    {
        return string.Join(",", run.GetSelectableNodeIds());
    }

    // 방문 노드 id를 "0,1" 형태로
    private string Visited()
    {
        return string.Join(",", run.visitedNodeIds);
    }

    // ---------------------------------------------------------------
    // 임시 데이터 만들기
    // ---------------------------------------------------------------

    private void MakeMaps()
    {
        mapA = MakeMap("테스트 구역 1",
                       Node(0, MapNodeType.Battle, 0, 0, 1, 2),
                       Node(1, MapNodeType.Battle, 1, 0, 3),
                       Node(2, MapNodeType.Rest, 1, 1, 3),
                       Node(3, MapNodeType.Rest, 2, 0, 4),
                       Node(4, MapNodeType.Boss, 3, 0));
        mapB = MakeMap("테스트 구역 2",
                       Node(10, MapNodeType.Elite, 0, 0, 11),
                       Node(11, MapNodeType.Boss, 1, 0));
        mapC = MakeMap("기록 확인 구역",
                       Node(0, MapNodeType.Battle, 0, 0, 1),
                       Node(1, MapNodeType.Rest, 1, 0, 2),
                       Node(2, MapNodeType.Boss, 2, 0));
        // 잘못된 맵: 시작 노드가 2개 (0과 1 모두 연결받지 않음)
        badMap = MakeMap("잘못된 구역",
                         Node(0, MapNodeType.Battle, 0, 0, 2),
                         Node(1, MapNodeType.Battle, 0, 1, 2),
                         Node(2, MapNodeType.Boss, 1, 0));
    }

    private MapData MakeMap(string zoneName, params MapNode[] nodes)
    {
        MapData map = ScriptableObject.CreateInstance<MapData>();
        map.zoneName = zoneName;
        map.nodes = new List<MapNode>(nodes);
        tempObjects.Add(map);
        return map;
    }

    private static MapNode Node(int id, MapNodeType type, int layer, int lane, params int[] next)
    {
        MapNode node = new MapNode();
        node.id = id;
        node.type = type;
        node.layer = layer;
        node.lane = lane;
        node.nextIds = new List<int>(next);
        return node;
    }

    private CardData MakeCard(string cardName, int value, int upgradedValue)
    {
        CardData data = ScriptableObject.CreateInstance<CardData>();
        data.cardName = cardName;
        data.type = CardType.Attack;
        data.targetType = TargetType.SingleEnemy;
        data.cost = 0;
        data.value = value;
        data.upgradedValue = upgradedValue;
        data.rarity = CardRarity.Common;
        tempObjects.Add(data);
        return data;
    }

    private CardPool MakePool(List<CardData> cards)
    {
        CardPool pool = ScriptableObject.CreateInstance<CardPool>();
        pool.cards = new List<CardData>(cards);
        tempObjects.Add(pool);
        return pool;
    }

    // CSV에서 recordType 줄만 읽는다 (특수문자가 없는 파일 전용, RunStatsTest와 같은 방식)
    private static List<string[]> ReadRows(string path, string recordType)
    {
        List<string[]> rows = new List<string[]>();
        foreach (string line in File.ReadAllLines(path))
        {
            string[] cells = line.Split(',');
            if (cells[0] == recordType)
            {
                rows.Add(cells);
            }
        }
        return rows;
    }

    // ---------------------------------------------------------------
    // 정리 / 검사 도우미
    // ---------------------------------------------------------------

    private void CleanUp()
    {
        if (recorder != null)
        {
            recorder.outputFolderOverride = folder;   // 정리 중 저장이 생겨도 임시 폴더에만
            recorder.OnDisable();
            DestroyImmediate(recorder);
            recorder = null;
        }
        DestroyImmediate(run);
        run = null;
        combat.StartRun();      // 임시 카드가 덱·손패에 남지 않도록 새 런으로 되돌린다
        combat.StartBattle();
        foreach (Object obj in tempObjects)
        {
            if (obj != null)
            {
                DestroyImmediate(obj);
            }
        }
        tempObjects.Clear();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);   // 이 테스트가 만든 임시 폴더만 지운다
        }
    }

    private bool FindReferences()
    {
        if (combat == null) combat = GetComponent<CombatManager>();
        if (combat == null)
        {
            Debug.LogError("CombatManager를 찾을 수 없다. 같은 오브젝트에 붙이거나 인스펙터에 연결하자.");
            return false;
        }
        if (combat.player == null)
        {
            Debug.LogError("CombatManager의 Player 칸을 채우자.");
            return false;
        }
        if (combat.cardManager == null)
        {
            combat.cardManager = combat.player.cardManager;
        }
        if (combat.cardManager == null)
        {
            Debug.LogError("CardManager가 연결되지 않았다.");
            return false;
        }
        if (combat.enemies.Count < 2 || combat.enemies[0] == null || combat.enemies[1] == null)
        {
            Debug.LogError("이 테스트는 CombatManager의 Enemies 리스트에 적 2마리가 필요하다.");
            return false;
        }
        return true;
    }

    private void Check(string name, int actual, int expected)
    {
        CheckText(name, actual.ToString(), expected.ToString());
    }

    private void CheckBool(string name, bool actual, bool expected)
    {
        CheckText(name, actual.ToString(), expected.ToString());
    }

    private void CheckText(string name, string actual, string expected)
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
}
