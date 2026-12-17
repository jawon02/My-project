using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 13-B 정식 적 데이터 설정 메뉴: Tools > Math Roguelike > Setup Standard Enemy Data
/// (.asset 파일을 직접 편집하지 않고, Unity 안에서 이 메뉴가 에셋을 만든다)
///
/// Data/Enemies에 정식 적 3종을 만든다. (Docs/53 T1b 정식값. 13-B 시작값은 Docs/43: HP 34 / 28 / 26)
///  - 갑각벌레 (ShellBeetle, 방패형)      HP 37: 방어 14 → 공격 9 → 방어 14 → 공격 16
///  - 분노버섯 (RageMushroom, 주기적 강화형) HP 34: 공격 8 → 자기 강화 공격력 +3 (3턴) → 공격 8 → 공격 8
///  - 주술사 (Shaman, 지원형)              HP 30: 아군 강화 공격력 +3 (2턴) → 공격 7 → 아군 회복 6
/// 지금 있는 정식 에셋의 값은 메뉴 Apply T1b Enemy Stats (Phase 13-D)가 바꾼다. 이 메뉴는 에셋이 없을 때 새로 만들 때만 이 값을 쓴다.
/// 이미 있는 에셋은 새로 만들지도, 값을 바꾸지도 않는다. (인스펙터에서 조정한 값을 지키기 위해)
/// 적 그림(portrait)은 비워 둔다 → 적 칸은 마법진으로 표시된다.
/// 기존 적(Slime, Data/Test의 Test_*)은 건드리지 않는다. 여러 번 실행해도 결과는 같다.
/// </summary>
public static class StandardEnemyDataSetup
{
    private const string EnemiesFolder = "Assets/_Project/Data/Enemies";

    private static int createdCount;   // 이번 실행에서 새로 만든 수
    private static int existingCount;  // 이미 있어서 그대로 둔 수

    [MenuItem("Tools/Math Roguelike/Setup Standard Enemy Data")]
    public static void Setup()
    {
        createdCount = 0;
        existingCount = 0;

        // 갑각벌레: 방어와 공격을 번갈아 한다
        GetOrCreateEnemy("ShellBeetle", "갑각벌레", 37, new List<EnemyActionData>
        {
            MakeAction(EnemyActionType.Defend, 14, StatusEffectType.None, 0),
            MakeAction(EnemyActionType.Attack, 9, StatusEffectType.None, 0),
            MakeAction(EnemyActionType.Defend, 14, StatusEffectType.None, 0),
            MakeAction(EnemyActionType.Attack, 16, StatusEffectType.None, 0)
        });

        // 분노버섯: 주기적으로 자기 공격력을 올린다
        GetOrCreateEnemy("RageMushroom", "분노버섯", 34, new List<EnemyActionData>
        {
            MakeAction(EnemyActionType.Attack, 8, StatusEffectType.None, 0),
            MakeAction(EnemyActionType.SelfBuff, 3, StatusEffectType.AttackUp, 3),
            MakeAction(EnemyActionType.Attack, 8, StatusEffectType.None, 0),
            MakeAction(EnemyActionType.Attack, 8, StatusEffectType.None, 0)
        });

        // 주술사: 아군을 강화·회복한다 (테스트 적 Test_Shaman과는 다른 정식 에셋)
        GetOrCreateEnemy("Shaman", "주술사", 30, new List<EnemyActionData>
        {
            MakeAction(EnemyActionType.AllyBuff, 3, StatusEffectType.AttackUp, 2),
            MakeAction(EnemyActionType.Attack, 7, StatusEffectType.None, 0),
            MakeAction(EnemyActionType.AllyHeal, 6, StatusEffectType.None, 0)
        });

        AssetDatabase.SaveAssets();
        Debug.Log("[StandardEnemyDataSetup] 정식 적 데이터 설정 완료 - 생성 " + createdCount
                  + " / 이미 있음 " + existingCount + " (기대 3종)");
    }

    /// <summary>정식 적 에셋. 이미 있으면 값을 바꾸지 않고 그대로 돌려준다.</summary>
    private static EnemyData GetOrCreateEnemy(string fileName, string enemyName, int maxHp, List<EnemyActionData> pattern)
    {
        string path = EnemiesFolder + "/" + fileName + ".asset";
        EnemyData existing = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (existing != null)
        {
            existingCount++;
            Debug.Log("[StandardEnemyDataSetup] 이미 있음(그대로 둠): " + path);
            return existing;
        }

        EnemyData enemy = ScriptableObject.CreateInstance<EnemyData>();
        enemy.enemyName = enemyName;
        enemy.maxHp = maxHp;
        enemy.portrait = null;   // 적 그림은 이번 Phase 제외 (마법진 표시)
        enemy.actionPattern = pattern;
        AssetDatabase.CreateAsset(enemy, path);
        createdCount++;
        Debug.Log("[StandardEnemyDataSetup] 적 생성: " + path);
        return enemy;
    }

    private static EnemyActionData MakeAction(EnemyActionType type, int value, StatusEffectType effect, int duration)
    {
        EnemyActionData action = new EnemyActionData();
        action.type = type;
        action.value = value;
        action.statusEffect = effect;
        action.duration = duration;
        return action;
    }
}
