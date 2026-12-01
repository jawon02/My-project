using System.Collections.Generic;

/// <summary>
/// 화면에 보여 줄 전투 로그를 모아 두는 곳. (Phase 5-A)
///
/// - 전투 로직(CombatManager, PlayerController, EnemyController, Combatant)이 Add()로 한 줄씩 쌓는다.
/// - UI는 GetRecentText()로 읽기만 한다. 로직은 UI를 전혀 모른다.
/// - 기존 Debug.Log(콘솔 로그)는 그대로 두고, 화면용 짧은 문장만 여기에 따로 넣는다.
///
/// static(정적) 클래스라서 오브젝트에 붙이지 않고, 어디서든 BattleLog.Add("...")로 바로 쓸 수 있다.
/// (Combatant처럼 다른 오브젝트를 모르는 일반 클래스도 로그를 남길 수 있게 하기 위해서)
/// </summary>
public static class BattleLog
{
    /// <summary>최대 보관 줄 수. 넘치면 가장 오래된 줄부터 지운다. (화면에는 최근 5줄만 보여 준다)</summary>
    public const int MaxLines = 50;

    private static readonly List<string> lines = new List<string>();

    /// <summary>지금 보관 중인 줄 수</summary>
    public static int Count
    {
        get { return lines.Count; }
    }

    /// <summary>로그 한 줄을 추가한다. 빈 문장은 무시한다.</summary>
    public static void Add(string line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return;
        }
        lines.Add(line);

        // 너무 많이 쌓이면 오래된 줄부터 지운다.
        while (lines.Count > MaxLines)
        {
            lines.RemoveAt(0);
        }
    }

    /// <summary>로그를 모두 지운다. (전투 시작 시 CombatManager가 호출)</summary>
    public static void Clear()
    {
        lines.Clear();
    }

    /// <summary>
    /// 최근 count줄을 줄바꿈(\n)으로 이어서 돌려준다. 오래된 줄이 위, 최신 줄이 아래.
    /// 로그가 없으면 빈 문자열.
    /// </summary>
    public static string GetRecentText(int count)
    {
        if (count <= 0 || lines.Count == 0)
        {
            return "";
        }
        int start = lines.Count - count;
        if (start < 0)
        {
            start = 0;
        }

        string text = "";
        for (int i = start; i < lines.Count; i++)
        {
            text += (i > start ? "\n" : "") + lines[i];
        }
        return text;
    }
}
