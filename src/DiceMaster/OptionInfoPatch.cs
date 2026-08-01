using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using DiceMaster.Config;
using DiceMaster.LuaParse;
using Fungus;
using HarmonyLib;
using Mortal.Core;
using Mortal.Free;
using Mortal.Story;

namespace DiceMaster
{
	internal static class OptionInfoPatch
	{
		private static string _originalDialogKey = string.Empty;

		private static PositionController _positionCtrl = null;

		public static PositionEventData TargetEvent = null;

		public static MissionCheckData TargetMission = null;

		[HarmonyPrefix]
		[HarmonyPatch(typeof(LuaEnvironment), "LoadLuaFunction")]
		public static void LuaEnvironment_LoadLuaFunction_Prefix(string luaString, string friendlyName)
		{
			DicePlugin.Instance.ClearLogEntries();
			foreach (KeyValuePair<string, List<DiceMaster.LuaParse.Action>> item in LuaParser.Instance.ExtractOptionActionsFromLua(friendlyName, luaString))
			{
				DicePlugin.Instance.AddOptionEntry(item.Key, LuaParser.Description(item.Value));
			}
			foreach (string item2 in LuaParser.Instance.ExtractSwitchCheckFromLua(friendlyName, luaString))
			{
				string description = DataHelper.ParseSwitchCheckpoint(item2);
				DicePlugin.Instance.AddSwitchEntry(item2, description);
			}
			TargetEvent = null;
			foreach (string item3 in LuaParser.Instance.ExtractPositionWorkFromLua(friendlyName, luaString))
			{
				foreach (PositionEventData item4 in PositionEventCache.Instance.GetPositionEventsSortedByRate(item3))
				{
					string positionEventName = PositionEventCache.Instance.GetPositionEventName(item4);
					string positionEventDesc = PositionEventCache.Instance.GetPositionEventDesc(item4);
					DicePlugin.Instance.AddEventEntry(item4, positionEventName, positionEventDesc);
				}
			}
			foreach (KeyValuePair<MissionCheckData, (string, string)> mission in DataHelper.GetMissions())
			{
				DicePlugin.Instance.AddMissionEntry(mission.Key, mission.Value.Item1, mission.Value.Item2);
			}
		}

		[HarmonyPostfix]
		[HarmonyPatch(typeof(LeanLocalizationResolver), "GetStoryText")]
		public static void LeanLocalizationResolver_GetStoryText_Postfix(string key, ref string __result)
		{
			if (!LuaParser.Instance.OptionResult.TryGetValue(key, out var value))
			{
				return;
			}
			string text = LuaParser.Description(value);
			if (!Utility.IsNullOrWhiteSpace(text))
			{
				string text2 = Regex.Replace(text, "<.*?>", string.Empty);
				if (text2.Length > 30)
				{
					text2 = text2.Substring(0, 29) + "...";
				}
				__result = __result + " <size=18>(" + text2 + ")</size>";
			}
		}

		[HarmonyPrefix]
		[HarmonyPatch(typeof(PositionController), "OnPositionEnter")]
		public static void PositionController_OnPositionEnter_Prefix(PositionController __instance)
		{
			PositionType fieldValue = __instance.GetFieldValue<PositionType>("_position");
			if (_positionCtrl != null)
			{
				HandleDialogChange(_positionCtrl, addSuffix: false);
			}
			if (HasTriggerSubMissions(fieldValue, out var missionKey))
			{
				HandleDialogChange(__instance, addSuffix: true, "存在事件：" + missionKey);
			}
		}

		[HarmonyPrefix]
		[HarmonyPatch(typeof(PositionController), "OnPositionClick")]
		public static void PositionController_OnPositionClick_Prefix()
		{
			if (_positionCtrl != null)
			{
				HandleDialogChange(_positionCtrl, addSuffix: false);
			}
		}

		[HarmonyPrefix]
		[HarmonyPatch(typeof(ConditionResultData), "Execute")]
		public static void PrefixExecuteConditionResult(ConditionResultData __instance)
		{
			List<ConditionResultItem> fieldValue = __instance.GetFieldValue<List<ConditionResultItem>>("_items");
			LogCheckpoint("触发剧情检查点:", fieldValue);
		}

		[HarmonyPrefix]
		[HarmonyPatch(typeof(MissionCheckData), "Check")]
		public static void PrefixCheckMission(MissionCheckData __instance)
		{
			ConditionResultItem[] fieldValue = __instance.GetFieldValue<ConditionResultItem[]>("_conditions");
			StringBuilder stringBuilder = new StringBuilder("触发任务检查点:");
			AppendConditions(fieldValue, stringBuilder);
			if (__instance.GetFieldValue<bool>("_dayCheck"))
			{
				DataHelper.GetMissionPeriod(__instance, out var periodText);
				if (!Utility.IsNullOrWhiteSpace(periodText))
				{
					stringBuilder.AppendLine("    时限：" + periodText);
				}
			}
			PrintToNarrativeLog(stringBuilder.ToString());
		}

		[HarmonyPrefix]
		[HarmonyPatch(typeof(SwitchResultData), "Execute")]
		public static void PrefixExecuteSwitchResult(SwitchResultData __instance)
		{
			List<ConditionResultItem> fieldValue = __instance.GetFieldValue<List<ConditionResultItem>>("_items");
			LogCheckpoint("触发剧情分支检查点:", fieldValue);
		}

		[HarmonyPostfix]
		[HarmonyPatch(typeof(PositionEventData), "GetRate")]
		public static void PositionEventData_GetRate_Postfix(PositionEventData __instance, ref int __result)
		{
			if (TargetEvent == __instance)
			{
				__result = 99999;
				TargetEvent = null;
			}
		}

		[HarmonyPostfix]
		[HarmonyPatch(typeof(MissionCheckData), "Check")]
		public static void MissionCheckData_Postfix(MissionCheckData __instance, ref bool __result)
		{
			if (TargetMission == __instance)
			{
				__result = true;
				TargetMission = null;
			}
		}

		private static void HandleDialogChange(PositionController instance, bool addSuffix, string suffix = "")
		{
			DicePlugin.LogInfo($"HandleDialogChange called, addSuffix: {addSuffix}, suffix: {suffix}");
			try
			{
				PositionDialogItem dialog = instance.GetFieldValue<FreePositionData>("_positionData").GetDialog();
				string fieldValue = dialog.GetFieldValue<string>("_dialog");
				if (addSuffix)
				{
					_originalDialogKey = fieldValue;
					_positionCtrl = instance;
					string text = LocalizationManager.Instance.LocaleResolver.GetString("Position/Dialog/" + fieldValue);
					if (string.IsNullOrEmpty(text))
					{
						text = fieldValue;
					}
					dialog.SetPrivateField("_dialog", text + "(" + suffix + ")");
				}
				else
				{
					dialog.SetPrivateField("_dialog", _originalDialogKey);
					_positionCtrl = null;
					_originalDialogKey = string.Empty;
				}
			}
			catch (Exception o)
			{
				DicePlugin.LogError(o);
			}
		}

		private static bool HasTriggerSubMissions(PositionType position, out string missionKey)
		{
			foreach (MissionCheckData value in MissionManagerData.Instance.ActiveSubMissions.Values)
			{
				if (value.Position == position)
				{
					missionKey = value.Key;
					return true;
				}
			}
			missionKey = string.Empty;
			return false;
		}

		private static void LogCheckpoint(string header, IEnumerable<ConditionResultItem> items)
		{
			StringBuilder stringBuilder = new StringBuilder(header);
			AppendConditions(items, stringBuilder);
			PrintToNarrativeLog(stringBuilder.ToString());
		}

		private static void AppendConditions(IEnumerable<ConditionResultItem> items, StringBuilder logBuilder)
		{
			foreach (ConditionResultItem item in items)
			{
				bool isInPeriod;
				string text = DataHelper.ExtractConditions(item, out isInPeriod);
				if (!Utility.IsNullOrWhiteSpace(text))
				{
					logBuilder.AppendLine("    " + text);
				}
			}
		}

		private static void PrintToNarrativeLog(string message)
		{
			string text = Regex.Replace(message, "^\\s*$\\n|\\r", string.Empty, RegexOptions.Multiline).Trim();
			NarrativeLog narrativeLog = FungusManager.Instance.NarrativeLog;
			if (ConfigManager.DisplayConditionInHistory.Value && narrativeLog != null)
			{
				NarrativeLogEntry entry = new NarrativeLogEntry
				{
					name = "DiceMaster",
					text = "<size=18>" + text + "</size>"
				};
				narrativeLog.AddLine(entry);
			}

			if (ConfigManager.DisplayConditionOnScreen.Value)
			{
				DisplayOnStoryScreen(text);
			}
		}

		private static void DisplayOnStoryScreen(string message)
		{
			try
			{
				StoryMainUI storyUi = StoryMainUI.Instance;
				if (storyUi == null)
				{
					return;
				}

				string[] lines = message.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
				for (int index = 0; index < lines.Length; index++)
				{
					string line = lines[index].Trim();
					if (line.Length > 0)
					{
						storyUi.DisplayMessageText("<size=23%>" + line + "</size>");
					}
				}
			}
			catch (Exception exception)
			{
				DicePlugin.LogError("Unable to display condition on story screen: " + exception.Message);
			}
		}
	}
}
