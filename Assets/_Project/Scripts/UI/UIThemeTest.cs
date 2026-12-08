using System;
using UnityEngine;

/// <summary>
/// [자동 테스트] UITheme (Phase 10-B)
/// 사용법: 아무 오브젝트에 붙이고, 컴포넌트 우클릭 → Run Auto Test. 결과는 콘솔에 나온다.
/// 검사 내용:
///  - 테마가 없을 때 쓰는 기본값 테마(Fallback)가 있고, 항상 같은 것인지
///  - 색 기본값이 Docs/15 2-2 색상표의 hex와 같은지 (팔레트 12 · 카드 종류 4 · 이름 띠 4 · 등급 3)
///  - 카드 종류 표시명 (Buff는 화면에 "증폭")
///  - 그림이 없는 테마에서 아이콘·테두리 조회가 예외 없이 null을 돌려주는지
///  - 모든 enum 값과 범위 밖 값에서 조회 함수가 예외 없이 동작하는지
/// Fallback만 사용하므로 에셋·씬을 바꾸지 않는다.
/// </summary>
public class UIThemeTest : MonoBehaviour
{
    private int passCount = 0;
    private int failCount = 0;

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        passCount = 0;
        failCount = 0;
        Debug.Log("===== UIThemeTest 시작 =====");

        // --- 1. Fallback (2) ---
        UITheme t = UITheme.Fallback;
        CheckTrue("Fallback이 null이 아님", t != null);
        CheckTrue("Fallback은 매번 같은 테마", UITheme.Fallback == t);
        if (t == null)
        {
            Debug.LogError("===== UIThemeTest 중단: Fallback 없음 =====");
            return;
        }

        // --- 2. 기본 팔레트 (12) ---
        CheckColor("Background", t.background, "#0E0B16");
        CheckColor("Surface", t.surface, "#1A1426");
        CheckColor("Panel", t.panel, "#241B33");
        CheckColor("Border", t.border, "#3A2E4F");
        CheckColor("Text", t.text, "#E8E1D3");
        CheckColor("Secondary Text", t.textSecondary, "#A89F91");
        CheckColor("Dim Text", t.textDim, "#6B6476");
        CheckColor("Arcane Gold", t.arcaneGold, "#D4A84B");
        CheckColor("Arcane Cyan", t.arcaneCyan, "#5EC8D8");
        CheckColor("HP", t.hp, "#B23A48");
        CheckColor("Defense", t.defense, "#6C8EBF");
        CheckColor("Recovery", t.recovery, "#5BAA7A");

        // --- 3. 카드 종류 4 · 이름 띠 4 · 등급 3 (11) — 조회 함수로 확인 ---
        CheckColor("종류색 Attack", t.GetTypeColor(CardType.Attack), "#A83242");
        CheckColor("종류색 Defend", t.GetTypeColor(CardType.Defend), "#3E6E9E");
        CheckColor("종류색 Buff(증폭)", t.GetTypeColor(CardType.Buff), "#7B4FB5");
        CheckColor("종류색 Special", t.GetTypeColor(CardType.Special), "#2F8F7A");
        CheckColor("이름 띠 Attack (= 종류색)", t.GetBannerColor(CardType.Attack), "#A83242");
        CheckColor("이름 띠 Defend", t.GetBannerColor(CardType.Defend), "#355F8C");
        CheckColor("이름 띠 Buff(증폭)", t.GetBannerColor(CardType.Buff), "#6E45A4");
        CheckColor("이름 띠 Special", t.GetBannerColor(CardType.Special), "#236F62");
        CheckColor("등급 Common", t.GetRarityColor(CardRarity.Common), "#9A9AA6");
        CheckColor("등급 Rare", t.GetRarityColor(CardRarity.Rare), "#4F8FE0");
        CheckColor("등급 Legendary", t.GetRarityColor(CardRarity.Legendary), "#E0B040");

        // --- 4. 표시명 (4) ---
        CheckText("표시명 Attack", t.GetTypeDisplayName(CardType.Attack), "공격");
        CheckText("표시명 Defend", t.GetTypeDisplayName(CardType.Defend), "방어");
        CheckText("표시명 Buff", t.GetTypeDisplayName(CardType.Buff), "증폭");
        CheckText("표시명 Special", t.GetTypeDisplayName(CardType.Special), "특수");

        // --- 5. 그림이 없는 테마: 조회 결과 null (4 + 5 + 3 = 12) ---
        foreach (CardType type in Enum.GetValues(typeof(CardType)))
        {
            CheckTrue("종류 아이콘 없음 → null: " + type, t.GetTypeIcon(type) == null);
        }
        foreach (EnemyActionType action in Enum.GetValues(typeof(EnemyActionType)))
        {
            CheckTrue("행동 예고 아이콘 없음 → null: " + action, t.GetIntentIcon(action) == null);
        }
        foreach (CardRarity rarity in Enum.GetValues(typeof(CardRarity)))
        {
            CheckTrue("테두리 없음 → null: " + rarity, t.GetFrame(rarity) == null);
        }

        // --- 6. 모든 enum 값에서 조회 함수 7개가 예외 없이 동작 (7) ---
        CheckNoException("GetTypeColor 전체", () => { foreach (CardType v in Enum.GetValues(typeof(CardType))) t.GetTypeColor(v); });
        CheckNoException("GetBannerColor 전체", () => { foreach (CardType v in Enum.GetValues(typeof(CardType))) t.GetBannerColor(v); });
        CheckNoException("GetTypeIcon 전체", () => { foreach (CardType v in Enum.GetValues(typeof(CardType))) t.GetTypeIcon(v); });
        CheckNoException("GetTypeDisplayName 전체", () => { foreach (CardType v in Enum.GetValues(typeof(CardType))) t.GetTypeDisplayName(v); });
        CheckNoException("GetRarityColor 전체", () => { foreach (CardRarity v in Enum.GetValues(typeof(CardRarity))) t.GetRarityColor(v); });
        CheckNoException("GetFrame 전체", () => { foreach (CardRarity v in Enum.GetValues(typeof(CardRarity))) t.GetFrame(v); });
        CheckNoException("GetIntentIcon 전체", () => { foreach (EnemyActionType v in Enum.GetValues(typeof(EnemyActionType))) t.GetIntentIcon(v); });

        // --- 7. 범위 밖 값 (2) ---
        CheckNoException("범위 밖 CardType(99) 조회", () =>
        {
            t.GetTypeColor((CardType)99);
            t.GetBannerColor((CardType)99);
            t.GetTypeIcon((CardType)99);
            t.GetTypeDisplayName((CardType)99);
        });
        CheckNoException("범위 밖 CardRarity·EnemyActionType(99) 조회", () =>
        {
            t.GetRarityColor((CardRarity)99);
            t.GetFrame((CardRarity)99);
            t.GetIntentIcon((EnemyActionType)99);
        });

        Debug.Log("===== UIThemeTest 결과: PASS " + passCount + " / FAIL " + failCount + " (기대: PASS 50 / FAIL 0) =====");
    }

    // ---------------------------------------------------------------
    // 검사 도우미
    // ---------------------------------------------------------------

    private void CheckTrue(string name, bool condition)
    {
        if (condition)
        {
            passCount++;
            Debug.Log("PASS  " + name);
        }
        else
        {
            failCount++;
            Debug.LogError("FAIL  " + name);
        }
    }

    private void CheckText(string name, string actual, string expected)
    {
        if (actual == expected)
        {
            passCount++;
            Debug.Log("PASS  " + name + " (\"" + actual + "\")");
        }
        else
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (기대: \"" + expected + "\", 실제: \"" + actual + "\")");
        }
    }

    /// <summary>색을 0~255 정수(Color32)로 바꿔 hex와 비교한다 (소수 오차 없이)</summary>
    private void CheckColor(string name, Color actual, string expectedHex)
    {
        Color expectedColor;
        if (!ColorUtility.TryParseHtmlString(expectedHex, out expectedColor))
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (hex 해석 실패: " + expectedHex + ")");
            return;
        }
        Color32 a = actual;
        Color32 e = expectedColor;
        bool same = a.r == e.r && a.g == e.g && a.b == e.b && a.a == e.a;
        string actualHex = "#" + ColorUtility.ToHtmlStringRGB(actual);
        if (same)
        {
            passCount++;
            Debug.Log("PASS  " + name + " (" + actualHex + ")");
        }
        else
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (기대: " + expectedHex + ", 실제: " + actualHex + ")");
        }
    }

    private void CheckNoException(string name, Action action)
    {
        try
        {
            action();
            passCount++;
            Debug.Log("PASS  " + name + " (예외 없음)");
        }
        catch (Exception e)
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (예외: " + e.Message + ")");
        }
    }
}
