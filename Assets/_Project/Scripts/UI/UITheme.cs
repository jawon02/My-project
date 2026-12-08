using TMPro;
using UnityEngine;

/// <summary>
/// UI 색·폰트·그림을 한 곳에서 관리하는 테마 (Phase 10-B, Docs/15 4-1).
/// - 에셋: Assets/_Project/Data/UI/UITheme.asset (메뉴 Tools > Math Roguelike 의 씬 만들기 메뉴가 없으면 만든다)
/// - 색 기본값은 Docs/15 2-2 색상표의 hex 그대로다. 인스펙터에서 바꾸면 그 값이 쓰인다.
/// - 테마가 연결되지 않은 칸은 Resolve()가 기본값 테마(Fallback)를 돌려주므로 오류로 멈추지 않는다.
/// - 그림(스프라이트) 칸은 10-C·10-D에서 쓴다. 비어 있어도(null) 조회 함수는 예외 없이 null을 돌려준다.
/// - 로직(Scripts/Battle)은 이 테마를 모른다. UI 스크립트만 읽는다.
/// </summary>
public class UITheme : ScriptableObject
{
    [Header("기본 팔레트 (Docs/15 2-2)")]
    public Color background = new Color32(0x0E, 0x0B, 0x16, 0xFF);
    public Color surface = new Color32(0x1A, 0x14, 0x26, 0xFF);
    public Color panel = new Color32(0x24, 0x1B, 0x33, 0xFF);
    public Color border = new Color32(0x3A, 0x2E, 0x4F, 0xFF);
    public Color text = new Color32(0xE8, 0xE1, 0xD3, 0xFF);
    public Color textSecondary = new Color32(0xA8, 0x9F, 0x91, 0xFF);
    public Color textDim = new Color32(0x6B, 0x64, 0x76, 0xFF);
    public Color arcaneGold = new Color32(0xD4, 0xA8, 0x4B, 0xFF);
    public Color arcaneCyan = new Color32(0x5E, 0xC8, 0xD8, 0xFF);
    public Color hp = new Color32(0xB2, 0x3A, 0x48, 0xFF);
    public Color defense = new Color32(0x6C, 0x8E, 0xBF, 0xFF);
    public Color recovery = new Color32(0x5B, 0xAA, 0x7A, 0xFF);

    [Header("카드 종류 색")]
    public Color typeAttack = new Color32(0xA8, 0x32, 0x42, 0xFF);
    public Color typeDefend = new Color32(0x3E, 0x6E, 0x9E, 0xFF);
    public Color typeBuff = new Color32(0x7B, 0x4F, 0xB5, 0xFF);      // 화면 표시명: 증폭
    public Color typeSpecial = new Color32(0x2F, 0x8F, 0x7A, 0xFF);

    [Header("카드 이름 띠 색 (공격은 종류 색과 같다)")]
    public Color bannerAttack = new Color32(0xA8, 0x32, 0x42, 0xFF);
    public Color bannerDefend = new Color32(0x35, 0x5F, 0x8C, 0xFF);
    public Color bannerBuff = new Color32(0x6E, 0x45, 0xA4, 0xFF);
    public Color bannerSpecial = new Color32(0x23, 0x6F, 0x62, 0xFF);

    [Header("카드 등급 색")]
    public Color rarityCommon = new Color32(0x9A, 0x9A, 0xA6, 0xFF);
    public Color rarityRare = new Color32(0x4F, 0x8F, 0xE0, 0xFF);
    public Color rarityLegendary = new Color32(0xE0, 0xB0, 0x40, 0xFF);

    [Header("폰트 (Docs/15 2-3)")]
    public TMP_FontAsset bodyFont;    // Noto Sans KR Regular: 카드 설명, 일반 UI
    public TMP_FontAsset boldFont;    // Noto Sans KR Bold: 카드 이름, 숫자, 공식
    public TMP_FontAsset titleFont;   // Noto Serif KR Bold: 화면·패널 제목 (비어 있으면 boldFont로 대신)

    [Header("그림 (10-C·10-D에서 사용, 지금은 연결만)")]
    public Sprite frameCommon;
    public Sprite frameRare;
    public Sprite frameLegendary;
    public Sprite nameBanner;
    public Sprite typeIconAttack;
    public Sprite typeIconDefend;
    public Sprite typeIconBuff;
    public Sprite typeIconSpecial;
    public Sprite intentAttack;
    public Sprite intentDefend;
    public Sprite intentSelfBuff;
    public Sprite intentAllyBuff;
    public Sprite intentAllyHeal;
    public Sprite magicCircle;
    public Sprite battleBackground;

    // ---------------------------------------------------------------
    // 조회 함수 (범위 밖 값이 와도 예외 없이 기본값을 돌려준다)
    // ---------------------------------------------------------------

    /// <summary>카드 종류 → 종류 색</summary>
    public Color GetTypeColor(CardType type)
    {
        switch (type)
        {
            case CardType.Attack: return typeAttack;
            case CardType.Defend: return typeDefend;
            case CardType.Buff: return typeBuff;
            case CardType.Special: return typeSpecial;
        }
        return text;
    }

    /// <summary>카드 종류 → 이름 띠 색</summary>
    public Color GetBannerColor(CardType type)
    {
        switch (type)
        {
            case CardType.Attack: return bannerAttack;
            case CardType.Defend: return bannerDefend;
            case CardType.Buff: return bannerBuff;
            case CardType.Special: return bannerSpecial;
        }
        return text;
    }

    /// <summary>카드 등급 → 등급 색</summary>
    public Color GetRarityColor(CardRarity rarity)
    {
        switch (rarity)
        {
            case CardRarity.Common: return rarityCommon;
            case CardRarity.Rare: return rarityRare;
            case CardRarity.Legendary: return rarityLegendary;
        }
        return text;
    }

    /// <summary>카드 등급 → 카드 테두리 그림 (없으면 null)</summary>
    public Sprite GetFrame(CardRarity rarity)
    {
        switch (rarity)
        {
            case CardRarity.Common: return frameCommon;
            case CardRarity.Rare: return frameRare;
            case CardRarity.Legendary: return frameLegendary;
        }
        return null;
    }

    /// <summary>카드 종류 → 종류 아이콘 (없으면 null)</summary>
    public Sprite GetTypeIcon(CardType type)
    {
        switch (type)
        {
            case CardType.Attack: return typeIconAttack;
            case CardType.Defend: return typeIconDefend;
            case CardType.Buff: return typeIconBuff;
            case CardType.Special: return typeIconSpecial;
        }
        return null;
    }

    /// <summary>적 행동 종류 → 행동 예고 아이콘 (없으면 null)</summary>
    public Sprite GetIntentIcon(EnemyActionType action)
    {
        switch (action)
        {
            case EnemyActionType.Attack: return intentAttack;
            case EnemyActionType.Defend: return intentDefend;
            case EnemyActionType.SelfBuff: return intentSelfBuff;
            case EnemyActionType.AllyBuff: return intentAllyBuff;
            case EnemyActionType.AllyHeal: return intentAllyHeal;
        }
        return null;
    }

    /// <summary>카드 종류 → 화면 표시명. 코드의 enum 이름(Buff)은 그대로 두고 화면에만 "증폭"으로 보여 준다.</summary>
    public string GetTypeDisplayName(CardType type)
    {
        switch (type)
        {
            case CardType.Attack: return "공격";
            case CardType.Defend: return "방어";
            case CardType.Buff: return "증폭";
            case CardType.Special: return "특수";
        }
        return "";
    }

    /// <summary>제목 폰트. Noto Serif KR이 없으면 boldFont로 대신한다 (Docs/16 Q4)</summary>
    public TMP_FontAsset GetTitleFont()
    {
        return titleFont != null ? titleFont : boldFont;
    }

    /// <summary>색의 투명도만 바꾼 색 (기존 패널의 반투명 값을 그대로 쓰기 위해)</summary>
    public static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    // ---------------------------------------------------------------
    // 테마가 없을 때 대비
    // ---------------------------------------------------------------

    private static UITheme fallback;
    private static bool warnedMissing = false;

    /// <summary>
    /// 기본값 테마. 메모리에서 한 번만 만들고 계속 재사용한다. (색 = Docs/15 기본값, 폰트·그림 = 비어 있음)
    /// 파일로 저장되지 않는다.
    /// </summary>
    public static UITheme Fallback
    {
        get
        {
            if (fallback == null)
            {
                fallback = CreateInstance<UITheme>();
                fallback.name = "UITheme (Fallback)";
                fallback.hideFlags = HideFlags.DontSave;
            }
            return fallback;
        }
    }

    /// <summary>
    /// 연결된 테마가 있으면 그것을, 없으면 Fallback을 돌려준다.
    /// 테마가 비어 있는 것을 처음 발견했을 때만 경고를 1번 남긴다. (UI 칸 스크립트는 이 함수로 테마를 읽는다)
    /// </summary>
    public static UITheme Resolve(UITheme theme)
    {
        if (theme != null)
        {
            return theme;
        }
        if (!warnedMissing)
        {
            warnedMissing = true;
            Debug.LogWarning("[UITheme] 테마가 연결되지 않아 기본 색을 씁니다. 씬 만들기 메뉴를 다시 실행하면 연결됩니다.");
        }
        return Fallback;
    }
}
