using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 적 칸 하나를 표시하고, 클릭을 받는다 (Phase 5-A 표시 / 5-B 클릭 / 10-D 그림 중심 외형).
/// BattleUI가 매 프레임 Show() 또는 ShowEmpty()를 호출한다.
/// 칸 번호는 CombatManager의 Enemies 리스트 칸 번호로 고정이다. 적이 죽어도 칸은 그대로 남고 내용만 비운다.
/// 클릭하면 CombatManager.InputSelectEnemy(칸 번호)를 부른다. 쓰러진 적이면 로직(SelectEnemy)이 거절한다.
///
/// Phase 10-D: 겉모습(자식 오브젝트)은 Build(테마)가 만든다. 씬 메뉴와 자동 테스트가 같은 함수를 쓴다.
///  위 → 아래: 행동 예고(아이콘 + 최종 수치) / 적 그림 / HP 막대 "28 / 40" / "1번" + 이름 / 방어도 / 상태 효과 / 예고 보조 글자
///  선택된 대상은 금색 테두리로 표시한다. (바탕은 항상 어두운 panel 색 → 글자가 잘 읽힌다)
///  겉모습 그래픽은 클릭을 받지 않고(raycastTarget = false), 칸 루트 Image 하나만 클릭을 받는다.
///  화면에 쓰는 값은 모두 로직이 이미 공개한 값(NextAction, GetFinalValue, nextActionPreview, combatant)만 읽는다.
/// </summary>
public class EnemySlotUI : MonoBehaviour, IPointerClickHandler
{
    [Header("연결 (메뉴가 자동으로 채운다)")]
    public CombatManager combat;    // 클릭 시 호출할 전투 관리자
    public int slotIndex = 0;       // 이 칸의 번호 = Enemies 리스트 칸 번호 (0부터)

    [Header("겉모습 참조 (Build가 자동으로 채운다)")]
    public GameObject content;      // 겉모습 전체를 담은 오브젝트. 적이 없으면 꺼서 칸을 비운다
    public Image background;        // 칸 루트 바탕 (클릭을 받는 유일한 그래픽)
    public TMP_Text numberText;     // "1번" (이름보다 작게. 숫자키 대상 선택 안내)
    public TMP_Text titleText;      // "슬라임" (이름만)
    public TMP_Text hpText;         // HP 막대 위 "28 / 40"
    public RectTransform hpBarFill; // HP 막대 채움 (anchorMax.x = 현재 HP / 최대 HP)
    public TMP_Text blockText;      // 방어도 숫자 "5" (0이면 숨김)
    public Image blockIcon;         // 방어도 방패 아이콘 (0이면 숨김)
    public TMP_Text effectsText;    // 상태 효과 목록
    public TMP_Text intentText;     // 보조 글자 "다음 행동: 공격 7"
    public Image intentIcon;        // 행동 예고 아이콘 (행동 종류별)
    public TMP_Text intentValueText;// 행동 예고 최종 수치 (굵은 글자)
    public Image portraitImage;     // 적 그림 (EnemyData.portrait)
    public GameObject portraitFallback; // 그림이 없을 때 대신 보이는 마법진
    public GameObject selectBorder; // 선택된 대상 금색 테두리 (선 4개)

    [Header("테마 (Phase 10-B) — 색은 테마에서 읽는다. 비어 있으면 기본값 테마")]
    public UITheme theme;
    [Range(0f, 1f)] public float backgroundAlpha = 0.95f;   // 칸 바탕 = 테마 panel 색 + 이 투명도 (선택 여부와 관계없이 같음)
    [Range(0f, 1f)] public float emptyAlpha = 0.35f;        // 비어 있는 칸(죽은 적) = 테마 background 색 + 이 투명도

    [Header("겉모습 수치 (Phase 10-D) — 바꾼 뒤 씬 메뉴를 다시 실행하면 적용된다")]
    [Range(0f, 1f)] public float fallbackAlpha = 0.35f;     // 그림이 없을 때 마법진 투명도
    [Min(1f)] public float borderThickness = 4f;            // 선택 테두리 두께

    // 칸 기준 크기와 각 부분 위치 (y는 칸 위쪽에서부터 거리). 가로는 가운데 기준이라 칸 폭이 줄어도 가운데에 남는다.
    public const float BaseWidth = 300f;
    public const float BaseHeight = 420f;
    private const float IntentTop = 8f, IntentHeight = 48f, IntentIconSize = 48f;
    private const float PortraitTop = 62f, PortraitSize = 180f;
    private const float HpTop = 248f, HpHeight = 28f, HpPadding = 24f;
    private const float NameTop = 282f, NameHeight = 34f;
    private const float BlockTop = 320f, BlockHeight = 28f, BlockIconSize = 28f;
    // Phase 10-E: 상태 효과 칸 40 → 46 (효과 3개가 14pt 2줄로 들어가게), 예고 보조 글자는 그만큼 아래로 (396~418)
    private const float EffectsTop = 350f, EffectsHeight = 46f;
    private const float PreviewTop = 396f, PreviewHeight = 22f;
    private const float SidePadding = 12f;

    // 글자 크기 (이름 > 숫자. Q8)
    private const float IntentValueSize = 36f;
    private const float HpTextSize = 20f;
    private const float NumberSize = 20f;
    private const float TitleSize = 28f;
    private const float BlockTextSize = 24f;

    /// <summary>
    /// 적 칸 상태 효과 한 덩어리 글 (Phase 10-E). 효과가 없으면 "".
    /// BattleUI.EffectsToText(한 줄에 하나)의 줄바꿈을 " · "로 바꾸기만 한다 (표시 전용).
    /// </summary>
    public static string EffectsLine(List<StatusEffect> effects)
    {
        if (effects == null || effects.Count == 0)
        {
            return "";
        }
        return BattleUI.EffectsToText(effects).Replace("\n", " · ");
    }

    /// <summary>HP 막대 비율 = 현재 / 최대, 0~1로 자른다. 최대가 0 이하면 0 (0으로 나누지 않음)</summary>
    public static float CalcHpRatio(int current, int max)
    {
        if (max <= 0)
        {
            return 0f;
        }
        return Mathf.Clamp01((float)current / max);
    }

    /// <summary>
    /// 겉모습(자식 오브젝트)을 새로 만든다. 예전 자식은 지운다. 씬 메뉴와 테스트가 부른다.
    /// newTheme이 null이면 기본값 테마로 만든다 (예외 없음).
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
        root.sizeDelta = new Vector2(BaseWidth, BaseHeight);   // 레이아웃 그룹 안에서는 LayoutElement 값이 우선한다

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

        // 칸 루트 바탕 = 클릭을 받는 유일한 그래픽
        background = GetComponent<Image>();
        if (background == null)
        {
            background = gameObject.AddComponent<Image>();
        }
        background.color = UITheme.WithAlpha(t.panel, backgroundAlpha);
        background.raycastTarget = true;

        // 겉모습 전체를 담는 content (적이 죽으면 이것만 끈다)
        RectTransform contentRect = CreateRect(transform, "Content");
        contentRect.anchorMin = Vector2.zero;
        contentRect.anchorMax = Vector2.one;
        contentRect.offsetMin = Vector2.zero;
        contentRect.offsetMax = Vector2.zero;
        content = contentRect.gameObject;

        TMP_FontAsset bold = t.boldFont;
        TMP_FontAsset body = t.bodyFont;

        // ① 행동 예고: 아이콘 + 최종 수치 (가로로 붙여서 가운데 정렬)
        RectTransform intentRow = CreateRow(contentRect, "IntentRow", IntentTop, IntentHeight, 6f);
        intentIcon = CreateImage(intentRow, "IntentIcon", Color.white);
        intentIcon.preserveAspect = true;
        SetPreferredSize(intentIcon.gameObject, IntentIconSize, IntentIconSize);
        intentValueText = CreateText(intentRow, "IntentValue", bold, IntentValueSize, TextAlignmentOptions.Left, t.text);

        // ② 적 그림 (또는 마법진)
        RectTransform fallbackRect = CreateTopCentered(contentRect, "PortraitFallback", PortraitSize, PortraitSize, PortraitTop);
        Image fallbackImage = fallbackRect.gameObject.AddComponent<Image>();
        fallbackImage.sprite = t.magicCircle;
        fallbackImage.preserveAspect = true;
        fallbackImage.color = UITheme.WithAlpha(Color.white, fallbackAlpha);
        fallbackImage.enabled = t.magicCircle != null;   // 마법진 그림도 없으면 빈 자리로 둔다
        fallbackImage.raycastTarget = false;
        portraitFallback = fallbackRect.gameObject;

        RectTransform portraitRect = CreateTopCentered(contentRect, "Portrait", PortraitSize, PortraitSize, PortraitTop);
        portraitImage = portraitRect.gameObject.AddComponent<Image>();
        portraitImage.preserveAspect = true;   // 그림 비율 유지 (찌그러지지 않게)
        portraitImage.color = Color.white;
        portraitImage.raycastTarget = false;
        portraitImage.gameObject.SetActive(false);

        // ③ HP 막대: 어두운 바탕 + hp색 채움 + "28 / 40"
        RectTransform hpBar = CreateTopStretch(contentRect, "HpBar", HpPadding, HpTop, HpHeight);
        Image hpBack = hpBar.gameObject.AddComponent<Image>();
        hpBack.color = UITheme.WithAlpha(t.background, 1f);
        hpBack.raycastTarget = false;

        RectTransform fillRect = CreateRect(hpBar, "HpFill");
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fillImage = fillRect.gameObject.AddComponent<Image>();
        fillImage.color = t.hp;
        fillImage.raycastTarget = false;
        hpBarFill = fillRect;

        hpText = CreateText(hpBar, "HpText", bold, HpTextSize, TextAlignmentOptions.Center, t.text);
        Stretch(hpText.rectTransform);

        // ④ 이름 줄: "1번"(작게) + "슬라임"(굵게)
        RectTransform nameRow = CreateRow(contentRect, "NameRow", NameTop, NameHeight, 8f);
        nameRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.LowerCenter;   // 크기가 다른 두 글자의 아래 선을 맞춘다
        numberText = CreateText(nameRow, "NumberText", body, NumberSize, TextAlignmentOptions.Bottom, t.textSecondary);
        titleText = CreateText(nameRow, "TitleText", bold, TitleSize, TextAlignmentOptions.Bottom, t.text);

        // ⑤ 방어도: 방패 아이콘 + 숫자 (0이면 숨김)
        RectTransform blockRow = CreateRow(contentRect, "BlockRow", BlockTop, BlockHeight, 6f);
        blockIcon = CreateImage(blockRow, "BlockIcon", t.defense);
        blockIcon.sprite = t.typeIconDefend;
        blockIcon.color = (t.typeIconDefend != null) ? Color.white : t.defense;   // 그림이 없으면 방어도 색 네모
        blockIcon.preserveAspect = true;
        SetPreferredSize(blockIcon.gameObject, BlockIconSize, BlockIconSize);
        blockText = CreateText(blockRow, "BlockText", bold, BlockTextSize, TextAlignmentOptions.Left, t.defense);

        // ⑥ 상태 효과 (Phase 10-E: 머리글 없이 " · "로 이은 한 덩어리) / ⑦ 예고 보조 글자
        effectsText = CreateText(contentRect, "EffectsText", body, 18f, TextAlignmentOptions.Top, t.textSecondary);
        PlaceTopStretch(effectsText.rectTransform, SidePadding, EffectsTop, EffectsHeight);
        SetAutoSize(effectsText, 12f, 18f, true);
        effectsText.overflowMode = TextOverflowModes.Overflow;   // 말줄임(…) 금지: 줄바꿈 + 자동 축소, 그래도 넘치면 자르지 않고 그린다

        intentText = CreateText(contentRect, "IntentText", body, 18f, TextAlignmentOptions.Center, t.arcaneGold);
        PlaceTopStretch(intentText.rectTransform, SidePadding, PreviewTop, PreviewHeight);
        SetAutoSize(intentText, 12f, 18f, false);

        // ⑧ 선택 테두리 (금색 선 4개, 이미지 에셋 없이 색만). 처음에는 꺼 둔다
        RectTransform borderRect = CreateRect(contentRect, "SelectBorder");
        borderRect.anchorMin = Vector2.zero;
        borderRect.anchorMax = Vector2.one;
        borderRect.offsetMin = Vector2.zero;
        borderRect.offsetMax = Vector2.zero;
        CreateBorderLine(borderRect, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), t.arcaneGold);
        CreateBorderLine(borderRect, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), t.arcaneGold);
        CreateBorderLine(borderRect, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), t.arcaneGold);
        CreateBorderLine(borderRect, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), t.arcaneGold);
        selectBorder = borderRect.gameObject;
        selectBorder.SetActive(false);
    }

    /// <summary>살아 있는 적을 보여 준다. number = 화면에 보일 고정 번호(1부터), selected = 지금 대상인지</summary>
    public void Show(EnemyController enemy, int number, bool selected)
    {
        if (content != null && !content.activeSelf)
        {
            content.SetActive(true);
        }
        UITheme t = UITheme.Resolve(theme);
        if (background != null)
        {
            background.color = UITheme.WithAlpha(t.panel, backgroundAlpha);   // 선택돼도 바탕은 그대로 (테두리로 표시)
        }
        if (selectBorder != null && selectBorder.activeSelf != selected)
        {
            selectBorder.SetActive(selected);
        }

        Combatant c = enemy.combatant;
        string enemyName = (enemy.data != null) ? enemy.data.enemyName : enemy.gameObject.name;

        // 이름 줄: 숫자와 이름을 따로
        BattleUI.SetText(numberText, number + "번");
        BattleUI.SetText(titleText, enemyName);

        // HP 막대와 글자
        if (hpBarFill != null)
        {
            float ratio = CalcHpRatio(c.currentHp, c.maxHp);
            if (!Mathf.Approximately(hpBarFill.anchorMax.x, ratio))
            {
                hpBarFill.anchorMax = new Vector2(ratio, 1f);
            }
        }
        BattleUI.SetText(hpText, c.currentHp + " / " + c.maxHp);

        // 방어도: 0이면 아이콘·숫자 숨김
        bool hasBlock = c.block > 0;
        SetActive(blockIcon, hasBlock);
        SetActive(blockText, hasBlock);
        if (hasBlock)
        {
            BattleUI.SetText(blockText, c.block.ToString());
        }

        // 상태 효과: 없으면 숨김 (방어도 0일 때 숨기는 것과 같은 방식), 있으면 "공격력 증가 +2 (2턴) · ..."
        bool hasEffects = c.statusEffects != null && c.statusEffects.Count > 0;
        SetActive(effectsText, hasEffects);
        if (hasEffects)
        {
            BattleUI.SetText(effectsText, EffectsLine(c.statusEffects));
        }
        BattleUI.SetText(intentText, "다음 행동: " + enemy.nextActionPreview);   // 로직이 보정까지 반영해 만든 예고 문구

        ShowIntent(enemy, t);
        ShowPortrait(enemy);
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

    // ---------------------------------------------------------------
    // 표시 도우미
    // ---------------------------------------------------------------

    // 행동 예고 아이콘 + 최종 수치. 다음 행동이 없거나, 아군 대상이 없어 로직이 행동을 건너뛸 때는 숨긴다.
    private void ShowIntent(EnemyController enemy, UITheme t)
    {
        EnemyActionData action = enemy.NextAction;
        bool hasIntent = action != null && enemy.nextActionPreview != EnemyController.NoTargetPreview;

        Sprite icon = hasIntent ? t.GetIntentIcon(action.type) : null;
        if (intentIcon != null)
        {
            if (intentIcon.sprite != icon)
            {
                intentIcon.sprite = icon;
            }
            SetActive(intentIcon, icon != null);   // 테마에 아이콘이 없으면 아이콘만 숨긴다
        }

        SetActive(intentValueText, hasIntent);
        if (hasIntent)
        {
            BattleUI.SetText(intentValueText, enemy.GetFinalValue(action).ToString());   // 로직의 최종 수치 그대로
        }
    }

    // 적 그림. 없으면 마법진을 대신 보여 준다.
    private void ShowPortrait(EnemyController enemy)
    {
        Sprite portrait = (enemy.data != null) ? enemy.data.portrait : null;
        bool hasPortrait = portrait != null;
        if (portraitImage != null)
        {
            if (portraitImage.sprite != portrait)
            {
                portraitImage.sprite = portrait;
            }
            SetActive(portraitImage, hasPortrait);
        }
        if (portraitFallback != null && portraitFallback.activeSelf == hasPortrait)
        {
            portraitFallback.SetActive(!hasPortrait);
        }
    }

    private static void SetActive(Component target, bool active)
    {
        if (target != null && target.gameObject.activeSelf != active)
        {
            target.gameObject.SetActive(active);
        }
    }

    // ---------------------------------------------------------------
    // 만들기 도우미 (Build 안에서만 사용)
    // ---------------------------------------------------------------

    private static RectTransform CreateRect(Transform parent, string name)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 칸 위쪽에서 top만큼 내려온 곳에, 가로 가운데로 width × height
    private static RectTransform CreateTopCentered(Transform parent, string name, float width, float height, float top)
    {
        RectTransform rect = CreateRect(parent, name);
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -top);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    // 칸 위쪽에서 top만큼 내려온 곳에, 좌우 여백 padding을 둔 가로로 긴 영역
    private static RectTransform CreateTopStretch(Transform parent, string name, float padding, float top, float height)
    {
        RectTransform rect = CreateRect(parent, name);
        PlaceTopStretch(rect, padding, top, height);
        return rect;
    }

    private static void PlaceTopStretch(RectTransform rect, float padding, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(padding, -(top + height));
        rect.offsetMax = new Vector2(-padding, -top);
    }

    // 자식들을 가로로 붙여서 가운데 정렬하는 줄 (아이콘 + 글자, "1번" + 이름). 꺼진 자식은 자리를 차지하지 않는다
    private static RectTransform CreateRow(Transform parent, string name, float top, float height, float spacing)
    {
        RectTransform rect = CreateTopStretch(parent, name, SidePadding, top, height);
        HorizontalLayoutGroup layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return rect;
    }

    private static void SetPreferredSize(GameObject obj, float width, float height)
    {
        LayoutElement element = obj.AddComponent<LayoutElement>();
        element.preferredWidth = width;
        element.preferredHeight = height;
        element.minWidth = width;
        element.minHeight = height;
    }

    private static Image CreateImage(Transform parent, string name, Color color)
    {
        RectTransform rect = CreateRect(parent, name);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;   // 겉모습은 클릭을 받지 않는다 (칸 루트만 받음)
        return image;
    }

    // 고정 크기 글자 (줄 안에서는 글자 길이만큼 폭을 차지한다)
    private static TextMeshProUGUI CreateText(Transform parent, string name, TMP_FontAsset font, float size,
        TextAlignmentOptions alignment, Color color)
    {
        RectTransform rect = CreateRect(parent, name);
        TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            tmp.font = font;   // 없으면 TMP 기본 폰트
        }
        tmp.text = "";
        tmp.fontSize = size;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.richText = true;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.margin = Vector4.zero;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void SetAutoSize(TMP_Text tmp, float minSize, float maxSize, bool wrap)
    {
        tmp.enableAutoSizing = true;   // 긴 글자는 최소 크기까지 줄어든다
        tmp.fontSizeMin = minSize;
        tmp.fontSizeMax = maxSize;
        tmp.fontSize = maxSize;
        tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
    }

    // 테두리 선 하나: anchorMin~anchorMax 가장자리를 따라 borderThickness 두께
    private void CreateBorderLine(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        RectTransform rect = CreateRect(parent, name);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        bool horizontal = Mathf.Approximately(anchorMin.y, anchorMax.y);   // 위·아래 선
        rect.pivot = horizontal ? new Vector2(0.5f, anchorMin.y) : new Vector2(anchorMin.x, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = horizontal ? new Vector2(0f, borderThickness) : new Vector2(borderThickness, 0f);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }
}
