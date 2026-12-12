using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Phase 8.5 자동 테스트: 플레이 기록 (RunStatsRecorder)과 기록용 알림(event).
/// CombatManager와 같은 오브젝트에 붙이고 컴포넌트 우클릭 → Run Auto Test.
///
/// 방법: 카드·카드 풀·RunManager·RunStatsRecorder를 임시로 만들고 끝나면 지운다. (씬·에셋은 바뀌지 않는다)
///       CSV는 임시 폴더(temporaryCachePath)에만 저장하고 끝나면 폴더째 지운다.
///       Play 모드가 아니면 Unity가 OnEnable·OnDisable·Update를 부르지 않으므로 테스트가 직접 부른다.
///
/// 주의: G 구간은 일부러 오류를 만든다. "[RunStats] 기록 실패" 빨간 로그가 3줄 나오는 것이 정상이다.
/// 전제: CombatManager의 Enemies 리스트에 적 2마리 (기존 테스트와 같은 구성)
/// 기대 결과: PASS 112 / FAIL 0
///  (A 2 / B 9 / C 47 / D 12 / E 12 / F 4 / G 6 / H 20)
/// H (Phase 11-4): 기록 모드(Production/Test)별 폴더, RunSummary 끝의 SceneName·RecordMode 칸
/// </summary>
public class RunStatsTest : MonoBehaviour
{
    [Header("연결")]
    public CombatManager combat;

    private int passCount = 0;
    private int failCount = 0;

    private CardData killer;   // 적 처치용 (0코스트 99)
    private CardData hit;      // 기록 확인용 (0코스트 6, 강화 9)
    private RunManager run;
    private RunStatsRecorder recorder;
    private string folder;
    private readonly List<Object> tempObjects = new List<Object>();

    // 알림 확인용: 테스트가 직접 받은 값
    private int damagedCount;
    private Combatant lastVictim;
    private int lastAmount, lastAbsorbed, lastHpDamage;
    private int playerTotal, playerAbsorbed, playerHpDamage;
    private int cardPlayedCount;
    private CardInstance lastCard;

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
        Debug.Log("===== Phase 8.5 플레이 기록 자동 테스트 시작 =====");

        folder = Path.Combine(Application.temporaryCachePath, "RunStatsTest_" + System.Guid.NewGuid().ToString("N"));
        killer = MakeCard("테스트처치", 99, 99);
        hit = MakeCard("기록타격", 6, 9);
        List<CardData> poolCards = new List<CardData>();
        poolCards.Add(MakeCard("보상카드1", 5, 8));
        poolCards.Add(MakeCard("보상카드2", 5, 8));
        poolCards.Add(MakeCard("보상카드3", 5, 8));

        run = gameObject.AddComponent<RunManager>();
        run.startOnPlay = false;
        run.combat = combat;
        run.rewardPool = MakePool(poolCards);
        run.rewardSeed = 7;
        run.rewardCount = 3;

        try
        {
            TestNoSubscriber();
            Combatant.Damaged += ListenDamaged;
            combat.CardPlayed += ListenCardPlayed;
            TestDamagedValues();
            string firstPath = TestClearedRun();
            TestFailedRun(firstPath);
            TestRestart();
            TestFile();
            TestErrors();
            TestRecordMode();
        }
        finally
        {
            // 중간에 예외가 나도 알림 구독과 임시 파일이 남지 않게 정리한다
            Combatant.Damaged -= ListenDamaged;
            combat.CardPlayed -= ListenCardPlayed;
            CleanUp();
        }

        Debug.Log("===== Phase 8.5 플레이 기록 자동 테스트 끝: PASS " + passCount + " / FAIL " + failCount + " =====");
    }

    // ===== A. 구독자가 없을 때와 있을 때 게임 결과가 같은지 =====
    private void TestNoSubscriber()
    {
        Debug.Log("--- A. 구독 전후 같은 결과 ---");
        string without = PlayScenario();

        recorder = gameObject.AddComponent<RunStatsRecorder>();
        recorder.outputFolderOverride = folder;
        recorder.combat = combat;
        recorder.runManager = run;
        recorder.OnEnable();

        string with = PlayScenario();
        CheckText("A1 구독 전후 HP·덱·상태 동일", with, without);
        CheckBool("A2 두 번째 실행은 기록 중이었다", recorder.IsRecording, true);

        recorder.OnDisable();   // 여기까지의 런은 중단으로 저장된다
        recorder.OnEnable();
    }

    // 같은 순서로 런을 진행하고 결과를 글로 돌려준다
    private string PlayScenario()
    {
        string text = "";
        NewRun(1, 3);
        text += PlayTemp(hit, false) + "," + PlayTemp(hit, true) + "," + combat.PlayCard(-1) + StateText();
        combat.EndPlayerTurn();
        Observe();
        text += StateText();
        Win();
        text += StateText() + run.ChooseReward(0) + StateText();
        Observe();
        combat.player.combatant.currentHp = 40;
        text += run.RestHeal() + StateText();
        Observe();
        return text;
    }

    private string StateText()
    {
        Combatant p = combat.player.combatant;
        string text = " [" + p.currentHp + "/" + p.maxHp + " 방어 " + p.block + " 에너지 " + combat.player.energy
                      + " 덱 " + combat.cardManager.runDeck.Count + " 턴 " + combat.turnCount
                      + " " + combat.state + " " + run.runState + " " + run.currentBattle;
        foreach (EnemyController enemy in combat.enemies)
        {
            if (enemy != null)
            {
                text += " 적 " + enemy.combatant.currentHp + "+" + enemy.combatant.block;
            }
        }
        return text + "] ";
    }

    // ===== B. Damaged 알림 값 =====
    private void TestDamagedValues()
    {
        Debug.Log("--- B. Damaged 값 ---");
        Combatant dummy = new Combatant();
        dummy.Init(50);
        damagedCount = 0;

        dummy.block = 0;
        int returned = dummy.TakeDamage(10);
        Check("B1 알림 1회", damagedCount, 1);
        CheckBool("B2 피해 받은 쪽", lastVictim == dummy, true);
        CheckText("B3 방어 0 (피해/흡수/HP)", DamageText(), "10/0/10");
        Check("B4 반환값 그대로", returned, 10);

        dummy.block = 4;
        dummy.TakeDamage(10);
        CheckText("B5 부분 흡수", DamageText(), "10/4/6");
        Check("B6 남은 체력", dummy.currentHp, 34);

        dummy.block = 20;
        dummy.TakeDamage(10);
        CheckText("B7 전부 흡수", DamageText(), "10/10/0");
        Check("B8 남은 방어도", dummy.block, 10);

        dummy.TakeDamage(0);
        dummy.TakeDamage(-5);
        Check("B9 0 이하 피해는 알림 없음 (3회 그대로)", damagedCount, 3);
    }

    // ===== C. 승리 런 전체 (전투 3개, 전투 2 뒤 휴식 회복) =====
    private string TestClearedRun()
    {
        Debug.Log("--- C. 승리 런 ---");
        Combatant player = combat.player.combatant;
        cardPlayedCount = 0;

        // 전투 1
        NewRun(2, 3);
        string runId = recorder.CurrentRunId;
        CheckBool("C1 런 시작 → RunId 생성", recorder.IsRecording && runId != "", true);
        int living = combat.livingEnemies.Count;
        int startHp = player.currentHp;
        SetEnemies(20);
        Combatant firstEnemy = combat.livingEnemies[0].combatant;
        firstEnemy.currentHp = 100;
        firstEnemy.block = 4;
        Observe();

        player.block = 3;
        player.TakeDamage(10);             // 받은 피해 10 = 흡수 3 + HP 7
        Combatant stranger = new Combatant();
        stranger.Init(10);
        stranger.TakeDamage(5);            // 플레이어도 적도 아닌 대상 = 기타 5

        CheckBool("C2 카드 사용 성공", PlayTemp(hit, false), true);    // 6 = 흡수 4 + HP 2
        Check("C3 성공 알림 1회", cardPlayedCount, 1);
        CheckBool("C4 알림으로 받은 카드", lastCard != null && lastCard.data == hit && !lastCard.isUpgraded, true);

        // 숫자키·마우스가 함께 쓰는 입력 함수
        AddToHand(hit, false);
        combat.SelectEnemy(combat.enemies.IndexOf(combat.livingEnemies[0]));
        combat.lastActionInputFrame = -1;
        CheckBool("C5 InputPlayCard 성공", combat.InputPlayCard(combat.cardManager.hand.Count - 1), true);
        Check("C6 입력 경로도 알림 1회", cardPlayedCount, 2);
        CheckBool("C7 같은 프레임 두 번째 입력은 실패", combat.InputPlayCard(0), false);
        PlayTemp(hit, true);               // 강화 9
        Check("C8 강화 카드까지 3회", cardPlayedCount, 3);
        CheckBool("C9 강화 여부 전달", lastCard.isUpgraded, true);

        // 실패하면 알림 없음
        CardData costly = MakeCard("비싼카드", 5, 5);
        costly.cost = 99;
        CheckBool("C10 에너지 부족 실패", PlayTemp(costly, false), false);
        combat.cardManager.hand.RemoveAt(combat.cardManager.hand.Count - 1);
        CheckBool("C11 잘못된 번호 실패", combat.PlayCard(-1) || combat.PlayCard(999), false);
        Check("C12 실패는 알림 없음", cardPlayedCount, 3);

        Win();
        int played = cardPlayedCount;
        CheckBool("C13 전투가 끝나면 카드 실패", combat.PlayCard(0), false);
        Check("C14 턴이 아니면 알림 없음", cardPlayedCount, played);

        CheckBool("C15 잘못된 보상 번호 실패", run.ChooseReward(99), false);
        string rewardName = run.currentRewardOffer[0].cardName;
        CheckBool("C16 보상 선택", run.ChooseReward(0), true);
        CheckBool("C17 보상 중복 선택 실패", run.ChooseReward(0) || run.SkipReward(), false);
        Observe();

        // 전투 2: 실제 적 턴을 1번 진행
        playerTotal = playerAbsorbed = playerHpDamage = 0;
        combat.EndPlayerTurn();
        Observe();
        Win();
        CheckBool("C18 건너뛰기 → 휴식", run.SkipReward() && run.runState == RunState.Resting, true);
        CheckBool("C19 건너뛰기 중복 실패", run.SkipReward(), false);
        Observe();

        player.maxHp = 70;
        player.currentHp = 40;
        CheckBool("C20 휴식 회복", run.RestHeal(), true);
        CheckBool("C21 회복 중복 실패", run.RestHeal(), false);
        Observe();

        // 전투 3 → 클리어
        Win();
        CheckBool("C22 런 종료 → 기록 끝", run.runState == RunState.Cleared && !recorder.IsRecording, true);
        string path = recorder.LastSavedPath;
        CheckBool("C23 CSV 파일 생성", File.Exists(path), true);

        // RunSummary
        List<string[]> summary = ReadRows(path, "RunSummary");
        Check("C24 RunSummary 1줄", summary.Count, 1);
        CheckText("C25 RunId", summary[0][1], runId);
        CheckText("C26 결과/도달/HP/최대/덱/턴", Join(summary[0], 2, 7),
                  "Cleared|3|61|70|" + combat.cardManager.runDeck.Count + "|4");

        // Battle
        List<string[]> battles = ReadRows(path, "Battle");
        Check("C27 Battle 3줄", battles.Count, 3);
        CheckText("C28 전투 1 번호", battles[0][2], "1");
        CheckBool("C29 적 이름 있음", battles[0][3] != "" && battles[0][3] != "N/A", true);
        CheckText("C30 적 수/턴/시작 HP/종료 HP", Join(battles[0], 4, 7), living + "|1|" + startHp + "|" + (startHp - 7));
        CheckText("C31 받은 피해 (총량/흡수/HP)", Join(battles[0], 8, 10), "10|3|7");
        // 준 피해: 6 + 6 + 9 = 21 (흡수 4, HP 17) + 처치 99 × 적 수. 처치의 실제 HP 감소는 첫 적 83, 나머지 20씩
        CheckText("C32 준 피해 (초과 피해는 HP 감소에서 제외)", Join(battles[0], 11, 13),
                  (21 + 99 * living) + "|4|" + (17 + 83 + 20 * (living - 1)));
        CheckText("C33 기타 피해는 따로", battles[0][14], "5");
        CheckText("C34 전투 1 결과", battles[0][15], "Victory");
        CheckText("C35 전투 2 턴 수", battles[1][5], "2");
        CheckText("C36 전투 2 적 턴의 받은 피해", Join(battles[1], 8, 10), playerTotal + "|" + playerAbsorbed + "|" + playerHpDamage);
        CheckText("C37 전투 3 시작 HP (40 + 21)", battles[2][6], "61");

        // CardUsage
        CheckText("C38 같은 카드 2장 합산", FindCount(path, "Battle 1", "기록타격", "N"), "2");
        CheckText("C39 강화 카드는 따로", FindCount(path, "Battle 1", "기록타격", "Y"), "1");
        CheckText("C40 런 전체 합산", FindCount(path, "Run", "기록타격", "N"), "2");
        CheckText("C41 실패한 카드는 없음", FindCount(path, "Run", "비싼카드", "N"), "없음");
        int runTotal = 0;
        foreach (string[] row in ReadRows(path, "CardUsage"))
        {
            if (row[2] == "Run")
            {
                runTotal += int.Parse(row[5]);
            }
        }
        Check("C42 런 전체 사용 횟수 = 알림 횟수", runTotal, cardPlayedCount);

        // Choice
        List<string[]> choices = ReadRows(path, "Choice");
        Check("C43 Choice 3줄 (중복 없음)", choices.Count, 3);
        CheckText("C44 보상", Join(choices[0], 2, 5), "1|Reward|" + rewardName + "|N/A");
        CheckText("C45 건너뛰기", Join(choices[1], 2, 5), "2|Skip|N/A|N/A");
        CheckText("C46 휴식 회복량", Join(choices[2], 2, 5), "2|RestHeal|N/A|21");

        // 런이 끝난 뒤의 알림은 무시
        int files = FileCount();
        player.TakeDamage(1);
        Observe();
        CheckBool("C47 런 종료 후 알림 무시", !recorder.IsRecording && FileCount() == files, true);
        return path;
    }

    // ===== D. 패배 런 (전투 1 뒤 휴식 강화 → 전투 2 패배) =====
    private void TestFailedRun(string firstPath)
    {
        Debug.Log("--- D. 패배 런 ---");
        string firstText = File.ReadAllText(firstPath);
        Combatant player = combat.player.combatant;

        NewRun(1, 3);
        Win();
        run.SkipReward();
        Observe();
        combat.cardManager.AddCardToRunDeck(hit);
        CardInstance card = combat.cardManager.runDeck[combat.cardManager.runDeck.Count - 1];
        CheckBool("D1 잘못된 카드 강화 실패", run.RestUpgrade(null), false);
        CheckBool("D2 휴식 강화", run.RestUpgrade(card), true);
        CheckBool("D3 강화 중복 실패", run.RestUpgrade(card), false);
        Observe();

        // 체력을 1로 두고 적이 공격할 때까지 턴을 넘긴다
        for (int i = 0; i < 20 && combat.state == BattleState.PlayerTurn; i++)
        {
            player.currentHp = 1;
            Observe();
            combat.EndPlayerTurn();
        }
        run.CheckBattleResult();
        Observe();

        string path = recorder.LastSavedPath;
        CheckBool("D4 런 실패", run.runState == RunState.Failed, true);
        CheckText("D5 패배 RunSummary (결과/도달/HP)", Join(ReadRows(path, "RunSummary")[0], 2, 4), "Failed|2|0");
        List<string[]> battles = ReadRows(path, "Battle");
        CheckText("D6 전투 2 결과", battles[1][15], "Defeat");
        CheckText("D7 종료 HP 0", battles[1][7], "0");
        CheckText("D8 실제 HP 피해 1 (초과 피해 제외)", battles[1][10], "1");
        List<string[]> choices = ReadRows(path, "Choice");
        Check("D9 Choice 2줄", choices.Count, 2);
        CheckText("D10 강화 전·후 수치", Join(choices[1], 2, 5), "1|RestUpgrade|기록타격|6→9");
        CheckBool("D11 새 파일에 저장", path != firstPath, true);
        CheckText("D12 첫 파일은 그대로", File.ReadAllText(firstPath), firstText);
    }

    // ===== E. 런 재시작, 구독 중복, 구독 해제 =====
    private void TestRestart()
    {
        Debug.Log("--- E. 재시작·구독 ---");
        Combatant player = combat.player.combatant;

        // 전투 2 도중 새 런
        NewRun(1, 3);
        string id1 = recorder.CurrentRunId;
        Win();
        run.SkipReward();
        Observe();
        player.currentHp = player.maxHp;
        run.RestHeal();
        Observe();
        NewRun(1, 3);
        string id2 = recorder.CurrentRunId;
        string path = recorder.LastSavedPath;
        CheckText("E1 도중 재시작 → 이전 런 Abandoned", Join(ReadRows(path, "RunSummary")[0], 1, 3), id1 + "|Abandoned|2");
        CheckText("E2 가득 찬 HP 회복량 0", ReadRows(path, "Choice")[1][5], "0");
        CheckBool("E3 새 RunId", id2 != "" && id2 != id1, true);

        // 전투 1 도중 새 런 (runState와 전투 번호가 똑같은 경우)
        SetEnemies(100);
        PlayTemp(hit, false);
        NewRun(1, 3);
        path = recorder.LastSavedPath;
        CheckText("E4 전투 1 도중 재시작도 구분", Join(ReadRows(path, "RunSummary")[0], 1, 3), id2 + "|Abandoned|1");
        CheckText("E5 중단된 전투 결과", ReadRows(path, "Battle")[0][15], "Abandoned");
        CheckBool("E6 새 런 기록 중", recorder.IsRecording && recorder.CurrentRunId != id2, true);

        // 구독을 여러 번 시도해도 한 번만 기록된다
        recorder.OnEnable();
        recorder.OnEnable();
        SetEnemies(100);
        Observe();
        PlayTemp(hit, false);
        PlayTemp(hit, false);
        int files = FileCount();
        recorder.OnDisable();
        path = recorder.LastSavedPath;
        Check("E7 OnDisable → 진행 중 런 저장", FileCount(), files + 1);
        CheckText("E8 중복 구독 없음 (카드 2회)", FindCount(path, "Run", "기록타격", "N"), "2");
        CheckText("E9 중복 구독 없음 (준 피해 12)", ReadRows(path, "Battle")[0][11], "12");

        // 해제 뒤에 온 알림은 기록되지 않는다 (새 런을 관찰만 하게 해서 구독이 끊겼는지 확인)
        NewRun(1, 3);
        SetEnemies(100);
        PlayTemp(hit, false);
        recorder.OnDisable();
        path = recorder.LastSavedPath;
        CheckText("E10 해제 후 카드 기록 없음", FindCount(path, "Run", "기록타격", "N"), "없음");
        CheckText("E11 해제 후 피해 기록 없음", ReadRows(path, "Battle")[0][11], "0");

        recorder.OnEnable();
        Observe();
        CheckBool("E12 다시 켜도 저장한 런은 또 기록하지 않음", recorder.IsRecording, false);
    }

    // ===== F. 파일 형식 =====
    private void TestFile()
    {
        Debug.Log("--- F. CSV 파일 ---");
        NewRun(0, 3);
        SetEnemies(100);
        PlayTemp(MakeCard("쉼표,\"따옴표\"\n줄바꿈", 5, 5), false);

        // 저장하려는 번호의 파일을 미리 만들어 둔다 → 덮어쓰지 않고 다음 번호로
        string[] id = recorder.CurrentRunId.Split('_');   // 날짜_시각_순번
        string blocked = Path.Combine(folder, "RunStats_" + id[0] + "_" + id[2] + ".csv");
        File.WriteAllText(blocked, "기존 파일");
        recorder.OnDisable();
        string path = recorder.LastSavedPath;

        CheckText("F1 이미 있는 파일은 그대로", File.ReadAllText(blocked), "기존 파일");
        CheckText("F2 다음 번호로 저장", Path.GetFileName(path),
                  "RunStats_" + id[0] + "_" + (int.Parse(id[2]) + 1).ToString("000") + ".csv");
        CheckBool("F3 특수문자 이스케이프",
                  File.ReadAllText(path).Contains(",\"쉼표,\"\"따옴표\"\"\n줄바꿈\",N,1\r\n"), true);
        byte[] bytes = File.ReadAllBytes(path);
        CheckBool("F4 UTF-8 BOM", bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, true);
        recorder.OnEnable();
    }

    // ===== G. 기록 오류가 나도 게임은 계속된다 =====
    private void TestErrors()
    {
        Debug.Log("--- G. 기록 오류 (아래 '[RunStats] 기록 실패' 빨간 로그 3줄은 일부러 만든 것 = 정상) ---");

        // 알림 처리 중 오류: 기록기의 연결을 일부러 끊는다 (피해 1줄 + 카드 1줄)
        NewRun(0, 1);
        SetEnemies(100);
        Observe();
        recorder.combat = null;
        CheckBool("G1 기록 오류여도 카드 사용 성공", PlayTemp(hit, false), true);
        Check("G2 피해도 정상 적용", combat.livingEnemies[0].combatant.currentHp, 94);
        recorder.combat = combat;

        // 저장 오류: 이미 "파일"인 경로를 폴더로 지정한다
        string badFolder = Path.Combine(folder, "not_a_folder");
        File.WriteAllText(badFolder, "x");
        string lastPath = recorder.LastSavedPath;
        recorder.outputFolderOverride = badFolder;
        Win();
        CheckBool("G3 저장 실패여도 런 클리어", run.runState == RunState.Cleared, true);
        CheckText("G4 저장된 파일 없음", recorder.LastSavedPath, lastPath);
        recorder.outputFolderOverride = folder;
        NewRun(0, 3);
        CheckBool("G5 다음 런은 정상 기록", run.runState == RunState.InBattle && recorder.IsRecording, true);

        recorder.OnDisable();
        recorder.OnEnable();
        recorder.recordEnabled = false;
        int files = FileCount();
        NewRun(0, 1);
        Win();
        CheckBool("G6 recordEnabled 끄면 기록 없음", !recorder.IsRecording && FileCount() == files, true);
    }

    // ===== H. 기록 모드별 폴더와 씬 이름·모드 칸 (Phase 11-4, Docs/28 Q2) =====
    private void TestRecordMode()
    {
        Debug.Log("--- H. 기록 모드 (Production / Test) ---");
        CheckText("H1 Production 폴더 이름", RunStatsRecorder.GetModeFolderName(RunRecordMode.Production), "RunStats");
        CheckText("H2 Test 폴더 이름", RunStatsRecorder.GetModeFolderName(RunRecordMode.Test), "RunStats_Test");

        // persistentDataPath 대신 임시 폴더 아래 root를 쓴다 (실제 기록 폴더는 건드리지 않는다)
        string root = Path.Combine(folder, "root");
        string prodFolder = Path.Combine(root, "RunStats");
        string testFolder = Path.Combine(root, "RunStats_Test");
        recorder.recordEnabled = true;   // G에서 껐던 기록을 다시 켠다
        recorder.outputFolderOverride = "";
        recorder.outputRootOverride = root;
        recorder.recordMode = RunRecordMode.Production;
        string sceneName = gameObject.scene.name;

        // 1) Production: 오늘 날짜 001 가짜 기존 파일이 있으면 002로 저장 (덮어쓰기 없음)
        Directory.CreateDirectory(prodFolder);
        string today = System.DateTime.Now.ToString("yyyyMMdd");
        string oldFile = Path.Combine(prodFolder, "RunStats_" + today + "_001.csv");
        File.WriteAllText(oldFile, "기존 기록");
        NewRun(0, 1);
        string[] id = recorder.CurrentRunId.Split('_');   // 날짜_시각_순번
        Win();
        string path = recorder.LastSavedPath;
        CheckText("H3 Production → RunStats 폴더", DirOf(path), FullDir(prodFolder));
        CheckText("H4 기존 001 다음 번호(002)로 저장 (파일 이름|RunId 순번)",
                  Path.GetFileName(path) + "|" + (id.Length > 2 ? id[2] : "?"),
                  "RunStats_" + today + "_002.csv|002");
        CheckText("H5 기존 파일 내용 그대로", File.ReadAllText(oldFile), "기존 기록");
        Check("H6 RunStats_Test에는 파일 없음", CsvCount(testFolder), 0);

        // CSV 칸: RunSummary 맨 끝에만 SceneName·RecordMode (기존 0~9번 칸은 그대로)
        List<string[]> headers = ReadRows(path, "RecordType");
        string[] summaryHeader = headers.Count > 0 ? headers[0] : new string[0];
        Check("H7 RunSummary 제목 줄 12칸", summaryHeader.Length, 12);
        CheckText("H8 제목 줄 0~9번 기존과 같음", JoinSafe(summaryHeader, 0, 9),
                  "RecordType|RunId|Result|ReachedBattle|FinalHp|MaxHp|DeckCount|TotalTurns|StartTime|EndTime");
        CheckText("H9 제목 줄 끝 두 칸", JoinSafe(summaryHeader, 10, 11), "SceneName|RecordMode");
        List<string[]> summary = ReadRows(path, "RunSummary");
        string[] values = summary.Count > 0 ? summary[0] : new string[0];
        Check("H10 RunSummary 값 줄 12칸", values.Length, 12);
        CheckText("H11 SceneName = 테스트를 실행한 씬", JoinSafe(values, 10, 10), sceneName);
        CheckText("H12 RecordMode = Production", JoinSafe(values, 11, 11), "Production");
        Check("H13 Battle 제목 줄 16칸 그대로", headers.Count > 1 ? headers[1].Length : 0, 16);

        // 2) Test 모드
        recorder.recordMode = RunRecordMode.Test;
        NewRun(0, 1);
        Win();
        path = recorder.LastSavedPath;
        CheckText("H14 Test → RunStats_Test 폴더", DirOf(path), FullDir(testFolder));
        CheckText("H15 RecordMode = Test", SummaryCell(path, 11), "Test");

        // 3) Production으로 시작해서 런 도중 Test로 바꾸면 → 그 판 전체가 Test
        recorder.recordMode = RunRecordMode.Production;
        NewRun(0, 1);
        recorder.recordMode = RunRecordMode.Test;
        Win();
        path = recorder.LastSavedPath;
        CheckText("H16 도중 Test 전환 → RunStats_Test 폴더", DirOf(path), FullDir(testFolder));
        CheckText("H17 도중 Test 전환 → RecordMode = Test", SummaryCell(path, 11), "Test");
        Check("H18 RunStats 폴더 파일 수 그대로 (기존 1 + Production 1)", CsvCount(prodFolder), 2);

        // 4) outputFolderOverride가 있으면 모드와 상관없이 그 폴더 (봇 경로 보호)
        string overrideFolder = Path.Combine(folder, "override");
        recorder.outputFolderOverride = overrideFolder;
        recorder.recordMode = RunRecordMode.Test;
        NewRun(0, 1);
        Win();
        CheckText("H19 override 폴더에 저장 (Test 모드여도)", DirOf(recorder.LastSavedPath), FullDir(overrideFolder));
        Check("H20 root 아래 파일 수 변화 없음", CsvCount(prodFolder) + CsvCount(testFolder), 4);

        // 원래 설정으로 되돌린다
        recorder.outputFolderOverride = folder;
        recorder.outputRootOverride = "";
        recorder.recordMode = RunRecordMode.Production;
    }

    // ---------------------------------------------------------------
    // 준비 도우미
    // ---------------------------------------------------------------

    private void ListenDamaged(Combatant victim, int amount, int absorbed, int hpDamage)
    {
        damagedCount++;
        lastVictim = victim;
        lastAmount = amount;
        lastAbsorbed = absorbed;
        lastHpDamage = hpDamage;
        if (victim == combat.player.combatant)
        {
            playerTotal += amount;
            playerAbsorbed += absorbed;
            playerHpDamage += hpDamage;
        }
    }

    private void ListenCardPlayed(CardInstance card)
    {
        cardPlayedCount++;
        lastCard = card;
    }

    private string DamageText()
    {
        return lastAmount + "/" + lastAbsorbed + "/" + lastHpDamage;
    }

    // Update 대신 직접 관찰시킨다
    private void Observe()
    {
        if (recorder != null)
        {
            recorder.ObserveRunState();
        }
    }

    private void NewRun(int restAfter, int total)
    {
        run.restAfterBattle = restAfter;
        run.totalBattles = total;
        run.StartNewRun();
        Observe();
    }

    // 살아 있는 적의 체력을 정하고 방어도를 없앤다 (다음 전투가 다시 원래대로 되돌린다)
    private void SetEnemies(int hp)
    {
        foreach (EnemyController enemy in combat.livingEnemies)
        {
            enemy.combatant.maxHp = 100;
            enemy.combatant.currentHp = hp;
            enemy.combatant.block = 0;
        }
    }

    private void AddToHand(CardData data, bool upgraded)
    {
        CardInstance card = new CardInstance(data);
        card.isUpgraded = upgraded;
        combat.cardManager.hand.Add(card);
    }

    // 임시 카드를 손패에 넣고 가장 왼쪽의 살아 있는 적에게 쓴다
    private bool PlayTemp(CardData data, bool upgraded)
    {
        AddToHand(data, upgraded);
        combat.SelectEnemy(combat.enemies.IndexOf(combat.livingEnemies[0]));
        return combat.PlayCard(combat.cardManager.hand.Count - 1);
    }

    // 처치 카드로 이기고 결과를 확인한다
    private void Win()
    {
        for (int i = 0; i < 20 && combat.state == BattleState.PlayerTurn; i++)
        {
            PlayTemp(killer, false);
        }
        if (combat.state != BattleState.Victory)
        {
            Debug.LogWarning("[RunStatsTest] 전투 승리를 만들지 못했다. (" + combat.state + ")");
        }
        run.CheckBattleResult();
        Observe();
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
    // CSV 읽기 도우미 (특수문자가 없는 파일 전용)
    // ---------------------------------------------------------------

    private static List<string[]> ReadRows(string path, string recordType)
    {
        List<string[]> rows = new List<string[]>();
        foreach (string line in File.ReadAllLines(path))
        {
            string[] cells = line.Split(',');
            if (cells[0] == recordType)
            {
                rows.Add(cells);
            }
        }
        return rows;
    }

    // from번 칸부터 to번 칸까지를 | 로 이어 붙인다
    private static string Join(string[] cells, int from, int to)
    {
        return string.Join("|", cells, from, to - from + 1);
    }

    private static string FindCount(string path, string scope, string cardName, string upgraded)
    {
        foreach (string[] row in ReadRows(path, "CardUsage"))
        {
            if (row[2] == scope && row[3] == cardName && row[4] == upgraded)
            {
                return row[5];
            }
        }
        return "없음";
    }

    // from~to 칸을 | 로 잇는다. 칸이 모자라면 "없음" (칸 수가 틀려도 테스트가 멈추지 않게)
    private static string JoinSafe(string[] cells, int from, int to)
    {
        return cells.Length > to ? Join(cells, from, to) : "없음";
    }

    // RunSummary 값 줄의 index번 칸 (없으면 "없음")
    private static string SummaryCell(string path, int index)
    {
        List<string[]> rows = File.Exists(path) ? ReadRows(path, "RunSummary") : new List<string[]>();
        return rows.Count > 0 ? JoinSafe(rows[0], index, index) : "없음";
    }

    // 파일이 들어 있는 폴더 (경로 구분자 / \ 차이가 없도록 전체 경로로 맞춘다. 경로가 비면 "없음")
    private static string DirOf(string path)
    {
        return string.IsNullOrEmpty(path) ? "없음" : FullDir(Path.GetDirectoryName(path));
    }

    private static string FullDir(string dir)
    {
        return Path.GetFullPath(dir).TrimEnd('\\', '/');
    }

    // 폴더 안 CSV 파일 수 (폴더가 없으면 0)
    private static int CsvCount(string dir)
    {
        return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.csv").Length : 0;
    }

    private int FileCount()
    {
        return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.csv").Length : 0;
    }

    // ---------------------------------------------------------------
    // 정리 / 검사 도우미
    // ---------------------------------------------------------------

    private void CleanUp()
    {
        if (recorder != null)
        {
            recorder.outputFolderOverride = folder;   // 정리 중 저장이 생겨도 임시 폴더에만
            recorder.OnDisable();
            DestroyImmediate(recorder);
            recorder = null;
        }
        DestroyImmediate(run);
        run = null;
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
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);   // 이 테스트가 만든 임시 폴더만 지운다
        }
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
        if (combat.enemies.Count < 2 || combat.enemies[0] == null || combat.enemies[1] == null)
        {
            Debug.LogError("이 테스트는 CombatManager의 Enemies 리스트에 적 2마리가 필요하다.");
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
