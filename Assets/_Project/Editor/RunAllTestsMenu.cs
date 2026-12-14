using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 자동 테스트를 한 번에 모두 실행하는 메뉴: Tools > Math Roguelike > Run All Tests
/// - SampleScene에 붙어 있는 테스트를 아래 표의 순서대로 실행하고, 콘솔 마지막에 합계를 보여 준다.
/// - 컴포넌트를 우클릭해서 실행하는 것과 같은 함수를 부른다. 테스트 코드는 바꾸지 않는다.
/// - 테스트가 씬에 남긴 변경은 저장하지 않고, 끝나면 SampleScene을 다시 열어 되돌린다.
///
/// 새 테스트를 만들면: SampleScene에 붙이고, 아래 표에 한 줄을 추가한다.
/// </summary>
public static class RunAllTestsMenu
{
    private const string MenuName = "Run All Tests";
    private const string TestScenePath = "Assets/Scenes/SampleScene.unity";
    private const string EnemyTestObjectName = "Enemy_Slime";   // EnemyControllerTest는 적 2마리에 붙어 있어서 이 오브젝트 것만 실행

    /// <summary>표 한 줄: 테스트 종류, 기대 PASS 수, 실행할 함수 이름</summary>
    private class TestEntry
    {
        public readonly Type type;
        public readonly int expectedPass;
        public readonly string methodName;

        public TestEntry(Type type, int expectedPass, string methodName = "RunAutoTest")
        {
            this.type = type;
            this.expectedPass = expectedPass;
            this.methodName = methodName;
        }
    }

    // 기준값 표 (CLAUDE.md의 회귀 기준값과 같아야 한다)
    private static readonly TestEntry[] Tests =
    {
        new TestEntry(typeof(CombatantTest), 15),
        new TestEntry(typeof(DataTest), 12, "RunDataTest"),
        new TestEntry(typeof(CardManagerTest), 40),
        new TestEntry(typeof(CardUpgradeTest), 40),
        new TestEntry(typeof(PlayerControllerTest), 37),
        new TestEntry(typeof(EnemyControllerTest), 23),
        new TestEntry(typeof(CombatManagerTest), 39),
        new TestEntry(typeof(TargetSelectionTest), 56),
        new TestEntry(typeof(StatusEffectTest), 81),
        new TestEntry(typeof(EnemyBuffTest), 55),
        new TestEntry(typeof(CardDescriptionTest), 51),
        new TestEntry(typeof(InputTest), 30),
        new TestEntry(typeof(RestartTest), 25),
        new TestEntry(typeof(MathFormulaTest), 178),
        new TestEntry(typeof(RunFlowTest), 75),
        new TestEntry(typeof(CardRewardTest), 85),
        new TestEntry(typeof(RestTest), 97),
        new TestEntry(typeof(UIThemeTest), 50),
        new TestEntry(typeof(CardFaceTest), 51),
        new TestEntry(typeof(EnemySlotTest), 69),
        new TestEntry(typeof(LastCalcTest), 34),
        new TestEntry(typeof(PlayerStatusTest), 27),
        new TestEntry(typeof(HandLayoutTest), 55),
        new TestEntry(typeof(RunStatsTest), 112),
        new TestEntry(typeof(MapDataTest), 61),
        new TestEntry(typeof(MapFlowTest), 123),
        new TestEntry(typeof(MapUITest), 79),
        new TestEntry(typeof(EncounterTest), 58),
        new TestEntry(typeof(EnemyRosterTest), 107),
    };

    // 테스트가 마지막에 남기는 결과 줄: "결과: PASS 15 / FAIL 0" 또는 "끝: PASS 75 / FAIL 0"
    private static readonly Regex ResultPattern = new Regex(@"(?:결과|끝): PASS (\d+) / FAIL (\d+)");

    private static int lastPass;   // 방금 실행한 테스트의 PASS 수 (결과 줄이 없으면 -1)
    private static int lastFail;

    [MenuItem("Tools/Math Roguelike/" + MenuName)]
    public static void RunAllTests()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(MenuName, "Play 모드를 끈 다음 다시 실행해 주세요.", "확인");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) == null)
        {
            EditorUtility.DisplayDialog(MenuName, "테스트 씬이 없습니다.\n" + TestScenePath, "확인");
            return;
        }
        // 지금 열린 씬에 저장 안 한 변경이 있으면 저장할지 먼저 묻는다
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;   // 사용자가 취소
        }

        Scene scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
        List<string> problems = new List<string>();
        int totalPass = 0;
        int totalFail = 0;
        int totalExpected = 0;

        CheckUnlistedTests(scene, problems);
        foreach (TestEntry entry in Tests)
        {
            totalExpected += entry.expectedPass;
            string problem = RunOne(scene, entry);
            totalPass += Mathf.Max(0, lastPass);
            totalFail += Mathf.Max(0, lastFail);
            if (problem != null)
            {
                problems.Add(entry.type.Name + ": " + problem);
            }
        }

        // 테스트가 바꾼 내용을 버리고 저장된 상태로 되돌린다
        EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);

        // 요약은 콘솔 맨 아래에 오도록 마지막에 쓴다
        foreach (string problem in problems)
        {
            Debug.LogError("[전체 테스트] 문제 - " + problem);
        }
        string summary = "[전체 테스트] " + Tests.Length + "종 / PASS " + totalPass + " / FAIL " + totalFail + " (기대 PASS " + totalExpected + " / FAIL 0)";
        if (problems.Count == 0)
        {
            Debug.Log(summary + " → 모두 통과");
        }
        else
        {
            Debug.LogError(summary + " → 문제 " + problems.Count + "개 (바로 위 줄 확인)");
        }
    }

    /// <summary>테스트 하나를 실행한다. 문제가 없으면 null, 있으면 설명을 돌려준다.</summary>
    private static string RunOne(Scene scene, TestEntry entry)
    {
        lastPass = -1;
        lastFail = -1;

        Component test = FindTest(scene, entry.type);
        if (test == null)
        {
            return "SampleScene에 붙어 있지 않다";
        }
        MethodInfo method = entry.type.GetMethod(entry.methodName);
        if (method == null)
        {
            return "함수 " + entry.methodName + "가 없다";
        }

        Application.logMessageReceived += ReadResult;   // 실행하는 동안만 콘솔 글을 읽는다
        try
        {
            method.Invoke(test, null);
        }
        catch (TargetInvocationException e)
        {
            Debug.LogException(e.InnerException);
            return "예외로 중단 (" + e.InnerException.GetType().Name + ": " + e.InnerException.Message + ")";
        }
        finally
        {
            Application.logMessageReceived -= ReadResult;
        }

        if (lastPass < 0)
        {
            return "결과 줄을 찾지 못했다 (테스트가 중간에 멈췄을 수 있음)";
        }
        if (lastFail > 0 || lastPass != entry.expectedPass)
        {
            return "PASS " + lastPass + " / FAIL " + lastFail + " (기대 PASS " + entry.expectedPass + " / FAIL 0)";
        }
        return null;
    }

    private static void ReadResult(string message, string stackTrace, LogType type)
    {
        Match match = ResultPattern.Match(message);
        if (match.Success)
        {
            lastPass = int.Parse(match.Groups[1].Value);
            lastFail = int.Parse(match.Groups[2].Value);
        }
    }

    // 씬에서 테스트 컴포넌트를 찾는다. 여러 개면 Enemy_Slime에 붙은 것을 먼저 고른다 (EnemyControllerTest)
    private static Component FindTest(Scene scene, Type type)
    {
        Component first = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Component found in root.GetComponentsInChildren(type, true))
            {
                if (found.name == EnemyTestObjectName)
                {
                    return found;
                }
                if (first == null)
                {
                    first = found;
                }
            }
        }
        return first;
    }

    // 씬에는 붙어 있는데 표에 없는 "...Test"가 있으면 알린다 (표에 추가하는 것을 잊지 않게)
    private static void CheckUnlistedTests(Scene scene, List<string> problems)
    {
        HashSet<Type> known = new HashSet<Type>();
        foreach (TestEntry entry in Tests)
        {
            known.Add(entry.type);
        }
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                // known.Add는 처음 보는 종류일 때만 true → 같은 테스트를 두 번 알리지 않는다
                if (behaviour != null && behaviour.GetType().Name.EndsWith("Test") && known.Add(behaviour.GetType()))
                {
                    problems.Add(behaviour.GetType().Name + ": RunAllTestsMenu.cs 표에 없어서 실행하지 않았다");
                }
            }
        }
    }
}
