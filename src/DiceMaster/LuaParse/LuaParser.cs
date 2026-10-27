using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DiceMaster.LuaParse
{
	public class LuaParser
	{
		private static readonly Lazy<LuaParser> instance = new Lazy<LuaParser>(() => new LuaParser());

		private static readonly Regex switchRegex = new Regex("checkpointmanager\\.Switch\\(([^)]*)\\)");

		private static readonly Regex positionRegex = new Regex("checkpointmanager\\.Position\\(([^)]*)\\)");

		public Dictionary<string, List<Action>> OptionResult;

		private Dictionary<string, List<Action>> luaModification;

		private sealed class CachedOptions
		{
			public string Source;
			public Dictionary<string, List<Action>> Results;
		}

		private readonly Dictionary<string, CachedOptions> luaOptions;

		private Dictionary<string, List<string>> luaSwitchCheck;

		private Dictionary<string, List<string>> luaPositionWork;

		public static LuaParser Instance => instance.Value;

		private LuaParser()
		{
			OptionResult = new Dictionary<string, List<Action>>();
			luaModification = new Dictionary<string, List<Action>>();
			luaOptions = new Dictionary<string, CachedOptions>();
			luaSwitchCheck = new Dictionary<string, List<string>>();
			luaPositionWork = new Dictionary<string, List<string>>();
		}

		public Dictionary<string, List<Action>> ExtractOptionActionsFromLua(string friendlyName, string luaScript = null)
		{
			CachedOptions cached;
			if (!luaOptions.TryGetValue(friendlyName, out cached) ||
				(luaScript != null && cached.Source != luaScript))
			{
				if (cached != null)
				{
					foreach (var previous in cached.Results)
					{
						List<Action> active;
						if (OptionResult.TryGetValue(previous.Key, out active) && ReferenceEquals(active, previous.Value))
							OptionResult.Remove(previous.Key);
					}
				}
				cached = new CachedOptions { Source = luaScript, Results = LuaOptionAnalyzer.ExtractOptions(luaScript) };
				luaOptions[friendlyName] = cached;
				luaModification.Remove(friendlyName);
				luaSwitchCheck.Remove(friendlyName);
				luaPositionWork.Remove(friendlyName);
			}
			// Refresh reused IDs even on a cache hit. Auxiliary Lua functions without menu
			// metadata must not erase the previews of the story that called them.
			foreach (var entry in cached.Results) OptionResult[entry.Key] = entry.Value;
			return new Dictionary<string, List<Action>>(cached.Results);
		}

		public List<string> ExtractSwitchCheckFromLua(string friendlyName, string luaScript = "")
		{
			if (luaSwitchCheck.ContainsKey(friendlyName))
			{
				return luaSwitchCheck[friendlyName];
			}
			List<string> list = ExtractMatches(luaScript, switchRegex);
			luaSwitchCheck[friendlyName] = list;
			return list;
		}

		public List<string> ExtractPositionWorkFromLua(string friendlyName, string luaScript = "")
		{
			if (luaPositionWork.ContainsKey(friendlyName))
			{
				return luaPositionWork[friendlyName];
			}
			List<string> list = ExtractMatches(luaScript, positionRegex);
			luaPositionWork[friendlyName] = list;
			return list;
		}

		private List<string> ExtractMatches(string luaScript, Regex regex)
		{
			List<string> list = new List<string>();
			foreach (Match item2 in regex.Matches(luaScript))
			{
				string item = item2.Groups[1].Value.Trim().Trim('"');
				if (!list.Contains(item))
				{
					list.Add(item);
				}
			}
			return list;
		}

		public List<Action> ExtractActionsFromLua(string luaScriptName)
		{
			if (luaModification.ContainsKey(luaScriptName))
			{
				return luaModification[luaScriptName];
			}
			List<Action> list = LuaOptionAnalyzer.ExtractActions(DataHelper.LoadLuaScript(luaScriptName));
			luaModification[luaScriptName] = list;
			return list;
		}

		public static string Description(List<Action> actions)
		{
			List<string> values = (from action in actions
				select action.Description into description
				where !string.IsNullOrEmpty(description)
				select description).ToList();
			return string.Join("|", values);
		}

		public static string OptionDescription(List<Action> actions)
		{
			string certain = Description(actions.Where(action => !action.IsConditional).ToList());
			string conditional = Description(actions.Where(action => action.IsConditional).ToList());
			if (conditional.Length == 0) return certain;
			return (certain.Length == 0 ? string.Empty : certain + "|") + "条件：" + conditional;
		}
	}
}
