using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.Mono;
using DiceMaster.Config;
using HarmonyLib;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;

namespace DiceMaster
{
	[BepInPlugin("DiceMaster", "DiceMaster", "1.3.2")]
	public class DicePlugin : BaseUnityPlugin
	{
		public static class Constants
		{
			public const string BundleRes = "Assets.mortaldice";

			public const string AssetName = "DiceInputField";
		}

		private sealed class ConditionOverlayEntry
		{
			public string Text;

			public float ExpiresAt;
		}

		private const int MaxVisibleConditionOverlays = 3;

		private const int MaxPendingConditionOverlays = 24;

		public GameObject DictInputPrefab;

		private static ManualLogSource _logger;

		private static Harmony _harmony;

		private List<(string Key, string Description)> optionEntries = new List<(string, string)>();

		private List<(string Key, string Description)> switchEntries = new List<(string, string)>();

		private List<(PositionEventData EventData, string Key, string Description)> eventEntries = new List<(PositionEventData, string, string)>();

		private List<(MissionCheckData MissionData, string Key, string Description)> missionEntries = new List<(MissionCheckData, string, string)>();

		private Vector2 logScrollPosition;

		private Rect logWindowRect = new Rect(20f, 20f, 750f, 750f);

		private bool showLogWindow = true;

		private float baseFontSize = 14f;

		private float scaleFactor = 1f;

		private GUIStyle headerStyle;

		private GUIStyle logEntryStyle;

		private GUIStyle descriptionStyle;

		private GUIStyle buttonStyle;

		private GUIStyle darkBackgroundStyle;

		private GUIStyle lightBackgroundStyle;

		private GUIStyle conditionOverlayBackgroundStyle;

		private GUIStyle conditionOverlayTextStyle;

		private readonly List<ConditionOverlayEntry> activeConditionOverlays =
			new List<ConditionOverlayEntry>();

		private readonly Queue<ConditionOverlayEntry> pendingConditionOverlays =
			new Queue<ConditionOverlayEntry>();

		private GUIStyle conditionOverlayQueueStyle;

		private bool isInitialized;

		private string currentTab = "OPTIONS";

		private string[] tabs = new string[4] { "OPTIONS", "SWITCH", "EVENTS", "MISSIONS" };

		private Vector2Int lastScreenSize;

		public static DicePlugin Instance { get; private set; }

		private void Awake()
		{
			Instance = this;
			_logger = Logger;
			ConfigManager.Init();
			try
			{
				if (ConfigManager.EnableDiceController.Value)
				{
					_harmony.PatchAll(typeof(DicePatch));
				}
				_harmony.PatchAll(typeof(DebugPatch));
				if (ConfigManager.EnableOptionInfo.Value)
				{
					_harmony.PatchAll(typeof(OptionInfoPatch));
				}
			}
			catch
			{
				LogError("Failed to patch");
			}
			if (AssetBundleHelper.LoadAsset<GameObject>("DiceInputField", "Assets.mortaldice", out var asset))
			{
				DictInputPrefab = asset;
			}
			else
			{
				LogError("Failed to load asset");
			}
			float num = Screen.width;
			float num2 = Screen.height;
			scaleFactor = Mathf.Min(num / 1920f, num2 / 1080f);
			logWindowRect = new Rect(20f * scaleFactor, 20f * scaleFactor, 750f * scaleFactor, 750f * scaleFactor);
		}

		private void SetGUI()
		{
			headerStyle = new GUIStyle(GUI.skin.label)
			{
				fontSize = (int)(baseFontSize * scaleFactor),
				fontStyle = FontStyle.Bold,
				alignment = TextAnchor.MiddleCenter,
				richText = true
			};
			logEntryStyle = new GUIStyle(GUI.skin.label)
			{
				fontSize = (int)(16f * scaleFactor),
				richText = true
			};
			descriptionStyle = new GUIStyle(GUI.skin.label)
			{
				fontSize = (int)(baseFontSize * scaleFactor),
				richText = true,
				wordWrap = true
			};
			buttonStyle = new GUIStyle(GUI.skin.button)
			{
				fontSize = (int)(baseFontSize * scaleFactor),
				fixedWidth = logWindowRect.width * 0.2f
			};
			darkBackgroundStyle = new GUIStyle(GUI.skin.box)
			{
				normal =
				{
					background = MakeTex(600, 400, new Color(0.1f, 0.1f, 0.1f, 1f))
				}
			};
			lightBackgroundStyle = new GUIStyle(GUI.skin.box)
			{
				normal =
				{
					background = MakeTex(600, 400, new Color(0.2f, 0.2f, 0.2f, 1f))
				}
			};
			conditionOverlayBackgroundStyle = new GUIStyle(GUI.skin.box)
			{
				padding = new RectOffset(16, 16, 12, 12)
			};
			conditionOverlayTextStyle = new GUIStyle(GUI.skin.label)
			{
				fontSize = Mathf.Max(17, (int)(20f * scaleFactor)),
				richText = true,
				wordWrap = true,
				alignment = TextAnchor.UpperLeft
			};
			conditionOverlayQueueStyle = new GUIStyle(GUI.skin.label)
			{
				fontSize = Mathf.Max(14, (int)(16f * scaleFactor)),
				alignment = TextAnchor.MiddleRight
			};
		}

		private void Update()
		{
			if (Screen.width != lastScreenSize.x || Screen.height != lastScreenSize.y)
			{
				lastScreenSize.x = Screen.width;
				lastScreenSize.y = Screen.height;
				OnScreenSizeChanged(lastScreenSize.x, lastScreenSize.y);
			}
			if (Input.GetKeyDown(ConfigManager.LogMenuToggleKey.Value))
			{
				showLogWindow = !showLogWindow;
			}
		}

		private void OnDestroy()
		{
			Harmony harmony = _harmony;
			if (harmony != null)
			{
				harmony.UnpatchSelf();
			}
		}

		private void OnGUI()
		{
			if (!isInitialized)
			{
				SetGUI();
				isInitialized = true;
			}
			if (GUI.skin != null)
			{
				GUI.skin.label.fontSize = (int)(baseFontSize * scaleFactor);
			}
			DrawConditionOverlay();
			if (showLogWindow)
			{
				logWindowRect = GUILayout.Window(1, logWindowRect, DrawLogWindow, "Dice Log Output");
			}
		}

		public void AddOptionEntry(string key, string description = "")
		{
			key = RichText.Golden(key);
			optionEntries.Add((key, description));
		}

		public void AddSwitchEntry(string key, string description)
		{
			key = RichText.Golden(key);
			switchEntries.Add((key, description));
		}

		public void AddEventEntry(PositionEventData eventData, string key, string description)
		{
			eventEntries.Add((eventData, key, description));
		}

		public void AddMissionEntry(MissionCheckData missionData, string key, string description)
		{
			missionEntries.Add((missionData, key, description));
		}

		public void ShowConditionOverlay(string message)
		{
			if (string.IsNullOrWhiteSpace(message))
			{
				return;
			}

			string text = message.Trim();
			float now = Time.realtimeSinceStartup;
			for (int index = 0; index < activeConditionOverlays.Count; index++)
			{
				ConditionOverlayEntry active = activeConditionOverlays[index];
				if (string.Equals(active.Text, text, StringComparison.Ordinal))
				{
					active.ExpiresAt = now + GetConditionOverlayDuration();
					return;
				}
			}

			foreach (ConditionOverlayEntry pending in pendingConditionOverlays)
			{
				if (string.Equals(pending.Text, text, StringComparison.Ordinal))
				{
					return;
				}
			}

			ConditionOverlayEntry entry = new ConditionOverlayEntry { Text = text };
			if (activeConditionOverlays.Count < MaxVisibleConditionOverlays)
			{
				ActivateConditionOverlay(entry, now);
				return;
			}

			if (pendingConditionOverlays.Count >= MaxPendingConditionOverlays)
			{
				pendingConditionOverlays.Dequeue();
			}
			pendingConditionOverlays.Enqueue(entry);
		}

		private void DrawConditionOverlay()
		{
			float now = Time.realtimeSinceStartup;
			UpdateConditionOverlayQueue(now);
			if (activeConditionOverlays.Count == 0)
			{
				return;
			}

			float width = Mathf.Min(780f * Mathf.Max(0.8f, scaleFactor), Screen.width - 40f);
			int previousDepth = GUI.depth;
			Color previousColor = GUI.color;
			GUI.depth = -900;

			float spacing = 8f;
			float availableHeight = Mathf.Max(120f, Screen.height - 120f);
			float maxCardHeight = Mathf.Max(
				60f,
				(availableHeight - spacing * (activeConditionOverlays.Count - 1)) /
				activeConditionOverlays.Count);
			float x = Screen.width - width - 24f;
			float y = 70f;

			for (int index = 0; index < activeConditionOverlays.Count; index++)
			{
				ConditionOverlayEntry entry = activeConditionOverlays[index];
				GUIContent content = new GUIContent(entry.Text);
				float textHeight = conditionOverlayTextStyle.CalcHeight(content, width - 32f);
				float height = Mathf.Min(textHeight + 24f, maxCardHeight);
				Rect background = new Rect(x, y, width, height);
				Rect textRect = new Rect(
					background.x + 16f,
					background.y + 12f,
					background.width - 32f,
					background.height - 24f);
				float remaining = entry.ExpiresAt - now;
				float alpha = remaining < 0.35f
					? Mathf.Clamp01(remaining / 0.35f)
					: 1f;
				GUI.color = new Color(1f, 1f, 1f, alpha);
				GUI.Label(background, GUIContent.none, conditionOverlayBackgroundStyle);
				GUI.Label(textRect, content, conditionOverlayTextStyle);
				y += height + spacing;
			}

			if (pendingConditionOverlays.Count > 0)
			{
				GUI.color = previousColor;
				GUI.Label(
					new Rect(x, Mathf.Min(y, Screen.height - 34f), width, 28f),
					"另有 " + pendingConditionOverlays.Count + " 组条件等待显示",
					conditionOverlayQueueStyle);
			}

			GUI.color = previousColor;
			GUI.depth = previousDepth;
		}

		private void UpdateConditionOverlayQueue(float now)
		{
			for (int index = activeConditionOverlays.Count - 1; index >= 0; index--)
			{
				if (activeConditionOverlays[index].ExpiresAt <= now)
				{
					activeConditionOverlays.RemoveAt(index);
				}
			}

			while (activeConditionOverlays.Count < MaxVisibleConditionOverlays &&
				pendingConditionOverlays.Count > 0)
			{
				ActivateConditionOverlay(pendingConditionOverlays.Dequeue(), now);
			}
		}

		private void ActivateConditionOverlay(ConditionOverlayEntry entry, float now)
		{
			entry.ExpiresAt = now + GetConditionOverlayDuration();
			activeConditionOverlays.Add(entry);
		}

		private static float GetConditionOverlayDuration()
		{
			return Mathf.Clamp(
				ConfigManager.ConditionOverlayDurationSeconds.Value,
				1f,
				15f);
		}

		private void DrawLogWindow(int windowID)
		{
			bool displayOnScreen = ConfigManager.DisplayConditionOnScreen.Value;
			bool newDisplayOnScreen = GUILayout.Toggle(
				displayOnScreen,
				"剧情屏幕显示分支条件（不阻塞操作）");
			if (newDisplayOnScreen != displayOnScreen)
			{
				ConfigManager.DisplayConditionOnScreen.Value = newDisplayOnScreen;
			}

			bool displayStoryCheckpointsOnScreen = ConfigManager.DisplayStoryCheckpointOnScreen.Value;
			bool newDisplayStoryCheckpointsOnScreen = GUILayout.Toggle(
				displayStoryCheckpointsOnScreen,
				"剧情屏幕显示剧情检查点（默认关闭）");
			if (newDisplayStoryCheckpointsOnScreen != displayStoryCheckpointsOnScreen)
			{
				ConfigManager.DisplayStoryCheckpointOnScreen.Value = newDisplayStoryCheckpointsOnScreen;
			}

			bool displayMissionsOnScreen = ConfigManager.DisplayMissionCheckOnScreen.Value;
			bool newDisplayMissionsOnScreen = GUILayout.Toggle(
				displayMissionsOnScreen,
				"剧情屏幕显示任务检查（默认关闭）");
			if (newDisplayMissionsOnScreen != displayMissionsOnScreen)
			{
				ConfigManager.DisplayMissionCheckOnScreen.Value = newDisplayMissionsOnScreen;
			}

			bool displayInHistory = ConfigManager.DisplayConditionInHistory.Value;
			bool newDisplayInHistory = GUILayout.Toggle(
				displayInHistory,
				"剧情回想记录分支与任务检查");
			if (newDisplayInHistory != displayInHistory)
			{
				ConfigManager.DisplayConditionInHistory.Value = newDisplayInHistory;
			}

			GUILayout.BeginHorizontal();
			string[] array = tabs;
			foreach (string text in array)
			{
				if (GUILayout.Toggle(currentTab == text, text))
				{
					currentTab = text;
				}
			}
			GUILayout.EndHorizontal();
			logScrollPosition = GUILayout.BeginScrollView(logScrollPosition);
			switch (currentTab)
			{
			case "MISSIONS":
				DrawMissionEntries(missionEntries);
				break;
			case "EVENTS":
				DrawEventEntries(eventEntries);
				break;
			case "SWITCH":
				DrawEntries(switchEntries);
				break;
			case "OPTIONS":
				DrawEntries(optionEntries);
				break;
			}
			GUILayout.EndScrollView();
			GUI.DragWindow();
		}

		private void DrawEntries(IEnumerable<(string Key, string Description)> entries)
		{
			bool flag = true;
			foreach (var entry in entries)
			{
				string item = entry.Key;
				string item2 = entry.Description;
				GUIStyle style = (flag ? darkBackgroundStyle : lightBackgroundStyle);
				flag = !flag;
				GUILayout.BeginVertical(style);
				GUILayout.Label(item, logEntryStyle);
				GUILayout.Label(item2, descriptionStyle);
				GUILayout.EndVertical();
			}
		}

		private void DrawEventEntries(IEnumerable<(PositionEventData EventData, string Key, string Description)> entries)
		{
			bool flag = true;
			foreach (var entry in entries)
			{
				PositionEventData item = entry.EventData;
				string item2 = entry.Key;
				string item3 = entry.Description;
				GUIStyle style = (flag ? darkBackgroundStyle : lightBackgroundStyle);
				flag = !flag;
				GUILayout.BeginVertical(style);
				GUILayout.Label(item2, logEntryStyle);
				GUILayout.Label(item3, descriptionStyle);
				if (GUILayout.Button("设置事件", buttonStyle))
				{
					OptionInfoPatch.TargetEvent = item;
				}
				GUILayout.EndVertical();
			}
		}

		private void DrawMissionEntries(IEnumerable<(MissionCheckData MissionData, string Key, string Description)> entries)
		{
			bool flag = true;
			foreach (var entry in entries)
			{
				MissionCheckData item = entry.MissionData;
				string item2 = entry.Key;
				string item3 = entry.Description;
				GUIStyle style = (flag ? darkBackgroundStyle : lightBackgroundStyle);
				flag = !flag;
				GUILayout.BeginVertical(style);
				GUILayout.Label(item2, logEntryStyle);
				GUILayout.Label(item3, descriptionStyle);
				if (GUILayout.Button("设置事件", buttonStyle))
				{
					OptionInfoPatch.TargetMission = item;
					MissionManagerData.Instance.ActiveSubMissions.Add(item2, item);
				}
				GUILayout.EndVertical();
			}
		}

		private Texture2D MakeTex(int width, int height, Color col)
		{
			Color[] array = new Color[width * height];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = col;
			}
			Texture2D texture2D = new Texture2D(width, height);
			texture2D.SetPixels(array);
			texture2D.Apply();
			return texture2D;
		}

		public void ClearLogEntries()
		{
			optionEntries.Clear();
			switchEntries.Clear();
			eventEntries.Clear();
			missionEntries.Clear();
		}

		public static void LogInfo(object o)
		{
			if (_logger != null)
			{
				_logger.LogInfo("[" + DateTime.Now.ToString(DateTimeFormatInfo.InvariantInfo) + "] " + o);
			}
		}

		public static void LogError(object o)
		{
			if (_logger != null)
			{
				_logger.LogError("[" + DateTime.Now.ToString(DateTimeFormatInfo.InvariantInfo) + "] " + o);
			}
		}

		static DicePlugin()
		{
			_harmony = new Harmony("DiceMaster");
		}

		private void OnScreenSizeChanged(float width, float height)
		{
			float num = Screen.width;
			float num2 = Screen.height;
			scaleFactor = Mathf.Min(num / 1920f, num2 / 1080f);
			logWindowRect = new Rect(20f * scaleFactor, 20f * scaleFactor, 750f * scaleFactor, 750f * scaleFactor);
		}
	}
}
