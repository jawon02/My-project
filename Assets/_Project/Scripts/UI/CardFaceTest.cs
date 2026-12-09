using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 10-C 자동 테스트: 카드 겉모습(CardFaceUI)과 손패 자동 축소 계산.
/// 사용법: 아무 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test. 결과는 콘솔에 나온다.
/// - 테마·카드·그림은 모두 코드로 임시로 만들고, 끝나면 지운다. (에셋 파일은 건드리지 않는다)
/// - A: 손패 폭 계산 (기준 1920×1080 손패 영역 1420.8 × 399.6, 간격 10)
/// - B: CardFaceUI.Build로 만든 카드에 등급·종류·강화·공식·그림이 맞게 표시되는지
/// </summary>
public class CardFaceTest : MonoBehaviour
{
    private const int ExpectedPass = 51;

    // 기준 손패 영역 (1920 × (0.87 − 0.13) = 1420.8, 최대 높이 = 399.6 − 숫자키 24 − 계산 띠 자리 52)
    private const float AreaWidth = 1420.8f;
    private const float Spacing = 10f;
    private const float MaxWidth = 190f;
    private const float MaxHeight = 323.6f;

    private int pass;
    private int fail;
    private readonly List<Object> temps = new List<Object>();   // 테스트가 끝나면 지울 임시 오브젝트

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        pass = 0;
        fail = 0;
        temps.Clear();
        try
        {
            TestHandWidth();
            TestFace();
        }
        catch (System.Exception e)
        {
            fail++;
            Debug.LogError("[CardFaceTest] 예외로 중단: " + e);
        }
        finally
        {
            Cleanup();
        }
        string result = "[CardFaceTest] 결과: PASS " + pass + " / FAIL " + fail + " (기대 PASS " + ExpectedPass + " / FAIL 0)";
        if (fail == 0 && pass == ExpectedPass)
        {
            Debug.Log(result);
        }
        else
        {
            Debug.LogError(result);
        }
    }

    // ---------------------------------------------------------------
    // A. 손패 폭 계산
    // ---------------------------------------------------------------

    private void TestHandWidth()
    {
        Check("A1 1장 = 190", Near(Width(1), 190f));
        Check("A2 5장 = 190", Near(Width(5), 190f));
        Check("A3 7장 = 190", Near(Width(7), 190f));
        Check("A4 8장 ≈ 168.85", Mathf.Abs(Width(8) - 168.85f) < 0.1f);
        int[] many = { 8, 9, 10 };
        foreach (int n in many)
        {
            float w = Width(n);
            bool fits = w < 190f && w * n + Spacing * (n - 1) <= AreaWidth + 0.001f;
            Check("A5 " + n + "장 영역 안 (폭 " + w.ToString("0.0") + ")", fits);
        }
        float w10 = Width(10);
        Check("A6 10장 폭 130~136 (" + w10.ToString("0.0") + ")", w10 >= 130f && w10 <= 136f);
        Check("A7 높이 = 폭 × 1.5", Near(CardFaceUI.CardHeightFor(150f), 225f));
        Check("A8 최대 높이 240 → 폭 160", Near(CardFaceUI.CalcHandCardWidth(1, AreaWidth, Spacing, MaxWidth, 240f), 160f));
        float w0 = CardFaceUI.CalcHandCardWidth(0, AreaWidth, Spacing, MaxWidth, MaxHeight);
        Check("A9 0장 = 0~190 (예외 없음)", w0 >= 0f && w0 <= 190f);
        Check("A10 영역 0 → 0", Near(CardFaceUI.CalcHandCardWidth(5, 0f, Spacing, MaxWidth, MaxHeight), 0f));
    }

    private static float Width(int count)
    {
        return CardFaceUI.CalcHandCardWidth(count, AreaWidth, Spacing, MaxWidth, MaxHeight);
    }

    // ---------------------------------------------------------------
    // B. 카드 겉모습
    // ---------------------------------------------------------------

    private void TestFace()
    {
        UITheme theme = MakeTheme();
        CardFaceUI face = MakeFace(theme);

        // 만들기
        bool linked = face.artworkImage != null && face.fallbackRoot != null && face.frameImage != null
            && face.bannerImage != null && face.nameText != null && face.costText != null && face.typeText != null
            && face.rarityText != null && face.formulaBand != null && face.formulaText != null
            && face.descBox != null && face.descriptionText != null && face.upgradeBorder != null;
        Check("B1 Build 후 자식 연결", linked);
        RectTransform root = face.GetComponent<RectTransform>();
        Check("B2 기준 크기 190×285", root != null && root.sizeDelta == new Vector2(190f, 285f));
        int childCount = face.transform.childCount;
        face.Build(theme);
        Check("B3 Build 두 번 → 자식 수 그대로 (" + childCount + ")", face.transform.childCount == childCount);

        // 등급 3종: 프레임 그림, 등급 글자·색
        CardRarity[] rarities = { CardRarity.Common, CardRarity.Rare, CardRarity.Legendary };
        foreach (CardRarity rarity in rarities)
        {
            face.ShowData(MakeCard("등급 " + rarity, CardType.Attack, rarity, "", null));
            Check("B4 " + rarity + " 프레임", face.frameImage.sprite == theme.GetFrame(rarity) && face.frameImage.enabled);
            Check("B5 " + rarity + " 등급 글자·색", face.rarityText.text == RewardCardSlotUI.GetRarityText(rarity)
                && face.rarityText.color == theme.GetRarityColor(rarity));
        }

        // 종류 4종: 이름 띠 색, 종류 글자 (Buff → "증폭")
        CardType[] types = { CardType.Attack, CardType.Defend, CardType.Buff, CardType.Special };
        string[] typeNames = { "공격", "방어", "증폭", "특수" };
        for (int i = 0; i < types.Length; i++)
        {
            face.ShowData(MakeCard("종류 " + types[i], types[i], CardRarity.Common, "", null));
            Check("B6 " + types[i] + " 이름 띠 색", face.bannerImage.color == theme.GetBannerColor(types[i]));
            Check("B7 " + types[i] + " 종류 글자 '" + typeNames[i] + "' (" + face.typeText.text + ")", face.typeText.text.Contains(typeNames[i]));
        }

        // 강화 카드 / 일반 카드 (같은 데이터)
        CardData strike = MakeCard("타격", CardType.Attack, CardRarity.Common, "", null);
        CardInstance upgraded = new CardInstance(strike);
        upgraded.isUpgraded = true;
        face.ShowInstance(upgraded, null);
        Check("B8 강화 → 금빛 테두리 켜짐", face.upgradeBorder.activeSelf);
        Check("B9 강화 → 이름에 + (" + face.nameText.text + ")", face.nameText.text.Contains("+"));
        Check("B10 손패 설명 = CardDescription.Get(card, user)", face.descriptionText.text == CardDescription.Get(upgraded, null));
        CardInstance normal = new CardInstance(strike);
        face.ShowInstance(normal, null);
        Check("B11 일반 → 테두리 꺼짐", !face.upgradeBorder.activeSelf);
        Check("B12 일반 → 이름에 + 없음 (" + face.nameText.text + ")", !face.nameText.text.Contains("+"));
        Check("B13 비용 글자 = 1", face.costText.text == "1");

        // 공식 없음 → 띠 꺼짐, 설명 상자가 위로 커짐 (윗변 186) / 그림 없음 → 대체 표시
        Check("B14 공식 없음 → 공식 띠 꺼짐", !face.formulaBand.activeSelf);
        Check("B15 공식 없음 → 설명 상자 윗변 186", Near(face.descBox.rectTransform.anchoredPosition.y, -186f));
        Check("B16 그림 없음 → 대체 표시 켜짐, 그림 꺼짐", face.fallbackRoot.activeSelf && !face.artworkImage.gameObject.activeSelf);
        Check("B17 대체 표시 아이콘 = 종류 아이콘", face.fallbackIcon.sprite == theme.GetTypeIcon(CardType.Attack));

        // 공식 있음 + 그림 있음
        Sprite art = MakeSprite("TestArt");
        CardData multiply = MakeCard("곱셈 증폭", CardType.Buff, CardRarity.Rare, "×2", art);
        face.ShowData(multiply);
        Check("B18 공식 있음 → 공식 띠 켜짐", face.formulaBand.activeSelf);
        Check("B19 공식 글자 = ×2", face.formulaText.text == "×2");
        Check("B20 공식 있음 → 설명 상자 윗변 226", Near(face.descBox.rectTransform.anchoredPosition.y, -226f));
        Check("B21 그림 있음 → 그림 켜짐·같은 그림", face.artworkImage.gameObject.activeSelf && face.artworkImage.sprite == art);
        Check("B22 그림 있음 → 대체 표시 꺼짐", !face.fallbackRoot.activeSelf);
        Check("B23 보상(ShowData) → 강화 아님", !face.upgradeBorder.activeSelf);
        Check("B24 보상 설명 = CardDescription.Get(card)", face.descriptionText.text == CardDescription.Get(new CardInstance(multiply)));

        // 클릭은 바깥 칸이 받는다
        bool noRaycast = true;
        foreach (Graphic g in face.GetComponentsInChildren<Graphic>(true))
        {
            if (g.raycastTarget)
            {
                noRaycast = false;
            }
        }
        Check("B25 모든 그래픽 raycastTarget = false", noRaycast);

        // 테마 없음 / 그림 없는 테마 / 빈 입력 → 예외 없음
        CardFaceUI nullFace = MakeFace(null);
        bool ok = true;
        try
        {
            nullFace.ShowData(MakeCard("테마 없음", CardType.Defend, CardRarity.Common, "+2", null));
            nullFace.ShowInstance(new CardInstance(strike), null);
        }
        catch (System.Exception e)
        {
            ok = false;
            Debug.LogError("[CardFaceTest] 테마 없음 예외: " + e);
        }
        Check("B26 theme null → 예외 없음", ok);
        Check("B27 theme null → 프레임 그림 없음이면 Image 꺼짐", !nullFace.frameImage.enabled);

        UITheme emptyTheme = ScriptableObject.CreateInstance<UITheme>();
        emptyTheme.hideFlags = HideFlags.DontSave;
        temps.Add(emptyTheme);
        CardFaceUI emptyFace = MakeFace(emptyTheme);
        emptyFace.ShowData(MakeCard("빈 테마", CardType.Special, CardRarity.Legendary, "", null));
        Check("B28 그림 없는 테마 → 마법진 Image 꺼짐 (흰 사각형 없음)", !emptyFace.fallbackCircle.enabled && !emptyFace.fallbackIcon.enabled);

        ok = true;
        try
        {
            face.ShowInstance(null, null);
            face.ShowData(null);
        }
        catch (System.Exception e)
        {
            ok = false;
            Debug.LogError("[CardFaceTest] 빈 입력 예외: " + e);
        }
        Check("B29 빈 카드 입력 → 예외 없음", ok);
    }

    // ---------------------------------------------------------------
    // 도우미
    // ---------------------------------------------------------------

    private UITheme MakeTheme()
    {
        UITheme theme = ScriptableObject.CreateInstance<UITheme>();
        theme.hideFlags = HideFlags.DontSave;
        temps.Add(theme);
        theme.frameCommon = MakeSprite("FrameCommon");
        theme.frameRare = MakeSprite("FrameRare");
        theme.frameLegendary = MakeSprite("FrameLegendary");
        theme.nameBanner = MakeSprite("NameBanner");
        theme.typeIconAttack = MakeSprite("IconAttack");
        theme.typeIconDefend = MakeSprite("IconDefend");
        theme.typeIconBuff = MakeSprite("IconBuff");
        theme.typeIconSpecial = MakeSprite("IconSpecial");
        theme.magicCircle = MakeSprite("MagicCircle");
        return theme;
    }

    private Sprite MakeSprite(string name)
    {
        Texture2D texture = new Texture2D(4, 4);
        texture.hideFlags = HideFlags.DontSave;
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
        sprite.name = name;
        sprite.hideFlags = HideFlags.DontSave;
        temps.Add(sprite);
        temps.Add(texture);
        return sprite;
    }

    private CardFaceUI MakeFace(UITheme theme)
    {
        GameObject obj = new GameObject("CardFaceTest_Face", typeof(RectTransform));
        obj.hideFlags = HideFlags.DontSave;
        temps.Add(obj);
        CardFaceUI face = obj.AddComponent<CardFaceUI>();
        face.Build(theme);
        return face;
    }

    private CardData MakeCard(string cardName, CardType type, CardRarity rarity, string formula, Sprite art)
    {
        CardData data = ScriptableObject.CreateInstance<CardData>();
        data.hideFlags = HideFlags.DontSave;
        data.cardName = cardName;
        data.cost = 1;
        data.type = type;
        data.targetType = (type == CardType.Attack) ? TargetType.SingleEnemy : TargetType.Self;
        data.value = 6;
        data.upgradedValue = 9;
        data.formulaText = formula;
        data.rarity = rarity;
        data.artwork = art;
        temps.Add(data);
        return data;
    }

    private void Cleanup()
    {
        foreach (Object obj in temps)
        {
            if (obj == null)
            {
                continue;
            }
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
        temps.Clear();
    }

    private static bool Near(float a, float b)
    {
        return Mathf.Abs(a - b) < 0.01f;
    }

    private void Check(string name, bool condition)
    {
        if (condition)
        {
            pass++;
            Debug.Log("[CardFaceTest] PASS " + name);
        }
        else
        {
            fail++;
            Debug.LogError("[CardFaceTest] FAIL " + name);
        }
    }
}
