using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LOM.SaveSlotExpander
{
    /// <summary>スロット行に追加したコメント表示用ラベルを覚えておくための目印。</summary>
    internal class CommentLabelSet : MonoBehaviour
    {
        public Text[] Labels;
        public Font[] BaseFonts;
    }

    /// <summary>
    /// コメントを専用の Text として表示する。
    ///
    /// 見出し（第○年○月○旬）の Text に継ぎ足すと、その Text の Best Fit が働いて
    /// 日付ごと小さくなってしまう。そこで既存の要素を複製して独立したラベルを作り、
    /// 日時表示の一段下に置く。見出し側には一切触れないので日付の大きさは変わらない。
    ///
    /// 行の見た目には通常/選択中などの状態違いがあり、_timeText が複数の Text を
    /// 持つのはそのため。複製も同じ数だけ作る。
    ///
    /// 行と行の間に空いているのは 1 行分ほどしかないので、枠の高さを
    /// CommentMaxLines 行に固定し、その中に収まるよう文字を縮める。
    /// こうすれば長いコメントでも下のスロットに被らない。
    /// </summary>
    internal static class CommentLabel
    {
        private const string ObjectName = "LOM_SSE_CommentLabel";

        public static void Apply(Component panel, Text[] titles, Text[] times, string slot, bool hasData)
        {
            if (!Plugin.EnableComments.Value || panel == null) return;

            string comment = hasData ? CommentStore.Get(slot) : "";

            var set = panel.GetComponent<CommentLabelSet>();
            if (set == null)
            {
                if (string.IsNullOrEmpty(comment)) return;   // 要らないうちは作らない
                set = Build(panel, times, titles);
                if (set == null) return;
            }

            bool show = !string.IsNullOrEmpty(comment);
            string shown = "";
            if (show)
            {
                try { shown = string.Format(Plugin.CommentLabelFormat.Value, comment); }
                catch (FormatException) { shown = "【" + comment + "】"; }
            }

            for (int i = 0; i < set.Labels.Length; i++)
            {
                var label = set.Labels[i];
                if (label == null) continue;

                if (!show)
                {
                    label.gameObject.SetActive(false);
                    continue;
                }

                label.text = shown;
                // 行ごとに字形が混ざらないよう、コメントには日本語フォントを充てる
                label.font = FontPicker.ForComment(shown, set.BaseFonts[i]);
                label.gameObject.SetActive(true);
            }
        }

        private static CommentLabelSet Build(Component panel, Text[] times, Text[] titles)
        {
            var sources = Usable(times);
            if (sources.Count == 0) sources = Usable(titles);
            if (sources.Count == 0) return null;

            // 折り返し幅は見出し（第○年○月○旬）の枠に合わせる。
            // 日時表示の枠は行いっぱいに広がっていて、そのまま使うと
            // 画面外まで伸びてから折り返すことになり、見た目には折り返らない。
            float wrapWidth = 0f;
            var titleList = Usable(titles);
            if (titleList.Count > 0) wrapWidth = titleList[0].rectTransform.rect.width;

            var labels = new List<Text>();
            var baseFonts = new List<Font>();

            foreach (var source in sources)
            {
                var label = CreateLabel(source, wrapWidth);
                if (label == null) continue;
                labels.Add(label);
                baseFonts.Add(label.font);
            }

            if (labels.Count == 0) return null;

            var set = panel.gameObject.AddComponent<CommentLabelSet>();
            set.Labels = labels.ToArray();
            set.BaseFonts = baseFonts.ToArray();
            return set;
        }

        private static List<Text> Usable(Text[] array)
        {
            var list = new List<Text>();
            if (array == null) return list;
            foreach (var t in array)
                if (t != null && t.transform.parent != null) list.Add(t);
            return list;
        }

        private static Text CreateLabel(Text source, float wrapWidth)
        {
            Text label;
            try
            {
                var go = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent, false);
                go.name = ObjectName;
                label = go.GetComponent<Text>();
                if (label == null)
                {
                    UnityEngine.Object.Destroy(go);
                    return null;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("コメント欄の作成に失敗: " + e.Message);
                return null;
            }

            label.supportRichText = false;
            if (Plugin.CommentFontSize.Value > 0) label.fontSize = Plugin.CommentFontSize.Value;

            // 決めた行数に収まるまで文字を縮める。
            // 見出しと違い専用のラベルなので、縮んでも日付の大きさには影響しない。
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextMinSize = Mathf.Min(Plugin.CommentMinFontSize.Value, label.fontSize);

            // 親にレイアウトグループがあっても押し出されないようにする
            var element = label.GetComponent<LayoutElement>();
            if (element == null) element = label.gameObject.AddComponent<LayoutElement>();
            element.ignoreLayout = true;

            // ContentSizeFitter が付いていると枠が中身に合わせて広がり、
            // いくら折り返し設定をしても折り返さなくなる
            var fitter = label.GetComponent<ContentSizeFitter>();
            if (fitter != null) fitter.enabled = false;

            var src = source.rectTransform;
            var rt = label.rectTransform;
            rt.anchorMin = src.anchorMin;
            rt.anchorMax = src.anchorMax;
            rt.pivot = src.pivot;
            rt.sizeDelta = src.sizeDelta;

            // 幅を確定させる。アンカーが stretch でも点でも効くよう、
            // 今の実寸との差分を sizeDelta に足す。
            float desiredWidth = Plugin.CommentWidth.Value > 1f
                ? Plugin.CommentWidth.Value
                : (wrapWidth > 1f ? wrapWidth : src.rect.width);

            if (desiredWidth > 1f)
                rt.sizeDelta = new Vector2(rt.sizeDelta.x + (desiredWidth - rt.rect.width), rt.sizeDelta.y);

            float line = src.rect.height;
            if (line < 1f) line = label.fontSize * 1.2f;

            // 高さを行数ぶんに固定する。Best Fit がこの枠に収まる大きさまで縮めてくれる。
            float grown = line * Plugin.CommentMaxLines.Value - rt.rect.height;
            if (grown > 0f) rt.sizeDelta = new Vector2(rt.sizeDelta.x, rt.sizeDelta.y + grown);
            else grown = 0f;

            // 複製元の一段下へ置く。
            // 枠を縦に広げると pivot 次第で上へも伸びて日時表示に重なるため、
            // 上端が動かないよう grown * (1 - pivot.y) だけ下げて相殺する。
            rt.anchoredPosition = src.anchoredPosition + new Vector2(
                Plugin.CommentOffsetX.Value,
                -line + Plugin.CommentOffsetY.Value - grown * (1f - rt.pivot.y));

            LogOnce(label, source, wrapWidth, line);
            return label;
        }

        private static bool _logged;

        /// <summary>
        /// 最初の 1 つだけ寸法と構成をログに残す。
        /// 折り返し幅や位置が合わないときに、設定へ入れるべき実測値が分かるようにするため。
        /// </summary>
        private static void LogOnce(Text label, Text source, float wrapWidth, float line)
        {
            if (_logged) return;
            _logged = true;

            var names = new List<string>();
            foreach (var c in label.GetComponents<Component>()) names.Add(c.GetType().Name);

            var rt = label.rectTransform;
            Plugin.Log.LogInfo(string.Format(
                "[コメント欄] 幅={0:0} (見出し枠={1:0} / 日時枠={2:0}) 高さ={3:0} (1行={4:0} × {5}行) " +
                "文字={6}〜{7} pivot=({8:0.##},{9:0.##}) 構成=[{10}]",
                rt.rect.width, wrapWidth, source.rectTransform.rect.width,
                rt.rect.height, line, Plugin.CommentMaxLines.Value,
                label.resizeTextMinSize, label.resizeTextMaxSize,
                rt.pivot.x, rt.pivot.y,
                string.Join(",", names.ToArray())));
        }
    }
}
