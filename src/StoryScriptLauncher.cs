using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Fungus;
using HarmonyLib;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;

namespace LegendOfMortalFlagTools
{
    internal sealed class StoryScriptLauncher
    {
        private const string StoryResourcePath = "Story/ChineseTraditional";
        private const string ReturnSentinel = "__legend_of_mortal_modtools_return_to_free__";
        private const int MaxDisplayedScripts = 250;
        private const int MaxLinkedScripts = 64;

        private static readonly Regex TempReadRegex = new Regex(
            @"GetTempScript\s*\(\s*([123])\s*\)",
            RegexOptions.Compiled);
        private static readonly Regex LinkedScriptRegex = new Regex(
            @"Set(?:CurrentStoryScript|NextScript)\s*\(\s*[\""']([^\""']+)[\""']\s*\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex FlagRegex = new Regex(
            @"(?:SetFlag|AddFlag|GetFlagData)\s*\(\s*[\""']([^\""']+)[\""']",
            RegexOptions.Compiled);
        private static readonly Regex CheckpointRegex = new Regex(
            @"checkpointmanager\.(?:Condition|Switch|Dice|Position)\s*\(\s*[\""']([^\""']+)[\""']",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SceneRegex = new Regex(
            @"ChangeScene\s*\(\s*[\""']([^\""']+)[\""']",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly FieldInfo LuaEnvironmentField = typeof(LuaManager).GetField(
            "_luaEnvironment",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool protectedCallActive;
        private static string savedStoryScript = string.Empty;
        private static readonly string[] savedTempScripts = new string[3];

        private readonly List<StoryScriptEntry> allScripts = new List<StoryScriptEntry>();
        private readonly List<StoryScriptEntry> filteredScripts = new List<StoryScriptEntry>();
        private readonly Dictionary<string, StoryScriptEntry> scriptByName =
            new Dictionary<string, StoryScriptEntry>(StringComparer.OrdinalIgnoreCase);

        private Vector2 resultScroll;
        private string searchText = string.Empty;
        private string lastSearchText;
        private string selectedName = string.Empty;
        private string statusText = "进入剧情场景后点击“载入剧情脚本”。";
        private string armedScript = string.Empty;
        private bool armedProtected;

        public bool CloseWindowRequested { get; private set; }

        public void Reload()
        {
            allScripts.Clear();
            filteredScripts.Clear();
            scriptByName.Clear();
            selectedName = string.Empty;
            armedScript = string.Empty;

            TextAsset[] assets;
            try
            {
                assets = Resources.LoadAll<TextAsset>(StoryResourcePath);
            }
            catch (Exception exception)
            {
                statusText = "载入剧情脚本失败：" + exception.Message;
                return;
            }

            if (assets == null || assets.Length == 0)
            {
                statusText = "没有找到剧情脚本。请先进入已载入剧情资源的游戏场景。";
                return;
            }

            foreach (TextAsset asset in assets)
            {
                if (asset == null || string.IsNullOrEmpty(asset.name) || scriptByName.ContainsKey(asset.name))
                {
                    continue;
                }

                StoryScriptEntry entry = new StoryScriptEntry(asset.name, asset.text ?? string.Empty);
                allScripts.Add(entry);
                scriptByName.Add(entry.Name, entry);
            }

            allScripts.Sort(delegate(StoryScriptEntry left, StoryScriptEntry right)
            {
                return string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
            });
            AnalyzeAllScripts();
            lastSearchText = null;
            RefreshFilter();
            statusText = "已载入 " + allScripts.Count + " 个剧情脚本。调用前建议备份存档。";
        }

        public void Draw()
        {
            CloseWindowRequested = false;

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索：", GUILayout.Width(55f));
            string newSearch = GUILayout.TextField(searchText, GUILayout.Height(24f));
            if (!string.Equals(newSearch, searchText, StringComparison.Ordinal))
            {
                searchText = newSearch;
            }
            if (GUILayout.Button("载入剧情脚本", GUILayout.Width(110f)))
            {
                Reload();
            }
            if (GUILayout.Button("关闭", GUILayout.Width(60f)))
            {
                CloseWindowRequested = true;
            }
            GUILayout.EndHorizontal();

            RefreshFilterIfNeeded();
            GUILayout.Label(
                "匹配 " + filteredScripts.Count + " / " + allScripts.Count +
                "。脚本 ID 示例：talk_girl5_10。",
                GUILayout.Height(22f));

            resultScroll = GUILayout.BeginScrollView(resultScroll, GUI.skin.box, GUILayout.Height(360f));
            int displayCount = Math.Min(filteredScripts.Count, MaxDisplayedScripts);
            for (int index = 0; index < displayCount; index++)
            {
                StoryScriptEntry entry = filteredScripts[index];
                string prefix = string.Equals(selectedName, entry.Name, StringComparison.OrdinalIgnoreCase)
                    ? "▶ "
                    : string.Empty;
                if (GUILayout.Button(prefix + entry.RiskLabel + "  " + entry.Name, GUILayout.Height(23f)))
                {
                    selectedName = entry.Name;
                    armedScript = string.Empty;
                }
            }
            if (filteredScripts.Count > displayCount)
            {
                GUILayout.Label("结果过多，仅显示前 " + displayCount + " 项；请缩小搜索范围。");
            }
            GUILayout.EndScrollView();

            DrawSelectedScript();
            GUILayout.Space(6f);
            GUILayout.Label(statusText, GUI.skin.box, GUILayout.Height(48f));
        }

        private void DrawSelectedScript()
        {
            StoryScriptEntry selected = FindSelected();
            if (selected == null)
            {
                GUILayout.Label("请选择一个剧情脚本。", GUI.skin.box, GUILayout.Height(122f));
                return;
            }

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("脚本：" + selected.Name + "    风险：" + selected.RiskLabel);
            GUILayout.Label(selected.BuildSummary(), GUILayout.Height(58f));
            GUILayout.Label(
                "调用会绕过原版日期、地点、任务和好感度入口条件；剧情内部的检查仍会照常执行。",
                GUILayout.Height(22f));

            if (protectedCallActive)
            {
                GUILayout.Label("当前有一个带返回保护的调用正在运行。若卡住，可强制返回自由行动。", GUILayout.Height(22f));
                if (GUILayout.Button("中止当前调用并返回自由行动", GUILayout.Height(28f)))
                {
                    AbortProtectedCall();
                    CloseWindowRequested = true;
                }
                GUILayout.EndVertical();
                return;
            }

            bool isArmed = string.Equals(armedScript, selected.Name, StringComparison.OrdinalIgnoreCase);
            if (!isArmed)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("带返回保护调用（推荐）", GUILayout.Height(30f)))
                {
                    ArmLaunch(selected.Name, true);
                }
                if (GUILayout.Button("强制直接调用（高风险）", GUILayout.Height(30f)))
                {
                    ArmLaunch(selected.Name, false);
                }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal();
                string mode = armedProtected ? "带返回保护" : "强制直接";
                if (GUILayout.Button("确认以“" + mode + "”调用", GUILayout.Height(30f)))
                {
                    Launch(selected, armedProtected);
                }
                if (GUILayout.Button("取消", GUILayout.Width(90f), GUILayout.Height(30f)))
                {
                    armedScript = string.Empty;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void ArmLaunch(string scriptName, bool useProtection)
        {
            armedScript = scriptName;
            armedProtected = useProtection;
            statusText = "请再次确认。剧情调用会立即终止当前正在等待的 Lua 对话流程。";
        }

        private void Launch(StoryScriptEntry entry, bool useProtection)
        {
            string error;
            if (!CanLaunch(out error))
            {
                statusText = error;
                armedScript = string.Empty;
                return;
            }

            LuaManager manager = LuaManager.Instance;
            try
            {
                if (useProtection)
                {
                    CaptureState(manager);
                    protectedCallActive = true;
                    foreach (int slot in entry.Analysis.TempSlots)
                    {
                        manager.SetTempScript(slot, ReturnSentinel);
                    }
                }

                StopCurrentLua(manager);
                CloseActiveMenuDialog();
                manager.CloseDialog();
                manager.SetNextScript(entry.Name);
                manager.Init();
                statusText = "已调用剧情脚本：" + entry.Name;
                CloseWindowRequested = true;
            }
            catch (Exception exception)
            {
                if (useProtection)
                {
                    RestoreState(manager);
                }
                statusText = "调用失败：" + exception.GetBaseException().Message;
            }
            finally
            {
                armedScript = string.Empty;
            }
        }

        private static bool CanLaunch(out string error)
        {
            if (LuaManager.Instance == null || PlayerStatManagerData.Instance == null)
            {
                error = "剧情系统尚未载入。请进入游戏并停留在剧情/自由行动中的对话画面。";
                return false;
            }
            if (SceneController.Instance == null || SceneController.Instance.CurrentScene != "Story")
            {
                error = "通用调用器只能在 Story 剧情场景使用，不能从标题、战斗或载入画面启动。";
                return false;
            }
            if (SceneController.Instance.IsPrepare || SceneController.Instance.IsLoading)
            {
                error = "正在切换场景，请等待载入完成后再调用。";
                return false;
            }
            error = string.Empty;
            return true;
        }

        private void AnalyzeAllScripts()
        {
            foreach (StoryScriptEntry entry in allScripts)
            {
                StoryScriptAnalysis analysis = new StoryScriptAnalysis();
                HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                Queue<string> queue = new Queue<string>();
                visited.Add(entry.Name);
                AnalyzeText(entry.Text, analysis, queue, visited);
                analysis.LinkedScriptCount = queue.Count;
                entry.Analysis = analysis;
            }
        }

        private void AnalyzeLinkedScripts(StoryScriptEntry entry)
        {
            if (entry.RecursiveAnalysisComplete)
            {
                return;
            }

            StoryScriptAnalysis analysis = new StoryScriptAnalysis();
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Queue<string> queue = new Queue<string>();
            queue.Enqueue(entry.Name);

            while (queue.Count > 0 && visited.Count < MaxLinkedScripts)
            {
                string name = queue.Dequeue();
                if (!visited.Add(name))
                {
                    continue;
                }

                StoryScriptEntry linked;
                if (scriptByName.TryGetValue(name, out linked))
                {
                    AnalyzeText(linked.Text, analysis, queue, visited);
                }
            }

            analysis.LinkedScriptCount = Math.Max(0, visited.Count - 1);
            analysis.LinkedLimitReached = queue.Count > 0 || visited.Count >= MaxLinkedScripts;
            entry.Analysis = analysis;
            entry.RecursiveAnalysisComplete = true;
        }

        private static void AnalyzeText(
            string text,
            StoryScriptAnalysis analysis,
            Queue<string> linkedQueue,
            HashSet<string> visited)
        {
            foreach (Match match in TempReadRegex.Matches(text))
            {
                int slot;
                if (int.TryParse(match.Groups[1].Value, out slot))
                {
                    analysis.TempSlots.Add(slot);
                }
            }
            foreach (Match match in FlagRegex.Matches(text))
            {
                analysis.Flags.Add(match.Groups[1].Value);
            }
            foreach (Match match in CheckpointRegex.Matches(text))
            {
                analysis.Checkpoints.Add(match.Groups[1].Value);
            }
            foreach (Match match in SceneRegex.Matches(text))
            {
                analysis.Scenes.Add(match.Groups[1].Value);
            }
            foreach (Match match in LinkedScriptRegex.Matches(text))
            {
                string name = match.Groups[1].Value;
                if (!visited.Contains(name))
                {
                    linkedQueue.Enqueue(name);
                }
            }

            if (text.IndexOf("Save", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("LoadRestore", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                analysis.HasSaveOperation = true;
            }
        }

        private void RefreshFilterIfNeeded()
        {
            if (!string.Equals(searchText, lastSearchText, StringComparison.Ordinal))
            {
                RefreshFilter();
            }
        }

        private void RefreshFilter()
        {
            lastSearchText = searchText;
            filteredScripts.Clear();
            string term = (searchText ?? string.Empty).Trim();
            foreach (StoryScriptEntry entry in allScripts)
            {
                if (term.Length == 0 || entry.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    filteredScripts.Add(entry);
                }
            }
        }

        private StoryScriptEntry FindSelected()
        {
            StoryScriptEntry result;
            if (!scriptByName.TryGetValue(selectedName, out result))
            {
                return null;
            }
            AnalyzeLinkedScripts(result);
            return result;
        }

        private static void CaptureState(LuaManager manager)
        {
            savedStoryScript = manager.ScriptName ?? string.Empty;
            for (int index = 0; index < savedTempScripts.Length; index++)
            {
                savedTempScripts[index] = manager.GetTempScript(index + 1) ?? string.Empty;
            }
        }

        private static void RestoreState(LuaManager manager)
        {
            if (!protectedCallActive || manager == null)
            {
                return;
            }

            protectedCallActive = false;
            for (int index = 0; index < savedTempScripts.Length; index++)
            {
                manager.SetTempScript(index + 1, savedTempScripts[index] ?? string.Empty);
            }
            manager.SetCurrentStoryScript(savedStoryScript ?? string.Empty);
        }

        private static void StopCurrentLua(LuaManager manager)
        {
            if (manager == null || LuaEnvironmentField == null)
            {
                return;
            }
            MonoBehaviour environment = LuaEnvironmentField.GetValue(manager) as MonoBehaviour;
            if (environment != null)
            {
                environment.StopAllCoroutines();
            }
        }

        private static void CloseActiveMenuDialog()
        {
            MenuDialog menu = MenuDialog.ActiveMenuDialog;
            if (menu == null)
            {
                return;
            }
            menu.Clear();
            menu.SetActive(false);
        }

        private static void AbortProtectedCall()
        {
            LuaManager manager = LuaManager.Instance;
            if (manager == null || !protectedCallActive)
            {
                return;
            }
            StopCurrentLua(manager);
            CloseActiveMenuDialog();
            manager.CloseDialog();
            RestoreState(manager);
            manager.ChangeScene("Free", string.Empty, string.Empty);
        }

        private sealed class StoryScriptEntry
        {
            public readonly string Name;
            public readonly string Text;
            public StoryScriptAnalysis Analysis;
            public bool RecursiveAnalysisComplete;

            public StoryScriptEntry(string name, string text)
            {
                Name = name;
                Text = text;
                Analysis = new StoryScriptAnalysis();
            }

            public string RiskLabel
            {
                get
                {
                    if (Analysis.IsHighRisk)
                    {
                        return "[高]";
                    }
                    if (Analysis.IsMediumRisk)
                    {
                        return "[中]";
                    }
                    return "[低]";
                }
            }

            public string BuildSummary()
            {
                string slots = Analysis.TempSlots.Count == 0
                    ? "无"
                    : string.Join(",", SortedValues(Analysis.TempSlots));
                string scenes = Analysis.Scenes.Count == 0
                    ? "无"
                    : string.Join(",", SortedValues(Analysis.Scenes));
                return "关联脚本：" + Analysis.LinkedScriptCount +
                    (Analysis.LinkedLimitReached ? "+" : string.Empty) +
                    "    TempScript：" + slots +
                    "    切换场景：" + scenes + "\n" +
                    "Flag：" + BuildPreview(Analysis.Flags) +
                    "    检查点：" + BuildPreview(Analysis.Checkpoints);
            }

            private static string BuildPreview(HashSet<string> values)
            {
                if (values.Count == 0)
                {
                    return "无";
                }
                List<string> sorted = SortedValues(values);
                int count = Math.Min(sorted.Count, 4);
                string preview = string.Join(",", sorted.GetRange(0, count).ToArray());
                return sorted.Count > count ? preview + " 等" + sorted.Count + "项" : preview;
            }

            private static List<string> SortedValues<T>(IEnumerable<T> values)
            {
                List<string> result = new List<string>();
                foreach (T value in values)
                {
                    result.Add(value.ToString());
                }
                result.Sort(StringComparer.OrdinalIgnoreCase);
                return result;
            }
        }

        private sealed class StoryScriptAnalysis
        {
            public readonly HashSet<int> TempSlots = new HashSet<int>();
            public readonly HashSet<string> Flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> Checkpoints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> Scenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public int LinkedScriptCount;
            public bool LinkedLimitReached;
            public bool HasSaveOperation;

            public bool IsHighRisk
            {
                get
                {
                    return HasSaveOperation ||
                        ContainsScene("Combat") ||
                        ContainsScene("Battle") ||
                        ContainsScene("End") ||
                        ContainsScene("GameOver");
                }
            }

            public bool IsMediumRisk
            {
                get
                {
                    return TempSlots.Count > 0 || Scenes.Count > 0 || Checkpoints.Count > 0 || LinkedLimitReached;
                }
            }

            private bool ContainsScene(string name)
            {
                return Scenes.Contains(name);
            }
        }

        [HarmonyPatch(typeof(LuaManager), "Init")]
        private static class ProtectedReturnPatch
        {
            private static bool Prefix(LuaManager __instance)
            {
                if (!protectedCallActive ||
                    !string.Equals(__instance.ScriptName, ReturnSentinel, StringComparison.Ordinal))
                {
                    return true;
                }

                StopCurrentLua(__instance);
                CloseActiveMenuDialog();
                __instance.CloseDialog();
                RestoreState(__instance);
                __instance.ChangeScene("Free", string.Empty, string.Empty);
                return false;
            }
        }

        [HarmonyPatch(typeof(LuaManager), "ChangeScene")]
        private static class ProtectedFreeReturnPatch
        {
            private static void Prefix(LuaManager __instance, string name)
            {
                if (protectedCallActive && string.Equals(name, "Free", StringComparison.OrdinalIgnoreCase))
                {
                    RestoreState(__instance);
                }
            }
        }
    }
}
