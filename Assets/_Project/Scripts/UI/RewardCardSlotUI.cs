using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 보상 카드 한 장을 표시하고, 클릭을 받는다 (Phase 7-C).
/// BattleUI가 보상 화면이 떠 있을 때 매 프레임 Show() 또는 Hide()를 호출한다.
/// - 모양은 손패 카드 칸(CardSlotUI)과 같고, 등급 글자·색이 추가된다.
/// - 보상 후보는 CardData라서, 설명을 얻기 위해 "표시용" CardInstance를 만든다. 덱에는 넣지 않는다.
///   설명은 버프 보정 없는 기본 수치 = CardDescription.Get(카드)
/// - 클릭하면 RunManager.ChooseReward(칸 번호)를 부른다. 손패용 InputPlayCard는 부르지 않는다.
///   고를 수 있는지(런 상태, 번호 범위)는 로직(RunManager)이 판단한다.
/// </summary>
public class RewardCardSlotUI : MonoBehaviour, IPointerClickHandler
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public RunManager runManager;     // 클릭 시 호출할 런 관리자
    public int slotIndex = 0;         // 이 칸의 번호 = 보상 후보 번호 (0부터)
    public Image background;
    public TMP_Text rarityText;       // "일반" / "희귀" / "전설"
    public TMP_Text nameText;
    public TMP_Text formulaText;      // 수학 카드 공식. 공식이 없는 카드는 숨긴다
    public TMP_Text costText;
    public TMP_Text typeText;
    public TMP_Text descriptionText;

    [Header("색 (인스펙터에서 바꿀 수 있다)")]
    public Color backgroundColor = new Color(0.16f, 0.22f, 0.32f, 0.98f);
    public Color commonColor = new Color(0.85f, 0.85f, 0.85f, 1f);       // 일반: 흰/회색
    public Color rareColor = new Color(0.40f, 0.65f, 1f, 1f);            // 희귀: 파랑
    public Color legendaryColor = new Color(1f, 0.80f, 0.25f, 1f);       // 전설: 금색

    private CardData shownData;       // 지금 보여 주는 카드 (같은 카드면 표시용 인스턴스를 다시 만들지 않는다)
    private CardInstance shownCard;   // 표시 전용 인스턴스 (덱에 들어가지 않는다)

    /// <summary>보상 후보 한 장을 보여 준다. data = 후보 카드, index = 후보 번호(0부터)</summary>
    public void Show(CardData data, int index)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        slotIndex = index;
        if (background != null && background.color != backgroundColor)
        {
            background.color = backgroundColor;
        }

        // 표시용 인스턴스: 카드가 바뀌었을 때만 새로 만든다
        if (shownData != data || shownCard == null)
        {
            shownData = data;
            shownCard = new CardInstance(data);
        }

        BattleUI.SetText(rarityText, GetRarityText(data.rarity));
        if (rarityText != null)
        {
            rarityText.color = GetRarityColor(data.rarity);
        }
        BattleUI.SetText(nameText, shownCard.Name);
        ShowFormula(shownCard.FormulaText);
        BattleUI.SetText(costText, "비용 " + shownCard.Cost);
        BattleUI.SetText(typeText, CardDescription.GetTypeText(shownCard.Type) + " · " + CardDescription.GetTargetText(shownCard.TargetType));
        BattleUI.SetText(descriptionText, CardDescription.Get(shownCard));   // 버프 보정 없는 기본 수치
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

    /// <summary>공식 칸: 공식이 있으면 보여 주고, 없으면 끈다. (CardSlotUI와 같은 방식)</summary>
    private void ShowFormula(string formula)
    {
        if (formulaText == null)
        {
            return;
        }
        bool hasFormula = !string.IsNullOrEmpty(formula);
        if (formulaText.gameObject.activeSelf != hasFormula)
        {
            formulaText.gameObject.SetActive(hasFormula);
        }
        if (hasFormula)
        {
            BattleUI.SetText(formulaText, formula);
        }
    }

    /// <summary>등급 → 표시 글자</summary>
    public static string GetRarityText(CardRarity rarity)
    {
        switch (rarity)
        {
            case CardRarity.Rare: return "희귀";
            case CardRarity.Legendary: return "전설";
        }
        return "일반";
    }

    /// <summary>등급 → 글자 색 (인스펙터 색 사용)</summary>
    private Color GetRarityColor(CardRarity rarity)
    {
        switch (rarity)
        {
            case CardRarity.Rare: return rareColor;
            case CardRarity.Legendary: return legendaryColor;
        }
        return commonColor;
    }
}
