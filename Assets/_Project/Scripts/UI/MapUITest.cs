using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 11-3 자동 테스트: 맵 화면(MapUI) 상태 표시·클릭 제한·구역 전환 재생성·진행 문구·배치.
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 방법: 카드·맵(MapData)·RunManager·MapUI(임시 오브젝트)를 임시로 만들고 Refresh()를 직접 부른 뒤, 끝나면 지운다.
///       승리는 임시 처치 카드(0코스트 99)를 손패에 넣고 PlayCard (MapFlowTest와 같은 방식). 씬·에셋은 바뀌지 않는다.
/// 전제: CombatManager의 Enemies 리스트에 적 2마리 (기존 테스트와 같은 구성)
/// 기대 결과: PASS 79 / FAIL 0
///  (A 13 / B 22 / C 6 / D 8 / E 11 / F 11 / G 8)
///
/// 테스트 맵
///  mapA (구역 1 "테스트 구역 1"): 0 전투(L0) → [1 전투(L1 lane0), 2 휴식(L1 lane1)] → 3 엘리트(L2) → 4 보스(L3)  (노드 5 · 선 5)
///  mapB (구역 2 "테스트 구역 2"): 10 전투 → 11 보스  (노드 2 · 선 1)
/// </summary>
public class MapUITest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private int passCount = 0;
    private int failCount = 0;

    private CardData killer;     // 적 처치용 (0코스트 99)
    private RunManager run;
    private MapUI mapUI;
    private GameObject uiRoot;   // 임시 MapUI 오브젝트 (끝나면 지운다)
    private MapData mapA, mapB;
    private readonly List<Object> tempObjects = new List<Object>();

    private const float AreaWidth = 1536f;    // 1920×1080 기준 nodeArea 크기 (x 0.06~0.86, y 0.14~0.84)
    private const float AreaHeight = 756f;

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
        Debug.Log("===== Phase 11-3 맵 화면 자동 테스트 시작 =====");

        killer = MakeCard("테스트처치", 99);
        MakeMaps();

        run = gameObject.AddComponent<RunManager>();
        run.startOnPlay = false;
        run.combat = combat;
        run.rewardPool = null;   // 보상 후보 0장 → 건너뛰기만 (맵 진행만 본다)

        MakeMapUI();

        try
        {
            TestNewRunAndBranch();   // A, B, C, D
            TestProgressText();      // E
            TestBattleUIText();      // F
            TestLayout();            // G
        }
        finally
        {
            CleanUp();
        }

        Debug.Log("===== Phase 11-3 맵 화면 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
    }

    // ---------------------------------------------------------------
    // A ~ D: 새 런, 분기 선택, 지나온 선, 구역 전환
    // ---------------------------------------------------------------

    private void TestNewRunAndBranch()
    {
        // ===== A. 새 런 =====
        Debug.Log("--- A. 새 런: 시작 노드만 선택 가능 ---");
        NewMapRun();
        mapUI.Refresh();
        CheckVisual("A1 노드 0 Selectable", 0, MapNodeVisual.Selectable);
        CheckVisual("A2 노드 1 Locked", 1, MapNodeVisual.Locked);
        CheckVisual("A3 노드 2 Locked", 2, MapNodeVisual.Locked);
        CheckVisual("A4 노드 3 Locked", 3, MapNodeVisual.Locked);
        CheckVisual("A5 노드 4 Locked", 4, MapNodeVisual.Locked);
        CheckBool("A6 노드 0 버튼 클릭 가능", Clickable(0), true);
        CheckBool("A7 나머지 버튼 모두 클릭 불가", Clickable(1) || Clickable(2) || Clickable(3) || Clickable(4), false);
        Check("A8 노드 수 5", mapUI.NodeCount, 5);
        Check("A9 선 수 5", mapUI.LineCount, 5);
        CheckBool("A10 Locked 노드 투명도 0.35", Mathf.Approximately(mapUI.GetNodeFill(1).color.a, 0.35f), true);
        CheckBool("A11 Selectable 테두리 보임 (금색)", RingShown(0) && SameColor(mapUI.GetNodeRing(0).color, UITheme.Resolve(null).arcaneGold), true);
        CheckBool("A12 Locked 테두리 숨김", RingShown(1), false);
        CheckBool("A13 맵 패널 표시 (OnMap)", BattleUI.IsMapVisible(run), true);

        // ===== B. 분기 선택 =====
        Debug.Log("--- B. 분기 선택 후 상태 ---");
        ClickNode(0);
        Win();
        run.SkipReward();
        mapUI.Refresh();
        CheckVisual("B1 노드 0 Current (방금 끝낸 노드)", 0, MapNodeVisual.Current);
        CheckVisual("B2 노드 1 Selectable", 1, MapNodeVisual.Selectable);
        CheckVisual("B3 노드 2 Selectable", 2, MapNodeVisual.Selectable);
        CheckVisual("B4 노드 3 Locked", 3, MapNodeVisual.Locked);
        CheckVisual("B5 노드 4 Locked", 4, MapNodeVisual.Locked);
        CheckBool("B6 현재 노드 0 클릭 불가", Clickable(0), false);
        CheckBool("B7 노드 1 클릭 가능", Clickable(1), true);
        CheckBool("B8 노드 2 클릭 가능", Clickable(2), true);
        CheckBool("B9 Current 테두리 보임 (청록)", RingShown(0) && SameColor(mapUI.GetNodeRing(0).color, UITheme.Resolve(null).arcaneCyan), true);

        ClickNode(1);
        Win();
        run.SkipReward();
        mapUI.Refresh();
        CheckVisual("B10 노드 1 Current", 1, MapNodeVisual.Current);
        CheckVisual("B11 노드 0 Visited", 0, MapNodeVisual.Visited);
        CheckVisual("B12 고르지 않은 분기 2 Locked", 2, MapNodeVisual.Locked);
        CheckBool("B13 노드 2 클릭 불가", Clickable(2), false);
        CheckVisual("B14 노드 3 Selectable (1의 다음)", 3, MapNodeVisual.Selectable);
        CheckBool("B15 노드 3 클릭 가능", Clickable(3), true);
        CheckBool("B16 지나온 노드 0 클릭 불가", Clickable(0), false);
        CheckBool("B17 Visited 테두리 숨김", RingShown(0), false);

        // 잠긴 노드 버튼을 눌러도 아무 일도 없다 (RunManager가 거절)
        ClickNode(2);
        CheckBool("B18 잠긴 노드 클릭 → 상태 그대로 (OnMap, 현재 1)", run.runState == RunState.OnMap && run.currentNodeId == 1, true);

        // 선택 가능 노드 버튼 → 전투 시작
        ClickNode(3);
        mapUI.Refresh();
        CheckBool("B19 노드 3 클릭 → InBattle, 현재 3", run.runState == RunState.InBattle && run.currentNodeId == 3, true);
        CheckBool("B20 전투 중에는 모든 버튼 클릭 불가", AnyClickable(), false);
        CheckBool("B21 맵 패널 숨김 (전투 중)", BattleUI.IsMapVisible(run), false);
        CheckVisual("B22 진행 중 노드 3 Current", 3, MapNodeVisual.Current);

        // ===== C. 지나온 선 =====
        Debug.Log("--- C. 지나온 경로 선만 강조 ---");
        CheckBool("C1 선 0→1 지나옴", MapUI.IsTravelledEdge(run, 0, 1), true);
        CheckBool("C2 선 1→3 지나옴", MapUI.IsTravelledEdge(run, 1, 3), true);
        CheckBool("C3 선 0→2 아님", MapUI.IsTravelledEdge(run, 0, 2), false);
        CheckBool("C4 선 2→3 아님", MapUI.IsTravelledEdge(run, 2, 3), false);
        CheckBool("C5 선 3→4 아님", MapUI.IsTravelledEdge(run, 3, 4), false);
        Check("C6 강조된 선 수 2", mapUI.TravelledLineCount, 2);

        // ===== D. 구역 전환 =====
        Debug.Log("--- D. 구역 전환 → 새 구역 기준으로 다시 만든다 ---");
        Win();
        run.SkipReward();
        ClickNode(4);
        Win();
        run.SkipReward();   // 구역 1 끝 노드 → 구역 2
        mapUI.Refresh();
        Check("D1 노드 수 2 (구역 2)", mapUI.NodeCount, 2);
        Check("D2 선 수 1 (구역 2)", mapUI.LineCount, 1);
        CheckVisual("D3 노드 10 Selectable", 10, MapNodeVisual.Selectable);
        CheckVisual("D4 노드 11 Locked", 11, MapNodeVisual.Locked);
        CheckBool("D5 옛 구역 노드 4 버튼 없음", mapUI.GetNodeButton(4) == null, true);
        Check("D6 노드 오브젝트 2개만 남음", mapUI.NodesParent.childCount, 2);

        NewMapRun();   // 새 런 → 구역 1로 돌아감
        mapUI.Refresh();
        Check("D7 새 런 → 노드 수 5", mapUI.NodeCount, 5);
        CheckVisual("D8 새 런 → 노드 0 Selectable", 0, MapNodeVisual.Selectable);
    }

    // ---------------------------------------------------------------
    // E: 맵 상단 진행 문구
    // ---------------------------------------------------------------

    private void TestProgressText()
    {
        Debug.Log("--- E. 진행 문구 (휴식은 전투 수에 넣지 않는다) ---");
        NewMapRun();
        mapUI.Refresh();
        // Phase 11-4: Docs/28 Q1 결정에 따라 기대값을 "· 전투 0" → "· 출발"로 바꿨다 (첫 전투 시작 후는 E2 "· 전투 1")
        CheckText("E1 시작 문구 (첫 노드 전 = 출발)", MapUI.GetProgressText(run), "테스트 구역 1 · 출발");
        CheckText("E1b 맵 상단 글자도 출발", mapUI.progressText.text, "테스트 구역 1 · 출발");

        ClickNode(0);
        CheckText("E2 전투 1 문구", MapUI.GetProgressText(run), "테스트 구역 1 · 전투 1");
        CheckText("E3 문구의 전투 수 = currentBattle", MapUI.GetProgressText(run), "테스트 구역 1 · 전투 " + run.currentBattle);
        Win();
        run.SkipReward();

        ClickNode(2);   // 휴식 노드
        CheckBool("E4 휴식 노드 → Resting", run.runState == RunState.Resting, true);
        Check("E5 휴식 중 currentBattle 1 그대로", run.currentBattle, 1);
        CheckBool("E6 맵 패널 숨김 (휴식 중)", BattleUI.IsMapVisible(run), false);

        run.RestHeal();
        mapUI.Refresh();
        Check("E7 휴식 후 currentBattle 1 그대로", run.currentBattle, 1);
        CheckText("E8 휴식 후 문구", MapUI.GetProgressText(run), "테스트 구역 1 · 전투 1");
        CheckText("E9 맵 상단 글자 = 문구", mapUI.progressText.text, "테스트 구역 1 · 전투 1");

        ClickNode(3);
        CheckText("E10 다음 전투 문구", MapUI.GetProgressText(run), "테스트 구역 1 · 전투 2");
    }

    // ---------------------------------------------------------------
    // F: 전투 화면 진행 문구 (BattleUI.GetRunProgressText)
    // ---------------------------------------------------------------

    private void TestBattleUIText()
    {
        Debug.Log("--- F. 전투 화면 진행 문구: 맵 모드 / 직선 모드 ---");
        CheckText("F1 RunManager 없음 → 빈 글자", BattleUI.GetRunProgressText(null), "");
        CheckBool("F2 RunManager 없음 → 맵 패널 숨김", BattleUI.IsMapVisible(null), false);

        NewMapRun();
        CheckText("F3 맵 OnMap = 맵 상단과 같은 문구", BattleUI.GetRunProgressText(run), MapUI.GetProgressText(run));
        ClickNode(0);
        CheckText("F4 맵 전투", BattleUI.GetRunProgressText(run), "테스트 구역 1 · 전투 1");
        Win();
        run.SkipReward();
        ClickNode(2);
        CheckText("F5 맵 휴식", BattleUI.GetRunProgressText(run), "테스트 구역 1 · 휴식 (전투 1 후)");
        run.RestHeal();

        // 직선 진행: 구역을 비운다 (기존 문구 그대로여야 한다)
        run.zones.Clear();
        run.totalBattles = 3;
        run.restAfterBattle = 2;
        run.runState = RunState.NotStarted;   // 새 RunManager와 같은 "시작 전" 상태
        run.currentBattle = 0;
        CheckText("F6 직선 시작 전 → 빈 글자", BattleUI.GetRunProgressText(run), "");
        run.StartNewRun();
        CheckText("F7 직선 전투 1", BattleUI.GetRunProgressText(run), "전투 1/3");
        Win();
        run.SkipReward();
        CheckText("F8 직선 전투 2", BattleUI.GetRunProgressText(run), "전투 2/3");
        Win();
        run.SkipReward();
        CheckText("F9 직선 휴식", BattleUI.GetRunProgressText(run), "휴식 (전투 2/3 후)");
        CheckText("F10 직선 → 맵 상단 문구 빈 글자", MapUI.GetProgressText(run), "");
        CheckBool("F11 직선 → 맵 패널 숨김", BattleUI.IsMapVisible(run), false);
        run.RestHeal();
    }

    // ---------------------------------------------------------------
    // G: 배치 (비율 좌표)
    // ---------------------------------------------------------------

    private void TestLayout()
    {
        Debug.Log("--- G. 배치: layer = 가로, lane = 세로 ---");
        float spacing = mapUI.laneSpacing;
        Vector2 p0 = MapUI.GetNodeAnchor(mapA, mapA.GetNode(0), AreaHeight, spacing);
        Vector2 p1 = MapUI.GetNodeAnchor(mapA, mapA.GetNode(1), AreaHeight, spacing);
        Vector2 p2 = MapUI.GetNodeAnchor(mapA, mapA.GetNode(2), AreaHeight, spacing);
        Vector2 p3 = MapUI.GetNodeAnchor(mapA, mapA.GetNode(3), AreaHeight, spacing);
        Vector2 p4 = MapUI.GetNodeAnchor(mapA, mapA.GetNode(4), AreaHeight, spacing);

        CheckBool("G1 같은 layer(1, 2) 같은 x", Mathf.Approximately(p1.x, p2.x), true);
        CheckBool("G2 layer가 클수록 x가 큼", p0.x < p1.x && p1.x < p3.x && p3.x < p4.x, true);
        CheckBool("G3 같은 layer 안에서 y가 다름", !Mathf.Approximately(p1.y, p2.y), true);
        CheckBool("G4 lane 0이 위", p1.y > p2.y, true);
        CheckBool("G5 혼자인 layer는 세로 가운데", Mathf.Approximately(p0.y, 0.5f), true);
        CheckBool("G6 첫 layer x = 0.125 (4칸의 첫 칸 가운데)", Mathf.Approximately(p0.x, 0.125f), true);
        CheckBool("G7 모든 좌표 0~1", InRange(p0) && InRange(p1) && InRange(p2) && InRange(p3) && InRange(p4), true);

        Vector2 small1 = MapUI.GetNodeAnchor(mapA, mapA.GetNode(1), 100f, spacing);
        Vector2 small2 = MapUI.GetNodeAnchor(mapA, mapA.GetNode(2), 100f, spacing);
        CheckBool("G8 영역이 작아도 0~1 안", InRange(small1) && InRange(small2), true);
    }

    // ---------------------------------------------------------------
    // 진행 도우미
    // ---------------------------------------------------------------

    private void NewMapRun()
    {
        run.zones.Clear();
        run.zones.Add(mapA);
        run.zones.Add(mapB);
        run.forceLinearMode = false;
        run.StartNewRun();
    }

    // 화면의 노드 버튼을 누른 것과 같다 (버튼이 없으면 아무것도 하지 않는다)
    private void ClickNode(int id)
    {
        Button button = mapUI.GetNodeButton(id);
        if (button == null)
        {
            Debug.LogWarning("[MapUITest] 노드 " + id + " 버튼이 없다.");
            return;
        }
        button.onClick.Invoke();
    }

    // 처치 카드로 이기고 결과를 확인한다 (MapFlowTest와 같은 방식)
    private void Win()
    {
        for (int i = 0; i < 20 && combat.state == BattleState.PlayerTurn; i++)
        {
            combat.cardManager.hand.Add(new CardInstance(killer));
            combat.SelectEnemy(combat.enemies.IndexOf(combat.livingEnemies[0]));
            combat.PlayCard(combat.cardManager.hand.Count - 1);
        }
        if (combat.state != BattleState.Victory)
        {
            Debug.LogWarning("[MapUITest] 전투 승리를 만들지 못했다. (" + combat.state + ")");
        }
        run.CheckBattleResult();
    }

    private bool Clickable(int id)
    {
        Button button = mapUI.GetNodeButton(id);
        return button != null && button.interactable;
    }

    private bool AnyClickable()
    {
        foreach (MapNode node in run.CurrentMap.nodes)
        {
            if (Clickable(node.id))
            {
                return true;
            }
        }
        return false;
    }

    private bool RingShown(int id)
    {
        Image ring = mapUI.GetNodeRing(id);
        return ring != null && ring.enabled;
    }

    private static bool SameColor(Color a, Color b)
    {
        return Mathf.Approximately(a.r, b.r) && Mathf.Approximately(a.g, b.g)
            && Mathf.Approximately(a.b, b.b) && Mathf.Approximately(a.a, b.a);
    }

    private static bool InRange(Vector2 p)
    {
        return p.x >= 0f && p.x <= 1f && p.y >= 0f && p.y <= 1f;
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
                       Node(3, MapNodeType.Elite, 2, 0, 4),
                       Node(4, MapNodeType.Boss, 3, 0));
        mapB = MakeMap("테스트 구역 2",
                       Node(10, MapNodeType.Battle, 0, 0, 11),
                       Node(11, MapNodeType.Boss, 1, 0));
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

    private CardData MakeCard(string cardName, int value)
    {
        CardData data = ScriptableObject.CreateInstance<CardData>();
        data.cardName = cardName;
        data.type = CardType.Attack;
        data.targetType = TargetType.SingleEnemy;
        data.cost = 0;
        data.value = value;
        data.upgradedValue = value;
        data.rarity = CardRarity.Common;
        tempObjects.Add(data);
        return data;
    }

    // 임시 맵 화면: 루트(진행 글자) + nodeArea (1920×1080 기준 크기). 테마는 비워 둔다 → 기본값 테마
    private void MakeMapUI()
    {
        uiRoot = new GameObject("MapUITest_Temp", typeof(RectTransform));
        RectTransform areaRect = new GameObject("NodeArea", typeof(RectTransform)).GetComponent<RectTransform>();
        areaRect.SetParent(uiRoot.transform, false);
        areaRect.sizeDelta = new Vector2(AreaWidth, AreaHeight);

        GameObject textObj = new GameObject("ProgressText", typeof(RectTransform));
        textObj.transform.SetParent(uiRoot.transform, false);
        TMP_Text text = textObj.AddComponent<TextMeshProUGUI>();

        mapUI = uiRoot.AddComponent<MapUI>();
        mapUI.runManager = run;
        mapUI.theme = null;
        mapUI.nodeArea = areaRect;
        mapUI.progressText = text;
        mapUI.circleSprite = null;   // 사각형으로 대신 (테스트는 모양을 보지 않는다)
    }

    // ---------------------------------------------------------------
    // 정리 / 검사 도우미
    // ---------------------------------------------------------------

    private void CleanUp()
    {
        if (uiRoot != null)
        {
            DestroyImmediate(uiRoot);
            uiRoot = null;
        }
        mapUI = null;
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

    private void CheckVisual(string name, int nodeId, MapNodeVisual expected)
    {
        CheckText(name, MapUI.GetVisual(run, nodeId).ToString(), expected.ToString());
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
