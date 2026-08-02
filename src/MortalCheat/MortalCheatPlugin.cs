using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.Mono;
using BepInEx.Unity.Mono.Configuration;
using Mortal.Core;
using UnityEngine;

namespace LegendOfMortalMortalCheat
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class MortalCheatPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "MortalCheat";
        public const string PluginName = "MortalCheat F1 Port";
        public const string PluginVersion = "2.0.0";

        private enum EditorTab
        {
            PlayerStats,
            Relationships,
            Books,
            Consumables,
            SpecialItems,
            Miscs
        }

        private sealed class NumericEntry<T> where T : UnityEngine.Object
        {
            public string Id;
            public string DisplayName;
            public T Target;
            public string InputText;
            public int LastObservedValue;
            public bool IsLocked;
            public int LockedValue;
        }

        private readonly List<NumericEntry<GameStat>> playerStats =
            new List<NumericEntry<GameStat>>();
        private readonly List<NumericEntry<RelationshipStat>> relationships =
            new List<NumericEntry<RelationshipStat>>();
        private readonly List<NumericEntry<ItemData>> books =
            new List<NumericEntry<ItemData>>();
        private readonly List<NumericEntry<ItemData>> consumables =
            new List<NumericEntry<ItemData>>();
        private readonly List<NumericEntry<ItemData>> specialItems =
            new List<NumericEntry<ItemData>>();
        private readonly List<NumericEntry<ItemData>> miscs =
            new List<NumericEntry<ItemData>>();

        private readonly Vector2[] scrollPositions = new Vector2[6];

        private ConfigEntry<KeyboardShortcut> windowShortcut;
        private Rect windowRect = new Rect(80f, 60f, 900f, 720f);
        private EditorTab currentTab;
        private bool windowOpen;
        private string searchText = string.Empty;
        private string statusText = "载入存档后按 F1 打开，修改数值后点“应用”或按 Enter。";

        private void Awake()
        {
            windowShortcut = Config.Bind(
                "General",
                "windowShortcut",
                new KeyboardShortcut(KeyCode.F1),
                "Shortcut used to open or close the independent F1 trainer window.");

            Logger.LogInfo(
                PluginName + " " + PluginVersion + " loaded. Press " +
                windowShortcut.Value + " to open the window.");
        }

        private void Update()
        {
            if (windowShortcut.Value.IsDown())
            {
                windowOpen = !windowOpen;
                if (windowOpen)
                {
                    RefreshAllData();
                }
            }

            EnforceLockedValues();
        }

        private void OnGUI()
        {
            if (!windowOpen)
            {
                return;
            }

            ClampWindowToScreen();
            windowRect = GUI.Window(
                GetInstanceID(),
                windowRect,
                DrawWindow,
                "活侠传内置修改器（F1）");
        }

        private void DrawWindow(int windowId)
        {
            GUILayout.BeginVertical();

            GUILayout.BeginHorizontal();
            DrawTabButton(EditorTab.PlayerStats, "角色属性");
            DrawTabButton(EditorTab.Relationships, "好感度");
            DrawTabButton(EditorTab.Books, "书籍");
            DrawTabButton(EditorTab.Consumables, "消耗品");
            DrawTabButton(EditorTab.SpecialItems, "贵重品");
            DrawTabButton(EditorTab.Miscs, "杂物");
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索：", GUILayout.Width(50f));
            searchText = GUILayout.TextField(searchText ?? string.Empty, GUILayout.Height(24f));
            if (GUILayout.Button("刷新数据", GUILayout.Width(80f)))
            {
                RefreshAllData();
            }
            if (GUILayout.Button("关闭", GUILayout.Width(60f)))
            {
                windowOpen = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.Label("名称", GUILayout.Width(285f));
            GUILayout.Label("锁定", GUILayout.Width(58f));
            GUILayout.Label("数值", GUILayout.Width(110f));
            GUILayout.Label("操作", GUILayout.Width(62f));
            GUILayout.Label("允许范围");
            GUILayout.EndHorizontal();

            switch (currentTab)
            {
                case EditorTab.PlayerStats:
                    DrawPlayerStats();
                    break;
                case EditorTab.Relationships:
                    DrawRelationships();
                    break;
                case EditorTab.Books:
                    DrawItems(books, EditorTab.Books);
                    break;
                case EditorTab.Consumables:
                    DrawItems(consumables, EditorTab.Consumables);
                    break;
                case EditorTab.SpecialItems:
                    DrawItems(specialItems, EditorTab.SpecialItems);
                    break;
                case EditorTab.Miscs:
                    DrawItems(miscs, EditorTab.Miscs);
                    break;
            }

            GUILayout.Space(5f);
            GUILayout.Label(statusText, GUI.skin.box, GUILayout.Height(42f));
            GUILayout.Label(
                "锁定会在本次游戏运行期间持续回写角色属性或好感度；取消勾选后立即停止。物品数量不提供锁定。修改会在游戏正常保存时进入存档，使用前建议备份存档。",
                GUI.skin.box,
                GUILayout.Height(48f));
            GUILayout.EndVertical();

            GUI.DragWindow(new Rect(0f, 0f, windowRect.width, 24f));
        }

        private void DrawTabButton(EditorTab tab, string title)
        {
            string label = currentTab == tab ? "▶ " + title : title;
            if (GUILayout.Button(label, GUILayout.Height(25f)))
            {
                currentTab = tab;
            }
        }

        private void DrawPlayerStats()
        {
            int tabIndex = (int)EditorTab.PlayerStats;
            scrollPositions[tabIndex] = GUILayout.BeginScrollView(
                scrollPositions[tabIndex],
                GUI.skin.box,
                GUILayout.Height(Mathf.Max(300f, windowRect.height - 235f)));

            int visibleCount = 0;
            for (int i = 0; i < playerStats.Count; i++)
            {
                NumericEntry<GameStat> entry = playerStats[i];
                if (entry.Target == null || !MatchesSearch(entry))
                {
                    continue;
                }

                visibleCount++;
                DrawGameStatRow(entry, i);
            }

            DrawEmptyMessage(visibleCount, playerStats.Count);
            GUILayout.EndScrollView();
        }

        private void DrawRelationships()
        {
            int tabIndex = (int)EditorTab.Relationships;
            scrollPositions[tabIndex] = GUILayout.BeginScrollView(
                scrollPositions[tabIndex],
                GUI.skin.box,
                GUILayout.Height(Mathf.Max(300f, windowRect.height - 235f)));

            int visibleCount = 0;
            for (int i = 0; i < relationships.Count; i++)
            {
                NumericEntry<RelationshipStat> entry = relationships[i];
                if (entry.Target == null || !MatchesSearch(entry))
                {
                    continue;
                }

                visibleCount++;
                DrawRelationshipRow(entry, i);
            }

            DrawEmptyMessage(visibleCount, relationships.Count);
            GUILayout.EndScrollView();
        }

        private void DrawItems(List<NumericEntry<ItemData>> entries, EditorTab tab)
        {
            int tabIndex = (int)tab;
            scrollPositions[tabIndex] = GUILayout.BeginScrollView(
                scrollPositions[tabIndex],
                GUI.skin.box,
                GUILayout.Height(Mathf.Max(300f, windowRect.height - 235f)));

            int visibleCount = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                NumericEntry<ItemData> entry = entries[i];
                if (entry.Target == null || !MatchesSearch(entry))
                {
                    continue;
                }

                visibleCount++;
                DrawItemRow(entry, tab, i);
            }

            DrawEmptyMessage(visibleCount, entries.Count);
            GUILayout.EndScrollView();
        }

        private void DrawGameStatRow(NumericEntry<GameStat> entry, int index)
        {
            GameStat target = entry.Target;
            DrawNumericRow(
                entry,
                target.Value,
                target.Min,
                target.Max,
                delegate(int value) { target.SetValue(value); },
                true,
                "stat_" + index);
        }

        private void DrawRelationshipRow(NumericEntry<RelationshipStat> entry, int index)
        {
            RelationshipStat target = entry.Target;
            DrawNumericRow(
                entry,
                target.Value,
                0,
                100,
                delegate(int value) { target.SetValue(value); },
                true,
                "relationship_" + index);
        }

        private void DrawItemRow(NumericEntry<ItemData> entry, EditorTab tab, int index)
        {
            ItemData target = entry.Target;
            DrawNumericRow(
                entry,
                target.CurrentCount,
                0,
                100,
                delegate(int value) { target.SetCount(value); },
                false,
                "item_" + (int)tab + "_" + index);
        }

        private void DrawNumericRow<T>(
            NumericEntry<T> entry,
            int currentValue,
            int minValue,
            int maxValue,
            Action<int> setValue,
            bool allowLock,
            string controlName)
            where T : UnityEngine.Object
        {
            string focusedControl = GUI.GetNameOfFocusedControl();
            if (!string.Equals(focusedControl, controlName, StringComparison.Ordinal) &&
                !entry.IsLocked &&
                currentValue != entry.LastObservedValue)
            {
                entry.InputText = currentValue.ToString();
                entry.LastObservedValue = currentValue;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label(entry.DisplayName, GUILayout.Width(285f));

            if (allowLock)
            {
                bool newLock = GUILayout.Toggle(entry.IsLocked, "锁定", GUILayout.Width(58f));
                if (newLock != entry.IsLocked)
                {
                    entry.IsLocked = newLock;
                    if (newLock)
                    {
                        entry.LockedValue = currentValue;
                    }

                    entry.InputText = currentValue.ToString();
                    entry.LastObservedValue = currentValue;
                    statusText = newLock
                        ? "已锁定“" + entry.DisplayName + "”为 " + currentValue + "。"
                        : "已解除“" + entry.DisplayName + "”的锁定。";
                }
            }
            else
            {
                GUILayout.Space(62f);
            }

            GUI.SetNextControlName(controlName);
            entry.InputText = GUILayout.TextField(
                entry.InputText ?? currentValue.ToString(),
                12,
                GUILayout.Width(105f));
            bool apply = GUILayout.Button("应用", GUILayout.Width(58f));

            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.KeyDown &&
                (currentEvent.keyCode == KeyCode.Return ||
                    currentEvent.keyCode == KeyCode.KeypadEnter) &&
                string.Equals(GUI.GetNameOfFocusedControl(), controlName, StringComparison.Ordinal))
            {
                apply = true;
                currentEvent.Use();
            }

            GUILayout.Label(
                minValue + " – " + maxValue,
                GUILayout.MinWidth(105f));
            GUILayout.EndHorizontal();

            if (apply)
            {
                ApplyEntryValue(entry, minValue, maxValue, setValue);
            }
        }

        private void ApplyEntryValue<T>(
            NumericEntry<T> entry,
            int minValue,
            int maxValue,
            Action<int> setValue)
            where T : UnityEngine.Object
        {
            int value;
            if (!int.TryParse(entry.InputText, out value))
            {
                statusText = "“" + entry.DisplayName + "”的输入不是有效整数。";
                return;
            }

            if (value < minValue || value > maxValue)
            {
                statusText =
                    "“" + entry.DisplayName + "”必须在 " + minValue + " 到 " +
                    maxValue + " 之间。";
                return;
            }

            if (entry.IsLocked)
            {
                entry.LockedValue = value;
            }

            setValue(value);
            entry.InputText = value.ToString();
            entry.LastObservedValue = value;
            statusText =
                "已将“" + entry.DisplayName + "”设为 " + value +
                (entry.IsLocked ? "，并更新锁定值。" : "。");
        }

        private void RefreshAllData()
        {
            int statCount = 0;
            int relationshipCount = 0;
            int itemCount = 0;

            try
            {
                PlayerStatManagerData manager = PlayerStatManagerData.Instance;
                if (manager != null)
                {
                    if (manager.Stats != null)
                    {
                        RefreshPlayerStats(manager.Stats);
                        statCount = playerStats.Count;
                    }

                    if (manager.Relationships != null)
                    {
                        RefreshRelationships(manager.Relationships);
                        relationshipCount = relationships.Count;
                    }
                }

                ItemDatabase itemDatabase = ItemDatabase.Instance;
                if (itemDatabase != null)
                {
                    RefreshItems(itemDatabase.Books, books);
                    RefreshItems(itemDatabase.Consumables, consumables);
                    RefreshItems(itemDatabase.Special, specialItems);
                    RefreshItems(itemDatabase.Miscs, miscs);
                    itemCount = books.Count + consumables.Count + specialItems.Count + miscs.Count;
                }
            }
            catch (Exception exception)
            {
                Logger.LogError("Failed to refresh MortalCheat data: " + exception);
                statusText = "刷新失败：" + exception.Message;
                return;
            }

            if (statCount == 0 && relationshipCount == 0 && itemCount == 0)
            {
                statusText = "尚未找到游戏数据。请先载入存档，再点击“刷新数据”。";
                return;
            }

            statusText =
                "刷新完成：角色属性 " + statCount + "，好感度 " + relationshipCount +
                "，物品 " + itemCount + "。";
        }

        private void RefreshPlayerStats(PlayerStatData data)
        {
            Dictionary<string, NumericEntry<GameStat>> oldEntries =
                IndexEntries(playerStats);
            List<NumericEntry<GameStat>> refreshed = new List<NumericEntry<GameStat>>();

            foreach (GameStat stat in data.List)
            {
                if (stat == null)
                {
                    continue;
                }

                string id = stat.StatType.ToString();
                NumericEntry<GameStat> entry;
                if (!oldEntries.TryGetValue(id, out entry))
                {
                    entry = NewEntry(id, id, stat, stat.Value);
                }
                else
                {
                    RebindEntry(entry, stat, stat.Value, stat.Min, stat.Max);
                    entry.DisplayName = id;
                }

                refreshed.Add(entry);
            }

            ReplaceEntries(playerStats, refreshed);
        }

        private void RefreshRelationships(RelationshipData data)
        {
            Dictionary<string, NumericEntry<RelationshipStat>> oldEntries =
                IndexEntries(relationships);
            List<NumericEntry<RelationshipStat>> refreshed =
                new List<NumericEntry<RelationshipStat>>();

            foreach (RelationshipStat relationship in data.List)
            {
                if (relationship == null)
                {
                    continue;
                }

                string id = relationship.Type.ToString();
                NumericEntry<RelationshipStat> entry;
                if (!oldEntries.TryGetValue(id, out entry))
                {
                    entry = NewEntry(id, id, relationship, relationship.Value);
                }
                else
                {
                    RebindEntry(entry, relationship, relationship.Value, 0, 100);
                    entry.DisplayName = id;
                }

                refreshed.Add(entry);
            }

            ReplaceEntries(relationships, refreshed);
        }

        private void RefreshItems(
            ItemDataCollection data,
            List<NumericEntry<ItemData>> destination)
        {
            Dictionary<string, NumericEntry<ItemData>> oldEntries = IndexEntries(destination);
            List<NumericEntry<ItemData>> refreshed = new List<NumericEntry<ItemData>>();

            if (data != null)
            {
                foreach (ItemData item in data.List)
                {
                    if (item == null)
                    {
                        continue;
                    }

                    string id = item.Id ?? item.name;
                    string displayName = ResolveItemName(item) + "  [" + id + "]";
                    NumericEntry<ItemData> entry;
                    if (!oldEntries.TryGetValue(id, out entry))
                    {
                        entry = NewEntry(id, displayName, item, item.CurrentCount);
                    }
                    else
                    {
                        RebindEntry(entry, item, item.CurrentCount, 0, 100);
                        entry.DisplayName = displayName;
                    }

                    refreshed.Add(entry);
                }
            }

            refreshed.Sort(delegate(NumericEntry<ItemData> left, NumericEntry<ItemData> right)
            {
                return string.Compare(
                    left.DisplayName,
                    right.DisplayName,
                    StringComparison.CurrentCulture);
            });
            ReplaceEntries(destination, refreshed);
        }

        private static NumericEntry<T> NewEntry<T>(
            string id,
            string displayName,
            T target,
            int currentValue)
            where T : UnityEngine.Object
        {
            return new NumericEntry<T>
            {
                Id = id,
                DisplayName = displayName,
                Target = target,
                InputText = currentValue.ToString(),
                LastObservedValue = currentValue,
                LockedValue = currentValue
            };
        }

        private static void RebindEntry<T>(
            NumericEntry<T> entry,
            T target,
            int currentValue,
            int minValue,
            int maxValue)
            where T : UnityEngine.Object
        {
            entry.Target = target;
            if (entry.IsLocked)
            {
                entry.LockedValue = Mathf.Clamp(entry.LockedValue, minValue, maxValue);
                entry.InputText = entry.LockedValue.ToString();
            }
            else
            {
                entry.InputText = currentValue.ToString();
            }

            entry.LastObservedValue = currentValue;
        }

        private static Dictionary<string, NumericEntry<T>> IndexEntries<T>(
            List<NumericEntry<T>> entries)
            where T : UnityEngine.Object
        {
            Dictionary<string, NumericEntry<T>> result =
                new Dictionary<string, NumericEntry<T>>(StringComparer.Ordinal);
            foreach (NumericEntry<T> entry in entries)
            {
                result[entry.Id] = entry;
            }

            return result;
        }

        private static void ReplaceEntries<T>(
            List<NumericEntry<T>> destination,
            List<NumericEntry<T>> source)
            where T : UnityEngine.Object
        {
            destination.Clear();
            destination.AddRange(source);
        }

        private static string ResolveItemName(ItemData item)
        {
            try
            {
                LocalizationManager localization = LocalizationManager.Instance;
                if (localization != null && localization.LocaleResolver != null)
                {
                    string value = localization.LocaleResolver.GetString(item.GetNameKey());
                    if (!string.IsNullOrEmpty(value))
                    {
                        return value;
                    }
                }
            }
            catch
            {
            }

            return string.IsNullOrEmpty(item.name) ? item.Id : item.name;
        }

        private void EnforceLockedValues()
        {
            for (int i = 0; i < playerStats.Count; i++)
            {
                NumericEntry<GameStat> entry = playerStats[i];
                if (entry.IsLocked &&
                    entry.Target != null &&
                    entry.Target.Value != entry.LockedValue)
                {
                    entry.Target.SetValue(entry.LockedValue);
                    entry.LastObservedValue = entry.LockedValue;
                }
            }

            for (int i = 0; i < relationships.Count; i++)
            {
                NumericEntry<RelationshipStat> entry = relationships[i];
                if (entry.IsLocked &&
                    entry.Target != null &&
                    entry.Target.Value != entry.LockedValue)
                {
                    entry.Target.SetValue(entry.LockedValue);
                    entry.LastObservedValue = entry.LockedValue;
                }
            }
        }

        private bool MatchesSearch<T>(NumericEntry<T> entry) where T : UnityEngine.Object
        {
            if (string.IsNullOrWhiteSpace(searchText))
            {
                return true;
            }

            return entry.Id.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0 ||
                entry.DisplayName.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void DrawEmptyMessage(int visibleCount, int totalCount)
        {
            if (visibleCount > 0)
            {
                return;
            }

            GUILayout.Label(
                totalCount == 0
                    ? "没有数据。请先载入存档并点击“刷新数据”。"
                    : "没有匹配搜索条件的项目。",
                GUI.skin.box,
                GUILayout.Height(38f));
        }

        private void ClampWindowToScreen()
        {
            windowRect.width = Mathf.Min(windowRect.width, Mathf.Max(420f, Screen.width - 20f));
            windowRect.height = Mathf.Min(windowRect.height, Mathf.Max(360f, Screen.height - 20f));
            windowRect.x = Mathf.Clamp(windowRect.x, 0f, Mathf.Max(0f, Screen.width - windowRect.width));
            windowRect.y = Mathf.Clamp(windowRect.y, 0f, Mathf.Max(0f, Screen.height - windowRect.height));
        }
    }
}
