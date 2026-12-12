using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>플레이 기록 종류 (Phase 11-4). 새 값은 맨 뒤에만 추가한다 (씬에 저장된 번호가 바뀌지 않게)</summary>
public enum RunRecordMode
{
    Production,   // 정식 플레이 기록 → RunStats 폴더
    Test          // 테스트 플레이 기록 → RunStats_Test 폴더
}

/// <summary>
/// Phase 8.5 플레이 기록 (기록 전용). 런이 끝날 때마다 CSV 파일 1개를 저장한다.
/// RunManager와 같은 오브젝트에 붙이고 combat, runManager를 연결한다. (씬 메뉴가 자동으로 해 준다)
///
/// 방법:
///  - 런·전투의 시작과 끝 = RunManager의 공개 상태(runState, currentBattle)를 매 프레임 관찰
///  - 피해·카드 사용·보상·휴식 = 게임 코드가 보내는 알림(event)을 받아서 더하기
/// 게임 상태는 읽기만 한다. 기록 중 오류가 나도 에러 로그만 남기고 게임은 계속된다.
///
/// 저장 폴더 (Phase 11-4):
///  - outputFolderOverride가 있으면 → 그 폴더 (봇·자동 테스트용, 모드와 상관없음)
///  - 없으면 → persistentDataPath(또는 outputRootOverride) 아래 모드별 폴더
///      Production = RunStats      (정식 플레이 기록. MainRun 기본값)
///      Test       = RunStats_Test (테스트 플레이 기록. MainRun_Test 기본값)
///  - 모드는 "저장할 때"의 recordMode를 따른다. 런 도중 Test로 바꾸면 그 판 전체가 Test 폴더에 저장된다.
///  - RunSummary 줄 맨 끝에 SceneName(씬 이름)과 RecordMode(Production/Test)를 적는다. 다른 칸 순서는 그대로.
/// </summary>
[DefaultExecutionOrder(100)]   // RunManager.Update 뒤에 실행 → 승리·패배를 같은 프레임에 본다
public class RunStatsRecorder : MonoBehaviour
{
    private const string NotAvailable = "N/A";   // 수집할 수 없거나 해당 없는 값 (0으로 쓰지 않는다)

    [Header("연결")]
    public CombatManager combat;
    public RunManager runManager;

    [Header("설정")]
    public bool recordEnabled = true;           // 끄면 기록하지 않는다
    public string outputFolderOverride = "";    // 테스트·봇용 저장 폴더. 있으면 모드와 상관없이 이 폴더에 저장
    public RunRecordMode recordMode = RunRecordMode.Production;   // MainRun에서 수치를 바꿔 테스트할 때는 Play 전에 Test로
    public string outputRootOverride = "";      // 테스트용. 비면 Application.persistentDataPath (그 아래 모드별 폴더)

    // ---------------------------------------------------------------
    // 기록 데이터
    // ---------------------------------------------------------------

    // 카드 사용 횟수 1줄 (이름 + 강화 여부가 같으면 합산)
    private class CardUse
    {
        public string cardName;
        public bool upgraded;
        public int count;
    }

    private class BattleRecord
    {
        public int number;
        public string enemies;
        public int enemyCount;
        public int turns;
        public int startHp;
        public int endHp;
        public int takenTotal, takenBlocked, takenHp;   // 플레이어가 받은 피해
        public int dealtTotal, dealtBlocked, dealtHp;   // 적에게 준 피해
        public bool takenHpKnown = true;                // false면 CSV에 N/A
        public bool dealtHpKnown = true;
        public int otherDamage;                         // 플레이어도 현재 적도 아닌 대상의 피해 (정상이면 0)
        public string result;
        public List<CardUse> cards = new List<CardUse>();
    }

    private class ChoiceRecord
    {
        public int battle;
        public string kind;
        public string cardName;
        public string value;
    }

    private class RunRecord
    {
        public string runId;
        public int sequence;            // 같은 날 몇 번째 기록인지
        public DateTime startTime;
        public CardInstance firstCard;  // 런 덱의 첫 카드. 새 런마다 새 객체라서 "런이 바뀌었는지" 알 수 있다
        public int lastBattleNumber;    // 마지막으로 시작한 전투 번호
        public int lastHp, lastMaxHp, lastDeckCount;   // 마지막으로 본 값 (도중에 새 런이 시작되면 이 값으로 저장)
        public List<BattleRecord> battles = new List<BattleRecord>();
        public List<CardUse> cards = new List<CardUse>();
        public List<ChoiceRecord> choices = new List<ChoiceRecord>();
    }

    private RunRecord run;               // 진행 중 런 (없으면 null)
    private BattleRecord battle;         // 진행 중 전투 (없으면 null)
    private CardInstance finishedCard;   // 이미 저장한 런의 첫 카드 (같은 런을 두 번 기록하지 않기 위해)

    // 마지막으로 본 체력. 쓰러뜨린 피해에서 "실제로 깎인 체력"을 구할 때 쓴다
    private readonly Dictionary<Combatant, int> lastHpOf = new Dictionary<Combatant, int>();

    // 구독한 상대를 기억해 두고, 해제할 때 같은 상대에게서 해제한다
    [NonSerialized] private bool isSubscribed;
    [NonSerialized] private CombatManager subscribedCombat;
    [NonSerialized] private RunManager subscribedRun;

    /// <summary>지금 기록 중인 런이 있는지</summary>
    public bool IsRecording { get { return run != null; } }

    /// <summary>지금 기록 중인 런의 번호 (없으면 빈 글)</summary>
    public string CurrentRunId { get { return run != null ? run.runId : ""; } }

    /// <summary>마지막으로 저장에 성공한 파일 경로 (없으면 빈 글)</summary>
    public string LastSavedPath { get; private set; } = "";

    // ---------------------------------------------------------------
    // Unity 기본 함수 (OnEnable·OnDisable은 자동 테스트도 직접 부르므로 public)
    // ---------------------------------------------------------------

    public void OnEnable()
    {
        Subscribe();
    }

    public void OnDisable()
    {
        Unsubscribe();
        SaveUnfinishedRun();
    }

    private void OnApplicationQuit()
    {
        SaveUnfinishedRun();   // 저장하면 run이 비므로 뒤이어 OnDisable이 와도 한 번만 저장된다
    }

    private void Update()
    {
        Subscribe();   // 이미 구독 중이면 아무 일도 없다
        ObserveRunState();
    }

    // ---------------------------------------------------------------
    // 구독 / 해제
    // ---------------------------------------------------------------

    private void Subscribe()
    {
        if (isSubscribed || combat == null || runManager == null)
        {
            return;
        }
        subscribedCombat = combat;
        subscribedRun = runManager;
        Combatant.Damaged += OnDamaged;
        subscribedCombat.CardPlayed += OnCardPlayed;
        subscribedRun.RewardChosen += OnRewardChosen;
        subscribedRun.RewardSkipped += OnRewardSkipped;
        subscribedRun.RestHealed += OnRestHealed;
        subscribedRun.RestUpgraded += OnRestUpgraded;
        isSubscribed = true;
    }

    private void Unsubscribe()
    {
        if (!isSubscribed)
        {
            return;
        }
        Combatant.Damaged -= OnDamaged;
        subscribedCombat.CardPlayed -= OnCardPlayed;
        subscribedRun.RewardChosen -= OnRewardChosen;
        subscribedRun.RewardSkipped -= OnRewardSkipped;
        subscribedRun.RestHealed -= OnRestHealed;
        subscribedRun.RestUpgraded -= OnRestUpgraded;
        subscribedCombat = null;
        subscribedRun = null;
        isSubscribed = false;
    }

    // ---------------------------------------------------------------
    // 런·전투 경계 관찰
    // ---------------------------------------------------------------

    /// <summary>런 상태를 한 번 관찰한다. 매 프레임 Update가 부른다. (자동 테스트는 직접 부른다)</summary>
    public void ObserveRunState()
    {
        try
        {
            Observe();
        }
        catch (Exception e)
        {
            LogRecordError("런 상태 관찰", e);
        }
    }

    private void Observe()
    {
        if (combat == null || runManager == null)
        {
            return;
        }
        if (!recordEnabled)
        {
            SaveUnfinishedRun();   // 도중에 껐으면 그때까지의 기록만 남긴다
            return;
        }

        RunState state = runManager.runState;
        int number = runManager.currentBattle;
        List<CardInstance> deck = combat.cardManager.runDeck;
        CardInstance firstCard = deck.Count > 0 ? deck[0] : null;

        // 1) 런 도중에 새 런이 시작됐으면 이전 런을 중단으로 저장한다
        if (run != null && (firstCard != run.firstCard || number < run.lastBattleNumber))
        {
            SaveRun("Abandoned");
        }

        // 2) 런 시작
        if (run == null)
        {
            bool alreadySaved = firstCard != null && firstCard == finishedCard;
            if (state != RunState.InBattle || number != 1 || alreadySaved)
            {
                return;
            }
            BeginRun(firstCard);
        }

        // 3) 전투 시작 / 종료
        if (state == RunState.InBattle)
        {
            if (number > run.lastBattleNumber)
            {
                EndBattle("Victory");   // 안전장치: 이전 전투의 끝을 못 봤다면 먼저 마감 (이겨야만 다음 전투로 간다)
                BeginBattle(number);
            }
            TakeSnapshot();
        }
        else
        {
            TakeSnapshot();
            EndBattle(state == RunState.Failed ? "Defeat" : "Victory");
        }

        // 4) 런 종료
        if (state == RunState.Cleared || state == RunState.Failed)
        {
            SaveRun(state.ToString());
        }
    }

    private void BeginRun(CardInstance firstCard)
    {
        DateTime now = DateTime.Now;
        int sequence = FindNextSequence(now);
        run = new RunRecord();
        run.startTime = now;
        run.sequence = sequence;
        run.runId = now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + "_" + sequence.ToString("000");
        run.firstCard = firstCard;
        battle = null;
    }

    private void BeginBattle(int number)
    {
        List<string> names = new List<string>();
        foreach (EnemyController enemy in combat.livingEnemies)
        {
            string enemyName = enemy.combatant.displayName;
            names.Add(string.IsNullOrEmpty(enemyName) ? NotAvailable : enemyName);
        }

        battle = new BattleRecord();
        battle.number = number;
        battle.enemies = string.Join(" / ", names);
        battle.enemyCount = names.Count;
        battle.startHp = combat.player.combatant.currentHp;
        run.battles.Add(battle);
        run.lastBattleNumber = number;
        lastHpOf.Clear();   // 지난 전투의 적은 잊는다
    }

    private void EndBattle(string result)
    {
        if (battle == null)
        {
            return;
        }
        battle.endHp = run.lastHp;
        battle.result = result;
        battle = null;
    }

    // 지금 값을 기억해 둔다 (체력, 덱 장수, 턴 수)
    private void TakeSnapshot()
    {
        Combatant player = combat.player.combatant;
        run.lastHp = player.currentHp;
        run.lastMaxHp = player.maxHp;
        run.lastDeckCount = combat.cardManager.runDeck.Count;
        if (battle == null)
        {
            return;
        }
        battle.turns = combat.turnCount;
        lastHpOf[player] = player.currentHp;
        foreach (EnemyController enemy in combat.enemies)
        {
            if (enemy != null)
            {
                lastHpOf[enemy.combatant] = enemy.combatant.currentHp;
            }
        }
    }

    // ---------------------------------------------------------------
    // 알림 처리 (예외가 게임 코드로 나가지 않도록 전부 try-catch)
    // ---------------------------------------------------------------

    private void OnDamaged(Combatant victim, int amount, int absorbed, int hpDamage)
    {
        if (!recordEnabled || battle == null)
        {
            return;
        }
        try
        {
            if (victim == combat.player.combatant)
            {
                // 플레이어가 맞았다 = 적의 공격
                battle.takenTotal += amount;
                battle.takenBlocked += absorbed;
                int lost = GetActualHpLoss(victim, hpDamage);
                if (lost >= 0) battle.takenHp += lost;
                else battle.takenHpKnown = false;
            }
            else if (IsCurrentEnemy(victim))
            {
                // 적이 맞았다 = 플레이어의 카드 공격
                battle.dealtTotal += amount;
                battle.dealtBlocked += absorbed;
                int lost = GetActualHpLoss(victim, hpDamage);
                if (lost >= 0) battle.dealtHp += lost;
                else battle.dealtHpKnown = false;
            }
            else
            {
                battle.otherDamage += amount;
            }
            TakeSnapshot();
        }
        catch (Exception e)
        {
            LogRecordError("피해", e);
        }
    }

    private bool IsCurrentEnemy(Combatant victim)
    {
        foreach (EnemyController enemy in combat.enemies)
        {
            if (enemy != null && enemy.combatant == victim)
            {
                return true;
            }
        }
        return false;
    }

    // 실제로 깎인 체력. hpDamage에는 남은 체력보다 큰 "초과 피해"가 들어 있으므로 쓰러졌을 때는 직전 체력까지만 센다.
    // 직전 체력을 몰라서 구할 수 없으면 -1
    private int GetActualHpLoss(Combatant victim, int hpDamage)
    {
        if (hpDamage == 0 || victim.currentHp > 0)
        {
            return hpDamage;   // 살아 있으면 초과 피해가 없다
        }
        int before;
        return lastHpOf.TryGetValue(victim, out before) ? Mathf.Min(hpDamage, before) : -1;
    }

    private void OnCardPlayed(CardInstance card)
    {
        if (!recordEnabled || battle == null)
        {
            return;
        }
        try
        {
            AddCardUse(battle.cards, card);
            AddCardUse(run.cards, card);
            TakeSnapshot();
        }
        catch (Exception e)
        {
            LogRecordError("카드 사용", e);
        }
    }

    private static void AddCardUse(List<CardUse> list, CardInstance card)
    {
        string cardName = card.data.cardName;   // "+"가 붙지 않은 원래 이름 (강화 여부는 따로 적는다)
        foreach (CardUse use in list)
        {
            if (use.cardName == cardName && use.upgraded == card.isUpgraded)
            {
                use.count++;
                return;
            }
        }
        list.Add(new CardUse { cardName = cardName, upgraded = card.isUpgraded, count = 1 });
    }

    private void OnRewardChosen(CardData card)
    {
        AddChoice("Reward", card, NotAvailable);
    }

    private void OnRewardSkipped()
    {
        AddChoice("Skip", null, NotAvailable);
    }

    private void OnRestHealed(int amount)
    {
        AddChoice("RestHeal", null, amount.ToString());
    }

    private void OnRestUpgraded(CardInstance card, int before, int after)
    {
        AddChoice("RestUpgrade", card != null ? card.data : null, before + "→" + after);
    }

    private void AddChoice(string kind, CardData card, string value)
    {
        if (!recordEnabled || run == null)
        {
            return;
        }
        try
        {
            ChoiceRecord choice = new ChoiceRecord();
            // 알림이 올 때 currentBattle은 이미 다음 전투일 수 있으므로, 기록기가 마지막으로 본 전투 번호를 쓴다
            choice.battle = run.lastBattleNumber;
            choice.kind = kind;
            choice.cardName = card != null ? card.cardName : NotAvailable;
            choice.value = value;
            run.choices.Add(choice);
        }
        catch (Exception e)
        {
            LogRecordError("선택", e);
        }
    }

    // ---------------------------------------------------------------
    // CSV 저장
    // ---------------------------------------------------------------

    private void SaveUnfinishedRun()
    {
        if (run != null)
        {
            SaveRun("Abandoned");
        }
    }

    // 진행 중 런을 마감하고 저장한다. 저장에 실패해도 런은 비운다 (같은 런을 매 프레임 다시 저장하지 않게)
    private void SaveRun(string result)
    {
        EndBattle("Abandoned");   // 아직 안 끝난 전투가 있을 때만 동작
        RunRecord finished = run;
        finishedCard = finished.firstCard;
        run = null;
        lastHpOf.Clear();

        try
        {
            // 씬 이름과 기록 모드는 저장하는 순간의 값을 쓴다
            LastSavedPath = WriteNewFile(finished, BuildCsv(finished, result, DateTime.Now, gameObject.scene.name, recordMode.ToString()));
            Debug.Log("[RunStats] 플레이 기록 저장 (" + result + "): " + LastSavedPath);
        }
        catch (Exception e)
        {
            LogRecordError("CSV 저장", e);
        }
    }

    private static string BuildCsv(RunRecord data, string result, DateTime endTime, string sceneName, string recordModeText)
    {
        int totalTurns = 0;
        foreach (BattleRecord b in data.battles)
        {
            totalTurns += b.turns;
        }

        // 기록 종류마다 열이 다르므로 종류별로 제목 줄을 둔다
        StringBuilder csv = new StringBuilder();
        // Phase 11-4: SceneName·RecordMode는 맨 끝에만 붙인다 (기존 칸 번호가 바뀌지 않게)
        AddRow(csv, "RecordType", "RunId", "Result", "ReachedBattle", "FinalHp", "MaxHp", "DeckCount", "TotalTurns", "StartTime", "EndTime",
               "SceneName", "RecordMode");
        AddRow(csv, "RunSummary", data.runId, result, data.lastBattleNumber, data.lastHp, data.lastMaxHp, data.lastDeckCount, totalTurns,
               TimeText(data.startTime), TimeText(endTime), sceneName, recordModeText);

        AddRow(csv, "RecordType", "RunId", "Battle", "Enemies", "EnemyCount", "Turns", "StartHp", "EndHp",
               "TakenTotal", "TakenBlocked", "TakenHp", "DealtTotal", "DealtBlocked", "DealtHp", "OtherDamage", "Result");
        foreach (BattleRecord b in data.battles)
        {
            AddRow(csv, "Battle", data.runId, b.number, b.enemies, b.enemyCount, b.turns, b.startHp, b.endHp,
                   b.takenTotal, b.takenBlocked, b.takenHpKnown ? b.takenHp.ToString() : NotAvailable,
                   b.dealtTotal, b.dealtBlocked, b.dealtHpKnown ? b.dealtHp.ToString() : NotAvailable,
                   b.otherDamage, b.result);
        }

        AddRow(csv, "RecordType", "RunId", "Scope", "Card", "Upgraded", "Count");
        foreach (BattleRecord b in data.battles)
        {
            AddCardRows(csv, data.runId, "Battle " + b.number, b.cards);
        }
        AddCardRows(csv, data.runId, "Run", data.cards);

        AddRow(csv, "RecordType", "RunId", "Battle", "Kind", "Card", "Value");
        foreach (ChoiceRecord c in data.choices)
        {
            AddRow(csv, "Choice", data.runId, c.battle, c.kind, c.cardName, c.value);
        }
        return csv.ToString();
    }

    private static void AddCardRows(StringBuilder csv, string runId, string scope, List<CardUse> cards)
    {
        foreach (CardUse use in cards)
        {
            AddRow(csv, "CardUsage", runId, scope, use.cardName, use.upgraded ? "Y" : "N", use.count);
        }
    }

    private static void AddRow(StringBuilder csv, params object[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0)
            {
                csv.Append(',');
            }
            csv.Append(EscapeCsv(Convert.ToString(values[i], CultureInfo.InvariantCulture)));
        }
        csv.Append("\r\n");
    }

    // 쉼표·따옴표·줄바꿈이 있으면 큰따옴표로 감싸고, 안쪽 따옴표는 두 번 쓴다
    private static string EscapeCsv(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
        {
            return text;
        }
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    private static string TimeText(DateTime time)
    {
        return time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>기록 모드별 폴더 이름. Production = "RunStats" (기존 폴더 그대로), Test = "RunStats_Test"</summary>
    public static string GetModeFolderName(RunRecordMode mode)
    {
        return mode == RunRecordMode.Test ? "RunStats_Test" : "RunStats";
    }

    // 저장 폴더: override가 있으면 그 폴더, 없으면 (root 또는 persistentDataPath)/모드별 폴더
    private string GetFolder()
    {
        if (!string.IsNullOrEmpty(outputFolderOverride))
        {
            return outputFolderOverride;   // 봇·자동 테스트 경로 (기존 동작)
        }
        string root = string.IsNullOrEmpty(outputRootOverride) ? Application.persistentDataPath : outputRootOverride;
        return Path.Combine(root, GetModeFolderName(recordMode));
    }

    private static string FilePrefix(DateTime date)
    {
        return "RunStats_" + date.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "_";
    }

    // 같은 날 저장된 파일 중 가장 큰 번호 + 1
    private int FindNextSequence(DateTime date)
    {
        int max = 0;
        string folder = GetFolder();
        if (Directory.Exists(folder))
        {
            string prefix = FilePrefix(date);
            foreach (string path in Directory.GetFiles(folder, prefix + "*.csv"))
            {
                int number;
                if (int.TryParse(Path.GetFileNameWithoutExtension(path).Substring(prefix.Length), out number))
                {
                    max = Mathf.Max(max, number);
                }
            }
        }
        return max + 1;
    }

    // 새 파일로만 저장한다. 같은 이름이 이미 있으면 번호를 올린다 (덮어쓰기 금지)
    private string WriteNewFile(RunRecord data, string csv)
    {
        string folder = GetFolder();
        Directory.CreateDirectory(folder);

        int number = data.sequence;
        string path = Path.Combine(folder, FilePrefix(data.startTime) + number.ToString("000") + ".csv");
        while (File.Exists(path))
        {
            number++;
            path = Path.Combine(folder, FilePrefix(data.startTime) + number.ToString("000") + ".csv");
        }

        // CreateNew = 파일이 이미 있으면 덮어쓰지 않고 오류 / UTF8Encoding(true) = BOM 포함 (엑셀 한글 깨짐 방지)
        using (FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
        using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(true)))
        {
            writer.Write(csv);
        }
        return path;
    }

    private static void LogRecordError(string what, Exception e)
    {
        Debug.LogError("[RunStats] 기록 실패 (" + what + ") - 게임은 계속 진행된다: " + e);
    }
}
