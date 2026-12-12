using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>맵 노드의 화면 상태 (Phase 11-3, Docs/27 Q3)</summary>
public enum MapNodeVisual
{
    Selectable,   // 지금 고를 수 있음: 원래 색 + 금색 테두리 + 클릭 가능
    Current,      // 플레이어가 서 있는(진행 중이거나 방금 끝낸) 노드: 청록 테두리, 클릭 불가
    Visited,      // 지나온 노드: 어둡게, 클릭 불가
    Locked        // 고를 수 없음(고르지 않은 분기·앞으로 갈 노드): 흐리게, 클릭 불가
}

/// <summary>
/// 맵 화면 (Phase 11-3). 맵 패널에 붙는다. BattleUI가 맵이 보일 때(OnMap) 매 프레임 Refresh()를 부른다.
///
/// - 노드·연결선은 실행 중에 이 스크립트가 만든다 (씬에는 저장되지 않는다).
///   구역이 바뀌거나 새 런이 되어 CurrentMap이 달라지면 지우고 다시 만든다.
/// - 상태(색·테두리·클릭 가능·선 강조)와 상단 진행 문구는 매 프레임 RunManager 값을 읽어서 바꾼다.
/// - 어떤 노드를 고를 수 있는지는 RunManager가 판단한다. 노드 클릭 → runManager.SelectNode(id) 만 부른다.
/// - 배치: 왼쪽 → 오른쪽 진행. layer = 가로 위치, lane = 세로 위치 (Docs/27 Q2).
///   노드 위치는 nodeArea 비율(앵커)이라 화면 비율(16:9·16:10·21:9)이 바뀌어도 영역 안에 놓인다.
/// </summary>
public class MapUI : MonoBehaviour
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public RunManager runManager;
    public UITheme theme;
    public RectTransform nodeArea;      // 노드·선을 놓을 영역
    public TMP_Text progressText;       // 맵 상단 "제1구역 · 전투 2"
    public Sprite circleSprite;         // 원형 노드 그림 (비어 있으면 사각형으로 대신)

    [Header("배치 수치")]
    public float nodeSize = 110f;       // 노드 지름
    public float bossScale = 1.3f;      // 보스 노드 크기 배율
    public float laneSpacing = 170f;    // 같은 layer 안 노드 사이 세로 간격 (픽셀)
    public float lineWidth = 4f;        // 연결선 두께
    public float travelLineWidth = 7f;  // 지나온 경로 선 두께
    public float ringWidth = 8f;        // 상태 테두리 두께
    public float labelFontSize = 28f;   // 노드 글자 크기

    [Header("상태 표시")]
    [Range(0f, 1f)] public float visitedDarken = 0.55f;   // 지나온 노드: 배경색 쪽으로 섞는 비율
    [Range(0f, 1f)] public float lockedAlpha = 0.35f;     // 선택 불가 노드 투명도

    // 실행 중에 만든 노드 하나의 부품
    private class NodeView
    {
        public MapNode node;
        public RectTransform rect;
        public Button button;
        public Image ring;
        public Image fill;
        public TMP_Text label;
    }

    // 실행 중에 만든 연결선 하나
    private class LineView
    {
        public int fromId;
        public int toId;
        public RectTransform rect;
        public Image image;
        public bool travelled;
    }

    private readonly List<NodeView> nodeViews = new List<NodeView>();
    private readonly List<LineView> lineViews = new List<LineView>();
    private RectTransform linesParent;
    private RectTransform nodesParent;
    private MapData builtMap;                         // 마지막으로 만든 맵 (달라지면 다시 만든다)
    private Vector2 lastAreaSize = new Vector2(-1f, -1f);   // 마지막으로 배치할 때의 영역 크기

    // ---------------------------------------------------------------
    // 테스트용 조회
    // ---------------------------------------------------------------

    public int NodeCount => nodeViews.Count;
    public int LineCount => lineViews.Count;
    public RectTransform NodesParent => nodesParent;

    /// <summary>지나온 경로로 강조된 선 수</summary>
    public int TravelledLineCount
    {
        get
        {
            int count = 0;
            foreach (LineView line in lineViews)
            {
                if (line.travelled)
                {
                    count++;
                }
            }
            return count;
        }
    }

    public Button GetNodeButton(int id) { NodeView v = FindView(id); return v != null ? v.button : null; }
    public Image GetNodeFill(int id) { NodeView v = FindView(id); return v != null ? v.fill : null; }
    public Image GetNodeRing(int id) { NodeView v = FindView(id); return v != null ? v.ring : null; }

    private NodeView FindView(int id)
    {
        foreach (NodeView view in nodeViews)
        {
            if (view.node.id == id)
            {
                return view;
            }
        }
        return null;
    }

    // ---------------------------------------------------------------
    // 매 프레임 갱신
    // ---------------------------------------------------------------

    /// <summary>맵 화면을 RunManager 상태에 맞춘다. (BattleUI가 맵이 보일 때 매 프레임 부른다)</summary>
    public void Refresh()
    {
        MapData map = runManager != null ? runManager.CurrentMap : null;

        // 1) 맵이 바뀌었으면(구역 전환·새 런) 노드·선을 다시 만든다
        if (map != builtMap || linesParent == null || nodesParent == null)
        {
            Rebuild(map);
        }

        // 2) 영역 크기가 바뀌었으면(화면 비율 변경) 좌표·선만 다시 계산한다
        if (nodeArea != null && nodeArea.rect.size != lastAreaSize)
        {
            Layout();
        }

        // 3) 상태 표시
        UITheme t = UITheme.Resolve(theme);
        foreach (NodeView view in nodeViews)
        {
            ApplyNodeVisual(view, GetVisual(runManager, view.node.id), t);
        }
        foreach (LineView line in lineViews)
        {
            line.travelled = IsTravelledEdge(runManager, line.fromId, line.toId);
            line.image.color = line.travelled ? t.text : t.border;
            line.rect.sizeDelta = new Vector2(line.rect.sizeDelta.x, line.travelled ? travelLineWidth : lineWidth);
        }

        BattleUI.SetText(progressText, GetProgressText(runManager));
    }

    // 상태 하나를 노드에 적용한다 (테두리는 Selectable·Current일 때만 보인다)
    private void ApplyNodeVisual(NodeView view, MapNodeVisual visual, UITheme t)
    {
        Color baseColor = GetTypeColor(view.node.type, t);
        Color fillColor = baseColor;
        Color labelColor = t.text;

        switch (visual)
        {
            case MapNodeVisual.Selectable:
                view.ring.enabled = true;
                view.ring.color = t.arcaneGold;
                break;
            case MapNodeVisual.Current:
                view.ring.enabled = true;
                view.ring.color = t.arcaneCyan;
                break;
            case MapNodeVisual.Visited:
                view.ring.enabled = false;
                fillColor = Color.Lerp(baseColor, t.background, visitedDarken);
                labelColor = Color.Lerp(t.text, t.background, visitedDarken);
                break;
            default:   // Locked
                view.ring.enabled = false;
                fillColor = UITheme.WithAlpha(baseColor, lockedAlpha);
                labelColor = UITheme.WithAlpha(t.text, lockedAlpha);
                break;
        }

        view.fill.color = fillColor;
        if (view.label.color != labelColor)
        {
            view.label.color = labelColor;
        }
        bool clickable = visual == MapNodeVisual.Selectable;
        if (view.button.interactable != clickable)
        {
            view.button.interactable = clickable;
        }
    }

    // ---------------------------------------------------------------
    // 만들기
    // ---------------------------------------------------------------

    // 예전 노드·선을 지우고 맵에 맞게 새로 만든다
    private void Rebuild(MapData map)
    {
        nodeViews.Clear();
        lineViews.Clear();
        builtMap = map;
        lastAreaSize = new Vector2(-1f, -1f);   // 새로 만들었으니 배치도 다시

        if (nodeArea == null)
        {
            return;
        }

        // 예전 자식 지우기 (부모에서 먼저 떼어 내서, Destroy가 다음 프레임에 지워도 겹치지 않게)
        for (int i = nodeArea.childCount - 1; i >= 0; i--)
        {
            GameObject child = nodeArea.GetChild(i).gameObject;
            child.transform.SetParent(null, false);
            if (Application.isPlaying)
            {
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }

        // 선 부모를 먼저 만들어야 노드보다 뒤에 그려진다
        linesParent = CreateRect(nodeArea, "Lines");
        Stretch(linesParent);
        nodesParent = CreateRect(nodeArea, "Nodes");
        Stretch(nodesParent);

        if (map == null || map.nodes == null)
        {
            return;
        }

        UITheme t = UITheme.Resolve(theme);
        foreach (MapNode node in map.nodes)
        {
            if (node != null)
            {
                nodeViews.Add(CreateNode(node, t));
            }
        }

        // 연결선: 실제로 있는 노드끼리만
        foreach (MapNode node in map.nodes)
        {
            if (node == null || node.nextIds == null)
            {
                continue;
            }
            foreach (int next in node.nextIds)
            {
                if (next != node.id && map.GetNode(next) != null)
                {
                    lineViews.Add(CreateLine(node.id, next));
                }
            }
        }
    }

    private NodeView CreateNode(MapNode node, UITheme t)
    {
        NodeView view = new NodeView();
        view.node = node;

        float size = node.type == MapNodeType.Boss ? nodeSize * bossScale : nodeSize;
        view.rect = CreateRect(nodesParent, "Node_" + node.id);
        view.rect.sizeDelta = new Vector2(size, size);

        // 상태 테두리: 노드 뒤의 조금 큰 원 (클릭은 받지 않는다)
        RectTransform ringRect = CreateRect(view.rect, "Ring");
        Stretch(ringRect);
        ringRect.offsetMin = new Vector2(-ringWidth, -ringWidth);
        ringRect.offsetMax = new Vector2(ringWidth, ringWidth);
        view.ring = ringRect.gameObject.AddComponent<Image>();
        view.ring.sprite = circleSprite;
        view.ring.raycastTarget = false;
        view.ring.enabled = false;

        // 노드 원: 클릭을 받는 유일한 그래픽
        RectTransform fillRect = CreateRect(view.rect, "Fill");
        Stretch(fillRect);
        view.fill = fillRect.gameObject.AddComponent<Image>();
        view.fill.sprite = circleSprite;
        view.fill.color = GetTypeColor(node.type, t);
        view.fill.raycastTarget = true;

        // 종류 글자
        RectTransform labelRect = CreateRect(view.rect, "Label");
        Stretch(labelRect);
        TextMeshProUGUI label = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = t.boldFont != null ? t.boldFont : t.bodyFont;
        label.text = GetTypeLabel(node.type);
        label.fontSize = labelFontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = t.text;
        label.raycastTarget = false;
        view.label = label;

        // 버튼: 색은 이 스크립트가 직접 바꾸므로 Unity 기본 색 변화(Transition)는 끈다
        view.button = view.rect.gameObject.AddComponent<Button>();
        view.button.targetGraphic = view.fill;
        view.button.transition = Selectable.Transition.None;
        Navigation nav = view.button.navigation;
        nav.mode = Navigation.Mode.None;   // 방향키·Tab으로 움직이지 않게 (다른 버튼과 같은 규칙)
        view.button.navigation = nav;
        int id = node.id;
        view.button.onClick.AddListener(() => OnNodeClicked(id));
        return view;
    }

    private LineView CreateLine(int fromId, int toId)
    {
        LineView line = new LineView();
        line.fromId = fromId;
        line.toId = toId;
        line.rect = CreateRect(linesParent, "Line_" + fromId + "_" + toId);
        line.rect.pivot = new Vector2(0f, 0.5f);   // 시작 노드 중심에서 오른쪽으로 뻗는다
        line.image = line.rect.gameObject.AddComponent<Image>();
        line.image.raycastTarget = false;
        return line;
    }

    // 노드 클릭 → 판단은 RunManager가 한다 (고를 수 없으면 아무 일도 없다)
    private void OnNodeClicked(int id)
    {
        if (runManager != null)
        {
            runManager.SelectNode(id);
        }
    }

    // 영역 크기에 맞춰 노드 앵커와 선 길이·각도를 계산한다
    private void Layout()
    {
        if (nodeArea == null)
        {
            return;
        }
        Vector2 areaSize = nodeArea.rect.size;
        lastAreaSize = areaSize;
        if (builtMap == null)
        {
            return;
        }

        foreach (NodeView view in nodeViews)
        {
            Vector2 anchor = GetNodeAnchor(builtMap, view.node, areaSize.y, laneSpacing);
            view.rect.anchorMin = anchor;
            view.rect.anchorMax = anchor;
            view.rect.anchoredPosition = Vector2.zero;
        }

        foreach (LineView line in lineViews)
        {
            Vector2 from = GetNodeAnchor(builtMap, builtMap.GetNode(line.fromId), areaSize.y, laneSpacing);
            Vector2 to = GetNodeAnchor(builtMap, builtMap.GetNode(line.toId), areaSize.y, laneSpacing);
            Vector2 delta = Vector2.Scale(to - from, areaSize);   // 비율 차이 → 픽셀 차이
            line.rect.anchorMin = from;
            line.rect.anchorMax = from;
            line.rect.anchoredPosition = Vector2.zero;
            line.rect.sizeDelta = new Vector2(delta.magnitude, lineWidth);
            line.rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }
    }

    // ---------------------------------------------------------------
    // 순수 계산 (테스트용으로 static)
    // ---------------------------------------------------------------

    /// <summary>
    /// 노드 하나의 화면 상태. 우선순위: 고를 수 있음 → 현재 노드 → 지나옴 → 선택 불가.
    /// (현재 노드도 방문 목록에 들어 있으므로 Visited보다 먼저 검사한다)
    /// </summary>
    public static MapNodeVisual GetVisual(RunManager run, int nodeId)
    {
        if (run == null)
        {
            return MapNodeVisual.Locked;
        }
        if (run.CanSelectNode(nodeId))
        {
            return MapNodeVisual.Selectable;
        }
        if (run.currentNodeId >= 0 && nodeId == run.currentNodeId)
        {
            return MapNodeVisual.Current;
        }
        if (run.IsNodeVisited(nodeId))
        {
            return MapNodeVisual.Visited;
        }
        return MapNodeVisual.Locked;
    }

    /// <summary>
    /// "제1구역 · 전투 2" (구역 이름 = MapData, 전투 수 = RunManager.currentBattle). 맵이 없으면 빈 글자.
    /// Phase 11-4 (Docs/28 Q1): 아직 첫 전투 전(currentBattle 0)이면 "제1구역 · 출발".
    /// </summary>
    public static string GetProgressText(RunManager run)
    {
        MapData map = run != null ? run.CurrentMap : null;
        if (map == null)
        {
            return "";
        }
        if (run.currentBattle == 0)
        {
            return map.zoneName + " · 출발";
        }
        return map.zoneName + " · 전투 " + run.currentBattle;
    }

    /// <summary>노드 종류 글자</summary>
    public static string GetTypeLabel(MapNodeType type)
    {
        switch (type)
        {
            case MapNodeType.Battle: return "전투";
            case MapNodeType.Elite: return "엘리트";
            case MapNodeType.Boss: return "보스";
            case MapNodeType.Rest: return "휴식";
            case MapNodeType.Shop: return "상점";
            case MapNodeType.Event: return "이벤트";
            default: return "";
        }
    }

    /// <summary>노드 종류 색 (UITheme 기존 색만): 전투 panel / 엘리트 typeBuff / 휴식 recovery / 보스 hp</summary>
    public static Color GetTypeColor(MapNodeType type, UITheme t)
    {
        t = UITheme.Resolve(t);
        switch (type)
        {
            case MapNodeType.Elite: return t.typeBuff;
            case MapNodeType.Rest: return t.recovery;
            case MapNodeType.Boss: return t.hp;
            default: return t.panel;
        }
    }

    /// <summary>지나온 경로의 선인지: 양 끝 노드를 모두 방문했으면 true</summary>
    public static bool IsTravelledEdge(RunManager run, int fromId, int toId)
    {
        return run != null && run.IsNodeVisited(fromId) && run.IsNodeVisited(toId);
    }

    /// <summary>
    /// 노드 위치 = nodeArea 안의 비율 좌표 (0~1).
    ///  x: 영역 폭을 (최대 layer + 1)칸으로 나눈 칸의 가운데
    ///  y: 같은 layer 안의 노드를 lane 순서로 정렬해, 가운데를 기준으로 laneSpacing(픽셀) 간격. lane이 작을수록 위.
    ///     픽셀 간격을 비율로 바꾸려고 영역 높이(areaHeight)를 받는다. 영역 밖으로 나가지 않게 0~1로 자른다.
    /// </summary>
    public static Vector2 GetNodeAnchor(MapData map, MapNode node, float areaHeight, float laneSpacing)
    {
        if (map == null || map.nodes == null || node == null)
        {
            return new Vector2(0.5f, 0.5f);
        }

        int maxLayer = 0;
        List<MapNode> sameLayer = new List<MapNode>();
        foreach (MapNode other in map.nodes)
        {
            if (other == null)
            {
                continue;
            }
            maxLayer = Mathf.Max(maxLayer, other.layer);
            if (other.layer == node.layer)
            {
                sameLayer.Add(other);
            }
        }
        // lane 순서로 정렬 (같은 lane이면 id 순서)
        sameLayer.Sort((a, b) => a.lane != b.lane ? a.lane.CompareTo(b.lane) : a.id.CompareTo(b.id));

        float x = (node.layer + 0.5f) / (maxLayer + 1);

        int index = sameLayer.IndexOf(node);
        float offset = index - (sameLayer.Count - 1) * 0.5f;   // 가운데 기준 몇 칸 떨어졌는지
        float y = 0.5f;
        if (areaHeight > 0f)
        {
            y = 0.5f - offset * laneSpacing / areaHeight;
        }
        return new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y));
    }

    // ---------------------------------------------------------------
    // 도우미
    // ---------------------------------------------------------------

    private static RectTransform CreateRect(Transform parent, string name)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
