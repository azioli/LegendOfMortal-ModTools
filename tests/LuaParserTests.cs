using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DiceMaster.LuaParse;
using Effect = DiceMaster.LuaParse.Action;

internal static class LuaParserTests
{
	private static int passed;
	private static int sequence;
	private static readonly LuaParser Parser = LuaParser.Instance;
	private const string Grant = "statmodifymanager.Player(\"money\", 10, \"\", 1)";
	private const string Other = "statmodifymanager.Player(\"mental\", 5, \"\", 1)";

	private static Dictionary<string, List<Effect>> Parse(string script)
	{
		return Parser.ExtractOptionActionsFromLua("test-" + sequence++, script);
	}

	private static string Choice(string body)
	{
		return "if choice == 1 then\n--index:O_Test_A\n" + body + "\nend\n";
	}

	private static string Fingerprint(List<Effect> effects)
	{
		return string.Join("\n", effects.Select(e => e.Type + ":" + e.IsConditional + ":" + e.Content));
	}

	private static void Require(bool condition, string message)
	{
		if (!condition) throw new Exception(message);
	}

	private static void Expect(List<Effect> effects, string content, bool conditional, int count = 1)
	{
		Require(effects.Count(e => e.Content == content && e.IsConditional == conditional) == count,
			"Wrong count or conditional state for " + content + "\n" + Fingerprint(effects));
	}

	private static void Test(string name, System.Action test)
	{
		try { test(); passed++; }
		catch (Exception exception) { throw new Exception(name + ": " + exception.Message, exception); }
	}

	private static int Main(string[] args)
	{
		Console.OutputEncoding = Encoding.UTF8;
		try
		{
			Test("Consecutive option aliases share effects", () => {
				var result = Parse(Choice("--index:O_Test_B\n" + Grant));
				Expect(result["O_Test_A"], Grant, false);
				Require(Fingerprint(result["O_Test_A"]) == Fingerprint(result["O_Test_B"]), "Aliases differ");
			});
			Test("Sibling branches do not leak", () => {
				var result = Parse("if choice == 1 then\n--index:O_Test_A\n" + Grant +
					"\nelseif choice == 2 then\n--index:O_Test_B\n" + Other + "\nend");
				Require(result["O_Test_A"].Count == 1 && result["O_Test_B"].Count == 1, "Sibling effects leaked");
				Expect(result["O_Test_B"], Other, false);
			});
			Test("Inner end does not truncate final choice", () => {
				var result = Parse(Choice("if favor > 30 then\n" + Other + "\nend\n" + Grant));
				Expect(result["O_Test_A"], Other, true);
				Expect(result["O_Test_A"], Grant, false);
			});
			Test("Nested elseif results are conditional", () => {
				var result = Parse(Choice("if check == 1 then\n" + Grant + "\nelseif check == 2 then\n" + Other + "\nend"));
				Expect(result["O_Test_A"], Grant, true);
				Expect(result["O_Test_A"], Other, true);
			});
			Test("Effects after choice join belong to every option", () => {
				var result = Parse("if choice == 1 then\n--index:O_Test_A\nelseif choice == 2 then\n--index:O_Test_B\nend\n" + Grant);
				Expect(result["O_Test_A"], Grant, false);
				Expect(result["O_Test_B"], Grant, false);
			});
			Test("A later menu is a preview boundary", () => {
				var result = Parse(Choice(Grant) + "setmenudialog(menudialogs.Normal)\n" +
					"if next == 1 then\n--index:O_Test_Next\n" + Other + "\nend");
				Require(result["O_Test_A"].Count == 1, "Preview crossed next menu");
				Expect(result["O_Test_Next"], Other, false);
			});
			Test("A nested menu is a preview boundary", () => {
				var result = Parse(Choice(Grant + "\nsetmenudialog(menudialogs.Normal)\nif next == 1 then\n--index:O_Test_Inner\n" + Other + "\nend"));
				Require(result["O_Test_A"].Count == 1, "Outer preview includes a future choice");
				Expect(result["O_Test_Inner"], Other, false);
			});
			Test("An unprompted future choice is also a boundary", () => {
				var result = Parse(Choice(Grant) + "if next == 1 then\n--index:O_Test_Next\n" + Other + "\nend");
				Require(result["O_Test_A"].Count == 1, "Preview crossed future choice markers");
			});
			Test("Equivalent effects on every nested branch are certain once", () => {
				var result = Parse(Choice("if check then\n" + Grant + "\nelse\n" + Grant + "\nend"));
				Require(result["O_Test_A"].Count == 1, "Mutually exclusive grants duplicated");
				Expect(result["O_Test_A"], Grant, false);
			});
			Test("Repeated grants on one path retain multiplicity", () => {
				var result = Parse(Choice(Grant + "\n" + Grant));
				Expect(result["O_Test_A"], Grant, false, 2);
			});
			Test("Early return makes later effects conditional", () => {
				var result = Parse(Choice("if stop then return end\n" + Grant));
				Expect(result["O_Test_A"], Grant, true);
			});
			Test("Unconditional return excludes unreachable effects", () => {
				var result = Parse(Choice("return\n" + Grant) + Other);
				Require(result["O_Test_A"].Count == 0, "Unreachable effects included");
			});
			Test("Scene transition includes battle and stops continuation", () => {
				var result = Parse(Choice("luamanager.ChangeScene(\"Combat\", \"100\", \"Story\")\n" + Grant));
				Require(result["O_Test_A"].Count == 1 && result["O_Test_A"][0].Type == ActionType.BattleScene,
					"Scene transition did not terminate the preview");
			});
			Test("Conditional scene exit gates shared continuation", () => {
				var result = Parse(Choice("if fight then luamanager.ChangeScene('Battle', '', '') end\n" + Grant));
				Expect(result["O_Test_A"], Grant, true);
				Require(result["O_Test_A"][0].IsConditional, "Battle incorrectly guaranteed");
			});
			Test("Quoted keywords and parentheses do not alter scope", () => {
				var result = Parse(Choice("say(\"elseif end ( ) --index:O_Fake\")\n" + Grant));
				Require(result.Count == 1 && result["O_Test_A"].Count == 1, "String parsed as Lua control flow");
			});
			Test("Block comments and long strings do not become effects", () => {
				var result = Parse(Choice("--[=[\n--index:O_Fake\n" + Other + "\nend\n]=]\nlocal text = [[" + Other + "]]\n" + Grant));
				Require(result.Count == 1 && result["O_Test_A"].Count == 1, "Comment or string parsed as effects");
			});
			Test("Function definitions are not executed", () => {
				var result = Parse(Choice("local function later()\n--index:O_Fake\n" + Other + "\nend\n" + Grant));
				Require(result.Count == 1 && result["O_Test_A"].Count == 1, "Function body included");
			});
			Test("Changed source invalidates a friendly-name cache", () => {
				string name = "changed-" + sequence++;
				Parser.ExtractOptionActionsFromLua(name, Choice(Grant));
				Expect(Parser.ExtractOptionActionsFromLua(name, Choice(Other))["O_Test_A"], Other, false);
			});
			Test("Reused option IDs follow the active script, including cache hits", () => {
				string first = "first-" + sequence++, second = "second-" + sequence++;
				Parser.ExtractOptionActionsFromLua(first, Choice(Grant));
				Parser.ExtractOptionActionsFromLua(second, Choice(Other));
				Expect(Parser.OptionResult["O_Test_A"], Other, false);
				Parser.ExtractOptionActionsFromLua(first, Choice(Grant));
				Expect(Parser.OptionResult["O_Test_A"], Grant, false);
			});
			Test("An explicitly empty replacement clears a cached script", () => {
				string name = "empty-" + sequence++;
				Parser.ExtractOptionActionsFromLua(name, Choice(Grant));
				Require(Parser.ExtractOptionActionsFromLua(name, string.Empty).Count == 0, "Empty replacement used stale results");
			});
			Test("An omitted source can reactivate a cached script", () => {
				string name = "cached-" + sequence++;
				Parser.ExtractOptionActionsFromLua(name, Choice(Grant));
				Parse(Choice(Other));
				Expect(Parser.ExtractOptionActionsFromLua(name)["O_Test_A"], Grant, false);
				Expect(Parser.OptionResult["O_Test_A"], Grant, false);
			});
			Test("Auxiliary Lua without option metadata preserves story previews", () => {
				Parse(Choice(Grant));
				Parse("say('no menu')");
				Expect(Parser.OptionResult["O_Test_A"], Grant, false);
			});
			Test("Invalidating an inactive script does not erase another script's reused ID", () => {
				string name = "inactive-" + sequence++;
				Parser.ExtractOptionActionsFromLua(name, Choice(Grant));
				Parse(Choice(Other));
				Parser.ExtractOptionActionsFromLua(name, string.Empty);
				Expect(Parser.OptionResult["O_Test_A"], Other, false);
			});
			Test("Duplicate IDs in different branches are possible alternatives", () => {
				var result = Parse("if choice == 1 then\n--index:O_Test_A\n" + Grant +
					"\nelse\n--index:O_Test_A\n" + Other + "\nend");
				Expect(result["O_Test_A"], Grant, true);
				Expect(result["O_Test_A"], Other, true);
			});
			Test("Event summaries retain outer conditional scope after an inner end", () => {
				string name = "event-" + sequence++;
				DiceMaster.DataHelper.Scripts[name] = "if outer then if inner then " + Other + " end\n" + Grant + " end";
				var result = Parser.ExtractActionsFromLua(name);
				Expect(result, Grant, true);
			});
			Test("Conditional preview wording is distinct", () => {
				var result = Parse(Choice("if maybe then " + Other + " end\n" + Grant));
				string description = LuaParser.OptionDescription(result["O_Test_A"]);
				Require(description.StartsWith(Grant + "|条件：") && description.Contains(Other), "Conditional label missing");
			});
			Test("CR-only line endings preserve aliases", () => {
				var result = Parse(Choice("--index:O_Test_B\n" + Grant).Replace('\n', '\r'));
				Expect(result["O_Test_A"], Grant, false);
				Expect(result["O_Test_B"], Grant, false);
			});
			Test("Balanced call arguments retain nested expressions", () => {
				const string content = "statmodifymanager.Player(\"money\", math.max(1, 2), \"end)\", 1)";
				Expect(Parse(Choice(content))["O_Test_A"], content, false);
			});
			Console.WriteLine("Passed " + passed + " parser regression tests.");
			if (args.Length > 0) ScanCorpus(args[0]);
			return 0;
		}
		catch (Exception exception)
		{
			Console.Error.WriteLine(exception.Message);
			return 1;
		}
	}

	private static void ScanCorpus(string directory)
	{
		int scripts = 0, options = 0, aliases = 0;
		var marker = new Regex(@"^\s*--index:(O(?:_\w+)+)", RegexOptions.Multiline);
		var adjacent = new Regex(@"--index:(O(?:_\w+)+)\s+--index:(O(?:_\w+)+)");
		foreach (string file in Directory.GetFiles(directory, "*.lua"))
		{
			string source = File.ReadAllText(file);
			var expected = marker.Matches(source).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
			var result = Parser.ExtractOptionActionsFromLua("corpus:" + file, source);
			Require(new HashSet<string>(expected).SetEquals(result.Keys), "Option IDs missing in " + file);
			foreach (Match pair in adjacent.Matches(source))
			{
				string first = pair.Groups[1].Value, second = pair.Groups[2].Value;
				if (expected.Count(k => k == first) != 1 || expected.Count(k => k == second) != 1) continue;
				Require(Fingerprint(result[first]) == Fingerprint(result[second]), "Shared option effects differ in " + file);
				aliases++;
			}
			options += result.Count;
			scripts++;
		}
		Console.WriteLine("Corpus: " + scripts + " scripts, " + options + " option IDs, " + aliases + " shared-label pairs checked.");
	}
}
