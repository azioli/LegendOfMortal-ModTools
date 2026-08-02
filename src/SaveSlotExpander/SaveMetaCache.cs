using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Mortal.Core;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// スロット一覧の表示に必要な情報だけを保持するキャッシュ。
    ///
    /// ゲーム本来の一覧表示は、スロットごとに BinaryFormatter で
    /// 60KB 超のセーブ本体を丸ごと復元している。20 スロットなら実用範囲だが、
    /// 数百スロットに増やすと画面を開くたびに数秒固まるため、
    /// 表示に必要な項目だけを抜き出してディスクにキャッシュする。
    /// キャッシュは更新時刻とサイズで検証するので、
    /// ゲーム外でセーブを差し替えても自動的に読み直される。
    /// </summary>
    internal static class SaveMetaCache
    {
        private const string FileName = "SaveSlotExpander_meta.txt";
        private const string FormatHeader = "# LOM Save Slot Expander meta cache v1 (消しても自動で作り直されます)";

        private static readonly Dictionary<string, SlotMeta> _cache =
            new Dictionary<string, SlotMeta>(StringComparer.Ordinal);

        private static bool _loaded;
        private static bool _dirty;
        private static bool _reentrant;

        /// <summary>一覧表示中のみ 0 より大きい。この間だけ GetSaveData がスタブを返す。</summary>
        internal static int MetaModeDepth;

        internal static bool MetaModeActive => Plugin.EnableMetaCache.Value && MetaModeDepth > 0 && !_reentrant;

        internal static bool IsDirty => _dirty;

        internal static void EnterMetaMode() => MetaModeDepth++;

        internal static void ExitMetaMode()
        {
            if (MetaModeDepth > 0) MetaModeDepth--;
        }

        /// <summary>
        /// 一覧表示用の軽量な GameSave を返す。セーブが存在しなければ null。
        /// 表示と分岐に使われるフィールドだけを埋めてあり、実際のロードは
        /// ゲーム本来の経路がディスクから読み直すため影響しない。
        /// </summary>
        public static GameSave GetStub(string slot)
        {
            var meta = GetMeta(slot);
            if (meta == null) return null;

            return new GameSave
            {
                TimeTick = meta.TimeTick,
                IsDemo = meta.IsDemo,
                NewGamePlus = meta.NewGamePlus,
                CurrentYear = meta.CurrentYear,
                CurrentMonth = meta.CurrentMonth,
                CurrentStage = (MonthStageType)meta.CurrentStage,
            };
        }

        private static SlotMeta GetMeta(string slot)
        {
            if (string.IsNullOrEmpty(slot)) return null;
            EnsureLoaded();

            string file = SavePaths.SaveFile(slot);
            if (file == null || !File.Exists(file))
            {
                // 「データなし」は誤ると危険なので、ゲーム本体に確認してから確定させる。
                // 実在するセーブを空き枠と誤表示すると、そのスロットをクリックしたときに
                // ゲームが NewGameData() を走らせて実ファイルを上書きしてしまう。
                // 空きスロットなら本体側も File.Exists 1 回で null を返すだけなので、
                // 確認の costs はごくわずか。
                var actual = ReadRealSave(slot);
                if (actual == null)
                {
                    if (_cache.Remove(slot)) _dirty = true;
                    return null;
                }

                // 本体はデータありと答えた ＝ こちらの見ているパスが実態とずれている。
                // 検証に使える更新時刻とサイズが得られないためキャッシュはせず、
                // 毎回本体に読ませる（遅いが、消えるよりはよい）。
                WarnPathMismatch(slot, file);
                return FromSave(slot, actual, 0L, 0L);
            }

            var info = new FileInfo(file);
            long ticks = info.LastWriteTimeUtc.Ticks;
            long size = info.Length;

            SlotMeta cached;
            if (_cache.TryGetValue(slot, out cached) && cached.FileTicks == ticks && cached.FileSize == size)
                return cached;

            var save = ReadRealSave(slot);
            if (save == null)
            {
                if (_cache.Remove(slot)) _dirty = true;
                return null;
            }

            var meta = FromSave(slot, save, ticks, size);
            _cache[slot] = meta;
            _dirty = true;
            return meta;
        }

        private static SlotMeta FromSave(string slot, GameSave save, long ticks, long size)
        {
            return new SlotMeta
            {
                Slot = slot,
                FileTicks = ticks,
                FileSize = size,
                TimeTick = save.TimeTick,
                IsDemo = save.IsDemo,
                NewGamePlus = save.NewGamePlus,
                CurrentYear = save.CurrentYear,
                CurrentMonth = save.CurrentMonth,
                CurrentStage = (int)save.CurrentStage,
            };
        }

        private static bool _mismatchWarned;

        private static void WarnPathMismatch(string slot, string expected)
        {
            if (_mismatchWarned) return;
            _mismatchWarned = true;

            Plugin.Log.LogWarning(
                "セーブファイルの場所が想定と異なります（スロット " + slot + " / 想定 " + expected + "）。" +
                "ゲームの更新でファイルの置き方が変わった可能性があります。" +
                "表示は正しく保たれますが、一覧を開く速度が落ちます。");
        }

        /// <summary>本 MOD のフックを一時的に無効化して、実データを読む。</summary>
        private static GameSave ReadRealSave(string slot)
        {
            _reentrant = true;
            try
            {
                return SaveSystem.Instance.GetSaveData(slot);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("スロット " + slot + " のメタ情報取得に失敗: " + e.Message);
                return null;
            }
            finally
            {
                _reentrant = false;
            }
        }

        public static void Invalidate(string slot)
        {
            if (string.IsNullOrEmpty(slot)) return;
            if (_cache.Remove(slot)) _dirty = true;
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;

            var path = SavePaths.SideFile(FileName);
            if (path == null) return;   // セーブフォルダがまだ判らない。次回また試す。
            _loaded = true;

            try
            {
                if (!File.Exists(path)) return;

                foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    var meta = SlotMeta.Decode(line);
                    if (meta != null) _cache[meta.Slot] = meta;
                }
                Plugin.Log.LogInfo("メタ情報キャッシュを読み込み: " + _cache.Count + " 件");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("メタ情報キャッシュの読み込みに失敗（作り直します）: " + e.Message);
                _cache.Clear();
            }
        }

        public static void Flush()
        {
            if (!_dirty) return;
            try
            {
                var path = SavePaths.SideFile(FileName);
                if (path == null) return;

                var sb = new StringBuilder();
                sb.Append(FormatHeader).Append("\r\n");
                foreach (var meta in _cache.Values) sb.Append(meta.Encode()).Append("\r\n");

                SavePaths.WriteAtomic(path, sb.ToString());
                _dirty = false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("メタ情報キャッシュの保存に失敗: " + e.Message);
            }
        }
    }
}
