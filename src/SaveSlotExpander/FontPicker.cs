using System;
using UnityEngine;
using UnityEngine.UI;

namespace LOM.SaveSlotExpander
{
    /// <summary>コメントにどのフォントを使うか。</summary>
    public enum CommentFontMode
    {
        /// <summary>日本語化 MOD が入っていれば日本語フォント、無ければゲームのフォント。</summary>
        Auto,

        /// <summary>常に日本語フォントを使う。</summary>
        Japanese,

        /// <summary>常にゲームのフォントを使う（描けない文字があるときだけ切り替える）。</summary>
        GameFont,
    }

    /// <summary>
    /// コメントの描画に使うフォントを選ぶ。
    ///
    /// 本作は中国語圏のゲームなので、UI のフォントをそのまま使うと二つ問題が出る。
    ///
    /// 1. 日本語専用の字形が無く欠字になる。「姉」は日本語用の字形で、
    ///    中国語では「姊」「姐」を使うため収録されていないことがある。
    /// 2. 収録されていても字形が中国語のものになる。とくに読点「、」は
    ///    中国語では中央寄せ、日本語では左下寄せで、見た目がはっきり違う。
    ///
    /// 2 は Unicode 上は同じ文字なので Font.HasCharacter では判定できない。
    /// 「描けないときだけ切り替える」方式では、行ごとに中国語字形と日本語字形が
    /// 混ざってしまう。そのためコメントには最初から日本語フォントを充てる。
    /// </summary>
    internal static class FontPicker
    {
        /// <summary>日本語フォントかどうかを判定するための文字（中国語フォントに無いことが多い字形）。</summary>
        private const string JapaneseProbe = "あアー姉図単沢";

        /// <summary>
        /// 読み込み済みフォントから日本語フォントを探すときの手掛かり。前から順に探す。
        /// 日本語化 MOD が用意したフォントが最優先。ゲームの雰囲気に合わせて作られており、
        /// 日本語の字形も正しいため。
        /// </summary>
        private static readonly string[] JapaneseFontHints =
        {
            "LOM_JP_UI", "LOM_JP", "NotoSerifJP", "Noto Serif JP", "NotoSansJP", "Noto Sans JP",
        };

        private static Font _fallback;      // 直近で見つかった代替フォント
        private static Font _osFont;
        private static bool _osTried;

        private static Font _commentFont;
        private static bool _commentFontResolved;

        /// <summary>
        /// text をすべて描けるフォントを返す。preferred で足りるならそれをそのまま返すので、
        /// 通常はゲーム本来の見た目が保たれ、欠字になるときだけ別フォントへ落ちる。
        /// </summary>
        public static Font For(string text, Font preferred)
        {
            if (CanRender(preferred, text)) return preferred;

            // 直近に使えたフォントを先に試す（毎回の全走査を避ける）
            if (CanRender(_fallback, text)) return _fallback;

            var named = FindByName(Plugin.CommentFontName.Value);
            if (CanRender(named, text)) return Remember(named);

            foreach (var font in Resources.FindObjectsOfTypeAll<Font>())
                if (CanRender(font, text)) return Remember(font);

            var os = OsFont();
            if (CanRender(os, text)) return Remember(os);

            Plugin.Log.LogWarning("この文字列を描けるフォントが見つかりませんでした（欠字が出ます）: " + text);
            return preferred ?? os;
        }

        /// <summary>
        /// コメントに使うフォント。行ごとに変わらないよう、まず日本語フォントを 1 つ決めてから
        /// それで足りるか確かめる。足りなければ従来どおり描けるフォントを探す。
        /// </summary>
        public static Font ForComment(string text, Font baseFont)
        {
            if (!UseJapaneseFont()) return For(text, baseFont);

            var japanese = CommentFont(baseFont);
            if (CanRender(japanese, text)) return japanese;

            return For(text, japanese ?? baseFont);
        }

        /// <summary>入力欄用のフォント。コメント本体と揃える。</summary>
        public static Font JapaneseCapable(Font preferred)
        {
            if (!UseJapaneseFont()) return For(JapaneseProbe, preferred);

            var japanese = CommentFont(preferred);
            if (CanRender(japanese, JapaneseProbe)) return japanese;
            return For(JapaneseProbe, preferred);
        }

        /// <summary>
        /// 日本語フォントを充てるべきか。
        ///
        /// 既定の Auto では、日本語化 MOD が入っているときだけ日本語フォントにする。
        /// 中国語圏の利用者にとっては、ゲーム本来のフォントの字形こそが正しいため、
        /// 日本語の字形を押し付けてはいけない。
        /// </summary>
        private static bool UseJapaneseFont()
        {
            switch (Plugin.CommentFontMode.Value)
            {
                case LOM.SaveSlotExpander.CommentFontMode.Japanese: return true;
                case LOM.SaveSlotExpander.CommentFontMode.GameFont: return false;
                default: return JapaneseModDetector.IsPresent;
            }
        }

        /// <summary>
        /// コメント用の日本語フォントを 1 つ決める。設定 → 読み込み済み → OS の順に探す。
        /// 結果は覚えておき、以後は使い回す。
        /// </summary>
        private static Font CommentFont(Font baseFont)
        {
            if (_commentFontResolved) return _commentFont ?? baseFont;
            _commentFontResolved = true;

            // 1. 設定で名前を指定されていればそれを最優先
            var named = FindByName(Plugin.CommentFontName.Value);
            if (named != null)
            {
                _commentFont = named;
                Plugin.Log.LogInfo("コメントのフォント（設定で指定）: " + named.name);
                return _commentFont;
            }

            // 2. 読み込み済みのフォントから日本語フォントらしいものを探す
            foreach (var hint in JapaneseFontHints)
            {
                var found = FindByName(hint);
                if (found == null) continue;
                _commentFont = found;
                Plugin.Log.LogInfo("コメントのフォント: " + found.name);
                return _commentFont;
            }

            // 3. OS から作る
            var os = OsFont();
            if (os != null)
            {
                _commentFont = os;
                Plugin.Log.LogInfo("コメントのフォント（OS から生成）: " + os.name);
                return _commentFont;
            }

            Plugin.Log.LogWarning("日本語フォントが見つかりませんでした。ゲーム本来のフォントを使います"
                                  + "（読点などが中国語の字形になることがあります）。");
            return baseFont;
        }

        public static bool CanRender(Font font, string text)
        {
            if (font == null) return false;
            if (string.IsNullOrEmpty(text)) return true;

            try
            {
                foreach (char c in text)
                {
                    if (c == ' ' || c == '　' || c == '\t' || c == '\n' || c == '\r') continue;
                    if (!font.HasCharacter(c)) return false;
                }
                return true;
            }
            catch (Exception)
            {
                // 動的フォント以外では HasCharacter が使えない場合がある
                return false;
            }
        }

        private static Font Remember(Font font)
        {
            _fallback = font;
            return font;
        }

        private static Font FindByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var font in Resources.FindObjectsOfTypeAll<Font>())
                if (font != null && font.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    return font;
            return null;
        }

        /// <summary>OS にインストールされている日本語フォントから動的フォントを作る。</summary>
        private static Font OsFont()
        {
            if (_osTried) return _osFont;
            _osTried = true;

            try
            {
                _osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Noto Serif JP", "Yu Mincho", "游明朝", "Yu Gothic", "游ゴシック", "Meiryo", "メイリオ", "MS Gothic", "ＭＳ ゴシック" },
                    32);
                if (_osFont != null) Plugin.Log.LogInfo("代替フォントを OS から生成: " + _osFont.name);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("OS フォントの生成に失敗: " + e.Message);
            }
            return _osFont;
        }
    }
}
