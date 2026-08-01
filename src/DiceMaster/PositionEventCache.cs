using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DiceMaster.LuaParse;
using Mortal.Core;
using Mortal.Story;

namespace DiceMaster
{
	public class PositionEventCache
	{
		private static readonly Lazy<PositionEventCache> instance = new Lazy<PositionEventCache>(() => new PositionEventCache());

		private readonly Dictionary<string, List<PositionEventData>> positionEventDataCache;

		private readonly Dictionary<PositionEventData, string> eventKeyCache;

		private readonly Dictionary<PositionEventData, string> eventDescCache;

		private readonly Dictionary<PositionEventData, string> scriptPrefixCache;

		public static PositionEventCache Instance => instance.Value;

		private PositionEventCache()
		{
			positionEventDataCache = new Dictionary<string, List<PositionEventData>>();
			eventKeyCache = new Dictionary<PositionEventData, string>();
			eventDescCache = new Dictionary<PositionEventData, string>();
			scriptPrefixCache = new Dictionary<PositionEventData, string>();
		}

		public List<PositionEventData> GetPositionEvents(string position)
		{
			if (!positionEventDataCache.TryGetValue(position, out var value))
			{
				value = LoadPositionEvents(position);
				positionEventDataCache[position] = value;
			}
			return value;
		}

		public string GetPositionEventName(PositionEventData eventData)
		{
			if (!eventKeyCache.TryGetValue(eventData, out var value))
			{
				value = GenerateEventKey(eventData);
				eventKeyCache[eventData] = value;
			}
			return value;
		}

		public string GetPositionEventDesc(PositionEventData eventData)
		{
			if (!eventDescCache.TryGetValue(eventData, out var value))
			{
				value = GenerateStaticDesc(eventData);
				eventDescCache[eventData] = value;
			}
			return GenerateDynamicDesc(eventData) + "\n" + value;
		}

		public int GetPositionEventRate(PositionEventData eventData)
		{
			return eventData.GetRate();
		}

		public List<PositionEventData> GetPositionEventsSortedByRate(string position)
		{
			return GetPositionEvents(position).OrderByDescending(GetPositionEventRate).ToList();
		}

		private List<PositionEventData> LoadPositionEvents(string position)
		{
			List<PositionEventData> list = new List<PositionEventData>();
			CheckPointManager checkPointManager = CheckPointManager.Instance;
			if (checkPointManager == null)
			{
				return list;
			}
			PositionResultData positionResultData = checkPointManager.GetFieldValue<PositionResultConfig>("_position").List.FirstOrDefault((PositionResultData p) => p.name == position);
			if (positionResultData == null)
			{
				return list;
			}
			string fieldValue = positionResultData.GetFieldValue<string>("_scriptPrefix");
			foreach (PositionEventData item in positionResultData.List)
			{
				scriptPrefixCache[item] = fieldValue;
				list.Add(item);
			}
			return list;
		}

		private string GenerateEventKey(PositionEventData eventData)
		{
			return positionEventDataCache.FirstOrDefault((KeyValuePair<string, List<PositionEventData>> p) => p.Value.Contains(eventData)).Key + "事件：" + DataHelper.GetEventName(eventData);
		}

		private string GenerateStaticDesc(PositionEventData eventData)
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("可能的结果：");
			if (!scriptPrefixCache.TryGetValue(eventData, out var value))
			{
				throw new InvalidOperationException("Script prefix not found for event data");
			}
			string luaScriptName = value + "_" + eventData.ResultType;
			List<DiceMaster.LuaParse.Action> source = LuaParser.Instance.ExtractActionsFromLua(luaScriptName);
			List<DiceMaster.LuaParse.Action> actions = source.Where((DiceMaster.LuaParse.Action a) => !a.IsConditional).ToList();
			List<DiceMaster.LuaParse.Action> actions2 = source.Where((DiceMaster.LuaParse.Action a) => a.IsConditional).ToList();
			string text = LuaParser.Description(actions);
			string text2 = LuaParser.Description(actions2);
			stringBuilder.AppendLine("    一定触发：" + text);
			stringBuilder.AppendLine("    某些条件下：" + text2);
			return stringBuilder.ToString();
		}

		private string GenerateDynamicDesc(PositionEventData eventData)
		{
			StringBuilder stringBuilder = new StringBuilder();
			int fieldValue = eventData.GetFieldValue<int>("_defaultRate");
			int rate = eventData.GetRate();
			stringBuilder.AppendLine($"概率：{rate}({fieldValue})");
			bool fieldValue2 = eventData.GetFieldValue<bool>("_toggleCondition");
			ConditionResultItem fieldValue3 = eventData.GetFieldValue<ConditionResultItem>("_activeCondition");
			bool isInPeriod;
			if (fieldValue2 && fieldValue3 != null)
			{
				stringBuilder.AppendLine("激活条件：" + DataHelper.ExtractConditions(fieldValue3, out isInPeriod));
			}
			stringBuilder.AppendLine("判定条件：");
			PositionEventRateItem[] fieldValue4 = eventData.GetFieldValue<PositionEventRateItem[]>("_eventRateItem");
			foreach (PositionEventRateItem positionEventRateItem in fieldValue4)
			{
				string text = DataHelper.ExtractConditions(positionEventRateItem.Condition, out isInPeriod);
				string text2 = ((positionEventRateItem.Rate > 0) ? $"+{positionEventRateItem.Rate}" : positionEventRateItem.Rate.ToString());
				stringBuilder.AppendLine("    " + text + "：" + text2);
			}
			return stringBuilder.ToString();
		}
	}
}
