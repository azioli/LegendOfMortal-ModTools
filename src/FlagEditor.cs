using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.Mono;
using HarmonyLib;
using Mortal.Battle;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;
using UnityEngine.UI;

namespace LegendOfMortalFlagTools
{
    [BepInPlugin("LegendOfMortal.FlagEditor", "Flag Editor", "1.8.1")]
    public sealed class FlagEditor : BaseUnityPlugin
    {
        private enum EditorTab
        {
            Flags,
            Controls,
            Talents,
            StoryScripts
        }

        private static readonly FieldInfo DefaultField =
            typeof(FlagData).GetField("_default", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo TalentMaxLevelField =
            typeof(PlayerTalentData).GetField("_maxLevel", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo StatCompareOperatorField =
            typeof(StatCompareItem).GetField("_compareOp", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo StatCompareValue1Field =
            typeof(StatCompareItem).GetField("_value1", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo StatCompareValue2Field =
            typeof(StatCompareItem).GetField("_value2", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo MissionActiveField =
            typeof(MissionCheckData).GetField("_active", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly HashSet<string> S0702GateSwitches = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            "S0701_01_003",
            "S0701_02_002",
            "S0701_02_01_001"
        };
        private static readonly HashSet<string> S0702MissionChecks = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
        {
            "S0702_01_01",
            "S0702_02_01"
        };
        private static ConfigEntry<bool> DisableHaremEventsSetting;
        private static ConfigEntry<bool> EnableS0702NormalTriggerSetting;
        private static ConfigEntry<bool> DisplayCheckpointUpdatesSetting;
        private static ConfigEntry<string> CheckpointColorSetting;
        private static ConfigEntry<bool> RunInBackgroundSetting;
        [ThreadStatic]
        private static string activeSwitchName;

        private readonly List<FlagEntry> allFlags = new List<FlagEntry>();
        private readonly List<FlagEntry> filteredFlags = new List<FlagEntry>();
        private readonly List<TalentEntry> allTalents = new List<TalentEntry>();
        private readonly List<TalentEntry> filteredTalents = new List<TalentEntry>();
        private readonly StoryScriptLauncher storyScriptLauncher = new StoryScriptLauncher();

        private ConfigEntry<KeyCode> toggleKey;
        private ConfigEntry<bool> allItemsShopEnabled;
        private ConfigEntry<bool> disableHaremEvents;
        private ConfigEntry<bool> enableS0702NormalTrigger;
        private ConfigEntry<bool> displayCheckpointUpdates;
        private ConfigEntry<string> checkpointColor;
        private ConfigEntry<bool> runInBackground;
        private Harmony harmony;
        private Rect windowRect = new Rect(40f, 40f, 780f, 780f);
        private Vector2 resultScroll;
        private Vector2 talentResultScroll;
        private float nextHaremEnforcementTime;
        private float nextS0702ActivationTime;
        private bool isOpen;
        private EditorTab editorTab;
        private string searchText = string.Empty;
        private string lastSearchText = null;
        private string selectedId = string.Empty;
        private string setValueText = "0";
        private string talentSearchText = string.Empty;
        private string lastTalentSearchText = null;
        private string selectedTalentId = string.Empty;
        private string talentSetValueText = "0";
        private string statusText = "输入 flag ID 或中文备注进行搜索。";
        private FlagChange lastChange;
        private TalentChange lastTalentChange;

        private void Awake()
        {
            toggleKey = Config.Bind(
                "FlagEditor",
                "ToggleKey",
                KeyCode.F7,
                "Open or close the flag editor.");
            allItemsShopEnabled = Config.Bind(
                "ShopControl",
                "AllItemsShopEnabled",
                false,
                "Enable ScriptTrainer's all-items fourth-brother shop.");
            disableHaremEvents = Config.Bind(
                "HaremControl",
                "DisableHaremEvents",
                false,
                "Block the harem event series without triggering it.");
            enableS0702NormalTrigger = Config.Bind(
                "StoryControl",
                "EnableS0702NormalTrigger",
                false,
                "Enable the disabled S0702 missions and use Rui Sheng favorability > 30 instead of the unreachable > 200 gate.");
            displayCheckpointUpdates = Config.Bind(
                "CheckpointDisplay",
                "DisplayCheckpointUpdates",
                false,
                "Display SetFlag/AddFlag checkpoint updates on the story screen.");
            checkpointColor = Config.Bind(
                "CheckpointDisplay",
                "CheckpointColor",
                "#50c8ff",
                "Rich-text color used for checkpoint update messages.");
            runInBackground = Config.Bind(
                "Runtime",
                "RunInBackground",
                true,
                "Keep the game and Wwise audio running when the window loses focus.");
            DisableHaremEventsSetting = disableHaremEvents;
            EnableS0702NormalTriggerSetting = enableS0702NormalTrigger;
            DisplayCheckpointUpdatesSetting = displayCheckpointUpdates;
            CheckpointColorSetting = checkpointColor;
            RunInBackgroundSetting = runInBackground;
            enableS0702NormalTrigger.SettingChanged += OnS0702NormalTriggerSettingChanged;
            runInBackground.SettingChanged += OnRunInBackgroundSettingChanged;
            ApplyRunInBackground(runInBackground.Value, false);

            harmony = new Harmony("LegendOfMortal.FlagEditor");
            harmony.PatchAll();
            PatchWwiseAudioFocusHandling();
        }

        private void Start()
        {
            string error;
            if (!TrySetScriptTrainerShopFlag(allItemsShopEnabled.Value, out error))
            {
                Logger.LogWarning("Could not initialize ScriptTrainer shop flag: " + error);
            }
            else
            {
                Logger.LogInfo(
                    "ScriptTrainer all-items shop initialized: " +
                    (allItemsShopEnabled.Value ? "enabled" : "disabled"));
            }

            ApplyS0702MissionActivation(enableS0702NormalTrigger.Value, false);
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey.Value))
            {
                isOpen = !isOpen;
                if (isOpen)
                {
                    ReloadFlags();
                    ReloadTalents();
                }
            }

            if (IsHaremEventsDisabled() && Time.unscaledTime >= nextHaremEnforcementTime)
            {
                nextHaremEnforcementTime = Time.unscaledTime + 1f;
                EnforceHaremDisabled();
            }

            if (IsS0702NormalTriggerEnabled() && Time.unscaledTime >= nextS0702ActivationTime)
            {
                nextS0702ActivationTime = Time.unscaledTime + 1f;
                ApplyS0702MissionActivation(true, false);
            }
        }

        private void OnDestroy()
        {
            if (harmony != null)
            {
                harmony.UnpatchSelf();
            }
            if (runInBackground != null)
            {
                runInBackground.SettingChanged -= OnRunInBackgroundSettingChanged;
            }
            if (enableS0702NormalTrigger != null)
            {
                enableS0702NormalTrigger.SettingChanged -= OnS0702NormalTriggerSettingChanged;
                ApplyS0702MissionActivation(false, false);
            }
            DisableHaremEventsSetting = null;
            EnableS0702NormalTriggerSetting = null;
            DisplayCheckpointUpdatesSetting = null;
            CheckpointColorSetting = null;
            RunInBackgroundSetting = null;
        }

        private void OnGUI()
        {
            if (!isOpen)
            {
                return;
            }

            windowRect = GUI.Window(GetInstanceID(), windowRect, DrawWindow, "活侠传数据编辑器");
        }

        private void DrawWindow(int windowId)
        {
            GUILayout.BeginVertical();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(
                editorTab == EditorTab.Flags ? "▶ Flag 编辑" : "Flag 编辑",
                GUILayout.Width(145f)))
            {
                editorTab = EditorTab.Flags;
            }
            if (GUILayout.Button(
                editorTab == EditorTab.Controls ? "▶ 功能控制" : "功能控制",
                GUILayout.Width(145f)))
            {
                editorTab = EditorTab.Controls;
            }
            if (GUILayout.Button(
                editorTab == EditorTab.Talents ? "▶ 人物技能" : "人物技能",
                GUILayout.Width(145f)))
            {
                editorTab = EditorTab.Talents;
                ReloadTalents();
            }
            if (GUILayout.Button(
                editorTab == EditorTab.StoryScripts ? "▶ 剧情脚本" : "剧情脚本",
                GUILayout.Width(145f)))
            {
                editorTab = EditorTab.StoryScripts;
                storyScriptLauncher.Reload();
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            switch (editorTab)
            {
                case EditorTab.Controls:
                    DrawControlPanel();
                    break;
                case EditorTab.Talents:
                    DrawTalentEditor();
                    GUILayout.Space(8f);
                    GUILayout.Label(statusText, GUI.skin.box, GUILayout.Height(44f));
                    GUILayout.Label(
                        "提示：技能修改会进入当前存档。等级会限制在 0 到该技能的游戏上限之间，建议先备份存档。");
                    break;
                case EditorTab.StoryScripts:
                    storyScriptLauncher.Draw();
                    if (storyScriptLauncher.CloseWindowRequested)
                    {
                        isOpen = false;
                    }
                    break;
                default:
                    DrawFlagEditor();
                    break;
            }

            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0f, 0f, windowRect.width, 24f));
        }

        private void DrawFlagEditor()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索：", GUILayout.Width(55f));
            string newSearch = GUILayout.TextField(searchText, GUILayout.Height(24f));
            if (!string.Equals(newSearch, searchText, StringComparison.Ordinal))
            {
                searchText = newSearch;
            }
            if (GUILayout.Button("刷新", GUILayout.Width(60f)))
            {
                ReloadFlags();
            }
            if (GUILayout.Button("关闭", GUILayout.Width(60f)))
            {
                isOpen = false;
            }
            GUILayout.EndHorizontal();

            RefreshFilterIfNeeded();
            GUILayout.Label(
                "匹配 " + filteredFlags.Count + " / " + allFlags.Count +
                "（可输入 ID，如 M10023；也可输入中文备注）");

            resultScroll = GUILayout.BeginScrollView(
                resultScroll,
                GUI.skin.box,
                GUILayout.Height(Mathf.Max(260f, windowRect.height - 320f)));
            int displayCount = Math.Min(filteredFlags.Count, 200);
            for (int index = 0; index < displayCount; index++)
            {
                FlagEntry entry = filteredFlags[index];
                string label = entry.Id + "    [" + entry.Data.State + "]    " + entry.ShortNote;
                if (GUILayout.Button(label, GUILayout.Height(24f)))
                {
                    SelectFlag(entry);
                }
            }
            if (filteredFlags.Count > displayCount)
            {
                GUILayout.Label("结果过多，仅显示前 " + displayCount + " 项；请继续缩小搜索范围。");
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6f);
            DrawSelectedFlag();

            GUILayout.Space(8f);
            GUILayout.Label(statusText, GUI.skin.box, GUILayout.Height(44f));
            GUILayout.Label("提示：修改会作用于当前游戏数据，并在游戏正常保存时写入存档。建议先备份存档。");
        }

        private void DrawControlPanel()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("独立功能开关与即时操作");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("刷新 Flag 状态", GUILayout.Width(105f)))
            {
                ReloadFlags();
            }
            if (GUILayout.Button("关闭", GUILayout.Width(60f)))
            {
                isOpen = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            DrawBackgroundRunControl();
            GUILayout.Space(8f);
            DrawShopControl();
            GUILayout.Space(8f);
            DrawHaremControl();
            GUILayout.Space(8f);
            DrawS0702Control();
            GUILayout.Space(8f);
            DrawCheckpointControl();
            GUILayout.Space(8f);
            DrawBattleControl();

            GUILayout.FlexibleSpace();
            GUILayout.Label(statusText, GUI.skin.box, GUILayout.Height(44f));
            GUILayout.Label(
                "提示：这里的功能控制与 Flag 搜索、人物技能编辑相互独立。涉及存档数据的操作建议先备份存档。");
        }

        private void DrawTalentEditor()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索：", GUILayout.Width(55f));
            string newSearch = GUILayout.TextField(talentSearchText, GUILayout.Height(24f));
            if (!string.Equals(newSearch, talentSearchText, StringComparison.Ordinal))
            {
                talentSearchText = newSearch;
            }
            if (GUILayout.Button("刷新", GUILayout.Width(60f)))
            {
                ReloadTalents();
            }
            if (GUILayout.Button("关闭", GUILayout.Width(60f)))
            {
                isOpen = false;
            }
            GUILayout.EndHorizontal();

            RefreshTalentFilterIfNeeded();
            GUILayout.Label(
                "匹配 " + filteredTalents.Count + " / " + allTalents.Count +
                "（可输入技能 ID、中文名称，如 9100、战术、佛学）");

            talentResultScroll = GUILayout.BeginScrollView(
                talentResultScroll,
                GUI.skin.box,
                GUILayout.Height(405f));
            int displayCount = Math.Min(filteredTalents.Count, 200);
            for (int index = 0; index < displayCount; index++)
            {
                TalentEntry entry = filteredTalents[index];
                string label =
                    entry.Id + "    [" + entry.Data.Level + "/" + entry.MaxLevel + "]    " +
                    entry.Name;
                if (GUILayout.Button(label, GUILayout.Height(24f)))
                {
                    SelectTalent(entry);
                }
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6f);
            DrawSelectedTalent();
        }

        private void DrawSelectedTalent()
        {
            TalentEntry selected = FindTalent(selectedTalentId);
            if (selected == null)
            {
                GUILayout.Label("尚未选择人物技能。");
                return;
            }

            GUILayout.Label("ID： " + selected.Id + "    名称： " + selected.Name);
            GUILayout.Label(
                "当前等级： " + selected.Data.Level +
                "    游戏上限： " + selected.MaxLevel +
                "    显示等级： " + (selected.Data.DisplayLevel ? "是" : "否"));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-1", GUILayout.Width(70f)))
            {
                ApplyTalentDelta(selected, -1);
            }
            if (GUILayout.Button("+1", GUILayout.Width(70f)))
            {
                ApplyTalentDelta(selected, 1);
            }
            GUILayout.Label("设定为：", GUILayout.Width(65f));
            talentSetValueText = GUILayout.TextField(
                talentSetValueText,
                GUILayout.Width(90f),
                GUILayout.Height(24f));
            if (GUILayout.Button("设定", GUILayout.Width(70f)))
            {
                int value;
                if (!int.TryParse(talentSetValueText, out value))
                {
                    statusText = "技能设定失败：请输入整数。";
                }
                else
                {
                    ApplyTalentSet(selected, value);
                }
            }
            if (GUILayout.Button("重置为 0", GUILayout.Width(90f)))
            {
                ApplyTalentSet(selected, 0);
            }
            GUI.enabled = lastTalentChange != null;
            if (GUILayout.Button("撤销技能修改", GUILayout.Width(120f)))
            {
                UndoLastTalentChange();
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawShopControl()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("四师兄商店控制");

            GUILayout.BeginHorizontal();
            bool newEnabled = GUILayout.Toggle(
                allItemsShopEnabled.Value,
                "四师兄售卖全部物品",
                GUILayout.Width(220f));
            if (newEnabled != allItemsShopEnabled.Value)
            {
                ApplyShopMode(newEnabled, true);
            }
            if (GUILayout.Button("立即按当前模式重建商店", GUILayout.Width(190f)))
            {
                ApplyShopMode(allItemsShopEnabled.Value, true);
            }
            GUILayout.EndHorizontal();

            GUILayout.Label(
                allItemsShopEnabled.Value
                    ? "当前模式：全物品商店。"
                    : "当前模式：原版商店（关闭全物品扩充）。");
            GUILayout.EndVertical();
        }

        private void DrawBackgroundRunControl()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("后台运行");

            bool enabled = runInBackground.Value;
            bool newEnabled = GUILayout.Toggle(
                enabled,
                "失去焦点后继续运行并播放声音");
            if (newEnabled != enabled)
            {
                runInBackground.Value = newEnabled;
            }

            GUILayout.Label(
                enabled
                    ? "当前：Alt+Tab 或点击其他窗口后，游戏、战斗、动画和音乐都会继续。"
                    : "当前：使用游戏原版行为，窗口失去焦点后暂停运行及声音。");
            GUILayout.EndVertical();
        }

        private void OnRunInBackgroundSettingChanged(object sender, EventArgs args)
        {
            ApplyRunInBackground(runInBackground.Value, true);
        }

        private void ApplyRunInBackground(bool enabled, bool updateStatus)
        {
            Application.runInBackground = enabled;
            if (enabled)
            {
                TryWakeWwiseAudio();
            }

            string message = enabled
                ? "已开启后台运行：窗口失去焦点后游戏与声音会继续。"
                : "已关闭后台运行：恢复游戏原版失焦暂停行为。";
            if (updateStatus)
            {
                statusText = message;
            }
            Logger.LogInfo(message);
        }

        private void TryWakeWwiseAudio()
        {
            try
            {
                Type soundEngineType = GetWwiseType(
                    "AkSoundEngine",
                    "AK.Wwise.Unity.API");
                if (soundEngineType == null)
                {
                    return;
                }

                MethodInfo isInitialized = AccessTools.Method(
                    soundEngineType,
                    "IsInitialized",
                    Type.EmptyTypes);
                if (isInitialized == null ||
                    !Convert.ToBoolean(isInitialized.Invoke(null, null)))
                {
                    return;
                }

                MethodInfo wakeup = AccessTools.Method(
                    soundEngineType,
                    "WakeupFromSuspend",
                    Type.EmptyTypes);
                MethodInfo render = AccessTools.Method(
                    soundEngineType,
                    "RenderAudio",
                    Type.EmptyTypes);
                if (wakeup != null)
                {
                    wakeup.Invoke(null, null);
                }
                if (render != null)
                {
                    render.Invoke(null, null);
                }
            }
            catch (Exception exception)
            {
                Logger.LogWarning("Could not wake Wwise audio: " + exception.Message);
            }
        }

        private void PatchWwiseAudioFocusHandling()
        {
            try
            {
                Type controllerType = GetWwiseType(
                    "AkSoundEngineController",
                    "AK.Wwise.Unity.MonoBehaviour");
                MethodInfo original = controllerType == null
                    ? null
                    : AccessTools.Method(
                        controllerType,
                        "ActivateAudio",
                        new[] { typeof(bool), typeof(bool) });
                MethodInfo prefix = AccessTools.Method(
                    typeof(FlagEditor),
                    nameof(KeepWwiseAudioActivePrefix));
                if (original == null || prefix == null)
                {
                    Logger.LogWarning(
                        "Wwise focus handler was not found; background audio could not be patched.");
                    return;
                }

                harmony.Patch(original, prefix: new HarmonyMethod(prefix));
                Logger.LogInfo("Wwise focus-loss audio suspension patch installed.");
            }
            catch (Exception exception)
            {
                Logger.LogWarning(
                    "Could not patch Wwise focus handling: " + exception.Message);
            }
        }

        private static Type GetWwiseType(string typeName, string assemblyName)
        {
            return Type.GetType(typeName + ", " + assemblyName, false) ??
                   AccessTools.TypeByName(typeName);
        }

        private void DrawHaremControl()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("修罗场事件控制");

            FlagEntry trigger = FindEntry("M70059");
            FlagEntry occurred = FindEntry("M70054");
            GUILayout.BeginHorizontal();
            bool disabled = disableHaremEvents.Value;
            bool newDisabled = GUILayout.Toggle(
                disabled,
                "禁用修罗场系列事件",
                GUILayout.Width(220f));
            if (newDisabled != disabled)
            {
                ApplyHaremEventsDisabled(newDisabled);
            }

            string triggerState = trigger == null ? "?" : trigger.Data.State.ToString();
            string occurredState = occurred == null ? "?" : occurred.Data.State.ToString();
            GUILayout.Label("启动 M70059=" + triggerState + "    已发生 M70054=" + occurredState);
            GUILayout.EndHorizontal();

            GUILayout.Label(
                disabled
                    ? "当前：已封锁 M70059=1 和 M7005 任务登记；不会启动修罗场系列事件。"
                    : "当前：使用游戏原本的事件判断；解除禁用不会主动触发或登记事件。");
            GUILayout.EndVertical();
        }

        private void DrawS0702Control()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("S0702 自然触发");

            bool enabled = enableS0702NormalTrigger.Value;
            bool newEnabled = GUILayout.Toggle(
                enabled,
                "启用 S0702 任务并按瑞笙好感 > 30 正常触发");
            if (newEnabled != enabled)
            {
                enableS0702NormalTrigger.Value = newEnabled;
                statusText = newEnabled
                    ? "已启用 S0702 自然触发：任务入口已激活，好感 > 200 改按 > 30 判断。"
                    : "已关闭 S0702 自然触发：任务入口恢复禁用，并恢复原本的好感 > 200 判断。";
                Logger.LogInfo(statusText);
            }

            GUILayout.Label(
                enabled
                    ? "当前：S0702 两个任务入口 active=true；日期、路线 Flag 等其他条件仍按原版判断。"
                    : "当前：S0702 任务入口 active=false，并保留作者设置的不可达好感门槛。");
            GUILayout.EndVertical();
        }

        private void OnS0702NormalTriggerSettingChanged(object sender, EventArgs args)
        {
            ApplyS0702MissionActivation(enableS0702NormalTrigger.Value, true);
        }

        private void ApplyS0702MissionActivation(bool enabled, bool logResult)
        {
            if (MissionActiveField == null)
            {
                if (logResult)
                {
                    Logger.LogWarning("MissionCheckData._active was not found; S0702 activation was not changed.");
                }
                return;
            }

            MissionCheckData[] missions = Resources.FindObjectsOfTypeAll<MissionCheckData>();
            int found = 0;
            int changed = 0;
            foreach (MissionCheckData mission in missions)
            {
                if (mission == null || !S0702MissionChecks.Contains(mission.name))
                {
                    continue;
                }

                found++;
                bool current = (bool)MissionActiveField.GetValue(mission);
                if (current != enabled)
                {
                    MissionActiveField.SetValue(mission, enabled);
                    changed++;
                }
            }

            if (logResult)
            {
                Logger.LogInfo(
                    "S0702 mission activation=" + enabled +
                    ", found=" + found +
                    ", changed=" + changed);
            }
        }

        private void DrawCheckpointControl()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("检查点更新显示");

            GUILayout.BeginHorizontal();
            bool enabled = displayCheckpointUpdates.Value;
            bool newEnabled = GUILayout.Toggle(
                enabled,
                "在剧情屏幕显示 SetFlag / AddFlag 更新",
                GUILayout.Width(310f));
            if (newEnabled != enabled)
            {
                displayCheckpointUpdates.Value = newEnabled;
                statusText = newEnabled
                    ? "已开启检查点更新显示。"
                    : "已关闭检查点更新显示。";
                Logger.LogInfo(statusText);
            }

            GUILayout.Label("颜色：", GUILayout.Width(45f));
            checkpointColor.Value = GUILayout.TextField(
                checkpointColor.Value,
                GUILayout.Width(90f),
                GUILayout.Height(24f));
            GUILayout.EndHorizontal();

            GUILayout.Label(
                "使用 Flag 开发备注作为中文名称；没有备注时显示 ID。默认关闭，避免大量提示或剧情剧透。");
            GUILayout.EndVertical();
        }

        private void DrawBattleControl()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("战斗 / 战役控制");

            GameLevelManager battleManager = GameLevelManager.Instance;
            bool canWinBattle = battleManager != null && !battleManager.IsGameOver;

            GUILayout.BeginHorizontal();
            GUI.enabled = canWinBattle;
            if (GUILayout.Button("当前战役直接获胜（友军胜利）", GUILayout.Width(245f)))
            {
                ForceCurrentBattleWin();
            }
            GUI.enabled = true;

            GUILayout.Label(
                battleManager == null
                    ? "当前不在战役场景。"
                    : (battleManager.IsGameOver
                        ? "当前战役已经结束。"
                        : "已检测到战役，可执行正常胜利结算。"));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void ForceCurrentBattleWin()
        {
            GameLevelManager battleManager = GameLevelManager.Instance;
            if (battleManager == null)
            {
                statusText = "战役直接获胜失败：当前不在 Battle 战役场景。";
                return;
            }
            if (battleManager.IsGameOver)
            {
                statusText = "战役直接获胜未执行：当前战役已经结束。";
                return;
            }

            Time.timeScale = 1f;
            battleManager.ShowGameOver(GameOverType.FriendWin, true);
            statusText = "已执行战役友军胜利，并进入游戏原生结算流程。";
            Logger.LogInfo(statusText);
            isOpen = false;
        }

        private void DrawSelectedFlag()
        {
            FlagEntry selected = FindEntry(selectedId);
            if (selected == null)
            {
                GUILayout.Label("尚未选择 flag。");
                return;
            }

            int defaultValue = GetDefaultValue(selected.Data);
            GUILayout.Label("ID： " + selected.Id);
            GUILayout.Label("名称/备注： " + selected.Note);
            GUILayout.Label("当前值： " + selected.Data.State + "    默认值： " + defaultValue);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-10")) ApplyDelta(selected, -10);
            if (GUILayout.Button("-1")) ApplyDelta(selected, -1);
            if (GUILayout.Button("+1")) ApplyDelta(selected, 1);
            if (GUILayout.Button("+10")) ApplyDelta(selected, 10);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("设定为：", GUILayout.Width(65f));
            setValueText = GUILayout.TextField(setValueText, GUILayout.Width(140f), GUILayout.Height(24f));
            if (GUILayout.Button("设定", GUILayout.Width(80f)))
            {
                int value;
                if (!int.TryParse(setValueText, out value))
                {
                    statusText = "设定失败：请输入有效整数。";
                }
                else
                {
                    ApplySet(selected, value);
                }
            }
            if (GUILayout.Button("恢复默认 " + defaultValue, GUILayout.Width(125f)))
            {
                ApplySet(selected, defaultValue);
            }
            GUI.enabled = lastChange != null;
            if (GUILayout.Button("撤销上次修改", GUILayout.Width(125f)))
            {
                UndoLastChange();
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void ReloadTalents()
        {
            allTalents.Clear();
            filteredTalents.Clear();
            lastTalentSearchText = null;

            PlayerStatManagerData manager = PlayerStatManagerData.Instance;
            if (manager == null || manager.Talents == null || manager.Talents.List == null)
            {
                statusText = "人物技能数据尚未载入；请进入游戏或载入存档后点击“刷新”。";
                return;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlayerTalentData talent in manager.Talents.List)
            {
                if (talent == null || string.IsNullOrEmpty(talent.Id) || !seen.Add(talent.Id))
                {
                    continue;
                }

                allTalents.Add(
                    new TalentEntry(
                        talent,
                        ResolveTalentName(talent),
                        GetTalentMaxLevel(talent)));
            }

            allTalents.Sort(delegate(TalentEntry left, TalentEntry right)
            {
                return string.CompareOrdinal(left.Id, right.Id);
            });

            statusText =
                "已载入 " + allTalents.Count +
                " 个人物技能（包含学问、被动、战斗技能和状态类 Talent）。";
        }

        private void RefreshTalentFilterIfNeeded()
        {
            if (string.Equals(
                talentSearchText,
                lastTalentSearchText,
                StringComparison.Ordinal))
            {
                return;
            }

            filteredTalents.Clear();
            string term = (talentSearchText ?? string.Empty).Trim();
            foreach (TalentEntry entry in allTalents)
            {
                if (term.Length == 0 ||
                    entry.Id.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    filteredTalents.Add(entry);
                }
            }

            lastTalentSearchText = talentSearchText;
            talentResultScroll = Vector2.zero;
        }

        private void SelectTalent(TalentEntry entry)
        {
            selectedTalentId = entry.Id;
            talentSetValueText = entry.Data.Level.ToString();
            statusText = "已选择人物技能 " + entry.Id + "（" + entry.Name + "）。";
        }

        private void ApplyTalentDelta(TalentEntry entry, int delta)
        {
            int oldValue = entry.Data.Level;
            PlayerStatManagerData.Instance.Talents.Add(entry.Id, delta);
            int newValue = entry.Data.Level;
            lastTalentChange = new TalentChange(entry.Id, oldValue, newValue);
            talentSetValueText = newValue.ToString();
            statusText =
                entry.Id + " " + entry.Name + "： " +
                oldValue + " -> " + newValue +
                "（增量 " + FormatSigned(delta) + "）";
        }

        private void ApplyTalentSet(TalentEntry entry, int requestedValue)
        {
            int value = Math.Max(0, Math.Min(requestedValue, entry.MaxLevel));
            int oldValue = entry.Data.Level;
            PlayerStatManagerData.Instance.Talents.Set(entry.Id, value);
            int newValue = entry.Data.Level;
            lastTalentChange = new TalentChange(entry.Id, oldValue, newValue);
            talentSetValueText = newValue.ToString();
            statusText =
                entry.Id + " " + entry.Name + "： " +
                oldValue + " -> " + newValue +
                (value == requestedValue
                    ? "（直接设定）"
                    : "（输入值已限制到 0-" + entry.MaxLevel + "）");
        }

        private void UndoLastTalentChange()
        {
            if (lastTalentChange == null)
            {
                return;
            }

            TalentEntry entry = FindTalent(lastTalentChange.Id);
            if (entry == null)
            {
                statusText = "技能撤销失败：找不到 " + lastTalentChange.Id + "。";
                return;
            }

            int currentValue = entry.Data.Level;
            PlayerStatManagerData.Instance.Talents.Set(entry.Id, lastTalentChange.OldValue);
            talentSetValueText = lastTalentChange.OldValue.ToString();
            statusText =
                "已撤销技能修改 " + entry.Id + " " + entry.Name + "： " +
                currentValue + " -> " + lastTalentChange.OldValue;
            lastTalentChange = null;
        }

        private void ReloadFlags()
        {
            allFlags.Clear();
            filteredFlags.Clear();
            lastSearchText = null;

            MissionManagerData manager = MissionManagerData.Instance;
            if (manager == null || manager.FlagsCollection == null)
            {
                statusText = "Flag 数据尚未载入；请进入游戏或载入存档后点击“刷新”。";
                return;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (FlagCollectionData collection in manager.FlagsCollection)
            {
                if (collection == null || collection.List == null)
                {
                    continue;
                }

                foreach (FlagData flag in collection.List)
                {
                    if (flag == null || string.IsNullOrEmpty(flag.name) || !seen.Add(flag.name))
                    {
                        continue;
                    }

                    allFlags.Add(new FlagEntry(flag));
                }
            }

            allFlags.Sort(delegate(FlagEntry left, FlagEntry right)
            {
                return string.CompareOrdinal(left.Id, right.Id);
            });

            statusText = "已载入 " + allFlags.Count + " 个 flag。选择项目后再执行修改。";
        }

        private void RefreshFilterIfNeeded()
        {
            if (string.Equals(searchText, lastSearchText, StringComparison.Ordinal))
            {
                return;
            }

            filteredFlags.Clear();
            string term = (searchText ?? string.Empty).Trim();

            foreach (FlagEntry entry in allFlags)
            {
                if (term.Length == 0 ||
                    entry.Id.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.Note.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    filteredFlags.Add(entry);
                }
            }

            lastSearchText = searchText;
            resultScroll = Vector2.zero;
        }

        private void SelectFlag(FlagEntry entry)
        {
            selectedId = entry.Id;
            setValueText = entry.Data.State.ToString();
            statusText = "已选择 " + entry.Id + "。";
        }

        private void ApplyDelta(FlagEntry entry, int delta)
        {
            int oldValue = entry.Data.State;
            MissionManagerData.Instance.AddFlag(entry.Id, delta);
            int newValue = entry.Data.State;
            lastChange = new FlagChange(entry.Id, oldValue, newValue);
            setValueText = newValue.ToString();
            statusText = entry.Id + "： " + oldValue + " -> " + newValue +
                         "（增量 " + FormatSigned(delta) + "）";
        }

        private void ApplySet(FlagEntry entry, int value)
        {
            int oldValue = entry.Data.State;
            MissionManagerData.Instance.SetFlag(entry.Id, value);
            int newValue = entry.Data.State;
            lastChange = new FlagChange(entry.Id, oldValue, newValue);
            setValueText = newValue.ToString();
            statusText = entry.Id + "： " + oldValue + " -> " + newValue + "（直接设定）";
        }

        private void ApplyHaremEventsDisabled(bool disabled)
        {
            disableHaremEvents.Value = disabled;
            if (disabled)
            {
                EnforceHaremDisabled();
                statusText =
                    "已禁用修罗场系列事件：M70059 的启动写入及 M7005 任务登记都会被拦截。";
            }
            else
            {
                statusText =
                    "已解除修罗场事件禁用：恢复游戏原本判断，未主动触发或登记任何事件。";
            }
            Logger.LogInfo(statusText);
        }

        private void EnforceHaremDisabled()
        {
            if (!IsHaremEventsDisabled())
            {
                return;
            }

            MissionManagerData manager = MissionManagerData.Instance;
            if (manager == null)
            {
                return;
            }

            FlagData trigger = manager.GetFlag("M70059");
            if (trigger != null && trigger.State != 0)
            {
                manager.SetFlag("M70059", 0);
            }
        }

        private static bool IsHaremEventsDisabled()
        {
            return DisableHaremEventsSetting != null && DisableHaremEventsSetting.Value;
        }

        private static bool IsS0702NormalTriggerEnabled()
        {
            return EnableS0702NormalTriggerSetting != null &&
                   EnableS0702NormalTriggerSetting.Value;
        }

        private static bool IsRuiShengVariable(StatGroupVariable variable)
        {
            if (variable == null || string.IsNullOrEmpty(variable.name))
            {
                return false;
            }

            return variable.name.IndexOf("瑞笙", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   variable.name.IndexOf("ruisheng", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   variable.name.IndexOf("rui_sheng", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsRunInBackgroundEnabled()
        {
            return RunInBackgroundSetting != null && RunInBackgroundSetting.Value;
        }

        private static bool KeepWwiseAudioActivePrefix(bool activate)
        {
            return activate || !IsRunInBackgroundEnabled();
        }

        [HarmonyPatch(typeof(SwitchResultData), "Execute")]
        private static class TrackSwitchCheckpointPatch
        {
            private static void Prefix(SwitchResultData __instance, out string __state)
            {
                __state = activeSwitchName;
                activeSwitchName = __instance == null ? string.Empty : __instance.name;
            }

            private static Exception Finalizer(Exception __exception, string __state)
            {
                activeSwitchName = __state;
                return __exception;
            }
        }

        [HarmonyPatch(typeof(StatCompareItem), "Check")]
        private static class LowerS0702FavorabilityGatePatch
        {
            private static void Postfix(StatCompareItem __instance, ref bool __result)
            {
                if (!IsS0702NormalTriggerEnabled() ||
                    !S0702GateSwitches.Contains(activeSwitchName) ||
                    __instance == null ||
                    StatCompareOperatorField == null ||
                    StatCompareValue1Field == null ||
                    StatCompareValue2Field == null)
                {
                    return;
                }

                StatGroupVariable value1 =
                    StatCompareValue1Field.GetValue(__instance) as StatGroupVariable;
                StatGroupVariable value2 =
                    StatCompareValue2Field.GetValue(__instance) as StatGroupVariable;
                if (value1 == null || value2 == null)
                {
                    return;
                }

                int result1 = value1.GetResult();
                int result2 = value2.GetResult();
                bool changed = false;
                if (result1 == 200 && IsRuiShengVariable(value2))
                {
                    result1 = 30;
                    changed = true;
                }
                if (result2 == 200 && IsRuiShengVariable(value1))
                {
                    result2 = 30;
                    changed = true;
                }
                if (!changed)
                {
                    return;
                }

                StatCompareType compareOperator =
                    (StatCompareType)StatCompareOperatorField.GetValue(__instance);
                __result = GameStatUtils.StatCompare(result1, result2, compareOperator);
            }
        }

        // ScriptTrainer 及 Lean Localization 都可能反复设置按钮文字；在 UI 文本入口处
        // 只替换完全匹配的标签，既能覆盖后续刷新，也不改动按钮事件或战斗逻辑。
        [HarmonyPatch(typeof(Text), "set_text")]
        private static class ScriptTrainerDirectWinLabelPatch
        {
            private static void Prefix(ref string __0)
            {
                if (string.Equals(__0, "直接获胜", StringComparison.Ordinal) ||
                    string.Equals(__0, "直接獲胜", StringComparison.Ordinal))
                {
                    __0 = "直接獲勝";
                }
            }
        }

        [HarmonyPatch(typeof(MissionManagerData), "SetFlag")]
        private static class BlockHaremTriggerFlagPatch
        {
            private static void Prefix(string name, ref int value)
            {
                if (IsHaremEventsDisabled() &&
                    string.Equals(name, "M70059", StringComparison.Ordinal) &&
                    value != 0)
                {
                    value = 0;
                }
            }
        }

        [HarmonyPatch(typeof(PlayerStatManagerData), "SetMissionTime")]
        private static class BlockHaremMissionTimePatch
        {
            private static bool Prefix(string name)
            {
                return !IsHaremEventsDisabled() ||
                       !string.Equals(name, "M7005", StringComparison.Ordinal);
            }
        }

        [HarmonyPatch(typeof(MissionManagerData), "SetFlag")]
        private static class DisplaySetFlagCheckpointPatch
        {
            private static void Postfix(MissionManagerData __instance, string name)
            {
                DisplayCheckpointUpdate(__instance, name);
            }
        }

        [HarmonyPatch(typeof(MissionManagerData), "AddFlag")]
        private static class DisplayAddFlagCheckpointPatch
        {
            private static void Postfix(MissionManagerData __instance, string name)
            {
                DisplayCheckpointUpdate(__instance, name);
            }
        }

        private static void DisplayCheckpointUpdate(MissionManagerData manager, string name)
        {
            if (DisplayCheckpointUpdatesSetting == null ||
                !DisplayCheckpointUpdatesSetting.Value ||
                manager == null ||
                string.IsNullOrEmpty(name))
            {
                return;
            }

            try
            {
                FlagData flag = manager.GetFlag(name);
                StoryMainUI storyUi = StoryMainUI.Instance;
                if (flag == null || storyUi == null)
                {
                    return;
                }

                string displayName = string.IsNullOrWhiteSpace(flag.DevNote)
                    ? flag.name
                    : flag.DevNote.Trim();
                displayName = EscapeCheckpointText(displayName);

                string message =
                    "<size=23%>[检查点更新] " +
                    "<color=" + GetCheckpointColor() + ">" +
                    displayName + "=" + flag.State +
                    "</color></size>";
                storyUi.DisplayMessageText(message);
            }
            catch
            {
            }
        }

        private static string GetCheckpointColor()
        {
            string value = CheckpointColorSetting == null
                ? string.Empty
                : (CheckpointColorSetting.Value ?? string.Empty).Trim();
            if (value.Length > 0 && !value.StartsWith("#", StringComparison.Ordinal))
            {
                value = "#" + value;
            }

            Color parsed;
            return ColorUtility.TryParseHtmlString(value, out parsed)
                ? value
                : "#50c8ff";
        }

        private static string EscapeCheckpointText(string value)
        {
            return (value ?? string.Empty)
                .Replace("<", "＜")
                .Replace(">", "＞");
        }

        private void UndoLastChange()
        {
            if (lastChange == null)
            {
                return;
            }

            FlagEntry entry = FindEntry(lastChange.Id);
            if (entry == null)
            {
                statusText = "撤销失败：找不到 " + lastChange.Id + "。";
                return;
            }

            int currentValue = entry.Data.State;
            MissionManagerData.Instance.SetFlag(entry.Id, lastChange.OldValue);
            statusText = "已撤销 " + entry.Id + "： " + currentValue + " -> " + lastChange.OldValue;
            setValueText = lastChange.OldValue.ToString();
            lastChange = null;
        }

        private void ApplyShopMode(bool enabled, bool rebuild)
        {
            allItemsShopEnabled.Value = enabled;

            string error;
            if (!TrySetScriptTrainerShopFlag(enabled, out error))
            {
                statusText = "商店开关设置失败：" + error;
                Logger.LogWarning(statusText);
                return;
            }

            if (!rebuild)
            {
                statusText = enabled ? "已开启全物品商店。" : "已关闭全物品商店。";
                return;
            }

            ShopDatabase shop = ShopDatabase.Instance;
            if (shop == null)
            {
                statusText = "开关已保存；商店数据尚未载入，将在读档时生效。";
                return;
            }

            shop.NewShop();
            statusText =
                (enabled ? "已重建为全物品商店。" : "已重建为原版商店。") +
                " 书籍 " + shop.Books.Count +
                "，杂物 " + shop.Miscs.Count +
                "，消耗品 " + shop.Consumables.Count +
                "，特殊物品 " + shop.Specials.Count + "。";
            Logger.LogInfo(statusText);
        }

        private static bool TrySetScriptTrainerShopFlag(bool enabled, out string error)
        {
            error = string.Empty;
            Type trainerType = null;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                trainerType = assembly.GetType("ScriptTrainer.ScriptTrainer", false);
                if (trainerType != null)
                {
                    break;
                }
            }

            if (trainerType == null)
            {
                error = "未找到 ScriptTrainer 插件。";
                return false;
            }

            PropertyInfo property = trainerType.GetProperty(
                "AllItems",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (property == null)
            {
                error = "未找到 ScriptTrainer.AllItems 配置。";
                return false;
            }

            object configEntry = property.GetValue(null, null);
            if (configEntry == null)
            {
                error = "ScriptTrainer.AllItems 尚未初始化。";
                return false;
            }

            PropertyInfo valueProperty = configEntry.GetType().GetProperty("Value");
            if (valueProperty == null)
            {
                error = "无法访问 ScriptTrainer.AllItems.Value。";
                return false;
            }

            valueProperty.SetValue(configEntry, enabled, null);
            return true;
        }

        private TalentEntry FindTalent(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            foreach (TalentEntry entry in allTalents)
            {
                if (string.Equals(entry.Id, id, StringComparison.Ordinal))
                {
                    return entry;
                }
            }

            return null;
        }

        private static string ResolveTalentName(PlayerTalentData talent)
        {
            string key = talent.GetIdKey();
            try
            {
                LocalizationManager localization = LocalizationManager.Instance;
                if (localization != null && localization.LocaleResolver != null)
                {
                    string value = localization.LocaleResolver.GetString(key);
                    if (!string.IsNullOrEmpty(value))
                    {
                        return value;
                    }
                }
            }
            catch
            {
            }

            return string.IsNullOrEmpty(key) ? talent.Id : key;
        }

        private static int GetTalentMaxLevel(PlayerTalentData talent)
        {
            if (TalentMaxLevelField == null)
            {
                return Math.Max(1, talent.Level);
            }

            object value = TalentMaxLevelField.GetValue(talent);
            return value is int ? Math.Max(0, (int)value) : Math.Max(1, talent.Level);
        }

        private FlagEntry FindEntry(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            foreach (FlagEntry entry in allFlags)
            {
                if (string.Equals(entry.Id, id, StringComparison.Ordinal))
                {
                    return entry;
                }
            }

            return null;
        }

        private static int GetDefaultValue(FlagData flag)
        {
            return DefaultField == null ? 0 : (int)DefaultField.GetValue(flag);
        }

        private static string FormatSigned(int value)
        {
            return value > 0 ? "+" + value : value.ToString();
        }

        private sealed class TalentEntry
        {
            public readonly PlayerTalentData Data;
            public readonly string Id;
            public readonly string Name;
            public readonly int MaxLevel;

            public TalentEntry(PlayerTalentData data, string name, int maxLevel)
            {
                Data = data;
                Id = data.Id ?? string.Empty;
                Name = string.IsNullOrEmpty(name) ? Id : name;
                MaxLevel = maxLevel;
            }
        }

        private sealed class TalentChange
        {
            public readonly string Id;
            public readonly int OldValue;
            public readonly int NewValue;

            public TalentChange(string id, int oldValue, int newValue)
            {
                Id = id;
                OldValue = oldValue;
                NewValue = newValue;
            }
        }

        private sealed class FlagEntry
        {
            public readonly FlagData Data;
            public readonly string Id;
            public readonly string Note;
            public readonly string ShortNote;

            public FlagEntry(FlagData data)
            {
                Data = data;
                Id = data.name ?? string.Empty;
                Note = NormalizeNote(data.DevNote);
                ShortNote = FirstLine(Note);
            }

            private static string NormalizeNote(string value)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    return "（无开发备注）";
                }
                return value.Trim();
            }

            private static string FirstLine(string value)
            {
                int newline = value.IndexOf('\n');
                return newline < 0 ? value : value.Substring(0, newline).Trim();
            }
        }

        private sealed class FlagChange
        {
            public readonly string Id;
            public readonly int OldValue;
            public readonly int NewValue;

            public FlagChange(string id, int oldValue, int newValue)
            {
                Id = id;
                OldValue = oldValue;
                NewValue = newValue;
            }
        }
    }
}
