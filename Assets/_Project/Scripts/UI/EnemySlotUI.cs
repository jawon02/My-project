using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 적 칸 하나를 표시하고, 클릭을 받는다 (Phase 5-A 표시 / 5-B 클릭).
/// BattleUI가 매 프레임 Show() 또는 ShowEmpty()를 호출한다.
/// 칸 번호는 CombatManager의 Enemies 리스트 칸 번호로 고정이다. 적이 죽어도 칸은 그대로 남고 내용만 비운다.
/// 클릭하면 CombatManager.InputSelectEnemy(칸 번호)를 부른다. 쓰러진 적이면 로직(SelectEnemy)이 거절한다.
/// </summary>
public class EnemySlotUI : MonoBehaviour, IPointerClickHandler
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public CombatManager combat;    // 클릭 시 호출할 전투 관리자
    public int slotIndex = 0;       // 이 칸의 번호 = Enemies 리스트 칸 번호 (0부터)
    public GameObject content;      // 글자들을 담은 오브젝트. 적이 없으면 꺼서 칸을 비운다
    public Image background;        // 칸 배경 (선택된 적 강조용)
    public TMP_Text titleText;      // "1번 슬라임"
    public TMP_Text hpText;         // "HP 40 / 40"
    public TMP_Text blockText;      // "방어도 0"
    public TMP_Text effectsText;    // 상태 효과 목록
    public TMP_Text intentText;     // "다음 행동: 공격 7"

    [Header("테마 (Phase 10-B) — 색은 테마에서 읽는다. 비어 있으면 기본값 테마")]
    public UITheme theme;
    [Range(0f, 1f)] public float backgroundAlpha = 0.95f;   // 보통 칸 = 테마 panel 색 + 이 투명도
    [Range(0f, 1f)] public float selectedAlpha = 0.45f;     // 지금 선택된 대상 = 테마 arcaneGold 색 + 이 투명도
    [Range(0f, 1f)] public float emptyAlpha = 0.35f;        // 비어 있는 칸(죽은 적) = 테마 background 색 + 이 투명도

    /// <summary>살아 있는 적을 보여 준다. number = 화면에 보일 고정 번호(1부터), selected = 지금 대상인지</summary>
    public void Show(EnemyController enemy, int number, bool selected)
    {
        if (content != null && !content.activeSelf)
        {
            content.SetActive(true);
        }
        if (background != null)
        {
            UITheme t = UITheme.Resolve(theme);
            background.color = selected ? UITheme.WithAlpha(t.arcaneGold, selectedAlpha)
                                        : UITheme.WithAlpha(t.panel, backgroundAlpha);
        }

        Combatant c = enemy.combatant;
        string enemyName = (enemy.data != null) ? enemy.data.enemyName : enemy.gameObject.name;

        BattleUI.SetText(titleText, number + "번 " + enemyName + (selected ? "  ◀ 대상" : ""));
        BattleUI.SetText(hpText, "HP " + c.currentHp + " / " + c.maxHp);
        BattleUI.SetText(blockText, "방어도 " + c.block);
        BattleUI.SetText(effectsText, "상태 효과\n" + BattleUI.EffectsToText(c.statusEffects));
        BattleUI.SetText(intentText, "다음 행동\n" + enemy.nextActionPreview);   // 로직이 보정까지 반영해 만든 예고 문구
    }

    /// <summary>칸을 비운다. (죽은 적, 또는 아직 전투 시작 전)</summary>
    public void ShowEmpty()
    {
        if (content != null && content.activeSelf)
        {
            content.SetActive(false);
        }
        if (background != null)
        {
            background.color = UITheme.WithAlpha(UITheme.Resolve(theme).background, emptyAlpha);
        }
    }

    /// <summary>적 칸 클릭 (왼쪽 버튼만) → 대상 선택 입력 함수 호출. 선택 가능 여부는 로직이 판단한다.</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || combat == null)
        {
            return;
        }
        combat.InputSelectEnemy(slotIndex);
    }
}
