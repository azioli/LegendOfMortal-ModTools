# Quick Save Load 使用说明

## 默认状态

整合包默认将插件保存为：

```text
BepInEx/plugins/QuickSaveLoad/QuickSaveLoad.dll.disabled
```

BepInEx 不会加载扩展名为 `.disabled` 的文件，所以默认不占用任何按键。若确定需要使用，请将文件名改为 `QuickSaveLoad.dll`，然后完全退出并重新启动游戏。要再次禁用，则改回 `.dll.disabled`。

该功能无法安全突破游戏原本的存档时机限制。剧情演出、战斗或场景切换中，游戏可能没有完整且可恢复的状态，因此插件会主动拒绝保存。

## 快捷键

以下按键只在手动启用插件后生效：

- `F4`：快速存档。
- `F5`：快速读档。

按键触发后，画面顶部会显示成功、失败或当前场景不允许操作的提示。

## 存档位置

快速存档使用游戏存档系统中的独立 `quicksave` 槽位，对应 `Save_quicksave.dat`。它不会占用或覆盖 `001`、`002` 等编号槽位，也不会出现在普通存档列表中。

快速读档后，游戏当前槽位会切换为 `quicksave`，这与参考 Mod 以及游戏原版读档流程一致。若要继续维护一个普通编号存档，请之后再通过游戏菜单保存到所需编号槽位。

## 安全限制

快速存档会在以下情况被阻止：

- 标题、战役、普通对战、Game Over 或结局画面。
- 场景正在准备或读取。
- 一般剧情演出过程中。

v1.1.0 起，剧情存档跟随游戏自身许可：必须允许行动，且剧情脚本已启用原版存档按钮。按钮状态由脚本直接刷新，不需要先打开暂停菜单。自由活动要求 FreeManager 已就绪且不在处理行动；其他未知场景拒绝保存。

不再依赖特定对话菜单名称。如希望完全禁止在 `Story` 场景快速存档，仍可把 `AllowSafeStoryMenus` 改为 `false`，旧配置键保持兼容。

快速读档会检查快速存档是否存在，并拒绝在场景切换过程中执行。读取时调用游戏原版的存档读取、任务状态刷新和当前场景重载流程。

## 配置

手动启用并首次启动后会生成：

```text
BepInEx/config/LegendOfMortal.QuickSaveLoad.cfg
```

可修改：

- `Enabled`：总开关。
- `QuickSaveKey`：快速存档按键，默认 `F4`。
- `QuickLoadKey`：快速读档按键，默认 `F5`。
- `AllowSafeStoryMenus`：是否在游戏允许时启用剧情快速存档，默认开启。

两个快捷键不能设置成同一个按键；若相同，插件会在屏幕和日志中提示并拒绝操作。

## 来源说明

功能行为参考 [yu-ituki/Mod_LegendOfMortal 的 QuickSaveLoad 发布版](https://github.com/yu-ituki/Mod_LegendOfMortal/releases/tag/QuickSaveLoad)，并针对本工具集独立实现。没有复制或打包其 DLL、通用 Mod 框架、资源表或 Newtonsoft 依赖。

使用前仍建议保留普通编号存档；快速存档适合作为临时回退点，不应替代长期存档备份。
