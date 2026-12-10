using UnityEngine;

/// <summary>
/// 손패 배치 계산 모음 (Phase 10 손패 보완). 숫자만 받아서 숫자를 돌려주는 함수들이라 테스트하기 쉽다.
/// 오브젝트를 만들거나 움직이지 않는다. 실제 배치는 BattleUI와 CardSlotUI가 한다.
/// - 카드가 적으면 간격을 두고 나란히, 많으면 카드 크기는 그대로 두고 겹친다.
/// - "step" = 한 카드의 왼쪽 끝에서 다음 카드의 왼쪽 끝까지 거리
/// </summary>
public static class HandLayout
{
    /// <summary>
    /// 카드와 카드 사이의 이동 거리(step).
    /// 자리가 넉넉하면 카드 폭 + 간격, 모자라면 마지막 카드가 영역 끝에 딱 맞도록 줄인다 (= 겹친다).
    /// </summary>
    public static float CalcHandStep(int count, float areaWidth, float cardWidth, float baseSpacing)
    {
        if (count <= 1)
        {
            return 0f;
        }
        float fit = (areaWidth - cardWidth) / (count - 1);
        return Mathf.Max(0f, Mathf.Min(cardWidth + baseSpacing, fit));
    }

    /// <summary>첫 카드의 왼쪽 끝 x (영역 왼쪽 끝 = 0). 손패 전체가 영역 가운데에 온다.</summary>
    public static float CalcFirstCardLeft(int count, float areaWidth, float cardWidth, float step)
    {
        float totalWidth = cardWidth + step * Mathf.Max(0, count - 1);
        return (areaWidth - totalWidth) / 2f;
    }

    /// <summary>
    /// 카드에서 옆 카드에 가려지지 않고 보이는 폭 (왼쪽부터).
    /// 오른쪽 카드가 위에 그려지므로, 겹치면 왼쪽 step만큼만 보인다. 맨 오른쪽 카드는 항상 전체가 보인다.
    /// </summary>
    public static float CalcVisibleWidth(int index, int count, float cardWidth, float step)
    {
        if (index >= count - 1)
        {
            return cardWidth;
        }
        return Mathf.Min(cardWidth, step);
    }

    /// <summary>
    /// 호버 확대 배율. 아래 끝은 그대로 두고 위로 커질 때, 위 끝이 (보호선 − 여백)을 넘지 않는 가장 큰 배율.
    /// 보호선 = 가리면 안 되는 정보(플레이어 상태창, 적 칸)의 아래 끝. 결과는 1.0 ~ maxScale.
    /// </summary>
    public static float CalcHoverScale(float cardBottom, float cardHeight, float guardLine, float margin, float maxScale)
    {
        if (cardHeight <= 0f)
        {
            return 1f;
        }
        float fit = (guardLine - margin - cardBottom) / cardHeight;
        return Mathf.Max(1f, Mathf.Min(maxScale, fit));
    }

    /// <summary>확대한 카드가 minX ~ maxX 밖으로 나가지 않도록 가운데 x를 안쪽으로 옮긴다.</summary>
    public static float ClampHoverCenterX(float centerX, float enlargedWidth, float minX, float maxX)
    {
        if (enlargedWidth >= maxX - minX)
        {
            return (minX + maxX) / 2f;   // 영역보다 넓으면 가운데에 둔다
        }
        float half = enlargedWidth / 2f;
        return Mathf.Clamp(centerX, minX + half, maxX - half);
    }
}
