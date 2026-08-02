using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// 単一セクションの ini（key=value）を読み書きする最小実装。
    ///
    /// UnityEngine.JsonUtility は BepInEx で動的に読み込んだアセンブリの型を
    /// 正しく直列化できず、フィールドごと無視して "{}" を書き出していた。
    /// 保存が事実上機能していなかったため、外部依存のない自前実装に置き換えている。
    /// ついでにユーザーがテキストエディタで直接編集できる形式になる。
    ///
    /// 値に改行は入れられない（呼び出し側で除去する）。
    /// 値の中の '=' は許容する（最初の '=' だけを区切りとして扱う）。
    /// </summary>
    internal static class IniFile
    {
        public static Dictionary<string, string> Read(string path)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return result;

            // BOM の有無は StreamReader が判定する
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line[0] == '#' || line[0] == ';') continue;
                if (line[0] == '[') continue;                 // セクション見出しは読み飛ばす

                int sep = line.IndexOf('=');
                if (sep <= 0) continue;

                var key = line.Substring(0, sep).Trim();
                var value = line.Substring(sep + 1).Trim();
                if (key.Length == 0) continue;

                result[key] = value;
            }
            return result;
        }

        /// <summary>
        /// key=value 形式の本文を組み立てる。キーは順序が安定するよう並べ替える。
        /// header には先頭に置く説明（各行の先頭に # を付けて渡すこと）を指定する。
        ///
        /// ファイル書き込みを含まないのは、この関数だけを取り出して
        /// ゲーム抜きで往復テストできるようにするため。
        /// </summary>
        public static string Format(string header, IDictionary<string, string> entries)
        {
            var keys = new List<string>(entries.Keys);
            keys.Sort(StringComparer.Ordinal);

            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(header))
            {
                sb.Append(header);
                if (!header.EndsWith("\n")) sb.Append("\r\n");
                sb.Append("\r\n");
            }

            foreach (var key in keys)
            {
                var value = entries[key] ?? "";
                sb.Append(key).Append(" = ").Append(Sanitize(value)).Append("\r\n");
            }

            return sb.ToString();
        }

        /// <summary>行を壊す文字を潰す。</summary>
        public static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Replace("\r", "").Replace("\n", " ").Trim();
        }
    }
}
