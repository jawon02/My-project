using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 손패 카드 한 장을 표시하고, 클릭과 호버(마우스 올리기)를 받는다
/// (Phase 5-A 표시 / 5-B 클릭 / 10-C 카드 겉모습 = CardFaceUI / 손패 보완: 직접 배치 + 호버 확대).
/// BattleUI가 매 프레임 Show() 또는 Hide()를 호출하고, 손패 장수가 바뀔 때 SetHandPosition()으로 자리를 정한다.
/// - 카드 겉모습(이름·비용·그림·공식·설명·강화 테두리)은 CardFaceUI가 그린다. 이 스크립트는 그리지 않는다.
/// - 효과 설명은 로직 쪽 CardDescription이 만든 문장을 그대로 쓴다. (강화 수치, 버프 보정 포함)
/// - 클릭하면 CombatManager.InputPlayCard(칸 번호)를 부른다. 숫자키와 같은 함수다.
///   사용 가능 여부(에너지, 대상, 턴)는 로직이 판단한다. 이 스크립트는 판단하지 않는다.
/// - 칸 루트의 투명 Image(hitArea)만 마우스를 받는다. 겹친 곳은 위에 그려진(오른쪽) 카드가 받는다.
/// - 호버: 칸을 맨 앞에 그리고 카드 그림만 위로 키운다. 칸 자체의 크기·위치·번호는 바뀌지 않는다.
///   호버 중 감지 영역 = 가로는 원래 보이던 띠, 세로는 칸 아래 끝 ~ 확대 그림 위 끝
///   → 위로 따라가도 유지되고, 옆으로 가면 띠 경계에서 바로 옆 카드로 넘어간다.
/// - 손패가 없는 칸은 Hide()로 오브젝트가 꺼지므로 클릭이 들어오지 않는다.
/// </summary>
public class CardSlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public CombatManager combat;      // 클릭 시 호출할 전투 관리자
    public int slotIndex = 0;         // 이 칸의 번호 = 손패 번호 (0부터)
    public CanvasGroup canvasGroup;   // 카드 전체를 흐리게 할 때 사용 (에너지 부족)
    public TMP_Text keyText;          // 키보드 번호 "[1]" (숫자키 1~9, 10번째는 0). 카드 바깥 위쪽
    public CardFaceUI face;           // 카드 겉모습 (Phase 10-C)
    public Image hitArea;             // 마우스를 받는 투명 Image (칸 루트)
    public Image dimBacking;          // 흐린 카드 뒤에 까는 불투명 판 (겹친 뒤 카드가 비치지 않게)

    [Header("표시")]
    [Range(0f, 1f)] public float unaffordableAlpha = 0.4f;   // 에너지 부족 카드의 투명도 (흐리게)

    /// <summary>지금 호버로 확대된 상태인지</summary>
    public bool IsHovered { get; private set; }

    private CardInstance shownCard;      // 지금 보여 주는 카드 (카드가 바뀌면 호버를 푼다)
    private float visibleWidth = 0f;     // 옆 카드에 가려지지 않고 보이는 폭 (왼쪽부터)

    // 호버 확대 한계 (BattleUI가 SetHoverLimits로 넣는다. 좌표 = 손패 영역 왼쪽 아래가 0)
    private float hoverMinX = float.NegativeInfinity;
    private float hoverMaxX = float.PositiveInfinity;
    private float hoverGuardLine = float.PositiveInfinity;
    private float hoverMargin = 0f;
    private float hoverMaxScale = 1f;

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
        if (card != shownCard)
        {
            // 카드를 쓰면서 바로 뽑으면 장수는 그대로인데 이 칸의 카드만 바뀔 수 있다 → 확대를 푼다
            ClearHover();
            shownCard = card;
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
        if (dimBacking != null && dimBacking.gameObject.activeSelf == canAfford)
        {
            dimBacking.gameObject.SetActive(!canAfford);   // 흐린 카드일 때만 불투명 판을 켠다
        }

        int keyNumber = (handIndex < 9) ? handIndex + 1 : 0;   // 1~9번째 = 숫자키 1~9, 10번째 = 0
        BattleUI.SetText(keyText, "[" + keyNumber + "]");
        if (face != null)
        {
            face.ShowInstance(card, user);   // 겉모습은 CardFaceUI가 (강화 표시·설명 포함)
        }
    }

    /// <summary>
    /// 카드 크기를 정한다. 칸 크기 = 폭 × (폭 × 1.5),
    /// 카드 겉모습은 기준 크기 190×285를 scale로 줄이거나 늘린다 → 글자·테두리도 같은 비율.
    /// 호버 중이었다면 먼저 푼다.
    /// </summary>
    public void SetCardWidth(float width)
    {
        ClearHover();
        RectTransform rect = transform as RectTransform;
        if (rect != null)
        {
            Vector2 size = new Vector2(width, CardFaceUI.CardHeightFor(width));
            if (rect.sizeDelta != size)
            {
                rect.sizeDelta = size;
            }
        }
        visibleWidth = width;
        PlaceFace(width, 1f, Vector2.zero);
    }

    /// <summary>
    /// 손패 안에서 이 칸의 자리를 정한다 (손패 영역 왼쪽 아래가 0, 카드 아래 끝 = 영역 아래 끝).
    /// left = 카드 왼쪽 끝 x, newVisibleWidth = 옆 카드에 가려지지 않고 보이는 폭
    /// </summary>
    public void SetHandPosition(float left, float width, float newVisibleWidth)
    {
        SetCardWidth(width);   // 호버 해제 + 크기
        visibleWidth = newVisibleWidth;

        RectTransform rect = (RectTransform)transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0f);   // 아래 가운데
        rect.anchoredPosition = new Vector2(left + width / 2f, 0f);

        if (keyText != null)
        {
            // 숫자키 표식은 "보이는 폭"의 가운데. 가려지지 않는 카드는 카드 가운데가 된다.
            RectTransform keyRect = keyText.rectTransform;
            keyRect.anchoredPosition = new Vector2((visibleWidth - width) / 2f, keyRect.anchoredPosition.y);
        }
    }

    /// <summary>손패가 없는 칸은 숨긴다. (꺼진 오브젝트는 클릭을 받지 않는다)</summary>
    public void Hide()
    {
        ClearHover();   // 꺼진 오브젝트에는 OnPointerExit가 오지 않으므로 끄기 전에 푼다
        shownCard = null;
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    // ---------------------------------------------------------------
    // 호버 확대
    // ---------------------------------------------------------------

    /// <summary>
    /// 호버 확대의 한계를 정한다. minX~maxX = 확대 그림이 넘지 않을 좌우 끝,
    /// guardLine = 가리면 안 되는 정보의 아래 끝, margin = 그 아래로 띄울 여백, maxScale = 최대 배율
    /// </summary>
    public void SetHoverLimits(float minX, float maxX, float guardLine, float margin, float maxScale)
    {
        if (hoverMinX == minX && hoverMaxX == maxX && hoverGuardLine == guardLine
            && hoverMargin == margin && hoverMaxScale == maxScale)
        {
            return;
        }
        hoverMinX = minX;
        hoverMaxX = maxX;
        hoverGuardLine = guardLine;
        hoverMargin = margin;
        hoverMaxScale = maxScale;
        if (IsHovered)
        {
            ApplyHover();   // 확대 중에 한계가 바뀌면 바로 맞춘다
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        BeginHover();
    }

    /// <summary>
    /// 카드를 쓴 뒤에는 호버를 풀지만, 마우스가 같은 칸 위에 그대로 있으면 Enter가 다시 오지 않는다.
    /// 그래서 칸 위에서 마우스를 움직이면 다시 확대한다.
    /// </summary>
    public void OnPointerMove(PointerEventData eventData)
    {
        BeginHover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ClearHover();
    }

    private void BeginHover()
    {
        if (IsHovered)
        {
            return;
        }
        IsHovered = true;
        transform.SetAsLastSibling();   // 맨 나중에 그려진다 = 다른 손패 카드보다 앞
        ApplyHover();
    }

    /// <summary>확대를 풀고 그림 크기·위치, 감지 영역, 그리는 순서를 원래대로 돌린다.</summary>
    public void ClearHover()
    {
        if (!IsHovered)
        {
            return;
        }
        IsHovered = false;
        PlaceFace(((RectTransform)transform).sizeDelta.x, 1f, Vector2.zero);
        if (hitArea != null)
        {
            hitArea.raycastPadding = Vector4.zero;
        }
        transform.SetSiblingIndex(slotIndex);   // 칸 번호 순서 = 그리는 순서
    }

    private void ApplyHover()
    {
        RectTransform rect = (RectTransform)transform;
        float width = rect.sizeDelta.x;
        float height = rect.sizeDelta.y;
        float centerX = rect.anchoredPosition.x;

        float scale = HandLayout.CalcHoverScale(rect.anchoredPosition.y, height, hoverGuardLine, hoverMargin, hoverMaxScale);
        float faceCenterX = HandLayout.ClampHoverCenterX(centerX, width * scale, hoverMinX, hoverMaxX);
        float grow = height * (scale - 1f);   // 위로 늘어나는 높이

        // 그림은 칸 가운데가 기준이므로, 늘어난 높이의 절반만큼 올리면 아래 끝이 제자리에 있다
        PlaceFace(width, scale, new Vector2(faceCenterX - centerX, grow / 2f));

        if (hitArea != null)
        {
            // raycastPadding = (왼쪽, 아래, 오른쪽, 위). 양수 = 감지 영역을 줄임, 음수 = 늘림
            // 오른쪽은 보이는 띠까지만 남기고, 위쪽은 확대 그림 위 끝까지 늘린다
            hitArea.raycastPadding = new Vector4(0f, 0f, width - visibleWidth, -grow);
        }
    }

    // 카드 그림과 불투명 판을 같은 크기·위치로 맞춘다. offset = 칸 가운데에서 떨어진 거리
    private void PlaceFace(float width, float hoverScale, Vector2 offset)
    {
        Vector3 scale = Vector3.one * (width / CardFaceUI.BaseWidth * hoverScale);
        if (face != null)
        {
            face.transform.localScale = scale;
            ((RectTransform)face.transform).anchoredPosition = offset;
        }
        if (dimBacking != null)
        {
            dimBacking.rectTransform.localScale = scale;
            dimBacking.rectTransform.anchoredPosition = offset;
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
