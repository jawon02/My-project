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
                                      string folder, List<RunResult> results, int runs, int startMaxHp, int[] route = null)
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
            results.Add(PlayRun(run, recorder, style, seed, chooseUpgrade, startMaxHp, route));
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
    // 런 1판
    // ---------------------------------------------------------------

    // route: (Phase 13-C) null이면 기존 직선 진행. 있으면 맵 모드로 이 순서대로 노드를 고른다 (13-C 측정 한정 예외, Docs/44)
    private static RunResult PlayRun(RunManager run, RunStatsRecorder recorder, BotStyle style, int seed, bool chooseUpgrade,
                                     int startMaxHp, int[] route = null)
    {
        RunResult result = new RunResult();
        result.seed = seed;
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
                    ChooseRest(run, result, chooseUpgrade);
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

    private static void ChooseRest(RunManager run, RunResult result, bool chooseUpgrade)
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
        foreach (string cardName in UpgradeOrder)
        {
            chosen = candidates.Find(card => card.data.cardName == cardName);
            if (chosen != null)
            {
                break;
            }
        }
        if (chosen == null)
        {
            chosen = candidates[0];
        }
        result.trace.Append("강화 ").Append(chosen.data.cardName).Append(' ');
        if (!run.RestUpgrade(chosen))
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
