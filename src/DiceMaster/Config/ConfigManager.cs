using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Unity.Mono;
using UnityEngine;

namespace DiceMaster.Config
{
	public static class ConfigManager
	{
		internal static readonly Dictionary<string, IConfigElement> ConfigElements = new Dictionary<string, IConfigElement>();

		private const string SEC_NAME = "DiceMaster";

		public static ConfigElement<bool> EnableDiceController;

		public static ConfigElement<bool> EnableOptionInfo;

		public static ConfigElement<bool> DisplayConditionOnScreen;

		public static ConfigElement<bool> DisplayStoryCheckpointOnScreen;

		public static ConfigElement<bool> DisplayMissionCheckOnScreen;

		public static ConfigElement<float> ConditionOverlayDurationSeconds;

		public static ConfigElement<bool> DisplayConditionInHistory;

		public static ConfigElement<KeyCode> LogMenuToggleKey;

		public static ConfigElement<KeyCode> SpeedUpKey;

		private static ConfigFile Config => ((BaseUnityPlugin)DicePlugin.Instance).Config;

		public static void Init()
		{
			CreateConfigElements();
			LoadConfig();
		}

		internal static void RegisterConfigElement<T>(ConfigElement<T> configElement)
		{
			ConfigEntry<T> entry = Config.Bind<T>("DiceMaster", configElement.Name, configElement.Value, configElement.Description);
			entry.SettingChanged += delegate
			{
				configElement.Value = entry.Value;
			};
			ConfigElements.Add(configElement.Name, configElement);
		}

		public static T GetConfigValue<T>(ConfigElement<T> element)
		{
			ConfigEntry<T> val = default(ConfigEntry<T>);
			if (!Config.TryGetEntry<T>("DiceMaster", element.Name, out val))
			{
				throw new Exception("Could not get config entry '" + element.Name + "'");
			}
			return val.Value;
		}

		public static void SetConfigValue<T>(ConfigElement<T> element, T value)
		{
			ConfigEntry<T> val = default(ConfigEntry<T>);
			if (Config.TryGetEntry<T>("DiceMaster", element.Name, out val))
			{
				val.Value = value;
			}
			else
			{
				DicePlugin.LogInfo("Could not get config entry '" + element.Name + "'");
			}
		}

		public static void LoadConfig()
		{
			foreach (KeyValuePair<string, IConfigElement> configElement in ConfigElements)
			{
				ConfigDefinition val = new ConfigDefinition("DiceMaster", configElement.Key);
				if (Config.ContainsKey(val))
				{
					ConfigEntryBase val2 = Config[val];
					if (val2 != null)
					{
						configElement.Value.BoxedValue = val2.BoxedValue;
					}
				}
			}
		}

		public static void SaveConfig()
		{
			Config.Save();
		}

		private static void CreateConfigElements()
		{
			EnableDiceController = new ConfigElement<bool>("EnableDiceController", "Enable dice controller", defaultValue: true);
			EnableOptionInfo = new ConfigElement<bool>("EnableOptionInfo", "Enable option info", defaultValue: true);
			DisplayConditionOnScreen = new ConfigElement<bool>(
				"DisplayConditionOnScreen",
				"Display DiceMaster branch checks in a non-blocking story overlay",
				defaultValue: true);
			DisplayStoryCheckpointOnScreen = new ConfigElement<bool>(
				"DisplayStoryCheckpointOnScreen",
				"Display story checkpoints in the non-blocking story overlay",
				defaultValue: false);
			DisplayMissionCheckOnScreen = new ConfigElement<bool>(
				"DisplayMissionCheckOnScreen",
				"Display mission checks in the non-blocking story overlay",
				defaultValue: false);
			ConditionOverlayDurationSeconds = new ConfigElement<float>(
				"ConditionOverlayDurationSeconds",
				"Real-time seconds that the non-blocking condition overlay remains visible",
				4f);
			DisplayConditionInHistory = new ConfigElement<bool>(
				"DisplayConditionInHistory",
				"Write DiceMaster branch and mission checks to the story log without saving them",
				defaultValue: true);
			LogMenuToggleKey = new ConfigElement<KeyCode>("LogMenuToggleKey", "Log menu toggle key", KeyCode.Tab);
			SpeedUpKey = new ConfigElement<KeyCode>("SpeedUpKey", "Speed up key", KeyCode.LeftControl);
		}
	}
}
