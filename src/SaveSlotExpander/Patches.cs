using System;
using System.Reflection;
using HarmonyLib;
using Mortal.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// スロットの private フィールドへの参照をまとめる。
    /// </summary>
    internal static class SlotFields
    {
        internal static readonly AccessTools.FieldRef<SaveGamePanel, int> SaveGamePanelCount =
            AccessTools.FieldRefAccess<SaveGamePanel, int>("_slotCount");

        internal static readonly AccessTools.FieldRef<LoadGamePanel, int> LoadGamePanelCount =
            AccessTools.FieldRefAccess<LoadGamePanel, int>("_slotCount");

        internal static readonly AccessTools.FieldRef<SaveGamePanel, SaveSlotPanel[]> SaveGamePanelSlots =
            AccessTools.FieldRefAccess<SaveGamePanel, SaveSlotPanel[]>("_saveSlots");

        internal static readonly AccessTools.FieldRef<LoadGamePanel, LoadSlotPanel[]> LoadGamePanelSlots =
            AccessTools.FieldRefAccess<LoadGamePanel, LoadSlotPanel[]>("_saveSlots");

        internal static readonly AccessTools.FieldRef<SaveSlotPanel, GameSave> SaveSlotData =
            AccessTools.FieldRefAccess<SaveSlotPanel, GameSave>("_currentData");

        internal static readonly AccessTools.FieldRef<LoadSlotPanel, GameSave> LoadSlotData =
            AccessTools.FieldRefAccess<LoadSlotPanel, GameSave>("_currentData");

        internal static readonly AccessTools.FieldRef<SaveGamePanel, Transform> SaveGamePanelContainer =
            AccessTools.FieldRefAccess<SaveGamePanel, Transform>("_slotContainer");

        internal static readonly AccessTools.FieldRef<LoadGamePanel, Transform> LoadGamePanelContainer =
            AccessTools.FieldRefAccess<LoadGamePanel, Transform>("_slotContainer");

        internal static readonly AccessTools.FieldRef<SaveSlotPanel, string> SaveSlotName =
            AccessTools.FieldRefAccess<SaveSlotPanel, string>("_slot");

        internal static readonly AccessTools.FieldRef<LoadSlotPanel, string> LoadSlotName =
            AccessTools.FieldRefAccess<LoadSlotPanel, string>("_slot");

        internal static readonly AccessTools.FieldRef<RecentSaveSlotPanel, string> RecentSlotName =
            AccessTools.FieldRefAccess<RecentSaveSlotPanel, string>("_slot");

        internal static readonly AccessTools.FieldRef<SaveSlotPanel, Text[]> SaveSlotTitles =
            AccessTools.FieldRefAccess<SaveSlotPanel, Text[]>("_titleText");

        internal static readonly AccessTools.FieldRef<LoadSlotPanel, Text[]> LoadSlotTitles =
            AccessTools.FieldRefAccess<LoadSlotPanel, Text[]>("_titleText");

        internal static readonly AccessTools.FieldRef<RecentSaveSlotPanel, Text[]> RecentSlotTitles =
            AccessTools.FieldRefAccess<RecentSaveSlotPanel, Text[]>("_titleText");

        internal static readonly AccessTools.FieldRef<SaveSlotPanel, Text[]> SaveSlotTimes =
            AccessTools.FieldRefAccess<SaveSlotPanel, Text[]>("_timeText");

        internal static readonly AccessTools.FieldRef<LoadSlotPanel, Text[]> LoadSlotTimes =
            AccessTools.FieldRefAccess<LoadSlotPanel, Text[]>("_timeText");

        internal static readonly AccessTools.FieldRef<RecentSaveSlotPanel, Text[]> RecentSlotTimes =
            AccessTools.FieldRefAccess<RecentSaveSlotPanel, Text[]>("_timeText");

        /// <summary>スロット用のマウスホバー追跡を（未設置なら）取り付ける。</summary>
        internal static void EnsureHoverTracker(Button button, string slot)
        {
            if (!Plugin.EnableComments.Value || button == null) return;
            var tracker = button.gameObject.GetComponent<SlotHoverTracker>()
                          ?? button.gameObject.AddComponent<SlotHoverTracker>();
            tracker.Slot = slot;
        }
    }

    /// <summary>マウスカーソルが乗っているスロットを覚えておくためのコンポーネント。</summary>
    internal class SlotHoverTracker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string Slot;
        internal static string Hovered;

        public void OnPointerEnter(PointerEventData eventData) => Hovered = Slot;

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Hovered == Slot) Hovered = null;
        }

        private void OnDisable()
        {
            if (Hovered == Slot) Hovered = null;
        }
    }

    // ------------------------------------------------------------------
    // スロット数の拡張
    // ------------------------------------------------------------------

    /// <summary>
    /// セーブ画面のスロット数を差し替える。Awake が CreateSlot を呼ぶ直前に
    /// 値を書き換えるだけで、スロット生成そのものはゲーム本来の処理に任せる。
    /// </summary>
    [HarmonyPatch(typeof(SaveGamePanel), "Awake")]
    internal static class SaveGamePanel_Awake
    {
        private static void Prefix(SaveGamePanel __instance)
        {
            SlotFields.SaveGamePanelCount(__instance) = Plugin.SlotCount.Value;
        }

        // スロット生成後でないと行の高さが分からないので Postfix で足す
        private static void Postfix(SaveGamePanel __instance)
        {
            ListBottomSpacer.Ensure(SlotFields.SaveGamePanelContainer(__instance));
            SlotSorter.Apply(__instance);
        }
    }

    /// <summary>一覧を作り直したあとに並び順を反映する。</summary>
    [HarmonyPatch(typeof(SaveGamePanel), "UpdateSlot")]
    internal static class SaveGamePanel_UpdateSlot
    {
        private static void Postfix(SaveGamePanel __instance) => SlotSorter.Apply(__instance);
    }

    /// <summary>
    /// 並べ替えでカーソル位置がずれるため、開いた直後は改めて先頭を選び直す。
    /// ゲーム側は UpdateSlot より前に選択しており、その時点の先頭とは別物になる。
    /// </summary>
    [HarmonyPatch(typeof(SaveGamePanel), "OnPanelOpen")]
    internal static class SaveGamePanel_OnPanelOpen
    {
        private static void Postfix(SaveGamePanel __instance)
        {
            var slots = SlotFields.SaveGamePanelSlots(__instance);
            if (slots != null && slots.Length > 0 && slots[0] != null) slots[0].SelectButton();
        }
    }

    /// <summary>ロード画面のスロット数を差し替える。</summary>
    [HarmonyPatch(typeof(LoadGamePanel), "Awake")]
    internal static class LoadGamePanel_Awake
    {
        private static void Prefix(LoadGamePanel __instance)
        {
            SlotFields.LoadGamePanelCount(__instance) = Plugin.SlotCount.Value;
        }

        private static void Postfix(LoadGamePanel __instance)
        {
            ListBottomSpacer.Ensure(SlotFields.LoadGamePanelContainer(__instance));
            SlotSorter.Apply(__instance);
        }
    }

    [HarmonyPatch(typeof(LoadGamePanel), "UpdateSlot")]
    internal static class LoadGamePanel_UpdateSlot
    {
        private static void Postfix(LoadGamePanel __instance) => SlotSorter.Apply(__instance);
    }

    // ------------------------------------------------------------------
    // 一覧表示の高速化（メタ情報キャッシュ）
    // ------------------------------------------------------------------

    /// <summary>
    /// 一覧表示中に限り、セーブ本体の復元を軽量スタブに差し替える。
    /// 実際のロード経路（LoadGameData など）は一覧表示中ではないので影響しない。
    ///
    /// SaveSystem には GetSaveData(string) と private な GetSaveData&lt;T&gt;(string) の
    /// 両方があり、引数の型だけでは一意に決まらない。戻り値型まで見て特定する。
    /// </summary>
    [HarmonyPatch]
    internal static class SaveSystem_GetSaveData
    {
        private static MethodBase TargetMethod()
        {
            foreach (var m in AccessTools.GetDeclaredMethods(typeof(SaveSystem)))
            {
                if (m.Name != "GetSaveData") continue;
                if (m.IsGenericMethodDefinition) continue;
                if (m.ReturnType != typeof(GameSave)) continue;

                var ps = m.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType == typeof(string)) return m;
            }
            throw new MissingMethodException("Mortal.Core.SaveSystem", "GetSaveData(string):GameSave");
        }

        private static bool Prefix(string slot, ref GameSave __result)
        {
            if (!SaveMetaCache.MetaModeActive) return true;
            __result = SaveMetaCache.GetStub(slot);
            return false;
        }
    }

    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.SaveGameData), new[] { typeof(string) })]
    internal static class SaveSystem_SaveGameData
    {
        private static void Postfix(string slot) => SaveMetaCache.Invalidate(slot);
    }

    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.NewGameData))]
    internal static class SaveSystem_NewGameData
    {
        private static void Postfix(SaveSystem __instance) => SaveMetaCache.Invalidate(__instance.CurrentSlot);
    }

    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.NewActGameData))]
    internal static class SaveSystem_NewActGameData
    {
        private static void Postfix(SaveSystem __instance) => SaveMetaCache.Invalidate(__instance.CurrentSlot);
    }

    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.DeleteSaveData))]
    internal static class SaveSystem_DeleteSaveData
    {
        private static void Postfix(string slot)
        {
            SaveMetaCache.Invalidate(slot);
            if (Plugin.DeleteCommentWithSave.Value) CommentStore.Remove(slot);
        }
    }

    // ------------------------------------------------------------------
    // 各スロットの表示
    // ------------------------------------------------------------------

    [HarmonyPatch(typeof(SaveSlotPanel), nameof(SaveSlotPanel.Setup))]
    internal static class SaveSlotPanel_Setup
    {
        private static void Prefix() => SaveMetaCache.EnterMetaMode();

        private static void Postfix(SaveSlotPanel __instance)
        {
            string slot = SlotFields.SaveSlotName(__instance);
            CommentLabel.Apply(__instance,
                               SlotFields.SaveSlotTitles(__instance),
                               SlotFields.SaveSlotTimes(__instance),
                               slot, __instance.HasSaveData);
            SlotFields.EnsureHoverTracker(__instance.SlotButton, slot);
        }

        private static void Finalizer() => SaveMetaCache.ExitMetaMode();
    }

    [HarmonyPatch(typeof(LoadSlotPanel), nameof(LoadSlotPanel.Setup))]
    internal static class LoadSlotPanel_Setup
    {
        private static void Prefix() => SaveMetaCache.EnterMetaMode();

        private static void Postfix(LoadSlotPanel __instance)
        {
            string slot = SlotFields.LoadSlotName(__instance);
            CommentLabel.Apply(__instance,
                               SlotFields.LoadSlotTitles(__instance),
                               SlotFields.LoadSlotTimes(__instance),
                               slot, __instance.HasSaveData);
            SlotFields.EnsureHoverTracker(__instance.SlotButton, slot);
        }

        private static void Finalizer() => SaveMetaCache.ExitMetaMode();
    }

    [HarmonyPatch(typeof(RecentSaveSlotPanel), nameof(RecentSaveSlotPanel.Setup))]
    internal static class RecentSaveSlotPanel_Setup
    {
        private static void Prefix() => SaveMetaCache.EnterMetaMode();

        private static void Postfix(RecentSaveSlotPanel __instance)
        {
            string slot = SlotFields.RecentSlotName(__instance);
            CommentLabel.Apply(__instance,
                               SlotFields.RecentSlotTitles(__instance),
                               SlotFields.RecentSlotTimes(__instance),
                               slot, __instance.HasSaveData);
            SlotFields.EnsureHoverTracker(__instance.SlotButton, slot);
        }

        private static void Finalizer() => SaveMetaCache.ExitMetaMode();
    }

    // ------------------------------------------------------------------
    // コメント編集中の誤操作防止
    // ------------------------------------------------------------------

    /// <summary>
    /// コメント入力中は Delete キーが削除確認ダイアログを開かないようにする。
    /// </summary>
    [HarmonyPatch(typeof(LoadGamePanel), nameof(LoadGamePanel.OpenDeletePanel))]
    internal static class LoadGamePanel_OpenDeletePanel
    {
        private static bool Prefix() => !CommentEditor.IsOpen;
    }
}
