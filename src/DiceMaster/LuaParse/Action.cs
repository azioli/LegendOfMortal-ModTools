using System.Linq;
using System.Text.RegularExpressions;
using Mortal.Core;

namespace DiceMaster.LuaParse
{
	public class Action
	{
		public ActionType Type { get; set; }

		public bool IsConditional { get; set; }

		public string Content { get; set; }

		public string Description { get; private set; }

		public Action(ActionType type, string content, bool isConditional = false)
		{
			Type = type;
			Content = content;
			IsConditional = isConditional;
			Description = ParseAction();
		}

		private string ParseAction()
		{
			switch (Type)
			{
			case ActionType.ModifyAction:
				return ParseModifyAction();
			case ActionType.BattleScene:
				return Content.Contains("Combat") ? "对决" : "混战";
			default:
				return string.Empty;
			}
		}

		private string ParseModifyAction()
		{
			Match match = Regex.Match(Content, "statmodifymanager\\.(\\w+)\\(([^)]*)\\)");
			string value = match.Groups[1].Value;
			string value2 = match.Groups[2].Value;
			if (!match.Success)
			{
				return string.Empty;
			}
			return GetActionDescription(value, value2);
		}

		private string GetActionDescription(string actionType, string parameters)
		{
			string[] array = (from p in parameters.Split(',')
				select p.Trim().Trim('"')).ToArray();
			if (array.Length < 1)
			{
				return string.Empty;
			}
			string text = array[0];
			string text2;
			switch (actionType)
			{
			case "Player":
			{
				text2 = (DataHelper.TryParseEnum<GameStatType>(text, out var result3) ? result3.ToString() : text);
				break;
			}
			case "UpdateSetPlayerStat":
			{
				text2 = (DataHelper.TryParseEnum<GameStatType>(text, out var result2) ? result2.ToString() : text);
				break;
			}
			case "Character":
			{
				text2 = (DataHelper.TryParseEnum<RelationshipStatType>(text, out var result) ? result.ToString() : text);
				break;
			}
			case "AddBook":
				text2 = DataHelper.GetItemName(GameItemType.書籍, text);
				break;
			case "AddMisc":
				text2 = DataHelper.GetItemName(GameItemType.雜物, text);
				break;
			case "RemoveMisc":
				text2 = DataHelper.GetItemName(GameItemType.雜物, text);
				break;
			case "AddSpecial":
				text2 = DataHelper.GetItemName(GameItemType.貴重品, text);
				break;
			case "AddTalent":
				text2 = DataHelper.GetTalentName(text);
				break;
			case "AddFlag":
				text2 = DataHelper.GetFlagName(text);
				break;
			case "SetFlag":
				text2 = DataHelper.GetFlagName(text);
				break;
			case "ModifyEnemyTeam":
				text2 = DataHelper.GetTeamName(text);
				break;
			default:
				text2 = text;
				break;
			}
			text = text2;
			if (array.Length == 1)
			{
				if (actionType == "RemoveMisc")
				{
					return "丢弃" + text;
				}
				return string.Empty;
			}
			if (!int.TryParse(array[1], out var result4))
			{
				return string.Empty;
			}
			return GetDescription(actionType, text, result4);
		}

		private string GetDescription(string actionType, string id, int value)
		{
			string text = ((value > 0) ? $"+{value}" : $"{value}");
			switch (actionType)
			{
			case "Player":
				return RichText.ColorText(id + " " + text);
			case "Character":
				return RichText.ColorText(id + "好感 " + text);
			case "AddBook":
				return $"{id} x{value}";
			case "AddMisc":
				return $"{id} x{value}";
			case "AddSpecial":
				return $"{id} x{value}";
			case "AddTalent":
				return $"天赋{id} lv{value}";
			case "UpdateSetPlayerStat":
				return $"设置{id} {value}";
			case "AddFlag":
				return string.IsNullOrEmpty(id) ? string.Empty : $"{id} {value}";
			case "SetFlag":
				return string.IsNullOrEmpty(id) ? string.Empty : $"设置{id}{value}";
			case "ModifyEnemyTeam":
				return RichText.ColorText(id + "向心力 " + text);
			default:
				return string.Empty;
			}
		}
	}
}
