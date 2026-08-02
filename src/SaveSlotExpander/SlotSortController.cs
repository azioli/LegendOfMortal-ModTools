using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// 並び順を切り替えるキーを見張る。
    ///
    /// セーブ／ロード画面が開いているときだけ反応する。
    /// 閉じているときに押せても並びが変わったことが見えず、
    /// 二度押しで元に戻してしまうため。
    /// </summary>
    internal class SlotSortController : MonoBehaviour
    {
        private Key _hotkey = Key.F3;

        private void Awake()
        {
            if (!Enum.TryParse(Plugin.SortToggleHotkey.Value, true, out _hotkey))
            {
                Plugin.Log.LogWarning("SortToggleHotkey '" + Plugin.SortToggleHotkey.Value
                                      + "' を解釈できません。F3 を使います。");
                _hotkey = Key.F3;
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (!keyboard[_hotkey].wasPressedThisFrame) return;

            if (CommentEditor.IsOpen) return;          // コメント入力中は無視
            if (!SlotSorter.AnyPanelOpen()) return;    // 一覧が出ていないときは何もしない

            Plugin.SortMode.Value = Plugin.SortMode.Value == SlotSortMode.RecentFirst
                ? SlotSortMode.Default
                : SlotSortMode.RecentFirst;

            SlotSorter.ReapplyToOpenPanels();
            Plugin.Log.LogInfo("並び順を切り替え: " + Plugin.SortMode.Value);
        }
    }
}
