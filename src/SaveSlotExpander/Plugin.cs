using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.Mono;
using HarmonyLib;
using UnityEngine;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// 活俠傳（Legend of Mortal）のセーブスロット数を拡張し、
    /// 各スロットにユーザーコメントを付けられるようにする BepInEx プラグイン。
    /// </summary>
    [BepInPlugin(GUID, NAME, VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "lom.jp.saveslotexpander";
        public const string NAME = "LOM Save Slot Expander";
        public const string VERSION = "1.2.0";

        internal static ManualLogSource Log;

        internal static ConfigEntry<int> SlotCount;
        internal static ConfigEntry<bool> EnableMetaCache;

        internal static ConfigEntry<bool> EnableComments;
        internal static ConfigEntry<string> CommentHotkey;
        internal static ConfigEntry<string> CommentLabelFormat;
        internal static ConfigEntry<int> CommentMaxLength;
        internal static ConfigEntry<bool> DeleteCommentWithSave;

        internal static ConfigEntry<int> CommentFontSize;
        internal static ConfigEntry<float> CommentOffsetX;
        internal static ConfigEntry<float> CommentOffsetY;
        internal static ConfigEntry<float> CommentWidth;
        internal static ConfigEntry<int> CommentMaxLines;
        internal static ConfigEntry<int> CommentMinFontSize;
        internal static ConfigEntry<float> CommentBottomPadding;
        internal static ConfigEntry<string> CommentFontName;
        internal static ConfigEntry<CommentFontMode> CommentFontMode;

        internal static ConfigEntry<bool> EnableSorting;
        internal static ConfigEntry<SlotSortMode> SortMode;
        internal static ConfigEntry<string> SortToggleHotkey;

        private void Awake()
        {
            Log = Logger;

            SlotCount = Config.Bind(
                "1.General", "SlotCount", 100,
                new ConfigDescription(
                    "セーブ／ロード画面に表示するスロット数。ゲーム標準は 20。ファイル名が Save_001〜Save_999 のため最大 999。"
                    + "（ゲーム本体のカーソル移動処理が 2 スロット以上を前提としているため、最小は 2）",
                    new AcceptableValueRange<int>(2, 999)));

            EnableMetaCache = Config.Bind(
                "1.General", "EnableMetaCache", true,
                "有効にすると、スロット一覧の表示にセーブ本体ではなく軽量なメタ情報キャッシュを使う。" +
                "スロット数を増やした際の画面を開く速度が劇的に改善するため、通常は有効のままにすること。");

            EnableComments = Config.Bind(
                "2.Comment", "EnableComments", false,
                "各セーブスロットにコメントを付ける機能を有効にする。");

            CommentHotkey = Config.Bind(
                "2.Comment", "CommentHotkey", "F2",
                "コメント編集を開くキー。UnityEngine.InputSystem.Key の名前で指定する（例: F2, F4, Backquote, Insert）。");

            CommentLabelFormat = Config.Bind(
                "2.Comment", "CommentLabelFormat", "【{0}】",
                "コメントの表示書式。{0} がコメント本文に置き換わる。");

            CommentMaxLength = Config.Bind(
                "2.Comment", "CommentMaxLength", 40,
                new ConfigDescription("コメントの最大文字数。", new AcceptableValueRange<int>(1, 200)));

            DeleteCommentWithSave = Config.Bind(
                "2.Comment", "DeleteCommentWithSave", true,
                "セーブデータを削除したときに、そのスロットのコメントも一緒に削除する。");

            CommentFontSize = Config.Bind(
                "3.CommentAppearance", "CommentFontSize", 0,
                new ConfigDescription(
                    "コメントの文字サイズ。0 なら複製元（日時表示）と同じ大きさを使う。",
                    new AcceptableValueRange<int>(0, 120)));

            CommentOffsetX = Config.Bind(
                "3.CommentAppearance", "CommentOffsetX", 0f,
                "コメント表示位置の横方向の微調整（ピクセル）。右が正。");

            CommentOffsetY = Config.Bind(
                "3.CommentAppearance", "CommentOffsetY", 0f,
                "コメント表示位置の縦方向の微調整（ピクセル）。上が正。" +
                "既定では日時表示の 1 行下に置かれるので、そこからのずれを指定する。");

            CommentWidth = Config.Bind(
                "3.CommentAppearance", "CommentWidth", 0f,
                "コメントを折り返す幅（ピクセル）。0 なら見出し（第○年○月○旬）の枠に合わせる。" +
                "自動では折り返し位置が合わない場合に、実際の幅を直接指定する。" +
                "起動時のログに実測値が出るので参考にすること。");

            CommentMaxLines = Config.Bind(
                "3.CommentAppearance", "CommentMaxLines", 1,
                new ConfigDescription(
                    "コメントに使う行数。スロットとスロットの間に空いているのは 1 行分ほどなので、"
                    + "2 以上にすると下のスロットに重なる。長いコメントはこの行数に収まるよう自動で縮む。",
                    new AcceptableValueRange<int>(1, 5)));

            CommentMinFontSize = Config.Bind(
                "3.CommentAppearance", "CommentMinFontSize", 12,
                new ConfigDescription(
                    "コメントを縮めるときの下限の文字サイズ。これより小さくはならず、収まらない分は切れる。",
                    new AcceptableValueRange<int>(6, 60)));

            CommentBottomPadding = Config.Bind(
                "3.CommentAppearance", "CommentBottomPadding", 0f,
                "一覧の末尾に足す余白（ピクセル）。0 なら行の高さの半分。" +
                "最後のスロットのコメントは、これが無いと一覧の外へ出て見えなくなる。");

            CommentFontMode = Config.Bind(
                "3.CommentAppearance", "CommentFontMode", LOM.SaveSlotExpander.CommentFontMode.Auto,
                "コメントに使うフォントの選び方。" +
                "Auto は日本語化 MOD が入っていれば日本語フォント、無ければゲームのフォント。" +
                "Japanese は常に日本語フォント、GameFont は常にゲームのフォント。" +
                "日本語でプレイしている場合、ゲームのフォントのままだと読点「、」が中央寄せになるなど" +
                "字形が中国語のものになる。");

            CommentFontName = Config.Bind(
                "3.CommentAppearance", "CommentFontName", "",
                "コメントに使うフォント名（部分一致）。空なら自動で日本語フォントを探す。" +
                "使われたフォント名は起動時のログに出るので、変えたいときの手掛かりにできる。");

            EnableSorting = Config.Bind(
                "4.Sort", "EnableSorting", false,
                "並べ替え機能と切り替えキーを有効にする。無効なら常にゲーム本来のスロット番号順になる。");

            SortMode = Config.Bind(
                "4.Sort", "SortMode", SlotSortMode.Default,
                "スロット一覧の並び順。Default はスロット番号順（ゲーム本来の並び）、" +
                "RecentFirst はセーブした日時の新しい順。" +
                "ロード画面は先頭が最後にセーブした枠、セーブ画面は先頭が新規セーブ用の空き枠になる。" +
                "ゲーム中に切り替えるとここへ保存される。");

            SortToggleHotkey = Config.Bind(
                "4.Sort", "SortToggleHotkey", "F3",
                "並び順を切り替えるキー。セーブ／ロード画面を開いているときだけ効く。" +
                "UnityEngine.InputSystem.Key の名前で指定する（例: F3, F5, Tab）。");

            try
            {
                new Harmony(GUID).PatchAll(typeof(Plugin).Assembly);
            }
            catch (Exception e)
            {
                Log.LogError("Harmony パッチの適用に失敗: " + e);
                return;
            }

            var go = new GameObject("LOM_SaveSlotExpander_Runtime");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<ModRuntime>();
            if (EnableSorting.Value) go.AddComponent<SlotSortController>();
            if (EnableComments.Value) go.AddComponent<CommentEditor>();

            Log.LogInfo(NAME + " " + VERSION + " 読み込み完了 (SlotCount=" + SlotCount.Value
                        + ", MetaCache=" + EnableMetaCache.Value
                        + ", Comments=" + EnableComments.Value
                        + ", Sorting=" + EnableSorting.Value + ")");
        }
    }
}
