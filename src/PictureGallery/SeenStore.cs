using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;

namespace LOM_PictureGallery
{
    /// <summary>
    /// 閲覧済み余談イラストのキー集合。
    /// ゲーム側に閲覧履歴を持つ器が無いので独自ファイルに貯める。
    /// セーブスロットとは無関係のアカウント単位（既読データと同じ扱い）。
    ///
    /// 根拠を2種類に分けて持つ:
    ///   実測 … ゲーム中に実際に画面へ出たもの（ShowPicture フック）。確実。
    ///   推定 … 既読の台詞IDから遡って開けたもの（AnchorUnlock）。取り消せる。
    /// 推定で開いた絵を後から実際に見たら実測へ昇格する。
    /// </summary>
    internal static class SeenStore
    {
        private const string AnchorMark = "anchor";

        private static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> Anchored = new HashSet<string>(StringComparer.Ordinal);
        private static string _path;
        private static ManualLogSource _log;
        private static bool _dirty;

        /// <summary>実測 + 推定の合計。</summary>
        internal static int Count { get { return Seen.Count + Anchored.Count; } }
        internal static int RealCount { get { return Seen.Count; } }
        internal static int AnchoredCount { get { return Anchored.Count; } }

        internal static void Init(string path, ManualLogSource log)
        {
            _path = path;
            _log = log;
            Load();
        }

        internal static bool Has(string key)
        {
            return Seen.Contains(key) || Anchored.Contains(key);
        }

        /// <summary>既読から推定して開けた絵かどうか（表示の出し分け用）。</summary>
        internal static bool IsAnchored(string key)
        {
            return Anchored.Contains(key);
        }

        /// <summary>lua の実引数は接頭辞なしなので、ここで pic_ を補う。</summary>
        private static string Normalize(string rawKey)
        {
            if (string.IsNullOrEmpty(rawKey)) return null;
            return rawKey.StartsWith("pic_", StringComparison.Ordinal) ? rawKey : "pic_" + rawKey;
        }

        /// <summary>実測。推定で開いていた場合はそちらを消して昇格させる。</summary>
        internal static void Record(string rawKey)
        {
            var key = Normalize(rawKey);
            if (key == null) return;
            if (Anchored.Remove(key)) _dirty = true;
            if (Seen.Add(key)) _dirty = true;
        }

        /// <summary>推定。実測済みなら何もしない（格下げしない）。</summary>
        internal static bool RecordAnchor(string rawKey)
        {
            var key = Normalize(rawKey);
            if (key == null || Seen.Contains(key)) return false;
            if (!Anchored.Add(key)) return false;
            _dirty = true;
            return true;
        }

        /// <summary>推定で開けた分だけを取り消す。実測は残る。</summary>
        internal static int ClearAnchored()
        {
            int n = Anchored.Count;
            if (n == 0) return 0;
            Anchored.Clear();
            _dirty = true;
            Flush();
            return n;
        }

        internal static void MarkAll()
        {
            foreach (var k in PictureList.Keys)
                if (!Anchored.Contains(k) && Seen.Add(k)) _dirty = true;
            Flush();
        }

        internal static void Clear()
        {
            if (Seen.Count == 0 && Anchored.Count == 0) return;
            Seen.Clear();
            Anchored.Clear();
            _dirty = true;
            Flush();
        }

        private static void Load()
        {
            try
            {
                if (!File.Exists(_path)) return;
                foreach (var line in File.ReadAllLines(_path))
                {
                    var s = line.Trim();
                    if (s.Length == 0 || s[0] == '#') continue;

                    // 「キー <TAB> anchor」= 推定。旧形式（キーのみ）は実測として読む。
                    var tab = s.IndexOf('\t');
                    if (tab < 0) { Seen.Add(s); continue; }

                    var key = s.Substring(0, tab).Trim();
                    var mark = s.Substring(tab + 1).Trim();
                    if (key.Length == 0) continue;
                    if (mark == AnchorMark) Anchored.Add(key);
                    else Seen.Add(key);
                }
                Anchored.ExceptWith(Seen);
                _log.LogInfo("已加载插画阅览记录：实际阅览 " + Seen.Count + " 张 / 推断解锁 " + Anchored.Count + " 张。");
            }
            catch (Exception e)
            {
                _log.LogWarning("插画阅览记录读取失败：" + e.Message);
            }
        }

        /// <summary>変更があるときだけ書く。破損を避けるため一時ファイル経由で差し替える。</summary>
        internal static void Flush()
        {
            if (!_dirty) return;
            try
            {
                var dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                var tmp = _path + ".tmp";
                var lines = new List<string>(Seen.Count + Anchored.Count + 2);
                lines.Add("# LOM Picture Gallery / 已阅余谈插画");
                lines.Add("# 行尾带有 <TAB>anchor 的项目由已读文本推断解锁，可以撤销");

                var real = new List<string>(Seen);
                real.Sort(StringComparer.Ordinal);
                lines.AddRange(real);

                var est = new List<string>(Anchored);
                est.Sort(StringComparer.Ordinal);
                foreach (var k in est) lines.Add(k + "\t" + AnchorMark);

                File.WriteAllLines(tmp, lines.ToArray());

                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
                _dirty = false;
            }
            catch (Exception e)
            {
                _log.LogWarning("插画阅览记录保存失败：" + e.Message);
            }
        }
    }
}
