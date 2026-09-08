using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.Mono;
using Mortal.Core;
using Mortal.Free;
using Mortal.Story;
using UnityEngine;
using UnityEngine.UI;

namespace LegendOfMortalQuickSaveLoad
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class QuickSaveLoadPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "LegendOfMortal.QuickSaveLoad";
        public const string PluginName = "Quick Save Load";
        public const string PluginVersion = "1.1.0";

        private static readonly FieldInfo StoryMenuField = typeof(StoryManager).GetField(
            "_menuPanelController", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo SaveButtonField = typeof(MenuPanel).GetField(
            "_saveButton", BindingFlags.Instance | BindingFlags.NonPublic);

        private const string QuickSlot = "quicksave";
        private const float ActionCooldownSeconds = 0.5f;

        private ConfigEntry<bool> pluginEnabled;
        private ConfigEntry<KeyCode> quickSaveKey;
        private ConfigEntry<KeyCode> quickLoadKey;
        private ConfigEntry<bool> allowSafeStoryMenus;

        private float nextAllowedActionTime;
        private string notificationText;
        private float notificationUntil;
        private bool notificationIsError;

        private void Awake()
        {
            pluginEnabled = Config.Bind(
                "General",
                "Enabled",
                true,
                "Enable the quick-save and quick-load hotkeys.");
            quickSaveKey = Config.Bind(
                "Hotkeys",
                "QuickSaveKey",
                KeyCode.F4,
                "Save the current game state to the dedicated quicksave slot.");
            quickLoadKey = Config.Bind(
                "Hotkeys",
                "QuickLoadKey",
                KeyCode.F5,
                "Load the dedicated quicksave slot.");
            allowSafeStoryMenus = Config.Bind(
                "Safety",
                "AllowSafeStoryMenus",
                true,
                "Allow quick-save in Story when the game itself permits saving. The legacy configuration key is preserved.");

            Logger.LogInfo(
                "Quick Save Load loaded. Save: " + quickSaveKey.Value +
                ", Load: " + quickLoadKey.Value + ".");
        }

        private void Update()
        {
            if (!pluginEnabled.Value || Time.unscaledTime < nextAllowedActionTime)
            {
                return;
            }

            bool savePressed = Input.GetKeyDown(quickSaveKey.Value);
            bool loadPressed = Input.GetKeyDown(quickLoadKey.Value);
            if (!savePressed && !loadPressed)
            {
                return;
            }

            nextAllowedActionTime = Time.unscaledTime + ActionCooldownSeconds;

            if (quickSaveKey.Value == quickLoadKey.Value)
            {
                Notify("快速存档与读档不能使用同一个按键", true);
                Logger.LogWarning("QuickSaveKey and QuickLoadKey are the same; no action was performed.");
                return;
            }

            if (savePressed)
            {
                TryQuickSave();
            }
            else if (loadPressed)
            {
                TryQuickLoad();
            }
        }

        private void TryQuickSave()
        {
            SceneController sceneController;
            string reason;
            if (!CanQuickSave(out sceneController, out reason))
            {
                Notify(reason, true);
                Logger.LogWarning("Quick-save blocked: " + reason);
                return;
            }

            try
            {
                SaveSystem saveSystem = SaveSystem.Instance;
                if (saveSystem == null)
                {
                    Notify("存档系统尚未初始化", true);
                    return;
                }

                saveSystem.SaveGameData(QuickSlot);
                Notify("快速存档完成（" + sceneController.CurrentScene + "）", false);
                Logger.LogInfo("Quick-save completed in scene " + sceneController.CurrentScene + ".");
            }
            catch (Exception exception)
            {
                Notify("快速存档失败，请查看日志", true);
                Logger.LogError("Quick-save failed: " + exception);
            }
        }

        private void TryQuickLoad()
        {
            SceneController sceneController = SceneController.Instance;
            if (sceneController == null)
            {
                Notify("场景系统尚未初始化", true);
                return;
            }

            if (sceneController.IsPrepare || sceneController.IsLoading)
            {
                Notify("场景切换中，暂时不能快速读档", true);
                return;
            }

            try
            {
                SaveSystem saveSystem = SaveSystem.Instance;
                if (saveSystem == null)
                {
                    Notify("存档系统尚未初始化", true);
                    return;
                }

                GameSave quickSave = saveSystem.GetSaveData(QuickSlot);
                if (quickSave == null)
                {
                    Notify("尚未创建快速存档", true);
                    return;
                }

                saveSystem.SetSlot(QuickSlot);
                if (SoundManager.Instance != null)
                {
                    SoundManager.Instance.StopMusic();
                }

                saveSystem.LoadGameData();
                saveSystem.SaveUniverseData();

                MissionManagerData missionManager = MissionManagerData.Instance;
                if (missionManager != null)
                {
                    missionManager.UpdateCheckMissions();
                }

                Notify("正在读取快速存档……", false);
                Logger.LogInfo("Quick-load started.");
                sceneController.LoadCurrentScene();
            }
            catch (Exception exception)
            {
                Notify("快速读档失败，请查看日志", true);
                Logger.LogError("Quick-load failed: " + exception);
            }
        }

        private bool CanQuickSave(out SceneController sceneController, out string reason)
        {
            sceneController = SceneController.Instance;
            if (sceneController == null)
            {
                reason = "场景系统尚未初始化";
                return false;
            }

            if (sceneController.IsPrepare || sceneController.IsLoading)
            {
                reason = "场景切换中，暂时不能快速存档";
                return false;
            }

            string scene = sceneController.CurrentScene ?? string.Empty;
            switch (scene)
            {
                case "Title":
                    reason = "标题画面不能快速存档";
                    return false;
                case "Battle":
                    reason = "战役中不能快速存档";
                    return false;
                case "Combat":
                    reason = "对战中不能快速存档";
                    return false;
                case "GameOver":
                case "End":
                case "DemoEnd":
                    reason = "当前场景不能快速存档";
                    return false;
                case "Story":
                    if (!allowSafeStoryMenus.Value)
                    {
                        reason = "配置已关闭剧情快速存档";
                        return false;
                    }
                    return IsStorySaveAllowed(out reason);
                case "Free":
                    FreeManager free = FreeManager.Instance;
                    if (free == null || free.IsProcessing)
                    {
                        reason = "自由活动尚未就绪或正在处理行动，暂时不能存档";
                        return false;
                    }
                    break;
                default:
                    reason = "当前场景不支持快速存档";
                    return false;
            }

            reason = string.Empty;
            return true;
        }

        private bool IsStorySaveAllowed(out string reason)
        {
            reason = "游戏当前未允许剧情存档";
            try
            {
                StoryManager story = StoryManager.Instance;
                if (story == null || !story.EnableAction)
                {
                    return false;
                }

                // StoryManager.Start initially disables saving; Lua ToggleSaveButton updates
                // this flag directly, even while the pause menu is closed.
                if (StoryMenuField == null || SaveButtonField == null)
                {
                    reason = "无法读取游戏存档许可，接口可能已更新";
                    return false;
                }
                MenuPanel menu = StoryMenuField.GetValue(story) as MenuPanel;
                Button save = menu == null ? null : SaveButtonField.GetValue(menu) as Button;
                if (save == null || !save.interactable)
                {
                    return false;
                }
                reason = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                reason = "读取游戏存档许可失败，请查看日志";
                Logger.LogWarning("Save permission check failed: " + exception);
                return false;
            }
        }

        private void Notify(string text, bool isError)
        {
            notificationText = text;
            notificationIsError = isError;
            notificationUntil = Time.unscaledTime + 2.5f;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(notificationText) || Time.unscaledTime >= notificationUntil)
            {
                return;
            }

            int previousDepth = GUI.depth;
            GUI.depth = -1000;

            GUIStyle style = new GUIStyle(GUI.skin.box);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 20;
            style.normal.textColor = notificationIsError
                ? new Color(1f, 0.55f, 0.45f)
                : new Color(0.75f, 1f, 0.75f);

            float width = Mathf.Min(560f, Screen.width - 40f);
            Rect rect = new Rect((Screen.width - width) * 0.5f, 72f, width, 48f);
            GUI.Box(rect, notificationText, style);
            GUI.depth = previousDepth;
        }
    }
}
