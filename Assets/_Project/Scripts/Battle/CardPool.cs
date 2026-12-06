using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 카드 풀 (Phase 7-B): 카드 보상 후보를 뽑을 카드 목록만 담는 ScriptableObject.
/// 등급은 따로 적지 않는다. 각 카드의 rarity(CardData)를 그대로 쓴다.
/// 정식 풀(Data/Pools/StandardCardPool)과 테스트 풀은 같은 클래스로 에셋만 따로 만든다.
///
/// Project 창 우클릭 → Create → Game → Card Pool 로 만들 수 있다.
/// </summary>
[CreateAssetMenu(menuName = "Game/Card Pool", fileName = "NewCardPool")]
public class CardPool : ScriptableObject
{
    public List<CardData> cards = new List<CardData>();   // 보상 후보가 될 카드들 (같은 카드는 한 번만 넣는다)
}
