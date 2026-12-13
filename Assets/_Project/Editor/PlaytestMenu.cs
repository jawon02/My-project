using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// A76 사람 플레이 테스트 메뉴 (에디터 전용, Phase 12-A / Docs/36·37): Tools > Math Roguelike > Playtest A76 (MainRun)
///
/// Play 버튼 대신 이 메뉴로 시작하면, Play 중에만 후보 수치를 적용한다.
///  - 최대 HP 76 (휴식 회복 30%는 그대로라 회복량은 자동으로 22)
///  - 곱셈 증폭 강화 ×4 (에셋의 메모리 값만 바꾸고 저장하지 않는다)
///  - 기록 폴더 RunStats_Playtest/A76, 기록 모드 Test (정식 RunStats 폴더와 분리)
/// Play를 끝내면 곱셈 증폭 값을 원래대로 되돌리고, 에셋 파일이 바뀌지 않았는지 바이트로 확인한다.
/// 최대 HP·기록 설정은 Play 중 오브젝트에만 바꾸므로 Play가 끝나면 Unity가 자동으로 원래대로 돌린다.
///
/// Play에 들어갈 때 스크립트가 다시 불러와지면 static 변수가 지워지므로, 필요한 값은 SessionState(에디터를 끌 때까지 유지)에 둔다.
/// </summary>
[InitializeOnLoad]
public static class PlaytestMenu
{
    // ---------------------------------------------------------------
    // 후보 값 (Docs/36 1장). 다른 후보를 시험할 때는 여기만 바꾼다
    // ---------------------------------------------------------------
    private const int MaxHp = 76;                       // 최대 HP
    private const int MultiplyUpgrade = 4;              // 곱셈 증폭 강화 수치
    private const string MultiplyUpgradeText = "×4";    // 강화 시 공식 표시
    private const string OutputSubFolder = "RunStats_Playtest/A76";   // persistentDataPath 아래 기록 폴더

    private const string MenuPath = "Tools/Math Roguelike/Playtest A76 (MainRun)";
    private const string LogPrefix = "[플레이테스트 A76] ";
    private const string ScenePath = "Assets/Scenes/MainRun.unity";
    private const string MultiplyAssetPath = "Assets/_Project/Data/Cards/MathMultiply.asset";

    // 테스트 전 정식 값. 다르면 이전 테스트 값이 남은 것으로 보고 멈춘다
    private const int ExpectedMultiplyValue = 2;
    // Phase 12-A A76 정식 적용(Docs/39) 이후 기준값. 12-A 실험 버전 표(B0/E/U/EU/A76)는 A76 적용 전 기준의 기록용이며,
    // 지금 다시 실행하면 덮어쓰기 없음(0)이 A76 값을 뜻한다
    private const int ExpectedMultiplyUpgradedValue = 4;
    private const string ExpectedMultiplyUpgradedText = "×4";

    // SessionState 키 (도메인 리로드가 있어도 에디터를 끌 때까지 남는다)
    private const string KeyActive = "PlaytestA76.Active";             // 플레이 테스트 진행 중 표시
    private const string KeyValue = "PlaytestA76.Value";
    private const string KeyUpgraded = "PlaytestA76.UpgradedValue";
    private const string KeyUpgradedText = "PlaytestA76.UpgradedText";
    private const string KeyFileBytes = "PlaytestA76.FileBytes";       // 에셋 파일 내용 (Base64 글자)

    // 에디터 시작·스크립트 다시 불러오기 때마다 한 번 실행된다
    static PlaytestMenu()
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
            EditorUtility.DisplayDialog("Playtest A76", "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog("Playtest A76", "MainRun 씬이 없습니다.\n" + ScenePath, "확인");
            return;
        }
        CardData multiply = AssetDatabase.LoadAssetAtPath<CardData>(MultiplyAssetPath);
        if (multiply == null)
        {
            Debug.LogError(LogPrefix + "곱셈 증폭 에셋이 없다: " + MultiplyAssetPath);
            return;
        }

        // 원래 값이 정식 값이 아니면 이전 테스트 값이 남아 있을 수 있으므로 멈춘다
        if (multiply.value != ExpectedMultiplyValue || multiply.upgradedValue != ExpectedMultiplyUpgradedValue
            || multiply.upgradedFormulaText != ExpectedMultiplyUpgradedText)
        {
            Debug.LogError(LogPrefix + "MathMultiply 값이 기대값(" + ExpectedMultiplyValue + " / " + ExpectedMultiplyUpgradedValue
                           + " / " + ExpectedMultiplyUpgradedText + ")과 다르다 (지금: " + multiply.value + " / "
                           + multiply.upgradedValue + " / " + multiply.upgradedFormulaText
                           + "). 이전 테스트 값이 남아 있을 수 있음. 시작하지 않는다.");
            return;
        }

        // 지금 씬이 수정돼 있으면 저장할지 묻는다 (취소하면 시작하지 않는다)
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 원래 값과 파일 내용을 기록해 둔다 (Play가 끝난 뒤 복구·비교에 쓴다)
        SessionState.SetInt(KeyValue, multiply.value);
        SessionState.SetInt(KeyUpgraded, multiply.upgradedValue);
        SessionState.SetString(KeyUpgradedText, multiply.upgradedFormulaText);
        SessionState.SetString(KeyFileBytes, Convert.ToBase64String(File.ReadAllBytes(AssetFilePath())));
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
            return;   // 이 메뉴로 시작한 Play가 아니면 아무것도 하지 않는다 (평소 Play 버튼)
        }

        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            ApplyCandidate();
        }
        else if (change == PlayModeStateChange.ExitingPlayMode)
        {
            RestoreMultiply();   // 기록기의 마지막 저장(OnDisable)은 이 뒤에 오며, 그때도 Test 폴더로 저장된다
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            RestoreMultiply();   // 한 번 더 (ExitingPlayMode를 못 받았을 때 대비)
            VerifyAndFinish();
        }
    }

    /// <summary>Play 중인 오브젝트와 곱셈 증폭 메모리 값에 후보 수치를 넣고 새 런을 시작한다</summary>
    private static void ApplyCandidate()
    {
        RunManager run = UnityEngine.Object.FindFirstObjectByType<RunManager>();
        RunStatsRecorder recorder = UnityEngine.Object.FindFirstObjectByType<RunStatsRecorder>();
        CardData multiply = AssetDatabase.LoadAssetAtPath<CardData>(MultiplyAssetPath);
        if (run == null || run.combat == null || run.combat.player == null || recorder == null || multiply == null)
        {
            Debug.LogError(LogPrefix + "RunManager / PlayerController / RunStatsRecorder / 곱셈 증폭 에셋을 찾지 못했다. 적용하지 않았다. Play를 끄면 원래 값으로 정리된다.");
            return;
        }

        // 1) 최대 HP: Play 중 씬 오브젝트 값이라 Play가 끝나면 자동으로 원래 값
        run.combat.player.startMaxHp = MaxHp;

        // 2) 기록: 정식 RunStats와 분리된 폴더 + Test 모드 (Play 중 오브젝트만)
        string folder = Path.Combine(Application.persistentDataPath, OutputSubFolder);
        recorder.outputFolderOverride = folder;
        recorder.recordMode = RunRecordMode.Test;

        // 3) 곱셈 증폭 강화: 메모리 값만 바꾼다 (SetDirty·SaveAssets를 부르지 않으므로 파일에 저장되지 않는다)
        multiply.upgradedValue = MultiplyUpgrade;
        multiply.upgradedFormulaText = MultiplyUpgradeText;

        // 4) 새 런 시작 → HP 76/76. 처음 자동 시작된 런은 첫 전투 전이라 기록되지 않는다
        //    (기록기는 "전투 1에 들어갔을 때" 런 기록을 시작한다)
        run.StartNewRun();

        int restHeal = MaxHp * run.restHealPercent / 100;   // 표시용 (실제 계산은 RunManager가 한다)
        Debug.Log(LogPrefix + "적용: 최대 HP " + MaxHp + " (휴식 회복 " + restHeal + "), 곱셈 증폭 강화 " + MultiplyUpgradeText
                  + ", 기록 폴더 " + folder + " (모드 Test)");
    }

    /// <summary>곱셈 증폭 에셋을 기록해 둔 원래 값으로 되돌린다 (메모리 값)</summary>
    private static void RestoreMultiply()
    {
        CardData multiply = AssetDatabase.LoadAssetAtPath<CardData>(MultiplyAssetPath);
        if (multiply == null)
        {
            return;
        }
        multiply.value = SessionState.GetInt(KeyValue, ExpectedMultiplyValue);
        multiply.upgradedValue = SessionState.GetInt(KeyUpgraded, ExpectedMultiplyUpgradedValue);
        multiply.upgradedFormulaText = SessionState.GetString(KeyUpgradedText, ExpectedMultiplyUpgradedText);
    }

    /// <summary>다시 읽어 값이 원래와 같은지, 에셋 파일 바이트가 시작 전과 같은지 확인하고 진행 중 표시를 지운다</summary>
    private static void VerifyAndFinish()
    {
        int value = SessionState.GetInt(KeyValue, ExpectedMultiplyValue);
        int upgraded = SessionState.GetInt(KeyUpgraded, ExpectedMultiplyUpgradedValue);
        string text = SessionState.GetString(KeyUpgradedText, ExpectedMultiplyUpgradedText);

        CardData check = AssetDatabase.LoadAssetAtPath<CardData>(MultiplyAssetPath);
        bool valuesRestored = check != null && check.value == value && check.upgradedValue == upgraded
                              && check.upgradedFormulaText == text;

        bool fileSame = false;
        string saved = SessionState.GetString(KeyFileBytes, "");
        if (!string.IsNullOrEmpty(saved))
        {
            fileSame = BytesEqual(Convert.FromBase64String(saved), File.ReadAllBytes(AssetFilePath()));
        }

        string message = LogPrefix + (valuesRestored ? "복구 완료" : "복구 실패") + " (value " + (check != null ? check.value : -1)
                         + " / upgradedValue " + (check != null ? check.upgradedValue : -1) + " / upgradedFormulaText "
                         + (check != null ? check.upgradedFormulaText : "null") + ") / " + (fileSame ? "파일 변경 없음" : "파일이 바뀌었다!");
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
        CardData multiply = AssetDatabase.LoadAssetAtPath<CardData>(MultiplyAssetPath);
        int value = SessionState.GetInt(KeyValue, ExpectedMultiplyValue);
        int upgraded = SessionState.GetInt(KeyUpgraded, ExpectedMultiplyUpgradedValue);
        string text = SessionState.GetString(KeyUpgradedText, ExpectedMultiplyUpgradedText);
        if (multiply != null && (multiply.value != value || multiply.upgradedValue != upgraded || multiply.upgradedFormulaText != text))
        {
            RestoreMultiply();
            Debug.LogWarning(LogPrefix + "이전 플레이 테스트 값이 남아 있어 곱셈 증폭을 원래 값(" + value + " / " + upgraded + " / "
                             + text + ")으로 되돌렸다.");
        }
        ClearSession();
    }

    // ---------------------------------------------------------------
    // 도움 함수
    // ---------------------------------------------------------------

    private static void ClearSession()
    {
        SessionState.EraseBool(KeyActive);
        SessionState.EraseInt(KeyValue);
        SessionState.EraseInt(KeyUpgraded);
        SessionState.EraseString(KeyUpgradedText);
        SessionState.EraseString(KeyFileBytes);
    }

    private static string AssetFilePath()
    {
        return Path.Combine(Directory.GetParent(Application.dataPath).FullName, MultiplyAssetPath);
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
