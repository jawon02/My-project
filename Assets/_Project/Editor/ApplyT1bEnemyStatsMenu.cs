using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 13-D (Docs/53) T1b 정식 적용 메뉴: Tools > Math Roguelike > Apply T1b Enemy Stats (Phase 13-D)
///
/// 갑각벌레·분노버섯·주술사 정식 EnemyData 에셋에 T1b 수치를 저장한다. (한 번만 실행하는 메뉴)
///  - 값은 다시 적지 않고 AutoPlayMenu.EnemyVersionT1b(봇 측정·사람 플레이에 쓴 값)를 그대로 넣는다
///  - 최대 HP와 행동 "수치(value)"만 바꾼다. 행동 순서·종류·상태 효과·지속시간·이름·그림은 그대로
///  - 에셋을 지우거나 새로 만들지 않고 제자리에서 고친다 → GUID·.meta와 맵의 참조가 그대로 유지된다
///  - 적용 전 값이 13-B 원래 값(OriginalEnemyStats)이 아니면 아무것도 바꾸지 않고 멈춘다
///  - 이미 T1b면 아무것도 하지 않고 알린다 (여러 번 실행해도 안전)
///  - 이 3개 에셋만 저장한다 (SaveAssetIfDirty). 다른 바뀐 에셋(폰트 등)은 같이 저장하지 않는다
/// </summary>
public static class ApplyT1bEnemyStatsMenu
{
    private const string MenuName = "Apply T1b Enemy Stats (Phase 13-D)";
    private const string LogPrefix = "[T1b 적용] ";

    [MenuItem("Tools/Math Roguelike/" + MenuName)]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(MenuName, "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        // 플레이 테스트 메뉴가 진행 중이면 메모리 값이 임시 값일 수 있으므로 멈춘다
        if (SessionState.GetBool("PlaytestT1b.Active", false) || SessionState.GetBool("PlaytestA76.Active", false))
        {
            Debug.LogError(LogPrefix + "플레이 테스트 메뉴가 진행 중으로 표시돼 있다. 정리가 끝난 뒤 다시 실행한다. 바꾸지 않았다.");
            return;
        }

        AutoPlayMenu.EnemyStatSet[] t1b = AutoPlayMenu.EnemyVersionT1b.sets;
        AutoPlayMenu.EnemyStatSet[] originals = AutoPlayMenu.OriginalEnemyStats;

        // 1) 에셋 3개 읽기 + 적용 전 값 로그
        EnemyData[] enemies = new EnemyData[t1b.Length];
        bool allT1b = true;
        bool allOriginal = true;
        for (int i = 0; i < t1b.Length; i++)
        {
            enemies[i] = AssetDatabase.LoadAssetAtPath<EnemyData>(t1b[i].assetPath);
            if (enemies[i] == null)
            {
                Debug.LogError(LogPrefix + "적 에셋이 없다: " + t1b[i].assetPath + ". 바꾸지 않았다.");
                return;
            }
            Debug.Log(LogPrefix + "적용 전 " + t1b[i].label + ": HP " + enemies[i].maxHp + ", 수치 " + AutoPlayMenu.PatternText(enemies[i]));
            allT1b = allT1b && AutoPlayMenu.StatsEqual(enemies[i], t1b[i]);
            allOriginal = allOriginal && AutoPlayMenu.StatsEqual(enemies[i], originals[i]);
        }

        // 2) 이미 T1b면 아무것도 하지 않는다
        if (allT1b)
        {
            Debug.Log(LogPrefix + "적 3종이 이미 T1b 값이다. 변경 없음.");
            return;
        }
        // 3) 13-B 원래 값이 아니면 (알 수 없는 값) 멈춘다
        if (!allOriginal)
        {
            Debug.LogError(LogPrefix + "적 3종 중 13-B 원래 값(Docs/43)도 T1b도 아닌 값이 있다. 바꾸지 않고 멈춘다.");
            return;
        }

        // 4) 바뀌면 안 되는 부분(이름·그림·행동 종류·효과·지속시간)을 기록해 둔다
        string[] before = new string[enemies.Length];
        for (int i = 0; i < enemies.Length; i++)
        {
            before[i] = FixedPartText(enemies[i]);
        }

        // 5) T1b 값 넣기 (HP + value만) → 이 에셋만 저장
        AutoPlayMenu.ApplyEnemyStats(enemies, t1b);
        for (int i = 0; i < enemies.Length; i++)
        {
            EditorUtility.SetDirty(enemies[i]);
            AssetDatabase.SaveAssetIfDirty(enemies[i]);
        }

        // 6) 다시 읽어 확인
        bool ok = true;
        StringBuilder info = new StringBuilder();
        for (int i = 0; i < t1b.Length; i++)
        {
            EnemyData check = AssetDatabase.LoadAssetAtPath<EnemyData>(t1b[i].assetPath);
            bool valuesOk = check != null && AutoPlayMenu.StatsEqual(check, t1b[i]);
            bool fixedOk = check != null && FixedPartText(check) == before[i];
            ok = ok && valuesOk && fixedOk;
            info.Append(i == 0 ? "" : " / ").Append(t1b[i].label).Append(" HP ").Append(originals[i].hp)
                .Append(" → ").Append(check != null ? check.maxHp.ToString() : "null")
                .Append(", 수치 ").Append(AutoPlayMenu.ValuesText(originals[i].values))
                .Append(" → ").Append(check != null ? AutoPlayMenu.PatternText(check) : "null");
            if (!fixedOk)
            {
                info.Append(" (행동 종류·효과·지속시간·이름이 바뀌었다!)");
            }
        }

        if (ok)
        {
            Debug.Log(LogPrefix + "적용 완료 (EnemyVersionT1b와 일치): " + info);
        }
        else
        {
            Debug.LogError(LogPrefix + "적용 실패 (다시 읽은 값이 T1b와 다르다): " + info);
        }
    }

    // 이번에 바꾸지 않는 부분을 글자로 만든다 (이름|그림 유무|행동 종류/효과/지속시간...)
    private static string FixedPartText(EnemyData data)
    {
        List<string> parts = new List<string> { data.enemyName, (data.portrait != null).ToString() };
        foreach (EnemyActionData action in data.actionPattern)
        {
            parts.Add(action.type + "/" + action.statusEffect + "/" + action.duration);
        }
        return string.Join("|", parts);
    }
}
