using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 맵 노드 종류. (Phase 11)
/// 주의: 새 종류는 반드시 맨 뒤에 추가한다. (에셋에는 순서 번호로 저장되므로 중간에 넣으면 기존 맵 데이터가 바뀐다)
/// Shop·Event는 값만 유지한다. 이번 버전 맵에는 넣지 않으며, 넣으면 ValidateZones가 오류로 알려 준다.
/// </summary>
public enum MapNodeType
{
    Battle,   // 일반 전투
    Elite,    // 엘리트 전투 (지금은 일반 전투와 같은 적·보상)
    Boss,     // 구역 보스 (최종 구역이면 최종 보스)
    Rest,     // 휴식
    Shop,     // 상점 (추후 구현)
    Event     // 이벤트 (추후 구현)
}

/// <summary>
/// 맵의 칸 하나. 화면에서는 layer(줄)·lane(칸) 위치에 원형 버튼으로 표시된다. (화면은 Phase 11-3)
/// [System.Serializable] 덕분에 MapData 인스펙터에서 리스트로 편집할 수 있다.
/// </summary>
[System.Serializable]
public class MapNode
{
    public int id;                                   // 구역 안에서 고유한 번호
    public MapNodeType type = MapNodeType.Battle;
    [Min(0)]
    public int layer;                                // 화면의 줄 번호 (0 = 시작 줄). 연결은 항상 더 큰 layer로만
    [Min(0)]
    public int lane;                                 // 같은 줄 안의 칸 번호 (화면 배치용)
    public List<int> nextIds = new List<int>();      // 다음에 갈 수 있는 노드 id (비어 있으면 구역의 끝 노드)

    // (Phase 13-A) 이 노드 전투의 적 구성 (왼쪽 칸부터, 최대 MapData.MaxEnemiesPerNode마리)
    // 비어 있으면 기본 구성(씬의 적)으로 싸운다. 맵 모드에서만 쓰인다. (직선 진행은 항상 기본 구성)
    public List<EnemyData> enemies = new List<EnemyData>();
    // 적마다 행동 패턴 시작 위치 (enemies와 같은 순서). 비어 있거나 모자라면 그 적은 0
    public List<int> enemyStartIndices = new List<int>();
}

/// <summary>
/// 분기형 맵의 구역 하나 (구역 하나 = 에셋 하나). (Phase 11-1)
///
/// 주의: 런 진행 상태(방문한 노드·선택 가능한 노드·현재 노드)는 여기에 저장하지 않는다.
///       Play 중에 ScriptableObject 값을 바꾸면 Play를 멈춰도 에셋에 그대로 남기 때문이다.
///       런 상태는 RunManager(Phase 11-2)가 따로 관리하고, 이 에셋은 읽기만 한다.
/// </summary>
[CreateAssetMenu(menuName = "Game/Map", fileName = "NewMap")]
public class MapData : ScriptableObject
{
    /// <summary>노드 하나의 최대 적 수 (Docs/42 "적 최대 수는 2마리" — 전투 화면의 적 칸 수)</summary>
    public const int MaxEnemiesPerNode = 2;

    [Header("기본 정보")]
    public string zoneName = "새 구역";

    [Header("노드 목록 (연결은 nextIds로)")]
    public List<MapNode> nodes = new List<MapNode>();

    // ---------------------------------------------------------------
    // 조회 함수
    // ---------------------------------------------------------------

    /// <summary>id로 노드를 찾는다. 없으면 null. (id가 중복이면 목록에서 먼저 나오는 노드)</summary>
    public MapNode GetNode(int id)
    {
        if (nodes == null)
        {
            return null;
        }
        foreach (MapNode node in nodes)
        {
            if (node != null && node.id == id)
            {
                return node;
            }
        }
        return null;
    }

    /// <summary>
    /// 시작 노드 = 다른 노드에게서 연결받지 않는 노드.
    /// 정확히 1개가 아니면 null. (자기 자신 연결과 없는 id로의 연결은 "연결받음"으로 치지 않는다)
    /// </summary>
    public MapNode GetStartNode()
    {
        List<MapNode> starts = FindStartNodes();
        return starts.Count == 1 ? starts[0] : null;
    }

    /// <summary>끝 노드 = 다음 연결(nextIds)이 없는 노드. 정확히 1개가 아니면 null.</summary>
    public MapNode GetEndNode()
    {
        List<MapNode> ends = FindEndNodes();
        return ends.Count == 1 ? ends[0] : null;
    }

    // 다른 노드에게서 연결받지 않는 노드 전부
    private List<MapNode> FindStartNodes()
    {
        List<MapNode> result = new List<MapNode>();
        if (nodes == null)
        {
            return result;
        }

        // 1) 다른 노드에게서 연결받는 id를 모두 모은다
        HashSet<int> ids = new HashSet<int>();
        foreach (MapNode node in nodes)
        {
            if (node != null)
            {
                ids.Add(node.id);
            }
        }
        HashSet<int> incoming = new HashSet<int>();
        foreach (MapNode node in nodes)
        {
            if (node == null || node.nextIds == null)
            {
                continue;
            }
            foreach (int next in node.nextIds)
            {
                if (next != node.id && ids.Contains(next))
                {
                    incoming.Add(next);
                }
            }
        }

        // 2) 연결받지 않는 노드가 시작 후보
        foreach (MapNode node in nodes)
        {
            if (node != null && !incoming.Contains(node.id))
            {
                result.Add(node);
            }
        }
        return result;
    }

    // 다음 연결이 없는 노드 전부
    private List<MapNode> FindEndNodes()
    {
        List<MapNode> result = new List<MapNode>();
        if (nodes == null)
        {
            return result;
        }
        foreach (MapNode node in nodes)
        {
            if (node != null && (node.nextIds == null || node.nextIds.Count == 0))
            {
                result.Add(node);
            }
        }
        return result;
    }

    // ---------------------------------------------------------------
    // 데이터 검사
    // ---------------------------------------------------------------

    /// <summary>
    /// 구역 목록(첫 구역 → 최종 구역 순서)을 검사한다.
    /// 첫 오류에서 멈추지 않고 문제를 전부 찾아 errors에 한글 메시지로 추가한다.
    /// 메시지 예: "[구역 1 '시작의 숲'] 노드 3: 없는 노드 7로 연결됨"
    /// 반환: 오류가 하나도 없으면 true
    /// </summary>
    public static bool ValidateZones(List<MapData> zones, List<string> errors)
    {
        if (errors == null)
        {
            errors = new List<string>();   // 메시지를 받을 곳이 없어도 검사는 한다
        }
        int countBefore = errors.Count;

        if (zones == null || zones.Count == 0)
        {
            errors.Add("구역 목록이 비어 있음 (구역이 하나도 없음)");
            return false;
        }

        for (int i = 0; i < zones.Count; i++)
        {
            int zoneNumber = i + 1;
            if (zones[i] == null)
            {
                errors.Add("[구역 " + zoneNumber + "] 구역 데이터가 없음(null)");
                continue;
            }
            string head = "[구역 " + zoneNumber + " '" + zones[i].zoneName + "'] ";
            bool isFirstZone = (i == 0);
            bool isLastZone = (i == zones.Count - 1);
            zones[i].ValidateZone(head, isFirstZone, isLastZone, errors);
        }

        return errors.Count == countBefore;
    }

    // 구역 하나를 검사한다. 메시지 앞에는 head("[구역 n '이름'] ")를 붙인다.
    private void ValidateZone(string head, bool isFirstZone, bool isLastZone, List<string> errors)
    {
        if (nodes == null || nodes.Count == 0)
        {
            errors.Add(head + "노드가 하나도 없음");
            return;
        }

        // 1) 비어 있는(null) 노드 항목은 알리고 건너뛴다
        List<MapNode> valid = new List<MapNode>();
        for (int k = 0; k < nodes.Count; k++)
        {
            if (nodes[k] == null)
            {
                errors.Add(head + (k + 1) + "번째 노드가 비어 있음(null)");
            }
            else
            {
                valid.Add(nodes[k]);
            }
        }
        if (valid.Count == 0)
        {
            return;
        }

        // 2) 중복 id (id → 처음 나온 노드)
        Dictionary<int, MapNode> byId = new Dictionary<int, MapNode>();
        foreach (MapNode node in valid)
        {
            if (byId.ContainsKey(node.id))
            {
                errors.Add(head + "노드 id " + node.id + "가 두 번 이상 쓰임 (id 중복)");
            }
            else
            {
                byId.Add(node.id, node);
            }
        }

        // 3) 이번 버전에서 지원하지 않는 노드 종류 (추가 검사)
        foreach (MapNode node in valid)
        {
            if (node.type == MapNodeType.Shop || node.type == MapNodeType.Event)
            {
                errors.Add(head + "노드 " + node.id + ": " + node.type + " 노드는 이번 버전에서 지원하지 않음");
            }
        }

        // 4) 같은 layer 안의 lane 겹침 — 화면에서 버튼이 겹친다 (추가 검사)
        Dictionary<string, MapNode> byPlace = new Dictionary<string, MapNode>();
        foreach (MapNode node in valid)
        {
            string place = node.layer + "," + node.lane;
            if (byPlace.ContainsKey(place))
            {
                errors.Add(head + "layer " + node.layer + ", lane " + node.lane + "에 노드가 겹침 (노드 "
                           + byPlace[place].id + ", " + node.id + ") — lane 중복");
            }
            else
            {
                byPlace.Add(place, node);
            }
        }

        // 4-1) (Phase 13-A) 노드 적 구성 (추가 검사). 적 목록이 비어 있는 노드(기본 구성)는 통과
        foreach (MapNode node in valid)
        {
            int enemyCount = (node.enemies != null) ? node.enemies.Count : 0;
            if (enemyCount > MaxEnemiesPerNode)
            {
                errors.Add(head + "노드 " + node.id + ": 적이 " + enemyCount + "마리 (최대 " + MaxEnemiesPerNode + "마리)");
            }
            for (int k = 0; k < enemyCount; k++)
            {
                if (node.enemies[k] == null)
                {
                    errors.Add(head + "노드 " + node.id + ": 적 목록 " + (k + 1) + "번째가 비어 있음(null)");
                }
            }
            int startCount = (node.enemyStartIndices != null) ? node.enemyStartIndices.Count : 0;
            if (startCount > enemyCount)
            {
                errors.Add(head + "노드 " + node.id + ": 시작 위치 수(" + startCount + ")가 적 수(" + enemyCount + ")보다 많음");
            }
        }

        // 5) 연결 하나하나 검사: 자기 자신 / 없는 노드 / layer 역행(추가 검사)
        foreach (MapNode node in valid)
        {
            if (node.nextIds == null)
            {
                continue;
            }
            foreach (int next in node.nextIds)
            {
                if (next == node.id)
                {
                    errors.Add(head + "노드 " + node.id + ": 자기 자신으로 연결됨");
                }
                else if (!byId.ContainsKey(next))
                {
                    errors.Add(head + "노드 " + node.id + ": 없는 노드 " + next + "로 연결됨");
                }
                else if (byId[next].layer <= node.layer)
                {
                    // 연결은 항상 아래 줄(더 큰 layer)로만 → 순환이 생기지 않고 화면 배치도 맞는다
                    errors.Add(head + "노드 " + node.id + ": 다음 노드 " + next + "의 layer가 더 크지 않음 ("
                               + node.layer + " → " + byId[next].layer + ")");
                }
            }
        }

        // 6) 시작 노드 (정확히 1개)
        List<MapNode> starts = FindStartNodes();
        if (starts.Count == 0)
        {
            errors.Add(head + "시작 노드가 없음 (모든 노드가 다른 노드에게서 연결받음 — 순환 연결 확인)");
        }
        else if (starts.Count > 1)
        {
            errors.Add(head + "시작 노드가 여러 개임 (노드 " + JoinIds(starts) + ")");
        }

        // 7) 도달할 수 없는 노드: 첫 번째 시작 후보에서 연결을 따라가 본다
        //    (layer 규칙상 끊긴 노드는 곧 두 번째 시작 후보가 되므로, 시작이 여러 개여도 어느 노드가 끊겼는지 알려 준다)
        if (starts.Count > 0)
        {
            HashSet<int> reached = new HashSet<int>();
            Queue<MapNode> queue = new Queue<MapNode>();
            reached.Add(starts[0].id);
            queue.Enqueue(starts[0]);
            while (queue.Count > 0)
            {
                MapNode current = queue.Dequeue();
                if (current.nextIds == null)
                {
                    continue;
                }
                foreach (int next in current.nextIds)
                {
                    if (byId.ContainsKey(next) && !reached.Contains(next))
                    {
                        reached.Add(next);
                        queue.Enqueue(byId[next]);
                    }
                }
            }
            foreach (MapNode node in valid)
            {
                if (!reached.Contains(node.id))
                {
                    errors.Add(head + "노드 " + node.id + ": 시작 노드 " + starts[0].id + "에서 도달할 수 없음");
                }
            }
        }

        // 8) 첫 구역은 일반 전투에서 시작한다 (추가 검사)
        if (isFirstZone && starts.Count == 1 && starts[0].type != MapNodeType.Battle)
        {
            errors.Add(head + "첫 구역의 시작 노드 " + starts[0].id + ": Battle이 아님 (현재 " + starts[0].type + ")");
        }

        // 9) 끝 노드 (정확히 1개, 전투 종류) — 구역 끝 = 승리 → 보상 → 다음 구역이므로 (추가 검사)
        List<MapNode> ends = FindEndNodes();
        if (ends.Count == 0)
        {
            errors.Add(head + "끝 노드가 없음 (모든 노드에 다음 연결이 있음)");
        }
        else if (ends.Count > 1)
        {
            errors.Add(head + "끝 노드가 여러 개임 (노드 " + JoinIds(ends) + ")");
        }
        else
        {
            MapNode end = ends[0];
            bool isCombat = end.type == MapNodeType.Battle || end.type == MapNodeType.Elite || end.type == MapNodeType.Boss;
            if (!isCombat)
            {
                errors.Add(head + "끝 노드 " + end.id + ": 전투 노드(Battle·Elite·Boss)가 아님 (현재 " + end.type + ")");
            }

            // 10) 최종 구역의 끝은 반드시 보스 (Docs/25 2-4)
            if (isLastZone && end.type != MapNodeType.Boss)
            {
                errors.Add(head + "최종 구역의 끝 노드 " + end.id + ": Boss가 아님 (현재 " + end.type + ")");
            }
        }
    }

    // "0, 3" 형태로 id를 이어 붙인다 (메시지용)
    private static string JoinIds(List<MapNode> list)
    {
        List<string> parts = new List<string>();
        foreach (MapNode node in list)
        {
            parts.Add(node.id.ToString());
        }
        return string.Join(", ", parts.ToArray());
    }
}
