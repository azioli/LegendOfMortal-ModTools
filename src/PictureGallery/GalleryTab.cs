using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx.Logging;
using Mortal.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

namespace LOM_PictureGallery
{
    /// <summary>
    /// 在回想（LibraryPanel）中插入第五个“余谈插画”分页，集中显示养成剧情的一枚绘。
    /// 复用“汗青书”的按钮、面板和卡片外观，并使用独立遮罩与放大卡片，不修改原面板对象。
    /// </summary>
    internal class GalleryTab : MonoBehaviour
    {
        private const string PanelName = "LOM_PictureGalleryPanel";
        private const string ButtonName = "LOM_PictureGalleryButton";

        private static readonly BindingFlags BF =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static GalleryTab _current;

        private ManualLogSource _log;
        private LibraryPanel _library;
        private CommonPanel _panel;
        private Transform _grid;
        private GameObject _cellPrefab;

        private readonly List<Cell> _cells = new List<Cell>();
        private readonly List<AsyncOperationHandle<Sprite>> _handles = new List<AsyncOperationHandle<Sprite>>();
        private Coroutine _loader;
        private bool _built;
        private bool _open;

        // 拡大表示：カードをもう1枚複製して中央に大きく置くだけ。
        // ゲーム本体のオブジェクトには一切触らないので、汗青書を壊す余地がない。
        private GameObject _zoomCard;
        private GameObject _zoomBackdrop;
        private Image _zoomPicture;
        private Vector2 _cellSize = new Vector2(200f, 260f);
        private bool _zoomShown;

        private class Cell
        {
            internal string Key;
            internal Image Picture;
            internal Image Veil;      // 未見を隠す黒幕
            internal bool Loaded;
        }

        // ---------------------------------------------------------------- 設置

        internal static void Install(LibraryPanel library, ManualLogSource log)
        {
            if (library == null) return;
            if (library.GetComponent<GalleryTab>() != null) return;   // 二重適用よけ
            var tab = library.gameObject.AddComponent<GalleryTab>();
            tab._log = log;
            tab._library = library;
            tab.Build();
            _current = tab;
        }

        private static T Field<T>(object obj, string name) where T : class
        {
            if (obj == null) return null;
            var f = obj.GetType().GetField(name, BF);
            if (f == null) return null;
            return f.GetValue(obj) as T;
        }

        private static string RelativePath(Transform root, Transform child)
        {
            if (root == null || child == null) return null;
            var parts = new List<string>();
            var t = child;
            while (t != null && t != root) { parts.Insert(0, t.name); t = t.parent; }
            return t == root ? string.Join("/", parts.ToArray()) : null;
        }

        /// <summary>
        /// ゲームは Lean Localization でボタン文字列を張り替える。
        /// 複製先に付いてくると見出しが翻訳で上書きされるので剥がす。
        /// ※ 複製したオブジェクトにだけ使うこと。ゲーム本体の実体に使うと機能を壊す。
        /// </summary>
        private int StripLocalization(GameObject root)
        {
            int n = 0;
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                var ns = c.GetType().Namespace;
                if (ns != null && ns.StartsWith("Lean.Localization", StringComparison.Ordinal)) { Destroy(c); n++; }
            }
            return n;
        }

        /// <summary>uGUI Text と TextMeshPro のどちらでも見出しを書き換える。</summary>
        private static int SetLabel(GameObject root, string value)
        {
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<Text>(true)) { t.text = value; n++; }
            foreach (var c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                var tn = c.GetType().FullName;
                if (tn == null || tn.IndexOf("TMPro", StringComparison.Ordinal) < 0) continue;
                var p = c.GetType().GetProperty("text");
                if (p != null && p.CanWrite) { p.SetValue(c, value, null); n++; }
            }
            return n;
        }

        private void DumpHierarchy(string title, Transform root, int maxDepth)
        {
            var sb = new StringBuilder();
            sb.Append("层级[").Append(title).Append("]");
            Walk(sb, root, 0, maxDepth);
            _log.LogInfo(sb.ToString());
        }

        private static void Walk(StringBuilder sb, Transform t, int depth, int maxDepth)
        {
            if (t == null || depth > maxDepth) return;
            sb.Append('\n').Append(' ', depth * 2).Append("- ").Append(t.name);
            if (!t.gameObject.activeSelf) sb.Append(" (inactive)");
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                sb.Append(" [").Append(c.GetType().Name).Append(']');
            }
            for (int i = 0; i < t.childCount; i++) Walk(sb, t.GetChild(i), depth + 1, maxDepth);
        }

        private void Build()
        {
            try
            {
                var srcPanel = Field<CommonPanel>(_library, "_endPanel");
                var srcButton = Field<Button>(_library, "_endButton");
                var srcGrid = Field<Transform>(_library, "_endGamePanelTransform");
                _cellPrefab = Field<GameObject>(_library, "_endPrefab");

                if (srcPanel == null || srcButton == null || srcGrid == null || _cellPrefab == null)
                {
                    _log.LogError("无法读取回想画面的内部结构，已中止添加余谈插画分页。");
                    return;
                }

                var gridPath = RelativePath(srcPanel.transform, srcGrid);
                if (gridPath == null)
                {
                    _log.LogError("无法定位回想画面的网格，已中止添加余谈插画分页。");
                    return;
                }

                var procText = Field<Text>(_library, "_endProcessText");
                var procBar = Field<Image>(_library, "_endProcessBar");
                var procTextPath = procText == null ? null : RelativePath(srcPanel.transform, procText.transform);
                var procBarPath = procBar == null ? null : RelativePath(srcPanel.transform, procBar.transform);

                // --- パネル複製
                var panelGo = Instantiate(srcPanel.gameObject, srcPanel.transform.parent);
                panelGo.name = PanelName;
                _panel = panelGo.GetComponent<CommonPanel>();
                _grid = panelGo.transform.Find(gridPath);
                if (_grid == null)
                {
                    _log.LogError("在复制的回想面板中找不到插画网格。");
                    Destroy(panelGo);
                    return;
                }
                for (int i = _grid.childCount - 1; i >= 0; i--) Destroy(_grid.GetChild(i).gameObject);
                ApplyGridLayout();

                // 汗青書専用のカウンタ・進捗バーは、こちらに出ると嘘の数字になる
                HidePath(panelGo.transform, procTextPath, "汗青书计数器");
                HidePath(panelGo.transform, procBarPath, "汗青书进度条");
                HidePath(panelGo.transform, "Process", "进度条外框");

                var title = panelGo.transform.Find("Title");
                if (title != null)
                {
                    StripLocalization(title.gameObject);
                    SetLabel(title.gameObject, Plugin.TabLabel.Value);
                }

                // --- タブボタン複製
                var buttonGo = Instantiate(srcButton.gameObject, srcButton.transform.parent);
                buttonGo.name = ButtonName;
                buttonGo.transform.SetSiblingIndex(srcButton.transform.GetSiblingIndex() + 1);
                var btn = buttonGo.GetComponent<Button>();
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(OpenGallery);
                StripLocalization(buttonGo);
                SetLabel(buttonGo, Plugin.TabLabel.Value);

                // --- 既存タブを押したらこちらを閉じる
                HookSibling("_endButton");
                HookSibling("_deadButton");
                HookSibling("_achievementButton");
                HookSibling("_legendButton");

                BuildZoom();

                SetPanelVisible(false);
                _log.LogInfo("已在回想画面中添加“" + Plugin.TabLabel.Value + "”分页。");
            }
            catch (Exception e)
            {
                _log.LogError("添加余谈插画分页失败：" + e);
            }
        }

        /// <summary>
        /// カードの大きさと列数を設定で調整する。
        /// 汗青書のグリッドをそのまま複製しているので、既定では本体と同じ見た目。
        /// </summary>
        private void ApplyGridLayout()
        {
            var glg = _grid.GetComponent<GridLayoutGroup>();
            if (glg == null)
            {
                _log.LogWarning("找不到 GridLayoutGroup，无法调整插画卡片大小。");
                return;
            }

            var baseSize = glg.cellSize;
            var baseSpacing = glg.spacing;
            float scale = Mathf.Clamp(Plugin.CellScale.Value, 0.25f, 4f);
            int cols = Plugin.Columns.Value;

            if (Mathf.Abs(scale - 1f) > 0.001f)
            {
                glg.cellSize = baseSize * scale;
                glg.spacing = baseSpacing * scale;
            }
            if (cols > 0)
            {
                glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                glg.constraintCount = cols;
            }
            _cellSize = glg.cellSize;   // 拡大表示の縦横比に使う

            _log.LogInfo(string.Format(
                "卡片布局：{0}x{1} → {2}x{3}（倍率 {4}），列数={5}",
                baseSize.x, baseSize.y, glg.cellSize.x, glg.cellSize.y, scale,
                glg.constraint == GridLayoutGroup.Constraint.FixedColumnCount
                    ? glg.constraintCount.ToString() : "自动"));
        }

        // ---------------------------------------------------------------- 拡大表示

        /// <summary>
        /// 暗幕と大きいカードをパネル直下の最後に用意する。
        /// グリッドと同じ Canvas の後ろの兄弟なので、兄弟順だけで前面に出る
        /// （専用 Canvas も sortingOrder 操作も要らない）。
        /// </summary>
        private void BuildZoom()
        {
            var bd = new GameObject("LOM_ZoomBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            bd.transform.SetParent(_panel.transform, false);
            var brt = bd.GetComponent<RectTransform>();
            // パネル自身の矩形は実質ゼロなので、親いっぱいに伸ばしても広がらない。
            // 中央固定＋画面サイズ指定にする。
            brt.anchorMin = new Vector2(0.5f, 0.5f);
            brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = Vector2.zero;
            brt.sizeDelta = ScreenRect() * 1.5f;
            bd.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
            bd.GetComponent<Button>().onClick.AddListener(HideZoom);
            bd.SetActive(false);
            _zoomBackdrop = bd;

            var go = Instantiate(_cellPrefab, _panel.transform);
            go.name = "LOM_ZoomCard";
            var item = go.GetComponent<LibraryEndItemPanel>();
            if (item != null)
            {
                _zoomPicture = Field<Image>(item, "_picture");
                var idx = Field<Text>(item, "_index");
                if (idx != null) idx.gameObject.SetActive(false);
                Destroy(item);
            }
            StripLocalization(go);
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                var n = t.name.ToLowerInvariant();
                if (n.Contains("notachieve") || n.Contains("index")) t.gameObject.SetActive(false);
            }
            var b = go.GetComponent<Button>();
            if (b == null) b = go.AddComponent<Button>();
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(HideZoom);

            var rt = go.transform as RectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            go.SetActive(false);
            _zoomCard = go;

            var prt = _panel.transform as RectTransform;
            _log.LogInfo(string.Format("已创建放大卡片（picture={0}，画面={1}，面板矩形={2}）",
                _zoomPicture == null ? "null" : _zoomPicture.name,
                ScreenRect(), prt == null ? Vector2.zero : prt.rect.size));
        }

        /// <summary>Canvas 座標での画面サイズ。パネルの矩形は当てにならないのでこちらを基準にする。</summary>
        private Vector2 ScreenRect()
        {
            var canvas = _library.GetComponentInParent<Canvas>();
            var crt = canvas == null ? null : canvas.transform as RectTransform;
            if (crt != null && crt.rect.width > 1f) return crt.rect.size;
            return new Vector2(1920f, 1080f);
        }

        private void OpenZoom(Cell cell)
        {
            if (_zoomCard == null || _zoomPicture == null) return;
            if (cell == null || cell.Picture == null || cell.Picture.sprite == null) return;
            if (!SeenStore.Has(cell.Key) && Plugin.SilhouetteBrightness.Value < 0.999f) return;

            // カード内部（紙・絵・枠）は固定配置なので、外枠を伸ばしても中身が追従しない。
            // localScale で丸ごと拡大すれば、子の配置方法に関係なく効く。
            var screen = ScreenRect();
            var rt = _zoomCard.transform as RectTransform;
            rt.sizeDelta = _cellSize;
            rt.anchoredPosition = Vector2.zero;

            float ratio = Mathf.Clamp(Plugin.ZoomFill.Value, 0.3f, 1f);
            float s = Mathf.Min(screen.y * ratio / Mathf.Max(_cellSize.y, 1f),
                                screen.x * ratio / Mathf.Max(_cellSize.x, 1f));
            s = Mathf.Clamp(s, 1f, 12f);
            rt.localScale = new Vector3(s, s, 1f);

            if (_zoomBackdrop != null)
                (_zoomBackdrop.transform as RectTransform).sizeDelta = screen * 1.5f;

            _log.LogInfo(string.Format("放大显示：画面={0}，卡片={1}，倍率={2:0.00}", screen, _cellSize, s));

            _zoomPicture.sprite = cell.Picture.sprite;
            _zoomPicture.color = Color.white;
            _zoomPicture.enabled = true;

            _zoomBackdrop.SetActive(true);
            _zoomBackdrop.transform.SetAsLastSibling();
            _zoomCard.SetActive(true);
            _zoomCard.transform.SetAsLastSibling();
            _zoomShown = true;
        }

        private void HideZoom()
        {
            if (!_zoomShown) return;
            _zoomShown = false;
            if (_zoomCard != null) _zoomCard.SetActive(false);
            if (_zoomBackdrop != null) _zoomBackdrop.SetActive(false);
        }

        private void Update()
        {
            if (_zoomShown && Input.GetKeyDown(KeyCode.Escape)) HideZoom();
        }

        private void HidePath(Transform root, string path, string what)
        {
            if (string.IsNullOrEmpty(path)) return;
            var t = root.Find(path);
            if (t != null) { t.gameObject.SetActive(false); _log.LogInfo("已隐藏" + what + "：" + path); }
        }

        private void HookSibling(string fieldName)
        {
            var b = Field<Button>(_library, fieldName);
            if (b != null) b.onClick.AddListener(CloseGallery);
        }

        // ---------------------------------------------------------------- 開閉

        private void SetPanelVisible(bool on)
        {
            _open = on;
            if (_panel == null) return;
            var cg = _panel.GetComponent<CanvasGroup>();
            if (cg != null) { cg.alpha = on ? 1f : 0f; cg.interactable = on; cg.blocksRaycasts = on; }
            _panel.gameObject.SetActive(on);
        }

        private void OpenGallery()
        {
            if (!_built) { BuildCells(); _built = true; }
            SetPanelVisible(true);
            _panel.transform.SetAsLastSibling();
            if (_loader == null) _loader = StartCoroutine(LoadAll());
        }

        private void CloseGallery() { SetPanelVisible(false); }

        /// <summary>
        /// ゲーム側は CommonPanel.Show を DOTween で走らせるので、
        /// 一度 alpha を落としても戻される。開いている間だけ抑える。
        /// SetActive は触らない（触ると既存タブが復帰しなくなる）。
        /// </summary>
        private void LateUpdate()
        {
            if (!_open) return;
            Suppress("_endPanel");
            Suppress("_deadPanel");
            Suppress("_achievementPanel");
            Suppress("_legendPanel");
        }

        private void Suppress(string fieldName)
        {
            var p = Field<CommonPanel>(_library, fieldName);
            if (p == null || p == _panel) return;
            var cg = p.GetComponent<CanvasGroup>();
            if (cg != null && cg.alpha > 0f) { cg.alpha = 0f; cg.interactable = false; cg.blocksRaycasts = false; }
        }

        private void OnDisable() { CloseGallery(); }
        private void OnDestroy() { ReleaseAll(); if (_current == this) _current = null; }

        /// <summary>閲覧記録が外から変わったとき（既読からの解放など）に表示を追従させる。</summary>
        internal static void RefreshSeen()
        {
            if (_current == null) return;
            foreach (var cell in _current._cells) _current.ApplySeen(cell);
        }

        // ---------------------------------------------------------------- 一覧

        private void BuildCells()
        {
            var keys = PictureList.Keys;
            for (int i = 0; i < keys.Length; i++)
            {
                var go = Instantiate(_cellPrefab, _grid);
                go.name = keys[i];

                var item = go.GetComponent<LibraryEndItemPanel>();
                Image pic = null; Text idx = null; GameObject border = null;
                if (item != null)
                {
                    pic = Field<Image>(item, "_picture");
                    idx = Field<Text>(item, "_index");
                    border = Field<GameObject>(item, "_border");
                    Destroy(item);          // 汗青書CGを開く挙動は持ち込まない
                }
                StripLocalization(go);
                if (i == 0) DumpHierarchy("卡片", go.transform, 2);

                if (idx != null) idx.text = (i + 1).ToString();
                if (border != null) border.SetActive(false);

                // プレハブ元来の未解禁マーク（NotAchieveText）を畳む
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    if (t == go.transform) continue;
                    if (pic != null && t == pic.transform) continue;
                    if (idx != null && t == idx.transform) continue;
                    var n = t.name.ToLowerInvariant();
                    if (n.Contains("notachieve") || n.Contains("unachieve") ||
                        n.Contains("unknow") || n.Contains("question") || n.Contains("lock"))
                        t.gameObject.SetActive(false);
                }

                var cell = new Cell { Key = keys[i], Picture = pic };

                if (pic != null)
                {
                    var veilGo = new GameObject("LOM_Veil", typeof(RectTransform), typeof(Image));
                    veilGo.transform.SetParent(pic.transform, false);
                    var vrt = veilGo.GetComponent<RectTransform>();
                    vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one;
                    vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;
                    cell.Veil = veilGo.GetComponent<Image>();
                    cell.Veil.raycastTarget = false;
                    cell.Veil.color = Color.black;
                }

                _cells.Add(cell);

                var b = go.GetComponent<Button>();
                if (b == null) b = go.AddComponent<Button>();
                b.onClick.RemoveAllListeners();
                var captured = cell;
                b.onClick.AddListener(delegate { OpenZoom(captured); });
            }
            _log.LogInfo("已创建 " + _cells.Count + " 张余谈插画卡片。");
        }

        private void ApplySeen(Cell cell)
        {
            bool seen = SeenStore.Has(cell.Key);
            float v = Mathf.Clamp01(Plugin.SilhouetteBrightness.Value);
            if (cell.Picture != null) cell.Picture.color = seen ? Color.white : new Color(v, v, v, 1f);
            if (cell.Veil != null)
            {
                cell.Veil.enabled = !seen && v < 0.999f;
                cell.Veil.color = new Color(0f, 0f, 0f, 1f - v);
            }
        }

        private IEnumerator LoadAll()
        {
            int perFrame = Mathf.Max(1, Plugin.LoadPerFrame.Value);
            int n = 0, ok = 0, ng = 0;
            var missing = new List<string>();
            foreach (var cell in _cells)
            {
                if (cell.Picture == null) continue;
                if (cell.Loaded) { ApplySeen(cell); continue; }

                var handle = Addressables.LoadAssetAsync<Sprite>(cell.Key);
                yield return handle;

                if (handle.Status == AsyncOperationStatus.Succeeded && handle.Result != null)
                {
                    _handles.Add(handle);
                    cell.Picture.sprite = handle.Result;
                    cell.Picture.enabled = true;
                    cell.Loaded = true;
                    ApplySeen(cell);
                    ok++;
                }
                else
                {
                    if (handle.IsValid()) Addressables.Release(handle);
                    cell.Picture.enabled = false;
                    if (cell.Veil != null) cell.Veil.enabled = false;
                    missing.Add(cell.Key);
                    ng++;
                }
                if (++n % perFrame == 0) yield return null;
            }
            _log.LogInfo("插画加载完成：成功=" + ok + "，失败=" + ng + "，已阅=" + SeenStore.Count);
            if (missing.Count > 0) _log.LogInfo("无法读取的资源键：" + string.Join(", ", missing.ToArray()));
            _loader = null;
        }

        private void ReleaseAll()
        {
            foreach (var h in _handles) if (h.IsValid()) Addressables.Release(h);
            _handles.Clear();
            foreach (var c in _cells) { c.Loaded = false; if (c.Picture != null) c.Picture.sprite = null; }
        }
    }
}
