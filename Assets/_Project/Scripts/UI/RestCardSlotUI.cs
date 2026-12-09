using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 휴식 강화 화면의 카드 한 장을 표시하고, 클릭을 받는다 (Phase 8-B).
/// BattleUI가 휴식 강화 화면이 떠 있을 때 매 프레임 Show() 또는 Hide()를 호출한다.
/// - 보여 주는 카드는 런 덱에 실제로 있는 카드(CardInstance)다. 이 스크립트는 그 카드를 읽기만 한다.
/// - 강화 후 모습은 "표시 전용" 임시 CardInstance(같은 CardData)를 새로 만들어 Upgrade()한 것으로 보여 준다.
///   임시 카드는 덱에 들어가지 않으므로 미리보기 때문에 실제 덱 카드가 강화되는 일은 없다.
/// - 클릭하면 RunManager.RestUpgrade(실제 카드)를 부른다. 실제 강화는 이 클릭에서만 일어난다.
///   강화할 수 있는지(휴식 상태인지, 덱에 있는지, 이미 강화됐는지, 중복 클릭인지)는 로직(RunManager)이 판단한다.
/// </summary>
public class RestCardSlotUI : MonoBehaviour, IPointerClickHandler
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public RunManager runManager;     // 클릭 시 호출할 런 관리자
    public Image background;
    public TMP_Text nameText;         // "타격 → 타격+"
    public TMP_Text changeText;       // "6 → 9" (강화 전 수치 → 강화 후 수치)
    public TMP_Text descriptionText;  // 강화 후 설명

    [Header("테마 (Phase 10-B) — 색은 테마에서 읽는다. 비어 있으면 기본값 테마")]
    public UITheme theme;
    [Range(0f, 1f)] public float backgroundAlpha = 0.98f;   // 칸 바탕 = 테마 panel 색 + 이 투명도

    private CardInstance shownCard;      // 지금 보여 주는 실제 덱 카드 (읽기만 한다)
    private CardInstance previewCard;    // 강화 후 미리보기용 임시 카드 (덱에 들어가지 않는다)

    /// <summary>강화 후보 카드 한 장을 보여 준다. card = 런 덱의 실제 카드</summary>
    public void Show(CardInstance card)
    {
        if (card == null || card.data == null)
        {
            Hide();
            return;
        }
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        UITheme t = UITheme.Resolve(theme);
        Color backgroundColor = UITheme.WithAlpha(t.panel, backgroundAlpha);
        if (background != null && background.color != backgroundColor)
        {
            background.color = backgroundColor;
        }

        // 미리보기용 임시 카드: 보여 줄 카드가 바뀌었을 때만 새로 만든다
        if (shownCard != card || previewCard == null)
        {
            shownCard = card;
            previewCard = new CardInstance(card.data);   // 같은 원본 데이터로 만든 새 카드 (실제 덱 카드와 별개)
            previewCard.Upgrade();                        // 임시 카드만 강화한다
        }

        BattleUI.SetText(nameText, card.Name + " → " + previewCard.Name);
        BattleUI.SetText(changeText, FormatChange(card.Value, previewCard.Value, t.arcaneGold));   // (Phase 10-E) 강화 후 수치만 금색
        BattleUI.SetText(descriptionText, CardDescription.Get(previewCard));   // 강화 후 기본 수치 설명 (버프 보정 없음)
    }

    /// <summary>
    /// 수치 변화 글 (Phase 10-E). 예: "6 → &lt;color=#D4A84B&gt;9&lt;/color&gt;" — 태그를 빼면 "6 → 9" 그대로.
    /// 강화 후 수치만 highlight 색(rich text)으로 칠한다. 계산은 하지 않는다.
    /// </summary>
    public static string FormatChange(int before, int after, Color highlight)
    {
        return before + " → <color=#" + ColorUtility.ToHtmlStringRGB(highlight) + ">" + after + "</color>";
    }

    /// <summary>후보가 없는 칸은 숨긴다. (꺼진 오브젝트는 클릭을 받지 않는다)</summary>
    public void Hide()
    {
        shownCard = null;
        previewCard = null;
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    /// <summary>카드 클릭 (왼쪽 버튼만) → 이 카드를 실제로 강화하고 다음 전투로 (판단은 RunManager)</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || runManager == null || shownCard == null)
        {
            return;
        }
        runManager.RestUpgrade(shownCard);
    }
}
