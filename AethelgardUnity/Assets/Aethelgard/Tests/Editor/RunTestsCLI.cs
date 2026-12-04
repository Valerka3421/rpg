#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Aethelgard.Tests.Editor
{
    /// <summary>
    /// Надёжный batch-запуск EditMode-тестов:
    /// Unity.exe -batchmode -executeMethod Aethelgard.Tests.Editor.RunTestsCLI.Run
    /// </summary>
    public static class RunTestsCLI
    {
        public static void Run()
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Callbacks());
            api.Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.EditMode,
            }));
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                Console.WriteLine($"TESTS pass={result.PassCount} " +
                    $"fail={result.FailCount} skip={result.SkipCount}");
                EditorApplication.Exit(result.FailCount == 0 ? 0 : 1);
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.TestStatus == TestStatus.Failed)
                    Console.WriteLine($"TEST FAIL {result.FullName}: {result.Message}");
            }
        }
    }
}
#endif
