using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 손패 카드 한 장을 표시하고, 클릭을 받는다 (Phase 5-A 표시 / 5-B 클릭).
/// BattleUI가 매 프레임 Show() 또는 Hide()를 호출한다.
/// - 효과 설명은 로직 쪽 CardDescription이 만든 문장을 그대로 쓴다. (강화 수치, 버프 보정 포함)
/// - 클릭하면 CombatManager.InputPlayCard(칸 번호)를 부른다. 숫자키와 같은 함수다.
///   사용 가능 여부(에너지, 대상, 턴)는 로직이 판단한다. 이 스크립트는 판단하지 않는다.
/// - 손패가 없는 칸은 Hide()로 오브젝트가 꺼지므로 클릭이 들어오지 않는다.
/// </summary>
public class CardSlotUI : MonoBehaviour, IPointerClickHandler
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public CombatManager combat;      // 클릭 시 호출할 전투 관리자
    public int slotIndex = 0;         // 이 칸의 번호 = 손패 번호 (0부터)
    public Image background;
    public CanvasGroup canvasGroup;   // 카드 전체를 흐리게 할 때 사용 (에너지 부족)
    public TMP_Text keyText;          // 키보드 번호 "[1]" (숫자키 1~9, 10번째는 0)
    public TMP_Text nameText;         // "타격+" (강화 시 + 표시)
    public TMP_Text formulaText;      // 수학 카드 공식 "+2" / "×2" (Phase 6-C, 표시 전용). 공식이 없는 카드는 숨긴다
    public TMP_Text costText;         // "비용 1"
    public TMP_Text typeText;         // "공격 · 단일"
    public TMP_Text descriptionText;  // "적 1명에게 피해 9"

    [Header("테마 (Phase 10-B) — 색은 테마에서 읽는다. 비어 있으면 기본값 테마")]
    public UITheme theme;
    [Range(0f, 1f)] public float backgroundAlpha = 0.95f;    // 보통 카드 바탕 = 테마 panel 색 + 이 투명도
    [Range(0f, 1f)] public float upgradedAlpha = 0.25f;      // 강화된 카드 바탕 = 테마 arcaneGold 색 + 이 투명도 (10-C에서 금빛 테두리로 교체 예정)
    [Range(0f, 1f)] public float unaffordableAlpha = 0.4f;   // 에너지 부족 카드의 투명도 (흐리게)

    /// <summary>
    /// 카드 한 장을 보여 준다. handIndex = 손패 번호(0부터)
    /// canAfford = 지금 에너지로 낼 수 있는지 (로직의 PlayerController.CanAfford 결과를 BattleUI가 넘겨준다)
    /// user = 카드를 쓰는 사람(플레이어)의 Combatant. 설명에 버프 보정을 반영할 때 쓴다. (null이면 기본 수치)
    /// </summary>
    public void Show(CardInstance card, int handIndex, bool canAfford, Combatant user)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        if (background != null)
        {
            // 강화된 카드는 금색을 옅게, 보통 카드는 panel 색 (강화 표시는 금색: Docs/13·Phase 9 확정)
            UITheme t = UITheme.Resolve(theme);
            background.color = card.isUpgraded ? UITheme.WithAlpha(t.arcaneGold, upgradedAlpha)
                                               : UITheme.WithAlpha(t.panel, backgroundAlpha);
        }
        if (canvasGroup != null)
        {
            // 흐리게만 한다. 클릭(blocksRaycasts)은 그대로 둬서, 눌렀을 때 로직이 "에너지 부족" 로그를 남기게 한다.
            float alpha = canAfford ? 1f : unaffordableAlpha;
            if (canvasGroup.alpha != alpha)
            {
                canvasGroup.alpha = alpha;
            }
        }

        int keyNumber = (handIndex < 9) ? handIndex + 1 : 0;   // 1~9번째 = 숫자키 1~9, 10번째 = 0
        BattleUI.SetText(keyText, "[" + keyNumber + "]");
        BattleUI.SetText(nameText, card.Name);                 // 강화된 카드는 이름 뒤에 + (CardInstance.Name)
        ShowFormula(card.FormulaText);                         // 공식 (강화 시 강화 공식, 로직의 CardInstance가 정한다)
        BattleUI.SetText(costText, "비용 " + card.Cost);
        BattleUI.SetText(typeText, CardDescription.GetTypeText(card.Type) + " · " + CardDescription.GetTargetText(card.TargetType));
        BattleUI.SetText(descriptionText, CardDescription.Get(card, user));   // 보정 계산은 로직(CardDescription)이 한다
    }

    /// <summary>
    /// 공식 칸 (Phase 6-C). 공식 문자열이 있으면 보여 주고, 없으면(일반 카드) 칸을 끈다.
    /// formulaText가 연결되지 않은 씬(메뉴를 다시 실행하기 전)에서는 아무것도 하지 않는다.
    /// </summary>
    private void ShowFormula(string formula)
    {
        if (formulaText == null)
        {
            return;
        }
        bool hasFormula = !string.IsNullOrEmpty(formula);
        if (formulaText.gameObject.activeSelf != hasFormula)
        {
            formulaText.gameObject.SetActive(hasFormula);   // 상태가 바뀔 때만 켜고 끈다
        }
        if (hasFormula)
        {
            BattleUI.SetText(formulaText, formula);
        }
    }

    /// <summary>손패가 없는 칸은 숨긴다. (꺼진 오브젝트는 클릭을 받지 않는다)</summary>
    public void Hide()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    /// <summary>카드 클릭 (왼쪽 버튼만) → 숫자키와 같은 입력 함수 호출</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || combat == null)
        {
            return;
        }
        combat.InputPlayCard(slotIndex);
    }
}
