using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 손패 카드 한 장을 표시한다 (Phase 5-A). BattleUI가 매 프레임 Show() 또는 Hide()를 호출한다.
/// 효과 설명은 로직 쪽 CardDescription이 만든 문장을 그대로 쓴다. (강화된 카드는 강화 수치)
/// </summary>
public class CardSlotUI : MonoBehaviour
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public Image background;
    public TMP_Text keyText;          // 키보드 번호 "[1]" (숫자키 1~9, 10번째는 0)
    public TMP_Text nameText;         // "타격+" (강화 시 + 표시)
    public TMP_Text costText;         // "비용 1"
    public TMP_Text typeText;         // "공격 · 단일"
    public TMP_Text descriptionText;  // "적 1명에게 피해 9"

    [Header("색 (인스펙터에서 바꿀 수 있다)")]
    public Color normalColor = new Color(0.16f, 0.22f, 0.32f, 0.95f);
    public Color upgradedColor = new Color(0.18f, 0.32f, 0.22f, 0.95f);   // 강화된 카드

    /// <summary>카드 한 장을 보여 준다. handIndex = 손패 번호(0부터)</summary>
    public void Show(CardInstance card, int handIndex)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        if (background != null)
        {
            background.color = card.isUpgraded ? upgradedColor : normalColor;
        }

        int keyNumber = (handIndex < 9) ? handIndex + 1 : 0;   // 1~9번째 = 숫자키 1~9, 10번째 = 0
        BattleUI.SetText(keyText, "[" + keyNumber + "]");
        BattleUI.SetText(nameText, card.Name);                 // 강화된 카드는 이름 뒤에 + (CardInstance.Name)
        BattleUI.SetText(costText, "비용 " + card.Cost);
        BattleUI.SetText(typeText, CardDescription.GetTypeText(card.Type) + " · " + CardDescription.GetTargetText(card.TargetType));
        BattleUI.SetText(descriptionText, CardDescription.Get(card));
    }

    /// <summary>손패가 없는 칸은 숨긴다.</summary>
    public void Hide()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }
}
