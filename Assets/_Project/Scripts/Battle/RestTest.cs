using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Phase 8-A 자동 테스트: 휴식 (RunManager의 Resting 상태, RestHeal, RestUpgrade).
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 방법: 카드·카드 풀·RunManager를 테스트 안에서 임시로 만들고 끝나면 지운다. (씬·에셋은 바뀌지 않는다)
///       승리는 CardRewardTest와 같은 실제 경로(임시 처치 카드를 손패에 넣고 PlayCard)로 만든다.
///       끝나면 새 런(StartRun + StartBattle)으로 되돌려서 지운 임시 카드가 덱에 남지 않게 한다.
///
/// 전제: CombatManager의 Enemies 리스트에 적 2마리, 시작 덱에 강화 가능한 카드가 있음 (기존 테스트와 같은 구성)
/// 기대 결과: PASS 97 / FAIL 0
///  (A 9 / B 12 / C 4 / D 12 / E 3 / F 11 / G 2 / H 5 / I 15 / J 10 / K 6 / L 2 / M 4 / N 2)
/// </summary>
public class RestTest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private int passCount = 0;
    private int failCount = 0;

    private CardData killer;   // 적 처치용 임시 카드 (0코스트 단일 공격 99, 강화 불가)
    private RunManager run;
    private readonly List<Object> tempObjects = new List<Object>();   // 끝나고 지울 임시 카드·풀

    [ContextMenu("Run Auto Test")]
    public void RunAutoTest()
    {
        if (!FindReferences())
        {
            return;
        }

        passCount = 0;
        failCount = 0;
        tempObjects.Clear();
        Debug.Log("===== Phase 8-A 휴식 자동 테스트 시작 =====");

        CombatManager c = combat;
        CardManager cm = c.cardManager;

        killer = MakeCard("테스트처치", 99, 99);
        CardData restCard = MakeCard("휴식타격", 6, 9);   // 강화 확인용 (6 → 9)

        // 보상 후보용 임시 카드 (보상 선택이 실제로 카드를 넣을 수 있게)
        List<CardData> poolCards = new List<CardData>();
        poolCards.Add(MakeCard("보상카드1", 5, 8));
        poolCards.Add(MakeCard("보상카드2", 5, 8));
        poolCards.Add(MakeCard("보상카드3", 5, 8));

        // 임시 RunManager (자동 시작은 끈다)
        run = gameObject.AddComponent<RunManager>();
        run.startOnPlay = false;
        run.combat = c;
        run.rewardPool = MakePool(poolCards);
        run.rewardSeed = 7;
        run.rewardCount = 3;

        // ===== A. restAfterBattle 0 → 기존 흐름 그대로 (휴식 없음) =====
        Debug.Log("--- A. 휴식 0: 기존 흐름 ---");
        NewRun(0, 3);
        WinAndCheck();
        CheckBool("A1 전투 1 승리 → BattleWon", run.runState == RunState.BattleWon, true);
        CheckBool("A2 건너뛰기 성공", run.SkipReward(), true);
        CheckBool("A3 바로 전투 (InBattle)", run.runState == RunState.InBattle, true);
        Check("A4 전투 번호 2", run.currentBattle, 2);
        WinAndCheck();
        CheckBool("A5 전투 2 승리 → BattleWon (휴식 아님)", run.runState == RunState.BattleWon, true);
        CheckBool("A6 보상 선택 성공", run.ChooseReward(0), true);
        CheckBool("A7 바로 전투 (InBattle)", run.runState == RunState.InBattle, true);
        Check("A8 전투 번호 3", run.currentBattle, 3);
        WinAndCheck();
        CheckBool("A9 전투 3 승리 → Cleared", run.runState == RunState.Cleared, true);

        // ===== B. 휴식 2: 보상 선택 뒤 Resting =====
        Debug.Log("--- B. 보상 선택 → 휴식 ---");
        NewRun(2, 3);
        CheckBool("B1 전투 중 RestHeal 무시", run.RestHeal(), false);
        CheckBool("B2 전투 중 RestUpgrade 무시", run.RestUpgrade(cm.runDeck[0]), false);
        CheckBool("B3 상태 InBattle 그대로", run.runState == RunState.InBattle, true);
        WinAndCheck();
        run.SkipReward();
        WinAndCheck();
        CheckBool("B4 보상 대기 중 RestHeal 무시", run.RestHeal(), false);
        CheckBool("B5 보상 대기 중 RestUpgrade 무시", run.RestUpgrade(cm.runDeck[0]), false);
        CheckBool("B6 상태 BattleWon 그대로", run.runState == RunState.BattleWon, true);
        string chosenName = run.currentRewardOffer.Count > 0 ? run.currentRewardOffer[0].cardName : "(후보 없음)";
        int deckBefore = cm.runDeck.Count;
        CheckBool("B7 보상 선택 성공 (true)", run.ChooseReward(0), true);
        CheckBool("B8 전투 대신 Resting", run.runState == RunState.Resting, true);
        Check("B9 전투 번호 2 유지", run.currentBattle, 2);
        Check("B10 보상 후보 비움", run.currentRewardOffer.Count, 0);
        Check("B11 고른 카드가 덱에 들어감", cm.runDeck.Count, deckBefore + 1);
        CheckBool("B12 획득 로그가 즉시 남음", LogHas(chosenName + " 획득"), true);

        // ===== C. 휴식 2: 보상 건너뛰기 뒤에도 Resting =====
        Debug.Log("--- C. 보상 건너뛰기 → 휴식 ---");
        NewRun(2, 3);
        WinAndCheck();
        run.SkipReward();
        WinAndCheck();
        CheckBool("C1 건너뛰기 성공 (true)", run.SkipReward(), true);
        CheckBool("C2 전투 대신 Resting", run.runState == RunState.Resting, true);
        Check("C3 전투 번호 2 유지", run.currentBattle, 2);
        CheckBool("C4 건너뛰기 로그가 즉시 남음", LogHas("보상을 건너뛰었다"), true);

        // ===== D. Resting에서 다른 길로 넘어가기 무시 (C에 이어서) =====
        Debug.Log("--- D. 휴식 우회 무시 ---");
        CheckBool("D1 Resting에서 ChooseReward 무시", run.ChooseReward(0), false);
        CheckBool("D2 Resting에서 SkipReward 무시", run.SkipReward(), false);
        CheckBool("D3 Resting에서 StartNextBattle 무시", run.StartNextBattle(), false);
        run.CheckBattleResult();
        CheckBool("D4 CheckBattleResult 뒤에도 Resting", run.runState == RunState.Resting, true);
        Check("D5 전투 번호 2 그대로", run.currentBattle, 2);
        // 전투 입력: CombatManager는 고치지 않는다. 처리되면 FAIL로 보고만 한다
        if (cm.hand.Count == 0)
        {
            cm.hand.Add(new CardInstance(killer));   // 0번 카드가 있어야 "입력이 무시됨"을 제대로 확인할 수 있다
        }
        int handBefore = cm.hand.Count;
        int enemyHpBefore = EnemyHpSum();
        CheckBool("D6 Resting에서 InputEndTurn 무시", c.InputEndTurn(), false);
        CheckBool("D7 Resting에서 InputPlayCard(0) 무시", c.InputPlayCard(0), false);
        Check("D8 손패 수 그대로", cm.hand.Count, handBefore);
        Check("D9 적 체력 합 그대로", EnemyHpSum(), enemyHpBefore);
        Check("D10 전투 번호 그대로", run.currentBattle, 2);
        CheckBool("D11 Resting 그대로", run.runState == RunState.Resting, true);
        CheckBool("D12 전투 상태 Victory 그대로 (턴 진행 없음)", c.state == BattleState.Victory, true);

        // ===== E. 회복량 계산 (Resting 그대로) =====
        Debug.Log("--- E. 회복량 ---");
        SetHp(40);
        Check("E1 최대 70, 현재 40 → 회복량 21", run.GetRestHealAmount(), 21);
        SetHp(60);
        Check("E2 현재 60 → 10 (최대 체력 초과 없음)", run.GetRestHealAmount(), 10);
        SetHp(70);
        Check("E3 현재 70 → 0", run.GetRestHealAmount(), 0);

        // ===== F. 회복 선택 → 전투 3 =====
        Debug.Log("--- F. 회복 선택 ---");
        SetHp(40);
        CheckBool("F1 RestHeal 성공", run.RestHeal(), true);
        Check("F2 체력 61", c.player.combatant.currentHp, 61);
        CheckBool("F3 InBattle", run.runState == RunState.InBattle, true);
        Check("F4 전투 번호 3", run.currentBattle, 3);
        CheckBool("F5 휴식 로그가 전투 3 시작 뒤에도 남음", LogHas("휴식: 체력 21 회복 (61/70)"), true);
        CheckBool("F6 시작 프레임 턴 종료 입력 무시", c.InputEndTurn(), false);
        CheckBool("F7 플레이어 턴 유지", c.state == BattleState.PlayerTurn, true);
        CheckBool("F8 두 번째 RestHeal 무시", run.RestHeal(), false);
        CheckBool("F9 두 번째 RestUpgrade 무시", run.RestUpgrade(cm.runDeck[0]), false);
        Check("F10 전투 번호 3 그대로 (한 번만 증가)", run.currentBattle, 3);
        Check("F11 체력 61 그대로", c.player.combatant.currentHp, 61);

        // ===== G. 전투 3 승리 → 런 클리어 =====
        Debug.Log("--- G. 런 클리어 ---");
        WinAndCheck();
        CheckBool("G1 전투 3 승리 → Cleared", run.runState == RunState.Cleared, true);
        CheckBool("G2 Cleared에서 RestHeal 무시", run.RestHeal(), false);

        // ===== H. 체력이 가득 찬 상태에서 회복 =====
        Debug.Log("--- H. 가득 찬 체력 ---");
        NewRun(2, 3);
        GoToRest();
        SetHp(70);
        Check("H1 회복량 0", run.GetRestHealAmount(), 0);
        CheckBool("H2 그래도 RestHeal 선택 가능", run.RestHeal(), true);
        Check("H3 체력 70 (초과 없음)", c.player.combatant.currentHp, 70);
        CheckBool("H4 InBattle", run.runState == RunState.InBattle, true);
        CheckBool("H5 '가득 참' 로그", LogHas("휴식: 체력이 가득 참 (70/70)"), true);

        // ===== I. 같은 카드 2장 중 1장만 강화 =====
        Debug.Log("--- I. 카드 강화 ---");
        NewRun(2, 3);
        cm.AddCardToRunDeck(restCard);
        cm.AddCardToRunDeck(restCard);
        CardInstance a = cm.runDeck[cm.runDeck.Count - 2];
        CardInstance b = cm.runDeck[cm.runDeck.Count - 1];
        GoToRest();
        List<CardInstance> candidates = run.GetRestUpgradeCandidates();
        CheckBool("I1 CanRestUpgrade true", run.CanRestUpgrade(), true);
        CheckBool("I2 후보에 첫 번째 휴식타격 포함", candidates.Contains(a), true);
        CheckBool("I3 후보에 두 번째 휴식타격 포함", candidates.Contains(b), true);
        CheckBool("I4 RestUpgrade(첫 번째) 성공", run.RestUpgrade(a), true);
        Check("I5 고른 카드 수치 9", a.Value, 9);
        CheckBool("I6 고른 카드 강화됨", a.isUpgraded, true);
        Check("I7 다른 같은 카드 수치 6", b.Value, 6);
        CheckBool("I8 다른 같은 카드 강화 안 됨", b.isUpgraded, false);
        Check("I9 CardData.value 불변", restCard.value, 6);
        Check("I10 CardData.upgradedValue 불변", restCard.upgradedValue, 9);
        CheckBool("I11 InBattle", run.runState == RunState.InBattle, true);
        Check("I12 전투 번호 3", run.currentBattle, 3);
        CheckBool("I13 강화 로그", LogHas("휴식: 휴식타격 강화 (6 → 9)"), true);
        CheckBool("I14 두 번째 RestUpgrade 무시", run.RestUpgrade(b), false);
        Check("I15 다른 카드 수치 6 그대로", b.Value, 6);

        // ===== J. 강화 거부 (상태는 Resting 유지, 다시 고를 수 있음) =====
        Debug.Log("--- J. 강화 거부 ---");
        NewRun(2, 3);
        cm.AddCardToRunDeck(restCard);
        CardInstance already = cm.runDeck[cm.runDeck.Count - 1];
        cm.UpgradeCard(already);                              // 미리 강화해 둔 카드
        CardInstance outside = new CardInstance(restCard);    // 런 덱에 없는 카드
        GoToRest();
        CheckBool("J1 null 거부", run.RestUpgrade(null), false);
        CheckBool("J2 이미 강화된 카드 거부", run.RestUpgrade(already), false);
        CheckBool("J3 런 덱에 없는 카드 거부", run.RestUpgrade(outside), false);
        Check("J4 덱 밖 카드 수치 6 그대로", outside.Value, 6);
        CheckBool("J5 덱 밖 카드 강화 안 됨", outside.isUpgraded, false);
        Check("J6 이미 강화된 카드 수치 9 그대로", already.Value, 9);
        CheckBool("J7 Resting 유지", run.runState == RunState.Resting, true);
        Check("J8 전투 번호 2 유지", run.currentBattle, 2);
        CheckBool("J9 거부 뒤에도 회복 선택 가능", run.RestHeal(), true);
        CheckBool("J10 InBattle", run.runState == RunState.InBattle, true);

        // ===== K. 강화 후보 0장 =====
        Debug.Log("--- K. 강화 후보 0장 ---");
        NewRun(2, 3);
        foreach (CardInstance card in cm.GetUpgradableCards())
        {
            cm.UpgradeCard(card);   // 런 덱 카드를 모두 미리 강화 (CardData는 바뀌지 않는다)
        }
        GoToRest();
        Check("K1 후보 0장", run.GetRestUpgradeCandidates().Count, 0);
        CheckBool("K2 CanRestUpgrade false", run.CanRestUpgrade(), false);
        CheckBool("K3 RestUpgrade 거부", run.RestUpgrade(cm.runDeck[0]), false);
        CheckBool("K4 Resting 유지", run.runState == RunState.Resting, true);
        CheckBool("K5 회복은 가능", run.RestHeal(), true);
        CheckBool("K6 InBattle", run.runState == RunState.InBattle, true);

        // ===== L. 휴식 중이 아닐 때 강화 후보 =====
        Debug.Log("--- L. 휴식 아닐 때 ---");
        NewRun(2, 3);
        Check("L1 전투 중 후보 빈 목록", run.GetRestUpgradeCandidates().Count, 0);
        CheckBool("L2 전투 중 CanRestUpgrade false", run.CanRestUpgrade(), false);

        // ===== M. 새 런 → 휴식 진행도 초기화 =====
        Debug.Log("--- M. 새 런 ---");
        GoToRest();
        run.StartNewRun();
        CheckBool("M1 새 런 → InBattle (Resting 아님)", run.runState == RunState.InBattle, true);
        Check("M2 전투 번호 1", run.currentBattle, 1);
        CheckBool("M3 CanRestUpgrade false", run.CanRestUpgrade(), false);
        GoToRest();
        CheckBool("M4 새 런에서도 전투 2 뒤 다시 Resting", run.runState == RunState.Resting, true);

        // ===== N. 마지막 전투 뒤에는 휴식 없음 =====
        Debug.Log("--- N. 마지막 전투 뒤 휴식 없음 ---");
        NewRun(3, 3);
        WinAndCheck();
        run.SkipReward();
        WinAndCheck();
        run.SkipReward();
        WinAndCheck();
        CheckBool("N1 휴식 3 / 전투 3: 전투 3 승리 → Cleared", run.runState == RunState.Cleared, true);
        NewRun(2, 2);
        WinAndCheck();
        run.SkipReward();
        WinAndCheck();
        CheckBool("N2 휴식 2 / 전투 2: 전투 2 승리 → Cleared", run.runState == RunState.Cleared, true);

        // ===== 정리 =====
        DestroyImmediate(run);
        run = null;
        c.StartRun();      // 임시 카드가 덱·손패에 남지 않도록 새 런으로 되돌린다
        c.StartBattle();
        foreach (Object obj in tempObjects)
        {
            if (obj != null)
            {
                DestroyImmediate(obj);
            }
        }
        tempObjects.Clear();

        Debug.Log("===== Phase 8-A 휴식 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
    }

    // ---------------------------------------------------------------
    // 준비 도우미
    // ---------------------------------------------------------------

    // 휴식 설정을 바꾸고 새 런을 시작한다
    private void NewRun(int restAfter, int total)
    {
        run.restAfterBattle = restAfter;
        run.totalBattles = total;
        run.StartNewRun();
    }

    // 전투 1 승리 → 건너뛰기 → 전투 2 승리 → 건너뛰기 = 휴식 (restAfterBattle 2 기준)
    private void GoToRest()
    {
        WinAndCheck();
        run.SkipReward();
        WinAndCheck();
        run.SkipReward();
        if (run.runState != RunState.Resting)
        {
            Debug.LogWarning("[RestTest] 휴식 상태를 만들지 못했다. (" + run.runState + ")");
        }
    }

    // 회복량 검사용: 최대 체력을 70으로 맞추고 현재 체력을 정한다 (새 런이 다시 원래대로 되돌린다)
    private void SetHp(int hp)
    {
        combat.player.combatant.maxHp = 70;
        combat.player.combatant.currentHp = hp;
    }

    private int EnemyHpSum()
    {
        int sum = 0;
        foreach (EnemyController enemy in combat.enemies)
        {
            if (enemy != null)
            {
                sum += enemy.combatant.currentHp;
            }
        }
        return sum;
    }

    private bool LogHas(string text)
    {
        return BattleLog.GetRecentText(BattleLog.MaxLines).Contains(text);
    }

    private CardData MakeCard(string cardName, int value, int upgradedValue)
    {
        CardData data = ScriptableObject.CreateInstance<CardData>();
        data.cardName = cardName;
        data.type = CardType.Attack;
        data.targetType = TargetType.SingleEnemy;
        data.cost = 0;
        data.value = value;
        data.upgradedValue = upgradedValue;
        data.rarity = CardRarity.Common;
        tempObjects.Add(data);
        return data;
    }

    private CardPool MakePool(List<CardData> cards)
    {
        CardPool pool = ScriptableObject.CreateInstance<CardPool>();
        pool.cards = new List<CardData>(cards);
        tempObjects.Add(pool);
        return pool;
    }

    // ---------------------------------------------------------------
    // 전투 진행 도우미 (CardRewardTest와 같은 실제 경로)
    // ---------------------------------------------------------------

    // 살아 있는 적마다 임시 처치 카드를 손패에 넣고 사용한 뒤 런 상태를 갱신한다.
    private void WinAndCheck()
    {
        for (int i = 0; i < combat.enemies.Count; i++)
        {
            EnemyController enemy = combat.enemies[i];
            if (enemy == null || !enemy.gameObject.activeSelf || enemy.IsDead)
            {
                continue;
            }
            combat.cardManager.hand.Add(new CardInstance(killer));
            combat.SelectEnemy(i);
            combat.PlayCard(combat.cardManager.hand.Count - 1);
        }
        if (combat.state != BattleState.Victory)
        {
            Debug.LogWarning("[RestTest] 전투 승리를 만들지 못했다. (" + combat.state + ")");
        }
        run.CheckBattleResult();
    }

    // ---------------------------------------------------------------
    // 비교 도우미
    // ---------------------------------------------------------------

    private bool FindReferences()
    {
        if (combat == null) combat = GetComponent<CombatManager>();
        if (combat == null)
        {
            Debug.LogError("CombatManager를 찾을 수 없다. 같은 오브젝트에 붙이거나 인스펙터에 연결하자.");
            return false;
        }
        if (combat.player == null)
        {
            Debug.LogError("CombatManager의 Player 칸을 채우자.");
            return false;
        }
        if (combat.cardManager == null)
        {
            combat.cardManager = combat.player.cardManager;
        }
        if (combat.cardManager == null)
        {
            Debug.LogError("CardManager가 연결되지 않았다.");
            return false;
        }
        if (combat.enemies.Count < 2 || combat.enemies[0] == null || combat.enemies[1] == null)
        {
            Debug.LogError("이 테스트는 CombatManager의 Enemies 리스트에 적 2마리가 필요하다.");
            return false;
        }
        return true;
    }

    // 정수 값 비교
    private void Check(string name, int actual, int expected)
    {
        if (actual == expected)
        {
            passCount++;
            Debug.Log("PASS  " + name + " (값: " + actual + ")");
        }
        else
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (기대: " + expected + ", 실제: " + actual + ")");
        }
    }

    // true/false 비교
    private void CheckBool(string name, bool actual, bool expected)
    {
        if (actual == expected)
        {
            passCount++;
            Debug.Log("PASS  " + name);
        }
        else
        {
            failCount++;
            Debug.LogError("FAIL  " + name + " (기대: " + expected + ", 실제: " + actual + ")");
        }
    }
}
