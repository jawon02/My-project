using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 10 손패 보완 자동 테스트: 손패 배치 계산(HandLayout)과 손패 칸의 호버 확대(CardSlotUI).
/// 사용법: 아무 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test. 결과는 콘솔에 나온다.
/// - 칸·카드는 모두 코드로 임시로 만들고, 끝나면 지운다. (씬과 에셋은 건드리지 않는다)
/// - A: 겹치기 간격 15 / B: 호버 배율 9 / C: 좌우 보정 4 / D: 10장 호버 20 / E: 에너지 부족 5 / F: 5장(겹침 없음) 2
/// </summary>
public class HandLayoutTest : MonoBehaviour
{
    private const int ExpectedPass = 55;

    // 기준 1920×1080: 손패 영역 1420.8 × 399.6, 아래 끝 y = 21.6
    private const float AreaWidth = 1420.8f;
    private const float AreaHeight = 399.6f;
    private const float AreaBottom = 21.6f;
    private const float Spacing = 10f;
    private const float CardWidth = 250f;
    private const float CardHeight = 375f;
    private const float Guard1 = 442.8f;   // 1단계 보호선 (전투 영역 아래 끝 0.41)
    private const float Guard2 = 507.6f;   // 2단계 보호선 (전투 영역 아래 끝 0.47)
    private const float Margin = 8f;
    private const float MaxScale = 1.45f;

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
            TestStep();
            TestHoverScale();
            TestClamp();
            TestHoverTenCards();
            TestUnaffordable();
            TestFiveCards();
        }
        catch (System.Exception e)
        {
            fail++;
            Debug.LogError("[HandLayoutTest] 예외로 중단: " + e);
        }
        finally
        {
            Cleanup();
        }
        string result = "[HandLayoutTest] 결과: PASS " + pass + " / FAIL " + fail + " (기대 PASS " + ExpectedPass + " / FAIL 0)";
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
    // A. 겹치기 간격
    // ---------------------------------------------------------------

    private void TestStep()
    {
        Check("A1 1장 step = 0", Near(Step(1), 0f));
        Check("A2 5장 step = 260 (겹치지 않음)", Near(Step(5), 260f));
        Check("A3 8장 step ≈ 167.26 (겹침)", Near(Step(8), 167.257f));
        Check("A4 10장 step ≈ 130.09 (겹침)", Near(Step(10), 130.089f));

        int[] counts = { 1, 5, 8, 10 };
        foreach (int n in counts)
        {
            float step = Step(n);
            float left = HandLayout.CalcFirstCardLeft(n, AreaWidth, CardWidth, step);
            float right = AreaWidth - (left + step * (n - 1) + CardWidth);
            Check("A5 " + n + "장 영역 안 + 좌우 대칭 (step " + step.ToString("0.0") + ", 양옆 " + left.ToString("0.0") + ")",
                left >= -0.01f && Near(left, right));
        }

        Check("A6 5장 전체 폭 = 1290", Near(CardWidth + Step(5) * 4, 1290f));
        Check("A7 10장 첫 카드 보이는 폭 = step", Near(HandLayout.CalcVisibleWidth(0, 10, CardWidth, Step(10)), Step(10)));
        Check("A8 10장 맨 오른쪽 카드 보이는 폭 = 250", Near(HandLayout.CalcVisibleWidth(9, 10, CardWidth, Step(10)), CardWidth));
        Check("A9 5장 첫 카드 보이는 폭 = 250", Near(HandLayout.CalcVisibleWidth(0, 5, CardWidth, Step(5)), CardWidth));
        Check("A10 0장 step = 0 (예외 없음)", Near(Step(0), 0f));
        Check("A11 기준 영역에서 카드 폭 250 유지",
            Near(CardFaceUI.CalcHandCardWidth(1, AreaWidth, 0f, CardWidth, AreaHeight - 24f), CardWidth));
        Check("A12 영역 폭 200 → 카드 폭 200으로 축소",
            Near(CardFaceUI.CalcHandCardWidth(1, 200f, 0f, CardWidth, AreaHeight - 24f), 200f));
    }

    private static float Step(int count)
    {
        return HandLayout.CalcHandStep(count, AreaWidth, CardWidth, Spacing);
    }

    // ---------------------------------------------------------------
    // B. 호버 배율
    // ---------------------------------------------------------------

    private void TestHoverScale()
    {
        CheckScale("B1", Guard1, 230f, 1.1977f);
        CheckScale("B2", Guard1, 240f, 1.1478f);
        CheckScale("B3", Guard1, 250f, 1.1019f);
        CheckScale("B4", Guard2, 230f, 1.3855f);
        CheckScale("B5", Guard2, 240f, 1.3278f);
        CheckScale("B6", Guard2, 250f, 1.2747f);
        CheckScale("B7 상한", 2000f, 250f, MaxScale);
        CheckScale("B8 하한", 300f, 250f, 1f);
        CheckScale("B9 보호선 없음", float.PositiveInfinity, 250f, MaxScale);
    }

    private void CheckScale(string name, float guard, float width, float expected)
    {
        float scale = HandLayout.CalcHoverScale(AreaBottom, CardFaceUI.CardHeightFor(width), guard, Margin, MaxScale);
        Check(name + " 보호선 " + guard + ", 폭 " + width + " → 배율 " + scale.ToString("0.000"), Mathf.Abs(scale - expected) < 0.001f);
    }

    // ---------------------------------------------------------------
    // C. 좌우 보정
    // ---------------------------------------------------------------

    private void TestClamp()
    {
        Check("C1 왼쪽 끝 → 안쪽으로", Near(HandLayout.ClampHoverCenterX(125f, 300f, 0f, AreaWidth), 150f));
        Check("C2 오른쪽 끝 → 안쪽으로", Near(HandLayout.ClampHoverCenterX(1295.8f, 300f, 0f, AreaWidth), 1270.8f));
        Check("C3 가운데는 그대로", Near(HandLayout.ClampHoverCenterX(700f, 300f, 0f, AreaWidth), 700f));
        Check("C4 영역보다 넓으면 영역 가운데", Near(HandLayout.ClampHoverCenterX(100f, 2000f, 0f, AreaWidth), 710.4f));
    }

    // ---------------------------------------------------------------
    // D. 10장 (겹침) 호버
    // ---------------------------------------------------------------

    private void TestHoverTenCards()
    {
        CardSlotUI[] slots = MakeHand(10);
        float step = Step(10);
        float scale = HandLayout.CalcHoverScale(AreaBottom, CardHeight, Guard1, Margin, MaxScale);
        float baseFaceScale = CardWidth / CardFaceUI.BaseWidth;

        Check("D1 첫 카드 표식 = 보이는 폭의 가운데", Near(slots[0].keyText.rectTransform.anchoredPosition.x, (step - CardWidth) / 2f));
        Check("D2 맨 오른쪽 카드 표식 = 카드 가운데", Near(slots[9].keyText.rectTransform.anchoredPosition.x, 0f));

        // 3번째 카드에 호버
        CardSlotUI slot = slots[2];
        RectTransform rect = (RectTransform)slot.transform;
        RectTransform faceRect = (RectTransform)slot.face.transform;
        Vector2 sizeBefore = rect.sizeDelta;
        Vector2 positionBefore = rect.anchoredPosition;
        slot.OnPointerEnter(null);
        Vector4 padding = slot.hitArea.raycastPadding;

        Check("D3 호버 → 맨 앞에 그려짐", slot.IsHovered && slot.transform.GetSiblingIndex() == 9);
        Check("D4 카드 그림 확대", Near(faceRect.localScale.x, baseFaceScale * scale));
        float faceBottom = CardHeight / 2f + faceRect.anchoredPosition.y - CardFaceUI.BaseHeight * faceRect.localScale.y / 2f;
        Check("D5 확대해도 아래 끝은 제자리", Near(faceBottom, 0f));
        Check("D6 호버 감지 가로 폭 = 띠 폭", Near(CardWidth - padding.x - padding.z, step));
        Check("D7 호버 감지 위 끝 = 확대 그림 위 끝", Near(CardHeight - padding.w, CardHeight * scale));
        float left = positionBefore.x - CardWidth / 2f;
        Check("D8 띠에서 위로 따라가도 감지", Hits(slot, left + step / 2f, CardHeight * scale - 2f));
        Check("D9 옆 카드의 띠는 덮지 않음", !Hits(slot, left + step + 2f, 200f) && !Hits(slot, left - 2f, 200f));
        Check("D10 칸 크기·위치·번호는 그대로", rect.sizeDelta == sizeBefore && rect.anchoredPosition == positionBefore && slot.slotIndex == 2);

        slot.OnPointerExit(null);
        Check("D11 해제 → 그리는 순서 = 칸 번호", !slot.IsHovered && IsInSlotOrder(slots));
        Check("D12 해제 → 감지 영역 복구", slot.hitArea.raycastPadding == Vector4.zero);
        Check("D13 해제 → 그림 크기·위치 복구", Near(faceRect.localScale.x, baseFaceScale) && faceRect.anchoredPosition == Vector2.zero);

        // 양 끝 카드
        slots[0].OnPointerEnter(null);
        Check("D14 왼쪽 끝 카드 확대가 영역 안", GetFaceLeft(slots[0]) >= -0.01f);
        slots[0].OnPointerExit(null);
        slots[9].OnPointerEnter(null);
        Check("D15 오른쪽 끝 카드 확대가 영역 안", GetFaceLeft(slots[9]) + CardWidth * scale <= AreaWidth + 0.01f);
        Check("D16 맨 오른쪽 카드 감지 폭 = 카드 폭", Near(CardWidth - slots[9].hitArea.raycastPadding.z, CardWidth));
        slots[9].OnPointerExit(null);

        // 마우스로 훑기: 실제 Unity 판정 함수로 "맨 위에 있는 칸"을 찾아 Enter/Exit를 보낸다
        Check("D17 왼쪽 → 오른쪽: 10장을 건너뛰지 않고 차례로", Sweep(slots, true) == "0123456789");
        Check("D18 오른쪽 → 왼쪽: 10장을 건너뛰지 않고 차례로", Sweep(slots, false) == "9876543210");

        // 카드 사용 후
        slots[5].OnPointerEnter(null);
        slots[5].ClearHover();
        slots[5].OnPointerMove(null);
        Check("D19 해제 후 같은 칸에서 움직이면 다시 확대", slots[5].IsHovered);
        slots[5].Hide();
        Check("D20 호버 중 숨기면 해제 + 순서 복구", !slots[5].IsHovered && !slots[5].gameObject.activeSelf && IsInSlotOrder(slots));
    }

    // 손패 높이 200 지점을 1px씩 지나가며 호버된 칸 번호를 차례로 적는다
    private static string Sweep(CardSlotUI[] slots, bool leftToRight)
    {
        string visited = "";
        CardSlotUI current = null;
        Transform area = slots[0].transform.parent;
        for (int i = 1; i < (int)AreaWidth; i++)
        {
            float x = leftToRight ? i : AreaWidth - i;
            CardSlotUI top = null;
            for (int child = area.childCount - 1; child >= 0 && top == null; child--)   // 나중 형제 = 위에 그려짐
            {
                CardSlotUI candidate = area.GetChild(child).GetComponent<CardSlotUI>();
                if (Hits(candidate, x, 200f))
                {
                    top = candidate;
                }
            }
            if (top == current)
            {
                continue;
            }
            if (current != null)
            {
                current.OnPointerExit(null);
            }
            if (top != null)
            {
                top.OnPointerEnter(null);
                visited += top.slotIndex;
            }
            current = top;
        }
        if (current != null)
        {
            current.OnPointerExit(null);
        }
        return visited;
    }

    // GraphicRaycaster가 쓰는 것과 같은 판정 (raycastPadding 포함). 테스트 손패의 왼쪽 아래 = (0, 0)
    private static bool Hits(CardSlotUI slot, float x, float y)
    {
        return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)slot.transform, new Vector2(x, y), null, slot.hitArea.raycastPadding);
    }

    private static float GetFaceLeft(CardSlotUI slot)
    {
        RectTransform faceRect = (RectTransform)slot.face.transform;
        float centerX = ((RectTransform)slot.transform).anchoredPosition.x + faceRect.anchoredPosition.x;
        return centerX - CardFaceUI.BaseWidth * faceRect.localScale.x / 2f;
    }

    private static bool IsInSlotOrder(CardSlotUI[] slots)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].transform.GetSiblingIndex() != i)
            {
                return false;
            }
        }
        return true;
    }

    // ---------------------------------------------------------------
    // E. 에너지 부족 표시
    // ---------------------------------------------------------------

    private void TestUnaffordable()
    {
        CardSlotUI slot = MakeHand(2)[0];
        CardInstance card = new CardInstance(MakeCard("테스트 A"));
        CardInstance otherCard = new CardInstance(MakeCard("테스트 B"));

        slot.Show(card, 0, false, null);
        Check("E1 에너지 부족 → 흐림 0.4 + 불투명 판 켜짐", Near(slot.canvasGroup.alpha, 0.4f) && slot.dimBacking.gameObject.activeSelf);
        slot.OnPointerEnter(null);
        slot.Show(card, 0, false, null);
        Check("E2 호버 중에도 흐림 유지", slot.IsHovered && Near(slot.canvasGroup.alpha, 0.4f));
        Check("E3 불투명 판이 그림과 같이 확대", slot.dimBacking.rectTransform.localScale == slot.face.transform.localScale
            && slot.dimBacking.rectTransform.anchoredPosition == ((RectTransform)slot.face.transform).anchoredPosition);
        slot.Show(card, 0, true, null);
        Check("E4 에너지 충분 → 흐림 없음 + 판 꺼짐", Near(slot.canvasGroup.alpha, 1f) && !slot.dimBacking.gameObject.activeSelf);
        slot.Show(otherCard, 0, true, null);
        Check("E5 칸의 카드가 바뀌면 호버 해제", !slot.IsHovered);
    }

    // ---------------------------------------------------------------
    // F. 5장 (겹치지 않음)
    // ---------------------------------------------------------------

    private void TestFiveCards()
    {
        CardSlotUI[] slots = MakeHand(5);
        bool centered = true;
        foreach (CardSlotUI slot in slots)
        {
            centered = centered && Near(slot.keyText.rectTransform.anchoredPosition.x, 0f);
        }
        Check("F1 겹치지 않으면 표식 = 카드 가운데", centered);
        slots[1].OnPointerEnter(null);
        Check("F2 겹치지 않으면 감지 폭 = 카드 폭", Near(CardWidth - slots[1].hitArea.raycastPadding.z, CardWidth));
    }

    // ---------------------------------------------------------------
    // 임시 오브젝트
    // ---------------------------------------------------------------

    // 손패 영역과 칸 count개를 만들고, BattleUI와 같은 계산으로 배치한다
    private CardSlotUI[] MakeHand(int count)
    {
        GameObject areaObj = new GameObject("HandLayoutTest_Area", typeof(RectTransform));
        areaObj.hideFlags = HideFlags.DontSave;
        temps.Add(areaObj);
        RectTransform area = (RectTransform)areaObj.transform;
        area.pivot = Vector2.zero;
        area.sizeDelta = new Vector2(AreaWidth, AreaHeight);
        area.position = Vector3.zero;

        float step = Step(count);
        float firstLeft = HandLayout.CalcFirstCardLeft(count, AreaWidth, CardWidth, step);
        CardSlotUI[] slots = new CardSlotUI[count];
        for (int i = 0; i < count; i++)
        {
            GameObject slotObj = MakeChild(area, "Slot_" + i);
            CardSlotUI slot = slotObj.AddComponent<CardSlotUI>();
            slot.slotIndex = i;
            slot.hitArea = slotObj.AddComponent<Image>();
            slot.canvasGroup = slotObj.AddComponent<CanvasGroup>();
            slot.keyText = MakeChild(slotObj.transform, "Key").AddComponent<TextMeshProUGUI>();
            slot.dimBacking = MakeChild(slotObj.transform, "DimBacking").AddComponent<Image>();
            slot.dimBacking.gameObject.SetActive(false);
            slot.face = MakeChild(slotObj.transform, "Face").AddComponent<CardFaceUI>();
            slot.face.Build(null);

            slot.SetHandPosition(firstLeft + step * i, CardWidth, HandLayout.CalcVisibleWidth(i, count, CardWidth, step));
            slot.SetHoverLimits(0f, AreaWidth, Guard1 - AreaBottom, Margin, MaxScale);   // 손패 영역 아래 끝 = 0인 좌표
            slots[i] = slot;
        }
        return slots;
    }

    private static GameObject MakeChild(Transform parent, string name)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.hideFlags = HideFlags.DontSave;
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private CardData MakeCard(string cardName)
    {
        CardData data = ScriptableObject.CreateInstance<CardData>();
        data.hideFlags = HideFlags.DontSave;
        data.cardName = cardName;
        data.cost = 1;
        data.type = CardType.Attack;
        data.targetType = TargetType.SingleEnemy;
        data.value = 6;
        data.upgradedValue = 9;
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
            Debug.Log("[HandLayoutTest] PASS " + name);
        }
        else
        {
            fail++;
            Debug.LogError("[HandLayoutTest] FAIL " + name);
        }
    }
}
