using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 자동 플레이 봇 (밸런스 비교용, 에디터 전용): 메뉴 Tools > Math Roguelike > Auto Play (Bot)
///
/// MainRun 씬을 열고 정해진 규칙으로 런을 반복한다. 휴식에서 회복만 / 강화만 고르는 두 조건을 같은 시드로 비교한다.
/// 같은 시드끼리는 휴식 전까지 카드 순서·보상·플레이가 똑같다.
/// 플레이 방식은 두 가지: 수비형(예고 피해를 모두 막으려 함) / 공격형(절반까지만 막고 공격 우선. 사람이 플레이한 턴 수에 맞춤)
/// 게임 규칙은 기존 함수(PlayCard, EndPlayerTurn, ChooseReward 등)를 그대로 부르고, 기록은 RunStatsRecorder가 한다.
/// 끝나면 씬을 저장하지 않고 다시 연다. (씬·에셋은 바뀌지 않는다)
/// </summary>
public static class AutoPlayMenu
{
    private const string MenuName = "Auto Play (Bot)";
    private const string ScenePath = "Assets/Scenes/MainRun.unity";

    private const int RunsPerCondition = 200;   // 조건마다 몇 판 (시드 1번부터)
    private const int MaxTurnsPerBattle = 100;  // 멈춤 방지: 한 전투의 최대 턴
    private const int MaxCardsPerTurn = 50;     // 멈춤 방지: 한 턴의 최대 카드 수

    // 고르는 순서 (앞에 있을수록 먼저)
    private static readonly string[] RewardOrder = { "곱셈 증폭", "속공", "덧셈 강화" };   // 셋 다 없으면 건너뛰기
    private static readonly string[] UpgradeOrder = { "곱셈 증폭", "강타", "타격" };       // 셋 다 없으면 첫 번째 카드

    /// <summary>봇의 플레이 방식</summary>
    private enum BotStyle
    {
        Defensive,    // 수비형
        Aggressive    // 공격형
    }

    /// <summary>플레이 방식 하나의 기록 (회복만 / 강화만)</summary>
    private class StyleResult
    {
        public BotStyle style;
        public string healFolder;
        public string upgradeFolder;
        public List<RunResult> heal = new List<RunResult>();
        public List<RunResult> upgrade = new List<RunResult>();
    }

    /// <summary>런 1판의 결과</summary>
    private class RunResult
    {
        public int seed;
        public bool cleared;
        public string stuckReason;      // null이면 정상 종료
        public bool reachedRest;
        public int restHp;              // 휴식에 들어갈 때 HP
        public string traceUntilRest;   // 휴식 전까지 한 행동 (휴식에 못 갔으면 전체)
        public int finalHp;
        public int totalTurns;
        public int firstBattleTurns;    // 전투 1의 턴 수 (사람 기록과 비교용)
        public StringBuilder trace = new StringBuilder();   // 사용한 카드·HP를 순서대로 적은 글 (같은 플레이인지 비교용)

        // (Phase 13-D, Docs/51) 휴식 강화 기록. 기존 메뉴는 읽지 않는다
        public string upgradeTarget;    // 지정 강화 대상 (null = 기존 봇 규칙)
        public bool targetOwned;        // 지정 카드가 강화 후보에 있었나
        public bool fallback;           // 지정 카드가 없어서 기존 규칙으로 대체했나
        public string upgradedCard;     // 실제로 강화한 카드 이름 (강화하지 않았으면 null)
        public bool upgradeSuccess;     // RestUpgrade 성공 여부
    }

    // ---------------------------------------------------------------
    // 메뉴
    // ---------------------------------------------------------------

    [MenuItem("Tools/Math Roguelike/" + MenuName)]
    public static void AutoPlay()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(MenuName, "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog(MenuName, "MainRun 씬이 없습니다.\n" + ScenePath, "확인");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;   // 사용자가 취소
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        RunManager run = FindInScene<RunManager>(scene);
        RunStatsRecorder recorder = FindInScene<RunStatsRecorder>(scene);
        if (run == null || run.combat == null || recorder == null)
        {
            Debug.LogError("[봇] MainRun 씬에 RunManager 또는 RunStatsRecorder가 없다. Build MainRun Scene을 먼저 실행하자.");
            return;
        }

        string root = Path.Combine(Application.persistentDataPath, "RunStats_Bot",
                                   System.DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        List<StyleResult> styles = new List<StyleResult>();
        foreach (BotStyle style in new[] { BotStyle.Defensive, BotStyle.Aggressive })
        {
            StyleResult item = new StyleResult();
            item.style = style;
            item.healFolder = Path.Combine(root, style.ToString(), "Heal");
            item.upgradeFolder = Path.Combine(root, style.ToString(), "Upgrade");
            styles.Add(item);
        }
        bool sameTwice = true;
        bool finished = true;
        int startMaxHp = run.combat.player.startMaxHp;   // 씬에 있는 원래 값 그대로 (Phase 12-A 인자 추가, 동작 동일)

        Random.State oldRandom = Random.state;
        LogType oldFilter = Debug.unityLogger.filterLogType;
        Debug.unityLogger.filterLogType = LogType.Error;   // 실행 중에는 에러만 표시 (일반 로그가 수십만 줄 쌓이지 않게)
        try
        {
            // 자동 점검: 시드 1을 두 번 플레이해서 똑같은지 확인한다 (기록하지 않음)
            recorder.recordEnabled = false;
            foreach (StyleResult item in styles)
            {
                string first = PlayRun(run, recorder, item.style, 1, true, startMaxHp).trace.ToString();
                string second = PlayRun(run, recorder, item.style, 1, true, startMaxHp).trace.ToString();
                sameTwice = sameTwice && first == second;
            }

            if (sameTwice)
            {
                recorder.recordEnabled = true;
                foreach (StyleResult item in styles)
                {
                    // 사용자가 취소하면 finished가 false가 되어 남은 조건은 건너뛴다
                    finished = finished && PlayCondition(run, recorder, item.style, false, item.healFolder, item.heal, RunsPerCondition, startMaxHp);
                    finished = finished && PlayCondition(run, recorder, item.style, true, item.upgradeFolder, item.upgrade, RunsPerCondition, startMaxHp);
                }
            }
        }
        finally
        {
            // 중간에 오류가 나도 항상 원래대로 되돌린다
            recorder.OnDisable();
            EditorUtility.ClearProgressBar();
            Debug.unityLogger.filterLogType = oldFilter;
            Random.state = oldRandom;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 저장하지 않고 다시 연다
        }

        if (!sameTwice)
        {
            Debug.LogError("[봇] 자동 점검 실패: 같은 시드인데 결과가 다르다. 비교할 수 없어서 시작하지 않았다.");
            return;
        }
        PrintSummary(styles, root, finished);
    }

    // 한 조건(회복만 / 강화만)을 시드 1번부터 runs판 플레이한다. 사용자가 취소하면 false
    // startMaxHp: 매 판 시작 전에 플레이어 최대 HP로 넣을 값 (기존 메뉴는 씬의 원래 값, 실험은 덮어쓰기 값)
    // route: (Phase 13-C) 맵 경로 봇이 고를 노드 id 순서. null이면 기존 직선 진행 (기존 메뉴는 넘기지 않는다)
    private static bool PlayCondition(RunManager run, RunStatsRecorder recorder, BotStyle style, bool chooseUpgrade,
                                      string folder, List<RunResult> results, int runs, int startMaxHp, int[] route = null,
                                      string upgradeTarget = null)
    {
        recorder.outputFolderOverride = folder;
        recorder.OnEnable();   // Play 모드가 아니면 Unity가 부르지 않으므로 직접 부른다
        bool completed = true;
        for (int seed = 1; seed <= runs; seed++)
        {
            string title = "자동 플레이: " + StyleName(style) + " / 휴식에서 " + (chooseUpgrade ? "강화" : "회복");
            if (EditorUtility.DisplayCancelableProgressBar(title, seed + " / " + runs + "판", (float)seed / runs))
            {
                completed = false;
                break;
            }
            results.Add(PlayRun(run, recorder, style, seed, chooseUpgrade, startMaxHp, route, upgradeTarget));
        }
        recorder.OnDisable();   // 폴더를 바꾸기 전에 중단된 판이 남아 있으면 저장한다
        return completed;
    }

    // ---------------------------------------------------------------
    // Phase 12-A 실험 (Docs/31·32)
    // 실행 중에만 최대 HP·곱셈 증폭 강화 수치를 덮어쓴다. 봇 규칙·시드는 기존과 같다.
    // 곱셈 증폭은 메모리의 에셋 값만 바꾸고 저장(SetDirty·SaveAssets)하지 않는다. 끝나면 항상 원래 값으로 되돌린다.
    // ---------------------------------------------------------------

    private const string ExperimentName = "Auto Play Experiment 12-A";
    private const string MultiplyAssetPath = "Assets/_Project/Data/Cards/MathMultiply.asset";
    private const string MultiplyCardName = "곱셈 증폭";
    private const int ExpectedMultiplyValue = 2;              // 실험 전 정식 값 (다르면 이전 실험 값이 남은 것으로 보고 멈춘다)
    // Phase 12-A A76 정식 적용(Docs/39) 이후 기준값. 12-A 실험 버전 표(B0/E/U/EU/A76)는 A76 적용 전 기준의 기록용이며,
    // 지금 다시 실행하면 덮어쓰기 없음(0)이 A76 값을 뜻한다
    private const int ExpectedMultiplyUpgradedValue = 4;
    private const string ExpectedMultiplyUpgradedText = "×4";

    /// <summary>실험 버전 하나. 0이면 그 값은 덮어쓰지 않는다</summary>
    private class ExperimentVersion
    {
        public string name;
        public int maxHpOverride;             // 최대 HP 덮어쓰기 (0 = 씬의 원래 값)
        public int multiplyUpgradeOverride;   // 곱셈 증폭 강화 수치 덮어쓰기 (0 = 에셋의 원래 값)

        public ExperimentVersion(string name, int maxHpOverride, int multiplyUpgradeOverride)
        {
            this.name = name;
            this.maxHpOverride = maxHpOverride;
            this.multiplyUpgradeOverride = multiplyUpgradeOverride;
        }
    }

    // 버전 표 (채팅·ChatGPT 확정값). B0는 확인용 (덮어쓰기 없음 = 기존 봇과 같아야 한다)
    private static readonly ExperimentVersion VersionB0 = new ExperimentVersion("B0", 0, 0);
    private static readonly ExperimentVersion VersionE = new ExperimentVersion("E", 80, 0);
    private static readonly ExperimentVersion VersionU = new ExperimentVersion("U", 0, 4);
    private static readonly ExperimentVersion VersionEU = new ExperimentVersion("EU", 80, 4);
    // Docs/34 최종 후보 A안: 최대 HP 76 + 곱셈 증폭 강화 ×4
    private static readonly ExperimentVersion VersionA76 = new ExperimentVersion("A76", 76, 4);

    /// <summary>버전들을 정해진 순서로 한 번 실행하는 묶음 (folder가 비면 버전 폴더를 바로 root 아래에 둔다)</summary>
    private class ExperimentPass
    {
        public string folder;
        public ExperimentVersion[] versions;

        public ExperimentPass(string folder, params ExperimentVersion[] versions)
        {
            this.folder = folder;
            this.versions = versions;
        }
    }

    /// <summary>버전 하나를 실행한 결과</summary>
    private class VersionRun
    {
        public string passFolder;
        public ExperimentVersion version;
        public int maxHp;              // 실제로 쓴 최대 HP
        public int multiplyUpgrade;    // 실제로 쓴 곱셈 증폭 강화 수치
        public List<StyleResult> styles = new List<StyleResult>();
        public double seconds;

        public string Label
        {
            get { return string.IsNullOrEmpty(passFolder) ? version.name : passFolder + "/" + version.name; }
        }
    }

    [MenuItem("Tools/Math Roguelike/" + ExperimentName + " (20 seeds)")]
    public static void Experiment20Seeds()
    {
        // 정순 B0 → E → U → EU, 이어서 역순 EU → U → E (값이 누적되지 않는지 확인용)
        RunExperiment(20, new[]
        {
            new ExperimentPass("1_Forward", VersionB0, VersionE, VersionU, VersionEU),
            new ExperimentPass("2_Reverse", VersionEU, VersionU, VersionE)
        });
    }

    [MenuItem("Tools/Math Roguelike/" + ExperimentName + " (200 seeds)")]
    public static void Experiment200Seeds()
    {
        RunExperiment(200, new[] { new ExperimentPass("", VersionE, VersionU, VersionEU) });
    }

    // Docs/34: 최종 후보 A76만 시드 1~200, 4조건 (800판). 요약의 기준 ③·④는 Docs/34 기준으로 표시
    [MenuItem("Tools/Math Roguelike/" + ExperimentName + " Candidate A76 (200 seeds)")]
    public static void ExperimentCandidateA76()
    {
        RunExperiment(200, new[] { new ExperimentPass("", VersionA76) }, "_12A_A76", true);
    }

    // rootSuffix: 기록 폴더 이름 끝 (실행시각 + rootSuffix) / docs34Criteria: true면 요약 기준 ③·④를 Docs/34 기준으로 표시
    private static void RunExperiment(int seeds, ExperimentPass[] passes, string rootSuffix = "_12A", bool docs34Criteria = false)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(ExperimentName, "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog(ExperimentName, "MainRun 씬이 없습니다.\n" + ScenePath, "확인");
            return;
        }

        // 1) 실험 전 원래 값 기록. 기대값과 다르면 이전 실험 값이 남아 있을 수 있으므로 멈춘다
        CardData multiply = AssetDatabase.LoadAssetAtPath<CardData>(MultiplyAssetPath);
        if (multiply == null)
        {
            Debug.LogError("[실험] 곱셈 증폭 에셋이 없다: " + MultiplyAssetPath);
            return;
        }
        int originalValue = multiply.value;
        int originalUpgraded = multiply.upgradedValue;
        string originalText = multiply.upgradedFormulaText;
        Debug.Log("[실험] 실험 전 MathMultiply: value " + originalValue + " / upgradedValue " + originalUpgraded
                  + " / upgradedFormulaText " + originalText);
        if (originalValue != ExpectedMultiplyValue || originalUpgraded != ExpectedMultiplyUpgradedValue
            || originalText != ExpectedMultiplyUpgradedText)
        {
            Debug.LogError("[실험] MathMultiply 값이 기대값(" + ExpectedMultiplyValue + " / " + ExpectedMultiplyUpgradedValue + " / "
                           + ExpectedMultiplyUpgradedText + ")과 다르다. 이전 실험 값이 남아 있을 수 있음. 실험을 중단한다.");
            return;
        }
        string assetFile = Path.Combine(Directory.GetParent(Application.dataPath).FullName, MultiplyAssetPath);
        byte[] originalBytes = File.ReadAllBytes(assetFile);   // 끝난 뒤 파일이 그대로인지 바이트로 비교한다

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;   // 사용자가 취소
        }
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        RunManager run = FindInScene<RunManager>(scene);
        RunStatsRecorder recorder = FindInScene<RunStatsRecorder>(scene);
        if (run == null || run.combat == null || run.combat.player == null || recorder == null)
        {
            Debug.LogError("[실험] MainRun 씬에 RunManager 또는 RunStatsRecorder가 없다. Build MainRun Scene을 먼저 실행하자.");
            return;
        }
        int originalMaxHp = run.combat.player.startMaxHp;
        Debug.Log("[실험] 실험 전 MainRun 최대 HP: " + originalMaxHp + " / 시드 1~" + seeds);

        string root = Path.Combine(Application.persistentDataPath, "RunStats_Bot",
                                   System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + rootSuffix);
        List<VersionRun> versionRuns = new List<VersionRun>();
        StringBuilder info = new StringBuilder();   // 실행 중에는 일반 로그가 꺼지므로 모아 두었다가 나중에 출력
        int problems = 0;
        bool finished = true;
        System.Diagnostics.Stopwatch total = System.Diagnostics.Stopwatch.StartNew();

        Random.State oldRandom = Random.state;
        LogType oldFilter = Debug.unityLogger.filterLogType;
        Debug.unityLogger.filterLogType = LogType.Error;
        try
        {
            foreach (ExperimentPass pass in passes)
            {
                foreach (ExperimentVersion version in pass.versions)
                {
                    if (!finished)
                    {
                        break;
                    }

                    // 2) 먼저 원래 값으로 되돌린 뒤 이 버전의 덮어쓰기만 적용한다 (이전 버전 값이 누적되지 않게)
                    RestoreMultiply(multiply, originalValue, originalUpgraded, originalText);
                    if (version.multiplyUpgradeOverride > 0)
                    {
                        multiply.upgradedValue = version.multiplyUpgradeOverride;   // 메모리 값만. 저장하지 않는다
                    }
                    VersionRun vr = new VersionRun();
                    vr.passFolder = pass.folder;
                    vr.version = version;
                    vr.maxHp = version.maxHpOverride > 0 ? version.maxHpOverride : originalMaxHp;
                    vr.multiplyUpgrade = AssetDatabase.LoadAssetAtPath<CardData>(MultiplyAssetPath).upgradedValue;   // 다시 읽어 확인
                    info.Append("[실험] ").Append(vr.Label).Append(" 적용: 곱셈 증폭 강화 ").Append(originalUpgraded)
                        .Append(" → ").Append(vr.multiplyUpgrade).Append(" / 최대 HP ").Append(originalMaxHp)
                        .Append(" → ").Append(vr.maxHp).Append('\n');

                    string versionRoot = string.IsNullOrEmpty(pass.folder)
                        ? Path.Combine(root, version.name)
                        : Path.Combine(root, pass.folder, version.name);
                    foreach (BotStyle style in new[] { BotStyle.Defensive, BotStyle.Aggressive })
                    {
                        StyleResult item = new StyleResult();
                        item.style = style;
                        item.healFolder = Path.Combine(versionRoot, style.ToString(), "Heal");
                        item.upgradeFolder = Path.Combine(versionRoot, style.ToString(), "Upgrade");
                        vr.styles.Add(item);
                    }
                    versionRuns.Add(vr);

                    System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

                    // 자동 점검: 시드 1을 두 번 플레이해서 똑같은지 (기록하지 않음, 기존 봇과 같은 방식)
                    recorder.recordEnabled = false;
                    foreach (StyleResult item in vr.styles)
                    {
                        string first = PlayRun(run, recorder, item.style, 1, true, vr.maxHp).trace.ToString();
                        string second = PlayRun(run, recorder, item.style, 1, true, vr.maxHp).trace.ToString();
                        if (first != second)
                        {
                            problems++;
                            finished = false;
                            Debug.LogError("[실험] " + vr.Label + " 자동 점검 실패: 같은 시드인데 결과가 다르다. 실험을 멈춘다.");
                        }
                    }

                    recorder.recordEnabled = true;
                    foreach (StyleResult item in vr.styles)
                    {
                        finished = finished && PlayCondition(run, recorder, item.style, false, item.healFolder, item.heal, seeds, vr.maxHp);
                        finished = finished && PlayCondition(run, recorder, item.style, true, item.upgradeFolder, item.upgrade, seeds, vr.maxHp);
                    }
                    vr.seconds = watch.Elapsed.TotalSeconds;
                }
            }
        }
        finally
        {
            // 중간에 멈추거나 예외가 나도 항상 원래 값으로 되돌린다
            RestoreMultiply(multiply, originalValue, originalUpgraded, originalText);
            run.combat.player.startMaxHp = originalMaxHp;
            recorder.OnDisable();
            EditorUtility.ClearProgressBar();
            Debug.unityLogger.filterLogType = oldFilter;
            Random.state = oldRandom;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 저장하지 않고 다시 연다
        }
        total.Stop();

        // 3) 복구 검증: 다시 읽은 값이 원래 값과 같은지, 에셋 파일 바이트가 실험 전과 같은지
        CardData check = AssetDatabase.LoadAssetAtPath<CardData>(MultiplyAssetPath);
        bool valuesRestored = check != null && check.value == originalValue && check.upgradedValue == originalUpgraded
                              && check.upgradedFormulaText == originalText;
        bool fileSame = BytesEqual(originalBytes, File.ReadAllBytes(assetFile));
        string verify = "[실험 검증] " + (valuesRestored ? "복구 완료" : "복구 실패") + " (value " + (check != null ? check.value : -1)
                        + " / upgradedValue " + (check != null ? check.upgradedValue : -1) + " / upgradedFormulaText "
                        + (check != null ? check.upgradedFormulaText : "null") + ") / " + (fileSame ? "파일 변경 없음" : "파일이 바뀌었다!");
        if (valuesRestored && fileSame)
        {
            Debug.Log(verify);
        }
        else
        {
            problems++;
            Debug.LogError(verify);
        }

        // 4) 요약
        Debug.Log(info.ToString().TrimEnd('\n'));
        foreach (VersionRun vr in versionRuns)
        {
            problems += PrintVersionSummary(vr, docs34Criteria);
        }
        problems += CompareOrders(versionRuns);

        string ending = "[실험] " + (finished ? "완료" : "중단됨 (여기까지의 기록은 저장됨)") + " - 문제 " + problems
                        + "개, 전체 시간 " + total.Elapsed.TotalSeconds.ToString("0.0") + "초, CSV 위치: " + root;
        if (problems == 0)
        {
            Debug.Log(ending);
        }
        else
        {
            Debug.LogError(ending);
        }
    }

    // 곱셈 증폭 에셋 값을 실험 전 값으로 되돌린다 (메모리만. 저장하지 않는다)
    private static void RestoreMultiply(CardData multiply, int value, int upgradedValue, string upgradedText)
    {
        multiply.value = value;
        multiply.upgradedValue = upgradedValue;
        multiply.upgradedFormulaText = upgradedText;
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

    // 버전 하나의 요약 (기존 형식 + 적용 확인 + Docs/32 Q3 기준 4개). 문제 수를 돌려준다
    // docs34Criteria가 true면 기준 ③·④를 Docs/34 기준으로 표시한다 (①·②는 같음)
    private static int PrintVersionSummary(VersionRun vr, bool docs34Criteria)
    {
        Debug.Log("[실험] ===== " + vr.Label + " (최대 HP " + vr.maxHp + ", 곱셈 증폭 강화 " + vr.multiplyUpgrade + ") - "
                  + vr.seconds.ToString("0.0") + "초 =====");
        int problems = 0;
        StyleResult defensive = null, aggressive = null;
        foreach (StyleResult item in vr.styles)
        {
            string label = vr.Label + " " + StyleName(item.style);
            problems += PrintCondition(label + " 회복만", item.heal, item.healFolder);
            problems += PrintCondition(label + " 강화만", item.upgrade, item.upgradeFolder);
            problems += PrintPairs(label, item.heal, item.upgrade);
            if (item.style == BotStyle.Defensive) defensive = item;
            else aggressive = item;
        }

        // 적용 확인: CSV의 MaxHp 값, 곱셈 증폭 휴식 강화 값, 휴식 회복량 최대값
        SortedSet<string> maxHps = new SortedSet<string>();
        SortedSet<string> multiplyUpgrades = new SortedSet<string>();
        int maxHeal = -1;
        foreach (StyleResult item in vr.styles)
        {
            ReadAppliedValues(item.healFolder, maxHps, multiplyUpgrades, ref maxHeal);
            ReadAppliedValues(item.upgradeFolder, maxHps, multiplyUpgrades, ref maxHeal);
        }
        Debug.Log("[실험] " + vr.Label + " 적용 확인 (CSV): MaxHp {" + string.Join(", ", maxHps) + "} / 곱셈 증폭 휴식 강화 {"
                  + string.Join(", ", multiplyUpgrades) + "} / 휴식 회복량 최대 " + (maxHeal >= 0 ? maxHeal.ToString() : "N/A"));

        // Docs/32 Q3 기준 (참고용. 최종 판단은 채팅 분석)
        if (defensive != null && aggressive != null)
        {
            float aggHeal = ClearRate(aggressive.heal);
            float defHeal = ClearRate(defensive.heal);
            float defUpgrade = ClearRate(defensive.upgrade);
            int defUpgradeClears = CountCleared(defensive.upgrade);
            int aggUpgradeClears = CountCleared(aggressive.upgrade);
            Debug.Log("[실험] " + vr.Label + " 기준① 공격형 회복만 클리어율 " + aggHeal.ToString("0.0") + "% (≥ 75%) → "
                      + PassText(aggHeal >= 75f));
            Debug.Log("[실험] " + vr.Label + " 기준② 수비형 회복만 클리어율 " + defHeal.ToString("0.0") + "% (≤ 95%) → "
                      + PassText(defHeal <= 95f));
            if (docs34Criteria)
            {
                // Docs/34: 기존 15%p 기준은 이번 후보가 충족하지 못해 20%p로 변경됨
                Debug.Log("[실험] " + vr.Label + " 기준③ 수비형 회복만/강화만 차이 " + Mathf.Abs(defHeal - defUpgrade).ToString("0.0")
                          + "%p (회복 " + defHeal.ToString("0.0") + "% / 강화 " + defUpgrade.ToString("0.0") + "%, ≤ 20%p, Docs/34) → "
                          + PassText(Mathf.Abs(defHeal - defUpgrade) <= 20f));
                // Docs/34: 같은 시드에서 강화만 승리 + 회복만 패배한 판이 1판 이상
                int defUpgradeOnly = CountUpgradeOnlyWins(defensive.heal, defensive.upgrade);
                int aggUpgradeOnly = CountUpgradeOnlyWins(aggressive.heal, aggressive.upgrade);
                Debug.Log("[실험] " + vr.Label + " 기준④ 같은 시드 강화만 승·회복만 패 " + (defUpgradeOnly + aggUpgradeOnly) + "판 (수비형 "
                          + defUpgradeOnly + " / 공격형 " + aggUpgradeOnly + ", ≥ 1판, Docs/34) → "
                          + PassText(defUpgradeOnly + aggUpgradeOnly >= 1));
                return problems;
            }
            Debug.Log("[실험] " + vr.Label + " 기준③ 수비형 회복만/강화만 차이 " + Mathf.Abs(defHeal - defUpgrade).ToString("0.0")
                      + "%p (회복 " + defHeal.ToString("0.0") + "% / 강화 " + defUpgrade.ToString("0.0") + "%, ≤ 15%p) → "
                      + PassText(Mathf.Abs(defHeal - defUpgrade) <= 15f));
            Debug.Log("[실험] " + vr.Label + " 기준④ 강화만 클리어 " + (defUpgradeClears + aggUpgradeClears) + "회 (수비형 "
                      + defUpgradeClears + " / 공격형 " + aggUpgradeClears + ", ≥ 1회) → "
                      + PassText(defUpgradeClears + aggUpgradeClears >= 1));
        }
        return problems;
    }

    // 같은 시드(같은 순번)에서 강화만 클리어하고 회복만 실패한 판 수 (휴식 전에 끝난 판은 두 조건이 같아서 저절로 빠진다)
    private static int CountUpgradeOnlyWins(List<RunResult> heal, List<RunResult> upgrade)
    {
        int count = 0;
        for (int i = 0; i < Mathf.Min(heal.Count, upgrade.Count); i++)
        {
            if (upgrade[i].cleared && !heal[i].cleared)
            {
                count++;
            }
        }
        return count;
    }

    // 한 폴더의 CSV에서 적용 확인용 값을 모은다. RunSummary 줄의 MaxHp(6번째 칸), Choice 줄의 휴식 강화·회복 값
    private static void ReadAppliedValues(string folder, SortedSet<string> maxHps, SortedSet<string> multiplyUpgrades, ref int maxHeal)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }
        foreach (string path in Directory.GetFiles(folder, "*.csv"))
        {
            foreach (string line in File.ReadAllLines(path))
            {
                string[] cells = line.Split(',');
                if (cells[0] == "RunSummary" && cells.Length > 5)
                {
                    maxHps.Add(cells[5]);
                }
                else if (cells[0] == "Choice" && cells.Length > 5)
                {
                    int heal;
                    if (cells[3] == "RestUpgrade" && cells[4] == MultiplyCardName)
                    {
                        multiplyUpgrades.Add(cells[5]);
                    }
                    else if (cells[3] == "RestHeal" && int.TryParse(cells[5], out heal))
                    {
                        maxHeal = Mathf.Max(maxHeal, heal);
                    }
                }
            }
        }
    }

    // 20 seeds 메뉴: 정순과 역순에서 같은 버전을 같은 시드끼리 비교 (전체 플레이 기록·최종 결과). 문제 수를 돌려준다
    private static int CompareOrders(List<VersionRun> versionRuns)
    {
        int problems = 0;
        for (int a = 0; a < versionRuns.Count; a++)
        {
            for (int b = a + 1; b < versionRuns.Count; b++)
            {
                VersionRun first = versionRuns[a];
                VersionRun second = versionRuns[b];
                if (first.version != second.version || first.passFolder == second.passFolder)
                {
                    continue;
                }
                int compared = 0, different = 0;
                for (int s = 0; s < Mathf.Min(first.styles.Count, second.styles.Count); s++)
                {
                    different += CompareTraces(first.Label, first.styles[s].heal, second.styles[s].heal, ref compared);
                    different += CompareTraces(first.Label, first.styles[s].upgrade, second.styles[s].upgrade, ref compared);
                }
                string text = "[실험 검증] 순서 비교 " + first.Label + " vs " + second.Label + ": " + compared + "판 중 불일치 " + different;
                if (different == 0 && compared > 0)
                {
                    Debug.Log(text);
                }
                else
                {
                    problems += Mathf.Max(1, different);
                    Debug.LogError(text);
                }
            }
        }
        return problems;
    }

    private static int CompareTraces(string label, List<RunResult> a, List<RunResult> b, ref int compared)
    {
        int different = 0;
        if (a.Count != b.Count)
        {
            different++;
            Debug.LogError("[실험 검증] " + label + ": 판 수가 다르다 (" + a.Count + " / " + b.Count + ")");
        }
        for (int i = 0; i < Mathf.Min(a.Count, b.Count); i++)
        {
            compared++;
            if (a[i].trace.ToString() != b[i].trace.ToString())
            {
                different++;
                Debug.LogError("[실험 검증] " + label + " 시드 " + a[i].seed + ": 실행 순서에 따라 결과가 다르다.");
            }
        }
        return different;
    }

    private static float ClearRate(List<RunResult> results)
    {
        return results.Count > 0 ? CountCleared(results) * 100f / results.Count : 0f;
    }

    private static int CountCleared(List<RunResult> results)
    {
        int cleared = 0;
        foreach (RunResult result in results)
        {
            if (result.cleared)
            {
                cleared++;
            }
        }
        return cleared;
    }

    private static string PassText(bool pass)
    {
        return pass ? "통과 (참고용)" : "미통과 (참고용)";
    }

    // ---------------------------------------------------------------
    // Phase 13-C 맵 경로 봇 (Docs/44 메시지 2: 13-C 측정 목적에 한정한 예외)
    // MainRun 맵에서 정해진 경로의 노드를 차례로 고른다. 카드·막기·보상·휴식·강화 판단과 시드는 기존 봇과 같다.
    // 기존 직선 봇(Auto Play (Bot))은 A76 기준선 재현용으로 그대로 둔다.
    // ---------------------------------------------------------------

    private const string MapRoutesName = "Auto Play Map Routes (Phase 13-C)";
    private const string MainRunMapPath = "Assets/_Project/Data/Maps/MainRun_Zone1.asset";

    // 노드 id는 MainRun_Zone1.asset 값: 0 시작 → 1 일반(위쪽) / 2 엘리트(아래쪽) → 3 휴식 → 4 보스
    private static readonly int[] UpperRoute = { 0, 1, 3, 4 };
    private static readonly int[] LowerRoute = { 0, 2, 3, 4 };

    // A76 기본 봇(회복만)의 전투 구간별 평균 턴 (Docs/44 메시지 1: 시작 / 일반·엘리트 / 보스)
    private static readonly float[] DefensiveBaseTurns = { 13.8f, 11.8f, 10.1f };
    private static readonly float[] AggressiveBaseTurns = { 9.1f, 8.3f, 7.6f };

    /// <summary>경로 하나의 기록</summary>
    private class RouteResult
    {
        public string name;       // 폴더 이름 (Upper / Lower)
        public string label;      // 로그 이름 (위쪽 / 아래쪽)
        public int[] route;
        public List<StyleResult> styles = new List<StyleResult>();
    }

    [MenuItem("Tools/Math Roguelike/" + MapRoutesName)]
    public static void AutoPlayMapRoutes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(MapRoutesName, "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog(MapRoutesName, "MainRun 씬이 없습니다.\n" + ScenePath, "확인");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;   // 사용자가 취소
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        RunManager run = FindInScene<RunManager>(scene);
        RunStatsRecorder recorder = FindInScene<RunStatsRecorder>(scene);
        if (run == null || run.combat == null || run.combat.player == null || recorder == null)
        {
            Debug.LogError("[봇 13-C] MainRun 씬에 RunManager 또는 RunStatsRecorder가 없다. Build MainRun Scene을 먼저 실행하자.");
            return;
        }

        // 사전 확인: 씬의 맵이 MainRun_Zone1이고, 경로의 전투 노드에 적 조합이 들어 있는지 (기본 구성으로 잘못 측정하지 않게)
        MapData map = AssetDatabase.LoadAssetAtPath<MapData>(MainRunMapPath);
        if (map == null || run.zones == null || run.zones.Count != 1 || run.zones[0] != map)
        {
            Debug.LogError("[봇 13-C] MainRun 씬의 맵이 " + MainRunMapPath + " 한 구역이 아니다. 측정하지 않는다.");
            return;
        }
        RouteResult upper = new RouteResult { name = "Upper", label = "위쪽", route = UpperRoute };
        RouteResult lower = new RouteResult { name = "Lower", label = "아래쪽", route = LowerRoute };
        List<RouteResult> routes = new List<RouteResult> { upper, lower };
        StringBuilder routeInfo = new StringBuilder();
        foreach (RouteResult item in routes)
        {
            routeInfo.Append("[봇 13-C] ").Append(item.label).Append(" 경로:");
            foreach (int id in item.route)
            {
                MapNode node = map.GetNode(id);
                if (node == null)
                {
                    Debug.LogError("[봇 13-C] 경로의 노드 " + id + "이(가) 맵에 없다. 측정하지 않는다.");
                    return;
                }
                bool battle = node.type == MapNodeType.Battle || node.type == MapNodeType.Elite || node.type == MapNodeType.Boss;
                if (battle && (node.enemies == null || node.enemies.Count == 0))
                {
                    Debug.LogError("[봇 13-C] 전투 노드 " + id + "에 적 조합이 없다. Apply MainRun Encounters (Phase 13)를 먼저 실행하자.");
                    return;
                }
                routeInfo.Append(' ').Append(id).Append(' ').Append(node.type).Append('[').Append(NodeEnemiesText(node)).Append(']');
            }
            routeInfo.Append('\n');
        }

        string root = Path.Combine(Application.persistentDataPath, "RunStats_Bot",
                                   System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_13C");
        foreach (RouteResult item in routes)
        {
            foreach (BotStyle style in new[] { BotStyle.Defensive, BotStyle.Aggressive })
            {
                StyleResult sr = new StyleResult();
                sr.style = style;
                sr.healFolder = Path.Combine(root, item.name, style.ToString(), "Heal");
                sr.upgradeFolder = Path.Combine(root, item.name, style.ToString(), "Upgrade");
                item.styles.Add(sr);
            }
        }

        bool sameTwice = true;
        bool finished = true;
        int startMaxHp = run.combat.player.startMaxHp;   // 씬에 있는 원래 값 그대로
        System.Diagnostics.Stopwatch total = System.Diagnostics.Stopwatch.StartNew();

        Random.State oldRandom = Random.state;
        LogType oldFilter = Debug.unityLogger.filterLogType;
        Debug.unityLogger.filterLogType = LogType.Error;   // 실행 중에는 에러만 표시
        try
        {
            // 자동 점검: 경로·성향마다 시드 1을 두 번 플레이해서 똑같은지 (기록하지 않음)
            recorder.recordEnabled = false;
            foreach (RouteResult item in routes)
            {
                foreach (StyleResult sr in item.styles)
                {
                    string first = PlayRun(run, recorder, sr.style, 1, true, startMaxHp, item.route).trace.ToString();
                    string second = PlayRun(run, recorder, sr.style, 1, true, startMaxHp, item.route).trace.ToString();
                    sameTwice = sameTwice && first == second;
                }
            }

            if (sameTwice)
            {
                recorder.recordEnabled = true;
                foreach (RouteResult item in routes)
                {
                    foreach (StyleResult sr in item.styles)
                    {
                        finished = finished && PlayCondition(run, recorder, sr.style, false, sr.healFolder, sr.heal, RunsPerCondition, startMaxHp, item.route);
                        finished = finished && PlayCondition(run, recorder, sr.style, true, sr.upgradeFolder, sr.upgrade, RunsPerCondition, startMaxHp, item.route);
                    }
                }
            }
        }
        finally
        {
            // 중간에 오류가 나도 항상 원래대로 되돌린다
            recorder.OnDisable();
            EditorUtility.ClearProgressBar();
            Debug.unityLogger.filterLogType = oldFilter;
            Random.state = oldRandom;
            run.forceLinearMode = false;   // 런타임 전용 값. 씬을 다시 열면 어차피 사라진다
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 저장하지 않고 다시 연다
        }
        total.Stop();

        if (!sameTwice)
        {
            Debug.LogError("[봇 13-C] 자동 점검 실패: 같은 시드인데 결과가 다르다. 비교할 수 없어서 시작하지 않았다.");
            return;
        }

        Debug.Log(routeInfo.ToString().TrimEnd('\n'));
        int problems = 0;
        foreach (RouteResult item in routes)
        {
            problems += PrintRouteSummary(item);
        }
        PrintCombinedClearRates(routes);

        string ending = "[봇 13-C] " + (finished ? "완료" : "사용자가 취소함 (여기까지의 기록은 저장됨)") + " - 문제 " + problems
                        + "개, 전체 시간 " + total.Elapsed.TotalSeconds.ToString("0.0") + "초, CSV 위치: " + root;
        if (problems == 0)
        {
            Debug.Log(ending);
        }
        else
        {
            Debug.LogError(ending);
        }
    }

    // 노드의 적 조합 글 (예: "슬라임+분노버섯 0/0")
    private static string NodeEnemiesText(MapNode node)
    {
        if (node.enemies == null || node.enemies.Count == 0)
        {
            return "-";
        }
        List<string> names = new List<string>();
        List<string> starts = new List<string>();
        for (int i = 0; i < node.enemies.Count; i++)
        {
            names.Add(node.enemies[i] != null ? node.enemies[i].enemyName : "null");
            starts.Add(node.enemyStartIndices != null && i < node.enemyStartIndices.Count ? node.enemyStartIndices[i].ToString() : "0");
        }
        return string.Join("+", names) + " " + string.Join("/", starts);
    }

    // 경로 하나의 요약 (경로끼리 합치지 않고 따로 판정). 문제 수를 돌려준다
    private static int PrintRouteSummary(RouteResult item)
    {
        Debug.Log("[봇 13-C] ===== " + item.label + " 경로 (" + item.name + ": " + string.Join(" → ", item.route) + ") =====");
        int problems = 0;
        StyleResult defensive = null, aggressive = null;
        foreach (StyleResult sr in item.styles)
        {
            string label = item.label + " " + StyleName(sr.style);
            problems += PrintCondition(label + " 회복만", sr.heal, sr.healFolder);
            problems += PrintCondition(label + " 강화만", sr.upgrade, sr.upgradeFolder);
            problems += PrintPairs(label, sr.heal, sr.upgrade);
            float[] baseTurns = sr.style == BotStyle.Defensive ? DefensiveBaseTurns : AggressiveBaseTurns;
            PrintBattleTurns(label + " 회복만", sr.healFolder, baseTurns);
            PrintBattleTurns(label + " 강화만", sr.upgradeFolder, baseTurns);
            if (sr.style == BotStyle.Defensive) defensive = sr;
            else aggressive = sr;
        }

        // 12-A 기준 (참고용 판정. 해석·조정은 채팅 분석)
        if (defensive != null && aggressive != null)
        {
            float aggHeal = ClearRate(aggressive.heal);
            float defHeal = ClearRate(defensive.heal);
            float defUpgrade = ClearRate(defensive.upgrade);
            Debug.Log("[봇 13-C] " + item.label + " 기준① 공격형 회복만 클리어율 " + aggHeal.ToString("0.0") + "% (≥ 75%) → "
                      + PassText(aggHeal >= 75f));
            Debug.Log("[봇 13-C] " + item.label + " 기준② 수비형 회복만 클리어율 " + defHeal.ToString("0.0") + "% (≤ 95%) → "
                      + PassText(defHeal <= 95f));
            Debug.Log("[봇 13-C] " + item.label + " 기준③ 수비형 회복만/강화만 차이 " + Mathf.Abs(defHeal - defUpgrade).ToString("0.0")
                      + "%p (회복 " + defHeal.ToString("0.0") + "% / 강화 " + defUpgrade.ToString("0.0") + "%, ≤ 20%p) → "
                      + PassText(Mathf.Abs(defHeal - defUpgrade) <= 20f));
        }
        return problems;
    }

    // 전투 구간별(1·2·3) 평균 턴을 CSV의 Battle 줄로 계산해 A76 기준값과 나란히 보여 준다.
    // 그 전투를 치른 판 전체(패배 포함)의 평균. 기준값은 A76 회복만 봇 기준이다
    private static void PrintBattleTurns(string label, string folder, float[] baseTurns)
    {
        int[] played = new int[3];
        int[] defeats = new int[3];
        int[] turns = new int[3];
        List<SortedSet<string>> enemies = new List<SortedSet<string>> { new SortedSet<string>(), new SortedSet<string>(), new SortedSet<string>() };
        if (Directory.Exists(folder))
        {
            foreach (string path in Directory.GetFiles(folder, "*.csv"))
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] cells = line.Split(',');
                    int number, turnCount;
                    if (cells[0] != "Battle" || cells.Length < 16 || !int.TryParse(cells[2], out number)
                        || !int.TryParse(cells[5], out turnCount) || number < 1 || number > 3)
                    {
                        continue;
                    }
                    played[number - 1]++;
                    turns[number - 1] += turnCount;
                    enemies[number - 1].Add(cells[3]);
                    if (cells[cells.Length - 1] == "Defeat")
                    {
                        defeats[number - 1]++;
                    }
                }
            }
        }

        StringBuilder text = new StringBuilder();
        text.Append("[봇 13-C] ").Append(label).Append(" 전투 구간별 평균 턴 (A76 기준 대비):");
        for (int i = 0; i < 3; i++)
        {
            text.Append("\n  전투 ").Append(i + 1).Append(" [").Append(string.Join(", ", enemies[i])).Append("] 치른 판 ")
                .Append(played[i]).Append(" / 패배 ").Append(defeats[i]).Append(" / 평균 ").Append(Average(turns[i], played[i]))
                .Append(" (기준 ").Append(baseTurns[i].ToString("0.0"));
            if (played[i] > 0)
            {
                float diff = (float)turns[i] / played[i] - baseTurns[i];
                text.Append(", 차이 ").Append(diff >= 0 ? "+" : "").Append(diff.ToString("0.0"));
            }
            text.Append(')');
        }
        Debug.Log(text.ToString());
    }

    // 참고용: 두 경로를 합친 조건별 클리어율 (판정에는 쓰지 않는다)
    private static void PrintCombinedClearRates(List<RouteResult> routes)
    {
        StringBuilder text = new StringBuilder("[봇 13-C] 참고용 두 경로 합산 클리어율 (판정에 쓰지 않음):");
        foreach (BotStyle style in new[] { BotStyle.Defensive, BotStyle.Aggressive })
        {
            List<RunResult> heal = new List<RunResult>();
            List<RunResult> upgrade = new List<RunResult>();
            foreach (RouteResult item in routes)
            {
                foreach (StyleResult sr in item.styles)
                {
                    if (sr.style == style)
                    {
                        heal.AddRange(sr.heal);
                        upgrade.AddRange(sr.upgrade);
                    }
                }
            }
            text.Append(' ').Append(StyleName(style)).Append(" 회복만 ").Append(CountCleared(heal)).Append('/').Append(heal.Count)
                .Append(" (").Append(ClearRate(heal).ToString("0.0")).Append("%), 강화만 ").Append(CountCleared(upgrade)).Append('/')
                .Append(upgrade.Count).Append(" (").Append(ClearRate(upgrade).ToString("0.0")).Append("%) /");
        }
        Debug.Log(text.ToString().TrimEnd('/', ' '));
    }

    // ---------------------------------------------------------------
    // Phase 13-C 2차 (Docs/46): 봇 적 수치 런타임 덮어쓰기 + T1/T2 후보 측정
    // 갑각벌레·분노버섯·주술사의 최대 HP와 패턴 "수치"만 실행 중 메모리에서 바꾼다 (12-A 곱셈 증폭 실험과 같은 방식).
    // 저장(SetDirty·SaveAssets)하지 않고, 끝나면(예외·취소 포함) 항상 원래 값으로 되돌린 뒤 파일이 그대로인지 확인한다.
    // 행동 순서·종류·효과 종류·지속시간은 건드리지 않는다. 슬라임·맵·시작 위치도 그대로다.
    // 맵 경로·봇 판단·시드는 13-C 1차 메뉴와 같다 (PlayCondition·PlayRun을 그대로 부른다).
    // ---------------------------------------------------------------

    private const string CandidatesName = "Auto Play Map Routes 13-C Candidates (T1, T2)";
    private const string FirstMeasureFolder = "20261214_235624_13C";   // 1차 측정 기록 폴더 (읽기만 한다)
    private const int CheckSeeds = 20;                                  // 덮어쓰기 없음(B0)으로 1차와 비교할 시드 수

    private const string ShellBeetlePath = "Assets/_Project/Data/Enemies/ShellBeetle.asset";
    private const string RageMushroomPath = "Assets/_Project/Data/Enemies/RageMushroom.asset";
    private const string ShamanPath = "Assets/_Project/Data/Enemies/Shaman.asset";

    /// <summary>적 한 종류의 덮어쓸 값: 최대 HP + 패턴 수치 (패턴 순서대로)</summary>
    internal class EnemyStatSet
    {
        public string assetPath;
        public string label;
        public int hp;
        public int[] values;

        public EnemyStatSet(string assetPath, string label, int hp, params int[] values)
        {
            this.assetPath = assetPath;
            this.label = label;
            this.hp = hp;
            this.values = values;
        }
    }

    /// <summary>적 수치 버전 하나 (적 3종의 값 묶음). 3종 순서는 OriginalEnemyStats와 같다</summary>
    internal class EnemyVersion
    {
        public string name;
        public EnemyStatSet[] sets;

        public EnemyVersion(string name, params EnemyStatSet[] sets)
        {
            this.name = name;
            this.sets = sets;
        }
    }

    // 원래 값 (Docs/43). 실험 전 에셋 값이 이것과 다르면 이전 실험 값이 남은 것으로 보고 멈춘다
    // Phase 13-D (Docs/53) 이후 정식 에셋은 T1b다. 이 값은 13-B 실험 기준 기록용으로 남겨 두며,
    // 이 값을 전제로 하는 실험 메뉴(2차 T1/T2, 3차 T1a/T1b, 13-D 강화 대상 고정)는 시작 전 확인에서 아무것도 바꾸지 않고 멈춘다
    // 갑각벌레 [방어, 공격, 방어, 공격] / 분노버섯 [공격, 자기 강화, 공격, 공격] / 주술사 [아군 강화, 공격, 아군 회복]
    internal static readonly EnemyStatSet[] OriginalEnemyStats =
    {
        new EnemyStatSet(ShellBeetlePath, "갑각벌레", 34, 14, 6, 14, 12),
        new EnemyStatSet(RageMushroomPath, "분노버섯", 28, 5, 3, 5, 5),
        new EnemyStatSet(ShamanPath, "주술사", 26, 2, 4, 6)
    };

    // B0 = 덮어쓰기 없음 (1차 측정과 같아야 한다. 20시드 확인용)
    private static readonly EnemyVersion EnemyVersionB0 = new EnemyVersion("B0", OriginalEnemyStats);

    // T1 중간 후보 (Docs/46)
    private static readonly EnemyVersion EnemyVersionT1 = new EnemyVersion("T1",
        new EnemyStatSet(ShellBeetlePath, "갑각벌레", 40, 14, 9, 14, 16),
        new EnemyStatSet(RageMushroomPath, "분노버섯", 34, 7, 3, 7, 7),
        new EnemyStatSet(ShamanPath, "주술사", 30, 3, 7, 6));

    // T2 강함 후보 (Docs/46)
    private static readonly EnemyVersion EnemyVersionT2 = new EnemyVersion("T2",
        new EnemyStatSet(ShellBeetlePath, "갑각벌레", 44, 14, 11, 14, 18),
        new EnemyStatSet(RageMushroomPath, "분노버섯", 38, 8, 4, 8, 8),
        new EnemyStatSet(ShamanPath, "주술사", 32, 4, 9, 8));

    // Phase 13-C 3차 (Docs/48): T1a·T1b 측정 메뉴 (흐름은 2차와 같고 판정만 Docs/48 방식)
    private const string CandidatesName3 = "Auto Play Map Routes 13-C Candidates (T1a, T1b)";

    // T1a = T1 + 분노버섯 공격 7 → 8 (Docs/48)
    private static readonly EnemyVersion EnemyVersionT1a = new EnemyVersion("T1a",
        new EnemyStatSet(ShellBeetlePath, "갑각벌레", 40, 14, 9, 14, 16),
        new EnemyStatSet(RageMushroomPath, "분노버섯", 34, 8, 3, 8, 8),
        new EnemyStatSet(ShamanPath, "주술사", 30, 3, 7, 6));

    // T1b = T1a + 갑각벌레 HP 40 → 37 (Docs/48)
    internal static readonly EnemyVersion EnemyVersionT1b = new EnemyVersion("T1b",
        new EnemyStatSet(ShellBeetlePath, "갑각벌레", 37, 14, 9, 14, 16),
        new EnemyStatSet(RageMushroomPath, "분노버섯", 34, 8, 3, 8, 8),
        new EnemyStatSet(ShamanPath, "주술사", 30, 3, 7, 6));

    /// <summary>버전 하나를 실행한 결과 (위쪽·아래쪽 경로)</summary>
    private class CandidateRun
    {
        public EnemyVersion version;
        public int seeds;
        public List<RouteResult> routes = new List<RouteResult>();
        public double seconds;
    }

    /// <summary>CSV에서 모은 전투 구간 하나(전투 1·2·3)의 값</summary>
    private class BattleStats
    {
        public int played;     // 치른 판
        public int defeats;    // 패배
        public int turns;      // 턴 합
        public int lossAll;    // HP 손실 합 (전체)
        public int wins;       // 이긴 판
        public int lossWins;   // HP 손실 합 (이긴 전투만)
        public int dealtMin = int.MaxValue;   // 이긴 전투의 DealtHp 최소 (적 최대 HP 합 확인용)
        public int dealtMax = int.MinValue;
        public SortedSet<string> enemies = new SortedSet<string>();
    }

    [MenuItem("Tools/Math Roguelike/" + CandidatesName)]
    public static void AutoPlayMapRouteCandidates()
    {
        // 2차 (Docs/46): T1·T2, 폴더 _13C2, 로그 [13-C2], 2차 판정, 바탕화면 복사 없음
        RunCandidateMeasure(CandidatesName, new[] { EnemyVersionT1, EnemyVersionT2 }, "_13C2", "13-C2", false, null);
    }

    [MenuItem("Tools/Math Roguelike/" + CandidatesName3)]
    public static void AutoPlayMapRouteCandidates3()
    {
        // 3차 (Docs/48): T1a·T1b, 폴더 _13C3, 로그 [13-C3], Docs/48 판정, 바탕화면에 요약 복사
        RunCandidateMeasure(CandidatesName3, new[] { EnemyVersionT1a, EnemyVersionT1b }, "_13C3", "13-C3", true, "13C3_summary.txt");
    }

    // 후보 측정 공용 흐름 (2차·3차 메뉴가 같이 쓴다).
    // menuName = 대화상자 제목 / candidates = B0 뒤에 측정할 후보들 / rootSuffix = 결과 폴더 이름 끝
    // tag = 로그 머리말 ("13-C2" → [실험 13-C2]·[봇 13-C2]) / docs48Criteria = true면 Docs/48 판정 / desktopCopyName = 바탕화면 복사 파일 이름 (null이면 복사 안 함)
    private static void RunCandidateMeasure(string menuName, EnemyVersion[] candidates, string rootSuffix, string tag,
                                            bool docs48Criteria, string desktopCopyName)
    {
        string exp = "[실험 " + tag + "] ";
        string bot = "[봇 " + tag + "] ";
        List<string> candidateNames = new List<string>();
        foreach (EnemyVersion v in candidates)
        {
            candidateNames.Add(v.name);
        }
        string namesText = string.Join("·", candidateNames);   // 2차는 "T1·T2"

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(menuName, "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog(menuName, "MainRun 씬이 없습니다.\n" + ScenePath, "확인");
            return;
        }

        // 1) 실험 전 원래 값 기록. Docs/43 값과 다르면 이전 실험 값이 남아 있을 수 있으므로 멈춘다
        string projectFolder = Directory.GetParent(Application.dataPath).FullName;
        EnemyData[] enemies = new EnemyData[OriginalEnemyStats.Length];
        byte[][] originalBytes = new byte[OriginalEnemyStats.Length][];
        for (int i = 0; i < OriginalEnemyStats.Length; i++)
        {
            EnemyStatSet original = OriginalEnemyStats[i];
            EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(original.assetPath);
            if (data == null)
            {
                Debug.LogError(exp + "적 에셋이 없다: " + original.assetPath);
                return;
            }
            Debug.Log(exp + "실험 전 " + original.label + ": HP " + data.maxHp + ", 수치 " + PatternText(data));
            if (!StatsEqual(data, original))
            {
                Debug.LogError(exp + "" + original.label + " 값이 원래 값(HP " + original.hp + ", 수치 " + ValuesText(original.values)
                               + ")과 다르다. 이전 실험 값이 남아 있을 수 있음. 실험을 중단한다.");
                return;
            }
            enemies[i] = data;
            originalBytes[i] = File.ReadAllBytes(Path.Combine(projectFolder, original.assetPath));   // 끝난 뒤 바이트로 비교한다
        }

        string firstRoot = Path.Combine(Application.persistentDataPath, "RunStats_Bot", FirstMeasureFolder);
        if (!Directory.Exists(firstRoot))
        {
            Debug.LogError(exp + "1차 측정 기록 폴더가 없다: " + firstRoot + " (20시드 비교를 할 수 없어서 시작하지 않는다)");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;   // 사용자가 취소
        }
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        RunManager run = FindInScene<RunManager>(scene);
        RunStatsRecorder recorder = FindInScene<RunStatsRecorder>(scene);
        if (run == null || run.combat == null || run.combat.player == null || recorder == null)
        {
            Debug.LogError(exp + "MainRun 씬에 RunManager 또는 RunStatsRecorder가 없다. Build MainRun Scene을 먼저 실행하자.");
            return;
        }

        // 2) 사전 확인: 1차와 같은 맵·경로·적 조합인지, 맵 노드의 적이 방금 읽은 에셋과 같은 객체인지
        MapData map = AssetDatabase.LoadAssetAtPath<MapData>(MainRunMapPath);
        if (!CheckCandidateMap(map, run, enemies, tag))
        {
            return;
        }

        string root = Path.Combine(Application.persistentDataPath, "RunStats_Bot",
                                   System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + rootSuffix);
        List<CandidateRun> candidateRuns = new List<CandidateRun>();
        StringBuilder info = new StringBuilder();   // 실행 중에는 일반 로그가 꺼지므로 모아 두었다가 나중에 출력
        int problems = 0;
        bool finished = true;       // 사용자가 취소하거나 점검에 실패하면 false
        bool firstMatched = false;  // B0 20시드가 1차와 일치했는지
        int startMaxHp = run.combat.player.startMaxHp;   // 씬에 있는 원래 값 그대로 (A76)
        System.Diagnostics.Stopwatch total = System.Diagnostics.Stopwatch.StartNew();

        Random.State oldRandom = Random.state;
        LogType oldFilter = Debug.unityLogger.filterLogType;
        Debug.unityLogger.filterLogType = LogType.Error;   // 실행 중에는 에러만 표시
        try
        {
            foreach (EnemyVersion version in AllVersions(candidates))
            {
                if (!finished)
                {
                    break;
                }

                // 3) 먼저 원래 값으로 되돌린 뒤 이 버전 값만 적용한다 (이전 버전 값이 누적되지 않게. 메모리 값만, 저장하지 않는다)
                ApplyEnemyStats(enemies, OriginalEnemyStats);
                ApplyEnemyStats(enemies, version.sets);
                info.Append(exp).Append(version.name).Append(" 적용:");
                for (int i = 0; i < OriginalEnemyStats.Length; i++)
                {
                    EnemyData check = AssetDatabase.LoadAssetAtPath<EnemyData>(OriginalEnemyStats[i].assetPath);   // 다시 읽어 확인
                    info.Append(i == 0 ? " " : " / ").Append(OriginalEnemyStats[i].label).Append(" HP ").Append(OriginalEnemyStats[i].hp)
                        .Append(" → ").Append(check.maxHp).Append(", 수치 ").Append(ValuesText(OriginalEnemyStats[i].values))
                        .Append(" → ").Append(PatternText(check));
                    if (!StatsEqual(check, version.sets[i]))
                    {
                        problems++;
                        finished = false;
                        Debug.LogError(exp + "" + version.name + " 적용 실패: " + OriginalEnemyStats[i].label + " 다시 읽은 값이 다르다. 실험을 멈춘다.");
                    }
                }
                info.Append('\n');
                if (!finished)
                {
                    break;
                }

                CandidateRun cr = new CandidateRun();
                cr.version = version;
                bool isCheck = version == EnemyVersionB0;
                cr.seeds = isCheck ? CheckSeeds : RunsPerCondition;
                cr.routes = MakeCandidateRoutes(Path.Combine(root, isCheck ? "B0_20seeds" : version.name));
                candidateRuns.Add(cr);
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

                // 자동 점검: 경로·성향마다 시드 1을 두 번 플레이해서 똑같은지 (기록하지 않음, 기존 봇과 같은 방식)
                recorder.recordEnabled = false;
                foreach (RouteResult item in cr.routes)
                {
                    foreach (StyleResult sr in item.styles)
                    {
                        string first = PlayRun(run, recorder, sr.style, 1, true, startMaxHp, item.route).trace.ToString();
                        string second = PlayRun(run, recorder, sr.style, 1, true, startMaxHp, item.route).trace.ToString();
                        if (first != second)
                        {
                            problems++;
                            finished = false;
                            Debug.LogError(exp + "" + version.name + " " + item.label + " " + StyleName(sr.style)
                                           + " 자동 점검 실패: 같은 시드인데 결과가 다르다. 실험을 멈춘다.");
                        }
                    }
                }
                if (!finished)
                {
                    break;
                }

                recorder.recordEnabled = true;
                foreach (RouteResult item in cr.routes)
                {
                    foreach (StyleResult sr in item.styles)
                    {
                        finished = finished && PlayCondition(run, recorder, sr.style, false, sr.healFolder, sr.heal, cr.seeds, startMaxHp, item.route);
                        finished = finished && PlayCondition(run, recorder, sr.style, true, sr.upgradeFolder, sr.upgrade, cr.seeds, startMaxHp, item.route);
                    }
                }
                cr.seconds = watch.Elapsed.TotalSeconds;

                // B0: 1차 측정의 시드 1~20과 판별 결과·최종 HP 비교. 다르면 후보들을 실행하지 않는다
                if (isCheck && finished)
                {
                    int compared, different;
                    CompareWithFirstMeasure(cr, firstRoot, out compared, out different, tag);
                    string text = exp + "B0 20시드 1차 측정 비교 (" + FirstMeasureFolder + ", 판별 결과·최종 HP): "
                                  + compared + "판 중 불일치 " + different;
                    if (different == 0 && compared == 2 * 4 * CheckSeeds)
                    {
                        firstMatched = true;
                        info.Append(text).Append(" → 일치\n");
                    }
                    else
                    {
                        problems += Mathf.Max(1, different);
                        finished = false;
                        Debug.LogError(text + " → 1차와 다르다. " + namesText + "를 실행하지 않고 멈춘다.");
                    }
                }
            }
        }
        finally
        {
            // 중간에 멈추거나 예외가 나도 항상 원래 값으로 되돌린다
            ApplyEnemyStats(enemies, OriginalEnemyStats);
            recorder.OnDisable();
            EditorUtility.ClearProgressBar();
            Debug.unityLogger.filterLogType = oldFilter;
            Random.state = oldRandom;
            run.forceLinearMode = false;   // 런타임 전용 값. 씬을 다시 열면 어차피 사라진다
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 저장하지 않고 다시 연다
        }
        total.Stop();

        // 요약 로그를 모아 summary.txt로도 저장한다 (콘솔 로그와 같은 글)
        StringBuilder summary = new StringBuilder();
        Application.LogCallback collect = (condition, stackTrace, type) =>
        {
            summary.Append(type == LogType.Log ? "" : "[" + type + "] ").Append(condition).Append('\n');
        };
        Application.logMessageReceived += collect;
        try
        {
            // 4) 복구 검증: 다시 읽은 값이 원래 값과 같은지, 3개 에셋 파일 바이트가 실험 전과 같은지
            bool valuesRestored = true;
            bool fileSame = true;
            StringBuilder restored = new StringBuilder();
            for (int i = 0; i < OriginalEnemyStats.Length; i++)
            {
                EnemyStatSet original = OriginalEnemyStats[i];
                EnemyData check = AssetDatabase.LoadAssetAtPath<EnemyData>(original.assetPath);
                valuesRestored = valuesRestored && check != null && StatsEqual(check, original);
                fileSame = fileSame && BytesEqual(originalBytes[i], File.ReadAllBytes(Path.Combine(projectFolder, original.assetPath)));
                restored.Append(i == 0 ? "" : " / ").Append(original.label).Append(" HP ")
                    .Append(check != null ? check.maxHp.ToString() : "null").Append(", 수치 ").Append(check != null ? PatternText(check) : "null");
            }
            string verify = "[실험 검증] " + (valuesRestored ? "복구 완료" : "복구 실패") + " (" + restored + ") / "
                            + (fileSame ? "파일 변경 없음" : "파일이 바뀌었다!");
            if (valuesRestored && fileSame)
            {
                Debug.Log(verify);
            }
            else
            {
                problems++;
                Debug.LogError(verify);
            }

            Debug.Log(info.ToString().TrimEnd('\n'));
            if (!firstMatched)
            {
                Debug.LogError(exp + "B0 20시드가 1차 측정과 일치하지 않았거나 확인 전에 멈췄다. " + namesText + " 결과는 없다.");
            }

            // 5) 버전별·경로별 요약 (해석·추천은 쓰지 않는다)
            foreach (CandidateRun cr in candidateRuns)
            {
                Debug.Log(bot + "===== " + cr.version.name + " (시드 1~" + cr.seeds + ", 경로당 " + (4 * cr.seeds) + "판) - "
                          + cr.seconds.ToString("0.0") + "초 =====");
                PrintCandidateApplied(cr, map, enemies, tag);
                if (cr.version == EnemyVersionB0)
                {
                    continue;   // B0는 1차와 같은지 확인용 (위 비교 결과로 충분)
                }
                foreach (RouteResult item in cr.routes)
                {
                    problems += docs48Criteria ? PrintCandidateRoute48(cr.version.name, item, tag) : PrintCandidateRoute(cr.version.name, item);
                }
                PrintEliteCriterion(cr, tag);
            }

            string ending = bot + (finished ? "완료" : "중단됨 (여기까지의 기록은 저장됨)") + " - 문제 " + problems
                            + "개, 전체 시간 " + total.Elapsed.TotalSeconds.ToString("0.0") + "초, CSV 위치: " + root;
            if (problems == 0)
            {
                Debug.Log(ending);
            }
            else
            {
                Debug.LogError(ending);
            }
        }
        finally
        {
            Application.logMessageReceived -= collect;
        }

        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "summary.txt"), summary.ToString(), new UTF8Encoding(false));
        Debug.Log(bot + "요약 저장: " + Path.Combine(root, "summary.txt"));

        // 3차부터: 같은 요약을 바탕화면에도 복사한다 (같은 이름이 있으면 덮어쓴다)
        if (!string.IsNullOrEmpty(desktopCopyName))
        {
            string desktop = System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory);
            string copyPath = Path.Combine(desktop, desktopCopyName);
            File.Copy(Path.Combine(root, "summary.txt"), copyPath, true);
            Debug.Log(bot + "요약 바탕화면 복사: " + copyPath);
        }
    }

    // 측정 순서: 항상 B0(덮어쓰기 없음, 1차와 비교용) 먼저, 그 뒤에 후보들
    private static EnemyVersion[] AllVersions(EnemyVersion[] candidates)
    {
        List<EnemyVersion> list = new List<EnemyVersion> { EnemyVersionB0 };
        list.AddRange(candidates);
        return list.ToArray();
    }

    // 사전 확인. 1차와 같은 맵(MainRun_Zone1 한 구역), 경로 노드가 있고 전투 노드에 적 조합이 있는지,
    // 맵에 들어 있는 갑각벌레·분노버섯·주술사가 덮어쓸 에셋과 같은 객체인지 (다르면 덮어쓰기가 전투에 반영되지 않는다)
    private static bool CheckCandidateMap(MapData map, RunManager run, EnemyData[] enemies, string tag = "13-C2")
    {
        if (map == null || run.zones == null || run.zones.Count != 1 || run.zones[0] != map)
        {
            Debug.LogError("[실험 " + tag + "] MainRun 씬의 맵이 " + MainRunMapPath + " 한 구역이 아니다. 측정하지 않는다.");
            return false;
        }
        foreach (int[] route in new[] { UpperRoute, LowerRoute })
        {
            foreach (int id in route)
            {
                MapNode node = map.GetNode(id);
                if (node == null)
                {
                    Debug.LogError("[실험 " + tag + "] 경로의 노드 " + id + "이(가) 맵에 없다. 측정하지 않는다.");
                    return false;
                }
                if (IsBattleNode(node) && (node.enemies == null || node.enemies.Count == 0))
                {
                    Debug.LogError("[실험 " + tag + "] 전투 노드 " + id + "에 적 조합이 없다. Apply MainRun Encounters (Phase 13)를 먼저 실행하자.");
                    return false;
                }
            }
        }
        foreach (MapNode node in map.nodes)
        {
            if (node == null || node.enemies == null)
            {
                continue;
            }
            foreach (EnemyData e in node.enemies)
            {
                for (int i = 0; i < enemies.Length; i++)
                {
                    if (e != null && e.enemyName == enemies[i].enemyName && e != enemies[i])
                    {
                        Debug.LogError("[실험 " + tag + "] 노드 " + node.id + "의 " + e.enemyName + "이(가) " + OriginalEnemyStats[i].assetPath
                                       + "와 다른 에셋이다. 덮어쓰기가 반영되지 않으므로 측정하지 않는다.");
                        return false;
                    }
                }
            }
        }
        return true;
    }

    private static bool IsBattleNode(MapNode node)
    {
        return node.type == MapNodeType.Battle || node.type == MapNodeType.Elite || node.type == MapNodeType.Boss;
    }

    // 위쪽·아래쪽 경로와 성향별 저장 폴더를 만든다 (versionRoot/Upper|Lower/성향/Heal|Upgrade)
    private static List<RouteResult> MakeCandidateRoutes(string versionRoot)
    {
        List<RouteResult> routes = new List<RouteResult>
        {
            new RouteResult { name = "Upper", label = "위쪽", route = UpperRoute },
            new RouteResult { name = "Lower", label = "아래쪽", route = LowerRoute }
        };
        foreach (RouteResult item in routes)
        {
            foreach (BotStyle style in new[] { BotStyle.Defensive, BotStyle.Aggressive })
            {
                StyleResult sr = new StyleResult();
                sr.style = style;
                sr.healFolder = Path.Combine(versionRoot, item.name, style.ToString(), "Heal");
                sr.upgradeFolder = Path.Combine(versionRoot, item.name, style.ToString(), "Upgrade");
                item.styles.Add(sr);
            }
        }
        return routes;
    }

    // 적 3종에 값 묶음을 넣는다 (메모리 값만. SetDirty·SaveAssets를 부르지 않으므로 파일은 바뀌지 않는다)
    // 패턴의 행동 종류·효과·지속시간은 그대로 두고 value만 바꾼다
    internal static void ApplyEnemyStats(EnemyData[] enemies, EnemyStatSet[] sets)
    {
        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i].maxHp = sets[i].hp;
            for (int j = 0; j < sets[i].values.Length; j++)
            {
                enemies[i].actionPattern[j].value = sets[i].values[j];
            }
        }
    }

    internal static bool StatsEqual(EnemyData data, EnemyStatSet set)
    {
        if (data.maxHp != set.hp || data.actionPattern == null || data.actionPattern.Count != set.values.Length)
        {
            return false;
        }
        for (int j = 0; j < set.values.Length; j++)
        {
            if (data.actionPattern[j] == null || data.actionPattern[j].value != set.values[j])
            {
                return false;
            }
        }
        return true;
    }

    internal static string PatternText(EnemyData data)
    {
        List<string> values = new List<string>();
        if (data.actionPattern != null)
        {
            foreach (EnemyActionData action in data.actionPattern)
            {
                values.Add(action != null ? action.value.ToString() : "null");
            }
        }
        return "[" + string.Join(",", values) + "]";
    }

    internal static string ValuesText(int[] values)
    {
        List<string> texts = new List<string>();
        foreach (int v in values)
        {
            texts.Add(v.ToString());
        }
        return "[" + string.Join(",", texts) + "]";
    }

    // B0 결과를 1차 측정의 같은 조건 첫 cr.seeds개 CSV와 시드별로 비교 (RunSummary의 Result·FinalHp)
    private static void CompareWithFirstMeasure(CandidateRun cr, string firstRoot, out int compared, out int different, string tag = "13-C2")
    {
        compared = 0;
        different = 0;
        foreach (RouteResult item in cr.routes)
        {
            foreach (StyleResult sr in item.styles)
            {
                string[] conditions = { "Heal", "Upgrade" };
                string[] folders = { sr.healFolder, sr.upgradeFolder };
                for (int c = 0; c < 2; c++)
                {
                    string firstFolder = Path.Combine(firstRoot, item.name, sr.style.ToString(), conditions[c]);
                    List<string> mine = ReadRunSummaries(folders[c], cr.seeds);
                    List<string> first = ReadRunSummaries(firstFolder, cr.seeds);
                    for (int s = 0; s < cr.seeds; s++)
                    {
                        compared++;
                        string a = s < mine.Count ? mine[s] : "없음";
                        string b = s < first.Count ? first[s] : "없음";
                        if (a != b)
                        {
                            different++;
                            Debug.LogError("[실험 " + tag + "] B0 " + item.label + " " + StyleName(sr.style) + " " + conditions[c] + " 시드 " + (s + 1)
                                           + ": 이번 " + a + " / 1차 " + b);
                        }
                    }
                }
            }
        }
    }

    // 폴더의 CSV를 이름 순(= 시드 순)으로 앞에서 count개 읽어 "Result/FinalHp" 글을 돌려준다
    private static List<string> ReadRunSummaries(string folder, int count)
    {
        List<string> list = new List<string>();
        if (!Directory.Exists(folder))
        {
            return list;
        }
        List<string> files = new List<string>(Directory.GetFiles(folder, "*.csv"));
        files.Sort(System.StringComparer.Ordinal);
        for (int i = 0; i < Mathf.Min(count, files.Count); i++)
        {
            string text = "RunSummary 없음";
            foreach (string line in File.ReadAllLines(files[i]))
            {
                string[] cells = line.Split(',');
                if (cells[0] == "RunSummary" && cells.Length > 4)
                {
                    text = cells[2] + "/HP " + cells[4];
                    break;
                }
            }
            list.Add(text);
        }
        return list;
    }

    // 한 폴더의 CSV Battle 줄을 전투 1·2·3별로 모은다
    private static BattleStats[] ReadBattleStats(string folder)
    {
        BattleStats[] stats = { new BattleStats(), new BattleStats(), new BattleStats() };
        if (!Directory.Exists(folder))
        {
            return stats;
        }
        foreach (string path in Directory.GetFiles(folder, "*.csv"))
        {
            foreach (string line in File.ReadAllLines(path))
            {
                string[] cells = line.Split(',');
                int number, turnCount, startHp, endHp;
                if (cells[0] != "Battle" || cells.Length < 16 || !int.TryParse(cells[2], out number) || number < 1 || number > 3
                    || !int.TryParse(cells[5], out turnCount) || !int.TryParse(cells[6], out startHp) || !int.TryParse(cells[7], out endHp))
                {
                    continue;
                }
                BattleStats b = stats[number - 1];
                int loss = startHp - endHp;   // 이 전투에서 잃은 HP
                b.played++;
                b.turns += turnCount;
                b.lossAll += loss;
                b.enemies.Add(cells[3]);
                string result = cells[cells.Length - 1];
                if (result == "Defeat")
                {
                    b.defeats++;
                }
                else if (result == "Victory")
                {
                    b.wins++;
                    b.lossWins += loss;
                    int dealt;
                    if (int.TryParse(cells[13], out dealt))
                    {
                        b.dealtMin = Mathf.Min(b.dealtMin, dealt);
                        b.dealtMax = Mathf.Max(b.dealtMax, dealt);
                    }
                }
            }
        }
        return stats;
    }

    // 한 폴더의 RunSummary 최종 HP 중앙값 (전체 판 / 클리어한 판)
    private static string FinalHpMedianText(string folder)
    {
        List<int> all = new List<int>();
        List<int> cleared = new List<int>();
        if (Directory.Exists(folder))
        {
            foreach (string path in Directory.GetFiles(folder, "*.csv"))
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] cells = line.Split(',');
                    int hp;
                    if (cells[0] == "RunSummary" && cells.Length > 4 && int.TryParse(cells[4], out hp))
                    {
                        all.Add(hp);
                        if (cells[2] == "Cleared")
                        {
                            cleared.Add(hp);
                        }
                        break;
                    }
                }
            }
        }
        return "최종 HP 중앙값 전체 " + Median(all) + " (" + all.Count + "판) / 클리어한 판 " + Median(cleared) + " (" + cleared.Count + "판)";
    }

    private static string Median(List<int> values)
    {
        if (values.Count == 0)
        {
            return "N/A";
        }
        values.Sort();
        int mid = values.Count / 2;
        float median = values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2f;
        return median.ToString("0.0");
    }

    // 적용 확인: 경로별·전투별 CSV의 적 이름과 이긴 전투 DealtHp 범위, 그 버전 값으로 계산한 적 최대 HP 합
    private static void PrintCandidateApplied(CandidateRun cr, MapData map, EnemyData[] enemies, string tag = "13-C2")
    {
        foreach (RouteResult item in cr.routes)
        {
            BattleStats[] merged = { new BattleStats(), new BattleStats(), new BattleStats() };
            foreach (StyleResult sr in item.styles)
            {
                foreach (string folder in new[] { sr.healFolder, sr.upgradeFolder })
                {
                    BattleStats[] one = ReadBattleStats(folder);
                    for (int i = 0; i < 3; i++)
                    {
                        merged[i].wins += one[i].wins;
                        merged[i].dealtMin = Mathf.Min(merged[i].dealtMin, one[i].dealtMin);
                        merged[i].dealtMax = Mathf.Max(merged[i].dealtMax, one[i].dealtMax);
                        merged[i].enemies.UnionWith(one[i].enemies);
                    }
                }
            }

            // 경로의 전투 노드 순서 = 전투 번호 1·2·3
            List<MapNode> battleNodes = new List<MapNode>();
            foreach (int id in item.route)
            {
                MapNode node = map != null ? map.GetNode(id) : null;
                if (node != null && IsBattleNode(node))
                {
                    battleNodes.Add(node);
                }
            }

            StringBuilder text = new StringBuilder();
            text.Append("[실험 " + tag + "] ").Append(cr.version.name).Append(' ').Append(item.label).Append(" 적용 확인 (CSV):");
            for (int i = 0; i < 3; i++)
            {
                int hpSum = -1;
                if (i < battleNodes.Count)
                {
                    hpSum = 0;
                    foreach (EnemyData e in battleNodes[i].enemies)
                    {
                        int hp = e != null ? e.maxHp : 0;   // 슬라임 등은 에셋 값 그대로
                        for (int k = 0; k < enemies.Length; k++)
                        {
                            if (e == enemies[k])
                            {
                                hp = cr.version.sets[k].hp;   // 덮어쓴 3종은 그 버전 값
                            }
                        }
                        hpSum += hp;
                    }
                }
                text.Append("\n  전투 ").Append(i + 1).Append(" [").Append(string.Join(", ", merged[i].enemies)).Append("] 적 최대 HP 합 ")
                    .Append(hpSum >= 0 ? hpSum.ToString() : "N/A").Append(" / 이긴 전투 ").Append(merged[i].wins).Append("판 DealtHp ")
                    .Append(merged[i].wins > 0 && merged[i].dealtMin != int.MaxValue ? merged[i].dealtMin + "~" + merged[i].dealtMax : "N/A");
            }
            Debug.Log(text.ToString());
        }
    }

    // 버전 하나의 경로 하나 요약 (경로끼리 합치지 않고 따로 판정). 문제 수를 돌려준다
    private static int PrintCandidateRoute(string versionName, RouteResult item)
    {
        string tag = "[봇 13-C2] " + versionName + " " + item.label;
        Debug.Log("[봇 13-C2] ===== " + versionName + " " + item.label + " 경로 (" + item.name + ": " + string.Join(" → ", item.route) + ") =====");
        int problems = 0;
        StyleResult defensive = null, aggressive = null;
        List<string> turnLines = new List<string>();
        bool turnFail = false, turnUnresolved = false;
        foreach (StyleResult sr in item.styles)
        {
            string label = versionName + " " + item.label + " " + StyleName(sr.style);
            float[] baseTurns = sr.style == BotStyle.Defensive ? DefensiveBaseTurns : AggressiveBaseTurns;
            string[] names = { "회복만", "강화만" };
            List<RunResult>[] lists = { sr.heal, sr.upgrade };
            string[] folders = { sr.healFolder, sr.upgradeFolder };
            for (int c = 0; c < 2; c++)
            {
                problems += PrintCondition(label + " " + names[c], lists[c], folders[c]);
                Debug.Log("[봇 13-C2] " + label + " " + names[c] + " " + FinalHpMedianText(folders[c]));

                BattleStats[] stats = ReadBattleStats(folders[c]);
                StringBuilder text = new StringBuilder();
                text.Append("[봇 13-C2] ").Append(label).Append(' ').Append(names[c]).Append(" 전투별:");
                StringBuilder turnLine = new StringBuilder();
                turnLine.Append(StyleName(sr.style)).Append(' ').Append(names[c]).Append(':');
                for (int i = 0; i < 3; i++)
                {
                    BattleStats b = stats[i];
                    text.Append("\n  전투 ").Append(i + 1).Append(" [").Append(string.Join(", ", b.enemies)).Append("] 치른 판 ").Append(b.played)
                        .Append(" / 패배 ").Append(b.defeats).Append(" / 평균 턴 ").Append(Average(b.turns, b.played))
                        .Append(" (A76 기준 ").Append(baseTurns[i].ToString("0.0"));
                    string verdict;
                    if (b.played > 0)
                    {
                        float avg = (float)b.turns / b.played;
                        float diff = avg - baseTurns[i];
                        text.Append(", 차이 ").Append(diff >= 0 ? "+" : "").Append(diff.ToString("0.0"));
                        if (avg <= baseTurns[i])
                        {
                            verdict = "통과";
                        }
                        else if (sr.style == BotStyle.Defensive && i == 0)
                        {
                            verdict = "미해결 (13-D 확인 예정)";   // Docs/46 3장: 시작 전투 수비형 턴 증가는 통과로 처리하지 않는다
                            turnUnresolved = true;
                        }
                        else
                        {
                            verdict = "미통과";
                            turnFail = true;
                        }
                    }
                    else
                    {
                        verdict = "N/A";
                    }
                    text.Append(") / 평균 HP 손실 이긴 전투 ").Append(Average(b.lossWins, b.wins)).Append(" / 전체 ").Append(Average(b.lossAll, b.played));
                    turnLine.Append(" 전투").Append(i + 1).Append(' ').Append(Average(b.turns, b.played)).Append('/')
                        .Append(baseTurns[i].ToString("0.0")).Append(' ').Append(verdict).Append(i < 2 ? "," : "");
                }
                Debug.Log(text.ToString());
                turnLines.Add(turnLine.ToString());
            }
            problems += PrintPairs(label, sr.heal, sr.upgrade);
            if (sr.style == BotStyle.Defensive) defensive = sr;
            else aggressive = sr;
        }

        // Docs/46 5장 기준 ①~④ (참고용 판정. 해석·조정은 채팅 분석)
        if (defensive != null && aggressive != null)
        {
            float aggHeal = ClearRate(aggressive.heal);
            float defHeal = ClearRate(defensive.heal);
            float defUpgrade = ClearRate(defensive.upgrade);
            Debug.Log(tag + " 기준① 공격형 회복만 클리어율 " + aggHeal.ToString("0.0") + "% (≥ 75%) → " + PassText(aggHeal >= 75f));
            Debug.Log(tag + " 기준② 수비형 회복만 클리어율 " + defHeal.ToString("0.0") + "% (≤ 95%) → " + PassText(defHeal <= 95f));
            Debug.Log(tag + " 기준③ 수비형 회복만/강화만 차이 " + Mathf.Abs(defHeal - defUpgrade).ToString("0.0")
                      + "%p (회복 " + defHeal.ToString("0.0") + "% / 강화 " + defUpgrade.ToString("0.0") + "%, ≤ 20%p) → "
                      + PassText(Mathf.Abs(defHeal - defUpgrade) <= 20f));
            string overall = turnFail ? "미통과 (참고용)" : (turnUnresolved ? "미해결 항목 있음 (통과로 처리하지 않음, 참고용)" : "통과 (참고용)");
            Debug.Log(tag + " 기준④ 전투 구간별 평균 턴 ≤ A76 기준 (평균/기준) → " + overall + "\n  " + string.Join("\n  ", turnLines));
        }
        return problems;
    }

    // ---------------------------------------------------------------
    // Phase 13-C 3차 (Docs/48) 판정. 2차 PrintCandidateRoute와 같은 요약에 판정 방식만 다르다
    //  ④ 평균 턴은 소수 첫째 자리로 반올림해 표시·판정 (반올림 전 원본도 같은 줄에 표시)
    //  ④ 전투 1은 수비형·공격형 모두 "13-D 확인 예정 미해결" (통과로 세지 않음)
    //  ③ 20%p 이하 통과 / 20%p 초과 ~ 21%p 이하 근접 미달 / 21%p 초과 미달
    // ---------------------------------------------------------------

    // 소수 첫째 자리 반올림 (0.05는 위로. 예: 8.25 → 8.3)
    private static double Round1(double value)
    {
        return System.Math.Round(value, 1, System.MidpointRounding.AwayFromZero);
    }

    // 버전 하나의 경로 하나 요약 (Docs/48 판정). 문제 수를 돌려준다
    private static int PrintCandidateRoute48(string versionName, RouteResult item, string logTag)
    {
        string bot = "[봇 " + logTag + "] ";
        string tag = bot + versionName + " " + item.label;
        Debug.Log(bot + "===== " + versionName + " " + item.label + " 경로 (" + item.name + ": " + string.Join(" → ", item.route) + ") =====");
        int problems = 0;
        StyleResult defensive = null, aggressive = null;
        List<string> turnLines = new List<string>();
        bool turnFail = false;
        foreach (StyleResult sr in item.styles)
        {
            string label = versionName + " " + item.label + " " + StyleName(sr.style);
            float[] baseTurns = sr.style == BotStyle.Defensive ? DefensiveBaseTurns : AggressiveBaseTurns;
            string[] names = { "회복만", "강화만" };
            List<RunResult>[] lists = { sr.heal, sr.upgrade };
            string[] folders = { sr.healFolder, sr.upgradeFolder };
            for (int c = 0; c < 2; c++)
            {
                problems += PrintCondition(label + " " + names[c], lists[c], folders[c]);
                Debug.Log(bot + label + " " + names[c] + " " + FinalHpMedianText(folders[c]));

                BattleStats[] stats = ReadBattleStats(folders[c]);
                StringBuilder text = new StringBuilder();
                text.Append(bot).Append(label).Append(' ').Append(names[c]).Append(" 전투별:");
                StringBuilder turnLine = new StringBuilder();
                turnLine.Append(StyleName(sr.style)).Append(' ').Append(names[c]).Append(':');
                for (int i = 0; i < 3; i++)
                {
                    BattleStats b = stats[i];
                    double baseRounded = Round1(baseTurns[i]);
                    string avgText = "N/A";
                    string verdict = "N/A";
                    if (b.played > 0)
                    {
                        double raw = (double)b.turns / b.played;   // 반올림 전 원본
                        double rounded = Round1(raw);              // 표시·판정에 쓰는 값
                        avgText = rounded.ToString("0.0") + " (원본 " + raw.ToString("0.000") + ")";
                        if (i == 0)
                        {
                            verdict = "13-D 확인 예정 미해결";   // Docs/48 5장: 전투 1은 결과와 상관없이 통과로 세지 않는다
                        }
                        else if (rounded <= baseRounded)
                        {
                            verdict = "통과";
                        }
                        else
                        {
                            verdict = "미통과";
                            turnFail = true;
                        }
                    }
                    text.Append("\n  전투 ").Append(i + 1).Append(" [").Append(string.Join(", ", b.enemies)).Append("] 치른 판 ").Append(b.played)
                        .Append(" / 패배 ").Append(b.defeats).Append(" / 평균 턴 ").Append(avgText)
                        .Append(" (A76 기준 ").Append(baseRounded.ToString("0.0"));
                    if (b.played > 0)
                    {
                        double diff = Round1((double)b.turns / b.played) - baseRounded;
                        text.Append(", 차이 ").Append(diff >= 0 ? "+" : "").Append(diff.ToString("0.0"));
                    }
                    text.Append(") / 평균 HP 손실 이긴 전투 ").Append(Average(b.lossWins, b.wins)).Append(" / 전체 ").Append(Average(b.lossAll, b.played));
                    turnLine.Append("\n    전투").Append(i + 1).Append(' ').Append(avgText).Append(" / 기준 ")
                        .Append(baseRounded.ToString("0.0")).Append(" → ").Append(verdict);
                }
                Debug.Log(text.ToString());
                turnLines.Add(turnLine.ToString());
            }
            problems += PrintPairs(label, sr.heal, sr.upgrade);
            if (sr.style == BotStyle.Defensive) defensive = sr;
            else aggressive = sr;
        }

        // Docs/48 5·6장 기준 ①~④ (참고용 판정. 해석·조정은 채팅 분석)
        if (defensive != null && aggressive != null)
        {
            float aggHeal = ClearRate(aggressive.heal);
            float defHeal = ClearRate(defensive.heal);
            float defUpgrade = ClearRate(defensive.upgrade);
            float gap = Mathf.Abs(defHeal - defUpgrade);
            string gapVerdict = gap <= 20f ? "통과 (참고용)" : (gap <= 21f ? "근접 미달 (원인 분석) (참고용)" : "미달 (참고용)");
            Debug.Log(tag + " 기준① 공격형 회복만 클리어율 " + aggHeal.ToString("0.0") + "% (≥ 75%) → " + PassText(aggHeal >= 75f));
            Debug.Log(tag + " 기준② 수비형 회복만 클리어율 " + defHeal.ToString("0.0") + "% (≤ 95%) → " + PassText(defHeal <= 95f));
            Debug.Log(tag + " 기준③ 수비형 회복만/강화만 차이 " + gap.ToString("0.0") + "%p (회복 " + defHeal.ToString("0.0") + "% / 강화 "
                      + defUpgrade.ToString("0.0") + "%, ≤ 20%p 통과 / 20 초과 ~ 21 이하 근접 미달 / 21 초과 미달) → " + gapVerdict);
            string overall = turnFail ? "미통과 (참고용)" : "미해결 항목 있음 (전투 1 13-D 확인 예정, 통과로 처리하지 않음, 참고용)";
            Debug.Log(tag + " 기준④ 전투 구간별 평균 턴 ≤ A76 기준 (소수 첫째 자리 반올림 판정) → " + overall + "\n  " + string.Join("\n  ", turnLines));
        }
        return problems;
    }

    // 기준 ⑤: 같은 성향·휴식 조건마다 "아래쪽 전투 2(엘리트) 평균 손실 > 위쪽 전투 2(일반) 평균 손실" (판정은 전체 전투 평균)
    private static void PrintEliteCriterion(CandidateRun cr, string tag = "13-C2")
    {
        RouteResult upper = cr.routes[0];
        RouteResult lower = cr.routes[1];
        StringBuilder text = new StringBuilder();
        text.Append("[봇 " + tag + "] ").Append(cr.version.name).Append(" 기준⑤ 아래쪽 전투 2(엘리트) 평균 손실 > 위쪽 전투 2(일반) 평균 손실 (조건별, 판정은 전체 전투 평균):");
        for (int s = 0; s < Mathf.Min(upper.styles.Count, lower.styles.Count); s++)
        {
            string[] names = { "회복", "강화" };
            string[] upperFolders = { upper.styles[s].healFolder, upper.styles[s].upgradeFolder };
            string[] lowerFolders = { lower.styles[s].healFolder, lower.styles[s].upgradeFolder };
            for (int c = 0; c < 2; c++)
            {
                BattleStats u = ReadBattleStats(upperFolders[c])[1];
                BattleStats l = ReadBattleStats(lowerFolders[c])[1];
                bool pass = u.played > 0 && l.played > 0 && (float)l.lossAll / l.played > (float)u.lossAll / u.played;
                text.Append("\n  ").Append(StyleName(upper.styles[s].style)).Append(' ').Append(names[c]).Append(": 아래쪽 ")
                    .Append(Average(l.lossAll, l.played)).Append(" (이긴 전투 ").Append(Average(l.lossWins, l.wins)).Append(") vs 위쪽 ")
                    .Append(Average(u.lossAll, u.played)).Append(" (이긴 전투 ").Append(Average(u.lossWins, u.wins)).Append(") → ")
                    .Append(PassText(pass));
            }
        }
        Debug.Log(text.ToString());
    }

    // ---------------------------------------------------------------
    // Phase 13-D (Docs/51): 봇 강화 대상 고정 실험 (T1b 런타임 적 수치)
    // 휴식에서 강화할 카드만 고정하고, 전투·보상·봇 판단·대상 선택은 기존과 같다.
    //  1) 회복·기존 규칙 조건을 먼저 돌려 3차 측정 T1b와 시드별로 같은지 확인한다 (하나라도 다르면 멈춘다)
    //  2) 같으면 고정 대상 5개(곱셈 증폭·강타·타격·수비·속공)를 돌린다
    // 적 수치 덮어쓰기·복구·파일 비교는 3차 측정과 같은 방식이다.
    // 카드 강화는 런 안의 CardInstance 플래그만 바꾸므로 카드 에셋은 바뀌지 않는다 (확인용으로 파일 바이트만 비교)
    // ---------------------------------------------------------------

    private const string UpgradeFixedName = "Auto Play 13-D Upgrade Target Fixed (T1b)";
    private const string ThirdMeasureFolder = "20261216_230825_13C3";   // 3차 측정 기록 폴더 (읽기만 한다)

    /// <summary>고정할 강화 대상 하나</summary>
    private class FixedTarget
    {
        public string cardName;     // 카드 이름 (CardData.cardName)
        public string folderName;   // 결과 폴더 이름
        public string assetPath;    // 카드 에셋 (파일이 바뀌지 않았는지 확인용)

        public FixedTarget(string cardName, string folderName, string assetPath)
        {
            this.cardName = cardName;
            this.folderName = folderName;
            this.assetPath = assetPath;
        }
    }

    private static readonly FixedTarget[] FixedTargets =
    {
        new FixedTarget("곱셈 증폭", "Up_Multiply", MultiplyAssetPath),
        new FixedTarget("강타", "Up_HeavyStrike", "Assets/_Project/Data/Cards/HeavyStrike.asset"),
        new FixedTarget("타격", "Up_Strike", "Assets/_Project/Data/Cards/Strike.asset"),
        new FixedTarget("수비", "Up_Guard", "Assets/_Project/Data/Cards/Guard.asset"),
        new FixedTarget("속공", "Up_QuickJab", "Assets/_Project/Data/Cards/QuickJab.asset")
    };

    // 시작 덱(타격 3·강타 1·속공 1·수비 4·재정렬 1)에 있는 대상: 휴식 도달 판 전부에서 보유해야 하고, 대체가 1판이라도 나오면 문제로 센다
    private static readonly string[] StartDeckTargets = { "강타", "타격", "수비", "속공" };

    /// <summary>한 조건(회복 / 기존 규칙 / 고정 대상)의 기록</summary>
    private class TargetRun
    {
        public string label;        // 로그 이름
        public string condition;    // upgrade_log.csv 칸: Heal / Rule / Fixed
        public string cardName;     // 고정 대상 카드 이름 (회복·기존 규칙은 null)
        public string folder;
        public List<RunResult> results;
    }

    /// <summary>경로·성향 하나의 모든 조건</summary>
    private class FixedStyle
    {
        public RouteResult route;
        public StyleResult sr;
        public TargetRun heal;      // sr.heal을 가리킨다
        public TargetRun rule;      // sr.upgrade를 가리킨다 (기존 봇 규칙)
        public List<TargetRun> targets = new List<TargetRun>();

        public string Label
        {
            get { return route.label + " " + StyleName(sr.style); }
        }
    }

    /// <summary>한 판의 보스전(전투 3) 기록</summary>
    private class BossRow
    {
        public int turns;
        public int loss;
        public bool victory;
    }

    [MenuItem("Tools/Math Roguelike/" + UpgradeFixedName)]
    public static void AutoPlayUpgradeTargetFixed()
    {
        const string tag = "13-D";
        string exp = "[실험 " + tag + "] ";
        string bot = "[봇 " + tag + "] ";
        EnemyVersion version = EnemyVersionT1b;   // 3차 측정과 같은 값 그대로

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(UpgradeFixedName, "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog(UpgradeFixedName, "MainRun 씬이 없습니다.\n" + ScenePath, "확인");
            return;
        }

        // 1) 실험 전 적 원래 값 확인 (3차와 같다). 다르면 이전 실험 값이 남아 있을 수 있으므로 멈춘다
        string projectFolder = Directory.GetParent(Application.dataPath).FullName;
        EnemyData[] enemies = new EnemyData[OriginalEnemyStats.Length];
        byte[][] originalBytes = new byte[OriginalEnemyStats.Length][];
        for (int i = 0; i < OriginalEnemyStats.Length; i++)
        {
            EnemyStatSet original = OriginalEnemyStats[i];
            EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(original.assetPath);
            if (data == null)
            {
                Debug.LogError(exp + "적 에셋이 없다: " + original.assetPath);
                return;
            }
            Debug.Log(exp + "실험 전 " + original.label + ": HP " + data.maxHp + ", 수치 " + PatternText(data));
            if (!StatsEqual(data, original))
            {
                Debug.LogError(exp + original.label + " 값이 원래 값(HP " + original.hp + ", 수치 " + ValuesText(original.values)
                               + ")과 다르다. 이전 실험 값이 남아 있을 수 있음. 실험을 중단한다.");
                return;
            }
            enemies[i] = data;
            originalBytes[i] = File.ReadAllBytes(Path.Combine(projectFolder, original.assetPath));
        }

        // 카드 5종: 이름이 맞는지 확인하고, 끝난 뒤 파일이 그대로인지 비교하려고 바이트를 저장한다 (값은 바꾸지 않는다)
        byte[][] cardBytes = new byte[FixedTargets.Length][];
        for (int i = 0; i < FixedTargets.Length; i++)
        {
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(FixedTargets[i].assetPath);
            if (card == null || card.cardName != FixedTargets[i].cardName)
            {
                Debug.LogError(exp + "카드 에셋이 없거나 이름이 다르다: " + FixedTargets[i].assetPath + " (기대 이름 " + FixedTargets[i].cardName + ")");
                return;
            }
            Debug.Log(exp + "실험 전 카드 " + card.cardName + ": 수치 " + card.value + " → 강화 " + card.upgradedValue);
            cardBytes[i] = File.ReadAllBytes(Path.Combine(projectFolder, FixedTargets[i].assetPath));
        }

        // 2) 3차 측정 T1b 기록이 있어야 재현성 확인을 할 수 있다 (읽기만 한다)
        string thirdRoot = Path.Combine(Application.persistentDataPath, "RunStats_Bot", ThirdMeasureFolder, version.name);
        if (!Directory.Exists(thirdRoot))
        {
            Debug.LogError(exp + "3차 측정 T1b 기록 폴더가 없다: " + thirdRoot + " (재현성 확인을 할 수 없어서 시작하지 않는다)");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;   // 사용자가 취소
        }
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        RunManager run = FindInScene<RunManager>(scene);
        RunStatsRecorder recorder = FindInScene<RunStatsRecorder>(scene);
        if (run == null || run.combat == null || run.combat.player == null || recorder == null)
        {
            Debug.LogError(exp + "MainRun 씬에 RunManager 또는 RunStatsRecorder가 없다. Build MainRun Scene을 먼저 실행하자.");
            return;
        }
        MapData map = AssetDatabase.LoadAssetAtPath<MapData>(MainRunMapPath);
        if (!CheckCandidateMap(map, run, enemies, tag))
        {
            return;
        }

        // 결과 폴더: RunStats_Bot/실행시각_13D/T1b/경로/성향/조건 (기존 폴더와 이름이 겹치지 않는다)
        string root = Path.Combine(Application.persistentDataPath, "RunStats_Bot",
                                   System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_13D");
        string versionRoot = Path.Combine(root, version.name);
        List<RouteResult> routes = MakeCandidateRoutes(versionRoot);   // Heal·Upgrade 폴더 이름은 3차와 같다
        List<FixedStyle> fixedStyles = new List<FixedStyle>();
        foreach (RouteResult item in routes)
        {
            foreach (StyleResult sr in item.styles)
            {
                FixedStyle fs = new FixedStyle();
                fs.route = item;
                fs.sr = sr;
                fs.heal = new TargetRun { label = "회복", condition = "Heal", folder = sr.healFolder, results = sr.heal };
                fs.rule = new TargetRun { label = "기존 규칙", condition = "Rule", folder = sr.upgradeFolder, results = sr.upgrade };
                foreach (FixedTarget t in FixedTargets)
                {
                    fs.targets.Add(new TargetRun
                    {
                        label = "고정 " + t.cardName,
                        condition = "Fixed",
                        cardName = t.cardName,
                        folder = Path.Combine(versionRoot, item.name, sr.style.ToString(), t.folderName),
                        results = new List<RunResult>()
                    });
                }
                fixedStyles.Add(fs);
            }
        }

        StringBuilder info = new StringBuilder();   // 실행 중에는 일반 로그가 꺼지므로 모아 두었다가 나중에 출력
        int problems = 0;
        bool finished = true;       // 사용자가 취소하거나 점검에 실패하면 false
        bool reproduced = false;    // 회복·기존 규칙이 3차 T1b와 모두 같았는지
        int seeds = RunsPerCondition;
        int startMaxHp = run.combat.player.startMaxHp;   // 씬에 있는 원래 값 그대로 (A76)
        int played = 0;
        System.Diagnostics.Stopwatch total = System.Diagnostics.Stopwatch.StartNew();

        Random.State oldRandom = Random.state;
        LogType oldFilter = Debug.unityLogger.filterLogType;
        Debug.unityLogger.filterLogType = LogType.Error;   // 실행 중에는 에러만 표시
        try
        {
            // 3) T1b 적용 (메모리 값만, 저장하지 않는다) 후 다시 읽어 확인
            ApplyEnemyStats(enemies, OriginalEnemyStats);
            ApplyEnemyStats(enemies, version.sets);
            info.Append(exp).Append(version.name).Append(" 적용:");
            for (int i = 0; i < OriginalEnemyStats.Length; i++)
            {
                EnemyData check = AssetDatabase.LoadAssetAtPath<EnemyData>(OriginalEnemyStats[i].assetPath);
                info.Append(i == 0 ? " " : " / ").Append(OriginalEnemyStats[i].label).Append(" HP ").Append(OriginalEnemyStats[i].hp)
                    .Append(" → ").Append(check.maxHp).Append(", 수치 ").Append(ValuesText(OriginalEnemyStats[i].values))
                    .Append(" → ").Append(PatternText(check));
                if (!StatsEqual(check, version.sets[i]))
                {
                    problems++;
                    finished = false;
                    Debug.LogError(exp + version.name + " 적용 실패: " + OriginalEnemyStats[i].label + " 다시 읽은 값이 다르다. 실험을 멈춘다.");
                }
            }
            info.Append('\n');

            // 자동 점검: 경로·성향마다 시드 1을 두 번 플레이해서 똑같은지 (기록하지 않음, 기존 방식)
            if (finished)
            {
                recorder.recordEnabled = false;
                foreach (RouteResult item in routes)
                {
                    foreach (StyleResult sr in item.styles)
                    {
                        string first = PlayRun(run, recorder, sr.style, 1, true, startMaxHp, item.route).trace.ToString();
                        string second = PlayRun(run, recorder, sr.style, 1, true, startMaxHp, item.route).trace.ToString();
                        if (first != second)
                        {
                            problems++;
                            finished = false;
                            Debug.LogError(exp + item.label + " " + StyleName(sr.style) + " 자동 점검 실패: 같은 시드인데 결과가 다르다. 실험을 멈춘다.");
                        }
                    }
                }
            }

            // 4) 재현성 단계: 회복·기존 규칙 (3차와 같은 순서·폴더 이름)
            if (finished)
            {
                recorder.recordEnabled = true;
                foreach (RouteResult item in routes)
                {
                    foreach (StyleResult sr in item.styles)
                    {
                        finished = finished && PlayCondition(run, recorder, sr.style, false, sr.healFolder, sr.heal, seeds, startMaxHp, item.route);
                        finished = finished && PlayCondition(run, recorder, sr.style, true, sr.upgradeFolder, sr.upgrade, seeds, startMaxHp, item.route);
                        played += sr.heal.Count + sr.upgrade.Count;
                    }
                }
            }

            // 5) 3차 T1b와 시드별 판별 결과·최종 HP 비교. 경로마다 800판이 모두 같아야 본 측정을 한다
            if (finished)
            {
                reproduced = true;
                foreach (RouteResult item in routes)
                {
                    int compared, different;
                    CompareWithThirdMeasure(item, thirdRoot, seeds, out compared, out different, exp);
                    string text = exp + "재현성 확인 " + item.label + " (3차 " + ThirdMeasureFolder + "/" + version.name
                                  + ", 회복·기존 규칙, 판별 결과·최종 HP): " + compared + "판 중 불일치 " + different;
                    if (different == 0 && compared == 2 * 2 * seeds)
                    {
                        info.Append(text).Append(" → 일치\n");
                    }
                    else
                    {
                        reproduced = false;
                        problems += Mathf.Max(1, different);
                        Debug.LogError(text + " → 3차와 다르다. 고정 대상 실험을 하지 않고 멈춘다.");
                    }
                }
                finished = reproduced;
            }

            // 6) 본 측정: 고정 대상 5개 (대상 순서대로, 경로·성향마다 200판)
            if (finished)
            {
                for (int t = 0; t < FixedTargets.Length && finished; t++)
                {
                    foreach (FixedStyle fs in fixedStyles)
                    {
                        TargetRun tr = fs.targets[t];
                        finished = finished && PlayCondition(run, recorder, fs.sr.style, true, tr.folder, tr.results, seeds, startMaxHp,
                                                             fs.route.route, tr.cardName);
                        played += tr.results.Count;
                    }
                }
            }
        }
        finally
        {
            // 중간에 멈추거나 예외가 나도 항상 원래 값으로 되돌린다
            ApplyEnemyStats(enemies, OriginalEnemyStats);
            recorder.OnDisable();
            EditorUtility.ClearProgressBar();
            Debug.unityLogger.filterLogType = oldFilter;
            Random.state = oldRandom;
            run.forceLinearMode = false;   // 런타임 전용 값. 씬을 다시 열면 어차피 사라진다
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 저장하지 않고 다시 연다
        }
        total.Stop();

        // 요약 로그를 모아 summary.txt로도 저장한다 (콘솔 로그와 같은 글)
        StringBuilder summary = new StringBuilder();
        Application.LogCallback collect = (condition, stackTrace, type) =>
        {
            summary.Append(type == LogType.Log ? "" : "[" + type + "] ").Append(condition).Append('\n');
        };
        Application.logMessageReceived += collect;
        try
        {
            // 7) 복구 검증: 적 값·적 파일 바이트·카드 5종 파일 바이트
            bool valuesRestored = true;
            bool fileSame = true;
            StringBuilder restored = new StringBuilder();
            for (int i = 0; i < OriginalEnemyStats.Length; i++)
            {
                EnemyStatSet original = OriginalEnemyStats[i];
                EnemyData check = AssetDatabase.LoadAssetAtPath<EnemyData>(original.assetPath);
                valuesRestored = valuesRestored && check != null && StatsEqual(check, original);
                fileSame = fileSame && BytesEqual(originalBytes[i], File.ReadAllBytes(Path.Combine(projectFolder, original.assetPath)));
                restored.Append(i == 0 ? "" : " / ").Append(original.label).Append(" HP ")
                    .Append(check != null ? check.maxHp.ToString() : "null").Append(", 수치 ").Append(check != null ? PatternText(check) : "null");
            }
            string verify = "[실험 검증] " + (valuesRestored ? "복구 완료" : "복구 실패") + " (" + restored + ") / "
                            + (fileSame ? "파일 변경 없음" : "파일이 바뀌었다!");
            if (valuesRestored && fileSame)
            {
                Debug.Log(verify);
            }
            else
            {
                problems++;
                Debug.LogError(verify);
            }

            bool cardsSame = true;
            for (int i = 0; i < FixedTargets.Length; i++)
            {
                cardsSame = cardsSame && BytesEqual(cardBytes[i], File.ReadAllBytes(Path.Combine(projectFolder, FixedTargets[i].assetPath)));
            }
            string cardVerify = "[실험 검증] 카드 에셋 5종 (곱셈 증폭·강타·타격·수비·속공) " + (cardsSame ? "파일 변경 없음" : "파일이 바뀌었다!")
                                + " (강화는 런 안의 CardInstance만 바꾼다)";
            if (cardsSame)
            {
                Debug.Log(cardVerify);
            }
            else
            {
                problems++;
                Debug.LogError(cardVerify);
            }

            Debug.Log(info.ToString().TrimEnd('\n'));
            if (!reproduced)
            {
                Debug.LogError(exp + "회복·기존 규칙이 3차 T1b와 일치하지 않았거나 확인 전에 멈췄다. 고정 대상 결과는 없다.");
            }

            // 8) 요약: ①~⑤ (회복·기존 규칙, 3차와 같은 형식) → 강화 대상별 비교
            CandidateRun cr = new CandidateRun();
            cr.version = version;
            cr.seeds = seeds;
            cr.routes = routes;
            Debug.Log(bot + "===== " + version.name + " 회복·기존 규칙 (시드 1~" + seeds + ", Docs/48 판정, 3차와 같아야 함) =====");
            PrintCandidateApplied(cr, map, enemies, tag);
            foreach (RouteResult item in routes)
            {
                problems += PrintCandidateRoute48(version.name, item, tag);
                Debug.Log(bot + version.name + " " + item.label + " 전투 1 평균 턴: 13-D 확인 예정 미해결 (봇 방어 행동 정책 영향 가능성), 통과 처리하지 않음");
            }
            PrintEliteCriterion(cr, tag);

            if (reproduced)
            {
                foreach (FixedStyle fs in fixedStyles)
                {
                    problems += PrintFixedStyle(fs, bot);
                }
            }

            string ending = bot + (finished ? "완료" : "중단됨 (여기까지의 기록은 저장됨)") + " - 실행 " + played + "판, 문제 " + problems
                            + "개, 전체 시간 " + total.Elapsed.TotalSeconds.ToString("0.0") + "초, CSV 위치: " + root;
            if (problems == 0)
            {
                Debug.Log(ending);
            }
            else
            {
                Debug.LogError(ending);
            }
        }
        finally
        {
            Application.logMessageReceived -= collect;
        }

        Directory.CreateDirectory(root);
        WriteUpgradeLog(Path.Combine(root, "upgrade_log.csv"), fixedStyles);
        Debug.Log(bot + "강화 기록 저장: " + Path.Combine(root, "upgrade_log.csv"));
        File.WriteAllText(Path.Combine(root, "summary.txt"), summary.ToString(), new UTF8Encoding(false));
        Debug.Log(bot + "요약 저장: " + Path.Combine(root, "summary.txt"));
        string desktop = System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory);
        string copyPath = Path.Combine(desktop, "13D_summary.txt");
        File.Copy(Path.Combine(root, "summary.txt"), copyPath, true);
        Debug.Log(bot + "요약 바탕화면 복사: " + copyPath);
    }

    // 회복·기존 규칙 결과를 3차 측정 T1b의 같은 조건 CSV와 시드별로 비교 (RunSummary의 Result·FinalHp)
    private static void CompareWithThirdMeasure(RouteResult item, string thirdRoot, int seeds, out int compared, out int different, string exp)
    {
        compared = 0;
        different = 0;
        foreach (StyleResult sr in item.styles)
        {
            string[] conditions = { "Heal", "Upgrade" };
            string[] folders = { sr.healFolder, sr.upgradeFolder };
            for (int c = 0; c < 2; c++)
            {
                string thirdFolder = Path.Combine(thirdRoot, item.name, sr.style.ToString(), conditions[c]);
                List<string> mine = ReadRunSummaries(folders[c], seeds);
                List<string> third = ReadRunSummaries(thirdFolder, seeds);
                for (int s = 0; s < seeds; s++)
                {
                    compared++;
                    string a = s < mine.Count ? mine[s] : "없음";
                    string b = s < third.Count ? third[s] : "없음";
                    if (a != b)
                    {
                        different++;
                        Debug.LogError(exp + "재현성 " + item.label + " " + StyleName(sr.style) + " " + conditions[c] + " 시드 " + (s + 1)
                                       + ": 이번 " + a + " / 3차 " + b);
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------
    // Phase 13-D 마무리 (Docs/53): T1b 정식 적용 뒤 판 단위 검증 (읽기만 한다)
    // 정식 에셋(T1b)으로 돌린 맵 경로 봇(Auto Play Map Routes (Phase 13-C))의 가장 최근 _13C 폴더를
    // 3차 측정 T1b 폴더와 시드별로 비교한다 (위·아래 × 수비·공격 × 회복·강화 × 200판 = 1,600판, RunSummary의 Result·FinalHp)
    // ---------------------------------------------------------------

    private const string CompareT1bName = "Compare Map Routes with 13-C3 T1b (Phase 13-D)";

    [MenuItem("Tools/Math Roguelike/" + CompareT1bName)]
    public static void CompareMapRoutesWithThirdT1b()
    {
        string exp = "[검증 13-D T1b] ";
        string botRoot = Path.Combine(Application.persistentDataPath, "RunStats_Bot");
        string thirdRoot = Path.Combine(botRoot, ThirdMeasureFolder, EnemyVersionT1b.name);
        if (!Directory.Exists(thirdRoot))
        {
            Debug.LogError(exp + "3차 측정 T1b 기록 폴더가 없다: " + thirdRoot);
            return;
        }

        // 이름이 "_13C"로 끝나는 가장 최근 폴더 (폴더 이름 앞부분이 날짜·시각이라 이름 순 = 시간 순)
        List<string> candidates = new List<string>();
        foreach (string dir in Directory.GetDirectories(botRoot))
        {
            if (Path.GetFileName(dir).EndsWith("_13C"))
            {
                candidates.Add(dir);
            }
        }
        candidates.Sort(System.StringComparer.Ordinal);
        if (candidates.Count == 0 || Path.GetFileName(candidates[candidates.Count - 1]) == FirstMeasureFolder)
        {
            Debug.LogError(exp + "새로 돌린 맵 경로 봇 기록(_13C)이 없다. Auto Play Map Routes (Phase 13-C)를 먼저 실행하자. (1차 측정 폴더 "
                           + FirstMeasureFolder + "는 비교하지 않는다)");
            return;
        }
        string latestRoot = candidates[candidates.Count - 1];

        int comparedAll = 0;
        int differentAll = 0;
        foreach (RouteResult item in MakeCandidateRoutes(latestRoot))
        {
            int compared, different;
            CompareWithThirdMeasure(item, thirdRoot, RunsPerCondition, out compared, out different, exp);
            Debug.Log(exp + item.label + " 경로: " + compared + "판 중 불일치 " + different);
            comparedAll += compared;
            differentAll += different;
        }

        string message = exp + "정식 에셋 맵 경로 봇 " + Path.GetFileName(latestRoot) + " vs 3차 " + ThirdMeasureFolder + "/T1b (판별 결과·최종 HP): "
                         + comparedAll + "판 중 불일치 " + differentAll;
        if (differentAll == 0 && comparedAll == 2 * 2 * 2 * RunsPerCondition)
        {
            Debug.Log(message + " → 일치");
        }
        else
        {
            Debug.LogError(message + " → 확인 필요");
        }
    }

    // 폴더의 CSV를 이름 순(= 시드 순)으로 앞에서 count개 읽어 보스전(전투 3) 줄을 돌려준다. 보스전까지 못 간 판은 null
    private static BossRow[] ReadBossPerSeed(string folder, int count)
    {
        BossRow[] rows = new BossRow[count];
        if (!Directory.Exists(folder))
        {
            return rows;
        }
        List<string> files = new List<string>(Directory.GetFiles(folder, "*.csv"));
        files.Sort(System.StringComparer.Ordinal);
        for (int i = 0; i < Mathf.Min(count, files.Count); i++)
        {
            foreach (string line in File.ReadAllLines(files[i]))
            {
                string[] cells = line.Split(',');
                int number, turnCount, startHp, endHp;
                if (cells[0] != "Battle" || cells.Length < 16 || !int.TryParse(cells[2], out number) || number != 3
                    || !int.TryParse(cells[5], out turnCount) || !int.TryParse(cells[6], out startHp) || !int.TryParse(cells[7], out endHp))
                {
                    continue;
                }
                rows[i] = new BossRow { turns = turnCount, loss = startHp - endHp, victory = cells[cells.Length - 1] == "Victory" };
            }
        }
        return rows;
    }

    // 경로·성향 하나의 강화 대상별 요약 (Docs/51 요약 항목 1~7). 문제 수를 돌려준다
    private static int PrintFixedStyle(FixedStyle fs, string bot)
    {
        int problems = 0;
        bool defensive = fs.sr.style == BotStyle.Defensive;
        string head = bot + "T1b " + fs.Label;
        string kind = defensive ? "정식 ③" : "참고 (③ 정식 판정은 수비형)";
        Debug.Log(bot + "===== T1b " + fs.Label + " 강화 대상 고정 (경로 " + string.Join(" → ", fs.route.route) + ") =====");

        List<RunResult> heal = fs.heal.results;
        BossRow[] healBoss = ReadBossPerSeed(fs.heal.folder, heal.Count);
        Debug.Log(head + " 회복: 클리어 " + RateOf(heal, AllIndices(heal.Count)) + " / " + BossText(healBoss, AllIndices(heal.Count)));

        List<TargetRun> conditions = new List<TargetRun> { fs.rule };
        conditions.AddRange(fs.targets);
        string bestAllName = null, bestPureName = null;
        double bestAll = double.MaxValue, bestPure = double.MaxValue;
        int bestPureCount = 0;
        foreach (TargetRun t in conditions)
        {
            List<RunResult> list = t.results;
            if (list.Count == 0)
            {
                continue;
            }
            if (list.Count != heal.Count)
            {
                problems++;
                Debug.LogError(head + " " + t.label + ": 판 수 " + list.Count + "가 회복 " + heal.Count + "과 다르다.");
                continue;
            }
            BossRow[] boss = ReadBossPerSeed(t.folder, list.Count);
            string name = head + " " + t.label;
            bool isFixed = t.cardName != null;

            // 1) 보유·대체·실제 강화된 카드 분포
            int owned = 0, fallback = 0, failed = 0;
            List<int> all = AllIndices(list.Count);
            List<int> rested = new List<int>();
            List<int> pure = new List<int>();       // 지정 카드를 실제로 강화한 판
            List<int> replaced = new List<int>();   // 대체된 판
            SortedDictionary<string, int> dist = new SortedDictionary<string, int>(System.StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                RunResult r = list[i];
                if (!r.reachedRest)
                {
                    continue;
                }
                rested.Add(i);
                if (r.targetOwned) owned++;
                if (r.fallback)
                {
                    fallback++;
                    replaced.Add(i);
                }
                if (!r.upgradeSuccess) failed++;
                if (r.upgradedCard != null)
                {
                    int n;
                    dist.TryGetValue(r.upgradedCard, out n);
                    dist[r.upgradedCard] = n + 1;
                }
                if (isFixed && r.upgradeSuccess && !r.fallback && r.upgradedCard == t.cardName)
                {
                    pure.Add(i);
                }
            }
            List<string> distText = new List<string>();
            foreach (KeyValuePair<string, int> pair in dist)
            {
                distText.Add(pair.Key + " " + pair.Value);
            }
            Debug.Log(name + " 판 수: 실행 " + list.Count + " / 휴식 도달 " + rested.Count
                      + (isFixed ? " / 지정 카드 보유 " + owned + " / 대체 " + fallback : "")
                      + " / 실제 강화된 카드: " + (distText.Count > 0 ? string.Join(", ", distText) : "없음")
                      + (failed > 0 ? " / 강화 실패 " + failed : ""));
            if (failed > 0)
            {
                problems += failed;
                Debug.LogError(name + ": 휴식 강화 실패 " + failed + "판");
            }
            if (isFixed && System.Array.IndexOf(StartDeckTargets, t.cardName) >= 0 && (fallback > 0 || owned != rested.Count))
            {
                problems += Mathf.Max(1, fallback);
                Debug.LogError(name + ": 시작 덱에 있는 카드인데 대체 " + fallback + "판 / 보유 " + owned + " (휴식 도달 " + rested.Count + ")");
            }

            // 고정 대상: CSV 수·중단 확인, 휴식 전 플레이가 회복판과 같은지 (기존 규칙은 위 Docs/48 요약에서 이미 확인)
            if (isFixed)
            {
                string plain = "13-D T1b " + fs.Label + " " + t.label;   // 두 함수가 앞에 "[봇] "을 붙인다
                problems += PrintCondition(plain, list, t.folder);
                problems += PrintPairs(plain, heal, list);
            }

            // 2) 클리어율
            Debug.Log(name + " 클리어율: 전체 " + RateOf(list, all)
                      + (isFixed ? " / 지정 카드 실제 강화 판만 " + RateOf(list, pure) + " / 대체 판 (참고) " + RateOf(list, replaced) : ""));

            // 3) ③ = 회복 − 강화 (전체 판 / 실제 강화 판의 시드만)
            double gapAll = GapOn(heal, list, all);
            StringBuilder gapText = new StringBuilder();
            gapText.Append(name).Append(" ③ 회복−강화 (").Append(kind).Append("): 전체 판 ").Append(GapText(gapAll))
                .Append(" (회복 ").Append(RateOf(heal, all)).Append(" / 강화 ").Append(RateOf(list, all)).Append(") → ").Append(GapVerdict(gapAll));
            if (isFixed)
            {
                if (pure.Count > 0)
                {
                    double gapPure = GapOn(heal, list, pure);
                    gapText.Append("\n  실제 강화 판의 시드만 ").Append(pure.Count).Append("판: ").Append(GapText(gapPure))
                        .Append(" (같은 시드 회복 ").Append(RateOf(heal, pure)).Append(" / 강화 ").Append(RateOf(list, pure)).Append(") → ").Append(GapVerdict(gapPure));
                    if (gapPure < bestPure)
                    {
                        bestPure = gapPure;
                        bestPureName = t.cardName;
                        bestPureCount = pure.Count;
                    }
                }
                else
                {
                    gapText.Append("\n  실제 강화 판의 시드만: 0판 (N/A)");
                }
                if (gapAll < bestAll)
                {
                    bestAll = gapAll;
                    bestAllName = t.cardName;
                }
            }
            Debug.Log(gapText.ToString());

            // 4) 보스전 평균 턴·HP 손실
            Debug.Log(name + " 보스전 (전체 판): " + BossText(boss, all)
                      + (isFixed ? "\n  보스전 (실제 강화 판만): " + BossText(boss, pure) + " / 같은 시드 회복판 " + BossText(healBoss, pure) : ""));

            // 5) 같은 시드 회복·강화 둘 다 클리어한 판의 보스 손실
            Debug.Log(name + " 같은 시드 둘 다 클리어 (휴식 도달 판): " + BothClearedText(heal, healBoss, list, boss, rested)
                      + (isFixed ? "\n  (실제 강화 판만): " + BothClearedText(heal, healBoss, list, boss, pure) : ""));

            // 6) 휴식 직전 HP 구간별 클리어 수
            Debug.Log(name + " 휴식 직전 HP 구간 (판수 / 회복판 클리어 / 강화판 클리어), 휴식 도달 판: " + BucketText(heal, list, rested)
                      + (isFixed ? "\n  실제 강화 판만: " + BucketText(heal, list, pure) : ""));
        }

        // 7) 고정 대상 중 ③이 가장 작은 대상
        StringBuilder best = new StringBuilder();
        best.Append(head).Append(" ③이 가장 작은 고정 대상 (").Append(kind).Append("): 전체 판 ")
            .Append(bestAllName != null ? bestAllName + " " + GapText(bestAll) + " → " + GapVerdict(bestAll) : "N/A")
            .Append(" / 실제 강화 판 시드 기준 ")
            .Append(bestPureName != null ? bestPureName + " " + GapText(bestPure) + " (" + bestPureCount + "판) → " + GapVerdict(bestPure) : "N/A");
        Debug.Log(best.ToString());
        if (defensive && bestPureName != null && System.Math.Round(bestPure, 6) > 20.0)
        {
            Debug.Log(head + " 가장 효과적인 강화 대상(" + bestPureName + ")으로도 ③이 20%p를 넘는다: "
                      + "기존 봇 강화 우선순위 편향만으로는 차이를 설명하기 어렵다 (휴식 회복량을 유일한 원인으로 단정하지 않음. 보스전 손실 감소량·HP 구간 결과와 함께 본다)");
        }
        return problems;
    }

    private static List<int> AllIndices(int count)
    {
        List<int> list = new List<int>();
        for (int i = 0; i < count; i++)
        {
            list.Add(i);
        }
        return list;
    }

    // 고른 판들의 클리어율 "00.0% (클리어/판수)"
    private static string RateOf(List<RunResult> list, List<int> idx)
    {
        int cleared = 0;
        foreach (int i in idx)
        {
            if (list[i].cleared) cleared++;
        }
        return idx.Count > 0 ? (cleared * 100.0 / idx.Count).ToString("0.0") + "% (" + cleared + "/" + idx.Count + ")" : "N/A (0판)";
    }

    // ③ = 같은 시드 묶음에서 회복 클리어율 − 강화 클리어율 (%p). 양수면 회복이 높다
    private static double GapOn(List<RunResult> heal, List<RunResult> upgrade, List<int> idx)
    {
        int h = 0, u = 0;
        foreach (int i in idx)
        {
            if (heal[i].cleared) h++;
            if (upgrade[i].cleared) u++;
        }
        return idx.Count > 0 ? (h - u) * 100.0 / idx.Count : 0.0;
    }

    private static string GapText(double gap)
    {
        return gap.ToString("+0.0;-0.0;0.0") + "%p";
    }

    // Docs/48 6장: 20%p 이하 통과 / 20 초과 ~ 21 이하 근접 미달 / 21 초과 미달
    private static string GapVerdict(double gap)
    {
        double g = System.Math.Round(gap, 6);   // 나눗셈 오차 제거
        return g <= 20.0 ? "통과" : (g <= 21.0 ? "근접 미달" : "미달");
    }

    // 고른 판들의 보스전 평균 턴(반올림 + 원본)과 평균 HP 손실 (이긴 전투 / 전체)
    private static string BossText(BossRow[] boss, List<int> idx)
    {
        int played = 0, turns = 0, lossAll = 0, wins = 0, lossWins = 0;
        foreach (int i in idx)
        {
            BossRow b = i < boss.Length ? boss[i] : null;
            if (b == null)
            {
                continue;   // 보스전까지 못 간 판
            }
            played++;
            turns += b.turns;
            lossAll += b.loss;
            if (b.victory)
            {
                wins++;
                lossWins += b.loss;
            }
        }
        if (played == 0)
        {
            return "보스전 0판";
        }
        double raw = (double)turns / played;
        return "보스전 " + played + "판: 평균 턴 " + Round1(raw).ToString("0.0") + " (원본 " + raw.ToString("0.000") + ") / 평균 HP 손실 이긴 전투 "
               + Average(lossWins, wins) + " (" + wins + "판) / 전체 " + Average(lossAll, played);
    }

    // 같은 시드에서 회복판·강화판 둘 다 클리어한 판의 보스 손실 비교
    private static string BothClearedText(List<RunResult> heal, BossRow[] healBoss, List<RunResult> up, BossRow[] upBoss, List<int> idx)
    {
        int n = 0, healLoss = 0, upLoss = 0, healTurns = 0, upTurns = 0;
        foreach (int i in idx)
        {
            BossRow h = i < healBoss.Length ? healBoss[i] : null;
            BossRow u = i < upBoss.Length ? upBoss[i] : null;
            if (!heal[i].cleared || !up[i].cleared || h == null || u == null)
            {
                continue;
            }
            n++;
            healLoss += h.loss;
            upLoss += u.loss;
            healTurns += h.turns;
            upTurns += u.turns;
        }
        if (n == 0)
        {
            return "0판";
        }
        return n + "판: 보스 손실 회복판 " + Average(healLoss, n) + " / 강화판 " + Average(upLoss, n) + " / 강화로 줄어든 손실 "
               + ((double)(healLoss - upLoss) / n).ToString("0.0") + " / 보스 턴 회복 " + Average(healTurns, n) + " → 강화 " + Average(upTurns, n);
    }

    // 휴식 직전 HP 구간별 "판수/회복판 클리어/강화판 클리어"
    private static string BucketText(List<RunResult> heal, List<RunResult> up, List<int> idx)
    {
        string[] names = { "0~9(참고)", "10~19", "20~29", "30 이상" };
        int[] count = new int[4], healCleared = new int[4], upCleared = new int[4];
        foreach (int i in idx)
        {
            if (!up[i].reachedRest)
            {
                continue;
            }
            int hp = up[i].restHp;
            int b = hp < 10 ? 0 : (hp < 20 ? 1 : (hp < 30 ? 2 : 3));
            count[b]++;
            if (heal[i].cleared) healCleared[b]++;
            if (up[i].cleared) upCleared[b]++;
        }
        List<string> parts = new List<string>();
        for (int b = 0; b < 4; b++)
        {
            parts.Add(names[b] + " " + count[b] + "/" + healCleared[b] + "/" + upCleared[b]);
        }
        return string.Join(", ", parts);
    }

    // 판마다 강화 기록 (RunStats CSV와 별도 파일). 회복·기존 규칙 판도 같이 적는다
    private static void WriteUpgradeLog(string path, List<FixedStyle> fixedStyles)
    {
        StringBuilder csv = new StringBuilder();
        csv.Append("Route,Style,Condition,Target,Seed,ReachedRest,RestHp,TargetOwned,Fallback,UpgradedCard,UpgradeSuccess,Result,FinalHp\n");
        foreach (FixedStyle fs in fixedStyles)
        {
            List<TargetRun> conditions = new List<TargetRun> { fs.heal, fs.rule };
            conditions.AddRange(fs.targets);
            foreach (TargetRun t in conditions)
            {
                bool isFixed = t.cardName != null;
                string target = isFixed ? t.cardName : (t.condition == "Rule" ? "기존 규칙" : "-");
                foreach (RunResult r in t.results)
                {
                    string result = r.stuckReason != null ? "Stuck" : (r.cleared ? "Cleared" : "Failed");
                    csv.Append(fs.route.name).Append(',').Append(fs.sr.style).Append(',').Append(t.condition).Append(',').Append(target)
                        .Append(',').Append(r.seed).Append(',').Append(r.reachedRest ? 1 : 0)
                        .Append(',').Append(r.reachedRest ? r.restHp.ToString() : "")
                        .Append(',').Append(isFixed && r.reachedRest ? (r.targetOwned ? "1" : "0") : "")
                        .Append(',').Append(isFixed && r.reachedRest ? (r.fallback ? "1" : "0") : "")
                        .Append(',').Append(r.upgradedCard ?? "")
                        .Append(',').Append(r.upgradedCard != null ? (r.upgradeSuccess ? "1" : "0") : "")
                        .Append(',').Append(result).Append(',').Append(r.finalHp).Append('\n');
                }
            }
        }
        File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true));   // BOM 포함 (엑셀 한글 깨짐 방지)
    }

    // ---------------------------------------------------------------
    // 런 1판
    // ---------------------------------------------------------------

    // route: (Phase 13-C) null이면 기존 직선 진행. 있으면 맵 모드로 이 순서대로 노드를 고른다 (13-C 측정 한정 예외, Docs/44)
    private static RunResult PlayRun(RunManager run, RunStatsRecorder recorder, BotStyle style, int seed, bool chooseUpgrade,
                                     int startMaxHp, int[] route = null, string upgradeTarget = null)
    {
        RunResult result = new RunResult();
        result.seed = seed;
        result.upgradeTarget = upgradeTarget;   // (Phase 13-D) 기록용. null이면 기존 규칙
        CombatManager combat = run.combat;

        Random.InitState(seed);   // 카드 섞기 난수
        run.rewardSeed = seed;    // 보상 난수
        run.forceLinearMode = route == null;   // (Phase 11) 기본은 직선 진행. (Phase 13-C) 경로가 있으면 맵 모드. 런타임 전용이라 씬에 저장되지 않는다
        int routeStep = 0;                      // (Phase 13-C) 경로에서 다음에 고를 칸 번호
        combat.player.startMaxHp = startMaxHp;   // (Phase 12-A) 런 시작 전에 최대 HP 지정. 씬은 저장하지 않으므로 파일은 바뀌지 않는다
        run.StartNewRun();
        recorder.ObserveRunState();

        while (result.stuckReason == null && run.runState != RunState.Cleared && run.runState != RunState.Failed)
        {
            switch (run.runState)
            {
                case RunState.InBattle:
                    PlayBattle(combat, recorder, style, result);
                    result.totalTurns += combat.turnCount;
                    if (run.currentBattle == 1)
                    {
                        result.firstBattleTurns = combat.turnCount;
                    }
                    run.CheckBattleResult();
                    if (result.stuckReason == null && run.runState == RunState.InBattle)
                    {
                        result.stuckReason = "전투가 끝났는데 런 상태가 바뀌지 않음";
                    }
                    break;
                case RunState.BattleWon:
                    ChooseReward(run, result);
                    break;
                case RunState.Resting:
                    result.reachedRest = true;
                    result.restHp = combat.player.combatant.currentHp;
                    result.traceUntilRest = result.trace.ToString();
                    ChooseRest(run, result, chooseUpgrade, upgradeTarget);
                    break;
                case RunState.OnMap:
                    // (Phase 13-C) 맵 경로 봇만 여기로 온다. 직선 진행은 OnMap이 되지 않는다
                    if (route == null || routeStep >= route.Length)
                    {
                        result.stuckReason = "맵에서 고를 경로 노드가 없음 (경로 " + routeStep + "칸 진행)";
                    }
                    else if (!run.SelectNode(route[routeStep]))
                    {
                        result.stuckReason = "경로와 맵이 맞지 않음: 노드 " + route[routeStep] + "을(를) 고를 수 없음";
                    }
                    else
                    {
                        result.trace.Append("노드 ").Append(route[routeStep]).Append(' ');
                        routeStep++;
                    }
                    break;
                default:
                    result.stuckReason = "예상하지 못한 런 상태 " + run.runState;
                    break;
            }
            recorder.ObserveRunState();
        }

        result.cleared = run.runState == RunState.Cleared;
        result.finalHp = combat.player.combatant.currentHp;
        result.trace.Append("끝 ").Append(run.runState).Append(' ').Append(result.finalHp);
        if (!result.reachedRest)
        {
            result.traceUntilRest = result.trace.ToString();
        }
        return result;
    }

    private static void PlayBattle(CombatManager combat, RunStatsRecorder recorder, BotStyle style, RunResult result)
    {
        while (combat.state == BattleState.PlayerTurn)
        {
            if (combat.turnCount > MaxTurnsPerBattle)
            {
                result.stuckReason = "한 전투가 " + MaxTurnsPerBattle + "턴을 넘음";
                return;
            }

            int cards = 0;
            while (combat.state == BattleState.PlayerTurn)
            {
                int target;
                int index = ChooseCard(combat, style, out target);
                if (index < 0)
                {
                    break;   // 쓸 카드가 없다 → 턴 종료
                }
                cards++;
                if (cards > MaxCardsPerTurn)
                {
                    result.stuckReason = "한 턴에 카드를 " + MaxCardsPerTurn + "장 넘게 사용";
                    return;
                }

                string cardName = combat.cardManager.hand[index].Name;
                if (target >= 0)
                {
                    combat.SelectEnemy(target);
                }
                if (!combat.PlayCard(index))
                {
                    result.stuckReason = "쓸 수 있다고 본 카드가 거절됨: " + cardName;
                    return;
                }
                result.trace.Append(cardName).Append('>').Append(target).Append(' ');
            }

            combat.EndPlayerTurn();   // 이미 이겼으면 아무 일도 없다
            recorder.ObserveRunState();
            result.trace.Append("| HP ").Append(combat.player.combatant.currentHp).Append(" | ");
        }
    }

    // ---------------------------------------------------------------
    // 봇의 판단 (화면에 보이는 정보만 쓴다. 뽑기 더미의 순서는 보지 않는다)
    // ---------------------------------------------------------------

    /// <summary>
    /// 지금 쓸 카드의 손패 번호를 고른다. 없으면 -1. target = 공격할 적의 칸 번호 (공격이 아니면 -1)
    /// </summary>
    private static int ChooseCard(CombatManager combat, BotStyle style, out int target)
    {
        target = -1;
        List<CardInstance> hand = combat.cardManager.hand;
        int energy = combat.player.energy;
        Combatant player = combat.player.combatant;

        // 1) 공격을 예고한 적을 카드 한 장으로 쓰러뜨릴 수 있으면 공격 (되는 카드 중 비용이 가장 낮은 것)
        int best = -1;
        foreach (EnemyController enemy in combat.livingEnemies)
        {
            if (GetIncomingDamage(enemy) <= 0)
            {
                continue;
            }
            int toughness = enemy.combatant.currentHp + enemy.combatant.block;
            for (int i = 0; i < hand.Count; i++)
            {
                CardInstance card = hand[i];
                if (card.Type == CardType.Attack && card.TargetType == TargetType.SingleEnemy && card.Cost <= energy
                    && player.GetFinalCardAttack(card.Value) >= toughness
                    && (best < 0 || card.Cost < hand[best].Cost))
                {
                    best = i;
                    target = combat.enemies.IndexOf(enemy);
                }
            }
        }
        if (best >= 0)
        {
            return best;
        }

        // 2) 수비. 수비형: 예고 피해를 다 막을 때까지 / 공격형: 절반을 막을 때까지
        int incoming = 0;
        foreach (EnemyController enemy in combat.livingEnemies)
        {
            incoming += GetIncomingDamage(enemy);
        }
        bool aggressive = style == BotStyle.Aggressive;
        int defend = incoming > player.block ? FindAffordable(hand, CardType.Defend, energy) : -1;
        if (defend >= 0 && (!aggressive || player.block * 2 < incoming))
        {
            return defend;
        }

        // 3) 쓴 뒤에도 에너지로 낼 공격 카드가 남으면 자기 강화 (같은 효과가 이미 걸려 있으면 쓰지 않는다)
        for (int i = 0; i < hand.Count; i++)
        {
            CardInstance card = hand[i];
            if (card.Type == CardType.Buff && card.TargetType == TargetType.Self && card.Cost <= energy
                && player.FindStatus(card.StatusEffect) == null
                && HasPaidAttack(hand, energy - card.Cost))
            {
                return i;
            }
        }

        // 4) 재정렬 (카드 뽑기). 공격형은 공격을 먼저 하므로 6)에서 쓴다
        int special = FindAffordable(hand, CardType.Special, energy);
        if (special >= 0 && !aggressive)
        {
            return special;
        }

        // 5) 피해가 가장 큰 공격 카드로, HP + 방어도가 가장 낮은 적을 공격
        for (int i = 0; i < hand.Count; i++)
        {
            CardInstance card = hand[i];
            if (card.Type == CardType.Attack && card.TargetType != TargetType.Self && card.Cost <= energy
                && (best < 0 || card.Value > hand[best].Value))
            {
                best = i;
            }
        }
        if (best >= 0)
        {
            target = FindWeakestEnemy(combat);
            return best;
        }

        // 6) 공격형만: 공격할 카드가 없으면 남은 에너지로 재정렬 → 수비
        //    (수비형은 위에서 이미 다 썼으므로 여기까지 오면 둘 다 -1이다)
        return special >= 0 ? special : defend;
    }

    // 이 적이 예고한 공격 피해 (공격 예고가 아니면 0)
    private static int GetIncomingDamage(EnemyController enemy)
    {
        EnemyActionData action = enemy.NextAction;
        return action != null && action.type == EnemyActionType.Attack ? enemy.GetFinalValue(action) : 0;
    }

    private static int FindAffordable(List<CardInstance> hand, CardType type, int energy)
    {
        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i].Type == type && hand[i].Cost <= energy)
            {
                return i;
            }
        }
        return -1;
    }

    // 남은 에너지로 낼 수 있는, 비용 1 이상의 공격 카드가 있는지 (0코스트 속공만 남았을 때 강화를 낭비하지 않게)
    private static bool HasPaidAttack(List<CardInstance> hand, int energy)
    {
        foreach (CardInstance card in hand)
        {
            if (card.Type == CardType.Attack && card.Cost > 0 && card.Cost <= energy)
            {
                return true;
            }
        }
        return false;
    }

    private static int FindWeakestEnemy(CombatManager combat)
    {
        EnemyController weakest = null;
        foreach (EnemyController enemy in combat.livingEnemies)
        {
            if (weakest == null || enemy.combatant.currentHp + enemy.combatant.block
                                   < weakest.combatant.currentHp + weakest.combatant.block)
            {
                weakest = enemy;
            }
        }
        return combat.enemies.IndexOf(weakest);
    }

    private static void ChooseReward(RunManager run, RunResult result)
    {
        foreach (string cardName in RewardOrder)
        {
            for (int i = 0; i < run.currentRewardOffer.Count; i++)
            {
                if (run.currentRewardOffer[i].cardName == cardName)
                {
                    result.trace.Append("보상 ").Append(cardName).Append(' ');
                    if (!run.ChooseReward(i))
                    {
                        result.stuckReason = "보상 선택이 거절됨: " + cardName;
                    }
                    return;
                }
            }
        }
        result.trace.Append("건너뛰기 ");
        if (!run.SkipReward())
        {
            result.stuckReason = "보상 건너뛰기가 거절됨";
        }
    }

    // upgradeTarget: (Phase 13-D) 강화할 카드 이름. 후보에 있으면 그 카드(처음 찾은 1장), 없으면 기존 규칙으로 대체.
    //                null이면 지정 블록을 건너뛰어 기존과 완전히 같은 순서로 고른다
    private static void ChooseRest(RunManager run, RunResult result, bool chooseUpgrade, string upgradeTarget = null)
    {
        if (!chooseUpgrade)
        {
            result.trace.Append("회복 ");
            if (!run.RestHeal())
            {
                result.stuckReason = "휴식 회복이 거절됨";
            }
            return;
        }

        List<CardInstance> candidates = run.GetRestUpgradeCandidates();
        if (candidates.Count == 0)
        {
            result.stuckReason = "강화할 카드가 없음";
            return;
        }
        CardInstance chosen = null;
        if (upgradeTarget != null)
        {
            chosen = candidates.Find(card => card.data.cardName == upgradeTarget);
            result.targetOwned = chosen != null;
            result.fallback = chosen == null;   // 없으면 아래 기존 규칙으로 대체
        }
        if (chosen == null)
        {
            foreach (string cardName in UpgradeOrder)
            {
                chosen = candidates.Find(card => card.data.cardName == cardName);
                if (chosen != null)
                {
                    break;
                }
            }
        }
        if (chosen == null)
        {
            chosen = candidates[0];
        }
        result.trace.Append("강화 ").Append(chosen.data.cardName).Append(' ');
        result.upgradedCard = chosen.data.cardName;
        result.upgradeSuccess = run.RestUpgrade(chosen);
        if (!result.upgradeSuccess)
        {
            result.stuckReason = "휴식 강화가 거절됨";
        }
    }

    // ---------------------------------------------------------------
    // 요약
    // ---------------------------------------------------------------

    private static string StyleName(BotStyle style)
    {
        return style == BotStyle.Aggressive ? "공격형" : "수비형";
    }

    private static void PrintSummary(List<StyleResult> styles, string root, bool finished)
    {
        int problems = 0;
        foreach (StyleResult item in styles)
        {
            string label = StyleName(item.style);
            problems += PrintCondition(label + " 회복만", item.heal, item.healFolder);
            problems += PrintCondition(label + " 강화만", item.upgrade, item.upgradeFolder);
            problems += PrintPairs(label, item.heal, item.upgrade);
        }

        string ending = "[봇] " + (finished ? "완료" : "사용자가 취소함 (여기까지의 기록은 저장됨)") + " - 문제 " + problems
                        + "개, CSV 위치: " + root;
        if (problems == 0)
        {
            Debug.Log(ending);
        }
        else
        {
            Debug.LogError(ending);
        }
    }

    // 같은 시드끼리 비교하고 (휴식까지 간 판만. 그 전에 끝난 판은 두 조건이 똑같다), 문제 수를 돌려준다
    private static int PrintPairs(string label, List<RunResult> heal, List<RunResult> upgrade)
    {
        int problems = 0, pairs = 0, both = 0, onlyHeal = 0, onlyUpgrade = 0, neither = 0;
        for (int i = 0; i < Mathf.Min(heal.Count, upgrade.Count); i++)
        {
            RunResult h = heal[i];
            RunResult u = upgrade[i];
            if (h.traceUntilRest != u.traceUntilRest)
            {
                problems++;
                Debug.LogError("[봇] " + label + " 시드 " + h.seed + ": 휴식 전 플레이가 두 조건에서 다르다.");
            }
            if (!h.reachedRest || !u.reachedRest)
            {
                continue;
            }
            pairs++;
            if (h.cleared && u.cleared) both++;
            else if (h.cleared) onlyHeal++;
            else if (u.cleared) onlyUpgrade++;
            else neither++;
        }
        Debug.Log("[봇] " + label + " 같은 시드 비교 (휴식까지 간 " + pairs + "판): 둘 다 클리어 " + both + " / 회복만 클리어 " + onlyHeal
                  + " / 강화만 클리어 " + onlyUpgrade + " / 둘 다 실패 " + neither);
        return problems;
    }

    // 조건 하나의 요약을 쓰고, 문제 수를 돌려준다
    private static int PrintCondition(string label, List<RunResult> results, string folder)
    {
        int problems = 0, cleared = 0, rested = 0, restHp = 0, clearedHp = 0, turns = 0, firstTurns = 0;
        foreach (RunResult result in results)
        {
            turns += result.totalTurns;
            firstTurns += result.firstBattleTurns;
            if (result.cleared)
            {
                cleared++;
                clearedHp += result.finalHp;
            }
            if (result.reachedRest)
            {
                rested++;
                restHp += result.restHp;
            }
            if (result.stuckReason != null)
            {
                problems++;
                Debug.LogError("[봇] " + label + " 시드 " + result.seed + " 중단: " + result.stuckReason);
            }
        }

        int files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.csv").Length : 0;
        if (files != results.Count)
        {
            problems++;
            Debug.LogError("[봇] " + label + ": CSV " + files + "개, 플레이 " + results.Count + "판으로 수가 다르다.");
        }

        Debug.Log("[봇] " + label + " " + results.Count + "판: 클리어 " + cleared + " (" + Average(cleared * 100, results.Count) + "%)"
                  + " / 휴식 도달 " + rested + " / 휴식 전 평균 HP " + Average(restHp, rested)
                  + " / 클리어 시 평균 HP " + Average(clearedHp, cleared) + " / 평균 턴 " + Average(turns, results.Count)
                  + " (전투 1 " + Average(firstTurns, results.Count) + ")"
                  + " / CSV " + files + "개");
        return problems;
    }

    private static string Average(int sum, int count)
    {
        return count > 0 ? ((float)sum / count).ToString("0.0") : "N/A";
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }
}
