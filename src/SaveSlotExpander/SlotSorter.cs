using System;
using System.Reflection;
using HarmonyLib;
using Mortal.Core;
using UnityEngine;

namespace LOM.SaveSlotExpander
{
    /// <summary>スロット一覧の並び順。</summary>
    public enum SlotSortMode
    {
        /// <summary>スロット番号の順（ゲーム本来の並び）。</summary>
        Default,

        /// <summary>セーブした日時の新しい順。</summary>
        RecentFirst,
    }

    /// <summary>
    /// セーブ／ロード画面のスロットを並べ替える。
    ///
    /// 動かすのは画面上の並び順だけで、スロット番号とセーブデータの対応は
    /// 一切変えない。番号 017 のセーブは並べ替えても 017 のまま。
    ///
    /// 並び順は行の兄弟順で決まるので SetSiblingIndex で入れ替える。
    /// 併せてゲーム側が持つスロット配列も同じ順に並べ替え、
    /// ゲーム本来の SetButtonNavigation を呼び直す。
    /// こうするとカーソルの上下移動が見た目の並びと一致する。
    ///
    /// 並べる規則そのものは SlotOrder にあり、そちらでテストしている。
    /// </summary>
    internal static class SlotSorter
    {
        private static readonly MethodInfo _saveNav =
            AccessTools.Method(typeof(SaveGamePanel), "SetButtonNavigation");

        private static readonly MethodInfo _loadNav =
            AccessTools.Method(typeof(LoadGamePanel), "SetButtonNavigation");

        // ------------------------------------------------------------------

        public static void Apply(SaveGamePanel panel)
        {
            if (panel == null) return;

            var slots = SlotFields.SaveGamePanelSlots(panel);
            if (slots == null || slots.Length < 2) return;

            var keys = new SlotKey[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (s == null) return;   // 想定外。触らずに諦める
                var data = SlotFields.SaveSlotData(s);
                keys[i] = new SlotKey
                {
                    Slot = SlotFields.SaveSlotName(s),
                    HasData = data != null,
                    TimeTick = data != null ? data.TimeTick : 0L,
                };
            }

            // セーブ画面は先頭を新規セーブ用の空き枠にする
            var order = SlotOrder.Resolve(keys, RecentFirst, emptySlotFirst: true);

            var sorted = new SaveSlotPanel[slots.Length];
            for (int i = 0; i < order.Length; i++) sorted[i] = slots[order[i]];

            ApplyOrder(sorted, panel);
            SlotFields.SaveGamePanelSlots(panel) = sorted;
            Invoke(_saveNav, panel);
        }

        public static void Apply(LoadGamePanel panel)
        {
            if (panel == null) return;

            var slots = SlotFields.LoadGamePanelSlots(panel);
            if (slots == null || slots.Length < 2) return;

            var keys = new SlotKey[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (s == null) return;
                var data = SlotFields.LoadSlotData(s);
                keys[i] = new SlotKey
                {
                    Slot = SlotFields.LoadSlotName(s),
                    HasData = data != null,
                    TimeTick = data != null ? data.TimeTick : 0L,
                };
            }

            // ロード画面は先頭を最後にセーブした枠にする
            var order = SlotOrder.Resolve(keys, RecentFirst, emptySlotFirst: false);

            var sorted = new LoadSlotPanel[slots.Length];
            for (int i = 0; i < order.Length; i++) sorted[i] = slots[order[i]];

            ApplyOrder(sorted, panel);
            SlotFields.LoadGamePanelSlots(panel) = sorted;
            Invoke(_loadNav, panel);
        }

        // ------------------------------------------------------------------

        private static bool RecentFirst =>
            Plugin.EnableSorting.Value && Plugin.SortMode.Value == SlotSortMode.RecentFirst;

        private static void ApplyOrder(Component[] sorted, Component panel)
        {
            Transform container = null;

            for (int i = 0; i < sorted.Length; i++)
            {
                var row = sorted[i] != null ? sorted[i].transform : null;
                if (row == null) continue;
                row.SetSiblingIndex(i);
                if (container == null) container = row.parent;
            }

            // 末尾の余白は必ず最後に残す
            ListBottomSpacer.KeepLast(container);
        }

        private static void Invoke(MethodInfo method, object instance)
        {
            if (method == null) return;
            try { method.Invoke(instance, null); }
            catch (Exception e) { Plugin.Log.LogWarning("カーソル移動の再設定に失敗: " + e.Message); }
        }

        // ------------------------------------------------------------------

        /// <summary>開いている一覧に現在の並び順を適用し直す。</summary>
        public static void ReapplyToOpenPanels()
        {
            foreach (var p in UnityEngine.Object.FindObjectsOfType<SaveGamePanel>()) Apply(p);
            foreach (var p in UnityEngine.Object.FindObjectsOfType<LoadGamePanel>()) Apply(p);
        }

        /// <summary>一覧が開かれているか。</summary>
        public static bool AnyPanelOpen()
        {
            return UnityEngine.Object.FindObjectsOfType<SaveGamePanel>().Length > 0
                   || UnityEngine.Object.FindObjectsOfType<LoadGamePanel>().Length > 0;
        }
    }
}
