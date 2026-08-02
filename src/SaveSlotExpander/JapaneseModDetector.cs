using System;
using System.IO;
using BepInEx;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// 日本語化 MOD が入っているかを調べる。
    ///
    /// 本 MOD は中国語圏の利用者もいるため、コメントのフォントを日本語向けに
    /// 決め打ちすることはできない。日本語で遊んでいる場合だけ日本語フォントを充て、
    /// そうでなければゲーム本来のフォントをそのまま使う。
    ///
    /// 判定は「日本語化 MOD が導入されているか」を目印にする。
    /// 読み込み済みアセンブリを先に見るのは、フォルダ名を変えられていても
    /// 実際に動いていることを確かめられるため。見つからなければファイルの有無で補う。
    /// </summary>
    internal static class JapaneseModDetector
    {
        /// <summary>日本語化 MOD に含まれるアセンブリ名（ファイル名も同じ）。</summary>
        private static readonly string[] Markers =
        {
            "LOM_JP_FontPatch",
            "LOM_JP_StringVault",
            "LOM_JP_RubyProto",
        };

        private static bool _checked;
        private static bool _present;

        public static bool IsPresent
        {
            get
            {
                if (_checked) return _present;
                _checked = true;

                string how;
                if (FoundAssembly(out how)) _present = true;
                else if (FoundFile(out how)) _present = true;
                else { _present = false; how = "見つからず"; }

                Plugin.Log.LogInfo("日本語化 MOD の判定: " + (_present ? "あり" : "なし") + "（" + how + "）");
                return _present;
            }
        }

        private static bool FoundAssembly(out string how)
        {
            how = null;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var name = asm.GetName().Name;
                    foreach (var marker in Markers)
                    {
                        if (!string.Equals(name, marker, StringComparison.OrdinalIgnoreCase)) continue;
                        how = "読み込み済み " + name;
                        return true;
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("読み込み済みアセンブリの確認に失敗: " + e.Message);
            }
            return false;
        }

        private static bool FoundFile(out string how)
        {
            how = null;
            try
            {
                var dir = Paths.PluginPath;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;

                foreach (var marker in Markers)
                {
                    if (Directory.GetFiles(dir, marker + ".dll", SearchOption.AllDirectories).Length == 0) continue;
                    how = marker + ".dll";
                    return true;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("plugins フォルダの確認に失敗: " + e.Message);
            }
            return false;
        }
    }
}
