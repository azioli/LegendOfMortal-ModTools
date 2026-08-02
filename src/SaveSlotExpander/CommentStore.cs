using System;
using System.Collections.Generic;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// スロットごとのコメントの保管庫。
    ///
    /// セーブ本体（GameSave）は BinaryFormatter で直列化されているため、
    /// フィールドを足すと既存セーブとの互換が壊れる。
    /// そのためコメントはセーブと同じフォルダの別ファイルに持つ。
    /// セーブ本体には一切手を加えないので、MOD を外してもゲームはそのまま動く。
    ///
    /// 形式は ini。テキストエディタで直接編集できる。
    /// </summary>
    internal static class CommentStore
    {
        private const string FileName = "SaveSlotComments.ini";

        private const string Header =
            "# 活俠傳 セーブスロットのコメント (LOM Save Slot Expander)\r\n" +
            "#\r\n" +
            "# 「スロット番号 = コメント」の形式です。テキストエディタで直接編集できます。\r\n" +
            "# 編集はゲームを終了した状態で行ってください（起動中に書き換えても上書きされます）。\r\n" +
            "# 文字コードは UTF-8 のまま保存してください。";

        private static readonly Dictionary<string, string> _comments =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static bool _loaded;

        public static string Get(string slot)
        {
            if (string.IsNullOrEmpty(slot)) return "";
            EnsureLoaded();
            string value;
            return _comments.TryGetValue(slot, out value) ? (value ?? "") : "";
        }

        public static void Set(string slot, string text)
        {
            if (string.IsNullOrEmpty(slot)) return;
            EnsureLoaded();

            text = IniFile.Sanitize(text);
            int max = Plugin.CommentMaxLength.Value;
            if (text.Length > max) text = text.Substring(0, max);

            if (text.Length == 0) _comments.Remove(slot);
            else _comments[slot] = text;

            Save();
        }

        public static void Remove(string slot)
        {
            if (string.IsNullOrEmpty(slot)) return;
            EnsureLoaded();
            if (_comments.Remove(slot)) Save();
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;

            var path = SavePaths.SideFile(FileName);
            if (path == null) return;   // セーブフォルダがまだ判らない。次回また試す。
            _loaded = true;

            try
            {
                foreach (var kv in IniFile.Read(path)) _comments[kv.Key] = kv.Value;
                Plugin.Log.LogInfo("スロットコメントを読み込み: " + _comments.Count + " 件 (" + path + ")");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("スロットコメントの読み込みに失敗: " + e.Message);
            }
        }

        private static void Save()
        {
            try
            {
                var path = SavePaths.SideFile(FileName);
                if (path == null) return;
                SavePaths.WriteAtomic(path, IniFile.Format(Header, _comments), withBom: true);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("スロットコメントの保存に失敗: " + e.Message);
            }
        }
    }
}
