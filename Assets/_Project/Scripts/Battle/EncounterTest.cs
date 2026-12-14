using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Phase 13-A 자동 테스트: 적 구성 교체(SetEncounter / ResetToDefaultEncounter) + 패턴 시작 위치.
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 방법: 씬의 적 2칸(슬라임 2마리)을 그대로 쓰고, 카드·카드 풀·맵·RunManager·RunStatsRecorder·빈 적 데이터는 임시로 만들고 끝나면 지운다.
///       끝나면 적 구성을 원래대로 되돌린다. CSV는 임시 폴더(temporaryCachePath)에만 저장하고 끝나면 폴더째 지운다.
///       I 구간은 일부러 적 3마리를 넣어서 노란 경고 1줄이 나오는 것이 정상이다. (빨간 로그는 나오지 않는다)
/// 전제: CombatManager의 Enemies 리스트에 슬라임 2마리 (패턴: 공격 7 → 방어 5 → 공격 10)
/// 기대 결과: PASS 58 / FAIL 0
///  (A 5 / B 6 / C 16 / D 7 / E 8 / F 4 / G 5 / H 5 / I 2)
/// </summary>
public class EncounterTest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private int passCount = 0;
    private int failCount = 0;

    private EnemyController enemyA;   // 1번 칸
    private EnemyController enemyB;   // 2번 칸
    private EnemyData originalA;      // 테스트 전 1번 칸 데이터 (슬라임)
    private EnemyData originalB;      // 테스트 전 2번 칸 데이터 (슬라임)
    private EnemyData slime;
    private EnemyData emptyEnemy;     // 행동 패턴이 빈 임시 적

    private CardData killer;          // 단일 처치용 (0코스트 99)
    private CardData allHit;          // 전체 공격 1
    private CardData randomHit;       // 무작위 공격 1
    private RunManager run;
    private RunStatsRecorder recorder;
    private string folder;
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
        Debug.Log("===== Phase 13-A 적 구성·시작 위치 자동 테스트 시작 =====");

        enemyA = combat.enemies[0];
        enemyB = combat.enemies[1];
        combat.ResetToDefaultEncounter();   // 혹시 남아 있는 교체 상태를 먼저 정리
        originalA = enemyA.data;
        originalB = enemyB.data;
        slime = originalA;

        folder = Path.Combine(Application.temporaryCachePath, "EncounterTest_" + System.Guid.NewGuid().ToString("N"));
        killer = MakeCard("테스트처치", 99, TargetType.SingleEnemy);
        allHit = MakeCard("테스트전체", 1, TargetType.AllEnemies);
        randomHit = MakeCard("테스트무작위", 1, TargetType.RandomEnemy);
        emptyEnemy = ScriptableObject.CreateInstance<EnemyData>();
        emptyEnemy.enemyName = "빈패턴";
        tempObjects.Add(emptyEnemy);

        List<CardData> poolCards = new List<CardData>();
        poolCards.Add(MakeCard("보상카드1", 5, TargetType.SingleEnemy));
        poolCards.Add(MakeCard("보상카드2", 5, TargetType.SingleEnemy));
        poolCards.Add(MakeCard("보상카드3", 5, TargetType.SingleEnemy));

        run = gameObject.AddComponent<RunManager>();
        run.startOnPlay = false;
        run.combat = combat;
        run.rewardPool = MakePool(poolCards);
        run.rewardSeed = 7;
        run.rewardCount = 3;

        try
        {
            TestStartIndex();     // A
            TestWrap();           // B
            TestTwoToOne();       // C
            TestRestore();        // D
            TestMapMode();        // E
            TestLinear();         // F
            TestRecorder();       // G
            TestValidate();       // H
            TestOverflow();       // I
        }
        finally
        {
            CleanUp();
        }

        Debug.Log("===== Phase 13-A 적 구성·시작 위치 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
    }

    // ===== A. 시작 위치 0/1 =====
    private void TestStartIndex()
    {
        Debug.Log("--- A. 시작 위치 ---");
        combat.StartRun();
        combat.SetEncounter(Enemies(slime, slime), Ints(0, 1));
        combat.StartBattle();
        Check("A1 적 2마리 참가", combat.livingEnemies.Count, 2);
        CheckText("A2 같은 적 데이터, 시작 위치 0/1 (인스턴스마다 독립)",
                  (enemyA.data == enemyB.data) + "|" + enemyA.patternStartIndex + "|" + enemyB.patternStartIndex, "True|0|1");
        CheckText("A3 첫 예고", Previews(), "공격 7|방어 5");
        combat.EndPlayerTurn();   // 적 턴 1번 → 다음 플레이어 턴
        CheckText("A4 한 턴 뒤 예고", Previews(), "방어 5|공격 10");
        CheckText("A5 한 턴 뒤 행동 번호", enemyA.turnIndex + "|" + enemyB.turnIndex, "1|2");
    }

    // ===== B. 시작 위치 순환 =====
    private void TestWrap()
    {
        Debug.Log("--- B. 시작 위치 순환 ---");
        Check("B1 길이 3, 시작 2 → 2", EnemyController.WrapStartIndex(2, 3), 2);
        Check("B2 길이 3, 시작 3 → 0", EnemyController.WrapStartIndex(3, 3), 0);
        Check("B3 길이 3, 시작 -1 → 2", EnemyController.WrapStartIndex(-1, 3), 2);
        Check("B4 길이 3, 시작 -4 → 2", EnemyController.WrapStartIndex(-4, 3), 2);
        Check("B5 빈 패턴 → 0", EnemyController.WrapStartIndex(5, 0), 0);
        combat.StartRun();
        combat.SetEncounter(Enemies(slime, slime), Ints(2, 3));
        combat.StartBattle();
        CheckText("B6 전투 시작 예고 (시작 2 / 3)", Previews(), "공격 10|공격 7");
    }

    // ===== C. 2마리 → 1마리 =====
    private void TestTwoToOne()
    {
        Debug.Log("--- C. 2마리 → 1마리 교체 ---");
        combat.StartRun();
        combat.SetEncounter(Enemies(slime), Ints(0));
        combat.StartBattle();
        Check("C1 살아 있는 적 1마리", combat.livingEnemies.Count, 1);
        CheckBool("C2 2번 칸 비활성", enemyB.gameObject.activeSelf, false);
        CheckBool("C3 2번 칸 데이터 없음(불참)", enemyB.data == null, true);
        Check("C4 기본 대상 = 1번 칸", combat.selectedEnemyIndex, 0);
        CheckBool("C5 2번 칸 선택 불가", combat.SelectEnemy(1), false);
        CheckText("C6 → 이동 불가", combat.SelectNextEnemy() + "|" + combat.selectedEnemyIndex, "False|0");
        CheckText("C7 ← 이동 불가", combat.SelectPreviousEnemy() + "|" + combat.selectedEnemyIndex, "False|0");
        combat.SelectNextEnemyLoop();
        Check("C8 Tab 순환해도 1번 칸", combat.selectedEnemyIndex, 0);

        int hpA = enemyA.combatant.currentHp;
        int hpB = enemyB.combatant.currentHp;
        PlayFromHand(allHit);
        CheckBool("C9 전체 공격: 1번 피해", enemyA.combatant.currentHp < hpA, true);
        Check("C10 전체 공격: 불참 칸 체력 그대로", enemyB.combatant.currentHp, hpB);
        hpA = enemyA.combatant.currentHp;
        for (int i = 0; i < 3; i++)
        {
            PlayFromHand(randomHit);
        }
        CheckBool("C11 무작위 공격 3번: 1번 피해", enemyA.combatant.currentHp < hpA, true);
        Check("C12 무작위 공격: 불참 칸 체력 그대로", enemyB.combatant.currentHp, hpB);
        CheckText("C13 아군 행동 대상 = 1번만",
                  (enemyA.allies != null ? enemyA.allies.Count : -1) + "|" + (enemyA.allies != null && enemyA.allies.Contains(enemyB)),
                  "1|False");

        int turnB = enemyB.turnIndex;
        int playerHp = combat.player.combatant.currentHp;
        combat.EndPlayerTurn();
        Check("C14 적 턴: 불참 칸 행동 없음 (행동 번호 그대로)", enemyB.turnIndex, turnB);
        Check("C15 적 턴: 플레이어 피해 7 (1번만 공격)", playerHp - combat.player.combatant.currentHp, 7);
        WinBattle();
        CheckText("C16 1마리 처치 → 승리", combat.state.ToString(), BattleState.Victory.ToString());
    }

    // ===== D. 기본 구성 복원 =====
    private void TestRestore()
    {
        Debug.Log("--- D. 기본 구성 복원 ---");
        combat.ResetToDefaultEncounter();
        combat.StartRun();
        combat.StartBattle();
        CheckBool("D1 원래 데이터 복원", enemyA.data == originalA && enemyB.data == originalB, true);
        CheckText("D2 시작 위치 0/0", enemyA.patternStartIndex + "|" + enemyB.patternStartIndex, "0|0");
        Check("D3 적 2마리 참가", combat.livingEnemies.Count, 2);
        CheckBool("D4 2번 칸 다시 활성", enemyB.gameObject.activeSelf, true);
        CheckText("D5 예고", Previews(), "공격 7|공격 7");

        // 교체한 적이 없으면 복원은 적 데이터를 건드리지 않는다 (다른 테스트가 데이터를 잠깐 바꿔 쓰는 경우)
        enemyB.data = emptyEnemy;
        combat.ResetToDefaultEncounter();
        CheckBool("D6 교체 없이 복원 → 데이터 그대로", enemyB.data == emptyEnemy, true);
        enemyB.data = originalB;

        // 두 번 연속 교체해도 "처음" 구성으로 돌아간다
        combat.SetEncounter(Enemies(emptyEnemy), Ints(1));
        combat.SetEncounter(Enemies(slime, slime), Ints(1, 2));
        combat.ResetToDefaultEncounter();
        CheckBool("D7 두 번 교체 뒤 복원 → 처음 구성", enemyA.data == originalA && enemyB.data == originalB, true);
        combat.StartRun();
        combat.StartBattle();
    }

    // ===== E. 맵 모드 노드 구성 =====
    private void TestMapMode()
    {
        Debug.Log("--- E. 맵 모드 ---");
        MapNode n0 = Node(0, MapNodeType.Battle, 0, 0, 1);
        n0.enemies = Enemies(slime);
        n0.enemyStartIndices = Ints(2);
        MapNode n1 = Node(1, MapNodeType.Battle, 1, 0, 2);   // 적 목록 없음 → 기본 구성
        MapNode n2 = Node(2, MapNodeType.Boss, 2, 0);
        n2.enemies = Enemies(slime, slime);
        n2.enemyStartIndices = Ints(0, 1);
        MapData map = MakeMap("구성 테스트 구역", n0, n1, n2);

        NewMapRun(map);
        bool selected = run.SelectNode(0);
        CheckText("E1 노드 0: 1마리 구성", selected + "|" + combat.livingEnemies.Count, "True|1");
        CheckText("E2 노드 0: 시작 위치 2 예고", enemyA.NextAction != null ? enemyA.NextAction.GetPreviewText() : "없음", "공격 10");
        CheckBool("E3 노드 0: 2번 칸 비활성", enemyB.gameObject.activeSelf, false);
        Win();
        run.SkipReward();

        run.SelectNode(1);
        Check("E4 노드 1(빈 목록): 기본 2마리", combat.livingEnemies.Count, 2);
        CheckBool("E5 노드 1: 원래 데이터", enemyA.data == originalA && enemyB.data == originalB, true);
        CheckText("E6 노드 1: 시작 위치 0/0", enemyA.patternStartIndex + "|" + enemyB.patternStartIndex, "0|0");
        Win();
        run.SkipReward();

        run.SelectNode(2);
        CheckText("E7 노드 2: 2마리, 시작 위치 0/1",
                  combat.livingEnemies.Count + "|" + enemyA.patternStartIndex + "|" + enemyB.patternStartIndex, "2|0|1");
        CheckText("E8 노드 2: 예고", Previews(), "공격 7|방어 5");
    }

    // ===== F. 직선 모드 =====
    private void TestLinear()
    {
        Debug.Log("--- F. 직선 모드 ---");
        MapNode n0 = Node(0, MapNodeType.Battle, 0, 0, 1);
        n0.enemies = Enemies(slime);
        n0.enemyStartIndices = Ints(2);
        MapData map = MakeMap("직선 확인 구역", n0, Node(1, MapNodeType.Boss, 1, 0));

        // forceLinearMode: 맵에 적 목록이 있어도 기본 구성
        combat.SetEncounter(Enemies(slime), Ints(2));   // 지난 런의 교체 상태가 남아 있다고 가정
        run.zones.Clear();
        run.zones.Add(map);
        run.forceLinearMode = true;
        run.StartNewRun();
        CheckBool("F1 forceLinearMode: 기본 2마리·원래 데이터",
                  combat.livingEnemies.Count == 2 && enemyA.data == originalA && enemyB.data == originalB, true);
        CheckText("F2 forceLinearMode: 시작 위치 0/0, 예고",
                  enemyA.patternStartIndex + "|" + enemyB.patternStartIndex + "|" + Previews(), "0|0|공격 7|공격 7");
        CheckText("F3 직선 모드: 노드 선택 불가, 구성 그대로", run.SelectNode(0) + "|" + combat.livingEnemies.Count, "False|2");

        // 구역 없음(기존 직선 진행)
        combat.SetEncounter(Enemies(slime), Ints(2));
        run.zones.Clear();
        run.forceLinearMode = false;
        run.StartNewRun();
        CheckBool("F4 구역 없음: 기본 2마리·원래 데이터",
                  combat.livingEnemies.Count == 2 && enemyA.data == originalA && enemyB.data == originalB, true);
    }

    // ===== G. 기록기 =====
    private void TestRecorder()
    {
        Debug.Log("--- G. 기록기 (1마리 전투) ---");
        MapNode n0 = Node(0, MapNodeType.Battle, 0, 0, 1);
        n0.enemies = Enemies(slime);
        MapData map = MakeMap("기록 확인 구역", n0, Node(1, MapNodeType.Boss, 1, 0));

        NewMapRun(map);
        recorder = gameObject.AddComponent<RunStatsRecorder>();
        recorder.outputFolderOverride = folder;
        recorder.combat = combat;
        recorder.runManager = run;
        recorder.OnEnable();   // Play 모드가 아니면 Unity가 부르지 않으므로 직접 부른다
        Observe();
        run.SelectNode(0);
        Observe();
        Win();
        run.SkipReward();
        Observe();
        run.SelectNode(1);
        Observe();
        Win();

        string path = recorder.LastSavedPath;
        bool exists = !string.IsNullOrEmpty(path) && File.Exists(path);
        CheckBool("G1 CSV 파일 생성", exists, true);
        if (!exists)
        {
            for (int i = 0; i < 4; i++)
            {
                CheckBool("G" + (2 + i) + " (파일 없음)", false, true);
            }
            return;
        }
        List<string[]> battles = ReadRows(path, "Battle");
        Check("G2 Battle 2줄", battles.Count, 2);
        CheckText("G3 첫 전투 EnemyCount", battles.Count > 0 ? battles[0][4] : "없음", "1");
        CheckText("G4 첫 전투 적 이름 1개", battles.Count > 0 ? battles[0][3] : "없음", "1번 " + slime.enemyName);
        CheckText("G5 둘째 전투(빈 노드) EnemyCount", battles.Count > 1 ? battles[1][4] : "없음", "2");
    }

    // ===== H. 맵 검사 (추가 검사) =====
    private void TestValidate()
    {
        Debug.Log("--- H. 맵 검사 ---");
        MapNode three = Node(0, MapNodeType.Battle, 0, 0, 1);
        three.enemies = Enemies(slime, slime, slime);
        CheckValidate("H1 적 3마리 → 오류", MakeMap("검사1", three, Node(1, MapNodeType.Boss, 1, 0)), false, "적이 3마리");

        MapNode hasNull = Node(0, MapNodeType.Battle, 0, 0, 1);
        hasNull.enemies = Enemies(slime, null);
        CheckValidate("H2 적 목록 빈 항목 → 오류", MakeMap("검사2", hasNull, Node(1, MapNodeType.Boss, 1, 0)), false, "적 목록 2번째");

        MapNode tooMany = Node(0, MapNodeType.Battle, 0, 0, 1);
        tooMany.enemies = Enemies(slime);
        tooMany.enemyStartIndices = Ints(0, 1);
        CheckValidate("H3 시작 위치 수 > 적 수 → 오류", MakeMap("검사3", tooMany, Node(1, MapNodeType.Boss, 1, 0)), false, "시작 위치 수(2)");

        MapNode good = Node(0, MapNodeType.Battle, 0, 0, 1);
        good.enemies = Enemies(slime, slime);
        good.enemyStartIndices = Ints(0, 1);
        CheckValidate("H4 2마리 + 시작 위치 2개 → 정상", MakeMap("검사4", good, Node(1, MapNodeType.Boss, 1, 0)), true, null);

        CheckValidate("H5 적 목록 없음(기존 맵) → 정상",
                      MakeMap("검사5", Node(0, MapNodeType.Battle, 0, 0, 1), Node(1, MapNodeType.Boss, 1, 0)), true, null);
    }

    // ===== I. 칸 수보다 많은 적 =====
    private void TestOverflow()
    {
        Debug.Log("--- I. 칸 수보다 많은 적 (노란 경고 1줄이 정상) ---");
        combat.SetEncounter(Enemies(slime, emptyEnemy, slime), Ints(0, 1, 2));
        CheckBool("I1 앞의 2마리만 적용", enemyA.data == slime && enemyB.data == emptyEnemy, true);
        CheckText("I2 시작 위치도 앞의 2개만", enemyA.patternStartIndex + "|" + enemyB.patternStartIndex, "0|1");
        combat.ResetToDefaultEncounter();
    }

    // ---------------------------------------------------------------
    // 진행 도우미
    // ---------------------------------------------------------------

    private void NewMapRun(MapData map)
    {
        run.zones.Clear();
        run.zones.Add(map);
        run.forceLinearMode = false;
        run.restAfterBattle = 0;
        run.StartNewRun();
    }

    // 처치 카드로 이기고 런 결과를 확인한다
    private void Win()
    {
        WinBattle();
        run.CheckBattleResult();
        Observe();
    }

    private void WinBattle()
    {
        for (int i = 0; i < 20 && combat.state == BattleState.PlayerTurn; i++)
        {
            combat.SelectEnemy(combat.enemies.IndexOf(combat.livingEnemies[0]));
            PlayFromHand(killer);
        }
        if (combat.state != BattleState.Victory)
        {
            Debug.LogWarning("[EncounterTest] 전투 승리를 만들지 못했다. (" + combat.state + ")");
        }
    }

    private void PlayFromHand(CardData data)
    {
        combat.cardManager.hand.Add(new CardInstance(data));
        combat.PlayCard(combat.cardManager.hand.Count - 1);
    }

    private void Observe()
    {
        if (recorder != null)
        {
            recorder.ObserveRunState();
        }
    }

    // 두 칸의 다음 행동 기본 문구 "공격 7|방어 5"
    private string Previews()
    {
        return PreviewOf(enemyA) + "|" + PreviewOf(enemyB);
    }

    private static string PreviewOf(EnemyController enemy)
    {
        EnemyActionData next = enemy.NextAction;
        return next != null ? next.GetPreviewText() : "없음";
    }

    private void CheckValidate(string name, MapData map, bool expectedOk, string errorPart)
    {
        List<string> errors = new List<string>();
        bool ok = MapData.ValidateZones(new List<MapData> { map }, errors);
        bool hasError = errorPart == null || errors.Exists(e => e.Contains(errorPart));
        CheckBool(name, ok == expectedOk && hasError, true);
        if (ok != expectedOk || !hasError)
        {
            Debug.Log("[EncounterTest] 맵 검사 결과: " + string.Join(" / ", errors));
        }
    }

    private static List<EnemyData> Enemies(params EnemyData[] datas)
    {
        return new List<EnemyData>(datas);
    }

    private static List<int> Ints(params int[] values)
    {
        return new List<int>(values);
    }

    // ---------------------------------------------------------------
    // 임시 데이터 만들기
    // ---------------------------------------------------------------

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

    private CardData MakeCard(string cardName, int value, TargetType target)
    {
        CardData data = ScriptableObject.CreateInstance<CardData>();
        data.cardName = cardName;
        data.type = CardType.Attack;
        data.targetType = target;
        data.cost = 0;
        data.value = value;
        data.upgradedValue = value;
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

    // CSV에서 recordType 줄만 읽는다 (특수문자가 없는 파일 전용, MapFlowTest와 같은 방식)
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
        if (run != null)
        {
            DestroyImmediate(run);
            run = null;
        }
        // 적 구성을 원래대로 (교체 상태 해제 + 혹시 몰라 데이터도 직접 되돌림)
        combat.ResetToDefaultEncounter();
        if (enemyA != null) enemyA.data = originalA;
        if (enemyB != null) enemyB.data = originalB;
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
        Debug.Log("[테스트] 적 구성 복원: 1번 " + (enemyA.data != null ? enemyA.data.enemyName : "없음")
                  + ", 2번 " + (enemyB.data != null ? enemyB.data.enemyName : "없음"));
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
        if (combat.enemies.Count != 2 || combat.enemies[0] == null || combat.enemies[1] == null)
        {
            Debug.LogError("이 테스트는 CombatManager의 Enemies 리스트에 적 2마리(2칸)가 필요하다.");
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
