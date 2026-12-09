using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 손패 카드 한 장을 표시하고, 클릭을 받는다 (Phase 5-A 표시 / 5-B 클릭 / 10-C 카드 겉모습 = CardFaceUI).
/// BattleUI가 매 프레임 Show() 또는 Hide()를 호출하고, 손패 장수가 바뀔 때 SetCardWidth()로 크기를 정한다.
/// - 카드 겉모습(이름·비용·그림·공식·설명·강화 테두리)은 CardFaceUI가 그린다. 이 스크립트는 그리지 않는다.
/// - 효과 설명은 로직 쪽 CardDescription이 만든 문장을 그대로 쓴다. (강화 수치, 버프 보정 포함)
/// - 클릭하면 CombatManager.InputPlayCard(칸 번호)를 부른다. 숫자키와 같은 함수다.
///   사용 가능 여부(에너지, 대상, 턴)는 로직이 판단한다. 이 스크립트는 판단하지 않는다.
/// - 칸 루트의 투명 Image가 클릭을 받는다 → 클릭 영역 = 카드 크기.
/// - 손패가 없는 칸은 Hide()로 오브젝트가 꺼지므로 클릭이 들어오지 않는다.
/// </summary>
public class CardSlotUI : MonoBehaviour, IPointerClickHandler
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public CombatManager combat;      // 클릭 시 호출할 전투 관리자
    public int slotIndex = 0;         // 이 칸의 번호 = 손패 번호 (0부터)
    public CanvasGroup canvasGroup;   // 카드 전체를 흐리게 할 때 사용 (에너지 부족)
    public TMP_Text keyText;          // 키보드 번호 "[1]" (숫자키 1~9, 10번째는 0). 카드 바깥 위쪽
    public CardFaceUI face;           // 카드 겉모습 (Phase 10-C)

    [Header("표시")]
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
        if (face != null)
        {
            face.ShowInstance(card, user);   // 겉모습은 CardFaceUI가 (강화 표시·설명 포함)
        }
    }

    /// <summary>
    /// 카드 크기를 정한다 (Phase 10-C 손패 자동 축소). 칸 크기 = 폭 × (폭 × 1.5),
    /// 카드 겉모습은 기준 크기 190×285를 scale로 줄이거나 늘린다 → 글자·테두리도 같은 비율.
    /// </summary>
    public void SetCardWidth(float width)
    {
        RectTransform rect = transform as RectTransform;
        if (rect != null)
        {
            Vector2 size = new Vector2(width, CardFaceUI.CardHeightFor(width));
            if (rect.sizeDelta != size)
            {
                rect.sizeDelta = size;
            }
        }
        if (face != null)
        {
            face.transform.localScale = Vector3.one * (width / CardFaceUI.BaseWidth);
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
