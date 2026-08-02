using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Mortal.Core;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// セーブデータの場所を求めるヘルパー。
    ///
    /// ファイル名を自前で組み立てず、ゲーム本体 SaveSystem の private メソッド
    /// GetSaveDataFile に問い合わせる。Steam 版はユーザーフォルダ名が SteamID に
    /// なるという理由もあるが、より重要なのは命名規則を推測しないこと。
    ///
    /// 推測が外れると、実在するセーブを「データなし」と誤表示してしまう。
    /// その状態でスロットをクリックすると、ゲームは空き枠と判断して
    /// NewGameData() を走らせ、実ファイルを新規データで上書きする。
    /// つまり表示の誤りがそのままデータ消失につながるため、
    /// ここは必ずゲーム本体を情報源にする。
    /// </summary>
    internal static class SavePaths
    {
        private static MethodInfo _getSaveDataFile;
        private static bool _methodResolved;
        private static bool _fallbackWarned;

        private static string _directory;
        private static bool _directoryFailed;

        /// <summary>ゲーム本体の GetSaveDataFile。見つからなければ null。</summary>
        private static MethodInfo Method()
        {
            if (_methodResolved) return _getSaveDataFile;
            _methodResolved = true;

            _getSaveDataFile = AccessTools.Method(typeof(SaveSystem), "GetSaveDataFile", new[] { typeof(string) });
            if (_getSaveDataFile == null)
                Plugin.Log.LogError("SaveSystem.GetSaveDataFile が見つかりません。ゲームの更新で内部構造が変わった可能性があります。");

            return _getSaveDataFile;
        }

        /// <summary>Save_&lt;slot&gt;.dat のフルパス。取得できない場合は null。</summary>
        public static string SaveFile(string slot)
        {
            var sys = SaveSystem.Instance;
            var method = Method();

            if (sys != null && method != null)
            {
                try
                {
                    return (string)method.Invoke(sys, new object[] { slot });
                }
                catch (Exception e)
                {
                    if (!_fallbackWarned)
                    {
                        _fallbackWarned = true;
                        Plugin.Log.LogWarning("GetSaveDataFile の呼び出しに失敗したため、従来の命名規則で代用します: " + e.Message);
                    }
                }
            }

            // 最後の手段。ここに落ちた場合でも、SaveMetaCache 側が
            // 「データなし」と断定する前にゲーム本体へ確認するので、
            // 誤って空き枠扱いされることはない。
            var dir = SaveDirectory();
            return dir == null ? null : Path.Combine(dir, "Save_" + slot + ".dat");
        }

        /// <summary>セーブデータが置かれているディレクトリ。取得できない場合は null。</summary>
        public static string SaveDirectory()
        {
            if (_directory != null || _directoryFailed) return _directory;

            try
            {
                var sys = SaveSystem.Instance;
                var method = Method();
                if (sys == null) return null;   // まだ初期化前。次回また試す。
                if (method == null) { _directoryFailed = true; return null; }

                var probe = (string)method.Invoke(sys, new object[] { "universe" });
                _directory = Path.GetDirectoryName(probe);
                Plugin.Log.LogInfo("セーブフォルダ: " + _directory);
                return _directory;
            }
            catch (Exception e)
            {
                _directoryFailed = true;
                Plugin.Log.LogError("セーブフォルダの特定に失敗: " + e);
                return null;
            }
        }

        /// <summary>本 MOD が使う付随ファイルのパス。</summary>
        public static string SideFile(string fileName)
        {
            var dir = SaveDirectory();
            return dir == null ? null : Path.Combine(dir, fileName);
        }

        /// <summary>
        /// tmp へ書いてから差し替える。途中で落ちても既存ファイルが壊れない。
        /// ユーザーが手で開くファイルには BOM を付ける（メモ帳等での文字化け防止）。
        /// </summary>
        public static void WriteAtomic(string path, string contents, bool withBom = false)
        {
            var tmp = path + ".tmp";
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            File.WriteAllText(tmp, contents, new System.Text.UTF8Encoding(withBom));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
