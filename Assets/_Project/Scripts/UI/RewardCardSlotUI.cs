using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 보상 카드 한 장을 표시하고, 클릭을 받는다 (Phase 7-C, 10-C부터 겉모습 = CardFaceUI).
/// BattleUI가 보상 화면이 떠 있을 때 매 프레임 Show() 또는 Hide()를 호출한다.
/// - 겉모습은 손패와 같은 CardFaceUI가 그린다. 보상 후보는 CardData라서 CardFaceUI.ShowData를 쓴다
///   (표시용 인스턴스는 CardFaceUI가 만든다. 덱에는 넣지 않는다. 설명은 버프 보정 없는 기본 수치)
/// - 클릭하면 RunManager.ChooseReward(칸 번호)를 부른다. 손패용 InputPlayCard는 부르지 않는다.
///   고를 수 있는지(런 상태, 번호 범위)는 로직(RunManager)이 판단한다.
/// - 칸 루트의 투명 Image가 클릭을 받는다 → 클릭 영역 = 카드 크기.
/// </summary>
public class RewardCardSlotUI : MonoBehaviour, IPointerClickHandler
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public RunManager runManager;     // 클릭 시 호출할 런 관리자
    public int slotIndex = 0;         // 이 칸의 번호 = 보상 후보 번호 (0부터)
    public CardFaceUI face;           // 카드 겉모습 (Phase 10-C)

    /// <summary>보상 후보 한 장을 보여 준다. data = 후보 카드, index = 후보 번호(0부터)</summary>
    public void Show(CardData data, int index)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        slotIndex = index;
        if (face != null)
        {
            face.ShowData(data);
        }
    }

    /// <summary>후보가 없는 칸은 숨긴다. (꺼진 오브젝트는 클릭을 받지 않는다)</summary>
    public void Hide()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    /// <summary>카드 클릭 (왼쪽 버튼만) → 보상 선택</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || runManager == null)
        {
            return;
        }
        runManager.ChooseReward(slotIndex);
    }

    /// <summary>등급 → 표시 글자 (CardFaceUI의 등급 글자도 이 함수를 쓴다)</summary>
    public static string GetRarityText(CardRarity rarity)
    {
        switch (rarity)
        {
            case CardRarity.Rare: return "희귀";
            case CardRarity.Legendary: return "전설";
        }
        return "일반";
    }
}
