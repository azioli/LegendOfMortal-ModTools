using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.Mono;
using HarmonyLib;
using Mortal.Combat;
using Mortal.Core;
using UnityEngine;

namespace LegendOfMortalCombatDifficulty
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class CombatDifficultyPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "LegendOfMortal.CombatDifficulty";
        public const string PluginName = "Combat Difficulty";
        public const string PluginVersion = "1.4.4";

        private static CombatDifficultyPlugin instance;

        private ConfigEntry<KeyCode> toggleKey;
        private ConfigEntry<bool> difficultyEnabled;
        private ConfigEntry<int> enhancementStrength;
        private ConfigEntry<int> healthMultiplierPercent;
        private ConfigEntry<int> staminaMultiplierPercent;
        private ConfigEntry<bool> smartEnemyActions;
        private ConfigEntry<int> smartActionChance;
        private ConfigEntry<bool> reduceIntentDisplay;
        private ConfigEntry<int> intentDisplayPercent;

        private Harmony harmony;
        private Rect windowRect = new Rect(40f, 120f, 470f, 500f);
        private bool windowOpen;
        private string healthMultiplierInput;
        private string staminaMultiplierInput;
        private bool enemyDataTemporarilyScaled;
        private bool enemyRuntimeScaled;
        private CombatStat activeEnemyData;
        private EnemyStatSnapshot enemyOriginalStats;
        private CombatActionType lastPlayerAction;
        private string lastSummary = "尚未处理对战。设置中的数值强化从下一场普通对战生效。";

        internal static CombatDifficultyPlugin Instance
        {
            get { return instance; }
        }

        internal bool DifficultyEnabled
        {
            get { return difficultyEnabled != null && difficultyEnabled.Value; }
        }

        internal bool SmartEnemyActionsEnabled
        {
            get { return DifficultyEnabled && smartEnemyActions.Value; }
        }

        internal bool ReduceIntentDisplayEnabled
        {
            get { return DifficultyEnabled && reduceIntentDisplay.Value; }
        }

        private void Awake()
        {
            instance = this;
            toggleKey = Config.Bind(
                "General",
                "ToggleKey",
                KeyCode.F6,
                "Open or close the combat difficulty window.");
            difficultyEnabled = Config.Bind(
                "Difficulty",
                "Enabled",
                false,
                "Enable enhanced difficulty for normal Combat duels only.");
            enhancementStrength = Config.Bind(
                "Difficulty",
                "AdaptiveStrengthPercent",
                100,
                new ConfigDescription(
                    "Strength applied to every enemy. 100 is the recommended baseline.",
                    new AcceptableValueRange<int>(0, 500)));
            healthMultiplierPercent = Config.Bind(
                "Difficulty",
                "HealthMultiplierPercent",
                100,
                new ConfigDescription(
                    "Independent multiplier for enemy health. 100 keeps the original value.",
                    new AcceptableValueRange<int>(100, 1000)));
            healthMultiplierInput = healthMultiplierPercent.Value.ToString();
            staminaMultiplierPercent = Config.Bind(
                "Difficulty",
                "StaminaMultiplierPercent",
                100,
                new ConfigDescription(
                    "Independent multiplier for enemy combat stamina (Qi). 100 keeps the original value.",
                    new AcceptableValueRange<int>(50, 300)));
            staminaMultiplierInput = staminaMultiplierPercent.Value.ToString();
            smartEnemyActions = Config.Bind(
                "Difficulty",
                "SmartEnemyActions",
                true,
                "Use resource-, health-, and previous-action-aware enemy weights.");
            smartActionChance = Config.Bind(
                "Difficulty",
                "SmartActionChancePercent",
                70,
                new ConfigDescription(
                    "Chance that a non-scripted enemy uses adjusted action weights.",
                    new AcceptableValueRange<int>(0, 100)));
            reduceIntentDisplay = Config.Bind(
                "Difficulty",
                "ReduceIntentDisplay",
                false,
                "Reduce the chance that the enemy's next action category is revealed.");
            intentDisplayPercent = Config.Bind(
                "Difficulty",
                "IntentDisplayPercent",
                50,
                new ConfigDescription(
                    "Percentage of the original enemy-intent display chance.",
                    new AcceptableValueRange<int>(0, 100)));

            harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(CombatDifficultyPlugin).Assembly);
            Logger.LogInfo("Combat Difficulty loaded. Press " + toggleKey.Value + " to open settings.");
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey.Value))
            {
                windowOpen = !windowOpen;
                if (windowOpen)
                {
                    healthMultiplierInput = healthMultiplierPercent.Value.ToString();
                    staminaMultiplierInput = staminaMultiplierPercent.Value.ToString();
                }
            }
        }

        private void OnGUI()
        {
            if (!windowOpen)
            {
                return;
            }

            windowRect = GUI.Window(
                GetInstanceID(),
                windowRect,
                DrawWindow,
                "普通对战难度（勇者式）");
        }

        private void DrawWindow(int windowId)
        {
            GUILayout.BeginVertical();

            bool enabled = GUILayout.Toggle(difficultyEnabled.Value, "启用增强对战难度");
            SetConfigValue(difficultyEnabled, enabled);

            GUILayout.Space(6f);
            GUILayout.Label("全体强化强度：" + enhancementStrength.Value + "%");
            int newStrength = Mathf.RoundToInt(
                GUILayout.HorizontalSlider(enhancementStrength.Value, 0f, 500f));
            SetConfigValue(enhancementStrength, newStrength);
            float previewOffense;
            float previewUtility;
            GetEnhancementScales(
                enhancementStrength.Value,
                out previewOffense,
                out previewUtility);
            GUILayout.Label(
                string.Format(
                    "所有敌人：攻击 ×{0:0.00}，体力/轻功 ×{1:0.00}",
                    previewOffense,
                    previewUtility),
                GUI.skin.box);

            GUILayout.BeginHorizontal();
            GUILayout.Label("生命倍率：", GUILayout.Width(115f));
            GUI.SetNextControlName("HealthMultiplierInput");
            healthMultiplierInput = GUILayout.TextField(
                healthMultiplierInput ?? healthMultiplierPercent.Value.ToString(),
                4,
                GUILayout.Width(80f));
            GUILayout.Label("%", GUILayout.Width(20f));
            bool applyHealthMultiplier = GUILayout.Button("应用", GUILayout.Width(60f));
            GUILayout.EndHorizontal();
            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.KeyDown &&
                (currentEvent.keyCode == KeyCode.Return ||
                    currentEvent.keyCode == KeyCode.KeypadEnter) &&
                GUI.GetNameOfFocusedControl() == "HealthMultiplierInput")
            {
                applyHealthMultiplier = true;
                currentEvent.Use();
            }
            if (applyHealthMultiplier)
            {
                ApplyHealthMultiplierInput();
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("气力倍率：", GUILayout.Width(115f));
            GUI.SetNextControlName("StaminaMultiplierInput");
            staminaMultiplierInput = GUILayout.TextField(
                staminaMultiplierInput ?? staminaMultiplierPercent.Value.ToString(),
                3,
                GUILayout.Width(80f));
            GUILayout.Label("%", GUILayout.Width(20f));
            bool applyStaminaMultiplier = GUILayout.Button("应用", GUILayout.Width(60f));
            GUILayout.EndHorizontal();
            currentEvent = Event.current;
            if (currentEvent.type == EventType.KeyDown &&
                (currentEvent.keyCode == KeyCode.Return ||
                    currentEvent.keyCode == KeyCode.KeypadEnter) &&
                GUI.GetNameOfFocusedControl() == "StaminaMultiplierInput")
            {
                applyStaminaMultiplier = true;
                currentEvent.Use();
            }
            if (applyStaminaMultiplier)
            {
                ApplyStaminaMultiplierInput();
            }

            GUILayout.Space(6f);
            bool smart = GUILayout.Toggle(smartEnemyActions.Value, "智能出招");
            SetConfigValue(smartEnemyActions, smart);

            GUILayout.BeginHorizontal();
            GUILayout.Label("智能出招概率：", GUILayout.Width(115f));
            int newSmartChance = Mathf.RoundToInt(
                GUILayout.HorizontalSlider(smartActionChance.Value, 0f, 100f));
            GUILayout.Label(newSmartChance + "%", GUILayout.Width(42f));
            GUILayout.EndHorizontal();
            SetConfigValue(smartActionChance, newSmartChance);

            bool reduceIntent = GUILayout.Toggle(reduceIntentDisplay.Value, "减少敌方意图提示");
            SetConfigValue(reduceIntentDisplay, reduceIntent);

            GUILayout.BeginHorizontal();
            GUILayout.Label("保留提示概率：", GUILayout.Width(115f));
            int newIntentPercent = Mathf.RoundToInt(
                GUILayout.HorizontalSlider(intentDisplayPercent.Value, 0f, 100f));
            GUILayout.Label(newIntentPercent + "%", GUILayout.Width(42f));
            GUILayout.EndHorizontal();
            SetConfigValue(intentDisplayPercent, newIntentPercent);

            GUILayout.Space(8f);
            GUILayout.Label(lastSummary, GUI.skin.box, GUILayout.MinHeight(62f));
            GUILayout.Label(
                "说明：数值强化与简单模式保护从下一场普通对战生效；智能出招和意图提示设置可立即开关。不会影响 Battle 大规模战役。",
                GUI.skin.box,
                GUILayout.MinHeight(58f));

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("关闭", GUILayout.Width(90f)))
            {
                windowOpen = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0f, 0f, windowRect.width, 24f));
        }

        private void SetConfigValue<T>(ConfigEntry<T> entry, T value)
        {
            if (EqualityComparer<T>.Default.Equals(entry.Value, value))
            {
                return;
            }

            entry.Value = value;
            Config.Save();
        }

        private void ApplyHealthMultiplierInput()
        {
            int parsedValue;
            if (!int.TryParse(healthMultiplierInput, out parsedValue))
            {
                healthMultiplierInput = healthMultiplierPercent.Value.ToString();
                return;
            }

            int clampedValue = Mathf.Clamp(parsedValue, 100, 1000);
            SetConfigValue(healthMultiplierPercent, clampedValue);
            healthMultiplierInput = clampedValue.ToString();
        }

        private void ApplyStaminaMultiplierInput()
        {
            int parsedValue;
            if (!int.TryParse(staminaMultiplierInput, out parsedValue))
            {
                staminaMultiplierInput = staminaMultiplierPercent.Value.ToString();
                return;
            }

            int clampedValue = Mathf.Clamp(parsedValue, 50, 300);
            SetConfigValue(staminaMultiplierPercent, clampedValue);
            staminaMultiplierInput = clampedValue.ToString();
        }

        private void OnDestroy()
        {
            if (harmony != null)
            {
                harmony.UnpatchSelf();
            }

            ReleaseEnemyState();
            if (ReferenceEquals(instance, this))
            {
                instance = null;
            }
        }

        internal void PrepareEnemyStat(
            CombatActionController actionController,
            ref CombatStat stat)
        {
            if (!DifficultyEnabled || stat == null)
            {
                return;
            }

            CombatManager manager = CombatManager.Instance;
            if (manager == null || manager.EnemyAction != actionController)
            {
                return;
            }

            ReleaseEnemyState();
            activeEnemyData = stat;
            enemyOriginalStats = new EnemyStatSnapshot(stat);
            enemyRuntimeScaled = false;
            lastPlayerAction = (CombatActionType)0;

            float healthScale = GetHealthScale();
            float staminaScale = GetStaminaScale();
            if (enhancementStrength.Value <= 0 &&
                Mathf.Approximately(healthScale, 1f) &&
                Mathf.Approximately(staminaScale, 1f))
            {
                return;
            }

            float offenseScale;
            float utilityScale;
            GetEnhancementScales(
                enhancementStrength.Value,
                out offenseScale,
                out utilityScale);
            ScaleEnemyData(
                stat,
                healthScale,
                offenseScale,
                utilityScale,
                staminaScale);
            enemyDataTemporarilyScaled = true;
        }

        internal void FinishEnemyStatSetup(CombatActionController actionController)
        {
            if (!enemyDataTemporarilyScaled || activeEnemyData == null)
            {
                return;
            }

            CombatManager manager = CombatManager.Instance;
            if (manager == null || manager.EnemyAction != actionController)
            {
                return;
            }

            // Restore the source object before the character status UI reads it.
            // Runtime CombatStatItems have already captured the enhanced values.
            enemyOriginalStats.RestoreBaseValues(activeEnemyData);
            enemyDataTemporarilyScaled = false;
        }

        internal void ApplyAdaptiveDifficulty(CombatManager manager)
        {
            if (!DifficultyEnabled || activeEnemyData == null || enemyRuntimeScaled || manager == null)
            {
                return;
            }

            CombatActionController player = manager.PlayerAction;
            CombatActionController enemy = manager.EnemyAction;
            if (player == null || enemy == null || player.Stat == null || enemy.Stat == null)
            {
                lastSummary = "未能读取本场双方属性；本场保持原版数值。";
                return;
            }

            CombatStat playerData = player.Stat.Data;
            CombatStat enemyData = enemy.Stat.Data;
            if (playerData == null || enemyData == null || enemyData != activeEnemyData)
            {
                lastSummary = "敌方属性初始化状态不匹配；为避免冲突，本场未强化。";
                return;
            }

            int playerPower = GetRawPower(playerData);
            int enemyBasePower = enemyOriginalStats.BasePower;
            float offenseScale;
            float utilityScale;
            GetEnhancementScales(
                enhancementStrength.Value,
                out offenseScale,
                out utilityScale);
            float healthScale = GetHealthScale();
            float staminaScale = GetStaminaScale();

            if (enhancementStrength.Value > 0 ||
                !Mathf.Approximately(healthScale, 1f) ||
                !Mathf.Approximately(staminaScale, 1f))
            {
                enemyData.CurrentHealth = ScalePositive(
                    enemyOriginalStats.DefaultHealth,
                    healthScale);
                enemyData.CurrentStamina = ScaleNonNegative(
                    enemyOriginalStats.DefaultStamina,
                    staminaScale);
            }

            enemyRuntimeScaled = true;
            int enemyFinalPower = GetRawPower(enemy.Stat);
            string sceneKey = PlayerStatManagerData.Instance != null
                ? PlayerStatManagerData.Instance.CurrentSceneKey
                : "unknown";
            lastSummary = string.Format(
                "本场 {0}：玩家战力 {1}，敌方 {2} → {3}\n生命 ×{4:0.00}，攻击 ×{5:0.00}，体力/轻功 ×{6:0.00}，气力 ×{7:0.00}",
                sceneKey,
                playerPower,
                enemyBasePower,
                enemyFinalPower,
                healthScale,
                offenseScale,
                utilityScale,
                staminaScale);
            Logger.LogInfo(lastSummary.Replace("\n", " | "));
        }

        private static int GetRawPower(CombatStat stat)
        {
            long total = (long)stat.Strength +
                stat.Stamina +
                stat.Dexterity +
                stat.Fist +
                stat.MartialWeapon +
                stat.Sword;
            if (total <= 0L)
            {
                return 0;
            }

            return total >= int.MaxValue ? int.MaxValue : (int)total;
        }

        private static int GetRawPower(CombatStatController stat)
        {
            if (stat == null ||
                stat.Strength == null ||
                stat.Stamina == null ||
                stat.Dexterity == null ||
                stat.Fist == null ||
                stat.MartialWeapon == null ||
                stat.Sword == null)
            {
                return 0;
            }

            long total = (long)stat.Strength.FinalValue +
                stat.Stamina.FinalValue +
                stat.Dexterity.FinalValue +
                stat.Fist.FinalValue +
                stat.MartialWeapon.FinalValue +
                stat.Sword.FinalValue;
            if (total <= 0L)
            {
                return 0;
            }

            return total >= int.MaxValue ? int.MaxValue : (int)total;
        }

        private static void ScaleEnemyData(
            CombatStat stat,
            float healthScale,
            float offenseScale,
            float utilityScale,
            float staminaScale)
        {
            stat.MaxHealth = ScalePositive(stat.MaxHealth, healthScale);
            stat.DefaultHealth = ScalePositive(stat.DefaultHealth, healthScale);

            stat.Strength = ScaleNonNegative(stat.Strength, offenseScale);
            stat.Sword = ScaleNonNegative(stat.Sword, offenseScale);
            stat.Fist = ScaleNonNegative(stat.Fist, offenseScale);
            stat.MartialWeapon = ScaleNonNegative(stat.MartialWeapon, offenseScale);
            stat.Internal = ScaleNonNegative(stat.Internal, offenseScale);

            stat.Stamina = ScaleNonNegative(stat.Stamina, utilityScale);
            stat.Dexterity = ScaleNonNegative(stat.Dexterity, utilityScale);
            stat.MaxStamina = ScalePositive(stat.MaxStamina, staminaScale);
            stat.DefaultStamina = ScaleNonNegative(stat.DefaultStamina, staminaScale);
        }

        private float GetStaminaScale()
        {
            return Mathf.Clamp(staminaMultiplierPercent.Value, 50, 300) / 100f;
        }

        private float GetHealthScale()
        {
            return Mathf.Clamp(healthMultiplierPercent.Value, 100, 1000) / 100f;
        }

        private static void GetEnhancementScales(
            int strengthPercent,
            out float offenseScale,
            out float utilityScale)
        {
            float intensity = Mathf.Clamp(strengthPercent, 0, 500) / 100f;
            offenseScale = 1f + 0.50f * intensity;
            utilityScale = 1f + 0.30f * intensity;
        }

        private static int ScalePositive(int value, float multiplier)
        {
            if (value <= 0)
            {
                return value;
            }

            return Mathf.Max(1, Mathf.RoundToInt(value * multiplier));
        }

        private static int ScaleNonNegative(int value, float multiplier)
        {
            if (value <= 0)
            {
                return value;
            }

            return Mathf.Max(0, Mathf.RoundToInt(value * multiplier));
        }

        internal CombatActionResult ImproveEnemyAction(
            CombatManager manager,
            CombatActionResult original)
        {
            if (!SmartEnemyActionsEnabled || manager == null || original == null)
            {
                return original;
            }

            CombatActionController enemy = manager.EnemyAction;
            CombatActionController player = manager.PlayerAction;
            if (enemy == null || player == null || enemy.Stat == null || player.Stat == null)
            {
                return original;
            }

            // CrazyMode represents scripted/forced actions and must retain the original choice.
            int smartChance = smartActionChance.Value;
            if (enemy.IsAutoAction() ||
                smartChance <= 0 ||
                (smartChance < 100 && UnityEngine.Random.value >= smartChance / 100f))
            {
                return original;
            }

            CombatStat data = enemy.Stat.Data;
            if (data == null)
            {
                return original;
            }

            float talkWeight = Mathf.Max(0f, data.TalkRate) * 0.90f;
            float attackWeight = Mathf.Max(0f, data.AttackRate) * 1.15f;
            float weaponWeight = Mathf.Max(0f, data.WeaponkRate) * 1.25f;
            float blockWeight = Mathf.Max(0f, data.BlockRate) * 0.90f;
            float ultimateWeight = Mathf.Max(0f, data.UltimateRate) * 1.35f;

            float enemyStamina = SafeRatio(
                enemy.Stat.CurrentStamina,
                enemy.Stat.MaxStamina.FinalValue);
            float enemyHealth = enemy.Stat.CurrentHealthPct;
            float playerHealth = player.Stat.CurrentHealthPct;

            if (enemyStamina < 0.35f)
            {
                blockWeight *= 1.80f;
                talkWeight *= 1.20f;
                weaponWeight *= 0.55f;
                ultimateWeight *= 0.35f;
            }
            else if (enemyStamina > 0.75f)
            {
                weaponWeight *= 1.20f;
                ultimateWeight *= 1.45f;
            }

            if (playerHealth < 0.35f)
            {
                attackWeight *= 1.35f;
                weaponWeight *= 1.55f;
                ultimateWeight *= 1.80f;
                talkWeight *= 0.70f;
                blockWeight *= 0.70f;
            }

            if (enemyHealth < 0.35f)
            {
                blockWeight *= 1.35f;
                ultimateWeight *= 1.30f;
            }

            int previousAction = (int)lastPlayerAction;
            if (previousAction == 1)
            {
                // A physical attack makes the opponent's talk action fail.
                attackWeight *= 1.50f;
            }
            else if (previousAction == 2 || previousAction == 3)
            {
                // Ultimate actions beat regular attack and weapon actions.
                ultimateWeight *= 1.70f;
                blockWeight *= 1.20f;
            }
            else if (previousAction == 4)
            {
                talkWeight *= 1.35f;
            }

            List<WeightedAction> choices = new List<WeightedAction>(5);
            AddChoice(choices, enemy.CanUseTalkAction(), (CombatActionType)1, talkWeight);
            AddChoice(choices, enemy.CanUseAttackAction(), (CombatActionType)2, attackWeight);
            AddChoice(choices, enemy.CanUseWeaponAction(), (CombatActionType)3, weaponWeight);
            AddChoice(choices, enemy.CanUseBlockAction(), (CombatActionType)4, blockWeight);
            if (enemy.CanUseUltimateAction())
            {
                AddChoice(choices, true, enemy.GetCurrentUltimateLevel(), ultimateWeight);
            }

            CombatActionType selected;
            if (!TrySelectWeightedAction(choices, out selected))
            {
                return original;
            }

            return new CombatActionResult
            {
                Action = selected,
                ResultType = (CombatActionResultType)0
            };
        }

        internal void RecordPlayerAction(CombatActionType action)
        {
            if ((int)action != 0)
            {
                lastPlayerAction = action;
            }
        }

        internal float AdjustIntentDisplayChance(CombatManager manager, float original)
        {
            if (!DifficultyEnabled)
            {
                return original;
            }

            float normalizedChance = original;
            if (manager != null &&
                manager.PlayerAction != null &&
                manager.EnemyAction != null &&
                manager.PlayerAction.Stat != null &&
                manager.EnemyAction.Stat != null &&
                manager.PlayerAction.Stat.Data != null &&
                manager.EnemyAction.Stat.Data != null)
            {
                // The original total-rate helper adds 300 points while the simple-mode
                // flag is active. Recompute from the same six attributes so enhanced
                // difficulty does not retain that additional intent hint.
                float playerRate = Mathf.Clamp(
                    GetRawPower(manager.PlayerAction.Stat),
                    0,
                    600) / 600f;
                float enemyRate = Mathf.Clamp(
                    GetRawPower(manager.EnemyAction.Stat),
                    0,
                    600) / 600f;
                normalizedChance = Mathf.Max(
                    0f,
                    Mathf.Max(playerRate * 0.33f, 0f) +
                        (playerRate - enemyRate) * 0.5f);
            }

            if (!ReduceIntentDisplayEnabled)
            {
                return normalizedChance;
            }

            return Mathf.Clamp01(normalizedChance * intentDisplayPercent.Value / 100f);
        }

        internal void ReleaseEnemyState()
        {
            if (enemyDataTemporarilyScaled && activeEnemyData != null)
            {
                enemyOriginalStats.RestoreBaseValues(activeEnemyData);
            }

            activeEnemyData = null;
            enemyOriginalStats = default(EnemyStatSnapshot);
            enemyDataTemporarilyScaled = false;
            enemyRuntimeScaled = false;
            lastPlayerAction = (CombatActionType)0;
        }

        internal bool NeedsEnemyHealthClampOverride(CombatStatController stat)
        {
            return enemyRuntimeScaled &&
                activeEnemyData != null &&
                stat != null &&
                stat.Data == activeEnemyData &&
                stat.MaxHealthValue > activeEnemyData.MaxHealth;
        }

        internal IEnumerator WrapEnemyHealthModification(
            CombatStatController stat,
            IEnumerator original)
        {
            while (original != null)
            {
                bool moved;
                object current = null;
                CombatStat protectedData = activeEnemyData;
                int originalMaxHealth = protectedData != null
                    ? protectedData.MaxHealth
                    : 0;
                try
                {
                    if (protectedData != null)
                    {
                        protectedData.MaxHealth = stat.MaxHealthValue;
                    }

                    moved = original.MoveNext();
                    if (moved)
                    {
                        current = original.Current;
                    }
                }
                finally
                {
                    if (protectedData != null)
                    {
                        protectedData.MaxHealth = originalMaxHealth;
                    }
                }

                if (!moved)
                {
                    yield break;
                }

                yield return current;
            }
        }

        private static float SafeRatio(int value, int maximum)
        {
            if (maximum <= 0)
            {
                return 0f;
            }

            return Mathf.Clamp01((float)value / maximum);
        }

        private static void AddChoice(
            List<WeightedAction> choices,
            bool available,
            CombatActionType action,
            float weight)
        {
            if (available && weight > 0f)
            {
                choices.Add(new WeightedAction(action, weight));
            }
        }

        private static bool TrySelectWeightedAction(
            List<WeightedAction> choices,
            out CombatActionType selected)
        {
            selected = (CombatActionType)0;
            float total = 0f;
            for (int i = 0; i < choices.Count; i++)
            {
                total += choices[i].Weight;
            }

            if (total <= 0f)
            {
                return false;
            }

            float roll = UnityEngine.Random.Range(0f, total);
            for (int i = 0; i < choices.Count; i++)
            {
                roll -= choices[i].Weight;
                if (roll <= 0f)
                {
                    selected = choices[i].Action;
                    return true;
                }
            }

            selected = choices[choices.Count - 1].Action;
            return true;
        }

        private sealed class WeightedAction
        {
            public readonly CombatActionType Action;
            public readonly float Weight;

            public WeightedAction(CombatActionType action, float weight)
            {
                Action = action;
                Weight = weight;
            }
        }

        private struct EnemyStatSnapshot
        {
            public readonly int MaxHealth;
            public readonly int DefaultHealth;
            public readonly int Strength;
            public readonly int Talking;
            public readonly int Sword;
            public readonly int Fist;
            public readonly int MartialWeapon;
            public readonly int Internal;
            public readonly int Stamina;
            public readonly int Dexterity;
            public readonly int MaxStamina;
            public readonly int DefaultStamina;
            public readonly int BasePower;

            public EnemyStatSnapshot(CombatStat stat)
            {
                MaxHealth = stat.MaxHealth;
                DefaultHealth = stat.DefaultHealth;
                Strength = stat.Strength;
                Talking = stat.Talking;
                Sword = stat.Sword;
                Fist = stat.Fist;
                MartialWeapon = stat.MartialWeapon;
                Internal = stat.Internal;
                Stamina = stat.Stamina;
                Dexterity = stat.Dexterity;
                MaxStamina = stat.MaxStamina;
                DefaultStamina = stat.DefaultStamina;
                BasePower = GetRawPower(stat);
            }

            public void RestoreBaseValues(CombatStat stat)
            {
                stat.MaxHealth = MaxHealth;
                stat.DefaultHealth = DefaultHealth;
                stat.Strength = Strength;
                stat.Talking = Talking;
                stat.Sword = Sword;
                stat.Fist = Fist;
                stat.MartialWeapon = MartialWeapon;
                stat.Internal = Internal;
                stat.Stamina = Stamina;
                stat.Dexterity = Dexterity;
                stat.MaxStamina = MaxStamina;
                stat.DefaultStamina = DefaultStamina;
            }

        }

        private static IEnumerator EmptyEnumerator()
        {
            yield break;
        }

        [HarmonyPatch(typeof(CombatActionController), "SetStat")]
        private static class EnemyStatScalingPatch
        {
            private static void Prefix(
                CombatActionController __instance,
                ref CombatStat __0)
            {
                if (instance != null)
                {
                    instance.PrepareEnemyStat(__instance, ref __0);
                }
            }

            private static void Postfix(CombatActionController __instance)
            {
                if (instance != null)
                {
                    instance.FinishEnemyStatSetup(__instance);
                }
            }

        }

        [HarmonyPatch(typeof(CombatStatController), "ModifyHealth", typeof(int))]
        private static class EnemyHealthClampPatch
        {
            private static void Postfix(
                CombatStatController __instance,
                ref IEnumerator __result)
            {
                if (instance != null && instance.NeedsEnemyHealthClampOverride(__instance))
                {
                    __result = instance.WrapEnemyHealthModification(__instance, __result);
                }
            }
        }

        [HarmonyPatch(typeof(CombatManager), "SetPlayerStat")]
        private static class AdaptiveDifficultyPatch
        {
            private static void Postfix(CombatManager __instance)
            {
                if (instance != null)
                {
                    instance.ApplyAdaptiveDifficulty(__instance);
                }
            }
        }

        [HarmonyPatch(typeof(CombatActionController), "AddStateEffect", typeof(string), typeof(int))]
        private static class SimpleModeProtectionPatch
        {
            private static bool Prefix(string __0, ref IEnumerator __result)
            {
                if (instance == null || !instance.DifficultyEnabled || __0 != "T001")
                {
                    return true;
                }

                __result = EmptyEnumerator();
                instance.Logger.LogInfo(
                    "Suppressed T001 simple-mode combat assistance for enhanced difficulty.");
                return false;
            }
        }

        private static MethodBase ResolveCombatMethod(string currentName, string legacyName)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo method = typeof(CombatManager).GetMethod(
                currentName, flags, null, Type.EmptyTypes, null)
                ?? typeof(CombatManager).GetMethod(
                    legacyName, flags, null, Type.EmptyTypes, null);
            if (method == null)
            {
                throw new MissingMethodException(typeof(CombatManager).FullName,
                    currentName + " / " + legacyName);
            }

            return method;
        }

        [HarmonyPatch]
        private static class SmartEnemyActionPatch
        {
            private static MethodBase TargetMethod()
            {
                return ResolveCombatMethod("GetEnemyAction", "GetEmemyAction");
            }

            private static void Postfix(
                CombatManager __instance,
                ref CombatActionResult __result)
            {
                if (instance != null)
                {
                    __result = instance.ImproveEnemyAction(__instance, __result);
                }
            }
        }

        [HarmonyPatch(typeof(CombatManager), "Action")]
        private static class PlayerActionHistoryPatch
        {
            private static void Prefix(CombatActionType __0)
            {
                if (instance != null && instance.DifficultyEnabled)
                {
                    instance.RecordPlayerAction(__0);
                }
            }
        }

        [HarmonyPatch]
        private static class IntentDisplayPatch
        {
            private static MethodBase TargetMethod()
            {
                return ResolveCombatMethod("GetEnemyIntention", "GetEnemyIntension");
            }

            private static void Postfix(CombatManager __instance, ref float __result)
            {
                if (instance != null)
                {
                    __result = instance.AdjustIntentDisplayChance(__instance, __result);
                }
            }
        }

        [HarmonyPatch(typeof(CombatManager), "OnDisable")]
        private static class CombatCleanupPatch
        {
            private static void Postfix()
            {
                if (instance != null)
                {
                    instance.ReleaseEnemyState();
                }
            }
        }
    }
}
