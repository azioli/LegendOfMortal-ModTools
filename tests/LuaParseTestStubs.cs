using System.Collections.Generic;

// Keep routing tests independent of Unity and localization. The production parser
// and analyzer are compiled unchanged; only effect descriptions and asset loading are stubbed.
namespace DiceMaster
{
	internal static class DataHelper
	{
		internal static readonly Dictionary<string, string> Scripts = new Dictionary<string, string>();
		public static string LoadLuaScript(string name) { return Scripts[name]; }
	}
}

namespace DiceMaster.LuaParse
{
	public sealed class Action
	{
		public ActionType Type { get; set; }
		public bool IsConditional { get; set; }
		public string Content { get; set; }
		public string Description { get { return Content; } }
		public Action(ActionType type, string content, bool isConditional = false)
		{
			Type = type;
			Content = content;
			IsConditional = isConditional;
		}
	}
}
