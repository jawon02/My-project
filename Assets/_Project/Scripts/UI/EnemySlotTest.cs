using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 10-D 자동 테스트: 적 칸 겉모습(EnemySlotUI.Build / Show / ShowEmpty).
/// 사용법: 아무 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test. 결과는 콘솔에 나온다.
/// - 테마·그림·적 데이터·적 오브젝트는 모두 코드로 임시로 만들고, 끝나면 지운다. (에셋 파일은 건드리지 않는다)
/// - 적은 EnemyBuffTest와 같은 방식(AddComponent&lt;EnemyController&gt; → data → InitBattle)으로 만든다.
/// - 화면 값은 로직이 공개한 값(NextAction, GetFinalValue, nextActionPreview)과 비교만 한다. 새 계산 없음.
/// </summary>
public class EnemySlotTest : MonoBehaviour
{
    private const int ExpectedPass = 69;
    private const int TestMaxHp = 40;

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
            UITheme theme = MakeTheme();
            TestStructure(theme);
            TestIntent(theme);
            TestPortrait(theme);
            TestHp(theme);
            TestBlock(theme);
            TestSelectAndName(theme);
            TestEmpty(theme);
            TestNullTheme();
        }
        catch (System.Exception e)
        {
            fail++;
            Debug.LogError("[EnemySlotTest] 예외로 중단: " + e);
        }
        finally
        {
            Cleanup();
        }
        string result = "[EnemySlotTest] 결과: PASS " + pass + " / FAIL " + fail + " (기대 PASS " + ExpectedPass + " / FAIL 0)";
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
    // A. 구조와 클릭 (19)
    // ---------------------------------------------------------------
    private void TestStructure(UITheme theme)
    {
        EnemySlotUI slot = MakeSlot(theme);
        Check("A. content 있음", slot.content != null);
        Check("A. background 있음", slot.background != null);
        Check("A. numberText 있음", slot.numberText != null);
        Check("A. titleText 있음", slot.titleText != null);
        Check("A. hpText 있음", slot.hpText != null);
        Check("A. hpBarFill 있음", slot.hpBarFill != null);
        Check("A. blockText 있음", slot.blockText != null);
        Check("A. blockIcon 있음", slot.blockIcon != null);
        Check("A. effectsText 있음", slot.effectsText != null);
        Check("A. intentText 있음", slot.intentText != null);
        Check("A. intentIcon 있음", slot.intentIcon != null);
        Check("A. intentValueText 있음", slot.intentValueText != null);
        Check("A. portraitImage 있음", slot.portraitImage != null);
        Check("A. portraitFallback 있음", slot.portraitFallback != null);
        Check("A. selectBorder 있음", slot.selectBorder != null);

        int childCount = slot.transform.childCount;
        slot.Build(theme);
        Check("A. 다시 Build해도 자식 수 같음 (" + childCount + ")", slot.transform.childCount == childCount);

        // 클릭: 칸 루트 Image만 클릭을 받는다
        Check("A. 칸 루트 raycastTarget = true", slot.background.raycastTarget);
        Graphic[] graphics = slot.GetComponentsInChildren<Graphic>(true);
        int others = 0;
        bool allOff = true;
        foreach (Graphic g in graphics)
        {
            if (g == slot.background)
            {
                continue;
            }
            others++;
            if (g.raycastTarget)
            {
                allOff = false;
                Debug.LogWarning("[EnemySlotTest] 클릭을 받는 겉모습 그래픽: " + g.name);
            }
        }
        Check("A. 겉모습 그래픽이 10개 이상 (" + others + ")", others >= 10);
        Check("A. 겉모습 그래픽 모두 raycastTarget = false", allOff);
    }

    // ---------------------------------------------------------------
    // B. 행동 예고 아이콘·수치 (21)
    // ---------------------------------------------------------------
    private void TestIntent(UITheme theme)
    {
        EnemySlotUI slot = MakeSlot(theme);
        EnemyActionType[] types =
        {
            EnemyActionType.Attack, EnemyActionType.Defend, EnemyActionType.SelfBuff,
            EnemyActionType.AllyBuff, EnemyActionType.AllyHeal
        };
        int[] values = { 7, 5, 2, 3, 6 };

        for (int i = 0; i < types.Length; i++)
        {
            EnemyActionType type = types[i];
            EnemyController enemy = MakeEnemy(MakeData("예고 " + type, type, values[i], null), "Intent_" + type);
            // 아군 강화·회복은 대상이 있어야 실제로 행동한다 → 체력이 줄어든 아군 하나를 붙여 준다
            EnemyController ally = MakeEnemy(MakeData("아군", EnemyActionType.Attack, 1, null), "Ally_" + type);
            ally.combatant.currentHp = 10;
            SetAllies(enemy, ally);
            enemy.RefreshPreview();

            slot.Show(enemy, 1, false);
            string label = "B. " + type;
            Check(label + " 아이콘 켜짐", slot.intentIcon.gameObject.activeSelf);
            Check(label + " 아이콘 = 테마 예고 아이콘", slot.intentIcon.sprite == theme.GetIntentIcon(type) && slot.intentIcon.sprite != null);
            string expected = enemy.GetFinalValue(enemy.NextAction).ToString();
            Check(label + " 수치 글자 = GetFinalValue (" + expected + ")",
                slot.intentValueText.gameObject.activeSelf && slot.intentValueText.text == expected);
        }

        // 아군 대상이 없는 아군 강화 → 로직이 행동을 건너뛴다 → 아이콘·수치 숨김
        EnemyController lonely = MakeEnemy(MakeData("외톨이", EnemyActionType.AllyBuff, 3, null), "Lonely");
        lonely.allies = null;
        lonely.RefreshPreview();
        slot.Show(lonely, 1, false);
        Check("B. 대상 없음 - 예고 문구가 NoTargetPreview", lonely.nextActionPreview == EnemyController.NoTargetPreview);
        Check("B. 대상 없음 - 아이콘 숨김", !slot.intentIcon.gameObject.activeSelf);
        Check("B. 대상 없음 - 수치 숨김", !slot.intentValueText.gameObject.activeSelf);

        // 행동 패턴이 비어 있음 → NextAction null → 숨김, 예외 없음
        EnemyData emptyData = MakeData("행동 없음", EnemyActionType.Attack, 1, null);
        emptyData.actionPattern.Clear();
        EnemyController idle = MakeEnemy(emptyData, "Idle");
        Check("B. 다음 행동 없음 - Show 예외 없음", NoException(() => slot.Show(idle, 1, false)));
        Check("B. 다음 행동 없음 - 아이콘 숨김", !slot.intentIcon.gameObject.activeSelf);
        Check("B. 다음 행동 없음 - 수치 숨김", !slot.intentValueText.gameObject.activeSelf);
    }

    // ---------------------------------------------------------------
    // C. 적 그림 (6)
    // ---------------------------------------------------------------
    private void TestPortrait(UITheme theme)
    {
        EnemySlotUI slot = MakeSlot(theme);
        Sprite art = MakeSprite("Test_Portrait");
        EnemyController withArt = MakeEnemy(MakeData("그림 있음", EnemyActionType.Attack, 5, art), "WithArt");
        slot.Show(withArt, 1, false);
        Check("C. 그림 있음 - 그림 켜짐", slot.portraitImage.gameObject.activeSelf);
        Check("C. 그림 있음 - 스프라이트 = portrait", slot.portraitImage.sprite == art);
        Check("C. 그림 있음 - 마법진 꺼짐", !slot.portraitFallback.activeSelf);

        EnemyController noArt = MakeEnemy(MakeData("그림 없음", EnemyActionType.Attack, 5, null), "NoArt");
        Check("C. 그림 없음 - Show 예외 없음", NoException(() => slot.Show(noArt, 1, false)));
        Check("C. 그림 없음 - 그림 꺼짐", !slot.portraitImage.gameObject.activeSelf);
        Check("C. 그림 없음 - 마법진 켜짐", slot.portraitFallback.activeSelf);
    }

    // ---------------------------------------------------------------
    // D. HP 막대 (8)
    // ---------------------------------------------------------------
    private void TestHp(UITheme theme)
    {
        Check("D. 40/40 = 1", Near(EnemySlotUI.CalcHpRatio(40, 40), 1f));
        Check("D. 20/40 = 0.5", Near(EnemySlotUI.CalcHpRatio(20, 40), 0.5f));
        Check("D. 0/40 = 0", Near(EnemySlotUI.CalcHpRatio(0, 40), 0f));
        Check("D. 50/40 → 1로 자름", Near(EnemySlotUI.CalcHpRatio(50, 40), 1f));
        Check("D. -5/40 → 0으로 자름", Near(EnemySlotUI.CalcHpRatio(-5, 40), 0f));
        Check("D. 최대 0 → 0 (0으로 나누지 않음)", Near(EnemySlotUI.CalcHpRatio(5, 0), 0f));

        EnemySlotUI slot = MakeSlot(theme);
        EnemyController enemy = MakeEnemy(MakeData("체력", EnemyActionType.Attack, 5, null), "Hp");
        enemy.combatant.currentHp = 20;
        slot.Show(enemy, 1, false);
        Check("D. Show 20/40 → 채움 anchorMax.x = 0.5", Near(slot.hpBarFill.anchorMax.x, 0.5f));
        enemy.combatant.currentHp = 28;
        slot.Show(enemy, 1, false);
        Check("D. HP 글자 \"28 / 40\"", slot.hpText.text == "28 / 40");
    }

    // ---------------------------------------------------------------
    // E. 방어도 (5)
    // ---------------------------------------------------------------
    private void TestBlock(UITheme theme)
    {
        EnemySlotUI slot = MakeSlot(theme);
        EnemyController enemy = MakeEnemy(MakeData("방어", EnemyActionType.Attack, 5, null), "Block");
        enemy.combatant.block = 0;
        slot.Show(enemy, 1, false);
        Check("E. 방어도 0 - 아이콘 숨김", !slot.blockIcon.gameObject.activeSelf);
        Check("E. 방어도 0 - 숫자 숨김", !slot.blockText.gameObject.activeSelf);

        enemy.combatant.block = 5;
        slot.Show(enemy, 1, false);
        Check("E. 방어도 5 - 아이콘 표시", slot.blockIcon.gameObject.activeSelf);
        Check("E. 방어도 5 - 숫자 표시", slot.blockText.gameObject.activeSelf);
        Check("E. 방어도 5 - 글자 \"5\"", slot.blockText.text == "5");
    }

    // ---------------------------------------------------------------
    // F. 선택 테두리와 이름 줄 (6)
    // ---------------------------------------------------------------
    private void TestSelectAndName(UITheme theme)
    {
        EnemySlotUI slot = MakeSlot(theme);
        EnemyController enemy = MakeEnemy(MakeData("슬라임", EnemyActionType.Attack, 5, null), "Select");

        slot.Show(enemy, 1, true);
        Check("F. 선택 → 테두리 켜짐", slot.selectBorder.activeSelf);
        Check("F. 선택돼도 바탕은 panel 색 (금색 아님)", NearColor(slot.background.color, UITheme.WithAlpha(theme.panel, slot.backgroundAlpha)));
        slot.Show(enemy, 1, false);
        Check("F. 선택 아님 → 테두리 꺼짐", !slot.selectBorder.activeSelf);

        Check("F. 번호 글자 \"1번\"", slot.numberText.text == "1번");
        Check("F. 이름 글자 = 이름만 \"슬라임\"", slot.titleText.text == "슬라임");
        Check("F. 번호 글자가 이름보다 작음", slot.numberText.fontSize < slot.titleText.fontSize);
    }

    // ---------------------------------------------------------------
    // G. 빈 칸 (2)
    // ---------------------------------------------------------------
    private void TestEmpty(UITheme theme)
    {
        EnemySlotUI slot = MakeSlot(theme);
        EnemyController enemy = MakeEnemy(MakeData("빈 칸", EnemyActionType.Attack, 5, null), "Empty");
        slot.ShowEmpty();
        Check("G. ShowEmpty → content 꺼짐", !slot.content.activeSelf);
        slot.Show(enemy, 2, false);
        Check("G. 다시 Show → content 켜짐", slot.content.activeSelf);
    }

    // ---------------------------------------------------------------
    // H. 테마 없음 (2)
    // ---------------------------------------------------------------
    private void TestNullTheme()
    {
        EnemySlotUI slot = null;
        Check("H. 테마 null - Build 예외 없음", NoException(() => slot = MakeSlot(null)));
        EnemyController enemy = MakeEnemy(MakeData("테마 없음", EnemyActionType.Defend, 4, null), "NullTheme");
        Check("H. 테마 null - Show 예외 없음", slot != null && NoException(() => slot.Show(enemy, 1, true)));
    }

    // ---------------------------------------------------------------
    // 임시 오브젝트 만들기
    // ---------------------------------------------------------------
    private UITheme MakeTheme()
    {
        UITheme theme = ScriptableObject.CreateInstance<UITheme>();
        theme.hideFlags = HideFlags.DontSave;
        temps.Add(theme);
        theme.intentAttack = MakeSprite("Test_IntentAttack");
        theme.intentDefend = MakeSprite("Test_IntentDefend");
        theme.intentSelfBuff = MakeSprite("Test_IntentSelfBuff");
        theme.intentAllyBuff = MakeSprite("Test_IntentAllyBuff");
        theme.intentAllyHeal = MakeSprite("Test_IntentAllyHeal");
        theme.magicCircle = MakeSprite("Test_MagicCircle");
        theme.typeIconDefend = MakeSprite("Test_TypeIconDefend");
        return theme;
    }

    private Sprite MakeSprite(string name)
    {
        Texture2D texture = new Texture2D(4, 4);
        texture.hideFlags = HideFlags.DontSave;
        temps.Add(texture);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
        sprite.name = name;
        sprite.hideFlags = HideFlags.DontSave;
        temps.Add(sprite);
        return sprite;
    }

    private EnemySlotUI MakeSlot(UITheme theme)
    {
        GameObject obj = new GameObject("EnemySlotTest_Slot", typeof(RectTransform), typeof(Image));
        obj.hideFlags = HideFlags.DontSave;
        temps.Add(obj);
        EnemySlotUI slot = obj.AddComponent<EnemySlotUI>();
        slot.Build(theme);
        return slot;
    }

    // 행동 하나만 반복하는 임시 적 데이터
    private EnemyData MakeData(string enemyName, EnemyActionType type, int value, Sprite portrait)
    {
        EnemyData data = ScriptableObject.CreateInstance<EnemyData>();
        data.hideFlags = HideFlags.DontSave;
        data.enemyName = enemyName;
        data.maxHp = TestMaxHp;
        data.portrait = portrait;
        EnemyActionData action = new EnemyActionData();
        action.type = type;
        action.value = value;
        data.actionPattern = new List<EnemyActionData> { action };
        temps.Add(data);
        return data;
    }

    private EnemyController MakeEnemy(EnemyData data, string label)
    {
        GameObject obj = new GameObject("EnemySlotTest_Enemy_" + label);
        obj.hideFlags = HideFlags.HideAndDontSave;
        temps.Add(obj);
        EnemyController enemy = obj.AddComponent<EnemyController>();
        enemy.data = data;
        enemy.InitBattle();
        enemy.combatant.displayName = label;
        return enemy;
    }

    // 주어진 순서(= 왼쪽부터)의 리스트를 모두에게 아군 목록으로 넣어 준다. (EnemyBuffTest와 같은 방식)
    private static void SetAllies(params EnemyController[] order)
    {
        List<EnemyController> list = new List<EnemyController>(order);
        foreach (EnemyController enemy in order)
        {
            enemy.allies = list;
        }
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
    private static bool NoException(System.Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[EnemySlotTest] 예외: " + e);
            return false;
        }
    }

    private static bool Near(float a, float b)
    {
        return Mathf.Abs(a - b) < 0.01f;
    }

    private static bool NearColor(Color a, Color b)
    {
        return Near(a.r, b.r) && Near(a.g, b.g) && Near(a.b, b.b) && Near(a.a, b.a);
    }

    private void Check(string name, bool condition)
    {
        if (condition)
        {
            pass++;
            Debug.Log("[EnemySlotTest] PASS " + name);
        }
        else
        {
            fail++;
            Debug.LogError("[EnemySlotTest] FAIL " + name);
        }
    }
}
