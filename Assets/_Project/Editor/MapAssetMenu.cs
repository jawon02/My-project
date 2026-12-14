using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 11-1: 분기형 맵 에셋(MapData)을 만들고 검사하는 메뉴.
/// 메뉴: Tools > Math Roguelike > Create Map Assets
///
/// - 정식: Data/Maps/MainRun_Zone1.asset (어느 경로든 전투 3 + 휴식 1)
/// - 테스트: Data/Test/Test_MapZone1.asset, Test_MapZone2.asset (구역 보스 후 다음 구역 확인용)
/// - 이미 있는 에셋은 새로 만들지도, 값을 바꾸지도 않는다. (인스펙터에서 고친 값 보존)
///   처음 배치로 되돌리고 싶으면 에셋을 지우고 메뉴를 다시 실행한다.
/// - 만든 뒤(이미 있어도) 정식·테스트 목록을 MapData.ValidateZones로 검사해 콘솔에 결과를 출력한다.
/// </summary>
public static class MapAssetMenu
{
    private const string DataFolder = "Assets/_Project/Data";
    private const string MapFolder = DataFolder + "/Maps";
    private const string TestFolder = DataFolder + "/Test";

    [MenuItem("Tools/Math Roguelike/Create Map Assets")]
    public static void CreateMapAssets()
    {
        EnsureFolder(MapFolder, "Maps");
        EnsureFolder(TestFolder, "Test");

        // 정식 맵: 0 일반 → (1 일반 / 2 엘리트) → 3 휴식 → 4 보스
        MapData mainZone1 = GetOrCreateMap(MapFolder + "/MainRun_Zone1.asset", "제1구역",
            Node(0, MapNodeType.Battle, 0, 0, 1, 2),
            Node(1, MapNodeType.Battle, 1, 0, 3),
            Node(2, MapNodeType.Elite, 1, 1, 3),
            Node(3, MapNodeType.Rest, 2, 0, 4),
            Node(4, MapNodeType.Boss, 3, 0));

        // 테스트 1구역: 0 일반 → (1 휴식 / 2 일반) → 3 보스
        MapData testZone1 = GetOrCreateMap(TestFolder + "/Test_MapZone1.asset", "테스트 구역 1",
            Node(0, MapNodeType.Battle, 0, 0, 1, 2),
            Node(1, MapNodeType.Rest, 1, 0, 3),
            Node(2, MapNodeType.Battle, 1, 1, 3),
            Node(3, MapNodeType.Boss, 2, 0));

        // 테스트 2구역: 0 일반 → 1 보스
        MapData testZone2 = GetOrCreateMap(TestFolder + "/Test_MapZone2.asset", "테스트 구역 2",
            Node(0, MapNodeType.Battle, 0, 0, 1),
            Node(1, MapNodeType.Boss, 1, 0));

        LogValidation("정식 맵 [MainRun_Zone1]", new List<MapData> { mainZone1 });
        LogValidation("테스트 맵 [Test_MapZone1, Test_MapZone2]", new List<MapData> { testZone1, testZone2 });
    }

    // 이미 있으면 그대로 돌려주고, 없을 때만 새로 만든다 (BattleUISceneBuilder.GetOrCreateTestSlime과 같은 규칙)
    private static MapData GetOrCreateMap(string path, string zoneName, params MapNode[] nodes)
    {
        MapData existing = AssetDatabase.LoadAssetAtPath<MapData>(path);
        if (existing != null)
        {
            return existing;
        }

        MapData map = ScriptableObject.CreateInstance<MapData>();
        map.zoneName = zoneName;
        map.nodes = new List<MapNode>(nodes);
        AssetDatabase.CreateAsset(map, path);
        AssetDatabase.SaveAssets();
        Debug.Log("[MapAssetMenu] 맵 에셋 생성: " + path + " (노드 " + nodes.Length + "개)");
        return map;
    }

    // 노드 하나 만들기: id, 종류, layer(줄), lane(칸), 다음 노드 id들. 적 목록은 비워 둔다
    private static MapNode Node(int id, MapNodeType type, int layer, int lane, params int[] nextIds)
    {
        MapNode node = new MapNode();
        node.id = id;
        node.type = type;
        node.layer = layer;
        node.lane = lane;
        node.nextIds = new List<int>(nextIds);
        node.enemies = new List<EnemyData>();
        return node;
    }

    // 검사 결과 출력: 통과 = 일반 로그, 실패 = 오류 메시지마다 빨간 로그
    private static void LogValidation(string label, List<MapData> zones)
    {
        List<string> errors = new List<string>();
        if (MapData.ValidateZones(zones, errors))
        {
            Debug.Log("[MapAssetMenu] " + label + " 검사 통과");
            return;
        }
        Debug.LogError("[MapAssetMenu] " + label + " 검사 실패: 오류 " + errors.Count + "개");
        foreach (string error in errors)
        {
            Debug.LogError("[MapAssetMenu] " + error);
        }
    }

    // ---------------------------------------------------------------
    // Phase 13-C: MainRun_Zone1 노드별 적 조합 연결 (Docs/42 3장, Docs/44)
    // 노드의 enemies·enemyStartIndices 두 칸만 바꾼다. 맵 에셋을 지우거나 새로 만들지 않는다.
    // 테스트 맵(Test_MapZone1·2)은 건드리지 않는다.
    // ---------------------------------------------------------------

    private const string MainRunMapPath = MapFolder + "/MainRun_Zone1.asset";
    private const string EnemyFolder = DataFolder + "/Enemies";
    private const string ApplyMenuTitle = "Apply MainRun Encounters (Phase 13)";

    /// <summary>노드 하나에 넣을 적 조합 (적 에셋 파일 이름과 시작 위치, 왼쪽 칸부터)</summary>
    private class NodeEncounter
    {
        public int id;
        public MapNodeType type;      // 에셋의 노드 종류가 이것과 다르면 멈춘다 (노드 번호가 바뀐 경우 대비)
        public string[] enemyFiles;   // 비어 있으면 적 없음(휴식 노드)
        public int[] startIndices;

        public NodeEncounter(int id, MapNodeType type, string[] enemyFiles, int[] startIndices)
        {
            this.id = id;
            this.type = type;
            this.enemyFiles = enemyFiles;
            this.startIndices = startIndices;
        }
    }

    // 노드 id는 MainRun_Zone1.asset에서 확인한 값: 0 시작 → (1 일반 위쪽 / 2 엘리트 아래쪽) → 3 휴식 → 4 보스
    private static readonly NodeEncounter[] MainRunEncounters =
    {
        new NodeEncounter(0, MapNodeType.Battle, new[] { "Slime", "Slime" }, new[] { 0, 1 }),
        new NodeEncounter(1, MapNodeType.Battle, new[] { "Slime", "RageMushroom" }, new[] { 0, 0 }),
        new NodeEncounter(2, MapNodeType.Elite, new[] { "ShellBeetle", "Shaman" }, new[] { 0, 0 }),
        new NodeEncounter(3, MapNodeType.Rest, new string[0], new int[0]),
        new NodeEncounter(4, MapNodeType.Boss, new[] { "ShellBeetle", "RageMushroom" }, new[] { 0, 0 }),
    };

    [MenuItem("Tools/Math Roguelike/" + ApplyMenuTitle)]
    public static void ApplyMainRunEncounters()
    {
        // 1) 맵과 적 에셋 읽기. 하나라도 없으면 아무것도 바꾸지 않고 멈춘다
        MapData map = AssetDatabase.LoadAssetAtPath<MapData>(MainRunMapPath);
        if (map == null)
        {
            Debug.LogError("[MapAssetMenu] 맵 에셋이 없다: " + MainRunMapPath);
            return;
        }

        int count = MainRunEncounters.Length;
        MapNode[] nodes = new MapNode[count];
        List<EnemyData>[] newEnemies = new List<EnemyData>[count];
        List<int>[] newStarts = new List<int>[count];
        for (int i = 0; i < count; i++)
        {
            NodeEncounter plan = MainRunEncounters[i];
            nodes[i] = map.GetNode(plan.id);
            if (nodes[i] == null || nodes[i].type != plan.type)
            {
                Debug.LogError("[MapAssetMenu] 노드 " + plan.id + "이(가) 없거나 종류가 " + plan.type
                               + "가 아니다. 맵 배치가 바뀐 것 같아 멈춘다. (변경 없음)");
                return;
            }
            newEnemies[i] = new List<EnemyData>();
            foreach (string file in plan.enemyFiles)
            {
                EnemyData enemy = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyFolder + "/" + file + ".asset");
                if (enemy == null)
                {
                    Debug.LogError("[MapAssetMenu] 적 에셋이 없다: " + EnemyFolder + "/" + file + ".asset (변경 없음)");
                    return;
                }
                newEnemies[i].Add(enemy);
            }
            newStarts[i] = new List<int>(plan.startIndices);
        }

        // 2) 노드별 "지금 값 → 바뀔 값"을 보여 주고 확인을 받는다
        System.Text.StringBuilder message = new System.Text.StringBuilder();
        message.Append("대상 맵: ").Append(MainRunMapPath).Append("\n(enemies·enemyStartIndices 두 칸만 바꿉니다)\n\n");
        bool anyChange = false;
        bool[] changed = new bool[count];
        for (int i = 0; i < count; i++)
        {
            changed[i] = !SameEncounter(nodes[i], newEnemies[i], newStarts[i]);
            anyChange = anyChange || changed[i];
            message.Append("노드 ").Append(nodes[i].id).Append(" (").Append(nodes[i].type).Append("): ")
                .Append(EncounterText(nodes[i].enemies, nodes[i].enemyStartIndices)).Append(" → ")
                .Append(EncounterText(newEnemies[i], newStarts[i])).Append(changed[i] ? "" : "  (같음)").Append('\n');
        }

        if (!anyChange)
        {
            Debug.Log("[MapAssetMenu] MainRun_Zone1 적 조합 변경 없음 (이미 같은 값)\n" + message);
            return;
        }
        if (!EditorUtility.DisplayDialog(ApplyMenuTitle, message.ToString(), "적용", "취소"))
        {
            Debug.Log("[MapAssetMenu] 사용자가 취소함. MainRun_Zone1은 바뀌지 않았다.");
            return;
        }

        // 3) 바꾸기 전에 다른 칸(id·type·layer·lane·nextIds)을 기록해 둔다
        string before = OtherFieldsText(map);
        List<EnemyData>[] oldEnemies = new List<EnemyData>[count];
        List<int>[] oldStarts = new List<int>[count];

        // 4) 다른 노드만 두 칸을 새 리스트로 바꾼다
        for (int i = 0; i < count; i++)
        {
            oldEnemies[i] = nodes[i].enemies;
            oldStarts[i] = nodes[i].enemyStartIndices;
            if (changed[i])
            {
                nodes[i].enemies = newEnemies[i];
                nodes[i].enemyStartIndices = newStarts[i];
            }
        }

        // 5) 맵 검사. 실패하면 메모리 값을 원래대로 되돌리고 저장하지 않는다
        List<string> errors = new List<string>();
        if (!MapData.ValidateZones(new List<MapData> { map }, errors))
        {
            for (int i = 0; i < count; i++)
            {
                nodes[i].enemies = oldEnemies[i];
                nodes[i].enemyStartIndices = oldStarts[i];
            }
            Debug.LogError("[MapAssetMenu] 바꾼 맵이 검사를 통과하지 못해 되돌렸다. (저장 안 함)");
            foreach (string error in errors)
            {
                Debug.LogError("[MapAssetMenu] " + error);
            }
            return;
        }

        // 6) 다른 칸이 그대로인지 비교
        string after = OtherFieldsText(map);
        if (before == after)
        {
            Debug.Log("[MapAssetMenu] 다른 칸(id·type·layer·lane·nextIds·zoneName) 변경 없음 확인\n" + after);
        }
        else
        {
            Debug.LogError("[MapAssetMenu] 다른 칸이 바뀌었다!\n전: " + before + "\n후: " + after);
        }

        // 7) 저장 (승인된 영구 변경)
        EditorUtility.SetDirty(map);
        AssetDatabase.SaveAssets();
        for (int i = 0; i < count; i++)
        {
            Debug.Log("[MapAssetMenu] 노드 " + nodes[i].id + " (" + nodes[i].type + "): "
                      + (changed[i] ? EncounterText(nodes[i].enemies, nodes[i].enemyStartIndices) : "변경 없음"));
        }
        Debug.Log("[MapAssetMenu] MainRun_Zone1 적 조합 적용·저장 완료, 맵 검사 통과");
    }

    // 노드의 지금 값이 바뀔 값과 같은지 (적 목록 순서·시작 위치 모두)
    private static bool SameEncounter(MapNode node, List<EnemyData> enemies, List<int> starts)
    {
        List<EnemyData> nowEnemies = node.enemies ?? new List<EnemyData>();
        List<int> nowStarts = node.enemyStartIndices ?? new List<int>();
        if (nowEnemies.Count != enemies.Count || nowStarts.Count != starts.Count)
        {
            return false;
        }
        for (int i = 0; i < enemies.Count; i++)
        {
            if (nowEnemies[i] != enemies[i])
            {
                return false;
            }
        }
        for (int i = 0; i < starts.Count; i++)
        {
            if (nowStarts[i] != starts[i])
            {
                return false;
            }
        }
        return true;
    }

    // 예: "슬라임 + 분노버섯 (0/0)" / 비어 있으면 "(비어 있음)"
    private static string EncounterText(List<EnemyData> enemies, List<int> starts)
    {
        if (enemies == null || enemies.Count == 0)
        {
            return "(비어 있음)";
        }
        List<string> names = new List<string>();
        foreach (EnemyData enemy in enemies)
        {
            names.Add(enemy != null ? enemy.enemyName : "null");
        }
        List<string> startTexts = new List<string>();
        for (int i = 0; i < enemies.Count; i++)
        {
            startTexts.Add(starts != null && i < starts.Count ? starts[i].ToString() : "0");
        }
        return string.Join(" + ", names) + " (" + string.Join("/", startTexts) + ")";
    }

    // 적 조합 외의 칸을 한 줄 글로 (바꾸기 전후 비교용)
    private static string OtherFieldsText(MapData map)
    {
        System.Text.StringBuilder text = new System.Text.StringBuilder();
        text.Append("zoneName=").Append(map.zoneName).Append(" / 노드 ").Append(map.nodes.Count).Append("개");
        foreach (MapNode node in map.nodes)
        {
            text.Append(" / ").Append(node.id).Append('|').Append(node.type).Append('|').Append(node.layer).Append('|')
                .Append(node.lane).Append('|').Append(node.nextIds != null ? string.Join(",", node.nextIds) : "null");
        }
        return text.ToString();
    }

    private static void EnsureFolder(string path, string folderName)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(DataFolder, folderName);
        }
    }
}
