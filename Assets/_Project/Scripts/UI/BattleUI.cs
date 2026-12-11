using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 전투 화면 표시 담당 (Phase 5-A). Canvas 오브젝트에 붙인다.
///
/// 하는 일: 매 프레임 CombatManager의 "공개 상태"를 읽어서 글자로 보여 주기만 한다.
/// - 피해·방어도·에너지·상태 효과를 여기서 계산하지 않는다. 로직이 계산해 둔 값을 그대로 보여 준다.
/// - 로직(CombatManager 등)은 이 스크립트를 모른다. UI → 로직 방향으로 읽기만 한다.
///
/// 연결(인스펙터 칸)은 메뉴 Tools > Math Roguelike > Build Battle UI Scene 이 자동으로 채운다.
/// 클릭 입력 (Phase 5-B): 카드 칸 → CardSlotUI, 적 칸 → EnemySlotUI, 턴 종료 버튼 → 여기서 연결.
///  모두 CombatManager의 입력 함수(InputPlayCard / InputSelectEnemy / InputEndTurn)를 부른다. 키보드와 같은 함수다.
/// 승리·패배 화면 (Phase 5-C): 전투가 끝나면 결과 패널을 켠다. "다시 시작" 버튼 → CombatManager.RestartRun().
/// 런 화면 (Phase 7-C): RunManager 칸이 채워진 씬(MainRun)에서만 보상 화면·런 클리어/패배·"전투 1/3"을 보여 준다.
///  다시 시작/새 런 → RunManager.StartNewRun(), 보상 카드 → RunManager.ChooseReward, 건너뛰기 → RunManager.SkipReward.
/// 맵 화면 (Phase 11-3): RunManager가 맵 모드이고 OnMap일 때 맵 패널을 켜고 MapUI.Refresh()를 부른다. 노드 클릭 → RunManager.SelectNode.
/// </summary>
public class BattleUI : MonoBehaviour
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public CombatManager combat;
    public UITheme theme;                 // Phase 10-B: UI 색·폰트·그림 테마 (메뉴가 연결. 10-C·10-D에서 사용)

    [Header("상단: 전투 로그")]
    public TMP_Text logText;
    public int logLineCount = 3;          // 화면에 보여 줄 최근 로그 줄 수 (손패 보완 Q5: 3줄. 저장은 BattleLog가 50줄까지)

    [Header("왼쪽: 플레이어")]
    public TMP_Text turnText;             // "턴 1 · 플레이어 턴"
    public TMP_Text playerHpText;         // "HP 70 / 70"
    public TMP_Text playerBlockText;      // "방어도 0"
    public TMP_Text playerEnergyText;     // "에너지 3 / 3"
    public TMP_Text playerEffectsText;    // 상태 효과 목록
    public RectTransform playerHpBarFill; // (Phase 10-E) HP 막대 채움. anchorMax.x = 현재 / 최대

    [Header("플레이어와 적 사이: 마지막 공격 계산 띠 (Phase 10-E) — 값이 없으면 숨긴다")]
    public GameObject lastCalcBand;       // 띠 전체 (잉크 바탕 + 금색 선)
    public TMP_Text lastCalcText;         // "(6 + 2) × 2 = 16"

    [Header("가운데~오른쪽: 적 칸 (왼쪽부터 1번, 칸 번호 = Enemies 리스트 칸 번호)")]
    public EnemySlotUI[] enemySlots;

    [Header("아래: 손패 (최대 10장)")]
    public CardSlotUI[] cardSlots;

    [Header("손패 배치 (Phase 10 손패 보완) — 카드 크기는 유지하고, 많으면 겹친다")]
    public RectTransform handArea;               // 손패 영역 (이 영역의 실제 폭 안에 가운데 정렬로 놓는다)
    public float handCardWidth = 250f;           // 카드 폭 (250 확정, Docs/20 Q6). 높이 = 폭 × 1.5
    public float handSpacing = 10f;              // 겹치지 않을 때 카드 사이 간격
    public float handKeyMarkerHeight = 24f;      // 카드 위 숫자키 표식 "[1]" 자리

    [Header("손패 호버 확대 — 플레이어 상태창과 적 칸을 가리지 않는 만큼만 커진다")]
    public RectTransform playerPanel;            // 플레이어 상태창 (이 아래 끝을 넘지 않는다)
    public float hoverMaxScale = 1.45f;          // 최대 확대 배율
    public float hoverMargin = 8f;               // 상태창·적 칸 아래로 띄울 여백

    private readonly Vector3[] worldCorners = new Vector3[4];   // 보호선 계산용 (매 프레임 새로 만들지 않으려고)
    private float lastHandCardWidth = -1f;       // 마지막으로 배치할 때의 카드 폭 설정
    private int lastHandCount = -1;              // 마지막으로 배치한 카드 수
    private Vector2 lastHandAreaSize = Vector2.zero;   // 마지막으로 계산할 때의 영역 크기 (해상도가 바뀌면 다시 계산)

    [Header("왼쪽 아래: 더미")]
    public TMP_Text drawPileText;
    public TMP_Text discardPileText;

    [Header("오른쪽 아래: 에너지 / 턴 종료")]
    public TMP_Text energyText;
    public Button endTurnButton;          // 클릭 → CombatManager.InputEndTurn() (Space와 같은 함수)

    [Header("가운데: 승리·패배 화면 (Phase 5-C)")]
    public GameObject resultPanel;        // 화면 전체를 덮는 반투명 판. 켜져 있으면 뒤의 카드·적·버튼 클릭을 막는다
    public TMP_Text resultText;           // "승리" / "패배"
    public Button restartButton;          // 클릭 → CombatManager.RestartRun() (마우스만. 키보드로는 눌리지 않는다)
    public TMP_Text restartButtonLabel;   // 버튼 글자 ("다시 시작" / 런 클리어 시 "새 런", Phase 7-C)

    [Header("런 (Phase 7-C) — RunManager가 있는 씬에서만 쓰인다. 비어 있으면 기존 단일 전투 화면 그대로")]
    public RunManager runManager;
    public TMP_Text runProgressText;      // 위쪽 "전투 1/3"
    public TMP_Text deckCountText;        // 왼쪽 아래 "덱 10장"
    public GameObject rewardPanel;        // 보상 화면 (화면 전체 반투명 판. 켜져 있으면 뒤의 손패·적 클릭을 막는다)
    public RewardCardSlotUI[] rewardSlots;   // 보상 카드 칸 (최대 3개)
    public Button skipRewardButton;       // 클릭 → RunManager.SkipReward() (마우스만)

    [Header("휴식 (Phase 8-B) — RunManager가 있고 휴식 중(Resting)일 때만 켜진다")]
    public GameObject restPanel;          // 휴식 화면 (화면 전체 반투명 판. 켜져 있으면 뒤의 손패·적 클릭을 막는다)
    public GameObject restChoiceView;     // 첫 화면: 체력 회복 / 카드 강화
    public GameObject restUpgradeView;    // 강화 화면: 강화 가능한 카드 목록 + 뒤로
    public Button restHealButton;         // 클릭 → RunManager.RestHeal() (마우스만)
    public TMP_Text restHealButtonLabel;  // "체력 회복 +21"
    public Button restUpgradeButton;      // 클릭 → 강화 화면으로 (강화할 카드가 없으면 비활성)
    public TMP_Text restUpgradeButtonLabel;   // (Phase 10-E) "카드 강화" 글자. 활성 = 금색 / 비활성 = 흐린 색
    public Button restBackButton;         // 클릭 → 첫 화면으로
    public TMP_Text restHpText;           // "체력 49/70"
    public RestCardSlotUI[] restSlots;    // 강화 후보 카드 칸

    // 휴식 화면 중 어느 화면을 보고 있는지 (UI만 기억한다. 로직은 모른다)
    private bool restShowingUpgrade = false;

    [Header("맵 (Phase 11-3) — RunManager가 맵 모드이고 맵에서 노드 선택을 기다릴 때(OnMap)만 켜진다")]
    public GameObject mapPanel;           // 맵 화면 (불투명 전체 판. 켜져 있으면 뒤의 전투 화면을 가리고 클릭을 막는다)
    public MapUI mapUI;                   // 노드·연결선·진행 문구 표시
    private bool restSlotWarningLogged = false;   // "칸이 모자라다" 경고를 한 번만 남기기 위해

    // ---------------------------------------------------------------
    // 버튼 연결 (턴 종료: Phase 5-B / 다시 시작: Phase 5-C / 건너뛰기: Phase 7-C)
    // ---------------------------------------------------------------

    private void Start()
    {
        if (endTurnButton != null)
        {
            endTurnButton.onClick.AddListener(OnEndTurnClicked);
        }
        if (restartButton != null)
        {
            restartButton.onClick.AddListener(OnRestartClicked);
        }
        if (skipRewardButton != null)
        {
            skipRewardButton.onClick.AddListener(OnSkipRewardClicked);
        }
        // 휴식 버튼 (Phase 8-B). 중복 클릭은 RunManager의 상태 검사가 막는다
        if (restHealButton != null)
        {
            restHealButton.onClick.AddListener(OnRestHealClicked);
        }
        if (restUpgradeButton != null)
        {
            restUpgradeButton.onClick.AddListener(OnRestUpgradeClicked);
        }
        if (restBackButton != null)
        {
            restBackButton.onClick.AddListener(OnRestBackClicked);
        }
    }

    /// <summary>휴식: 체력 회복 버튼 → 회복 후 다음 전투 (휴식 중이 아니면 로직이 무시한다)</summary>
    private void OnRestHealClicked()
    {
        if (runManager != null)
        {
            runManager.RestHeal();
        }
    }

    /// <summary>휴식: 카드 강화 버튼 → 강화 화면으로 바꾼다 (화면 전환만. 아직 아무것도 강화하지 않는다)</summary>
    private void OnRestUpgradeClicked()
    {
        if (runManager != null && runManager.CanRestUpgrade())
        {
            restShowingUpgrade = true;
        }
    }

    /// <summary>휴식: 뒤로 버튼 → 첫 화면으로</summary>
    private void OnRestBackClicked()
    {
        restShowingUpgrade = false;
    }

    /// <summary>
    /// 다시 시작(또는 새 런) 버튼 클릭 → 새 런 + 새 전투 (초기화는 로직이 한다)
    /// RunManager가 있으면 RunManager.StartNewRun()을 불러서 런 상태(전투 번호 등)도 함께 처음으로 돌린다.
    /// </summary>
    private void OnRestartClicked()
    {
        if (runManager != null)
        {
            runManager.StartNewRun();
        }
        else if (combat != null)
        {
            combat.RestartRun();
        }
    }

    /// <summary>보상 건너뛰기 버튼 클릭 → 카드 없이 다음 전투 (보상 대기 중이 아니면 로직이 무시한다)</summary>
    private void OnSkipRewardClicked()
    {
        if (runManager != null)
        {
            runManager.SkipReward();
        }
    }

    /// <summary>턴 종료 버튼 클릭. 플레이어 턴이 아니거나 이번 프레임에 이미 처리했으면 로직이 무시한다.</summary>
    private void OnEndTurnClicked()
    {
        if (combat != null)
        {
            combat.InputEndTurn();
        }
    }

    // ---------------------------------------------------------------
    // 매 프레임 화면 갱신
    // ---------------------------------------------------------------

    private void Update()
    {
        if (combat == null || combat.player == null)
        {
            return;
        }

        // 카드 매니저: CombatManager 칸이 비어 있으면 플레이어가 가진 것을 쓴다 (CombatManager와 같은 규칙)
        CardManager cards = (combat.cardManager != null) ? combat.cardManager : combat.player.cardManager;

        UpdateLog();
        UpdatePlayer();
        ShowLastCalc(lastCalcBand, lastCalcText, combat.player.lastAttackFormulaText);   // (Phase 10-E)
        UpdateEnemies();
        UpdateHand(cards);
        UpdatePiles(cards);
        UpdateRunProgress();
        UpdateReward();
        UpdateRest();
        UpdateMap();
        UpdateResult();
    }

    /// <summary>맵 패널을 보여 줄지: RunManager가 맵 모드이고 맵에서 노드 선택을 기다릴 때(OnMap)만</summary>
    public static bool IsMapVisible(RunManager run)
    {
        return run != null && run.IsMapMode && run.runState == RunState.OnMap;
    }

    /// <summary>맵 패널 (Phase 11-3): 보일 때만 켜고, 켜져 있으면 MapUI가 노드 상태를 갱신한다.</summary>
    private void UpdateMap()
    {
        if (mapPanel == null)
        {
            return;
        }
        bool show = IsMapVisible(runManager);
        if (mapPanel.activeSelf != show)
        {
            mapPanel.SetActive(show);
        }
        if (show && mapUI != null)
        {
            mapUI.Refresh();
        }
    }

    /// <summary>
    /// 결과 패널.
    /// - RunManager가 없는 씬: 전투가 끝났으면(승리·패배) 켠다. (기존 그대로)
    /// - RunManager가 있는 씬: 런 클리어 → "런 클리어" + "새 런" / 런 실패 → "패배" + "다시 시작".
    ///   중간 전투 승리(보상 대기)에는 결과 패널 대신 보상 패널이 뜬다.
    /// </summary>
    private void UpdateResult()
    {
        if (resultPanel == null)
        {
            return;
        }

        bool show;
        string title = "";
        string buttonLabel = "다시 시작";
        if (runManager != null)
        {
            show = runManager.runState == RunState.Cleared || runManager.runState == RunState.Failed;
            if (runManager.runState == RunState.Cleared)
            {
                title = "런 클리어";
                buttonLabel = "새 런";
            }
            else
            {
                title = "패배";
            }
        }
        else
        {
            show = combat.IsBattleOver;
            title = combat.state == BattleState.Victory ? "승리" : "패배";
        }

        if (resultPanel.activeSelf != show)
        {
            resultPanel.SetActive(show);
        }
        if (show)
        {
            SetText(resultText, title);
            SetText(restartButtonLabel, buttonLabel);
        }
    }

    /// <summary>
    /// 보상 패널 (Phase 7-C): RunManager가 있고 보상 대기(BattleWon)일 때만 켠다.
    /// 후보 수만큼 칸을 보여 주고 나머지 칸은 숨긴다. (0장이면 건너뛰기 버튼만 보인다)
    /// </summary>
    private void UpdateReward()
    {
        if (rewardPanel == null)
        {
            return;
        }
        bool show = runManager != null && runManager.runState == RunState.BattleWon;
        if (rewardPanel.activeSelf != show)
        {
            rewardPanel.SetActive(show);
        }
        if (!show || rewardSlots == null)
        {
            return;
        }

        for (int i = 0; i < rewardSlots.Length; i++)
        {
            RewardCardSlotUI slot = rewardSlots[i];
            if (slot == null)
            {
                continue;
            }
            if (i < runManager.currentRewardOffer.Count && runManager.currentRewardOffer[i] != null)
            {
                slot.Show(runManager.currentRewardOffer[i], i);
            }
            else
            {
                slot.Hide();
            }
        }
    }

    /// <summary>
    /// 휴식 패널 (Phase 8-B): RunManager가 있고 휴식 중(Resting)일 때만 켠다. RunManager가 없는 씬은 항상 숨김.
    /// - 첫 화면: "체력 회복 +N"(가득 차 있으면 +0, 그래도 누를 수 있다), "카드 강화"(후보가 없으면 비활성), 현재 체력
    /// - 강화 화면: 강화 가능한 카드 수만큼 칸을 보여 주고 나머지 칸은 숨긴다. [뒤로] → 첫 화면
    /// 회복량·후보 목록은 RunManager가 계산한 값을 읽기만 한다.
    /// </summary>
    private void UpdateRest()
    {
        if (restPanel == null)
        {
            return;
        }
        bool show = runManager != null && runManager.runState == RunState.Resting;
        if (restPanel.activeSelf != show)
        {
            restPanel.SetActive(show);
        }
        if (!show)
        {
            restShowingUpgrade = false;   // 다음 휴식은 항상 첫 화면부터
            return;
        }

        // 강화할 카드가 없어졌는데 강화 화면에 있으면 첫 화면으로 돌린다 (안전장치)
        bool canUpgrade = runManager.CanRestUpgrade();
        if (!canUpgrade)
        {
            restShowingUpgrade = false;
        }
        if (restChoiceView != null && restChoiceView.activeSelf == restShowingUpgrade)
        {
            restChoiceView.SetActive(!restShowingUpgrade);
        }
        if (restUpgradeView != null && restUpgradeView.activeSelf != restShowingUpgrade)
        {
            restUpgradeView.SetActive(restShowingUpgrade);
        }

        if (!restShowingUpgrade)
        {
            // 첫 화면
            SetText(restHealButtonLabel, "체력 회복 +" + runManager.GetRestHealAmount());
            if (restUpgradeButton != null && restUpgradeButton.interactable != canUpgrade)
            {
                restUpgradeButton.interactable = canUpgrade;
            }
            // (Phase 10-E) 버튼 글자색: 회복 = recovery / 강화 = arcaneGold / 비활성 = textDim
            UITheme t = UITheme.Resolve(theme);
            SetButtonLabelColor(restHealButton, restHealButtonLabel, t.recovery, t.textDim);
            SetButtonLabelColor(restUpgradeButton, restUpgradeButtonLabel, t.arcaneGold, t.textDim);
            Combatant c = combat.player.combatant;
            SetText(restHpText, "체력 " + c.currentHp + "/" + c.maxHp);
            return;
        }

        // 강화 화면
        if (restSlots == null)
        {
            return;
        }
        List<CardInstance> candidates = runManager.GetRestUpgradeCandidates();
        if (candidates.Count > restSlots.Length && !restSlotWarningLogged)
        {
            Debug.LogWarning("[BattleUI] 강화 후보 " + candidates.Count + "장이 휴식 카드 칸 " + restSlots.Length + "개보다 많다. 앞의 " + restSlots.Length + "장만 표시한다.");
            restSlotWarningLogged = true;
        }
        for (int i = 0; i < restSlots.Length; i++)
        {
            RestCardSlotUI slot = restSlots[i];
            if (slot == null)
            {
                continue;
            }
            if (i < candidates.Count && candidates[i] != null)
            {
                slot.Show(candidates[i]);
            }
            else
            {
                slot.Hide();
            }
        }
    }

    /// <summary>런 진행 표시를 갱신한다. 문구는 GetRunProgressText가 만든다.</summary>
    private void UpdateRunProgress()
    {
        SetText(runProgressText, GetRunProgressText(runManager));
    }

    /// <summary>
    /// 런 진행 문구. 계산하지 않고 RunManager 값을 읽기만 한다. (RunManager가 없으면 빈 글자)
    ///  - 직선 진행 (기존 그대로): "전투 1/3" / 휴식 중 "휴식 (전투 2/3 후)" / 시작 전 빈 글자
    ///  - 맵 모드 (Phase 11-3, Docs/27 Q6): "제1구역 · 전투 2" / 휴식 중 "제1구역 · 휴식 (전투 2 후)"
    /// </summary>
    public static string GetRunProgressText(RunManager run)
    {
        if (run == null)
        {
            return "";
        }

        if (run.IsMapMode)
        {
            MapData map = run.CurrentMap;
            if (run.runState == RunState.Resting && map != null)
            {
                return map.zoneName + " · 휴식 (전투 " + run.currentBattle + " 후)";
            }
            return MapUI.GetProgressText(run);   // 맵 상단과 같은 형식
        }

        if (run.runState == RunState.Resting)
        {
            return "휴식 (전투 " + run.currentBattle + "/" + run.totalBattles + " 후)";
        }
        if (run.currentBattle > 0)
        {
            return "전투 " + run.currentBattle + "/" + run.totalBattles;
        }
        return "";
    }

    /// <summary>
    /// 마우스로 버튼을 누르면 그 버튼이 "선택됨" 상태로 남는다. 이때 Space를 누르면 버튼이 한 번 더 눌릴 수 있으므로
    /// 선택 상태를 매 프레임 비운다. (Space = 턴 종료는 CombatManager의 키보드 조작만 처리하게 하기 위해서)
    /// </summary>
    private void LateUpdate()
    {
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void UpdateLog()
    {
        SetText(logText, BattleLog.GetRecentText(logLineCount));
    }

    private void UpdatePlayer()
    {
        PlayerController player = combat.player;
        Combatant c = player.combatant;

        SetText(turnText, "턴 " + combat.turnCount + " · " + StateToText(combat.state));
        SetText(playerHpText, "HP " + c.currentHp + " / " + c.maxHp);
        ApplyHpBar(playerHpBarFill, c.currentHp, c.maxHp);   // (Phase 10-E) 글자 아래 HP 막대
        SetText(playerBlockText, "방어도 " + c.block);
        SetText(playerEnergyText, "에너지 " + player.energy + " / " + player.maxEnergy);
        SetText(playerEffectsText, "상태 효과\n" + EffectsToText(c.statusEffects));
        SetText(energyText, "에너지\n" + player.energy + " / " + player.maxEnergy);
    }

    private void UpdateEnemies()
    {
        if (enemySlots == null)
        {
            return;
        }
        for (int i = 0; i < enemySlots.Length; i++)
        {
            EnemySlotUI slot = enemySlots[i];
            if (slot == null)
            {
                continue;
            }

            EnemyController enemy = (i < combat.enemies.Count) ? combat.enemies[i] : null;

            // 살아 있고 이번 전투에 참가 중인 적만 보여 준다. 죽은 적의 칸은 비워 둔다. (칸 자체는 남겨서 배치·번호 유지)
            bool alive = enemy != null && !enemy.IsDead && combat.livingEnemies.Contains(enemy);
            if (alive)
            {
                slot.Show(enemy, i + 1, i == combat.selectedEnemyIndex);
            }
            else
            {
                slot.ShowEmpty();
            }
        }
    }

    private void UpdateHand(CardManager cards)
    {
        if (cardSlots == null)
        {
            return;
        }
        int visibleCount = (cards != null) ? Mathf.Min(cards.hand.Count, cardSlots.Length) : 0;
        UpdateHandLayout(visibleCount);
        UpdateHoverLimits();

        for (int i = 0; i < cardSlots.Length; i++)
        {
            CardSlotUI slot = cardSlots[i];
            if (slot == null)
            {
                continue;
            }
            if (cards != null && i < cards.hand.Count && cards.hand[i] != null)
            {
                CardInstance card = cards.hand[i];
                bool canAfford = combat.player.CanAfford(card.Cost);   // 로직의 판단을 읽기만 한다 (흐리게 표시용)
                slot.Show(card, i, canAfford, combat.player.combatant);
            }
            else
            {
                slot.Hide();   // 손패가 없는 칸은 숨긴다
            }
        }
    }

    /// <summary>
    /// 손패 배치 (Phase 10 손패 보완). 보이는 카드 수, 손패 영역 크기, 카드 폭 설정이 바뀌었을 때만 다시 놓는다.
    /// 카드 크기는 유지하고, 자리가 모자라면 겹친다 (계산 = HandLayout). 다시 놓을 때 호버 확대는 풀린다.
    /// 영역 크기는 Canvas Scaler가 적용된 뒤의 캔버스 단위 값이다.
    /// </summary>
    private void UpdateHandLayout(int count)
    {
        if (handArea == null)
        {
            return;
        }
        Vector2 areaSize = handArea.rect.size;
        if (areaSize.x <= 0f || areaSize.y <= 0f)
        {
            return;   // 첫 프레임처럼 영역 크기가 아직 없으면 다음 프레임에 다시 시도
        }
        if (count == lastHandCount && areaSize == lastHandAreaSize && handCardWidth == lastHandCardWidth)
        {
            return;
        }
        lastHandCount = count;
        lastHandAreaSize = areaSize;
        lastHandCardWidth = handCardWidth;

        // 장수를 1로 넣으면 "카드 한 장도 안 들어갈 만큼 영역이 좁거나 낮을 때만" 폭이 줄어든다
        float maxHeight = areaSize.y - handKeyMarkerHeight;
        float width = CardFaceUI.CalcHandCardWidth(1, areaSize.x, 0f, handCardWidth, maxHeight);
        float step = HandLayout.CalcHandStep(count, areaSize.x, width, handSpacing);
        float firstLeft = HandLayout.CalcFirstCardLeft(count, areaSize.x, width, step);

        for (int i = 0; i < count; i++)
        {
            if (cardSlots[i] != null)
            {
                cardSlots[i].SetHandPosition(firstLeft + step * i, width, HandLayout.CalcVisibleWidth(i, count, width, step));
            }
        }
    }

    /// <summary>
    /// 호버 확대가 가리면 안 되는 선(보호선)을 구해서 칸에 넘긴다.
    /// 보호선 = 플레이어 상태창과 보이는 적 칸의 아래 끝 중 가장 낮은 값 (손패 영역 아래 끝에서 잰 높이)
    /// </summary>
    private void UpdateHoverLimits()
    {
        if (handArea == null)
        {
            return;
        }
        float guardLine = float.PositiveInfinity;
        if (playerPanel != null)
        {
            guardLine = Mathf.Min(guardLine, GetBottomAboveHand(playerPanel));
        }
        if (enemySlots != null)
        {
            foreach (EnemySlotUI enemySlot in enemySlots)
            {
                if (enemySlot != null && enemySlot.content != null && enemySlot.content.activeInHierarchy)
                {
                    guardLine = Mathf.Min(guardLine, GetBottomAboveHand((RectTransform)enemySlot.transform));
                }
            }
        }
        foreach (CardSlotUI slot in cardSlots)
        {
            if (slot != null)
            {
                slot.SetHoverLimits(0f, handArea.rect.width, guardLine, hoverMargin, hoverMaxScale);
            }
        }
    }

    // target의 아래 끝이 손패 영역 아래 끝보다 얼마나 위에 있는지 (캔버스 단위)
    private float GetBottomAboveHand(RectTransform target)
    {
        target.GetWorldCorners(worldCorners);   // [0] = 왼쪽 아래
        return handArea.InverseTransformPoint(worldCorners[0]).y - handArea.rect.yMin;
    }

    private void UpdatePiles(CardManager cards)
    {
        if (cards == null)
        {
            return;
        }
        SetText(drawPileText, "뽑기 더미\n" + cards.drawPile.Count + "장");
        SetText(discardPileText, "버림 더미\n" + cards.discardPile.Count + "장");
        SetText(deckCountText, "덱 " + cards.runDeck.Count + "장");   // 런 덱 전체 장수 (Phase 7-C)
    }

    // ---------------------------------------------------------------
    // 도우미 함수 (표시용 글자 만들기만 한다. 계산은 하지 않는다)
    // ---------------------------------------------------------------

    /// <summary>
    /// HP 막대 채움 갱신 (Phase 10-E). 비율은 적 칸과 같은 EnemySlotUI.CalcHpRatio. 값이 바뀔 때만 대입한다.
    /// 막대가 비어 있으면(null) 아무것도 하지 않는다.
    /// </summary>
    public static void ApplyHpBar(RectTransform fill, int current, int max)
    {
        if (fill == null)
        {
            return;
        }
        float ratio = EnemySlotUI.CalcHpRatio(current, max);
        if (!Mathf.Approximately(fill.anchorMax.x, ratio))
        {
            fill.anchorMax = new Vector2(ratio, 1f);
        }
    }

    /// <summary>
    /// 마지막 공격 계산 띠 (Phase 10-E). 글이 비어 있으면 띠를 숨기고, 있으면 보여 주며 글자를 넣는다.
    /// 계산하지 않고 PlayerController.lastAttackFormulaText를 그대로 보여 준다.
    /// </summary>
    public static void ShowLastCalc(GameObject band, TMP_Text text, string formula)
    {
        if (band == null)
        {
            return;
        }
        bool show = !string.IsNullOrEmpty(formula);
        if (band.activeSelf != show)
        {
            band.SetActive(show);
        }
        if (show)
        {
            SetText(text, formula);
        }
    }

    /// <summary>버튼 글자색: 눌 수 있으면 강조색, 비활성이면 흐린 색 (같은 색이면 건너뛴다)</summary>
    private static void SetButtonLabelColor(Button button, TMP_Text label, Color normal, Color disabled)
    {
        if (button == null || label == null)
        {
            return;
        }
        Color color = button.interactable ? normal : disabled;
        if (label.color != color)
        {
            label.color = color;
        }
    }

    /// <summary>상태 효과 목록을 한 줄에 하나씩. 예: "공격력 증가 +2 (2턴)". 없으면 "없음"</summary>
    public static string EffectsToText(List<StatusEffect> effects)
    {
        if (effects == null || effects.Count == 0)
        {
            return "없음";
        }
        string text = "";
        for (int i = 0; i < effects.Count; i++)
        {
            text += (i > 0 ? "\n" : "") + effects[i].ToTurnText();
        }
        return text;
    }

    /// <summary>텍스트가 바뀌었을 때만 새로 넣는다. (텍스트 칸이 비어 있어도 에러가 나지 않게)</summary>
    public static void SetText(TMP_Text target, string value)
    {
        if (target != null && target.text != value)
        {
            target.text = value;
        }
    }

    private static string StateToText(BattleState state)
    {
        switch (state)
        {
            case BattleState.NotStarted: return "전투 전";
            case BattleState.PlayerTurn: return "플레이어 턴";
            case BattleState.EnemyTurn: return "적 턴";
            case BattleState.Victory: return "승리";
            case BattleState.Defeat: return "패배";
        }
        return "";
    }
}
