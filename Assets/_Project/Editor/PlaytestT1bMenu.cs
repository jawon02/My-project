using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// T1b 사람 플레이 테스트 메뉴 (에디터 전용, Phase 13-D / Docs/50): Tools > Math Roguelike > Playtest T1b (MainRun)
///
/// Play 버튼 대신 이 메뉴로 시작하면, Play 중에만 갑각벌레·분노버섯·주술사에 T1b 수치를 적용한다.
///  - Phase 13-D 마무리(Docs/53) 이후 정식 에셋 값이 T1b다. 시작 전 정식 값 = T1b인지 확인하고,
///    T1b 적용은 같은 값을 다시 넣는 것이 된다 (에셋 값은 실제로 바뀌지 않는다). 이 메뉴는 기록 폴더 분리용으로 계속 쓴다
///  - T1b 값은 AutoPlayMenu(봇 측정)의 EnemyVersionT1b를 그대로 쓴다 (값은 한 곳에만 있다)
///  - 적 에셋의 메모리 값만 바꾸고 저장(SetDirty·SaveAssets)하지 않는다
///  - 최대 HP 76, 휴식 회복 30%, 곱셈 증폭 2 / 4 / ×4 는 확인만 하고 바꾸지 않는다
///  - 기록 폴더 RunStats_Playtest/T1b, 기록 모드 Test (정식 RunStats·A76·봇 폴더와 분리)
/// Play 중에는 적 에셋 값이 계속 T1b라서, 다시 시작·새 런으로 여러 판을 연달아 해도 T1b가 유지된다.
/// Play를 끝내면 원래 값으로 되돌리고, 다시 읽은 값과 에셋 파일 바이트가 시작 전과 같은지 확인한다.
///
/// Play에 들어갈 때 스크립트가 다시 불러와지면 static 변수가 지워지므로, 필요한 값은 SessionState(에디터를 끌 때까지 유지)에 둔다.
/// 구조는 A76 메뉴(PlaytestMenu)와 같다.
/// </summary>
[InitializeOnLoad]
public static class PlaytestT1bMenu
{
    // ---------------------------------------------------------------
    // 설정
    // ---------------------------------------------------------------
    private const string OutputSubFolder = "RunStats_Playtest/T1b";   // persistentDataPath 아래 기록 폴더

    private const string MenuPath = "Tools/Math Roguelike/Playtest T1b (MainRun)";
    private const string LogPrefix = "[플레이테스트 T1b] ";
    private const string ScenePath = "Assets/Scenes/MainRun.unity";
    private const string MultiplyAssetPath = "Assets/_Project/Data/Cards/MathMultiply.asset";

    // 확인만 하는 정식 값 (다르면 시작하지 않는다. 바꾸지 않는다)
    private const int ExpectedMaxHp = 76;
    private const int ExpectedRestHealPercent = 30;
    private const int ExpectedMultiplyValue = 2;
    private const int ExpectedMultiplyUpgradedValue = 4;
    private const string ExpectedMultiplyUpgradedText = "×4";

    // SessionState 키 (도메인 리로드가 있어도 에디터를 끌 때까지 남는다)
    private const string KeyActive = "PlaytestT1b.Active";          // 플레이 테스트 진행 중 표시
    private const string KeyStatsPrefix = "PlaytestT1b.Stats.";     // + 적 번호: 원래 "HP,수치,수치,..." 글자
    private const string KeyBytesPrefix = "PlaytestT1b.FileBytes."; // + 적 번호: 에셋 파일 내용 (Base64 글자)
    private const string KeyA76Active = "PlaytestA76.Active";       // A76 메뉴가 진행 중인지 (읽기만 한다)

    // 에디터 시작·스크립트 다시 불러오기 때마다 한 번 실행된다
    static PlaytestT1bMenu()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;

        // 안전장치: Play가 아닌데 진행 중 표시가 남아 있으면 (Play 진입 실패, 에디터 비정상 종료 등) 원래 값으로 되돌린다
        if (!EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(KeyActive, false))
        {
            EditorApplication.delayCall += RecoverLeftover;   // 에셋 데이터베이스가 준비된 뒤에 실행
        }
    }

    // ---------------------------------------------------------------
    // 메뉴: 확인 → MainRun 열기 → 원래 값 기록 → Play 시작
    // ---------------------------------------------------------------

    [MenuItem(MenuPath)]
    public static void StartPlaytest()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Playtest T1b", "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        if (SessionState.GetBool(KeyA76Active, false))
        {
            Debug.LogError(LogPrefix + "A76 플레이 테스트가 진행 중으로 표시돼 있다. 그 정리가 끝난 뒤 다시 실행한다. 시작하지 않는다.");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog("Playtest T1b", "MainRun 씬이 없습니다.\n" + ScenePath, "확인");
            return;
        }

        // 1) 적 3종이 정식 값(T1b, Docs/53)인지 확인. 다르면 이전 실험 값이 남아 있거나 적용 전이므로 멈춘다
        EnemyData[] enemies = LoadEnemies();
        if (enemies == null)
        {
            return;
        }
        for (int i = 0; i < enemies.Length; i++)
        {
            AutoPlayMenu.EnemyStatSet official = AutoPlayMenu.EnemyVersionT1b.sets[i];
            if (!AutoPlayMenu.StatsEqual(enemies[i], official))
            {
                Debug.LogError(LogPrefix + official.label + " 값이 정식 T1b 값(HP " + official.hp + ", 수치 " + AutoPlayMenu.ValuesText(official.values)
                               + ")과 다르다 (지금: HP " + enemies[i].maxHp + ", 수치 " + AutoPlayMenu.PatternText(enemies[i])
                               + "). 이전 실험 값이 남아 있거나 Apply T1b Enemy Stats 전일 수 있음. 시작하지 않는다.");
                return;
            }
        }

        // 2) 곱셈 증폭: 확인만 한다
        CardData multiply = AssetDatabase.LoadAssetAtPath<CardData>(MultiplyAssetPath);
        if (multiply == null)
        {
            Debug.LogError(LogPrefix + "곱셈 증폭 에셋이 없다: " + MultiplyAssetPath);
            return;
        }
        if (multiply.value != ExpectedMultiplyValue || multiply.upgradedValue != ExpectedMultiplyUpgradedValue
            || multiply.upgradedFormulaText != ExpectedMultiplyUpgradedText)
        {
            Debug.LogError(LogPrefix + "MathMultiply 값이 기대값(" + ExpectedMultiplyValue + " / " + ExpectedMultiplyUpgradedValue
                           + " / " + ExpectedMultiplyUpgradedText + ")과 다르다 (지금: " + multiply.value + " / "
                           + multiply.upgradedValue + " / " + multiply.upgradedFormulaText + "). 시작하지 않는다.");
            return;
        }

        // 지금 씬이 수정돼 있으면 저장할지 묻는다 (취소하면 시작하지 않는다)
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 3) MainRun 씬의 최대 HP·휴식 회복량: 확인만 한다 (편집 모드의 씬 오브젝트 값)
        RunManager run = UnityEngine.Object.FindAnyObjectByType<RunManager>();
        if (run == null || run.combat == null || run.combat.player == null)
        {
            Debug.LogError(LogPrefix + "MainRun에서 RunManager / PlayerController를 찾지 못했다. 시작하지 않는다.");
            return;
        }
        if (run.combat.player.startMaxHp != ExpectedMaxHp || run.restHealPercent != ExpectedRestHealPercent)
        {
            Debug.LogError(LogPrefix + "MainRun 값이 기대값(최대 HP " + ExpectedMaxHp + ", 휴식 " + ExpectedRestHealPercent
                           + "%)과 다르다 (지금: 최대 HP " + run.combat.player.startMaxHp + ", 휴식 " + run.restHealPercent
                           + "%). 시작하지 않는다.");
            return;
        }

        // 4) 원래 값과 파일 내용을 기록해 둔다 (Play가 끝난 뒤 복구·비교에 쓴다)
        for (int i = 0; i < enemies.Length; i++)
        {
            SessionState.SetString(KeyStatsPrefix + i, StatsToText(enemies[i]));
            SessionState.SetString(KeyBytesPrefix + i, Convert.ToBase64String(File.ReadAllBytes(AssetFilePath(i))));
        }
        SessionState.SetBool(KeyActive, true);

        Debug.Log(LogPrefix + "시작: MainRun을 열고 Play로 들어간다.");
        EditorApplication.EnterPlaymode();
    }

    // ---------------------------------------------------------------
    // Play 상태 변화
    // ---------------------------------------------------------------

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(KeyActive, false))
        {
            return;   // 이 메뉴로 시작한 Play가 아니면 아무것도 하지 않는다 (평소 Play 버튼, A76 메뉴)
        }

        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            ApplyT1b();
        }
        else if (change == PlayModeStateChange.ExitingPlayMode)
        {
            RestoreEnemies();   // 기록기의 마지막 저장(OnDisable)은 이 뒤에 오며, 그때도 T1b 폴더로 저장된다
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            RestoreEnemies();   // 한 번 더 (ExitingPlayMode를 못 받았을 때 대비)
            VerifyAndFinish();
        }
    }

    /// <summary>적 3종 메모리 값에 T1b를 넣고, 기록 폴더·모드를 바꾼 뒤 새 런을 시작한다</summary>
    private static void ApplyT1b()
    {
        RunManager run = UnityEngine.Object.FindAnyObjectByType<RunManager>();
        RunStatsRecorder recorder = UnityEngine.Object.FindAnyObjectByType<RunStatsRecorder>();
        EnemyData[] enemies = LoadEnemies();
        if (run == null || run.combat == null || run.combat.player == null || recorder == null || enemies == null)
        {
            Debug.LogError(LogPrefix + "RunManager / PlayerController / RunStatsRecorder / 적 에셋을 찾지 못했다. 적용하지 않았다. Play를 끄면 원래 값으로 정리된다.");
            return;
        }

        // 1) 적 수치: 메모리 값만 바꾼다 (봇 측정과 같은 함수. SetDirty·SaveAssets를 부르지 않으므로 파일에 저장되지 않는다)
        AutoPlayMenu.EnemyVersion t1b = AutoPlayMenu.EnemyVersionT1b;
        AutoPlayMenu.ApplyEnemyStats(enemies, t1b.sets);

        // 다시 읽어 확인 + 적용 로그 (화면의 적 HP와 비교할 수 있게)
        bool applied = true;
        StringBuilder info = new StringBuilder();
        for (int i = 0; i < t1b.sets.Length; i++)
        {
            EnemyData check = AssetDatabase.LoadAssetAtPath<EnemyData>(t1b.sets[i].assetPath);
            applied = applied && check != null && AutoPlayMenu.StatsEqual(check, t1b.sets[i]);
            info.Append(i == 0 ? "" : " / ").Append(t1b.sets[i].label).Append(" HP ")
                .Append(check != null ? check.maxHp.ToString() : "null").Append(", 수치 ")
                .Append(check != null ? AutoPlayMenu.PatternText(check) : "null");
        }

        // 2) 기록: 정식 RunStats와 분리된 폴더 + Test 모드 (Play 중 오브젝트만)
        string folder = Path.Combine(Application.persistentDataPath, OutputSubFolder);
        recorder.outputFolderOverride = folder;
        recorder.recordMode = RunRecordMode.Test;

        // 3) 새 런 시작 (A76 메뉴와 같이 첫 전투 전 상태로 맞춘다. 첫 전투에 들어갈 때 적 값을 에셋에서 읽는다)
        run.StartNewRun();

        int maxHp = run.combat.player.startMaxHp;
        int restHeal = maxHp * run.restHealPercent / 100;   // 표시용 (실제 계산은 RunManager가 한다)
        string message = LogPrefix + "적용" + (applied ? "" : " 실패") + ": " + info + " / 변경 없음: 최대 HP " + maxHp
                         + ", 휴식 " + run.restHealPercent + "% (" + restHeal + "), 곱셈 증폭 강화 " + ExpectedMultiplyUpgradedText
                         + " / 기록 폴더 " + folder + " (모드 Test)";
        if (applied)
        {
            Debug.Log(message);
        }
        else
        {
            Debug.LogError(message);
        }
    }

    /// <summary>적 3종을 기록해 둔 원래 값으로 되돌린다 (메모리 값). 기록이 없으면 정식 값(T1b)</summary>
    private static void RestoreEnemies()
    {
        EnemyData[] enemies = LoadEnemies();
        if (enemies == null)
        {
            return;
        }
        AutoPlayMenu.ApplyEnemyStats(enemies, SavedOriginals());
    }

    /// <summary>다시 읽어 값이 원래와 같은지, 에셋 파일 바이트가 시작 전과 같은지 확인하고 진행 중 표시를 지운다</summary>
    private static void VerifyAndFinish()
    {
        AutoPlayMenu.EnemyStatSet[] originals = SavedOriginals();
        bool valuesRestored = true;
        bool fileSame = true;
        StringBuilder restored = new StringBuilder();
        for (int i = 0; i < originals.Length; i++)
        {
            EnemyData check = AssetDatabase.LoadAssetAtPath<EnemyData>(originals[i].assetPath);
            valuesRestored = valuesRestored && check != null && AutoPlayMenu.StatsEqual(check, originals[i]);

            string saved = SessionState.GetString(KeyBytesPrefix + i, "");
            fileSame = fileSame && !string.IsNullOrEmpty(saved)
                       && BytesEqual(Convert.FromBase64String(saved), File.ReadAllBytes(AssetFilePath(i)));

            restored.Append(i == 0 ? "" : " / ").Append(originals[i].label).Append(" HP ")
                .Append(check != null ? check.maxHp.ToString() : "null").Append(", 수치 ")
                .Append(check != null ? AutoPlayMenu.PatternText(check) : "null");
        }

        string message = LogPrefix + (valuesRestored ? "복구 완료" : "복구 실패") + " (" + restored + ") / "
                         + (fileSame ? "파일 변경 없음" : "파일이 바뀌었다!");
        if (valuesRestored && fileSame)
        {
            Debug.Log(message);
        }
        else
        {
            Debug.LogError(message);
        }
        ClearSession();
    }

    /// <summary>안전장치: 진행 중 표시가 남은 채로 에디터가 다시 불러와졌을 때 원래 값으로 되돌린다</summary>
    private static void RecoverLeftover()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !SessionState.GetBool(KeyActive, false))
        {
            return;
        }
        EnemyData[] enemies = LoadEnemies();
        AutoPlayMenu.EnemyStatSet[] originals = SavedOriginals();
        if (enemies != null)
        {
            bool changed = false;
            for (int i = 0; i < enemies.Length; i++)
            {
                changed = changed || !AutoPlayMenu.StatsEqual(enemies[i], originals[i]);
            }
            if (changed)
            {
                AutoPlayMenu.ApplyEnemyStats(enemies, originals);
                Debug.LogWarning(LogPrefix + "이전 플레이 테스트 값이 남아 있어 적 3종을 원래 값으로 되돌렸다.");
            }
        }
        ClearSession();
    }

    // ---------------------------------------------------------------
    // 도움 함수
    // ---------------------------------------------------------------

    /// <summary>적 3종 에셋을 OriginalEnemyStats 순서(갑각벌레·분노버섯·주술사)로 읽는다. 하나라도 없으면 null</summary>
    private static EnemyData[] LoadEnemies()
    {
        AutoPlayMenu.EnemyStatSet[] originals = AutoPlayMenu.OriginalEnemyStats;
        EnemyData[] enemies = new EnemyData[originals.Length];
        for (int i = 0; i < originals.Length; i++)
        {
            enemies[i] = AssetDatabase.LoadAssetAtPath<EnemyData>(originals[i].assetPath);
            if (enemies[i] == null)
            {
                Debug.LogError(LogPrefix + "적 에셋이 없다: " + originals[i].assetPath);
                return null;
            }
        }
        return enemies;
    }

    /// <summary>SessionState에 기록한 원래 값을 되살린다. 기록이 없거나 읽을 수 없으면 정식 값(T1b, Docs/53)</summary>
    private static AutoPlayMenu.EnemyStatSet[] SavedOriginals()
    {
        AutoPlayMenu.EnemyStatSet[] defaults = AutoPlayMenu.EnemyVersionT1b.sets;   // 13-B 값으로 되돌리지 않도록 정식 값을 기본으로
        AutoPlayMenu.EnemyStatSet[] result = new AutoPlayMenu.EnemyStatSet[defaults.Length];
        for (int i = 0; i < defaults.Length; i++)
        {
            result[i] = defaults[i];
            string text = SessionState.GetString(KeyStatsPrefix + i, "");
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }
            string[] parts = text.Split(',');
            int[] numbers = new int[parts.Length];
            bool ok = parts.Length == defaults[i].values.Length + 1;
            for (int j = 0; ok && j < parts.Length; j++)
            {
                ok = int.TryParse(parts[j], out numbers[j]);
            }
            if (ok)
            {
                int[] values = new int[numbers.Length - 1];
                Array.Copy(numbers, 1, values, 0, values.Length);
                result[i] = new AutoPlayMenu.EnemyStatSet(defaults[i].assetPath, defaults[i].label, numbers[0], values);
            }
        }
        return result;
    }

    /// <summary>적 값을 "HP,수치,수치,..." 글자로 만든다 (SessionState 저장용)</summary>
    private static string StatsToText(EnemyData data)
    {
        List<string> parts = new List<string> { data.maxHp.ToString() };
        foreach (EnemyActionData action in data.actionPattern)
        {
            parts.Add(action.value.ToString());
        }
        return string.Join(",", parts);
    }

    private static void ClearSession()
    {
        SessionState.EraseBool(KeyActive);
        for (int i = 0; i < AutoPlayMenu.OriginalEnemyStats.Length; i++)
        {
            SessionState.EraseString(KeyStatsPrefix + i);
            SessionState.EraseString(KeyBytesPrefix + i);
        }
    }

    private static string AssetFilePath(int index)
    {
        return Path.Combine(Directory.GetParent(Application.dataPath).FullName, AutoPlayMenu.OriginalEnemyStats[index].assetPath);
    }

    private static bool BytesEqual(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }
        return true;
    }
}
