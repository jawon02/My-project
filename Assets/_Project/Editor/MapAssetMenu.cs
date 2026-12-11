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

    private static void EnsureFolder(string path, string folderName)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(DataFolder, folderName);
        }
    }
}
