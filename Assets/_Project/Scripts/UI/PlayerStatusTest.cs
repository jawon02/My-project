using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 10-E 자동 테스트: 상태창 표시 개선 (Docs/19).
///  A. 적 칸 상태 효과 (P2): 없음 → 숨김 / 1개·3개 → 이름·수치, " · "로 이음, "…"·"상태 효과" 머리글 없음 - 13개
///  B. 플레이어 HP 막대 (P4): BattleUI.ApplyHpBar 100%·50%·0%·변경 후 갱신 - 5개
///  C. 마지막 계산 띠: BattleUI.ShowLastCalc 숨김·표시·글자 - 6개
///  D. 휴식 강화 칸: RestCardSlotUI.FormatChange "6 → 9" 형식 유지 + 강화 후 수치만 금색 - 3개
/// 사용법: 아무 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test. 결과는 콘솔에 나온다.
/// 테마·적·UI 오브젝트는 모두 코드로 임시로 만들고 끝나면 지운다. (에셋 파일은 건드리지 않는다)
/// 휴식 회복·강화 기능 자체는 기존 RestTest가 확인한다.
/// 기대 결과: PASS 27 / FAIL 0
/// </summary>
public class PlayerStatusTest : MonoBehaviour
{
    private const int ExpectedPass = 27;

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
            UITheme theme = ScriptableObject.CreateInstance<UITheme>();
            theme.hideFlags = HideFlags.DontSave;
            temps.Add(theme);

            TestEnemyEffects(theme);
            TestHpBar();
            TestLastCalcBand();
            TestRestChange(theme);
        }
        catch (System.Exception e)
        {
            fail++;
            Debug.LogError("[PlayerStatusTest] 예외로 중단: " + e);
        }
        finally
        {
            Cleanup();
        }
        string result = "[PlayerStatusTest] 결과: PASS " + pass + " / FAIL " + fail + " (기대 PASS " + ExpectedPass + " / FAIL 0)";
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
    // A. 적 칸 상태 효과 (13)
    // ---------------------------------------------------------------
    private void TestEnemyEffects(UITheme theme)
    {
        EnemySlotUI slot = MakeSlot(theme);
        EnemyController enemy = MakeEnemy();
        List<StatusEffect> effects = enemy.combatant.statusEffects;

        // 효과 없음 → 숨김
        effects.Clear();
        slot.Show(enemy, 1, false);
        Check("A1 효과 없음 → 상태 효과 칸 숨김", !slot.effectsText.gameObject.activeSelf);

        // 효과 1개
        StatusEffect up = new StatusEffect(StatusEffectType.AttackUp, 2, 2);
        effects.Add(up);
        slot.Show(enemy, 1, false);
        string one = slot.effectsText.text;
        Check("A2 효과 1개 → 칸 켜짐", slot.effectsText.gameObject.activeSelf);
        Check("A3 효과 1개 글 = 이름·수치·턴 (" + one + ")", one == up.ToTurnText());
        Check("A4 \"상태 효과\" 머리글 없음", !one.Contains("상태 효과"));
        Check("A5 말줄임표 없음", !one.Contains("…"));

        // 효과 3개 → " · "로 이은 한 덩어리
        StatusEffect defense = new StatusEffect(StatusEffectType.DefenseUp, 3, 2);
        StatusEffect down = new StatusEffect(StatusEffectType.AttackDown, 1, 1);
        effects.Add(defense);
        effects.Add(down);
        slot.Show(enemy, 1, false);
        string three = slot.effectsText.text;
        string expected = up.ToTurnText() + " · " + defense.ToTurnText() + " · " + down.ToTurnText();
        Check("A6 효과 3개 글 = 이름·수치 3개를 \" · \"로 (" + three + ")", three == expected);
        Check("A7 구분점 2개", CountOf(three, " · ") == 2);
        Check("A8 줄바꿈 없음 (한 덩어리)", !three.Contains("\n"));
        Check("A9 3개도 머리글·말줄임표 없음", !three.Contains("상태 효과") && !three.Contains("…"));
        Check("A10 말줄임 모드 아님 (overflowMode = " + slot.effectsText.overflowMode + ")",
            slot.effectsText.overflowMode != TextOverflowModes.Ellipsis && slot.effectsText.overflowMode != TextOverflowModes.Truncate);

        // 효과가 다시 없어지면 숨김
        effects.Clear();
        slot.Show(enemy, 1, false);
        Check("A11 효과가 사라지면 다시 숨김", !slot.effectsText.gameObject.activeSelf);

        // 표시 글 함수: 없음 = ""
        Check("A12 EffectsLine(null) = \"\"", EnemySlotUI.EffectsLine(null) == "");
        Check("A13 EffectsLine(빈 목록) = \"\"", EnemySlotUI.EffectsLine(new List<StatusEffect>()) == "");
    }

    // ---------------------------------------------------------------
    // B. 플레이어 HP 막대 (5)
    // ---------------------------------------------------------------
    private void TestHpBar()
    {
        RectTransform fill = MakeRect("PlayerStatusTest_HpFill");
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;

        BattleUI.ApplyHpBar(fill, 70, 70);
        Check("B1 70/70 → 100% (" + fill.anchorMax.x + ")", Mathf.Approximately(fill.anchorMax.x, 1f));
        BattleUI.ApplyHpBar(fill, 35, 70);
        Check("B2 35/70 → 50% (" + fill.anchorMax.x + ")", Mathf.Approximately(fill.anchorMax.x, 0.5f));
        BattleUI.ApplyHpBar(fill, 0, 70);
        Check("B3 0/70 → 0% (" + fill.anchorMax.x + ")", Mathf.Approximately(fill.anchorMax.x, 0f));
        BattleUI.ApplyHpBar(fill, 66, 70);   // 회복 → 다시 늘어남
        Check("B4 HP 변경 후 갱신 66/70 = CalcHpRatio", Mathf.Approximately(fill.anchorMax.x, EnemySlotUI.CalcHpRatio(66, 70)));
        Check("B5 막대가 없어도(null) 예외 없음", NoException(() => BattleUI.ApplyHpBar(null, 10, 70)));
    }

    // ---------------------------------------------------------------
    // C. 마지막 계산 띠 (6)
    // ---------------------------------------------------------------
    private void TestLastCalcBand()
    {
        RectTransform bandRect = MakeRect("PlayerStatusTest_Band");
        GameObject band = bandRect.gameObject;
        GameObject textObj = new GameObject("FormulaText", typeof(RectTransform));
        textObj.transform.SetParent(bandRect, false);
        TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();

        BattleUI.ShowLastCalc(band, text, "");
        Check("C1 값 없음 → 띠 숨김", !band.activeSelf);
        BattleUI.ShowLastCalc(band, text, "(6 + 2) × 2 = 16");
        Check("C2 값 있음 → 띠 보임", band.activeSelf);
        Check("C3 띠 글자 = 받은 글 그대로 (" + text.text + ")", text.text == "(6 + 2) × 2 = 16");
        BattleUI.ShowLastCalc(band, text, "");
        Check("C4 다시 값 없음 → 숨김", !band.activeSelf);
        BattleUI.ShowLastCalc(band, text, null);
        Check("C5 null → 숨김", !band.activeSelf);
        Check("C6 띠가 없어도(null) 예외 없음", NoException(() => BattleUI.ShowLastCalc(null, null, "6")));
    }

    // ---------------------------------------------------------------
    // D. 휴식 강화 칸 수치 글 (3)
    // ---------------------------------------------------------------
    private void TestRestChange(UITheme theme)
    {
        string change = RestCardSlotUI.FormatChange(6, 9, theme.arcaneGold);
        string plain = Regex.Replace(change, "<[^>]+>", "");
        Check("D1 태그를 빼면 \"6 → 9\" (" + plain + ")", plain == "6 → 9");
        Check("D2 강화 후 수치만 금색 태그 (" + change + ")",
            change.Contains("<color=#" + ColorUtility.ToHtmlStringRGB(theme.arcaneGold) + ">9</color>"));
        Check("D3 강화 전 수치는 기본색 (태그 밖)", change.StartsWith("6 → "));
    }

    // ---------------------------------------------------------------
    // 준비 도우미 (EnemySlotTest와 같은 방식)
    // ---------------------------------------------------------------
    private EnemySlotUI MakeSlot(UITheme theme)
    {
        GameObject obj = new GameObject("PlayerStatusTest_Slot", typeof(RectTransform), typeof(Image));
        obj.hideFlags = HideFlags.DontSave;
        temps.Add(obj);
        EnemySlotUI slot = obj.AddComponent<EnemySlotUI>();
        slot.Build(theme);
        return slot;
    }

    private EnemyController MakeEnemy()
    {
        EnemyData data = ScriptableObject.CreateInstance<EnemyData>();
        data.hideFlags = HideFlags.DontSave;
        data.enemyName = "상태 효과 시험 적";
        data.maxHp = 40;
        EnemyActionData action = new EnemyActionData();
        action.type = EnemyActionType.Attack;
        action.value = 5;
        data.actionPattern = new List<EnemyActionData> { action };
        temps.Add(data);

        GameObject obj = new GameObject("PlayerStatusTest_Enemy");
        obj.hideFlags = HideFlags.HideAndDontSave;
        temps.Add(obj);
        EnemyController enemy = obj.AddComponent<EnemyController>();
        enemy.data = data;
        enemy.InitBattle();
        enemy.allies = new List<EnemyController> { enemy };
        enemy.RefreshPreview();
        return enemy;
    }

    private RectTransform MakeRect(string name)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.hideFlags = HideFlags.DontSave;
        temps.Add(obj);
        return obj.GetComponent<RectTransform>();
    }

    private static int CountOf(string text, string part)
    {
        int count = 0;
        int index = text.IndexOf(part);
        while (index >= 0)
        {
            count++;
            index = text.IndexOf(part, index + part.Length);
        }
        return count;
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

    // ---------------------------------------------------------------
    // 검사 도우미
    // ---------------------------------------------------------------
    private void Check(string name, bool ok)
    {
        if (ok)
        {
            pass++;
            Debug.Log("[PlayerStatusTest] PASS " + name);
        }
        else
        {
            fail++;
            Debug.LogError("[PlayerStatusTest] FAIL " + name);
        }
    }

    private bool NoException(System.Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[PlayerStatusTest] 예외: " + e);
            return false;
        }
    }
}
