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

    private const string FontFolder = "Assets/_Project/Fonts";
    private const string RegularTtfPath = FontFolder + "/NotoSansKR-Regular.ttf";
    private const string BoldTtfPath = FontFolder + "/NotoSansKR-Bold.ttf";
    private const string RegularFontAssetPath = FontFolder + "/NotoSansKR-Regular SDF.asset";
    private const string BoldFontAssetPath = FontFolder + "/NotoSansKR-Bold SDF.asset";

    private const string CardFolder = "Assets/_Project/Data/Cards";
    private const string EnemyFolder = "Assets/_Project/Data/Enemies";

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

    // ---------------------------------------------------------------
    // 메뉴 1: 씬 만들기
    // ---------------------------------------------------------------

    [MenuItem("Tools/Math Roguelike/Build Battle UI Scene")]
    public static void BuildBattleUIScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Build Battle UI Scene", "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }

        // 1) TMP Essential Resources 확인
        if (Resources.Load<TMP_Settings>("TMP Settings") == null)
        {
            EditorUtility.DisplayDialog("TMP Essential Resources 필요",
                "TextMeshPro 기본 리소스가 아직 없습니다.\n\n" +
                "Window > TextMeshPro > Import TMP Essential Resources 를 눌러 Import한 뒤\n" +
                "이 메뉴를 다시 실행해 주세요.", "확인");
            return;
        }

        // 2) 폰트 에셋 (없으면 만들고, 있으면 그대로 사용)
        regularFont = GetOrCreateFontAsset(RegularTtfPath, RegularFontAssetPath);
        boldFont = GetOrCreateFontAsset(BoldTtfPath, BoldFontAssetPath);
        if (regularFont == null)
        {
            EditorUtility.DisplayDialog("폰트 없음",
                "한글 폰트를 찾을 수 없습니다.\n" + RegularTtfPath + "\n\n" +
                "Project 창에서 NotoSansKR-Regular.ttf 가 위 위치에 있는지 확인해 주세요.", "확인");
            return;
        }
        if (boldFont == null)
        {
            boldFont = regularFont;   // Bold가 없으면 Regular로 대신한다
        }

        // 3) 전투 데이터 에셋 불러오기 (SampleScene과 같은 구성)
        List<CardData> startingDeck = LoadStartingDeck();
        EnemyData slime = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyFolder + "/Slime.asset");
        if (startingDeck == null || slime == null)
        {
            EditorUtility.DisplayDialog("데이터 없음", "카드 또는 적 에셋을 찾지 못했습니다. 콘솔 에러를 확인해 주세요.", "확인");
            return;
        }

        // 4) 씬 열기 (지금 열린 씬에 저장 안 한 변경이 있으면 저장할지 먼저 묻는다)
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;   // 사용자가 취소
        }
        Scene scene;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        else
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        }

        // 5) 이 메뉴가 만든 오브젝트가 이미 있으면 지운다 (중복 방지)
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == BattleRootName || root.name == UIRootName || root.name == EventSystemName)
            {
                Object.DestroyImmediate(root);
            }
        }

        // 6) 만들기
        CombatManager combat = BuildBattleObjects(startingDeck, slime);
        GameObject canvas = BuildCanvas(combat);
        BuildEventSystem();

        // 7) 키보드 충돌 방지: 모든 버튼·Selectable의 Navigation을 None으로 (방향키·Tab으로 UI가 움직이지 않게)
        foreach (Selectable selectable in canvas.GetComponentsInChildren<Selectable>(true))
        {
            Navigation nav = selectable.navigation;
            nav.mode = Navigation.Mode.None;
            selectable.navigation = nav;
        }

        // 8) 저장
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Selection.activeGameObject = canvas;
        Debug.Log("[BattleUISceneBuilder] 완료: " + ScenePath + " (Play를 누르면 전투가 시작된다. 조작은 카드·적·턴 종료 클릭 또는 숫자키 / Space / ← → Tab)");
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

    private static CombatManager BuildBattleObjects(List<CardData> startingDeck, EnemyData enemyData)
    {
        GameObject root = new GameObject(BattleRootName);

        CardManager cardManager = new GameObject("CardManager").AddComponent<CardManager>();
        cardManager.transform.SetParent(root.transform, false);
        cardManager.startingDeck = startingDeck;

        PlayerController player = new GameObject("Player").AddComponent<PlayerController>();
        player.transform.SetParent(root.transform, false);
        player.cardManager = cardManager;

        // 적 2마리 (리스트 순서 = 화면 왼쪽부터 = 행동 순서)
        List<EnemyController> enemies = new List<EnemyController>();
        for (int i = 0; i < 2; i++)
        {
            EnemyController enemy = new GameObject("Enemy_" + (i + 1)).AddComponent<EnemyController>();
            enemy.transform.SetParent(root.transform, false);
            enemy.data = enemyData;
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
        Transform rootT = canvasObj.transform;

        // 전체 배경
        CreatePanel(rootT, "Background", new Vector2(0f, 0f), new Vector2(1f, 1f), new Color(0.07f, 0.08f, 0.10f, 1f));

        // --- 상단: 전투 로그 5줄 ---
        RectTransform logPanel = CreatePanel(rootT, "LogPanel", new Vector2(0.01f, 0.83f), new Vector2(0.99f, 0.99f), new Color(0f, 0f, 0f, 0.55f));
        ui.logText = CreateText(logPanel, "LogText", "(전투 로그)", 26, TextAlignmentOptions.TopLeft, regularFont);
        Stretch(ui.logText.rectTransform, 20, 10);

        // --- 왼쪽: 플레이어 ---
        RectTransform playerPanel = CreatePanel(rootT, "PlayerPanel", new Vector2(0.01f, 0.41f), new Vector2(0.22f, 0.81f), new Color(0.14f, 0.18f, 0.26f, 0.95f));
        AddVerticalLayout(playerPanel.gameObject, 16, 8);
        ui.turnText = CreateText(playerPanel, "TurnText", "턴", 24, TextAlignmentOptions.Left, regularFont);
        CreateText(playerPanel, "PlayerTitle", "플레이어", 34, TextAlignmentOptions.Left, boldFont);
        ui.playerHpText = CreateText(playerPanel, "HpText", "HP", 30, TextAlignmentOptions.Left, boldFont);
        ui.playerBlockText = CreateText(playerPanel, "BlockText", "방어도", 28, TextAlignmentOptions.Left, regularFont);
        ui.playerEnergyText = CreateText(playerPanel, "EnergyText", "에너지", 28, TextAlignmentOptions.Left, regularFont);
        ui.playerEffectsText = CreateText(playerPanel, "EffectsText", "상태 효과", 24, TextAlignmentOptions.Left, regularFont);

        // --- 가운데~오른쪽: 적 칸 (Enemies 리스트 수만큼, 왼쪽부터 1번) ---
        RectTransform enemyArea = CreateEmpty(rootT, "EnemyArea", new Vector2(0.24f, 0.41f), new Vector2(0.99f, 0.81f));
        HorizontalLayoutGroup enemyLayout = enemyArea.gameObject.AddComponent<HorizontalLayoutGroup>();
        enemyLayout.spacing = 30;
        enemyLayout.childAlignment = TextAnchor.MiddleCenter;
        enemyLayout.childControlWidth = true;
        enemyLayout.childControlHeight = true;
        enemyLayout.childForceExpandWidth = false;
        enemyLayout.childForceExpandHeight = true;

        ui.enemySlots = new EnemySlotUI[combat.enemies.Count];
        for (int i = 0; i < combat.enemies.Count; i++)
        {
            ui.enemySlots[i] = CreateEnemySlot(enemyArea, i + 1);
            ui.enemySlots[i].combat = combat;   // Phase 5-B: 클릭 → combat.InputSelectEnemy(칸 번호)
            ui.enemySlots[i].slotIndex = i;
        }

        // --- 아래: 손패 10칸 ---
        RectTransform handArea = CreateEmpty(rootT, "HandArea", new Vector2(0.13f, 0.02f), new Vector2(0.87f, 0.39f));
        HorizontalLayoutGroup handLayout = handArea.gameObject.AddComponent<HorizontalLayoutGroup>();
        handLayout.spacing = 10;
        handLayout.childAlignment = TextAnchor.MiddleCenter;
        handLayout.childControlWidth = true;
        handLayout.childControlHeight = true;
        handLayout.childForceExpandWidth = false;
        handLayout.childForceExpandHeight = true;

        ui.cardSlots = new CardSlotUI[HandSlotCount];
        for (int i = 0; i < HandSlotCount; i++)
        {
            ui.cardSlots[i] = CreateCardSlot(handArea, i);
            ui.cardSlots[i].combat = combat;   // Phase 5-B: 클릭 → combat.InputPlayCard(칸 번호)
            ui.cardSlots[i].slotIndex = i;
        }

        // --- 왼쪽 아래: 뽑기 / 버림 더미 ---
        RectTransform pilePanel = CreatePanel(rootT, "PilePanel", new Vector2(0.01f, 0.02f), new Vector2(0.12f, 0.39f), new Color(0.14f, 0.14f, 0.18f, 0.95f));
        AddVerticalLayout(pilePanel.gameObject, 14, 20);
        ui.drawPileText = CreateText(pilePanel, "DrawPileText", "뽑기 더미", 28, TextAlignmentOptions.Center, regularFont);
        ui.discardPileText = CreateText(pilePanel, "DiscardPileText", "버림 더미", 28, TextAlignmentOptions.Center, regularFont);

        // --- 오른쪽 아래: 에너지 + 턴 종료 버튼 ---
        RectTransform energyPanel = CreatePanel(rootT, "EnergyPanel", new Vector2(0.88f, 0.02f), new Vector2(0.99f, 0.39f), new Color(0.14f, 0.14f, 0.18f, 0.95f));
        AddVerticalLayout(energyPanel.gameObject, 14, 20);
        ui.energyText = CreateText(energyPanel, "EnergyText", "에너지", 34, TextAlignmentOptions.Center, boldFont);
        ui.endTurnButton = CreateButton(energyPanel, "EndTurnButton", "턴 종료", 30);   // 클릭 연결은 BattleUI.Start()가 한다

        return canvasObj;
    }

    private static EnemySlotUI CreateEnemySlot(Transform parent, int number)
    {
        RectTransform slotRect = CreatePanel(parent, "EnemySlot_" + number, Vector2.zero, Vector2.one, new Color(0.22f, 0.20f, 0.24f, 0.95f));
        LayoutElement layout = slotRect.gameObject.AddComponent<LayoutElement>();
        layout.minWidth = 240;
        layout.preferredWidth = 380;

        EnemySlotUI slot = slotRect.gameObject.AddComponent<EnemySlotUI>();
        slot.background = slotRect.GetComponent<Image>();

        // 글자들을 담는 content (적이 죽으면 이것만 꺼서 칸을 비운다)
        RectTransform content = CreateEmpty(slotRect, "Content", Vector2.zero, Vector2.one);
        AddVerticalLayout(content.gameObject, 16, 8);
        slot.content = content.gameObject;

        slot.titleText = CreateText(content, "TitleText", number + "번 적", 30, TextAlignmentOptions.Left, boldFont);
        slot.hpText = CreateText(content, "HpText", "HP", 28, TextAlignmentOptions.Left, boldFont);
        slot.blockText = CreateText(content, "BlockText", "방어도", 26, TextAlignmentOptions.Left, regularFont);
        slot.effectsText = CreateText(content, "EffectsText", "상태 효과", 22, TextAlignmentOptions.Left, regularFont);
        slot.intentText = CreateText(content, "IntentText", "다음 행동", 24, TextAlignmentOptions.Left, regularFont);
        slot.intentText.color = new Color(1f, 0.85f, 0.5f, 1f);   // 행동 예고는 눈에 띄게
        return slot;
    }

    private static CardSlotUI CreateCardSlot(Transform parent, int index)
    {
        RectTransform cardRect = CreatePanel(parent, "CardSlot_" + (index + 1), Vector2.zero, Vector2.one, new Color(0.16f, 0.22f, 0.32f, 0.95f));
        LayoutElement layout = cardRect.gameObject.AddComponent<LayoutElement>();
        layout.minWidth = 120;
        layout.preferredWidth = 190;
        AddVerticalLayout(cardRect.gameObject, 10, 6);

        CardSlotUI slot = cardRect.gameObject.AddComponent<CardSlotUI>();
        slot.background = cardRect.GetComponent<Image>();
        slot.canvasGroup = cardRect.gameObject.AddComponent<CanvasGroup>();   // 에너지 부족 시 흐리게 (클릭은 그대로)
        slot.keyText = CreateText(cardRect, "KeyText", "[" + (index + 1) + "]", 18, TextAlignmentOptions.Left, regularFont);
        slot.nameText = CreateText(cardRect, "NameText", "카드 이름", 26, TextAlignmentOptions.Center, boldFont);
        slot.costText = CreateText(cardRect, "CostText", "비용", 22, TextAlignmentOptions.Center, regularFont);
        slot.costText.color = new Color(0.6f, 0.85f, 1f, 1f);
        slot.typeText = CreateText(cardRect, "TypeText", "종류 · 대상", 20, TextAlignmentOptions.Center, regularFont);
        slot.descriptionText = CreateText(cardRect, "DescriptionText", "효과 설명", 22, TextAlignmentOptions.Center, regularFont);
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
        tmp.color = Color.white;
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
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        Image image = obj.AddComponent<Image>();
        image.color = new Color(0.55f, 0.25f, 0.20f, 1f);
        Button button = obj.AddComponent<Button>();
        button.targetGraphic = image;

        LayoutElement layout = obj.AddComponent<LayoutElement>();
        layout.minHeight = 90;
        layout.preferredHeight = 110;

        TextMeshProUGUI text = CreateText(obj.transform, "Label", label, size, TextAlignmentOptions.Center, boldFont);
        Stretch(text.rectTransform, 4, 4);
        return button;
    }
}
