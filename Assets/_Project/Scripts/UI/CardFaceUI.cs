using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 카드 한 장의 "겉모습"만 담당한다 (Phase 10-C). 손패 칸(CardSlotUI)과 보상 칸(RewardCardSlotUI)이 같이 쓴다.
/// - 클릭·카드 사용·효과 계산은 하지 않는다. 클릭은 바깥 칸 스크립트가 받는다. (여기 그래픽은 모두 raycastTarget = false)
/// - 기준 크기 190×285 (2:3, 설계 좌표 380×570의 절반)로 자식들을 만든다.
///   실제 크기는 부모 칸이 localScale(= 칸 폭 / 190)로 맞춘다 → 글자·아이콘·테두리가 같은 비율로 커지고 작아진다.
/// - 레이어 순서 (Docs/13 4장): 그림 → 프레임(그림 창이 투명) → 이름 띠 → 글자 → 종류 줄 → 공식 띠 → 설명 상자 → 강화 테두리
/// - 좌표는 왼쪽 위가 (0, 0), 아래로 갈수록 y가 커지는 "설계 좌표"로 적고, Place()가 Unity 좌표로 바꾼다.
/// </summary>
public class CardFaceUI : MonoBehaviour
{
    // 기준 크기 (이 크기로 자식을 만들고, 실제 크기는 scale로 맞춘다)
    public const float BaseWidth = 190f;
    public const float BaseHeight = 285f;
    public const float HeightPerWidth = 1.5f;   // 2:3 비율 → 높이 = 폭 × 1.5

    [Header("테마 — 비어 있으면 기본값 테마")]
    public UITheme theme;

    [Header("자식 (Build가 자동으로 만들고 채운다)")]
    public Image artBackground;      // 그림 창 바탕 (그림이 없을 때 마법진이 보이도록 어두운 색)
    public Image artworkImage;       // 카드 그림 (CardData.artwork, 그림 창 영역)
    public GameObject fallbackRoot;  // 그림이 없을 때: 마법진 + 종류 아이콘
    public Image fallbackCircle;
    public Image fallbackIcon;
    public Image frameImage;         // 등급별 프레임 (비용 구슬·구분선·등급 보석 포함)
    public Image bannerImage;        // 이름 띠 (흰 그림 × 종류별 띠 색)
    public TMP_Text nameText;
    public TMP_Text costText;
    public Image typeIcon;
    public TMP_Text typeText;        // "증폭 · 자신"
    public TMP_Text rarityText;      // "일반" / "희귀" / "전설"
    public GameObject formulaBand;   // 수학 공식 띠 (공식이 없는 카드는 끈다)
    public Image formulaLineTop;
    public Image formulaLineBottom;
    public TMP_Text formulaText;
    public Image descBox;            // 설명 상자 (공식이 없으면 공식 띠 자리까지 커진다)
    public TMP_Text descriptionText;
    public GameObject upgradeBorder; // 강화 카드의 안쪽 금색 테두리

    // ---------------------------------------------------------------
    // 설계 좌표 (190×285 기준, 왼쪽 위 원점) — 프레임 그림과 맞춘 값 (화면에서 어긋나면 여기만 고친다)
    // ---------------------------------------------------------------
    private static readonly Rect ArtWindow = Rect.MinMaxRect(13f, 46f, 177f, 156f);       // 그림 창 164×110
    private static readonly Rect BannerArea = Rect.MinMaxRect(46f, 13f, 181f, 38f);       // 이름 띠
    private static readonly Rect NameArea = Rect.MinMaxRect(50f, 13f, 177f, 38f);         // 이름 글자
    private static readonly Rect CostArea = Rect.MinMaxRect(10.5f, 10.5f, 41.5f, 41.5f);  // 비용 구슬 (중심 26,26 반지름 15.5)
    private static readonly Rect TypeIconArea = Rect.MinMaxRect(14f, 159f, 29f, 176f);    // 종류 아이콘
    private static readonly Rect TypeTextArea = Rect.MinMaxRect(32f, 159f, 140f, 176f);   // "증폭 · 자신"
    private static readonly Rect RarityArea = Rect.MinMaxRect(140f, 159f, 177f, 176f);    // 등급 글자 (오른쪽 끝 177)
    private static readonly Rect FormulaArea = Rect.MinMaxRect(13f, 183f, 177f, 222f);    // 공식 띠
    private const float DescLeft = 13f, DescRight = 177f, DescBottom = 266f;
    private const float DescTopWithFormula = 226f;     // 공식이 있을 때 설명 상자 윗변
    private const float DescTopWithoutFormula = 186f;  // 공식이 없을 때 (공식 띠 자리까지 커진다)
    private static readonly Rect BorderArea = Rect.MinMaxRect(8.5f, 8.5f, 181.5f, 276.5f); // 강화 테두리
    private const float BorderThickness = 1.5f;
    private const float FormulaLineThin = 1f;          // 공식 띠 금색 선 두께 (보통)
    private const float FormulaLineThick = 2f;         // 강화 카드는 선을 굵게 (Docs/13 ⑧)
    private const float FallbackAlpha = 0.35f;         // 대체 마법진 투명도

    // 지금 보여 주는 카드 (같은 카드·같은 강화 상태면 모양을 다시 칠하지 않는다)
    private CardData shownData;
    private bool shownUpgraded;
    private bool hasShown;
    // 보상용 표시 인스턴스 (CardData → CardInstance. 덱에는 넣지 않는다)
    private CardData dataCardSource;
    private CardInstance dataCard;

    // ---------------------------------------------------------------
    // 손패 크기 계산 (순수 함수: 화면을 모른다)
    // ---------------------------------------------------------------

    /// <summary>
    /// 손패 카드 한 장의 폭. count장이 areaWidth 안에 겹치지 않게 들어가는 가장 큰 폭.
    /// = min(최대 폭, (영역 폭 − 간격×(장수−1)) ÷ 장수, 최대 높이 ÷ 1.5). 0보다 작아지지 않는다.
    /// </summary>
    public static float CalcHandCardWidth(int count, float areaWidth, float spacing, float maxWidth, float maxHeight)
    {
        float width = Mathf.Min(maxWidth, maxHeight / HeightPerWidth);
        if (count > 0)
        {
            float fit = (areaWidth - spacing * (count - 1)) / count;
            width = Mathf.Min(width, fit);
        }
        return Mathf.Max(0f, width);
    }

    /// <summary>폭에 맞는 카드 높이 (2:3)</summary>
    public static float CardHeightFor(float width)
    {
        return width * HeightPerWidth;
    }

    // ---------------------------------------------------------------
    // 만들기
    // ---------------------------------------------------------------

    /// <summary>
    /// 카드 겉모습 자식 오브젝트를 만든다. 이미 있으면 지우고 다시 만든다.
    /// 씬 메뉴(에디터)와 테스트가 같이 쓴다. theme이 null이면 기본값 테마의 색을 쓴다.
    /// </summary>
    public void Build(UITheme newTheme)
    {
        theme = newTheme;
        UITheme t = UITheme.Resolve(theme);

        RectTransform root = transform as RectTransform;
        if (root == null)
        {
            root = gameObject.AddComponent<RectTransform>();
        }
        root.sizeDelta = new Vector2(BaseWidth, BaseHeight);

        // 예전 자식 지우기 (부모에서 먼저 떼어 내서, Destroy가 다음 프레임에 지워도 겹치지 않게)
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            child.transform.SetParent(null, false);
            if (Application.isPlaying)
            {
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }
        hasShown = false;

        TMP_FontAsset bold = t.boldFont;
        TMP_FontAsset body = t.bodyFont;

        // ① 그림 창: 바탕 → 그림 → 대체 표시
        artBackground = CreateImage(transform, "ArtBackground", ArtWindow, t.surface);
        artworkImage = CreateImage(transform, "Artwork", ArtWindow, Color.white);
        artworkImage.gameObject.SetActive(false);

        RectTransform fallback = CreateRect(transform, "Fallback", ArtWindow);
        fallbackRoot = fallback.gameObject;
        fallbackCircle = CreateCenteredImage(fallback, "MagicCircle", 104f, 104f);
        fallbackIcon = CreateCenteredImage(fallback, "TypeIcon", 40f, 40f);

        // ② 프레임 (카드 전체)
        frameImage = CreateImage(transform, "Frame", Rect.MinMaxRect(0f, 0f, BaseWidth, BaseHeight), Color.white);

        // ③ 이름 띠 + 이름
        bannerImage = CreateImage(transform, "NameBanner", BannerArea, Color.white);
        nameText = CreateText(transform, "NameText", NameArea, bold, 15f, 8f, TextAlignmentOptions.Center, t.text, false);

        // ④ 비용 (구슬 그림은 프레임에 포함, 숫자는 잉크색)
        costText = CreateText(transform, "CostText", CostArea, bold, 18f, 10f, TextAlignmentOptions.Center, t.background, false);

        // ⑤ 종류 줄: 아이콘 + "증폭 · 자신" + 오른쪽 등급 글자
        typeIcon = CreateImage(transform, "TypeIcon", TypeIconArea, Color.white);
        typeIcon.preserveAspect = true;
        typeText = CreateText(transform, "TypeText", TypeTextArea, body, 9f, 6f, TextAlignmentOptions.Left, t.textSecondary, false);
        rarityText = CreateText(transform, "RarityText", RarityArea, body, 9f, 6f, TextAlignmentOptions.Right, t.textSecondary, false);

        // ⑥ 공식 띠: 잉크 바탕 + 위·아래 금색 선 + 금색 공식
        Image band = CreateImage(transform, "FormulaBand", FormulaArea, t.background);
        formulaBand = band.gameObject;
        formulaLineTop = CreateEdgeLine(band.transform, "LineTop", true, FormulaLineThin, t.arcaneGold);
        formulaLineBottom = CreateEdgeLine(band.transform, "LineBottom", false, FormulaLineThin, t.arcaneGold);
        formulaText = CreateStretchText(band.transform, "FormulaText", 4f, 3f, bold, 20f, 10f, TextAlignmentOptions.Center, t.arcaneGold, false);

        // ⑦ 설명 상자
        descBox = CreateImage(transform, "DescBox", Rect.MinMaxRect(DescLeft, DescTopWithFormula, DescRight, DescBottom), t.panel);
        descriptionText = CreateStretchText(descBox.transform, "DescriptionText", 4f, 2f, body, 11f, 6f, TextAlignmentOptions.Center, t.text, true);

        // ⑧ 강화 테두리: 금색 얇은 선 4개 (이미지 에셋 없이)
        RectTransform border = CreateRect(transform, "UpgradeBorder", BorderArea);
        upgradeBorder = border.gameObject;
        CreateEdgeLine(border, "Top", true, BorderThickness, t.arcaneGold);
        CreateEdgeLine(border, "Bottom", false, BorderThickness, t.arcaneGold);
        CreateSideLine(border, "Left", true, BorderThickness, t.arcaneGold);
        CreateSideLine(border, "Right", false, BorderThickness, t.arcaneGold);
        upgradeBorder.SetActive(false);
    }

    // ---------------------------------------------------------------
    // 보여 주기 (입구 2개 → Apply 1개)
    // ---------------------------------------------------------------

    /// <summary>손패용: 카드 한 장. 설명에는 user(플레이어)의 버프 보정이 들어간다 (null이면 기본 수치)</summary>
    public void ShowInstance(CardInstance card, Combatant user)
    {
        if (card == null || card.data == null)
        {
            return;
        }
        Apply(card, CardDescription.Get(card, user));   // 설명은 로직(CardDescription)이 만든다
    }

    /// <summary>보상용: 카드 데이터. 표시용 인스턴스(강화 아님)를 만들어 기본 수치 설명을 쓴다</summary>
    public void ShowData(CardData data)
    {
        if (data == null)
        {
            return;
        }
        if (dataCardSource != data || dataCard == null)
        {
            dataCardSource = data;
            dataCard = new CardInstance(data);   // 표시 전용 (덱에 넣지 않는다)
        }
        Apply(dataCard, CardDescription.Get(dataCard));
    }

    /// <summary>두 입구가 모이는 곳. 모양은 카드나 강화 상태가 바뀔 때만 다시 칠하고, 설명 글자는 바뀌었을 때만 넣는다</summary>
    private void Apply(CardInstance card, string description)
    {
        bool upgraded = card.isUpgraded;
        if (!hasShown || shownData != card.data || shownUpgraded != upgraded)
        {
            hasShown = true;
            shownData = card.data;
            shownUpgraded = upgraded;
            ApplyLook(card, UITheme.Resolve(theme));
        }
        BattleUI.SetText(descriptionText, description);
    }

    /// <summary>카드 종류·등급·그림·공식·강화 여부에 따라 모양을 칠한다</summary>
    private void ApplyLook(CardInstance card, UITheme t)
    {
        CardData data = card.data;
        CardType type = card.Type;
        bool upgraded = card.isUpgraded;

        // 프레임 = 등급
        SetSprite(frameImage, t.GetFrame(data.rarity));

        // 이름 띠 = 종류색. 강화 카드는 이름 끝 "+"만 금색으로 (이름 문자열은 CardInstance.Name 그대로)
        if (bannerImage != null)
        {
            bannerImage.sprite = t.nameBanner;
            bannerImage.color = t.GetBannerColor(type);
        }
        string name = card.Name;
        if (upgraded && name.EndsWith("+"))
        {
            name = name.Substring(0, name.Length - 1) + "<color=#" + ColorUtility.ToHtmlStringRGB(t.arcaneGold) + ">+</color>";
        }
        BattleUI.SetText(nameText, name);

        BattleUI.SetText(costText, card.Cost.ToString());

        // 종류 줄
        if (typeIcon != null)
        {
            SetSprite(typeIcon, t.GetTypeIcon(type));
            typeIcon.color = t.GetTypeColor(type);
        }
        BattleUI.SetText(typeText, t.GetTypeDisplayName(type) + " · " + CardDescription.GetTargetText(card.TargetType));
        BattleUI.SetText(rarityText, RewardCardSlotUI.GetRarityText(data.rarity));
        if (rarityText != null)
        {
            rarityText.color = t.GetRarityColor(data.rarity);
        }

        // 공식 띠 (공식이 없으면 끄고 설명 상자를 위로 늘린다)
        string formula = card.FormulaText;
        bool hasFormula = !string.IsNullOrEmpty(formula);
        if (formulaBand != null && formulaBand.activeSelf != hasFormula)
        {
            formulaBand.SetActive(hasFormula);
        }
        if (hasFormula)
        {
            BattleUI.SetText(formulaText, formula);
        }
        float lineThickness = upgraded ? FormulaLineThick : FormulaLineThin;
        SetLineThickness(formulaLineTop, lineThickness);
        SetLineThickness(formulaLineBottom, lineThickness);
        if (descBox != null)
        {
            float top = hasFormula ? DescTopWithFormula : DescTopWithoutFormula;
            Place(descBox.rectTransform, Rect.MinMaxRect(DescLeft, top, DescRight, DescBottom));
        }

        // 그림 (없으면 마법진 + 종류 아이콘: 공식 카드는 금색 마법진, 아니면 종류색)
        Sprite art = data.artwork;
        if (artworkImage != null)
        {
            artworkImage.sprite = art;
            artworkImage.gameObject.SetActive(art != null);
        }
        if (fallbackRoot != null)
        {
            fallbackRoot.SetActive(art == null);
        }
        if (fallbackCircle != null)
        {
            SetSprite(fallbackCircle, t.magicCircle);
            fallbackCircle.color = UITheme.WithAlpha(hasFormula ? t.arcaneGold : t.GetTypeColor(type), FallbackAlpha);
        }
        if (fallbackIcon != null)
        {
            SetSprite(fallbackIcon, t.GetTypeIcon(type));
            fallbackIcon.color = t.GetTypeColor(type);
        }

        // 강화 테두리
        if (upgradeBorder != null && upgradeBorder.activeSelf != upgraded)
        {
            upgradeBorder.SetActive(upgraded);
        }
    }

    // ---------------------------------------------------------------
    // 도우미
    // ---------------------------------------------------------------

    /// <summary>그림을 넣는다. 그림이 없으면 하얀 사각형이 보이지 않도록 Image를 끈다</summary>
    private static void SetSprite(Image image, Sprite sprite)
    {
        if (image == null)
        {
            return;
        }
        image.sprite = sprite;
        image.enabled = sprite != null;
    }

    /// <summary>설계 좌표(왼쪽 위 원점, 아래로 +y) 사각형을 부모 왼쪽 위 기준 Unity 좌표로 놓는다</summary>
    private static void Place(RectTransform rect, Rect area)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(area.xMin, -area.yMin);
        rect.sizeDelta = new Vector2(area.width, area.height);
    }

    private static RectTransform CreateRect(Transform parent, string name, Rect area)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, area);
        return rect;
    }

    private static Image CreateImage(Transform parent, string name, Rect area, Color color)
    {
        RectTransform rect = CreateRect(parent, name, area);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;   // 클릭은 바깥 칸이 받는다
        return image;
    }

    /// <summary>부모 가운데에 놓는 고정 크기 그림 (대체 마법진·아이콘)</summary>
    private static Image CreateCenteredImage(Transform parent, string name, float width, float height)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(width, height);
        Image image = obj.AddComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>부모의 위(top = true) 또는 아래 가장자리에 붙는 가로선</summary>
    private static Image CreateEdgeLine(Transform parent, string name, bool top, float thickness, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        float y = top ? 1f : 0f;
        rect.anchorMin = new Vector2(0f, y);
        rect.anchorMax = new Vector2(1f, y);
        rect.pivot = new Vector2(0.5f, y);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, thickness);
        Image image = obj.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>부모의 왼쪽(left = true) 또는 오른쪽 가장자리에 붙는 세로선</summary>
    private static Image CreateSideLine(Transform parent, string name, bool left, float thickness, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        float x = left ? 0f : 1f;
        rect.anchorMin = new Vector2(x, 0f);
        rect.anchorMax = new Vector2(x, 1f);
        rect.pivot = new Vector2(x, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(thickness, 0f);
        Image image = obj.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void SetLineThickness(Image line, float thickness)
    {
        if (line == null)
        {
            return;
        }
        RectTransform rect = line.rectTransform;
        if (rect.sizeDelta.y != thickness)
        {
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, thickness);
        }
    }

    /// <summary>설계 좌표 칸에 놓는 글자 (긴 글자는 자동으로 작아진다: maxSize ~ minSize)</summary>
    private static TextMeshProUGUI CreateText(Transform parent, string name, Rect area, TMP_FontAsset font,
        float maxSize, float minSize, TextAlignmentOptions alignment, Color color, bool wrap)
    {
        RectTransform rect = CreateRect(parent, name, area);
        return SetupText(rect.gameObject, font, maxSize, minSize, alignment, color, wrap);
    }

    /// <summary>부모를 가득 채우는 글자 (가장자리 여백 포함)</summary>
    private static TextMeshProUGUI CreateStretchText(Transform parent, string name, float paddingX, float paddingY, TMP_FontAsset font,
        float maxSize, float minSize, TextAlignmentOptions alignment, Color color, bool wrap)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(paddingX, paddingY);
        rect.offsetMax = new Vector2(-paddingX, -paddingY);
        return SetupText(obj, font, maxSize, minSize, alignment, color, wrap);
    }

    private static TextMeshProUGUI SetupText(GameObject obj, TMP_FontAsset font, float maxSize, float minSize,
        TextAlignmentOptions alignment, Color color, bool wrap)
    {
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            tmp.font = font;   // 없으면 TMP 기본 폰트
        }
        tmp.text = "";
        tmp.enableAutoSizing = true;   // 긴 이름·설명은 최소 크기까지 줄어든다
        tmp.fontSizeMax = maxSize;
        tmp.fontSizeMin = minSize;
        tmp.fontSize = maxSize;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.richText = true;
        tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        tmp.margin = Vector4.zero;
        tmp.raycastTarget = false;
        return tmp;
    }
}
