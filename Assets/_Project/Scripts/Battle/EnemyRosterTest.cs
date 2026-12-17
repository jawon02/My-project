using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Phase 13-B 자동 테스트: 정식 신규 적 3종 (갑각벌레·분노버섯·주술사).
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 전제: 메뉴 Tools > Math Roguelike > Setup Standard Enemy Data 를 먼저 실행해 Data/Enemies에 에셋 3개가 있어야 한다.
///       CombatManager의 Enemies 리스트에 슬라임 2마리 (패턴: 공격 7 → 방어 5 → 공격 10)
/// 값: Phase 13-D 마무리(Docs/53)에서 정식 에셋에 적용한 T1b 수치 기준 (13-B 시작값은 Docs/43)
/// 방법: 정식 에셋을 에디터에서 읽어(AssetDatabase) 값을 확인하고, 씬의 적 2칸에 SetEncounter로 연결해 실제 전투를 돌린다.
///       적이 3마리 필요한 "다른 아군으로 재선택"은 임시 적 오브젝트로 따로 확인하고 지운다. (EnemyBuffTest와 같은 방식)
///       정식 에셋 값은 읽기만 한다. 끝나면 적 구성을 원래대로 되돌리고 임시 카드·데이터·오브젝트를 지운다.
///       긴 전투에서 지지 않도록 적 턴 직전마다 플레이어 체력을 최대로 채운다. (테스트 전용)
/// 기대 결과: PASS 107 / FAIL 0
///  (A 24 / B 13 / C 19 / D 18 / E 6 / F 13 / G 5 / H 6 / I 3)
/// </summary>
public class EnemyRosterTest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private const string EnemiesFolder = "Assets/_Project/Data/Enemies";
    private const string TestShamanPath = "Assets/_Project/Data/Test/Test_Shaman.asset";
    private const string ThemePath = "Assets/_Project/Data/UI/UITheme.asset";

    private int passCount = 0;
    private int failCount = 0;

    private EnemyController enemyA;   // 1번 칸
    private EnemyController enemyB;   // 2번 칸
    private EnemyData originalA;
    private EnemyData originalB;
    private EnemyData slime;

    private EnemyData beetle;     // 갑각벌레 (정식 에셋)
    private EnemyData mushroom;   // 분노버섯 (정식 에셋)
    private EnemyData shaman;     // 주술사 (정식 에셋)
    private EnemyData testShaman; // 기존 테스트 적 Test_Shaman (그대로인지 확인만)
    private UITheme theme;        // 아이콘 확인용 테마 에셋

    private EnemyData allyData;   // 임시 아군 (재선택 확인용, HP 20 / 공격 5)
    private CardData killer;      // 단일 처치용 (0코스트 99)
    private CardData hit3;        // 단일 공격 3
    private CardData hit10;       // 단일 공격 10
    private readonly List<Object> tempObjects = new List<Object>();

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
        Debug.Log("===== Phase 13-B 신규 적 3종 자동 테스트 시작 =====");

        if (!LoadAssets())
        {
            failCount++;
            Debug.LogError("FAIL  정식 적 에셋을 찾을 수 없다. 메뉴 Tools > Math Roguelike > Setup Standard Enemy Data를 먼저 실행하자.");
            Debug.Log("===== Phase 13-B 신규 적 3종 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
            return;
        }

        enemyA = combat.enemies[0];
        enemyB = combat.enemies[1];
        combat.ResetToDefaultEncounter();   // 혹시 남아 있는 교체 상태를 먼저 정리
        originalA = enemyA.data;
        originalB = enemyB.data;
        slime = originalA;

        killer = MakeCard("테스트처치", 99);
        hit3 = MakeCard("테스트약공3", 3);
        hit10 = MakeCard("테스트약공10", 10);
        allyData = ScriptableObject.CreateInstance<EnemyData>();
        allyData.enemyName = "임시아군";
        allyData.maxHp = 20;
        allyData.actionPattern = new List<EnemyActionData> { MakeAction(EnemyActionType.Attack, 5, StatusEffectType.None, 0) };
        tempObjects.Add(allyData);

        try
        {
            TestAssetValues();     // A
            TestBeetle();          // B
            TestMushroom();        // C
            TestShamanWithSlime(); // D
            TestShamanAlone();     // E
            TestTargetDeath();     // F
            TestIcons();           // G
            TestDeadSkip();        // H
            TestSlimeMixed();      // I
        }
        finally
        {
            CleanUp();
        }

        Debug.Log("===== Phase 13-B 신규 적 3종 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
    }

    // ===== A. 에셋 값 (T1b 정식값, Docs/53) =====
    private void TestAssetValues()
    {
        Debug.Log("--- A. 에셋 값 ---");
        CheckEnemyAsset("A 갑각벌레", beetle, "갑각벌레", 37, new string[]
        {
            "Defend|14|None|0", "Attack|9|None|0", "Defend|14|None|0", "Attack|16|None|0"
        });
        CheckEnemyAsset("A 분노버섯", mushroom, "분노버섯", 34, new string[]
        {
            "Attack|8|None|0", "SelfBuff|3|AttackUp|3", "Attack|8|None|0", "Attack|8|None|0"
        });
        CheckEnemyAsset("A 주술사", shaman, "주술사", 30, new string[]
        {
            "AllyBuff|3|AttackUp|2", "Attack|7|None|0", "AllyHeal|6|None|0"
        });
        CheckText("A Test_Shaman 그대로 (HP|행동 수, 정식 주술사와 별개)",
                  testShaman != null ? testShaman.maxHp + "|" + testShaman.actionPattern.Count + "|" + (testShaman != shaman) : "없음",
                  "30|4|True");
    }

    private void CheckEnemyAsset(string name, EnemyData data, string enemyName, int hp, string[] actions)
    {
        CheckText(name + " 이름", data.enemyName, enemyName);
        Check(name + " HP", data.maxHp, hp);
        Check(name + " 패턴 길이", data.actionPattern.Count, actions.Length);
        for (int i = 0; i < actions.Length; i++)
        {
            string actual = i < data.actionPattern.Count ? Describe(data.actionPattern[i]) : "없음";
            CheckText(name + " 행동 " + (i + 1), actual, actions[i]);
        }
        CheckBool(name + " 그림 비어 있음 (마법진 표시)", data.portrait == null, true);
    }

    // ===== B. 갑각벌레 단독 =====
    private void TestBeetle()
    {
        Debug.Log("--- B. 갑각벌레 ---");
        StartEncounter(Enemies(beetle), Ints(0));
        EnemyController b = enemyA;

        CheckText("B1 첫 예고", b.nextActionPreview, "방어 14");
        Check("B2 예고 수치 (GetFinalValue)", b.GetFinalValue(b.NextAction), 14);
        int dmg = EndTurn();
        CheckText("B3 방어 실행: 방어도 14 (예고와 같음) / 피해 0", b.combatant.block + "|" + dmg, "14|0");

        // 방어도는 다음 플레이어 턴 동안 유지된다 → 약공 3은 방어도에 막힌다
        combat.SelectEnemy(0);
        PlayFromHand(hit3);
        CheckText("B4 플레이어 턴: 방어도 유지 (체력|방어도)", b.combatant.currentHp + "|" + b.combatant.block, "37|11");
        CheckText("B5 예고", b.nextActionPreview, "공격 9");
        Check("B6 예고 수치", b.GetFinalValue(b.NextAction), 9);
        dmg = EndTurn();
        Check("B7 공격 9 적용", dmg, 9);
        Check("B8 다음 행동 직전 방어도 사라짐", b.combatant.block, 0);

        CheckText("B9 예고", b.nextActionPreview, "방어 14");
        EndTurn();
        Check("B10 방어 14 다시 적용", b.combatant.block, 14);
        CheckText("B11 예고", b.nextActionPreview, "공격 16");
        dmg = EndTurn();
        CheckText("B12 공격 16 적용 (피해|방어도)", dmg + "|" + b.combatant.block, "16|0");

        // 두 번째 주기 (4턴 순환)
        List<string> results = new List<string>();
        for (int i = 0; i < 4; i++)
        {
            int d = EndTurn();
            results.Add(d + "/" + b.combatant.block);
        }
        CheckText("B13 4턴 주기 순환 (피해/방어도, 행동 번호)", string.Join(",", results) + "|" + b.turnIndex, "0/14,9/0,0/14,16/0|8");
    }

    // ===== C. 분노버섯 단독 =====
    private void TestMushroom()
    {
        Debug.Log("--- C. 분노버섯 ---");
        StartEncounter(Enemies(mushroom), Ints(0));
        EnemyController m = enemyA;
        List<string> sequence = new List<string>();   // 턴마다 "피해" 또는 "강화"

        CheckText("C1 첫 예고", m.nextActionPreview, "공격 8");
        int dmg = EndTurnRecord(m, sequence);
        Check("C2 공격 8 적용", dmg, 8);

        CheckText("C3 예고", m.nextActionPreview, "자기 강화: 공격력 +3 (3턴)");
        dmg = EndTurnRecord(m, sequence);
        Check("C4 강화 턴 피해 0", dmg, 0);
        CheckText("C5 자기 강화 적용 (수치|남은 턴)", Amount(m.combatant) + "|" + Turns(m.combatant), "3|3");

        CheckText("C6 강화 뒤 예고", m.nextActionPreview, "공격 11 (기본 8, 공격력 증가 +3)");
        Check("C7 예고 수치", m.GetFinalValue(m.NextAction), 11);
        dmg = EndTurnRecord(m, sequence);
        CheckText("C8 공격 11 적용 (피해|남은 턴)", dmg + "|" + Turns(m.combatant), "11|2");

        dmg = EndTurnRecord(m, sequence);
        Check("C9 공격 11 (남은 1턴)", dmg, 11);
        dmg = EndTurnRecord(m, sequence);
        Check("C10 공격 11 (패턴 처음 행동, 마지막 강화 턴)", dmg, 11);
        CheckText("C11 강화 만료 (수치|남은 턴)", Amount(m.combatant) + "|" + Turns(m.combatant), "0|0");
        CheckText("C12 예고 (다시 강화)", m.nextActionPreview, "자기 강화: 공격력 +3 (3턴)");
        EndTurnRecord(m, sequence);
        CheckText("C13 재적용: 수치 +3 그대로, 3턴", Amount(m.combatant) + "|" + Turns(m.combatant), "3|3");
        dmg = EndTurnRecord(m, sequence);
        Check("C14 공격 11", dmg, 11);
        dmg = EndTurnRecord(m, sequence);
        Check("C15 공격 11", dmg, 11);
        CheckText("C16 공격 순서", string.Join(",", sequence), "8,강화,11,11,11,강화,11,11");
        Check("C17 4턴 주기 (행동 번호)", m.turnIndex, 8);

        // 강제 재적용: 효과가 남아 있는 상태에서 강화 행동을 한 번 더 → 중첩 없이 지속시간만 갱신
        CheckText("C18 강제 재적용 전 (수치|남은 턴)", Amount(m.combatant) + "|" + Turns(m.combatant), "3|1");
        m.turnIndex = 1;   // 강화 행동으로 되돌린다 (테스트 전용)
        m.RefreshPreview();
        EndTurn();
        CheckText("C19 강제 재적용 후: 수치 3 (6 아님), 3턴으로 갱신", Amount(m.combatant) + "|" + Turns(m.combatant), "3|3");
    }

    // ===== D. 주술사 + 슬라임 [슬라임, 주술사] =====
    private void TestShamanWithSlime()
    {
        Debug.Log("--- D. 주술사 + 슬라임 ---");
        StartEncounter(Enemies(slime, shaman), Ints(0, 0));
        EnemyController sl = enemyA;
        EnemyController s = enemyB;

        CheckText("D1 아군 강화 예고 (대상 = 자신 제외 가장 왼쪽)", s.nextActionPreview, "아군 강화: 1번 슬라임 공격력 +3 (2턴)");
        int dmg = EndTurn();   // 슬라임 공격 7 → 주술사 아군 강화
        Check("D2 피해 = 슬라임 7만", dmg, 7);
        CheckText("D3 슬라임 공격력 +3 (2턴) (예고와 같음)", Amount(sl.combatant) + "|" + Turns(sl.combatant), "3|2");
        CheckBool("D4 주술사 자신에게는 걸리지 않음", Amount(s.combatant) == 0, true);

        CheckText("D5 예고", s.nextActionPreview, "공격 7");
        Check("D6 예고 수치", s.GetFinalValue(s.NextAction), 7);
        dmg = EndTurn();   // 슬라임 방어 5 → 주술사 공격 7
        Check("D7 공격 7 적용", dmg, 7);
        CheckText("D8 강화 유지 (남은 1턴)", Amount(sl.combatant) + "|" + Turns(sl.combatant), "3|1");

        CheckText("D9 강화된 슬라임 예고", sl.nextActionPreview, "공격 13 (기본 10, 공격력 증가 +3)");
        CheckText("D10 체력 가득한 아군만 → 회복 예고 없음", s.nextActionPreview, EnemyController.NoTargetPreview);
        int slimeHp = sl.combatant.currentHp;
        dmg = EndTurn();   // 슬라임 공격 13 → 회복 생략
        Check("D11 강화된 공격 13 적용", dmg, 13);
        CheckText("D12 강화 만료 (2턴 유지 후)", Amount(sl.combatant) + "|" + Turns(sl.combatant), "0|0");
        CheckText("D13 회복 생략·패턴 진행 (행동 번호|슬라임 체력)", s.turnIndex + "|" + sl.combatant.currentHp, "3|" + slimeHp);
        CheckText("D14 다음 예고 = 처음 행동", s.nextActionPreview, "아군 강화: 1번 슬라임 공격력 +3 (2턴)");

        // 회복: 시작 위치 2 (아군 회복)
        StartEncounter(Enemies(slime, shaman), Ints(0, 2));
        combat.SelectEnemy(0);
        PlayFromHand(hit3);
        CheckText("D15 회복 예고", s.nextActionPreview, "아군 회복: 1번 슬라임 +6");
        EndTurn();
        CheckText("D16 회복이 최대 체력을 넘지 않음 (3 깎인 뒤 +6)", sl.combatant.currentHp + "/" + sl.combatant.maxHp,
                  sl.combatant.maxHp + "/" + sl.combatant.maxHp);

        StartEncounter(Enemies(slime, shaman), Ints(0, 2));
        combat.SelectEnemy(0);
        PlayFromHand(hit10);
        int before = sl.combatant.currentHp;
        int previewHeal = s.NextAction.value;
        EndTurn();
        Check("D17 회복 6 적용 (10 깎인 뒤)", sl.combatant.currentHp - before, 6);
        Check("D18 예고 회복량 = 실제 회복량", sl.combatant.currentHp - before, previewHeal);
    }

    // ===== E. 주술사 단독 (아군 없음) =====
    private void TestShamanAlone()
    {
        Debug.Log("--- E. 주술사 단독 ---");
        StartEncounter(Enemies(shaman), Ints(0));
        EnemyController s = enemyA;

        CheckText("E1 아군 강화 예고 → 대상 없음", s.nextActionPreview, EnemyController.NoTargetPreview);
        int dmg = EndTurn();
        CheckText("E2 강화 생략·패턴 진행 (행동 번호|자신 강화|피해)", s.turnIndex + "|" + Amount(s.combatant) + "|" + dmg, "1|0|0");
        CheckText("E3 예고", s.nextActionPreview, "공격 7");
        dmg = EndTurn();
        Check("E4 공격 7 적용", dmg, 7);
        combat.SelectEnemy(0);
        PlayFromHand(hit3);   // 자신이 다쳐도 자신은 회복 대상이 아니다
        CheckText("E5 아군 회복 예고 → 대상 없음", s.nextActionPreview, EnemyController.NoTargetPreview);
        int hp = s.combatant.currentHp;
        EndTurn();
        CheckText("E6 회복 생략·패턴 진행 (행동 번호|체력 그대로)", s.turnIndex + "|" + s.combatant.currentHp, "3|" + hp);
    }

    // ===== F. 지원 대상 사망 =====
    private void TestTargetDeath()
    {
        Debug.Log("--- F. 지원 대상 사망 ---");
        // 씬 2칸: 예고한 대상이 쓰러지면 다른 아군이 없으므로 생략
        StartEncounter(Enemies(slime, shaman), Ints(0, 0));
        EnemyController s = enemyB;
        CheckText("F1 강화 예고 (슬라임)", s.nextActionPreview, "아군 강화: 1번 슬라임 공격력 +3 (2턴)");
        combat.SelectEnemy(0);
        PlayFromHand(killer);
        CheckText("F2 대상 처치 뒤 예고 → 대상 없음", s.nextActionPreview, EnemyController.NoTargetPreview);
        int dmg = EndTurn();
        CheckText("F3 강화 생략·패턴 진행 (행동 번호|피해)", s.turnIndex + "|" + dmg, "1|0");
        Check("F4 주술사 자신에게는 걸리지 않음", Amount(s.combatant), 0);

        StartEncounter(Enemies(slime, shaman), Ints(0, 2));
        combat.SelectEnemy(0);
        PlayFromHand(hit3);
        CheckText("F5 회복 예고 (슬라임)", s.nextActionPreview, "아군 회복: 1번 슬라임 +6");
        PlayFromHand(killer);
        CheckText("F6 대상 처치 뒤 예고 → 대상 없음", s.nextActionPreview, EnemyController.NoTargetPreview);
        int hp = s.combatant.currentHp;
        EndTurn();
        CheckText("F7 회복 생략·패턴 진행 (행동 번호|체력)", s.turnIndex + "|" + s.combatant.currentHp, "3|" + hp);

        // 임시 3마리 [주술사, A, B]: 예고 대상 A가 쓰러지면 실행 순간 B를 다시 고른다
        EnemyController ts = MakeTempEnemy(shaman, "주술사");
        EnemyController a = MakeTempEnemy(allyData, "A");
        EnemyController bb = MakeTempEnemy(allyData, "B");
        SetAllies(ts, a, bb);
        Combatant dummyPlayer = new Combatant();
        dummyPlayer.Init(70);

        ts.RefreshPreview();
        CheckText("F8 강화 예고 (A)", ts.nextActionPreview, "아군 강화: A 공격력 +3 (2턴)");
        a.combatant.currentHp = 0;
        ts.ExecuteAction(dummyPlayer);
        CheckText("F9 A 사망 → B에게 강화 (B 수치|B 턴|A 수치)",
                  Amount(bb.combatant) + "|" + Turns(bb.combatant) + "|" + Amount(a.combatant), "3|2|0");
        Check("F10 패턴 진행", ts.turnIndex, 1);

        ts.turnIndex = 2;   // 아군 회복 행동 (테스트 전용)
        a.combatant.currentHp = 10;
        bb.combatant.currentHp = 10;
        ts.RefreshPreview();
        CheckText("F11 회복 예고 (A)", ts.nextActionPreview, "아군 회복: A +6");
        a.combatant.currentHp = 0;
        ts.ExecuteAction(dummyPlayer);
        CheckText("F12 A 사망 → B 회복 (B 체력|A 체력)", bb.combatant.currentHp + "|" + a.combatant.currentHp, "16|0");
        Check("F13 패턴 진행 (순환)", ts.turnIndex, 3);
    }

    // ===== G. 예고 아이콘 =====
    private void TestIcons()
    {
        Debug.Log("--- G. 예고 아이콘 (자동 확인만, 화면 확인은 13-C) ---");
        HashSet<EnemyActionType> used = new HashSet<EnemyActionType>();
        foreach (EnemyData data in new EnemyData[] { beetle, mushroom, shaman })
        {
            foreach (EnemyActionData action in data.actionPattern)
            {
                used.Add(action.type);
            }
        }
        EnemyActionType[] types =
        {
            EnemyActionType.Attack, EnemyActionType.Defend, EnemyActionType.SelfBuff,
            EnemyActionType.AllyBuff, EnemyActionType.AllyHeal
        };
        foreach (EnemyActionType type in types)
        {
            bool ok = used.Contains(type) && theme != null && theme.GetIntentIcon(type) != null;
            CheckBool("G " + type + " 사용·아이콘 있음", ok, true);
        }
    }

    // ===== H. 적 사망 후 행동 제외 =====
    private void TestDeadSkip()
    {
        Debug.Log("--- H. 사망 후 행동 제외 ---");
        foreach (EnemyData data in new EnemyData[] { beetle, mushroom, shaman })
        {
            StartEncounter(Enemies(data, slime), Ints(0, 0));
            combat.SelectEnemy(0);
            PlayFromHand(killer);
            int turn = enemyA.turnIndex;
            int dmg = EndTurn();
            Check("H " + data.enemyName + " 쓰러진 뒤 행동 번호 그대로", enemyA.turnIndex, turn);
            Check("H " + data.enemyName + " 쓰러진 뒤 피해 = 슬라임 7만", dmg, 7);
        }
    }

    // ===== I. 신규 적과 함께 있는 슬라임 [갑각벌레, 슬라임] =====
    private void TestSlimeMixed()
    {
        Debug.Log("--- I. 슬라임 혼합 ---");
        StartEncounter(Enemies(beetle, slime), Ints(0, 0));
        EnemyController sl = enemyB;
        List<string> previews = new List<string>();
        List<string> damages = new List<string>();
        int slimeBlockAfterDefend = -1;
        for (int i = 0; i < 6; i++)
        {
            previews.Add(sl.nextActionPreview);
            damages.Add(EndTurn().ToString());
            if (i == 1)
            {
                slimeBlockAfterDefend = sl.combatant.block;
            }
        }
        CheckText("I1 슬라임 예고 순서", string.Join(",", previews), "공격 7,방어 5,공격 10,공격 7,방어 5,공격 10");
        CheckText("I2 턴별 피해 (갑각벌레 + 슬라임)", string.Join(",", damages), "7,9,10,23,0,19");
        CheckText("I3 슬라임 방어 5 적용 (방어도|행동 번호)", slimeBlockAfterDefend + "|" + sl.turnIndex, "5|6");
    }

    // ---------------------------------------------------------------
    // 전투 도우미
    // ---------------------------------------------------------------

    private void StartEncounter(List<EnemyData> datas, List<int> starts)
    {
        combat.StartRun();
        combat.SetEncounter(datas, starts);
        combat.StartBattle();
    }

    /// <summary>플레이어 체력을 채운 뒤 턴을 넘기고(적 턴 1번), 플레이어가 받은 피해를 돌려준다.</summary>
    private int EndTurn()
    {
        Combatant p = combat.player.combatant;
        p.currentHp = p.maxHp;   // 테스트 전용: 긴 전투에서 지지 않도록
        int before = p.currentHp;
        combat.EndPlayerTurn();
        return before - p.currentHp;
    }

    // 턴을 넘기고, 그 턴의 결과를 순서 기록에 남긴다 (강화 행동이면 "강화", 아니면 피해)
    private int EndTurnRecord(EnemyController enemy, List<string> sequence)
    {
        EnemyActionData action = enemy.NextAction;
        int dmg = EndTurn();
        sequence.Add(action != null && action.type == EnemyActionType.SelfBuff ? "강화" : dmg.ToString());
        return dmg;
    }

    private void PlayFromHand(CardData data)
    {
        combat.cardManager.hand.Add(new CardInstance(data));
        combat.PlayCard(combat.cardManager.hand.Count - 1);
    }

    private static int Amount(Combatant target)
    {
        StatusEffect effect = target.FindStatus(StatusEffectType.AttackUp);
        return effect != null ? effect.amount : 0;
    }

    private static int Turns(Combatant target)
    {
        StatusEffect effect = target.FindStatus(StatusEffectType.AttackUp);
        return effect != null ? effect.turnsLeft : 0;
    }

    private static string Describe(EnemyActionData action)
    {
        return action.type + "|" + action.value + "|" + action.statusEffect + "|" + action.duration;
    }

    private EnemyController MakeTempEnemy(EnemyData data, string label)
    {
        GameObject obj = new GameObject("TempEnemy_" + label);
        obj.hideFlags = HideFlags.HideAndDontSave;
        tempObjects.Add(obj);
        EnemyController enemy = obj.AddComponent<EnemyController>();
        enemy.data = data;
        enemy.InitBattle();
        enemy.combatant.displayName = label;
        return enemy;
    }

    // 주어진 순서(= 왼쪽부터)의 리스트를 모두에게 아군 목록으로 넣어 준다.
    private static void SetAllies(params EnemyController[] order)
    {
        List<EnemyController> list = new List<EnemyController>(order);
        foreach (EnemyController enemy in order)
        {
            enemy.allies = list;
        }
    }

    private static List<EnemyData> Enemies(params EnemyData[] datas)
    {
        return new List<EnemyData>(datas);
    }

    private static List<int> Ints(params int[] values)
    {
        return new List<int>(values);
    }

    private CardData MakeCard(string cardName, int value)
    {
        CardData data = ScriptableObject.CreateInstance<CardData>();
        data.cardName = cardName;
        data.type = CardType.Attack;
        data.targetType = TargetType.SingleEnemy;
        data.cost = 0;
        data.value = value;
        data.upgradedValue = value;
        data.rarity = CardRarity.Common;
        tempObjects.Add(data);
        return data;
    }

    private static EnemyActionData MakeAction(EnemyActionType type, int value, StatusEffectType effect, int duration)
    {
        EnemyActionData action = new EnemyActionData();
        action.type = type;
        action.value = value;
        action.statusEffect = effect;
        action.duration = duration;
        return action;
    }

    /// <summary>정식 에셋을 에디터에서 읽는다. 하나라도 없으면 false.</summary>
    private bool LoadAssets()
    {
#if UNITY_EDITOR
        beetle = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemiesFolder + "/ShellBeetle.asset");
        mushroom = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemiesFolder + "/RageMushroom.asset");
        shaman = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemiesFolder + "/Shaman.asset");
        testShaman = AssetDatabase.LoadAssetAtPath<EnemyData>(TestShamanPath);
        theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
        return beetle != null && mushroom != null && shaman != null;
#else
        return false;   // 에셋 읽기는 에디터에서만
#endif
    }

    // ---------------------------------------------------------------
    // 정리 / 검사 도우미
    // ---------------------------------------------------------------

    private void CleanUp()
    {
        // 적 구성을 원래대로 (교체 상태 해제 + 혹시 몰라 데이터도 직접 되돌림)
        combat.ResetToDefaultEncounter();
        if (enemyA != null) enemyA.data = originalA;
        if (enemyB != null) enemyB.data = originalB;
        combat.StartRun();      // 임시 카드가 덱·손패에 남지 않도록 새 런으로 되돌린다
        combat.StartBattle();
        foreach (Object obj in tempObjects)
        {
            if (obj != null)
            {
                DestroyImmediate(obj);
            }
        }
        tempObjects.Clear();
        Debug.Log("[테스트] 적 구성 복원: 1번 " + (enemyA.data != null ? enemyA.data.enemyName : "없음")
                  + ", 2번 " + (enemyB.data != null ? enemyB.data.enemyName : "없음"));
    }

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
        if (combat.enemies.Count != 2 || combat.enemies[0] == null || combat.enemies[1] == null)
        {
            Debug.LogError("이 테스트는 CombatManager의 Enemies 리스트에 적 2마리(2칸)가 필요하다.");
            return false;
        }
        return true;
    }

    private void Check(string name, int actual, int expected)
    {
        CheckText(name, actual.ToString(), expected.ToString());
    }

    private void CheckBool(string name, bool actual, bool expected)
    {
        CheckText(name, actual.ToString(), expected.ToString());
    }

    private void CheckText(string name, string actual, string expected)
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
}
