using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.Mono;
using HarmonyLib;
using Mortal.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LOM_PictureGallery
{
    /// <summary>
    /// 在回想画面中添加“余談畫”分页，集中阅览养成剧情的一枚绘（pic_*）。
    /// 未见插画以剪影显示；游戏本身没有对应阅览记录，因此使用独立文件保存。
    /// 也可以根据游戏的已读文本记录推断安装 Mod 前已经看过的插画（默认 Y 键）。
    ///
    /// 基于用户提供的 LOM Picture Gallery v1.1.0 完整源代码适配；保留原插件 GUID、
    /// 配置键名与 seen.txt 格式，以兼容已有配置和阅览记录。
    /// </summary>
    [BepInPlugin(GUID, "LOM Picture Gallery", "1.1.4")]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "hals2.lom.picturegallery";

        internal static ConfigEntry<string> TabLabel;
        internal static ConfigEntry<int> LoadPerFrame;
        internal static ConfigEntry<float> SilhouetteBrightness;
        internal static ConfigEntry<bool> RecordWhileShown;
        internal static ConfigEntry<float> CellScale;
        internal static ConfigEntry<int> Columns;
        internal static ConfigEntry<float> ZoomFill;
        internal static ConfigEntry<Key> AnchorUnlockKey;
        internal static ConfigEntry<bool> AnchorIncludeLoose;

        internal static Color SilhouetteColor
        {
            get
            {
                var v = Mathf.Clamp01(SilhouetteBrightness.Value);
                return new Color(v, v, v, 1f);
            }
        }

        private static ManualLogSource _log;
        private float _flushTimer;

        // 撤销确认：只有没有新增解锁时，才要求在三秒内再按一次。
        private float _armedUntil;

        private string _toast;
        private float _toastUntil;
        private GUIStyle _style;

        private void Awake()
        {
            _log = Logger;

            TabLabel = Config.Bind("显示", "TabLabel", "余談畫",
                "回想画面中新分页的标题。");
            // 1.1.1 曾使用简体默认值；已有 cfg 会覆盖新默认值，因此在这里自动迁移。
            if (TabLabel.Value == "余谈插画" || TabLabel.Value == "余談插画" ||
                TabLabel.Value == "余談插畫" || TabLabel.Value == "餘談插畫")
                TabLabel.Value = "余談畫";
            LoadPerFrame = Config.Bind("显示", "LoadPerFrame", 4,
                "每帧加载的插画数量；打开分页时卡顿可适当调低。");
            SilhouetteBrightness = Config.Bind("显示", "SilhouetteBrightness", 0.06f,
                "未见插画的亮度（0=全黑，1=显示原图）。");
            RecordWhileShown = Config.Bind("记录", "RecordWhileShown", true,
                "把游戏剧情中实际显示过的插画记录为已阅。");
            CellScale = Config.Bind("显示", "CellScale", 1.0f,
                "插画卡片大小倍率（0.25–4.0）；1.0 与汗青书相同，越大则同屏数量越少。");
            Columns = Config.Bind("显示", "Columns", 0,
                "每行卡片数量；0 保持游戏默认（4列），放大卡片后可设为 2–3。");
            ZoomFill = Config.Bind("显示", "ZoomFill", 0.92f,
                "点击插画后，放大卡片占画面的比例（0.3–1.0）。");
            AnchorUnlockKey = Config.Bind("记录", "AnchorUnlockKey", Key.Y,
                "根据已读文本推断并解锁插画的按键；无新增时再按一次可撤销所有推断解锁。");
            AnchorIncludeLoose = Config.Bind("记录", "AnchorIncludeLoose", false,
                "同时使用低置信度（Loose）映射。会多检查 " + AnchorTable.Loose.Length +
                " 张插画，但可能解锁实际上未看过的插画。");

            var path = Path.Combine(Paths.ConfigPath, "LOM_PictureGallery.seen.txt");
            SeenStore.Init(path, _log);

            var harmony = new Harmony(GUID);
            try
            {
                harmony.PatchAll(Assembly.GetExecutingAssembly());
                _log.LogInfo("补丁已应用。插画总数 " + PictureList.Keys.Length + "；" +
                             "可由已读文本推断解锁 " + AnchorUnlock.Coverage(AnchorIncludeLoose.Value) + " 张；按键 " +
                             AnchorUnlockKey.Value + "。");
            }
            catch (Exception e)
            {
                _log.LogError("补丁应用失败：" + e);
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                var ctrl = kb[AnchorUnlockKey.Value];
                if (ctrl != null && ctrl.wasPressedThisFrame) HandleAnchorUnlock();
            }

            // 批量写入阅览记录，避免每次显示插画都访问磁盘。
            _flushTimer += Time.unscaledDeltaTime;
            if (_flushTimer >= 10f)
            {
                _flushTimer = 0f;
                SeenStore.Flush();
            }
        }

        private void OnApplicationQuit()
        {
            SeenStore.Flush();
        }

        internal static ManualLogSource Log { get { return _log; } }

        // -------------------------------------------------------- 根据已读文本解锁

        private void HandleAnchorUnlock()
        {
            // 第二次按键：撤销所有推断解锁。
            if (Time.unscaledTime <= _armedUntil)
            {
                _armedUntil = 0f;
                int removed = SeenStore.ClearAnchored();
                GalleryTab.RefreshSeen();
                _log.LogInfo("已撤销由文本推断解锁的插画：" + removed + " 张。");
                Toast("已撤销由已读文本推断解锁的 " + removed + " 张插画。\n实际看过的插画记录仍然保留。");
                return;
            }

            var r = AnchorUnlock.Run(AnchorIncludeLoose.Value);
            if (!r.Ok)
            {
                _log.LogWarning("根据已读文本解锁失败：" + r.Error);
                Toast(r.Error);
                return;
            }

            GalleryTab.RefreshSeen();
            _log.LogInfo("已读文本解锁：新增=" + r.Added + "，匹配=" + r.Matched +
                         "，已读文本=" + r.ReadKeys + "，低置信度新增=" + r.LooseAdded);

            if (r.Added > 0)
            {
                var msg = "根据 " + r.ReadKeys + " 条已读文本，新解锁 " + r.Added + " 张插画。\n" +
                          "已阅合计 " + SeenStore.Count + " / " + PictureList.Keys.Length + " 张";
                if (r.LooseAdded > 0) msg += "（其中低置信度 " + r.LooseAdded + " 张）";
                Toast(msg);
                return;
            }

            if (SeenStore.AnchoredCount > 0)
            {
                _armedUntil = Time.unscaledTime + 3f;
                Toast("没有可新增解锁的插画。\n" +
                      "三秒内再按一次，可撤销由已读文本推断解锁的 " + SeenStore.AnchoredCount + " 张插画。");
                return;
            }

            Toast("没有可新增解锁的插画。\n已核对 " + r.ReadKeys + " 条已读文本。");
        }

        // ------------------------------------------------------------------ toast

        private void Toast(string msg)
        {
            _toast = msg;
            _toastUntil = Time.unscaledTime + 4f;
        }

        private void OnGUI()
        {
            if (Time.unscaledTime > _toastUntil || string.IsNullOrEmpty(_toast)) return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box);
                _style.fontSize = 18;
                _style.alignment = TextAnchor.MiddleCenter;
                _style.normal.textColor = Color.white;
                _style.wordWrap = true;
            }

            const float w = 620f, h = 90f;
            var rect = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 60f, w, h);
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Box(rect, GUIContent.none);
            GUI.color = prev;
            GUI.Label(rect, _toast, _style);
        }
    }

    // ------------------------------------------------------------------ 阅览记录

    /// <summary>养成或剧情中显示一枚绘时，将其记为已阅。</summary>
    [HarmonyPatch(typeof(Mortal.Story.StoryMainUI), "ShowPicture")]
    internal static class Patch_ShowPicture
    {
        private static void Prefix(string key)
        {
            if (Plugin.RecordWhileShown.Value) SeenStore.Record(key);
        }
    }

    [HarmonyPatch(typeof(Mortal.Story.StoryMainUI), "ShowBigPicture")]
    internal static class Patch_ShowBigPicture
    {
        private static void Prefix(string key)
        {
            if (Plugin.RecordWhileShown.Value) SeenStore.Record(key);
        }
    }

    // ------------------------------------------------------------------ 安装分页

    /// <summary>回想画面完成初始化后插入分页。</summary>
    [HarmonyPatch(typeof(LibraryPanel), "Start")]
    internal static class Patch_LibraryStart
    {
        private static void Postfix(LibraryPanel __instance)
        {
            GalleryTab.Install(__instance, Plugin.Log);
        }
    }

    /// <summary>若错过 Start，则在每次打开面板时重新确认分页是否存在。</summary>
    [HarmonyPatch(typeof(LibraryPanel), "OnPanelOpen")]
    internal static class Patch_LibraryOpen
    {
        private static void Postfix(LibraryPanel __instance)
        {
            GalleryTab.Install(__instance, Plugin.Log);
        }
    }
}
