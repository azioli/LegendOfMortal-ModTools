# SaveSlotExpander 使用说明

当前版本：`1.2.0`（基于上游 v1.2.0）

该模块把《活侠传》保存和读取界面的存档槽位从原版 20 个扩展为默认 100 个，最大可设为 999 个。

它不会修改游戏的存档格式。游戏本身已经支持 `Save_001.dat` 至 `Save_999.dat`，原版的 20 个限制只来自保存和读取面板显示多少行。

## 默认设置

首次启动后生成：

```text
BepInEx/config/lom.jp.saveslotexpander.cfg
```

整合版默认值：

- `SlotCount = 100`：显示 100 个存档位。
- `EnableMetaCache = true`：使用轻量元数据缓存，加快 100 个槽位的列表打开速度。
- `EnableComments = false`：暂时禁用 F2 存档备注。
- `EnableSorting = false`：暂时禁用 F3 最近存档排序。

槽位数量可设为 `2–999`，修改后需要完全重启游戏。

## 存档安全

- Mod 只调整界面创建的槽位数量，不改写 `GameSave` 数据结构。
- 删除 Mod 不会删除或损坏第 21–100 号存档，但原版界面将不再显示这些槽位。
- 重新安装 Mod 后，第 21–100 号存档会再次显示。
- 不要在游戏运行时手动移动或删除存档文件。

元数据缓存保存为存档目录中的 `SaveSlotExpander_meta.txt`。该文件不是存档本体，删除后会自动重建。

## 暂时禁用的上游功能

上游 v1.2.0 还提供：

- F2：给每个存档位添加备注。
- F3：在槽位编号顺序和最近保存优先之间切换。

源码仍完整保留，但整合版默认不创建这两个快捷键监听器。如果以后需要，可在配置文件中将对应总开关改为 `true` 后重启游戏。

## 来源与许可证

本模块来自 [ame-chan/lom_saveslotexpander](https://gitlab.com/ame-chan/lom_saveslotexpander)，导入版本为 `v1.2.0`，使用 MIT 许可证。许可证随 DLL 一同放在：

```text
BepInEx/plugins/LOM_SaveSlotExpander/LICENSE.txt
```
