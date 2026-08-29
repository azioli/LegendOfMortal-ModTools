using System;
using System.Collections;
using System.Reflection;
using Mortal.Core;

namespace LOM_PictureGallery
{
    /// <summary>
    /// 既読テキストから余談イラストを遡って解放する。
    ///
    /// ゲームは絵を見たかどうかを記録しないが、台詞を読んだかどうかは
    /// ReadStorySystem がアカウント単位で全プレイ通算で覚えている。
    /// 絵の呼び出し位置のすぐ隣にある台詞が既読なら、その絵も画面に出ていたはず
    /// ——という対応表が AnchorTable。ここではそれを突き合わせるだけ。
    ///
    /// 既読データには一切書き込まない（読むだけ）。
    /// 解放のために既読を捏造すると本体のスキップ許可判定まで巻き添えになる。
    /// </summary>
    internal static class AnchorUnlock
    {
        internal struct Result
        {
            internal bool Ok;
            internal string Error;
            internal int Added;        // 今回新しく開いた枚数
            internal int Matched;      // アンカーが既読だった枚数（既に開いていた分を含む）
            internal int ReadKeys;     // 既読テキストの総数
            internal int LooseAdded;   // うち Loose 表で開いた枚数
        }

        private static readonly FieldInfo DictField =
            typeof(ReadStorySystem).GetField("_dicStoryIndex",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        /// <summary>既読テキストの実体。実装が変わっても壊れないよう非ジェネリックで扱う。</summary>
        private static IDictionary GetReadDict()
        {
            var sys = ReadStorySystem.Instance;
            if (sys == null || DictField == null) return null;
            return DictField.GetValue(sys) as IDictionary;
        }

        internal static Result Run(bool includeLoose)
        {
            var r = new Result();

            IDictionary dict;
            try
            {
                dict = GetReadDict();
            }
            catch (Exception e)
            {
                r.Error = "读取已读文本记录时发生异常：" + e.Message;
                return r;
            }

            if (dict == null)
            {
                r.Error = ReadStorySystem.Instance == null
                    ? "已读文本记录尚未加载。\n请先进入标题画面，再按解锁键。"
                    : "已读文本记录的数据结构可能已经改变。\n请检查 LogOutput.log。";
                return r;
            }

            r.ReadKeys = dict.Count;

            r.Added += Apply(dict, AnchorTable.Strict, ref r.Matched);
            if (includeLoose)
            {
                int before = r.Added;
                r.Added += Apply(dict, AnchorTable.Loose, ref r.Matched);
                r.LooseAdded = r.Added - before;
            }

            SeenStore.Flush();
            r.Ok = true;
            return r;
        }

        /// <summary>表の各行は { picキー, アンカーID, アンカーID, ... }。1つでも既読なら開ける。</summary>
        private static int Apply(IDictionary read, string[][] table, ref int matched)
        {
            int added = 0;
            foreach (var row in table)
            {
                if (row == null || row.Length < 2) continue;
                var key = row[0];

                bool hit = false;
                for (int i = 1; i < row.Length; i++)
                {
                    if (read.Contains(row[i])) { hit = true; break; }
                }
                if (!hit) continue;

                matched++;
                if (SeenStore.RecordAnchor(key)) added++;
            }
            return added;
        }

        /// <summary>表が対象にできている枚数（説明表示用）。</summary>
        internal static int Coverage(bool includeLoose)
        {
            return AnchorTable.Strict.Length + (includeLoose ? AnchorTable.Loose.Length : 0);
        }
    }
}
