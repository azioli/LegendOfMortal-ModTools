using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DiceMaster.LuaParse
{
	// Reads the control-flow subset emitted by the game's Lua exporter, without executing Lua.
	internal sealed class LuaOptionAnalyzer
	{
		private enum Kind { Marker, Effect, Branch, Loop, Block, Function, Exit, Menu }

		private sealed class Token
		{
			public string Text;
			public int Start;
			public int End;
			public bool Word;
			public bool Marker;
		}

		private sealed class Block
		{
			public readonly List<Node> Nodes = new List<Node>();
			public Block Parent;
			public int Owner;
		}

		private sealed class Node
		{
			public Kind Kind;
			public string Text;
			public ActionType ActionType;
			public readonly List<Block> Branches = new List<Block>();
			public bool HasElse;
		}

		private sealed class Flow
		{
			public readonly List<Action> Actions = new List<Action>();
			public bool MayContinue = true;
			public bool AlwaysContinues = true;
		}

		private readonly string source;
		private readonly List<Token> tokens;
		private int position;
		private readonly Block root;

		private LuaOptionAnalyzer(string source)
		{
			this.source = source ?? string.Empty;
			tokens = Tokenize(this.source);
			root = ParseBlock(null, 0);
		}

		internal static Dictionary<string, List<Action>> ExtractOptions(string source)
		{
			var analyzer = new LuaOptionAnalyzer(source);
			var variants = new Dictionary<string, List<List<Action>>>();
			analyzer.CollectOptions(analyzer.root, variants);
			return variants.ToDictionary(pair => pair.Key, pair => MergeVariants(pair.Value));
		}

		internal static List<Action> ExtractActions(string source)
		{
			var analyzer = new LuaOptionAnalyzer(source);
			return Analyze(analyzer.root, 0, false, false).Actions;
		}

		private void CollectOptions(Block block, Dictionary<string, List<List<Action>>> variants)
		{
			var markers = block.Nodes.Where(node => node.Kind == Kind.Marker).ToList();
			if (markers.Count > 0)
			{
				Flow flow = Analyze(block, block.Nodes.IndexOf(markers[0]), false, true);
				Block current = block;
				while (flow.MayContinue && current.Parent != null)
				{
					Block parent = current.Parent;
					// A new iteration may ask the player to choose again; don't predict past it.
					if (parent.Nodes[current.Owner].Kind == Kind.Loop) break;
					Flow continuation = Analyze(parent, current.Owner + 1, !flow.AlwaysContinues, true);
					flow.Actions.AddRange(continuation.Actions);
					flow.MayContinue = continuation.MayContinue;
					flow.AlwaysContinues &= continuation.AlwaysContinues;
					current = parent;
				}
				foreach (string key in markers.Select(node => node.Text).Distinct())
				{
					List<List<Action>> lists;
					if (!variants.TryGetValue(key, out lists))
						variants[key] = lists = new List<List<Action>>();
					lists.Add(flow.Actions);
				}
			}
			foreach (Node node in block.Nodes)
			{
				if (node.Kind == Kind.Function) continue;
				foreach (Block child in node.Branches) CollectOptions(child, variants);
			}
		}

		private static Flow Analyze(Block block, int start, bool conditional, bool stopAtChoice)
		{
			var result = new Flow();
			for (int i = start; i < block.Nodes.Count && result.MayContinue; i++)
			{
				Node node = block.Nodes[i];
				bool uncertain = conditional || !result.AlwaysContinues;
				if (node.Kind == Kind.Effect)
					result.Actions.Add(new Action(node.ActionType, node.Text, uncertain));
				else if (node.Kind == Kind.Exit || (node.Kind == Kind.Menu && stopAtChoice))
				{
					result.MayContinue = false;
					result.AlwaysContinues = false;
				}
				else if (node.Kind == Kind.Branch)
				{
					if (stopAtChoice && node.Branches.Any(branch => branch.Nodes.Any(n => n.Kind == Kind.Marker)))
					{
						result.MayContinue = false;
						result.AlwaysContinues = false;
						continue;
					}
					var branches = node.Branches.Select(branch => Analyze(branch, 0, false, stopAtChoice)).ToList();
					if (!node.HasElse) branches.Add(new Flow());
					foreach (Action action in MergeVariants(branches.Select(branch => branch.Actions).ToList()))
						result.Actions.Add(new Action(action.Type, action.Content, uncertain || action.IsConditional));
					result.MayContinue = branches.Any(branch => branch.MayContinue);
					result.AlwaysContinues &= branches.All(branch => branch.AlwaysContinues);
				}
				else if (node.Kind == Kind.Block || node.Kind == Kind.Loop)
				{
					Flow child = Analyze(node.Branches[0], 0, uncertain || node.Kind == Kind.Loop, stopAtChoice);
					result.Actions.AddRange(child.Actions);
					result.MayContinue = node.Kind == Kind.Loop || child.MayContinue;
					result.AlwaysContinues &= node.Kind != Kind.Loop && child.AlwaysContinues;
				}
			}
			return result;
		}

		// Match occurrence counts, not just strings: two identical grants on one path stay two grants.
		private static List<Action> MergeVariants(List<List<Action>> variants)
		{
			var identities = new List<string>();
			var examples = new Dictionary<string, Action>();
			var guaranteedCounts = new Dictionary<string, int>();
			foreach (List<Action> variant in variants)
			{
				var counts = new Dictionary<string, int>();
				foreach (Action action in variant)
				{
					string signature = (int)action.Type + ":" + action.Content;
					int count;
					counts.TryGetValue(signature, out count);
					counts[signature] = count + 1;
					string identity = signature + "\0" + count;
					if (!examples.ContainsKey(identity))
					{
						identities.Add(identity);
						examples[identity] = action;
						guaranteedCounts[identity] = 0;
					}
					if (!action.IsConditional) guaranteedCounts[identity]++;
				}
			}
			return identities.Select(identity => new Action(examples[identity].Type,
				examples[identity].Content, guaranteedCounts[identity] != variants.Count)).ToList();
		}

		private Block ParseBlock(Block parent, int owner)
		{
			var block = new Block { Parent = parent, Owner = owner };
			while (position < tokens.Count && !At("end") && !At("elseif") && !At("else") && !At("until"))
			{
				Token token = tokens[position];
				if (token.Marker)
				{
					block.Nodes.Add(new Node { Kind = Kind.Marker, Text = token.Text });
					position++;
				}
				else if (At("if"))
				{
					var node = new Node { Kind = Kind.Branch };
					int index = block.Nodes.Count;
					block.Nodes.Add(node);
					SkipThrough("then");
					node.Branches.Add(ParseBlock(block, index));
					while (At("elseif"))
					{
						SkipThrough("then");
						node.Branches.Add(ParseBlock(block, index));
					}
					if (At("else"))
					{
						position++;
						node.HasElse = true;
						node.Branches.Add(ParseBlock(block, index));
					}
					if (At("end")) position++;
				}
				else if (At("for") || At("while") || At("repeat") || At("do") || At("function"))
				{
					bool repeat = At("repeat");
					var node = new Node { Kind = At("function") ? Kind.Function : At("do") ? Kind.Block : Kind.Loop };
					int index = block.Nodes.Count;
					block.Nodes.Add(node);
					if (At("for") || At("while")) SkipThrough("do");
					else position++;
					node.Branches.Add(ParseBlock(block, index));
					if (repeat && At("until"))
					{
						int lineEnd = source.IndexOfAny(new[] { '\r', '\n' }, tokens[position].Start);
						if (lineEnd < 0) lineEnd = source.Length;
						while (position < tokens.Count && tokens[position].Start < lineEnd) position++;
					}
					else if (At("end")) position++;
				}
				else if (At("return") || At("break") || At("goto"))
				{
					block.Nodes.Add(new Node { Kind = Kind.Exit });
					position++;
				}
				else if (!TryCall(block)) position++;
			}
			return block;
		}

		private bool At(string word)
		{
			return position < tokens.Count && tokens[position].Word && tokens[position].Text == word;
		}

		private void SkipThrough(string word)
		{
			while (position < tokens.Count && !At(word)) position++;
			if (position < tokens.Count) position++;
		}

		private bool TryCall(Block block)
		{
			int start = position;
			Token token = tokens[start];
			if (!token.Word) return false;
			string target = token.Text;
			string method = string.Empty;
			int open = start + 1;
			if (start + 3 < tokens.Count && tokens[start + 1].Text == "." && tokens[start + 2].Word)
			{
				method = tokens[start + 2].Text;
				open = start + 3;
			}
			bool modification = target == "statmodifymanager" && method.Length > 0;
			bool scene = target == "luamanager" && method == "ChangeScene";
			bool exit = target == "luamanager" && method == "Init";
			bool menu = target == "setmenudialog" ||
				(target == "menudialog" && method == "Execute") ||
				(target == "dicemenudialog" && method == "ExecuteRoll");
			if ((!modification && !scene && !exit && !menu) || open >= tokens.Count || tokens[open].Text != "(") return false;
			int depth = 1;
			int close = open + 1;
			for (; close < tokens.Count; close++)
			{
				if (tokens[close].Text == "(") depth++;
				else if (tokens[close].Text == ")" && --depth == 0) break;
			}
			if (close == tokens.Count) { position = close; return true; }
			if (modification && method != "GetDisplayTime")
				block.Nodes.Add(new Node { Kind = Kind.Effect, ActionType = ActionType.ModifyAction,
					Text = source.Substring(token.Start, tokens[close].End - token.Start) });
			if (scene && open + 1 < close)
			{
				string sceneName = tokens[open + 1].Text;
				if (sceneName == "\"Combat\"" || sceneName == "'Combat'" || sceneName == "\"Battle\"" || sceneName == "'Battle'")
					block.Nodes.Add(new Node { Kind = Kind.Effect, ActionType = ActionType.BattleScene,
						Text = source.Substring(token.Start, tokens[close].End - token.Start) });
			}
			if (scene || exit || menu) block.Nodes.Add(new Node { Kind = menu ? Kind.Menu : Kind.Exit });
			position = close + 1;
			return true;
		}

		private static List<Token> Tokenize(string source)
		{
			var result = new List<Token>();
			bool lineHasCode = false;
			for (int i = 0; i < source.Length;)
			{
				char c = source[i];
				if (char.IsWhiteSpace(c)) { if (c == '\n' || c == '\r') lineHasCode = false; i++; continue; }
				int start = i;
				bool comment = c == '-' && i + 1 < source.Length && source[i + 1] == '-';
				int longStart = comment ? i + 2 : i;
				int longEnd;
				if (TryLongString(source, longStart, out longEnd))
				{
					if (!comment) result.Add(new Token { Text = source.Substring(i, longEnd - i), Start = i, End = longEnd });
					if (comment && source.IndexOf('\n', i, longEnd - i) >= 0) lineHasCode = false;
					else if (!comment) lineHasCode = true;
					i = longEnd;
					continue;
				}
				if (comment)
				{
					int end = source.IndexOfAny(new[] { '\r', '\n' }, i);
					if (end < 0) end = source.Length;
					if (!lineHasCode)
					{
						Match marker = Regex.Match(source.Substring(i, end - i), @"^--index:(O(?:_\w+)+)");
						if (marker.Success) result.Add(new Token { Text = marker.Groups[1].Value, Marker = true, Start = i, End = end });
					}
					i = end;
					continue;
				}
				lineHasCode = true;
				bool word = char.IsLetter(c) || c == '_';
				if (c == '"' || c == '\'')
				{
					i++;
					while (i < source.Length)
					{
						if (source[i] == '\\') { i = Math.Min(i + 2, source.Length); continue; }
						if (source[i++] == c) break;
					}
				}
				else if (word)
				{
					i++;
					while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_')) i++;
				}
				else i++;
				result.Add(new Token { Text = source.Substring(start, i - start), Start = start, End = i, Word = word });
			}
			return result;
		}

		private static bool TryLongString(string source, int start, out int end)
		{
			end = start;
			if (start >= source.Length || source[start] != '[') return false;
			int open = start + 1;
			while (open < source.Length && source[open] == '=') open++;
			if (open >= source.Length || source[open] != '[') return false;
			string closing = "]" + new string('=', open - start - 1) + "]";
			int close = source.IndexOf(closing, open + 1, StringComparison.Ordinal);
			end = close < 0 ? source.Length : close + closing.Length;
			return true;
		}
	}
}
