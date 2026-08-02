using System;
using System.Collections.Generic;

namespace LOM.SaveSlotExpander
{
    /// <summary>並べ替えの判断に必要な、スロット 1 件ぶんの情報。</summary>
    internal struct SlotKey
    {
        public string Slot;      // "001" など
        public bool HasData;
        public long TimeTick;    // セーブした日時
    }

    /// <summary>
    /// 並び順を決める規則そのもの。
    ///
    /// ゲームにも Unity にも依存しないので、ゲーム抜きで検証できる。
    /// 画面の見え方を左右する規則なので、思い込みで書かずにテストで固定する。
    /// </summary>
    internal static class SlotOrder
    {
        /// <summary>
        /// 並べ替えた結果を、元の配列に対する添字の並びとして返す。
        ///
        /// recentFirst が偽ならスロット番号の昇順。
        /// 真なら「セーブ済みを日時の新しい順 → 空き枠を番号順」。
        /// emptySlotFirst が真の場合はさらに、先頭へ空き枠を 1 つだけ繰り上げる
        /// （セーブ画面で新規セーブ用の枠を一番上に出すため）。
        /// </summary>
        public static int[] Resolve(SlotKey[] items, bool recentFirst, bool emptySlotFirst)
        {
            if (items == null || items.Length == 0) return new int[0];

            var index = new List<int>(items.Length);
            for (int i = 0; i < items.Length; i++) index.Add(i);

            if (!recentFirst)
            {
                index.Sort((a, b) => string.CompareOrdinal(items[a].Slot, items[b].Slot));
                return index.ToArray();
            }

            var saved = new List<int>();
            var empty = new List<int>();
            foreach (var i in index)
            {
                if (items[i].HasData) saved.Add(i);
                else empty.Add(i);
            }

            // 日時が同じときは番号順にして、並びが毎回変わらないようにする
            saved.Sort((a, b) =>
            {
                int byTime = items[b].TimeTick.CompareTo(items[a].TimeTick);
                return byTime != 0 ? byTime : string.CompareOrdinal(items[a].Slot, items[b].Slot);
            });
            empty.Sort((a, b) => string.CompareOrdinal(items[a].Slot, items[b].Slot));

            var result = new List<int>(items.Length);
            if (emptySlotFirst && empty.Count > 0)
            {
                result.Add(empty[0]);
                empty.RemoveAt(0);
            }
            result.AddRange(saved);
            result.AddRange(empty);
            return result.ToArray();
        }
    }
}
