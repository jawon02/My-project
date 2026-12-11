using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 11-1 자동 테스트: 분기형 맵 데이터(MapData·MapNode)의 조회 함수와 데이터 검사(ValidateZones).
/// CombatManager 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test. (combat 연결은 필요 없다)
///
/// 방법: 맵 에셋을 읽지 않고 ScriptableObject.CreateInstance로 코드에서 맵을 만들고, 끝나면 지운다. (씬·에셋은 바뀌지 않는다)
///       일부러 잘못 만든 맵을 검사해도 ValidateZones는 로그를 남기지 않으므로, 빨간 로그는 FAIL일 때만 나온다.
/// 기대 결과: PASS 61 / FAIL 0
///  (A 정상 맵 4 / B 조회 6 / C 항목별 실패 맵 38 / D 오류 여러 개 7 / E 최종 구역 규칙 6)
/// </summary>
public class MapDataTest : MonoBehaviour
{
    private int passCount = 0;
    private int failCount = 0;
    private readonly List<Object> tempObjects = new List<Object>();

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        passCount = 0;
        failCount = 0;
        tempObjects.Clear();
        Debug.Log("===== Phase 11-1 맵 데이터 자동 테스트 시작 =====");

        try
        {
            TestValidMaps();
            TestLookup();
            TestEachError();
            TestManyErrors();
            TestLastZoneRule();
        }
        finally
        {
            // 중간에 예외가 나도 임시 맵이 남지 않게 지운다
            foreach (Object obj in tempObjects)
            {
                if (obj != null)
                {
                    DestroyImmediate(obj);
                }
            }
            tempObjects.Clear();
        }

        Debug.Log("===== Phase 11-1 맵 데이터 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
    }

    // ---------------------------------------------------------------
    // A. 정상 맵 (4)
    // ---------------------------------------------------------------
    private void TestValidMaps()
    {
        Debug.Log("--- A. 정상 맵 ---");

        List<string> errors = new List<string>();
        bool ok = MapData.ValidateZones(Zones(MakeMainRunZone1()), errors);
        CheckBool("A1 MainRun_Zone1 배치 검사 통과", ok, true);
        CheckErrorCount("A2 MainRun_Zone1 오류 수", errors, 0);

        errors = new List<string>();
        ok = MapData.ValidateZones(Zones(MakeTestZone1(), MakeTestZone2()), errors);
        CheckBool("A3 테스트 2구역 배치 검사 통과", ok, true);
        CheckErrorCount("A4 테스트 2구역 오류 수", errors, 0);
    }

    // ---------------------------------------------------------------
    // B. 조회 함수 (6)
    // ---------------------------------------------------------------
    private void TestLookup()
    {
        Debug.Log("--- B. 조회 함수 ---");

        MapData map = MakeMainRunZone1();
        MapNode node2 = map.GetNode(2);
        CheckText("B1 GetNode(2) 종류", node2 == null ? "null" : node2.type.ToString(), "Elite");
        CheckBool("B2 GetNode(99) 없음 → null", map.GetNode(99) == null, true);
        MapNode start = map.GetStartNode();
        Check("B3 GetStartNode id", start == null ? -1 : start.id, 0);
        MapNode end = map.GetEndNode();
        Check("B4 GetEndNode id", end == null ? -1 : end.id, 4);

        CheckBool("B5 시작 2개 맵 GetStartNode → null", MakeTwoStarts().GetStartNode() == null, true);
        CheckBool("B6 끝 2개 맵 GetEndNode → null", MakeTwoEnds().GetEndNode() == null, true);
    }

    // ---------------------------------------------------------------
    // C. 검사 항목별 실패 맵 (19개 × 2 = 38)
    // ---------------------------------------------------------------
    private void TestEachError()
    {
        Debug.Log("--- C. 항목별 실패 맵 ---");

        // [Docs/25 2-4 요구]
        ExpectError("C1 없는 노드로 연결", Zones(Make("C1",
            N(0, MapNodeType.Battle, 0, 0, 1, 7),
            N(1, MapNodeType.Boss, 1, 0))), "없는 노드 7");

        ExpectError("C2 자기 자신 연결", Zones(Make("C2",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Battle, 1, 0, 1, 2),
            N(2, MapNodeType.Boss, 2, 0))), "자기 자신");

        ExpectError("C3 중복 노드 id", Zones(Make("C3",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Battle, 1, 0, 2),
            N(1, MapNodeType.Elite, 1, 1, 2),
            N(2, MapNodeType.Boss, 2, 0))), "id 중복");

        ExpectError("C4 시작 노드 없음 (0↔1 순환)", Zones(Make("C4",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Boss, 1, 0, 0))), "시작 노드가 없음");

        ExpectError("C5 시작 노드 여러 개", Zones(MakeTwoStarts()), "시작 노드가 여러 개");

        ExpectError("C6 도달할 수 없는 노드", Zones(Make("C6",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Boss, 1, 0),
            N(2, MapNodeType.Battle, 0, 1, 1))), "노드 2: 시작 노드 0에서 도달할 수 없음");

        ExpectError("C7 최종 구역 끝이 Boss 아님", Zones(Make("C7",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Battle, 1, 0))), "Boss가 아님");

        // [추가 검사]
        ExpectError("C8 layer가 더 크지 않은 연결", Zones(Make("C8",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Battle, 2, 0, 2),
            N(2, MapNodeType.Battle, 1, 0, 3),
            N(3, MapNodeType.Boss, 3, 0))), "layer가 더 크지 않음");

        ExpectError("C9 끝 노드 없음", Zones(Make("C9",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Battle, 1, 0, 2),
            N(2, MapNodeType.Boss, 2, 0, 1))), "끝 노드가 없음");

        ExpectError("C10 끝 노드 여러 개", Zones(MakeTwoEnds()), "끝 노드가 여러 개");

        ExpectError("C11 끝 노드가 전투 아님 (1구역 끝 Rest)", Zones(Make("C11",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Rest, 1, 0)), MakeTestZone2()), "전투 노드(Battle·Elite·Boss)가 아님");

        ExpectError("C12 첫 구역 시작이 Battle 아님", Zones(Make("C12",
            N(0, MapNodeType.Elite, 0, 0, 1),
            N(1, MapNodeType.Boss, 1, 0))), "Battle이 아님");

        ExpectError("C13 Shop 노드", Zones(Make("C13",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Shop, 1, 0, 2),
            N(2, MapNodeType.Boss, 2, 0))), "Shop 노드는 이번 버전에서 지원하지 않음");

        ExpectError("C14 Event 노드", Zones(Make("C14",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Event, 1, 0, 2),
            N(2, MapNodeType.Boss, 2, 0))), "Event 노드는 이번 버전에서 지원하지 않음");

        ExpectError("C15 같은 layer lane 겹침", Zones(Make("C15",
            N(0, MapNodeType.Battle, 0, 0, 1, 2),
            N(1, MapNodeType.Battle, 1, 0, 3),
            N(2, MapNodeType.Battle, 1, 0, 3),
            N(3, MapNodeType.Boss, 2, 0))), "lane 중복");

        ExpectError("C16 구역 목록 null", null, "구역 목록이 비어 있음");
        ExpectError("C17 구역 목록 비어 있음", new List<MapData>(), "구역 목록이 비어 있음");
        ExpectError("C18 목록 안에 null 구역", Zones(MakeTestZone1(), null), "[구역 2] 구역 데이터가 없음");
        ExpectError("C19 노드 0개 구역", Zones(Make("C19")), "노드가 하나도 없음");
    }

    // ---------------------------------------------------------------
    // D. 오류가 여러 개인 맵: 첫 오류에서 멈추지 않고 전부 모이는지 (7)
    // ---------------------------------------------------------------
    private void TestManyErrors()
    {
        Debug.Log("--- D. 오류 여러 개 ---");

        // 없는 노드 9 연결 + Shop 노드 + 자기 자신 연결 + lane 겹침 (노드 1·2 모두 layer 1, lane 0)
        MapData map = Make("오류 구역",
            N(0, MapNodeType.Battle, 0, 0, 1, 2, 9),
            N(1, MapNodeType.Shop, 1, 0, 1, 3),
            N(2, MapNodeType.Battle, 1, 0, 3),
            N(3, MapNodeType.Boss, 2, 0));

        List<string> errors = new List<string>();
        bool ok = MapData.ValidateZones(Zones(map), errors);
        CheckBool("D1 검사 결과 실패", ok, false);
        CheckBool("D2 오류가 4개 이상 모임 (실제 " + errors.Count + "개)", errors.Count >= 4, true);
        CheckHas("D3 없는 노드 메시지", errors, "없는 노드 9");
        CheckHas("D4 Shop 메시지", errors, "지원하지 않음");
        CheckHas("D5 자기 자신 메시지", errors, "자기 자신");
        CheckHas("D6 lane 겹침 메시지", errors, "lane 중복");
        CheckBool("D7 메시지 머리 \"[구역 1 '오류 구역']\"",
                  errors.Count > 0 && errors[0].StartsWith("[구역 1 '오류 구역'] "), true);
    }

    // ---------------------------------------------------------------
    // E. 최종 구역 규칙: 보스 끝은 마지막 구역에만 요구 (6)
    // ---------------------------------------------------------------
    private void TestLastZoneRule()
    {
        Debug.Log("--- E. 최종 구역 규칙 ---");

        // 1구역 끝이 Battle이어도 마지막 구역이 아니면 통과
        List<string> errors = new List<string>();
        bool ok = MapData.ValidateZones(Zones(MakeBattleEndZone("E 1구역"), MakeTestZone2()), errors);
        CheckBool("E1 1구역 끝 Battle + 2구역 끝 Boss → 통과", ok, true);
        CheckErrorCount("E2 오류 수", errors, 0);

        // 마지막 구역(2구역) 끝이 Battle이면 실패, 오류는 2구역의 그 1개뿐
        errors = new List<string>();
        ok = MapData.ValidateZones(Zones(MakeBattleEndZone("E 1구역"), MakeBattleEndZone("E 2구역")), errors);
        CheckBool("E3 2구역(최종) 끝 Battle → 실패", ok, false);
        CheckErrorCount("E4 오류 수 (1구역은 문제없음)", errors, 1);
        CheckHas("E5 최종 구역 Boss 메시지", errors, "Boss가 아님");
        CheckHas("E6 메시지가 2구역을 가리킴", errors, "[구역 2 'E 2구역']");
    }

    // ---------------------------------------------------------------
    // 맵 만들기 도우미
    // ---------------------------------------------------------------

    // MainRun_Zone1과 같은 배치 (MapAssetMenu와 같음)
    private MapData MakeMainRunZone1()
    {
        return Make("제1구역",
            N(0, MapNodeType.Battle, 0, 0, 1, 2),
            N(1, MapNodeType.Battle, 1, 0, 3),
            N(2, MapNodeType.Elite, 1, 1, 3),
            N(3, MapNodeType.Rest, 2, 0, 4),
            N(4, MapNodeType.Boss, 3, 0));
    }

    private MapData MakeTestZone1()
    {
        return Make("테스트 구역 1",
            N(0, MapNodeType.Battle, 0, 0, 1, 2),
            N(1, MapNodeType.Rest, 1, 0, 3),
            N(2, MapNodeType.Battle, 1, 1, 3),
            N(3, MapNodeType.Boss, 2, 0));
    }

    private MapData MakeTestZone2()
    {
        return Make("테스트 구역 2",
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Boss, 1, 0));
    }

    // 시작 후보 2개 (노드 0, 1이 둘 다 연결받지 않음)
    private MapData MakeTwoStarts()
    {
        return Make("시작 2개",
            N(0, MapNodeType.Battle, 0, 0, 2),
            N(1, MapNodeType.Battle, 0, 1, 2),
            N(2, MapNodeType.Boss, 1, 0));
    }

    // 끝 노드 2개 (노드 1, 2가 둘 다 다음 연결 없음)
    private MapData MakeTwoEnds()
    {
        return Make("끝 2개",
            N(0, MapNodeType.Battle, 0, 0, 1, 2),
            N(1, MapNodeType.Battle, 1, 0),
            N(2, MapNodeType.Boss, 1, 1));
    }

    // 0 일반 → 1 일반(끝)
    private MapData MakeBattleEndZone(string zoneName)
    {
        return Make(zoneName,
            N(0, MapNodeType.Battle, 0, 0, 1),
            N(1, MapNodeType.Battle, 1, 0));
    }

    // 임시 맵 하나 (테스트 끝에 지운다)
    private MapData Make(string zoneName, params MapNode[] nodes)
    {
        MapData map = ScriptableObject.CreateInstance<MapData>();
        map.zoneName = zoneName;
        map.nodes = new List<MapNode>(nodes);
        tempObjects.Add(map);
        return map;
    }

    // 노드 하나: id, 종류, layer, lane, 다음 노드 id들
    private static MapNode N(int id, MapNodeType type, int layer, int lane, params int[] nextIds)
    {
        MapNode node = new MapNode();
        node.id = id;
        node.type = type;
        node.layer = layer;
        node.lane = lane;
        node.nextIds = new List<int>(nextIds);
        return node;
    }

    private static List<MapData> Zones(params MapData[] zones)
    {
        return new List<MapData>(zones);
    }

    // ---------------------------------------------------------------
    // 확인 도우미
    // ---------------------------------------------------------------

    // 검사가 실패(false)하고, errors에 원인 문구가 들어 있는지 (2개 확인)
    private void ExpectError(string name, List<MapData> zones, string expectedPart)
    {
        List<string> errors = new List<string>();
        bool ok = MapData.ValidateZones(zones, errors);
        CheckBool(name + " — 검사 실패", ok, false);
        CheckHas(name + " — 원인 메시지", errors, expectedPart);
    }

    // errors 중 하나라도 expectedPart를 포함하는지. 실패하면 실제 메시지를 전부 보여 준다
    private void CheckHas(string name, List<string> errors, string expectedPart)
    {
        bool found = false;
        foreach (string error in errors)
        {
            if (error.Contains(expectedPart))
            {
                found = true;
                break;
            }
        }
        if (found)
        {
            passCount++;
            Debug.Log("PASS  " + name + " (\"" + expectedPart + "\" 포함)");
        }
        else
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (\"" + expectedPart + "\" 없음. 실제 메시지: "
                           + (errors.Count == 0 ? "없음" : string.Join(" | ", errors.ToArray())) + ")");
        }
    }

    // 오류 수 확인. 다르면 실제 메시지를 함께 보여 준다
    private void CheckErrorCount(string name, List<string> errors, int expected)
    {
        Check(name, errors.Count, expected);
        if (errors.Count != expected)
        {
            Debug.LogError("      실제 메시지: " + (errors.Count == 0 ? "없음" : string.Join(" | ", errors.ToArray())));
        }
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
