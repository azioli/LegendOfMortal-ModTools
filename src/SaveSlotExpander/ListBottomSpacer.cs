using System;
using UnityEngine;
using UnityEngine.UI;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// スロット一覧の末尾に余白を足す。
    ///
    /// コメントは行の日時表示より下に描かれるが、最後のスロットの下には
    /// 何も無いため、コメントが一覧の内容の下端より外へ出てしまい、
    /// ビューポートのマスクに切られて見えなくなる。
    /// 末尾に空の要素を 1 つ足して内容を縦に伸ばし、
    /// そこまでスクロールできるようにする。
    /// </summary>
    internal static class ListBottomSpacer
    {
        private const string ObjectName = "LOM_SSE_BottomSpacer";

        /// <summary>並べ替えのあとでも余白が最後に来るようにする。</summary>
        public static void KeepLast(Transform container)
        {
            if (container == null) return;
            var spacer = container.Find(ObjectName);
            if (spacer != null) spacer.SetAsLastSibling();
        }

        public static void Ensure(Transform container)
        {
            if (!Plugin.EnableComments.Value || container == null) return;
            if (container.Find(ObjectName) != null) return;

            float height = Plugin.CommentBottomPadding.Value;
            if (height <= 0f) height = AutoHeight(container);
            if (height <= 0f) return;

            try
            {
                var go = new GameObject(ObjectName, typeof(RectTransform), typeof(LayoutElement));
                go.transform.SetParent(container, false);
                go.transform.SetAsLastSibling();

                var element = go.GetComponent<LayoutElement>();
                element.minHeight = height;
                element.preferredHeight = height;
                element.flexibleHeight = 0f;

                Plugin.Log.LogInfo("一覧末尾に余白を追加: " + height.ToString("0") + "px");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("一覧末尾の余白の追加に失敗: " + e.Message);
            }
        }

        /// <summary>行の高さの半分を目安にする。コメント 1 行はここに収まる。</summary>
        private static float AutoHeight(Transform container)
        {
            for (int i = 0; i < container.childCount; i++)
            {
                var rt = container.GetChild(i) as RectTransform;
                if (rt == null) continue;

                float h = rt.rect.height;
                if (h > 1f) return h * 0.5f;
            }
            return 0f;
        }
    }
}
