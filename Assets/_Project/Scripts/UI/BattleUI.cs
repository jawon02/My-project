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
/// </summary>
public class BattleUI : MonoBehaviour
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public CombatManager combat;

    [Header("상단: 전투 로그")]
    public TMP_Text logText;
    public int logLineCount = 5;          // 화면에 보여 줄 최근 로그 줄 수 (명세: 5줄)

    [Header("왼쪽: 플레이어")]
    public TMP_Text turnText;             // "턴 1 · 플레이어 턴"
    public TMP_Text playerHpText;         // "HP 70 / 70"
    public TMP_Text playerBlockText;      // "방어도 0"
    public TMP_Text playerEnergyText;     // "에너지 3 / 3"
    public TMP_Text playerEffectsText;    // 상태 효과 목록

    [Header("가운데~오른쪽: 적 칸 (왼쪽부터 1번, 칸 번호 = Enemies 리스트 칸 번호)")]
    public EnemySlotUI[] enemySlots;

    [Header("아래: 손패 (최대 10장)")]
    public CardSlotUI[] cardSlots;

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

    // ---------------------------------------------------------------
    // 버튼 연결 (턴 종료: Phase 5-B / 다시 시작: Phase 5-C)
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
    }

    /// <summary>다시 시작 버튼 클릭 → 새 런 + 새 전투 (초기화는 로직이 한다)</summary>
    private void OnRestartClicked()
    {
        if (combat != null)
        {
            combat.RestartRun();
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
        UpdateEnemies();
        UpdateHand(cards);
        UpdatePiles(cards);
        UpdateResult();
    }

    /// <summary>전투가 끝났으면(승리·패배) 결과 패널을 켜고, 아니면 끈다.</summary>
    private void UpdateResult()
    {
        if (resultPanel == null)
        {
            return;
        }
        bool over = combat.IsBattleOver;
        if (resultPanel.activeSelf != over)
        {
            resultPanel.SetActive(over);
        }
        if (over)
        {
            SetText(resultText, combat.state == BattleState.Victory ? "승리" : "패배");
        }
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

    private void UpdatePiles(CardManager cards)
    {
        if (cards == null)
        {
            return;
        }
        SetText(drawPileText, "뽑기 더미\n" + cards.drawPile.Count + "장");
        SetText(discardPileText, "버림 더미\n" + cards.discardPile.Count + "장");
    }

    // ---------------------------------------------------------------
    // 도우미 함수 (표시용 글자 만들기만 한다. 계산은 하지 않는다)
    // ---------------------------------------------------------------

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
