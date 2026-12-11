using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 자동 플레이 봇 (밸런스 비교용, 에디터 전용): 메뉴 Tools > Math Roguelike > Auto Play (Bot)
///
/// MainRun 씬을 열고 정해진 규칙으로 런을 반복한다. 휴식에서 회복만 / 강화만 고르는 두 조건을 같은 시드로 비교한다.
/// 같은 시드끼리는 휴식 전까지 카드 순서·보상·플레이가 똑같다.
/// 플레이 방식은 두 가지: 수비형(예고 피해를 모두 막으려 함) / 공격형(절반까지만 막고 공격 우선. 사람이 플레이한 턴 수에 맞춤)
/// 게임 규칙은 기존 함수(PlayCard, EndPlayerTurn, ChooseReward 등)를 그대로 부르고, 기록은 RunStatsRecorder가 한다.
/// 끝나면 씬을 저장하지 않고 다시 연다. (씬·에셋은 바뀌지 않는다)
/// </summary>
public static class AutoPlayMenu
{
    private const string MenuName = "Auto Play (Bot)";
    private const string ScenePath = "Assets/Scenes/MainRun.unity";

    private const int RunsPerCondition = 200;   // 조건마다 몇 판 (시드 1번부터)
    private const int MaxTurnsPerBattle = 100;  // 멈춤 방지: 한 전투의 최대 턴
    private const int MaxCardsPerTurn = 50;     // 멈춤 방지: 한 턴의 최대 카드 수

    // 고르는 순서 (앞에 있을수록 먼저)
    private static readonly string[] RewardOrder = { "곱셈 증폭", "속공", "덧셈 강화" };   // 셋 다 없으면 건너뛰기
    private static readonly string[] UpgradeOrder = { "곱셈 증폭", "강타", "타격" };       // 셋 다 없으면 첫 번째 카드

    /// <summary>봇의 플레이 방식</summary>
    private enum BotStyle
    {
        Defensive,    // 수비형
        Aggressive    // 공격형
    }

    /// <summary>플레이 방식 하나의 기록 (회복만 / 강화만)</summary>
    private class StyleResult
    {
        public BotStyle style;
        public string healFolder;
        public string upgradeFolder;
        public List<RunResult> heal = new List<RunResult>();
        public List<RunResult> upgrade = new List<RunResult>();
    }

    /// <summary>런 1판의 결과</summary>
    private class RunResult
    {
        public int seed;
        public bool cleared;
        public string stuckReason;      // null이면 정상 종료
        public bool reachedRest;
        public int restHp;              // 휴식에 들어갈 때 HP
        public string traceUntilRest;   // 휴식 전까지 한 행동 (휴식에 못 갔으면 전체)
        public int finalHp;
        public int totalTurns;
        public int firstBattleTurns;    // 전투 1의 턴 수 (사람 기록과 비교용)
        public StringBuilder trace = new StringBuilder();   // 사용한 카드·HP를 순서대로 적은 글 (같은 플레이인지 비교용)
    }

    // ---------------------------------------------------------------
    // 메뉴
    // ---------------------------------------------------------------

    [MenuItem("Tools/Math Roguelike/" + MenuName)]
    public static void AutoPlay()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(MenuName, "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog(MenuName, "MainRun 씬이 없습니다.\n" + ScenePath, "확인");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;   // 사용자가 취소
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        RunManager run = FindInScene<RunManager>(scene);
        RunStatsRecorder recorder = FindInScene<RunStatsRecorder>(scene);
        if (run == null || run.combat == null || recorder == null)
        {
            Debug.LogError("[봇] MainRun 씬에 RunManager 또는 RunStatsRecorder가 없다. Build MainRun Scene을 먼저 실행하자.");
            return;
        }

        string root = Path.Combine(Application.persistentDataPath, "RunStats_Bot",
                                   System.DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        List<StyleResult> styles = new List<StyleResult>();
        foreach (BotStyle style in new[] { BotStyle.Defensive, BotStyle.Aggressive })
        {
            StyleResult item = new StyleResult();
            item.style = style;
            item.healFolder = Path.Combine(root, style.ToString(), "Heal");
            item.upgradeFolder = Path.Combine(root, style.ToString(), "Upgrade");
            styles.Add(item);
        }
        bool sameTwice = true;
        bool finished = true;

        Random.State oldRandom = Random.state;
        LogType oldFilter = Debug.unityLogger.filterLogType;
        Debug.unityLogger.filterLogType = LogType.Error;   // 실행 중에는 에러만 표시 (일반 로그가 수십만 줄 쌓이지 않게)
        try
        {
            // 자동 점검: 시드 1을 두 번 플레이해서 똑같은지 확인한다 (기록하지 않음)
            recorder.recordEnabled = false;
            foreach (StyleResult item in styles)
            {
                string first = PlayRun(run, recorder, item.style, 1, true).trace.ToString();
                string second = PlayRun(run, recorder, item.style, 1, true).trace.ToString();
                sameTwice = sameTwice && first == second;
            }

            if (sameTwice)
            {
                recorder.recordEnabled = true;
                foreach (StyleResult item in styles)
                {
                    // 사용자가 취소하면 finished가 false가 되어 남은 조건은 건너뛴다
                    finished = finished && PlayCondition(run, recorder, item.style, false, item.healFolder, item.heal);
                    finished = finished && PlayCondition(run, recorder, item.style, true, item.upgradeFolder, item.upgrade);
                }
            }
        }
        finally
        {
            // 중간에 오류가 나도 항상 원래대로 되돌린다
            recorder.OnDisable();
            EditorUtility.ClearProgressBar();
            Debug.unityLogger.filterLogType = oldFilter;
            Random.state = oldRandom;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 저장하지 않고 다시 연다
        }

        if (!sameTwice)
        {
            Debug.LogError("[봇] 자동 점검 실패: 같은 시드인데 결과가 다르다. 비교할 수 없어서 시작하지 않았다.");
            return;
        }
        PrintSummary(styles, root, finished);
    }

    // 한 조건(회복만 / 강화만)을 시드 1번부터 플레이한다. 사용자가 취소하면 false
    private static bool PlayCondition(RunManager run, RunStatsRecorder recorder, BotStyle style, bool chooseUpgrade,
                                      string folder, List<RunResult> results)
    {
        recorder.outputFolderOverride = folder;
        recorder.OnEnable();   // Play 모드가 아니면 Unity가 부르지 않으므로 직접 부른다
        bool completed = true;
        for (int seed = 1; seed <= RunsPerCondition; seed++)
        {
            string title = "자동 플레이: " + StyleName(style) + " / 휴식에서 " + (chooseUpgrade ? "강화" : "회복");
            if (EditorUtility.DisplayCancelableProgressBar(title, seed + " / " + RunsPerCondition + "판", (float)seed / RunsPerCondition))
            {
                completed = false;
                break;
            }
            results.Add(PlayRun(run, recorder, style, seed, chooseUpgrade));
        }
        recorder.OnDisable();   // 폴더를 바꾸기 전에 중단된 판이 남아 있으면 저장한다
        return completed;
    }

    // ---------------------------------------------------------------
    // 런 1판
    // ---------------------------------------------------------------

    private static RunResult PlayRun(RunManager run, RunStatsRecorder recorder, BotStyle style, int seed, bool chooseUpgrade)
    {
        RunResult result = new RunResult();
        result.seed = seed;
        CombatManager combat = run.combat;

        Random.InitState(seed);   // 카드 섞기 난수
        run.rewardSeed = seed;    // 보상 난수
        run.forceLinearMode = true;   // (Phase 11) 봇은 기존 직선 진행으로 플레이한다. 런타임 전용이라 씬에 저장되지 않는다
        run.StartNewRun();
        recorder.ObserveRunState();

        while (result.stuckReason == null && run.runState != RunState.Cleared && run.runState != RunState.Failed)
        {
            switch (run.runState)
            {
                case RunState.InBattle:
                    PlayBattle(combat, recorder, style, result);
                    result.totalTurns += combat.turnCount;
                    if (run.currentBattle == 1)
                    {
                        result.firstBattleTurns = combat.turnCount;
                    }
                    run.CheckBattleResult();
                    if (result.stuckReason == null && run.runState == RunState.InBattle)
                    {
                        result.stuckReason = "전투가 끝났는데 런 상태가 바뀌지 않음";
                    }
                    break;
                case RunState.BattleWon:
                    ChooseReward(run, result);
                    break;
                case RunState.Resting:
                    result.reachedRest = true;
                    result.restHp = combat.player.combatant.currentHp;
                    result.traceUntilRest = result.trace.ToString();
                    ChooseRest(run, result, chooseUpgrade);
                    break;
                default:
                    result.stuckReason = "예상하지 못한 런 상태 " + run.runState;
                    break;
            }
            recorder.ObserveRunState();
        }

        result.cleared = run.runState == RunState.Cleared;
        result.finalHp = combat.player.combatant.currentHp;
        result.trace.Append("끝 ").Append(run.runState).Append(' ').Append(result.finalHp);
        if (!result.reachedRest)
        {
            result.traceUntilRest = result.trace.ToString();
        }
        return result;
    }

    private static void PlayBattle(CombatManager combat, RunStatsRecorder recorder, BotStyle style, RunResult result)
    {
        while (combat.state == BattleState.PlayerTurn)
        {
            if (combat.turnCount > MaxTurnsPerBattle)
            {
                result.stuckReason = "한 전투가 " + MaxTurnsPerBattle + "턴을 넘음";
                return;
            }

            int cards = 0;
            while (combat.state == BattleState.PlayerTurn)
            {
                int target;
                int index = ChooseCard(combat, style, out target);
                if (index < 0)
                {
                    break;   // 쓸 카드가 없다 → 턴 종료
                }
                cards++;
                if (cards > MaxCardsPerTurn)
                {
                    result.stuckReason = "한 턴에 카드를 " + MaxCardsPerTurn + "장 넘게 사용";
                    return;
                }

                string cardName = combat.cardManager.hand[index].Name;
                if (target >= 0)
                {
                    combat.SelectEnemy(target);
                }
                if (!combat.PlayCard(index))
                {
                    result.stuckReason = "쓸 수 있다고 본 카드가 거절됨: " + cardName;
                    return;
                }
                result.trace.Append(cardName).Append('>').Append(target).Append(' ');
            }

            combat.EndPlayerTurn();   // 이미 이겼으면 아무 일도 없다
            recorder.ObserveRunState();
            result.trace.Append("| HP ").Append(combat.player.combatant.currentHp).Append(" | ");
        }
    }

    // ---------------------------------------------------------------
    // 봇의 판단 (화면에 보이는 정보만 쓴다. 뽑기 더미의 순서는 보지 않는다)
    // ---------------------------------------------------------------

    /// <summary>
    /// 지금 쓸 카드의 손패 번호를 고른다. 없으면 -1. target = 공격할 적의 칸 번호 (공격이 아니면 -1)
    /// </summary>
    private static int ChooseCard(CombatManager combat, BotStyle style, out int target)
    {
        target = -1;
        List<CardInstance> hand = combat.cardManager.hand;
        int energy = combat.player.energy;
        Combatant player = combat.player.combatant;

        // 1) 공격을 예고한 적을 카드 한 장으로 쓰러뜨릴 수 있으면 공격 (되는 카드 중 비용이 가장 낮은 것)
        int best = -1;
        foreach (EnemyController enemy in combat.livingEnemies)
        {
            if (GetIncomingDamage(enemy) <= 0)
            {
                continue;
            }
            int toughness = enemy.combatant.currentHp + enemy.combatant.block;
            for (int i = 0; i < hand.Count; i++)
            {
                CardInstance card = hand[i];
                if (card.Type == CardType.Attack && card.TargetType == TargetType.SingleEnemy && card.Cost <= energy
                    && player.GetFinalCardAttack(card.Value) >= toughness
                    && (best < 0 || card.Cost < hand[best].Cost))
                {
                    best = i;
                    target = combat.enemies.IndexOf(enemy);
                }
            }
        }
        if (best >= 0)
        {
            return best;
        }

        // 2) 수비. 수비형: 예고 피해를 다 막을 때까지 / 공격형: 절반을 막을 때까지
        int incoming = 0;
        foreach (EnemyController enemy in combat.livingEnemies)
        {
            incoming += GetIncomingDamage(enemy);
        }
        bool aggressive = style == BotStyle.Aggressive;
        int defend = incoming > player.block ? FindAffordable(hand, CardType.Defend, energy) : -1;
        if (defend >= 0 && (!aggressive || player.block * 2 < incoming))
        {
            return defend;
        }

        // 3) 쓴 뒤에도 에너지로 낼 공격 카드가 남으면 자기 강화 (같은 효과가 이미 걸려 있으면 쓰지 않는다)
        for (int i = 0; i < hand.Count; i++)
        {
            CardInstance card = hand[i];
            if (card.Type == CardType.Buff && card.TargetType == TargetType.Self && card.Cost <= energy
                && player.FindStatus(card.StatusEffect) == null
                && HasPaidAttack(hand, energy - card.Cost))
            {
                return i;
            }
        }

        // 4) 재정렬 (카드 뽑기). 공격형은 공격을 먼저 하므로 6)에서 쓴다
        int special = FindAffordable(hand, CardType.Special, energy);
        if (special >= 0 && !aggressive)
        {
            return special;
        }

        // 5) 피해가 가장 큰 공격 카드로, HP + 방어도가 가장 낮은 적을 공격
        for (int i = 0; i < hand.Count; i++)
        {
            CardInstance card = hand[i];
            if (card.Type == CardType.Attack && card.TargetType != TargetType.Self && card.Cost <= energy
                && (best < 0 || card.Value > hand[best].Value))
            {
                best = i;
            }
        }
        if (best >= 0)
        {
            target = FindWeakestEnemy(combat);
            return best;
        }

        // 6) 공격형만: 공격할 카드가 없으면 남은 에너지로 재정렬 → 수비
        //    (수비형은 위에서 이미 다 썼으므로 여기까지 오면 둘 다 -1이다)
        return special >= 0 ? special : defend;
    }

    // 이 적이 예고한 공격 피해 (공격 예고가 아니면 0)
    private static int GetIncomingDamage(EnemyController enemy)
    {
        EnemyActionData action = enemy.NextAction;
        return action != null && action.type == EnemyActionType.Attack ? enemy.GetFinalValue(action) : 0;
    }

    private static int FindAffordable(List<CardInstance> hand, CardType type, int energy)
    {
        for (int i = 0; i < hand.Count; i++)
        {
            if (hand[i].Type == type && hand[i].Cost <= energy)
            {
                return i;
            }
        }
        return -1;
    }

    // 남은 에너지로 낼 수 있는, 비용 1 이상의 공격 카드가 있는지 (0코스트 속공만 남았을 때 강화를 낭비하지 않게)
    private static bool HasPaidAttack(List<CardInstance> hand, int energy)
    {
        foreach (CardInstance card in hand)
        {
            if (card.Type == CardType.Attack && card.Cost > 0 && card.Cost <= energy)
            {
                return true;
            }
        }
        return false;
    }

    private static int FindWeakestEnemy(CombatManager combat)
    {
        EnemyController weakest = null;
        foreach (EnemyController enemy in combat.livingEnemies)
        {
            if (weakest == null || enemy.combatant.currentHp + enemy.combatant.block
                                   < weakest.combatant.currentHp + weakest.combatant.block)
            {
                weakest = enemy;
            }
        }
        return combat.enemies.IndexOf(weakest);
    }

    private static void ChooseReward(RunManager run, RunResult result)
    {
        foreach (string cardName in RewardOrder)
        {
            for (int i = 0; i < run.currentRewardOffer.Count; i++)
            {
                if (run.currentRewardOffer[i].cardName == cardName)
                {
                    result.trace.Append("보상 ").Append(cardName).Append(' ');
                    if (!run.ChooseReward(i))
                    {
                        result.stuckReason = "보상 선택이 거절됨: " + cardName;
                    }
                    return;
                }
            }
        }
        result.trace.Append("건너뛰기 ");
        if (!run.SkipReward())
        {
            result.stuckReason = "보상 건너뛰기가 거절됨";
        }
    }

    private static void ChooseRest(RunManager run, RunResult result, bool chooseUpgrade)
    {
        if (!chooseUpgrade)
        {
            result.trace.Append("회복 ");
            if (!run.RestHeal())
            {
                result.stuckReason = "휴식 회복이 거절됨";
            }
            return;
        }

        List<CardInstance> candidates = run.GetRestUpgradeCandidates();
        if (candidates.Count == 0)
        {
            result.stuckReason = "강화할 카드가 없음";
            return;
        }
        CardInstance chosen = null;
        foreach (string cardName in UpgradeOrder)
        {
            chosen = candidates.Find(card => card.data.cardName == cardName);
            if (chosen != null)
            {
                break;
            }
        }
        if (chosen == null)
        {
            chosen = candidates[0];
        }
        result.trace.Append("강화 ").Append(chosen.data.cardName).Append(' ');
        if (!run.RestUpgrade(chosen))
        {
            result.stuckReason = "휴식 강화가 거절됨";
        }
    }

    // ---------------------------------------------------------------
    // 요약
    // ---------------------------------------------------------------

    private static string StyleName(BotStyle style)
    {
        return style == BotStyle.Aggressive ? "공격형" : "수비형";
    }

    private static void PrintSummary(List<StyleResult> styles, string root, bool finished)
    {
        int problems = 0;
        foreach (StyleResult item in styles)
        {
            string label = StyleName(item.style);
            problems += PrintCondition(label + " 회복만", item.heal, item.healFolder);
            problems += PrintCondition(label + " 강화만", item.upgrade, item.upgradeFolder);
            problems += PrintPairs(label, item.heal, item.upgrade);
        }

        string ending = "[봇] " + (finished ? "완료" : "사용자가 취소함 (여기까지의 기록은 저장됨)") + " - 문제 " + problems
                        + "개, CSV 위치: " + root;
        if (problems == 0)
        {
            Debug.Log(ending);
        }
        else
        {
            Debug.LogError(ending);
        }
    }

    // 같은 시드끼리 비교하고 (휴식까지 간 판만. 그 전에 끝난 판은 두 조건이 똑같다), 문제 수를 돌려준다
    private static int PrintPairs(string label, List<RunResult> heal, List<RunResult> upgrade)
    {
        int problems = 0, pairs = 0, both = 0, onlyHeal = 0, onlyUpgrade = 0, neither = 0;
        for (int i = 0; i < Mathf.Min(heal.Count, upgrade.Count); i++)
        {
            RunResult h = heal[i];
            RunResult u = upgrade[i];
            if (h.traceUntilRest != u.traceUntilRest)
            {
                problems++;
                Debug.LogError("[봇] " + label + " 시드 " + h.seed + ": 휴식 전 플레이가 두 조건에서 다르다.");
            }
            if (!h.reachedRest || !u.reachedRest)
            {
                continue;
            }
            pairs++;
            if (h.cleared && u.cleared) both++;
            else if (h.cleared) onlyHeal++;
            else if (u.cleared) onlyUpgrade++;
            else neither++;
        }
        Debug.Log("[봇] " + label + " 같은 시드 비교 (휴식까지 간 " + pairs + "판): 둘 다 클리어 " + both + " / 회복만 클리어 " + onlyHeal
                  + " / 강화만 클리어 " + onlyUpgrade + " / 둘 다 실패 " + neither);
        return problems;
    }

    // 조건 하나의 요약을 쓰고, 문제 수를 돌려준다
    private static int PrintCondition(string label, List<RunResult> results, string folder)
    {
        int problems = 0, cleared = 0, rested = 0, restHp = 0, clearedHp = 0, turns = 0, firstTurns = 0;
        foreach (RunResult result in results)
        {
            turns += result.totalTurns;
            firstTurns += result.firstBattleTurns;
            if (result.cleared)
            {
                cleared++;
                clearedHp += result.finalHp;
            }
            if (result.reachedRest)
            {
                rested++;
                restHp += result.restHp;
            }
            if (result.stuckReason != null)
            {
                problems++;
                Debug.LogError("[봇] " + label + " 시드 " + result.seed + " 중단: " + result.stuckReason);
            }
        }

        int files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.csv").Length : 0;
        if (files != results.Count)
        {
            problems++;
            Debug.LogError("[봇] " + label + ": CSV " + files + "개, 플레이 " + results.Count + "판으로 수가 다르다.");
        }

        Debug.Log("[봇] " + label + " " + results.Count + "판: 클리어 " + cleared + " (" + Average(cleared * 100, results.Count) + "%)"
                  + " / 휴식 도달 " + rested + " / 휴식 전 평균 HP " + Average(restHp, rested)
                  + " / 클리어 시 평균 HP " + Average(clearedHp, cleared) + " / 평균 턴 " + Average(turns, results.Count)
                  + " (전투 1 " + Average(firstTurns, results.Count) + ")"
                  + " / CSV " + files + "개");
        return problems;
    }

    private static string Average(int sum, int count)
    {
        return count > 0 ? ((float)sum / count).ToString("0.0") : "N/A";
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }
}
