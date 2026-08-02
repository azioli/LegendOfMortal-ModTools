using UnityEngine;

namespace LOM.SaveSlotExpander
{
    /// <summary>
    /// 常駐して、メタ情報キャッシュの書き出しを間引くだけの小さなコンポーネント。
    ///
    /// キャッシュの更新はスロット 1 件ごとに起きるので、その都度ファイルへ
    /// 書き出すと 300 スロットで 300 回書き込むことになる。まとめて遅延書き込みする。
    /// </summary>
    internal class ModRuntime : MonoBehaviour
    {
        private const float FlushIntervalSeconds = 3f;

        private float _nextFlush;

        private void Update()
        {
            if (!SaveMetaCache.IsDirty) return;
            if (Time.unscaledTime < _nextFlush) return;

            _nextFlush = Time.unscaledTime + FlushIntervalSeconds;
            SaveMetaCache.Flush();
        }

        private void OnApplicationQuit() => SaveMetaCache.Flush();

        private void OnDestroy() => SaveMetaCache.Flush();
    }
}
