using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// [에디터 전용] 전투 UI 테스트 씬을 자동으로 만들어 주는 메뉴 (Phase 5-A, 5-B에서 클릭 연결 추가).
/// 5-B: 카드 칸·적 칸에 CombatManager와 칸 번호를 연결하고, 카드 칸에 CanvasGroup(흐리게 표시용)을 붙인다.
/// 5-C: 승리·패배 패널(다시 시작 버튼)을 만든다.
///
/// 메뉴: Tools > Math Roguelike > Build Phase4 Test Scene (Phase 5-C)
///  4-A·4-B 테스트 구성 씬 Assets/Scenes/BattleUITest_Phase4.unity 를 만든다.
///  테스트 카드 6종·테스트 적 2종을 Assets/_Project/Data/Test 에 만든다 (이미 있으면 그대로 사용).
///  재정렬·타격·수비·슬라임은 정식 에셋을 참조만 한다. 플레이어 체력 20은 이 씬의 Player에만 넣는다.
///
/// 메뉴: Tools > Math Roguelike > Build Phase6 Test Scene (Phase 6-C)
///  수학 카드 테스트 씬 Assets/Scenes/BattleUITest_Phase6.unity 를 만든다.
///  덧셈 강화·곱셈 증폭을 Assets/_Project/Data/Test 에 만든다 (이미 있으면 그대로 사용).
///  6-C: 모든 메뉴의 카드 칸에 공식 글자(FormulaText)를 만든다 (공식이 없는 카드는 숨김).
///
/// 메뉴: Tools > Math Roguelike > Build Battle UI Scene
///  1) TMP Essential Resources가 있는지 확인 (없으면 안내하고 멈춘다)
///  2) Noto Sans KR 폰트로 TextMeshPro Font Asset(Dynamic)을 만든다 (이미 있으면 그대로 쓴다)
///  3) Assets/Scenes/BattleUITest.unity 를 열거나 새로 만든다 (SampleScene은 건드리지 않는다)
///  4) 이 메뉴가 만드는 루트 오브젝트 [Battle] [BattleUI] [EventSystem] 이 이미 있으면 지우고 새로 만든다
///     → 여러 번 눌러도 중복 생성되지 않는다. (대신 이 세 오브젝트 안에서 손으로 바꾼 값은 초기화된다)
///  5) 전투 로직 오브젝트 + Canvas + 화면 UI를 만들고 서로 연결한 뒤 씬을 저장한다
///
/// 메뉴: Tools > Math Roguelike > Check Font Glyphs
///  폰트에 한글·영문·숫자·수학 기호가 있는지 검사해서 없는 글자를 콘솔에 출력한다.
///
/// Editor 폴더 안에 있으므로 게임 빌드에는 포함되지 않는다.
/// </summary>
public static class BattleUISceneBuilder
{
    // ---------------------------------------------------------------
    // 경로와 이름
    // ---------------------------------------------------------------
    private const string ScenePath = "Assets/Scenes/BattleUITest.unity";
    private const string Phase4ScenePath = "Assets/Scenes/BattleUITest_Phase4.unity";   // Phase 5-C 테스트 구성 씬
    private const int Phase4PlayerMaxHp = 20;   // 테스트 구성 씬의 Player에만 적용 (패배 화면 확인용, 정식 값 70은 그대로)
    private const string Phase6ScenePath = "Assets/Scenes/BattleUITest_Phase6.unity";   // Phase 6-C 수학 카드 테스트 씬
    private const string MainRunScenePath = "Assets/Scenes/MainRun.unity";                // Phase 7-C 정식 런 씬
    private const int MainRunPlayerMaxHp = 76;  // Phase 12-A A76 정식 적용 (Docs/39). MainRun 씬 Player에만 적용 (코드 기본값 70은 그대로)
    private const string StandardPoolPath = "Assets/_Project/Data/Pools/StandardCardPool.asset";   // 정식 보상 카드 풀
    private const int RewardSlotCount = 3;                                                // 보상 카드 칸 수
    private const int RestSlotCount = 15;                                                 // 휴식 강화 후보 카드 칸 수 (Phase 8-B, 5열 × 3줄)
    private const string MainRunTestScenePath = "Assets/Scenes/MainRun_Test.unity";       // Phase 7-C 런 수동 테스트 씬 (빌드 제외)
    private const int TestRunSlimeHp = 15;                                                // 테스트 슬라임 체력 (처음 만들 때만 사용)

    private const string FontFolder = "Assets/_Project/Fonts";
    private const string RegularTtfPath = FontFolder + "/NotoSansKR-Regular.ttf";
    private const string BoldTtfPath = FontFolder + "/NotoSansKR-Bold.ttf";
    private const string RegularFontAssetPath = FontFolder + "/NotoSansKR-Regular SDF.asset";
    private const string BoldFontAssetPath = FontFolder + "/NotoSansKR-Bold SDF.asset";
    private const string TitleTtfPath = FontFolder + "/NotoSerifKR-Bold.ttf";               // Phase 10-B: 제목 폰트 (Docs/16 Q4)
    private const string TitleFontAssetPath = FontFolder + "/NotoSerifKR-Bold SDF.asset";

    // Phase 10-B: UI 테마 에셋과 테마에 연결할 그림 경로 (ArtImportSetup과 같은 파일)
    private const string UIThemeFolder = "Assets/_Project/Data/UI";
    private const string UIThemePath = UIThemeFolder + "/UITheme.asset";
    private const string ArtFolder = "Assets/_Project/Art";

    private const string CardFolder = "Assets/_Project/Data/Cards";
    private const string MathMultiplyCardPath = CardFolder + "/MathMultiply.asset";         // Phase 10-C: 그림을 연결할 카드
    private const string MathMultiplyArtPath = "/Cards/Art/Card_MathMultiply.png";          // Art 폴더 아래 경로
    private const float RewardCardWidth = 280f;                                             // Phase 10-C: 보상 카드 폭 (높이 = 폭 × 1.5)
    private const string EnemyFolder = "Assets/_Project/Data/Enemies";
    private const string SlimePortraitPath = "/Enemies/Enemy_Slime.png";                    // Phase 10-D: 슬라임 그림 (Art 폴더 아래 경로)
    private const float EnemySlotMinWidth = 240f;                                           // Phase 10-D: 적이 많을 때 줄어드는 최소 폭
    private const string DataFolder = "Assets/_Project/Data";
    private const string TestFolder = DataFolder + "/Test";   // 테스트 전용 카드·적 (정식 폴더와 분리)
    private const string MapFolder = DataFolder + "/Maps";    // Phase 11-3: 정식 구역 맵 (MapAssetMenu가 만든다)

    private const string BattleRootName = "[Battle]";
    private const string UIRootName = "[BattleUI]";
    private const string EventSystemName = "[EventSystem]";

    private const int HandSlotCount = 10;   // 손패 최대 장수와 같게 (CardManager.maxHandSize 기본값)

    // 수학 기호 검사용 글자 (한글·영문·숫자·기본 기호·수학 기호)
    private const string GlyphTestText =
        "가나다라마바사 전투피해방어도공격력강화회복드로우승리패배 ABCXYZabcxyz 0123456789 " +
        "+-=()[]{}/%.,:;!?<>·◀ " +
        "−×÷≠≤≥±√∑∫πθ∞²³½Δ∂′";

    // 만들 때 쓰는 폰트 (메뉴 실행 중에만 사용)
    private static TMP_FontAsset regularFont;
    private static TMP_FontAsset boldFont;
    private static TMP_FontAsset titleFont;   // Phase 10-B: 화면·패널 제목 (Noto Serif KR, 없으면 boldFont)
    private static int builtSceneCount;       // Build All Scenes가 실제로 저장된 씬 수를 세는 용도
    private static UITheme theme;             // Phase 10-B: 색·폰트를 꺼내 쓰는 테마 (메뉴 실행 중에만 사용)

    // ---------------------------------------------------------------
    // 메뉴 1: 씬 만들기
    // ---------------------------------------------------------------

    /// <summary>
    /// 아래 씬 메뉴 5개를 한 번에 실행한다. UI 배치를 바꾼 뒤에 쓴다.
    /// MainRun을 마지막에 만들어서, 끝나면 바로 Play로 확인할 수 있다.
    /// </summary>
    [MenuItem("Tools/Math Roguelike/Build All Scenes")]
    public static void BuildAllScenes()
    {
        // 안내 창이 씬마다 5번 뜨지 않도록 여기서 먼저 한 번 확인한다
        if (!CanBuild("Build All Scenes") || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        builtSceneCount = 0;
        BuildBattleUIScene();
        BuildPhase4TestScene();
        BuildPhase6TestScene();
        BuildMainRunTestScene();
        BuildMainRunScene();

        string result = "[BattleUISceneBuilder] 전체 씬 만들기: " + builtSceneCount + " / 5 완료";
        if (builtSceneCount == 5)
        {
            Debug.Log(result);
        }
        else
        {
            Debug.LogError(result + " (만들지 못한 씬이 있다. 위쪽 에러 확인)");
        }
    }

    /// <summary>기본 구성: 정식 시작 덱 10장, 슬라임 2마리, 플레이어 체력 70 (PlayerController 기본값)</summary>
    [MenuItem("Tools/Math Roguelike/Build Battle UI Scene")]
    public static void BuildBattleUIScene()
    {
        if (!CanBuild("Build Battle UI Scene"))
        {
            return;
        }

        // 전투 데이터 에셋 불러오기 (SampleScene과 같은 구성)
        List<CardData> startingDeck = LoadStartingDeck();
        EnemyData slime = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyFolder + "/Slime.asset");
        if (startingDeck == null || slime == null)
        {
            EditorUtility.DisplayDialog("데이터 없음", "카드 또는 적 에셋을 찾지 못했습니다. 콘솔 에러를 확인해 주세요.", "확인");
            return;
        }

        // playerMaxHp = 0 → PlayerController 기본값(70)을 그대로 쓴다
        BuildScene(ScenePath, startingDeck, new List<EnemyData> { slime, slime }, 0);
    }

    /// <summary>
    /// 정식 런 씬 (Phase 7-C): Build Battle UI Scene과 같은 구성 + RunManager.
    /// 정식 시작 덱 10장, 슬라임 2, 체력 76(Phase 12-A A76, 이 씬 Player에만 적용), 전투 3번, 보상 풀 = Data/Pools/StandardCardPool, 보상 시드 0(무작위).
    /// 런 시작은 RunManager가 한다 (CombatManager.startOnPlay = false → 런이 두 번 시작되지 않게).
    /// </summary>
    [MenuItem("Tools/Math Roguelike/Build MainRun Scene")]
    public static void BuildMainRunScene()
    {
        if (!CanBuild("Build MainRun Scene"))
        {
            return;
        }

        List<CardData> startingDeck = LoadStartingDeck();
        EnemyData slime = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyFolder + "/Slime.asset");
        CardPool pool = AssetDatabase.LoadAssetAtPath<CardPool>(StandardPoolPath);
        if (startingDeck == null || slime == null || pool == null)
        {
            EditorUtility.DisplayDialog("데이터 없음",
                "카드·적·카드 풀 에셋 중 찾지 못한 것이 있습니다.\n" + StandardPoolPath + "\n콘솔 에러를 확인해 주세요.", "확인");
            return;
        }

        // Phase 11-3: 구역 맵 (없으면 만들고, 있으면 그대로 쓴다)
        List<MapData> zones = LoadZones(MapFolder + "/MainRun_Zone1.asset");
        if (zones == null)
        {
            return;
        }

        BuildScene(MainRunScenePath, startingDeck, new List<EnemyData> { slime, slime }, MainRunPlayerMaxHp, pool, true, zones);
    }

    /// <summary>
    /// Phase 11-3: 구역 맵 에셋을 순서대로 불러온다. 먼저 MapAssetMenu.CreateMapAssets()로 없는 에셋만 만든다 (있는 에셋은 그대로).
    /// 하나라도 찾지 못하면 대화상자를 띄우고 null.
    /// </summary>
    private static List<MapData> LoadZones(params string[] paths)
    {
        MapAssetMenu.CreateMapAssets();
        List<MapData> zones = new List<MapData>();
        foreach (string path in paths)
        {
            MapData map = AssetDatabase.LoadAssetAtPath<MapData>(path);
            if (map == null)
            {
                EditorUtility.DisplayDialog("데이터 없음", "맵 에셋을 찾지 못했습니다.\n" + path + "\n콘솔 에러를 확인해 주세요.", "확인");
                return null;
            }
            zones.Add(map);
        }
        return zones;
    }

    /// <summary>
    /// 런 수동 테스트 씬 (Phase 7-C): MainRun과 같은 구성인데 적만 체력 15의 "테스트 슬라임"(Data/Test)이다.
    /// 정식 슬라임(체력 40)으로는 전투 3까지 이기기 어려워서, 런 클리어 확인용으로 따로 둔다.
    /// 정식 MainRun 씬·정식 Slime.asset은 바뀌지 않고, 빌드 씬 목록에도 넣지 않는다.
    /// </summary>
    [MenuItem("Tools/Math Roguelike/Build MainRun Test Scene")]
    public static void BuildMainRunTestScene()
    {
        if (!CanBuild("Build MainRun Test Scene"))
        {
            return;
        }

        List<CardData> startingDeck = LoadStartingDeck();
        EnemyData slime = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyFolder + "/Slime.asset");
        CardPool pool = AssetDatabase.LoadAssetAtPath<CardPool>(StandardPoolPath);
        if (startingDeck == null || slime == null || pool == null)
        {
            EditorUtility.DisplayDialog("데이터 없음",
                "카드·적·카드 풀 에셋 중 찾지 못한 것이 있습니다.\n" + StandardPoolPath + "\n콘솔 에러를 확인해 주세요.", "확인");
            return;
        }

        EnsureTestFolder();
        EnemyData testSlime = GetOrCreateTestSlime(slime);

        // Phase 11-3: 테스트 구역 맵 2개 (구역 전환 확인용)
        List<MapData> zones = LoadZones(TestFolder + "/Test_MapZone1.asset", TestFolder + "/Test_MapZone2.asset");
        if (zones == null)
        {
            return;
        }

        BuildScene(MainRunTestScenePath, startingDeck, new List<EnemyData> { testSlime, testSlime }, 0, pool, true, zones);
    }

    /// <summary>
    /// 테스트 슬라임 (Data/Test/Test_RunSlime.asset): 정식 슬라임을 복사해서 이름과 체력(15)만 바꾼다. 행동 패턴은 정식과 같다.
    /// 이미 있으면 새로 만들지도, 값을 바꾸지도 않는다. (체력은 인스펙터에서 바꿀 수 있다)
    /// </summary>
    private static EnemyData GetOrCreateTestSlime(EnemyData formalSlime)
    {
        string path = TestFolder + "/Test_RunSlime.asset";
        EnemyData existing = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (existing != null)
        {
            return existing;
        }

        EnemyData enemy = Object.Instantiate(formalSlime);   // 정식 슬라임의 값 전체를 복사 (원본은 그대로)
        enemy.enemyName = "테스트 슬라임";
        enemy.maxHp = TestRunSlimeHp;
        AssetDatabase.CreateAsset(enemy, path);
        AssetDatabase.SaveAssets();
        Debug.Log("[BattleUISceneBuilder] 테스트 적 생성: " + path + " (체력 " + TestRunSlimeHp + ")");
        return enemy;
    }

    /// <summary>
    /// 빌드 씬 등록 (Phase 7-C): File > Build Profiles의 씬 목록을 [MainRun] 하나로 설정한다.
    /// SampleScene·테스트 씬은 목록에서만 빠지고 파일은 그대로 남는다. (Unity API로 설정, 설정 파일을 직접 고치지 않음)
    /// MainRun 수동 테스트를 통과한 뒤에 실행한다.
    /// </summary>
    [MenuItem("Tools/Math Roguelike/Register MainRun Build Scene")]
    public static void RegisterMainRunBuildScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainRunScenePath) == null)
        {
            EditorUtility.DisplayDialog("Register MainRun Build Scene",
                "MainRun 씬이 없습니다.\n" + MainRunScenePath + "\n\n먼저 Build MainRun Scene 메뉴를 실행해 주세요.", "확인");
            return;
        }
        EditorBuildSettings.scenes = new EditorBuildSettingsScene[]
        {
            new EditorBuildSettingsScene(MainRunScenePath, true)
        };
        Debug.Log("[BattleUISceneBuilder] 빌드 씬 목록을 [" + MainRunScenePath + "] 하나로 설정했다. (다른 씬 파일은 그대로)");
    }

    /// <summary>
    /// 4-A·4-B 테스트 구성 (Phase 5-C): 테스트 덱 9장(각 1장), 아군 테스트 적·주술사·슬라임, 플레이어 체력 20.
    /// 테스트 카드·적 에셋은 Data/Test에 만든다 (이미 있으면 그대로 사용). 정식 시작 덱·정식 데이터는 건드리지 않는다.
    /// </summary>
    [MenuItem("Tools/Math Roguelike/Build Phase4 Test Scene")]
    public static void BuildPhase4TestScene()
    {
        if (!CanBuild("Build Phase4 Test Scene"))
        {
            return;
        }

        // 기존 정식 에셋 재사용 (새로 만들지 않는다)
        CardData strike = LoadCard("Strike");
        CardData guard = LoadCard("Guard");
        CardData reorder = LoadCard("TestSpecial");   // 재정렬
        EnemyData slime = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyFolder + "/Slime.asset");
        if (strike == null || guard == null || reorder == null || slime == null)
        {
            EditorUtility.DisplayDialog("데이터 없음", "정식 카드 또는 슬라임 에셋을 찾지 못했습니다. 콘솔 에러를 확인해 주세요.", "확인");
            return;
        }

        // 테스트 전용 에셋 (Data/Test, 없을 때만 생성)
        EnsureTestFolder();
        CardData focus = GetOrCreateTestCard("Test_Focus", "집중", CardType.Buff, TargetType.Self, 2, 3, StatusEffectType.AttackUp, 2);
        CardData weaken = GetOrCreateTestCard("Test_Weaken", "약화", CardType.Buff, TargetType.SingleEnemy, 2, 3, StatusEffectType.AttackDown, 2);
        CardData sturdy = GetOrCreateTestCard("Test_Sturdy", "견고", CardType.Buff, TargetType.Self, 2, 3, StatusEffectType.DefenseUp, 2);
        CardData crack = GetOrCreateTestCard("Test_Crack", "균열", CardType.Buff, TargetType.SingleEnemy, 2, 3, StatusEffectType.DefenseDown, 2);
        CardData sweep = GetOrCreateTestCard("Test_Sweep", "휩쓸기", CardType.Attack, TargetType.AllEnemies, 4, 6, StatusEffectType.None, 0);
        CardData randomShot = GetOrCreateTestCard("Test_RandomShot", "난사", CardType.Attack, TargetType.RandomEnemy, 7, 10, StatusEffectType.None, 0);

        EnemyData allyTest = GetOrCreateTestEnemy("Test_AllyEnemy", "아군 테스트 적", 20, new List<EnemyActionData>
        {
            MakeAction(EnemyActionType.Attack, 5, StatusEffectType.None, 0)
        });
        EnemyData shaman = GetOrCreateTestEnemy("Test_Shaman", "주술사", 30, new List<EnemyActionData>
        {
            MakeAction(EnemyActionType.SelfBuff, 2, StatusEffectType.AttackUp, 2),
            MakeAction(EnemyActionType.Attack, 4, StatusEffectType.None, 0),
            MakeAction(EnemyActionType.AllyBuff, 2, StatusEffectType.AttackUp, 2),
            MakeAction(EnemyActionType.AllyHeal, 6, StatusEffectType.None, 0)
        });
        AssetDatabase.SaveAssets();

        // 테스트 덱 9장 (각 1장). 이 씬의 CardManager에만 들어가므로 정식 시작 덱은 바뀌지 않는다.
        List<CardData> testDeck = new List<CardData>
        {
            focus, weaken, sturdy, crack, sweep, randomShot, reorder, strike, guard
        };
        // 적 배치 = 행동 순서: 아군 테스트 적 → 주술사 → 슬라임
        List<EnemyData> testEnemies = new List<EnemyData> { allyTest, shaman, slime };

        BuildScene(Phase4ScenePath, testDeck, testEnemies, Phase4PlayerMaxHp);
    }

    /// <summary>
    /// 수학 카드 테스트 구성 (Phase 6-C, 사용자 승인 Q8): 덱 6장(각 1장) = 덧셈 강화·곱셈 증폭·집중·휩쓸기·난사·타격,
    /// 적 슬라임 2마리, 플레이어 체력 70(기본값). 수학 카드 2종은 Data/Test에 만든다 (이미 있으면 그대로 사용).
    /// 정식 시작 덱·정식 데이터는 건드리지 않는다.
    /// </summary>
    [MenuItem("Tools/Math Roguelike/Build Phase6 Test Scene")]
    public static void BuildPhase6TestScene()
    {
        if (!CanBuild("Build Phase6 Test Scene"))
        {
            return;
        }

        // 기존 정식 에셋 재사용 (새로 만들지 않는다)
        CardData strike = LoadCard("Strike");
        EnemyData slime = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyFolder + "/Slime.asset");
        if (strike == null || slime == null)
        {
            EditorUtility.DisplayDialog("데이터 없음", "정식 카드 또는 슬라임 에셋을 찾지 못했습니다. 콘솔 에러를 확인해 주세요.", "확인");
            return;
        }

        EnsureTestFolder();
        // 수학 테스트 카드 (Docs/01 10-2 표, Phase 6). 이미 있으면 그대로 사용
        CardData mathAdd = GetOrCreateMathTestCard("Test_MathAdd", "덧셈 강화", StatusEffectType.MathAttackUp, 2, 3, "+2", "+3");
        CardData mathMultiply = GetOrCreateMathTestCard("Test_MathMultiply", "곱셈 증폭", StatusEffectType.AttackMultiplier, 2, 3, "×2", "×3");
        // 기존 테스트 카드 (Phase4 메뉴와 같은 값. 이미 있으면 그대로 사용 → 중복 에셋 없음)
        CardData focus = GetOrCreateTestCard("Test_Focus", "집중", CardType.Buff, TargetType.Self, 2, 3, StatusEffectType.AttackUp, 2);
        CardData sweep = GetOrCreateTestCard("Test_Sweep", "휩쓸기", CardType.Attack, TargetType.AllEnemies, 4, 6, StatusEffectType.None, 0);
        CardData randomShot = GetOrCreateTestCard("Test_RandomShot", "난사", CardType.Attack, TargetType.RandomEnemy, 7, 10, StatusEffectType.None, 0);
        AssetDatabase.SaveAssets();

        // 테스트 덱 6장 (각 1장). 이 씬의 CardManager에만 들어가므로 정식 시작 덱은 바뀌지 않는다.
        List<CardData> testDeck = new List<CardData>
        {
            mathAdd, mathMultiply, focus, sweep, randomShot, strike
        };

        // playerMaxHp = 0 → PlayerController 기본값(70)을 그대로 쓴다
        BuildScene(Phase6ScenePath, testDeck, new List<EnemyData> { slime, slime }, 0);
    }

    /// <summary>메뉴 공통 준비: Play 모드 확인, TMP 리소스 확인, 폰트 에셋 준비. 실패하면 안내하고 false.</summary>
    private static bool CanBuild(string menuName)
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(menuName, "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return false;
        }

        // TMP Essential Resources 확인
        if (Resources.Load<TMP_Settings>("TMP Settings") == null)
        {
            EditorUtility.DisplayDialog("TMP Essential Resources 필요",
                "TextMeshPro 기본 리소스가 아직 없습니다.\n\n" +
                "Window > TextMeshPro > Import TMP Essential Resources 를 눌러 Import한 뒤\n" +
                "이 메뉴를 다시 실행해 주세요.", "확인");
            return false;
        }

        // 폰트 에셋 (없으면 만들고, 있으면 그대로 사용)
        regularFont = GetOrCreateFontAsset(RegularTtfPath, RegularFontAssetPath);
        boldFont = GetOrCreateFontAsset(BoldTtfPath, BoldFontAssetPath);
        if (regularFont == null)
        {
            EditorUtility.DisplayDialog("폰트 없음",
                "한글 폰트를 찾을 수 없습니다.\n" + RegularTtfPath + "\n\n" +
                "Project 창에서 NotoSansKR-Regular.ttf 가 위 위치에 있는지 확인해 주세요.", "확인");
            return false;
        }
        if (boldFont == null)
        {
            boldFont = regularFont;   // Bold가 없으면 Regular로 대신한다
        }

        // Phase 10-B: UI 테마 (없으면 만들고, 있으면 그대로 사용). 글자 폰트는 테마에서 꺼낸다
        // → 사용자가 테마 인스펙터에서 폰트를 바꾸면 그 폰트로 만들어진다.
        theme = GetOrCreateUITheme();
        LinkCardArtwork();   // Phase 10-C: 곱셈 증폭 카드 그림 연결 (비어 있을 때만)
        LinkEnemyPortrait(); // Phase 10-D: 슬라임 그림 연결 (정식·테스트 슬라임, 비어 있을 때만)
        if (theme.bodyFont != null)
        {
            regularFont = theme.bodyFont;
        }
        if (theme.boldFont != null)
        {
            boldFont = theme.boldFont;
        }
        titleFont = theme.titleFont != null ? theme.titleFont : boldFont;   // Serif가 없으면 Bold로 대신 (Docs/16 Q4)
        return true;
    }

    /// <summary>
    /// 씬을 열거나 새로 만들고, 이 메뉴가 만드는 루트 오브젝트를 지운 뒤 다시 만들어 저장한다. (두 메뉴 공용)
    /// playerMaxHp: 0이면 PlayerController 기본값을 그대로 쓰고, 0보다 크면 이 씬의 Player에만 그 값을 넣는다.
    /// addRunManager (Phase 7-C): true면 [Battle]에 RunManager를 추가하고 화면(BattleUI·보상 칸)에 연결한다. (MainRun 전용)
    ///  false(기본)면 지금까지와 똑같다.
    /// runZones (Phase 11-3): RunManager의 구역 맵 (첫 구역 → 최종 구역). 비어 있으면 직선 진행.
    /// </summary>
    private static void BuildScene(string scenePath, List<CardData> deck, List<EnemyData> enemyDatas, int playerMaxHp,
                                   CardPool runRewardPool = null, bool addRunManager = false, List<MapData> runZones = null)
    {
        // 씬 열기 (지금 열린 씬에 저장 안 한 변경이 있으면 저장할지 먼저 묻는다)
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;   // 사용자가 취소
        }
        Scene scene;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null)
        {
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }
        else
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }

        // 이 메뉴가 만든 오브젝트가 이미 있으면 지운다 (중복 방지)
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == BattleRootName || root.name == UIRootName || root.name == EventSystemName)
            {
                Object.DestroyImmediate(root);
            }
        }

        // 만들기
        CombatManager combat = BuildBattleObjects(deck, enemyDatas, playerMaxHp);
        GameObject canvas = BuildCanvas(combat);
        BuildEventSystem();

        if (addRunManager)
        {
            // Phase 11-4: MainRun_Test는 테스트 기록(RunStats_Test), 그 외(MainRun)는 정식 기록(RunStats)
            RunRecordMode recordMode = scenePath == MainRunTestScenePath ? RunRecordMode.Test : RunRecordMode.Production;
            AddRunManager(combat, canvas.GetComponent<BattleUI>(), runRewardPool, runZones, recordMode);
        }

        // 키보드 충돌 방지: 모든 버튼·Selectable의 Navigation을 None으로 (방향키·Tab으로 UI가 움직이지 않게, 꺼진 결과 패널 버튼 포함)
        foreach (Selectable selectable in canvas.GetComponentsInChildren<Selectable>(true))
        {
            Navigation nav = selectable.navigation;
            nav.mode = Navigation.Mode.None;
            selectable.navigation = nav;
        }

        // 저장
        EditorSceneManager.MarkSceneDirty(scene);
        if (EditorSceneManager.SaveScene(scene, scenePath))
        {
            builtSceneCount++;
        }
        Selection.activeGameObject = canvas;
        Debug.Log("[BattleUISceneBuilder] 완료: " + scenePath + " (Play를 누르면 전투가 시작된다. 조작은 카드·적·턴 종료 클릭 또는 숫자키 / Space / ← → Tab)");
    }

    // ---------------------------------------------------------------
    // 메뉴 2: 폰트 글자 검사
    // ---------------------------------------------------------------

    [MenuItem("Tools/Math Roguelike/Check Font Glyphs")]
    public static void CheckFontGlyphs()
    {
        CheckOneFont(RegularFontAssetPath);
        CheckOneFont(BoldFontAssetPath);
    }

    private static void CheckOneFont(string assetPath)
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (font == null)
        {
            Debug.LogWarning("[Font] " + assetPath + " 가 없다. 먼저 Build Battle UI Scene 메뉴를 실행하자.");
            return;
        }

        // 띄어쓰기를 빼고 검사한다. tryAddCharacter = true: Dynamic 폰트라서 원본 TTF에 있는 글자는 이때 아틀라스에 추가된다.
        string text = GlyphTestText.Replace(" ", "");
        // 이 TMP 버전은 없는 글자를 유니코드 번호(uint) 배열로 돌려준다.
        uint[] missing;
        bool hasAll = font.HasCharacters(text, out missing, false, true);
        if (hasAll || missing == null || missing.Length == 0)
        {
            Debug.Log("[Font] " + font.name + ": 검사한 글자 " + text.Length + "개 모두 있음 → " + GlyphTestText);
            return;
        }

        string missingText = "";
        foreach (uint code in missing)
        {
            missingText += char.ConvertFromUtf32((int)code) + "(U+" + code.ToString("X4") + ") ";
        }
        Debug.LogWarning("[Font] " + font.name + ": 폰트에 없는 글자 " + missing.Length + "개 → " + missingText
                         + "\n이 글자들은 화면에 네모(□)로 보인다. 필요하면 수학 기호용 폰트를 Fallback으로 추가해야 한다.");
    }

    // ---------------------------------------------------------------
    // 폰트 에셋
    // ---------------------------------------------------------------

    /// <summary>TTF로 Dynamic TMP Font Asset을 만든다. 이미 있으면 그것을 돌려준다. TTF가 없으면 null.</summary>
    private static TMP_FontAsset GetOrCreateFontAsset(string ttfPath, string assetPath)
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null)
        {
            return existing;
        }

        Font font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
        if (font == null)
        {
            Debug.LogError("[Font] 폰트 파일이 없다: " + ttfPath);
            return null;
        }

        // Dynamic: 화면에 처음 나오는 글자를 그때그때 아틀라스에 추가한다 (한글처럼 글자 수가 많을 때 적합)
        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                                                                AtlasPopulationMode.Dynamic, true);
        if (fontAsset == null)
        {
            Debug.LogError("[Font] Font Asset을 만들지 못했다: " + ttfPath);
            return null;
        }

        fontAsset.name = Path.GetFileNameWithoutExtension(assetPath);
        AssetDatabase.CreateAsset(fontAsset, assetPath);

        // 아틀라스 텍스처와 머티리얼을 Font Asset 안에 함께 저장해야 다음에 열어도 사라지지 않는다.
        if (fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 0 && fontAsset.atlasTextures[0] != null)
        {
            fontAsset.atlasTextures[0].name = fontAsset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
        }
        if (fontAsset.material != null)
        {
            fontAsset.material.name = fontAsset.name + " Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        }

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        Debug.Log("[Font] Font Asset 생성: " + assetPath);
        return fontAsset;
    }

    // ---------------------------------------------------------------
    // UI 테마 (Phase 10-B)
    // ---------------------------------------------------------------

    /// <summary>
    /// Data/UI/UITheme.asset 을 불러온다. 없으면 새로 만든다 (색 = Docs/15 기본값).
    /// 이미 있으면 사용자가 인스펙터에서 바꾼 값을 그대로 두고, 비어 있는 폰트·그림 칸만 채운다.
    /// </summary>
    private static UITheme GetOrCreateUITheme()
    {
        UITheme asset = AssetDatabase.LoadAssetAtPath<UITheme>(UIThemePath);
        if (asset == null)
        {
            if (!AssetDatabase.IsValidFolder(UIThemeFolder))
            {
                AssetDatabase.CreateFolder(DataFolder, "UI");
            }
            asset = ScriptableObject.CreateInstance<UITheme>();
            AssetDatabase.CreateAsset(asset, UIThemePath);
            Debug.Log("[UITheme] 테마 에셋 생성: " + UIThemePath);
        }

        // 폰트: 비어 있는 칸만 채운다
        if (asset.bodyFont == null)
        {
            asset.bodyFont = regularFont;
        }
        if (asset.boldFont == null)
        {
            asset.boldFont = boldFont;
        }
        if (asset.titleFont == null)
        {
            if (AssetDatabase.LoadAssetAtPath<Font>(TitleTtfPath) != null)
            {
                asset.titleFont = GetOrCreateFontAsset(TitleTtfPath, TitleFontAssetPath);
            }
            else
            {
                // 칸은 비워 둔다 → 나중에 Serif 폰트를 넣고 메뉴를 다시 실행하면 그때 채워진다
                Debug.LogWarning("[UITheme] Noto Serif KR 없음: Google Fonts에서 NotoSerifKR-Bold.ttf를 Fonts 폴더에 넣으세요. 지금은 Noto Sans KR Bold로 대체");
            }
        }

        // 그림: 비어 있는 칸만 채운다 (10-C·10-D에서 사용)
        if (asset.frameCommon == null) asset.frameCommon = LoadSprite("/Cards/Frames/CardFrame_Common.png");
        if (asset.frameRare == null) asset.frameRare = LoadSprite("/Cards/Frames/CardFrame_Rare.png");
        if (asset.frameLegendary == null) asset.frameLegendary = LoadSprite("/Cards/Frames/CardFrame_Legendary.png");
        if (asset.nameBanner == null) asset.nameBanner = LoadSprite("/Cards/Frames/CardNameBanner.png");
        if (asset.typeIconAttack == null) asset.typeIconAttack = LoadSprite("/Icons/CardType/CardType_Attack.png");
        if (asset.typeIconDefend == null) asset.typeIconDefend = LoadSprite("/Icons/CardType/CardType_Defend.png");
        if (asset.typeIconBuff == null) asset.typeIconBuff = LoadSprite("/Icons/CardType/CardType_Buff.png");
        if (asset.typeIconSpecial == null) asset.typeIconSpecial = LoadSprite("/Icons/CardType/CardType_Special.png");
        if (asset.intentAttack == null) asset.intentAttack = LoadSprite("/Icons/Intent/Intent_Attack.png");
        if (asset.intentDefend == null) asset.intentDefend = LoadSprite("/Icons/Intent/Intent_Defend.png");
        if (asset.intentSelfBuff == null) asset.intentSelfBuff = LoadSprite("/Icons/Intent/Intent_SelfBuff.png");
        if (asset.intentAllyBuff == null) asset.intentAllyBuff = LoadSprite("/Icons/Intent/Intent_AllyBuff.png");
        if (asset.intentAllyHeal == null) asset.intentAllyHeal = LoadSprite("/Icons/Intent/Intent_AllyHeal.png");
        if (asset.magicCircle == null) asset.magicCircle = LoadSprite("/MagicCircles/MagicCircle_Geometric.png");
        if (asset.battleBackground == null) asset.battleBackground = LoadSprite("/Backgrounds/Background_Battle01.png");

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset;
    }

    /// <summary>
    /// Phase 10-C: 정식 카드 데이터에 카드 그림(artwork)을 연결한다. 이미 연결되어 있으면 건드리지 않는다.
    /// 지금은 곱셈 증폭(MathMultiply) 1장만. 테스트 카드(Data/Test)는 연결하지 않는다.
    /// </summary>
    private static void LinkCardArtwork()
    {
        CardData card = AssetDatabase.LoadAssetAtPath<CardData>(MathMultiplyCardPath);
        if (card == null)
        {
            Debug.LogWarning("[CardArt] 카드 데이터를 찾지 못했다: " + MathMultiplyCardPath);
            return;
        }
        if (card.artwork != null)
        {
            return;   // 사용자가 넣어 둔 그림은 그대로
        }
        Sprite art = LoadSprite(MathMultiplyArtPath);
        if (art == null)
        {
            return;
        }
        card.artwork = art;
        EditorUtility.SetDirty(card);
        AssetDatabase.SaveAssets();
        Debug.Log("[CardArt] 카드 그림 연결: " + MathMultiplyCardPath + " ← " + ArtFolder + MathMultiplyArtPath);
    }

    /// <summary>
    /// Phase 10-D: 정식 슬라임(Data/Enemies/Slime)과 테스트 슬라임(Data/Test/Test_RunSlime, Docs/16 Q7)의
    /// portrait가 비어 있을 때만 슬라임 그림을 연결한다. 다른 테스트 적은 연결하지 않는다 (그림 없음 = 마법진 표시).
    /// 에셋 파일이 아직 없으면 조용히 건너뛴다. (Test_RunSlime은 MainRun_Test 메뉴가 처음 만들 때 정식 슬라임을 복사한다)
    /// </summary>
    private static void LinkEnemyPortrait()
    {
        string[] enemyPaths = { EnemyFolder + "/Slime.asset", TestFolder + "/Test_RunSlime.asset" };
        Sprite art = null;
        foreach (string path in enemyPaths)
        {
            EnemyData enemy = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
            if (enemy == null || enemy.portrait != null)
            {
                continue;   // 없는 에셋이거나, 사용자가 넣어 둔 그림은 그대로
            }
            if (art == null)
            {
                art = LoadSprite(SlimePortraitPath);
                if (art == null)
                {
                    return;
                }
            }
            enemy.portrait = art;
            EditorUtility.SetDirty(enemy);
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyArt] 적 그림 연결: " + path + " ← " + ArtFolder + SlimePortraitPath);
        }
    }

    /// <summary>Art 폴더 아래 그림을 Sprite로 불러온다. 없거나 Sprite 설정이 아니면 null (경고만)</summary>
    private static Sprite LoadSprite(string pathUnderArt)
    {
        string path = ArtFolder + pathUnderArt;
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
        {
            Debug.LogWarning("[UITheme] 그림을 Sprite로 불러오지 못했다 (Art 가져오기 설정 메뉴를 먼저 실행): " + path);
        }
        return sprite;
    }

    // ---------------------------------------------------------------
    // 전투 로직 오브젝트 ([Battle])
    // ---------------------------------------------------------------

    /// <summary>시작 덱 10장: 타격 3, 강타 1, 속공 1, 수비 4, 재정렬 1 (SampleScene과 같은 구성)</summary>
    private static List<CardData> LoadStartingDeck()
    {
        CardData strike = LoadCard("Strike");
        CardData heavy = LoadCard("HeavyStrike");
        CardData jab = LoadCard("QuickJab");
        CardData guard = LoadCard("Guard");
        CardData reorder = LoadCard("TestSpecial");   // 이름이 재정렬로 바뀐 카드
        if (strike == null || heavy == null || jab == null || guard == null || reorder == null)
        {
            return null;
        }
        return new List<CardData>
        {
            strike, strike, strike,
            heavy,
            jab,
            guard, guard, guard, guard,
            reorder
        };
    }

    private static CardData LoadCard(string fileName)
    {
        string path = CardFolder + "/" + fileName + ".asset";
        CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
        if (card == null)
        {
            Debug.LogError("[BattleUISceneBuilder] 카드 에셋이 없다: " + path);
        }
        return card;
    }

    // ---------------------------------------------------------------
    // 테스트 전용 에셋 (Data/Test, Phase 5-C)
    // 이미 있으면 새로 만들지도, 값을 바꾸지도 않는다 → 메뉴를 다시 실행해도 안전
    // ---------------------------------------------------------------

    private static void EnsureTestFolder()
    {
        if (!AssetDatabase.IsValidFolder(TestFolder))
        {
            AssetDatabase.CreateFolder(DataFolder, "Test");
        }
    }

    /// <summary>테스트 카드 에셋. 수치는 Docs/01 4-A·4-B 확정값 (비용 1). 감소 효과도 value는 양수.</summary>
    private static CardData GetOrCreateTestCard(string fileName, string cardName, CardType type, TargetType target,
                                                int value, int upgradedValue, StatusEffectType effect, int duration)
    {
        string path = TestFolder + "/" + fileName + ".asset";
        CardData existing = AssetDatabase.LoadAssetAtPath<CardData>(path);
        if (existing != null)
        {
            return existing;
        }

        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardName = cardName;
        card.type = type;
        card.targetType = target;
        card.cost = 1;
        card.value = value;
        card.upgradedValue = upgradedValue;
        card.statusEffect = effect;
        card.duration = duration;
        card.description = "테스트 전용 카드 (Phase 5-C 메뉴가 생성). 정식 시작 덱에 넣지 않는다.";
        AssetDatabase.CreateAsset(card, path);
        Debug.Log("[BattleUISceneBuilder] 테스트 카드 생성: " + path);
        return card;
    }

    /// <summary>
    /// 수학 테스트 카드 에셋 (Phase 6-C). Buff / Self / 비용 1 / 지속 1 / Arithmetic.
    /// formula·upgradedFormula는 화면 표시 전용 문자열이다 (효과는 effect·value가 정한다).
    /// 이미 있으면 새로 만들지도, 값을 바꾸지도 않는다.
    /// </summary>
    private static CardData GetOrCreateMathTestCard(string fileName, string cardName, StatusEffectType effect,
                                                    int value, int upgradedValue, string formula, string upgradedFormula)
    {
        string path = TestFolder + "/" + fileName + ".asset";
        CardData existing = AssetDatabase.LoadAssetAtPath<CardData>(path);
        if (existing != null)
        {
            return existing;
        }

        CardData card = ScriptableObject.CreateInstance<CardData>();
        card.cardName = cardName;
        card.type = CardType.Buff;
        card.targetType = TargetType.Self;
        card.cost = 1;
        card.value = value;
        card.upgradedValue = upgradedValue;
        card.statusEffect = effect;
        card.duration = 1;
        card.mathCategory = MathCategory.Arithmetic;
        card.formulaText = formula;
        card.upgradedFormulaText = upgradedFormula;
        card.description = "테스트 전용 수학 카드 (Phase 6-C 메뉴가 생성). 정식 시작 덱에 넣지 않는다.";
        AssetDatabase.CreateAsset(card, path);
        Debug.Log("[BattleUISceneBuilder] 수학 테스트 카드 생성: " + path);
        return card;
    }

    /// <summary>테스트 적 에셋. 수치는 Docs/01 4-B 확정값.</summary>
    private static EnemyData GetOrCreateTestEnemy(string fileName, string enemyName, int maxHp, List<EnemyActionData> pattern)
    {
        string path = TestFolder + "/" + fileName + ".asset";
        EnemyData existing = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (existing != null)
        {
            return existing;
        }

        EnemyData enemy = ScriptableObject.CreateInstance<EnemyData>();
        enemy.enemyName = enemyName;
        enemy.maxHp = maxHp;
        enemy.actionPattern = pattern;
        AssetDatabase.CreateAsset(enemy, path);
        Debug.Log("[BattleUISceneBuilder] 테스트 적 생성: " + path);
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

    /// <summary>
    /// [Battle] 오브젝트들을 만든다. enemyDatas 순서 = 화면 왼쪽부터 = 행동 순서.
    /// playerMaxHp가 0보다 크면 이 씬의 Player 인스펙터 값(startMaxHp)에만 넣는다. (정식 기본값 70은 그대로)
    /// </summary>
    private static CombatManager BuildBattleObjects(List<CardData> startingDeck, List<EnemyData> enemyDatas, int playerMaxHp)
    {
        GameObject root = new GameObject(BattleRootName);

        CardManager cardManager = new GameObject("CardManager").AddComponent<CardManager>();
        cardManager.transform.SetParent(root.transform, false);
        cardManager.startingDeck = startingDeck;

        PlayerController player = new GameObject("Player").AddComponent<PlayerController>();
        player.transform.SetParent(root.transform, false);
        player.cardManager = cardManager;
        if (playerMaxHp > 0)
        {
            player.startMaxHp = playerMaxHp;
        }

        // 적 (리스트 순서 = 화면 왼쪽부터 = 행동 순서)
        List<EnemyController> enemies = new List<EnemyController>();
        for (int i = 0; i < enemyDatas.Count; i++)
        {
            EnemyController enemy = new GameObject("Enemy_" + (i + 1)).AddComponent<EnemyController>();
            enemy.transform.SetParent(root.transform, false);
            enemy.data = enemyDatas[i];
            enemies.Add(enemy);
        }

        CombatManager combat = new GameObject("CombatManager").AddComponent<CombatManager>();
        combat.transform.SetParent(root.transform, false);
        combat.player = player;
        combat.cardManager = cardManager;
        combat.enemies = enemies;
        combat.startOnPlay = true;   // Play를 누르면 런 + 전투 자동 시작
        return combat;
    }

    /// <summary>
    /// RunManager 추가 (Phase 7-C, MainRun 전용). [Battle] 아래에 만들고 BattleUI·보상 칸에 연결한다.
    /// 런 시작은 RunManager가 하므로 CombatManager의 자동 시작은 끈다. (켜 두면 런이 두 번 시작된다)
    /// </summary>
    private static void AddRunManager(CombatManager combat, BattleUI ui, CardPool rewardPool, List<MapData> zones,
                                      RunRecordMode recordMode)
    {
        RunManager run = new GameObject("RunManager").AddComponent<RunManager>();
        run.transform.SetParent(combat.transform.parent, false);
        run.combat = combat;
        run.totalBattles = 3;
        run.startOnPlay = true;
        run.rewardPool = rewardPool;
        run.rewardSeed = 0;          // 0 = 매번 무작위
        run.restAfterBattle = 2;     // Phase 8-B: 전투 2 보상 뒤에 휴식 (MainRun·MainRun_Test 둘 다 여기를 지난다)
        // Phase 11-3: 구역 맵이 있으면 맵 모드. (totalBattles·restAfterBattle은 맵 모드에서 안 쓰지만 봇의 직선 진행이 쓴다)
        run.zones = zones != null ? new List<MapData>(zones) : new List<MapData>();
        combat.startOnPlay = false;

        // Phase 8.5: 플레이 기록 (CSV). 게임 진행에는 영향을 주지 않는다
        RunStatsRecorder recorder = run.gameObject.AddComponent<RunStatsRecorder>();
        recorder.combat = combat;
        recorder.runManager = run;
        recorder.recordMode = recordMode;   // Phase 11-4: 기록 폴더 구분 (Production = RunStats / Test = RunStats_Test)

        if (ui != null)
        {
            ui.runManager = run;
            if (ui.mapUI != null)
            {
                ui.mapUI.runManager = run;   // Phase 11-3: 노드 클릭 → run.SelectNode(id)
            }
            if (ui.rewardSlots != null)
            {
                foreach (RewardCardSlotUI slot in ui.rewardSlots)
                {
                    if (slot != null)
                    {
                        slot.runManager = run;   // 클릭 → run.ChooseReward(칸 번호)
                    }
                }
            }
            if (ui.restSlots != null)
            {
                foreach (RestCardSlotUI slot in ui.restSlots)
                {
                    if (slot != null)
                    {
                        slot.runManager = run;   // 클릭 → run.RestUpgrade(그 카드)
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------
    // 화면 UI ([BattleUI])
    // ---------------------------------------------------------------

    private static GameObject BuildCanvas(CombatManager combat)
    {
        GameObject canvasObj = new GameObject(UIRootName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // 기준 해상도 1920×1080. 화면 비율이 달라도 가로·세로를 반반 맞춰서 크게 깨지지 않게 한다.
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        BattleUI ui = canvasObj.AddComponent<BattleUI>();
        ui.combat = combat;
        ui.theme = theme;   // Phase 10-B (10-C·10-D에서 사용)
        Transform rootT = canvasObj.transform;

        // Phase 10-B: 색은 모두 테마에서 꺼낸다. 투명도(알파)는 지금까지 값 그대로 (배치·크기 변경 없음)
        // 전체 배경 (단색). Phase 10-D: 클릭을 받지 않게 하고, 테마에 전투 배경 그림이 있으면 그 위에 깐다
        RectTransform backgroundPanel = CreatePanel(rootT, "Background", new Vector2(0f, 0f), new Vector2(1f, 1f), UITheme.WithAlpha(theme.background, 1f));
        backgroundPanel.GetComponent<Image>().raycastTarget = false;
        CreateBattleBackground(backgroundPanel);

        // --- 상단: 전투 로그 3줄 (손패 보완 Q5: 5줄 26pt → 3줄 20pt, 바탕을 더 어둡게) ---
        RectTransform logPanel = CreatePanel(rootT, "LogPanel", new Vector2(0.01f, 0.89f), new Vector2(0.99f, 0.99f), UITheme.WithAlpha(theme.background, 0.85f));
        ui.logText = CreateText(logPanel, "LogText", "(전투 로그)", 20, TextAlignmentOptions.TopLeft, regularFont);
        ui.logText.color = theme.textSecondary;
        Stretch(ui.logText.rectTransform, 20, 6);   // 패널 108 − 위아래 12 = 96. 20pt 3줄은 약 87
        // Phase 7-C: 로그 패널 오른쪽 위 "전투 1/3" (RunManager가 없는 씬에서는 빈 글자). 10-B: 제목 폰트
        ui.runProgressText = CreateText(logPanel, "RunProgressText", "", 30, TextAlignmentOptions.TopRight, titleFont);
        RectTransform progressRect = ui.runProgressText.rectTransform;
        progressRect.anchorMin = new Vector2(0.75f, 0f);
        progressRect.anchorMax = new Vector2(1f, 1f);
        progressRect.offsetMin = new Vector2(0f, 10f);
        progressRect.offsetMax = new Vector2(-20f, -10f);
        ui.runProgressText.color = theme.arcaneGold;
        ui.runProgressText.raycastTarget = false;

        // --- 왼쪽: 플레이어 ---
        RectTransform playerPanel = CreatePanel(rootT, "PlayerPanel", new Vector2(0.01f, 0.47f), new Vector2(0.22f, 0.87f), UITheme.WithAlpha(theme.surface, 0.95f));
        ui.playerPanel = playerPanel;   // 손패 호버 확대가 이 상태창을 가리지 않게 (손패 보완)
        AddVerticalLayout(playerPanel.gameObject, 16, 8);
        ui.turnText = CreateText(playerPanel, "TurnText", "턴", 24, TextAlignmentOptions.Left, regularFont);
        ui.turnText.color = theme.textSecondary;
        CreateText(playerPanel, "PlayerTitle", "플레이어", 34, TextAlignmentOptions.Left, titleFont);
        ui.playerHpText = CreateText(playerPanel, "HpText", "HP", 30, TextAlignmentOptions.Left, boldFont);
        ui.playerHpText.color = theme.hp;
        // Phase 10-E (P4): HP 글자 아래 막대 한 줄 (적 칸과 같은 방식: 어두운 바탕 + hp색 채움, 스프라이트 없음)
        RectTransform playerHpBar = CreatePanel(playerPanel, "HpBar", Vector2.zero, Vector2.one, UITheme.WithAlpha(theme.background, 1f));
        playerHpBar.GetComponent<Image>().raycastTarget = false;
        LayoutElement playerHpBarLayout = playerHpBar.gameObject.AddComponent<LayoutElement>();
        playerHpBarLayout.minHeight = 16;
        playerHpBarLayout.preferredHeight = 16;
        RectTransform playerHpFill = CreatePanel(playerHpBar, "Fill", Vector2.zero, Vector2.one, theme.hp);   // anchorMax.x = 비율 (BattleUI가 갱신)
        playerHpFill.GetComponent<Image>().raycastTarget = false;
        ui.playerHpBarFill = playerHpFill;
        ui.playerBlockText = CreateText(playerPanel, "BlockText", "방어도", 28, TextAlignmentOptions.Left, regularFont);
        ui.playerBlockText.color = theme.defense;
        ui.playerEnergyText = CreateText(playerPanel, "EnergyText", "에너지", 28, TextAlignmentOptions.Left, regularFont);
        ui.playerEffectsText = CreateText(playerPanel, "EffectsText", "상태 효과", 24, TextAlignmentOptions.Left, regularFont);
        ui.playerEffectsText.color = theme.textSecondary;

        // --- 가운데~오른쪽: 적 칸 (Enemies 리스트 수만큼, 왼쪽부터 1번) ---
        // Phase 10-D: 칸은 고정 크기 300 × 420으로 가운데 정렬. 손패 보완: 왼쪽에 계산 띠 자리를 내주고 영역 = 1094 × 432
        // (2마리 630 / 3마리 930 / 4마리는 칸 폭이 약 251로 줄어든다. 최소 폭 240이라 5마리부터는 영역을 넘는다)
        RectTransform enemyArea = CreateEmpty(rootT, "EnemyArea", new Vector2(0.42f, 0.47f), new Vector2(0.99f, 0.87f));
        HorizontalLayoutGroup enemyLayout = enemyArea.gameObject.AddComponent<HorizontalLayoutGroup>();
        enemyLayout.spacing = 30;
        enemyLayout.childAlignment = TextAnchor.MiddleCenter;
        enemyLayout.childControlWidth = true;
        enemyLayout.childControlHeight = true;
        enemyLayout.childForceExpandWidth = false;
        enemyLayout.childForceExpandHeight = false;

        ui.enemySlots = new EnemySlotUI[combat.enemies.Count];
        for (int i = 0; i < combat.enemies.Count; i++)
        {
            ui.enemySlots[i] = CreateEnemySlot(enemyArea, i + 1);
            ui.enemySlots[i].combat = combat;   // Phase 5-B: 클릭 → combat.InputSelectEnemy(칸 번호)
            ui.enemySlots[i].slotIndex = i;
        }

        // --- 아래: 손패 10칸 ---
        RectTransform handArea = CreateEmpty(rootT, "HandArea", new Vector2(0.13f, 0.02f), new Vector2(0.87f, 0.39f));
        // 손패 보완: 레이아웃 그룹 없이 BattleUI가 위치를 직접 정한다 (카드 크기 유지, 많으면 겹치기)
        ui.handArea = handArea;

        ui.cardSlots = new CardSlotUI[HandSlotCount];
        for (int i = 0; i < HandSlotCount; i++)
        {
            ui.cardSlots[i] = CreateCardSlot(handArea, i);
            ui.cardSlots[i].combat = combat;   // Phase 5-B: 클릭 → combat.InputPlayCard(칸 번호)
            ui.cardSlots[i].slotIndex = i;
        }

        // --- 플레이어와 적 사이: 마지막 공격 계산 띠 (Phase 10-E, 손패 보완 Q3에서 손패 위 → 여기로 이동) ---
        // 1920×1080 기준 폭 336 × 높이 130, 전투 영역 세로 가운데. 위 = "마지막 계산", 아래 = 공식 (길면 두 줄).
        // 클릭을 막지 않고(raycast 끔), 값이 없으면 BattleUI가 숨긴다. 처음에는 꺼 둔다.
        RectTransform calcBand = CreatePanel(rootT, "LastCalcBand", new Vector2(0.235f, 0.67f), new Vector2(0.41f, 0.67f), UITheme.WithAlpha(theme.background, 0.92f));
        calcBand.pivot = new Vector2(0.5f, 0.5f);
        calcBand.sizeDelta = new Vector2(0, 130);   // 폭은 앵커가 정한다
        calcBand.anchoredPosition = Vector2.zero;
        calcBand.GetComponent<Image>().raycastTarget = false;
        CreateCalcBandLine(calcBand, "TopLine", 1f);
        CreateCalcBandLine(calcBand, "BottomLine", 0f);

        TextMeshProUGUI calcLabel = CreateText(calcBand, "Label", "마지막 계산", 18, TextAlignmentOptions.Center, regularFont);
        calcLabel.color = theme.textSecondary;
        calcLabel.textWrappingMode = TextWrappingModes.NoWrap;
        calcLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
        calcLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        calcLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
        calcLabel.rectTransform.sizeDelta = new Vector2(0, 28);
        calcLabel.rectTransform.anchoredPosition = new Vector2(0, -6);

        TextMeshProUGUI calcText = CreateText(calcBand, "FormulaText", "", 28, TextAlignmentOptions.Center, boldFont);
        calcText.color = theme.arcaneGold;
        calcText.enableAutoSizing = true;   // 두 줄(28pt 약 81px)로도 넘치면 18까지 줄어든다
        calcText.fontSizeMin = 18;
        calcText.fontSizeMax = 28;
        Stretch(calcText.rectTransform, 12, 6);
        calcText.rectTransform.offsetMax = new Vector2(-12, -36);   // 위쪽 "마지막 계산" 자리를 피한다
        ui.lastCalcBand = calcBand.gameObject;
        ui.lastCalcText = calcText;
        calcBand.gameObject.SetActive(false);

        // --- 왼쪽 아래: 뽑기 / 버림 더미 ---
        // Phase 10-D (Docs/16 Q6): 바탕 알파 1.0 (불투명)
        RectTransform pilePanel = CreatePanel(rootT, "PilePanel", new Vector2(0.01f, 0.02f), new Vector2(0.12f, 0.39f), UITheme.WithAlpha(theme.surface, 1f));
        AddVerticalLayout(pilePanel.gameObject, 14, 20);
        ui.drawPileText = CreateText(pilePanel, "DrawPileText", "뽑기 더미", 28, TextAlignmentOptions.Center, regularFont);
        ui.discardPileText = CreateText(pilePanel, "DiscardPileText", "버림 더미", 28, TextAlignmentOptions.Center, regularFont);
        ui.deckCountText = CreateText(pilePanel, "DeckCountText", "덱", 26, TextAlignmentOptions.Center, regularFont);   // Phase 7-C: 런 덱 장수
        ui.deckCountText.color = theme.arcaneCyan;

        // --- 오른쪽 아래: 에너지 + 턴 종료 버튼 ---
        // Phase 10-D (Docs/16 Q6): 바탕 알파 1.0 → 배경 오른쪽 아래 워터마크(1920×1080 기준 x 1700~1790, y 930~1000)를 완전히 가린다
        RectTransform energyPanel = CreatePanel(rootT, "EnergyPanel", new Vector2(0.88f, 0.02f), new Vector2(0.99f, 0.39f), UITheme.WithAlpha(theme.surface, 1f));
        AddVerticalLayout(energyPanel.gameObject, 14, 20);
        ui.energyText = CreateText(energyPanel, "EnergyText", "에너지", 34, TextAlignmentOptions.Center, boldFont);
        ui.endTurnButton = CreateButton(energyPanel, "EndTurnButton", "턴 종료", 30, titleFont);   // 클릭 연결은 BattleUI.Start()가 한다

        // --- 가운데: 카드 보상 패널 (Phase 7-C) ---
        // 화면 전체를 덮는 반투명 판(Image)이 클릭을 받아서, 패널이 켜져 있는 동안 뒤의 손패·적·턴 종료 버튼은 눌리지 않는다.
        // 모든 씬에 만들어지지만 BattleUI에 RunManager가 연결된 씬(MainRun)에서만 켜진다. 처음에는 꺼 둔다.
        RectTransform rewardPanel = CreatePanel(rootT, "RewardPanel", Vector2.zero, Vector2.one, UITheme.WithAlpha(theme.background, 0.7f));
        RectTransform rewardBox = CreatePanel(rewardPanel, "RewardBox", new Vector2(0.2f, 0.12f), new Vector2(0.8f, 0.88f), UITheme.WithAlpha(theme.surface, 0.98f));
        AddVerticalLayout(rewardBox.gameObject, 30, 20);
        rewardBox.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
        CreateText(rewardBox, "RewardTitle", "카드 보상 · 1장을 고르세요", 44, TextAlignmentOptions.Center, titleFont);

        RectTransform rewardArea = CreateEmpty(rewardBox, "RewardCardArea", Vector2.zero, Vector2.one);
        rewardArea.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;   // 남는 높이를 카드 줄이 차지
        HorizontalLayoutGroup rewardLayout = rewardArea.gameObject.AddComponent<HorizontalLayoutGroup>();
        rewardLayout.spacing = 30;
        rewardLayout.childAlignment = TextAnchor.MiddleCenter;
        // Phase 10-C: 보상 칸은 280×420(2:3) 고정 크기. 레이아웃은 가운데 정렬만 한다.
        rewardLayout.childControlWidth = false;
        rewardLayout.childControlHeight = false;
        rewardLayout.childForceExpandWidth = false;
        rewardLayout.childForceExpandHeight = false;

        ui.rewardSlots = new RewardCardSlotUI[RewardSlotCount];
        for (int i = 0; i < RewardSlotCount; i++)
        {
            ui.rewardSlots[i] = CreateRewardSlot(rewardArea, i);   // runManager 연결은 AddRunManager가 한다 (MainRun만)
        }
        ui.skipRewardButton = CreateButton(rewardBox, "SkipRewardButton", "건너뛰기", 32);   // 클릭 연결은 BattleUI.Start()가 한다
        ui.rewardPanel = rewardPanel.gameObject;
        rewardPanel.gameObject.SetActive(false);

        // --- 가운데: 휴식 패널 (Phase 8-B) ---
        // 보상 패널과 같은 반투명 전체 판이라서, 켜져 있는 동안 뒤의 손패·적·턴 종료 버튼은 눌리지 않는다.
        // 모든 씬에 만들어지지만 BattleUI에 RunManager가 연결되고 휴식 중(Resting)일 때만 켜진다. 처음에는 꺼 둔다.
        RectTransform restPanel = CreatePanel(rootT, "RestPanel", Vector2.zero, Vector2.one, UITheme.WithAlpha(theme.background, 0.7f));
        RectTransform restBox = CreatePanel(restPanel, "RestBox", new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.94f), UITheme.WithAlpha(theme.surface, 0.98f));
        AddVerticalLayout(restBox.gameObject, 30, 20);
        restBox.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;

        // 첫 화면: 제목 / 현재 체력 / 체력 회복 버튼 / 카드 강화 버튼
        RectTransform restChoice = CreateEmpty(restBox, "RestChoiceView", Vector2.zero, Vector2.one);
        restChoice.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
        AddVerticalLayout(restChoice.gameObject, 30, 30);
        VerticalLayoutGroup restChoiceLayout = restChoice.GetComponent<VerticalLayoutGroup>();
        restChoiceLayout.childAlignment = TextAnchor.MiddleCenter;
        restChoiceLayout.padding = new RectOffset(350, 350, 40, 40);   // 버튼이 화면 끝까지 늘어나지 않게 좌우 여백
        CreateText(restChoice, "RestTitle", "휴식 · 하나를 고르세요", 44, TextAlignmentOptions.Center, titleFont);
        ui.restHpText = CreateText(restChoice, "RestHpText", "체력 0/0", 32, TextAlignmentOptions.Center, regularFont);
        ui.restHealButton = CreateButton(restChoice, "RestHealButton", "체력 회복 +0", 34);   // 클릭 연결은 BattleUI.Start()가 한다
        ui.restHealButtonLabel = ui.restHealButton.GetComponentInChildren<TMP_Text>();
        ui.restHealButtonLabel.color = theme.recovery;   // Phase 10-E: 회복 = recovery 색 (비활성 색은 BattleUI가 바꾼다)
        ui.restUpgradeButton = CreateButton(restChoice, "RestUpgradeButton", "카드 강화", 34);
        ui.restUpgradeButtonLabel = ui.restUpgradeButton.GetComponentInChildren<TMP_Text>();
        ui.restUpgradeButtonLabel.color = theme.arcaneGold;   // Phase 10-E: 강화 = 금색
        ui.restChoiceView = restChoice.gameObject;

        // 강화 화면: 제목 / 카드 칸(5열 격자) / 뒤로 버튼. 처음에는 꺼 둔다
        RectTransform restUpgrade = CreateEmpty(restBox, "RestUpgradeView", Vector2.zero, Vector2.one);
        restUpgrade.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
        AddVerticalLayout(restUpgrade.gameObject, 0, 20);
        restUpgrade.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
        CreateText(restUpgrade, "RestUpgradeTitle", "카드 강화 · 1장을 고르세요", 44, TextAlignmentOptions.Center, titleFont);

        RectTransform restArea = CreateEmpty(restUpgrade, "RestCardArea", Vector2.zero, Vector2.one);
        restArea.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;   // 남는 높이를 카드 격자가 차지
        GridLayoutGroup restGrid = restArea.gameObject.AddComponent<GridLayoutGroup>();
        restGrid.cellSize = new Vector2(280, 200);
        restGrid.spacing = new Vector2(16, 16);
        restGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        restGrid.constraintCount = 5;
        restGrid.childAlignment = TextAnchor.MiddleCenter;

        ui.restSlots = new RestCardSlotUI[RestSlotCount];
        for (int i = 0; i < RestSlotCount; i++)
        {
            ui.restSlots[i] = CreateRestSlot(restArea, i);   // runManager 연결은 AddRunManager가 한다 (MainRun만)
        }
        ui.restBackButton = CreateButton(restUpgrade, "RestBackButton", "뒤로", 32);
        ui.restUpgradeView = restUpgrade.gameObject;
        restUpgrade.gameObject.SetActive(false);

        ui.restPanel = restPanel.gameObject;
        restPanel.gameObject.SetActive(false);

        // --- 맵 패널 (Phase 11-3) --- 결과 패널보다 먼저 만들어 결과 패널이 위에 그려진다
        CreateMapPanel(rootT, ui);

        // --- 가운데: 승리·패배 패널 (Phase 5-C) ---
        // 맨 마지막에 만들어 가장 위에 그려진다. 화면 전체를 덮는 반투명 판(Image)이 클릭을 받아서
        // 패널이 켜져 있는 동안 뒤의 카드·적·턴 종료 버튼은 눌리지 않는다. 처음에는 꺼 둔다.
        RectTransform resultPanel = CreatePanel(rootT, "ResultPanel", Vector2.zero, Vector2.one, UITheme.WithAlpha(theme.background, 0.65f));
        RectTransform resultBox = CreatePanel(resultPanel, "ResultBox", new Vector2(0.36f, 0.33f), new Vector2(0.64f, 0.67f), UITheme.WithAlpha(theme.surface, 0.98f));
        AddVerticalLayout(resultBox.gameObject, 40, 30);
        resultBox.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
        ui.resultText = CreateText(resultBox, "ResultText", "승리", 80, TextAlignmentOptions.Center, titleFont);
        ui.restartButton = CreateButton(resultBox, "RestartButton", "다시 시작", 36);   // 클릭 연결은 BattleUI.Start()가 한다
        ui.restartButtonLabel = ui.restartButton.GetComponentInChildren<TMP_Text>(true);   // Phase 7-C: "새 런" / "다시 시작"
        ui.resultPanel = resultPanel.gameObject;
        resultPanel.gameObject.SetActive(false);

        return canvasObj;
    }

    /// <summary>
    /// Phase 11-3: 맵 패널. 불투명 전체 화면(theme.background 알파 1)이라 뒤의 전투 화면을 완전히 가리고 클릭도 막는다.
    /// 모든 씬에 만들어지지만 RunManager가 맵 모드이고 OnMap일 때만 BattleUI가 켠다. 처음에는 꺼 둔다.
    /// 노드·연결선은 Play 중에 MapUI가 nodeArea 안에 만든다 (씬에 저장되지 않는다).
    /// </summary>
    private static void CreateMapPanel(Transform rootT, BattleUI ui)
    {
        RectTransform mapPanel = CreatePanel(rootT, "MapPanel", Vector2.zero, Vector2.one, UITheme.WithAlpha(theme.background, 1f));

        // 상단 진행 문구 "제1구역 · 전투 2"
        RectTransform progressRect = CreateEmpty(mapPanel, "MapProgressArea", new Vector2(0.06f, 0.86f), new Vector2(0.94f, 0.97f));
        TextMeshProUGUI progressText = CreateText(progressRect, "MapProgressText", "", 44, TextAlignmentOptions.Center, titleFont);
        Stretch(progressText.rectTransform, 0, 0);

        // 노드·선 자리 (오른쪽 범례 자리를 비워 둔다)
        RectTransform nodeArea = CreateEmpty(mapPanel, "MapNodeArea", new Vector2(0.06f, 0.14f), new Vector2(0.86f, 0.84f));

        // 오른쪽 아래 범례: 종류 색 글자만 (Shop·Event는 맵에 없으므로 제외, Docs/27 Q4)
        RectTransform legend = CreatePanel(mapPanel, "MapLegend", new Vector2(0.87f, 0.03f), new Vector2(0.98f, 0.25f), UITheme.WithAlpha(theme.surface, 1f));
        legend.GetComponent<Image>().raycastTarget = false;
        AddVerticalLayout(legend.gameObject, 12, 4);
        legend.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
        CreateText(legend, "LegendBattle", "전투", 28, TextAlignmentOptions.Center, boldFont).color = theme.text;   // 전투 노드는 panel 바탕 + text 글자
        CreateText(legend, "LegendElite", "엘리트", 28, TextAlignmentOptions.Center, boldFont).color = theme.typeBuff;
        CreateText(legend, "LegendRest", "휴식", 28, TextAlignmentOptions.Center, boldFont).color = theme.recovery;
        CreateText(legend, "LegendBoss", "보스", 28, TextAlignmentOptions.Center, boldFont).color = theme.hp;

        MapUI mapUI = mapPanel.gameObject.AddComponent<MapUI>();
        mapUI.theme = theme;
        mapUI.nodeArea = nodeArea;
        mapUI.progressText = progressText;
        mapUI.circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");   // Unity 기본 둥근 그림 (없으면 null → 사각형)
        // runManager 연결은 AddRunManager가 한다 (MainRun·MainRun_Test만)

        ui.mapPanel = mapPanel.gameObject;
        ui.mapUI = mapUI;
        mapPanel.gameObject.SetActive(false);
    }

    /// <summary>
    /// Phase 10-D: 전투 배경 그림 (theme.battleBackground). 원본 색 그대로(흰색), 클릭을 받지 않는다.
    /// AspectRatioFitter(Envelope Parent)로 그림 비율(16:9)을 유지한 채 화면을 덮는다 → 찌그러지지 않고 넘치는 부분만 잘린다.
    /// 그림이 없으면 아무것도 만들지 않는다 (지금처럼 단색 배경).
    /// </summary>
    private static void CreateBattleBackground(RectTransform backgroundPanel)
    {
        Sprite sprite = theme.battleBackground;
        if (sprite == null)
        {
            return;
        }
        RectTransform rect = CreateEmpty(backgroundPanel, "BattleBackground", Vector2.zero, Vector2.one);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        image.raycastTarget = false;

        AspectRatioFitter fitter = rect.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = (sprite.rect.height > 0f) ? sprite.rect.width / sprite.rect.height : 16f / 9f;
    }

    private static EnemySlotUI CreateEnemySlot(Transform parent, int number)
    {
        // Phase 10-D: 칸 루트 = 바탕 Image(클릭 영역). 겉모습(그림·HP 막대·예고 아이콘 등)은 EnemySlotUI.Build가 만든다
        RectTransform slotRect = CreatePanel(parent, "EnemySlot_" + number, Vector2.zero, Vector2.one, UITheme.WithAlpha(theme.panel, 0.95f));
        LayoutElement layout = slotRect.gameObject.AddComponent<LayoutElement>();
        layout.minWidth = EnemySlotMinWidth;
        layout.preferredWidth = EnemySlotUI.BaseWidth;
        layout.minHeight = EnemySlotUI.BaseHeight;
        layout.preferredHeight = EnemySlotUI.BaseHeight;

        EnemySlotUI slot = slotRect.gameObject.AddComponent<EnemySlotUI>();
        slot.Build(theme);   // 테마 연결 + 자식 생성 (테스트와 같은 함수)
        return slot;
    }

    private static CardSlotUI CreateCardSlot(Transform parent, int index)
    {
        // Phase 10-C: 칸 루트 = 투명 Image(클릭 영역 = 카드 크기). 겉모습은 자식 CardFace(CardFaceUI)가 그린다.
        // 칸 크기·위치는 BattleUI가 손패 장수에 맞춰 SetHandPosition으로 정한다. 처음에는 기준 크기 190×285.
        RectTransform cardRect = CreatePanel(parent, "CardSlot_" + (index + 1), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0f, 0f, 0f, 0f));

        CardSlotUI slot = cardRect.gameObject.AddComponent<CardSlotUI>();
        slot.canvasGroup = cardRect.gameObject.AddComponent<CanvasGroup>();   // 에너지 부족 시 흐리게 (클릭은 그대로)
        slot.hitArea = cardRect.GetComponent<Image>();   // 마우스를 받는 투명 Image


        // 숫자키 표식 "[1]": 카드 바깥 위쪽 (카드와 함께 줄어들지 않는다)
        slot.keyText = CreateText(cardRect, "KeyText", "[" + (index + 1) + "]", 18, TextAlignmentOptions.Center, regularFont);
        slot.keyText.color = theme.textSecondary;
        slot.keyText.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform keyRect = slot.keyText.rectTransform;
        keyRect.anchorMin = new Vector2(0.5f, 1f);
        keyRect.anchorMax = new Vector2(0.5f, 1f);
        keyRect.pivot = new Vector2(0.5f, 0f);
        keyRect.anchoredPosition = new Vector2(0f, 2f);
        keyRect.sizeDelta = new Vector2(80f, 22f);

        // 손패 보완: 흐린 카드 뒤의 불투명 판 (겹친 뒤 카드가 비치지 않게). 프레임의 둥근 모서리 밖으로 나오지 않게 사방 4 작다.
        // 만드는 순서 = 그리는 순서: 표식 → 판 → 카드 그림 (확대한 흐린 카드에 표식이 비치지 않게)
        RectTransform backingRect = CreatePanel(cardRect, "DimBacking", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), UITheme.WithAlpha(theme.background, 1f));
        backingRect.sizeDelta = new Vector2(CardFaceUI.BaseWidth - 8f, CardFaceUI.BaseHeight - 8f);
        slot.dimBacking = backingRect.GetComponent<Image>();
        slot.dimBacking.raycastTarget = false;
        backingRect.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;   // 칸의 흐림(0.4)을 따라가지 않는다
        backingRect.gameObject.SetActive(false);

        slot.face = CreateCardFace(cardRect);
        slot.SetCardWidth(CardFaceUI.BaseWidth);
        return slot;
    }

    /// <summary>보상 카드 칸 (Phase 7-C, 10-C부터 손패와 같은 CardFaceUI). 크기 280×420 고정 (손패 칸보다 크다)</summary>
    private static RewardCardSlotUI CreateRewardSlot(Transform parent, int index)
    {
        RectTransform cardRect = CreatePanel(parent, "RewardSlot_" + (index + 1), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0f, 0f, 0f, 0f));
        cardRect.sizeDelta = new Vector2(RewardCardWidth, CardFaceUI.CardHeightFor(RewardCardWidth));

        RewardCardSlotUI slot = cardRect.gameObject.AddComponent<RewardCardSlotUI>();
        slot.slotIndex = index;
        slot.face = CreateCardFace(cardRect);
        slot.face.transform.localScale = Vector3.one * (RewardCardWidth / CardFaceUI.BaseWidth);
        return slot;
    }

    /// <summary>카드 겉모습 (Phase 10-C): 부모 가운데에 기준 크기 190×285로 만들고 CardFaceUI.Build로 자식을 채운다</summary>
    private static CardFaceUI CreateCardFace(RectTransform parent)
    {
        RectTransform faceRect = CreateEmpty(parent, "CardFace", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        faceRect.sizeDelta = new Vector2(CardFaceUI.BaseWidth, CardFaceUI.BaseHeight);
        CardFaceUI face = faceRect.gameObject.AddComponent<CardFaceUI>();
        face.Build(theme);
        return face;
    }

    /// <summary>휴식 강화 후보 카드 칸 1개 (Phase 8-B): 이름 "타격 → 타격+" / 수치 "6 → 9" / 강화 후 설명. 칸 크기는 격자가 정한다</summary>
    private static RestCardSlotUI CreateRestSlot(Transform parent, int index)
    {
        RectTransform cardRect = CreatePanel(parent, "RestSlot_" + (index + 1), Vector2.zero, Vector2.one, UITheme.WithAlpha(theme.panel, 0.98f));
        AddVerticalLayout(cardRect.gameObject, 10, 4);

        RestCardSlotUI slot = cardRect.gameObject.AddComponent<RestCardSlotUI>();
        slot.theme = theme;
        slot.background = cardRect.GetComponent<Image>();
        slot.nameText = CreateText(cardRect, "NameText", "카드 → 카드+", 24, TextAlignmentOptions.Center, boldFont);
        slot.changeText = CreateText(cardRect, "ChangeText", "0 → 0", 30, TextAlignmentOptions.Center, boldFont);
        slot.changeText.color = theme.text;   // Phase 10-E: 강화 전 수치 = 기본 글자색, 강화 후 수치만 금색 (RestCardSlotUI가 rich text로)
        slot.descriptionText = CreateText(cardRect, "DescriptionText", "강화 후 설명", 20, TextAlignmentOptions.Center, regularFont);
        return slot;
    }

    // ---------------------------------------------------------------
    // EventSystem ([EventSystem])
    // ---------------------------------------------------------------

    private static void BuildEventSystem()
    {
        GameObject obj = new GameObject(EventSystemName);
        EventSystem eventSystem = obj.AddComponent<EventSystem>();
        eventSystem.firstSelectedGameObject = null;   // 처음부터 선택된 버튼이 없게

#if ENABLE_INPUT_SYSTEM
        // 이 프로젝트는 새 Input System만 쓰므로 InputSystemUIInputModule을 쓴다.
        InputSystemUIInputModule module = obj.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
        // 방향키(move)와 Space/Enter(submit)가 UI로 가지 않게 끊는다. 마우스 클릭은 그대로 동작한다.
        // (←/→/Tab/Space는 CombatManager의 기존 키보드 조작만 처리 → 턴 종료가 두 번 되는 일 방지)
        module.move = null;
        module.submit = null;
#else
        obj.AddComponent<StandaloneInputModule>();
#endif
    }

    // ---------------------------------------------------------------
    // UI 만들기 도우미
    // ---------------------------------------------------------------

    /// <summary>색이 있는 패널(Image). 앵커(화면 비율 0~1)로 위치와 크기를 정한다.</summary>
    private static RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        RectTransform rect = CreateEmpty(parent, name, anchorMin, anchorMax);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return rect;
    }

    /// <summary>계산 띠의 금색 가로선 (Phase 10-E). anchorY 1 = 위쪽, 0 = 아래쪽. 두께 2</summary>
    private static void CreateCalcBandLine(RectTransform band, string name, float anchorY)
    {
        RectTransform line = CreatePanel(band, name, new Vector2(0f, anchorY), new Vector2(1f, anchorY), theme.arcaneGold);
        line.pivot = new Vector2(0.5f, anchorY);
        line.sizeDelta = new Vector2(0, 2);
        line.anchoredPosition = Vector2.zero;
        line.GetComponent<Image>().raycastTarget = false;
    }

    /// <summary>빈 RectTransform 오브젝트</summary>
    private static RectTransform CreateEmpty(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    /// <summary>TextMeshPro 글자. 한글 폰트를 직접 지정한다.</summary>
    private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size, TextAlignmentOptions alignment, TMP_FontAsset font)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = alignment;
        tmp.color = theme.text;   // Phase 10-B: 기본 글자색 = 테마 text (필요한 글자만 따로 바꾼다)
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;   // 글자는 클릭을 막지 않게
        return tmp;
    }

    /// <summary>글자 칸을 부모 크기에 맞춘다 (가장자리 여백 포함)</summary>
    private static void Stretch(RectTransform rect, float paddingX, float paddingY)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(paddingX, paddingY);
        rect.offsetMax = new Vector2(-paddingX, -paddingY);
    }

    /// <summary>자식들을 위에서 아래로 쌓는 레이아웃</summary>
    private static void AddVerticalLayout(GameObject obj, int padding, float spacing)
    {
        VerticalLayoutGroup layout = obj.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
    }

    /// <summary>글자가 있는 버튼. Navigation은 마지막에 한꺼번에 None으로 바꾼다.</summary>
    private static Button CreateButton(Transform parent, string name, string label, float size)
    {
        return CreateButton(parent, name, label, size, boldFont);
    }

    /// <summary>글자 폰트를 직접 고르는 버튼 (Phase 10-B: 턴 종료 버튼은 제목 폰트)</summary>
    private static Button CreateButton(Transform parent, string name, string label, float size, TMP_FontAsset font)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        Image image = obj.AddComponent<Image>();
        image.color = UITheme.WithAlpha(theme.border, 1f);   // Phase 10-B: 버튼 바탕 = 테마 border (버튼 그림은 10-D)
        Button button = obj.AddComponent<Button>();
        button.targetGraphic = image;

        LayoutElement layout = obj.AddComponent<LayoutElement>();
        layout.minHeight = 90;
        layout.preferredHeight = 110;

        TextMeshProUGUI text = CreateText(obj.transform, "Label", label, size, TextAlignmentOptions.Center, font);
        Stretch(text.rectTransform, 4, 4);
        return button;
    }
}
