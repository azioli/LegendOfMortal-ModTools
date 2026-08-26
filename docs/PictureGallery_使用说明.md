# LOM Picture Gallery 使用说明

## 功能

安装后，游戏的回想画面会新增“余谈插画”分页，用于阅览养成剧情中的 186 张一枚绘。模块直接从游戏 Addressables 资源中加载图片，不需要安装日语 Mod，也不会替换游戏文本或图片资源。

不要再把压缩包内的原版 `LOM_PictureGallery.dll` 同时放进其他 BepInEx 插件目录；两个版本使用相同 GUID，同时加载可能导致重复补丁或分页异常。

未看过的插画默认显示为很暗的剪影；剧情实际调用 `ShowPicture` 或 `ShowBigPicture` 显示插画时，模块会自动把它记为已阅。点击已阅卡片可以放大，再次点击暗幕或按 `Esc` 关闭。

## 已读文本推断

游戏本身没有保存“一枚绘是否看过”，但会保存账号级剧情文本已读记录。模块内置了插画资源键与相邻剧情文本 ID 的对应表，可据此推断安装 Mod 之前已经出现过的插画。

进入标题画面、确保游戏已经加载账号数据后，按 `Y` 执行推断。默认只使用严格映射，可覆盖 168 张插画。若本次没有新增解锁，而之前存在推断解锁结果，三秒内再按一次 `Y` 会撤销所有推断结果；剧情中实际看过的记录不会被删除。

此功能只读取游戏的已读文本表，不会伪造、删除或修改游戏自己的已读状态。

## 记录文件

阅览记录保存在：

```text
BepInEx/config/LOM_PictureGallery.seen.txt
```

该记录按整个游戏账号共用，不随存档槽位切换。普通行表示游戏中实际见过；行尾带有 `<TAB>anchor` 的行表示由已读文本推断，可以撤销。模块保留了上游文件格式，若已经使用过原版插件，可直接沿用此文件。

## 配置

首次运行后会生成：

```text
BepInEx/config/hals2.lom.picturegallery.cfg
```

主要配置项：

- `TabLabel`：分页标题，默认“余谈插画”。
- `LoadPerFrame`：每帧加载的插画数，默认 4；打开分页时卡顿可调低。
- `SilhouetteBrightness`：未见插画亮度，默认 0.06。
- `RecordWhileShown`：是否自动登记剧情中实际显示的插画，默认开启。
- `CellScale`：卡片尺寸倍率，默认 1.0。
- `Columns`：每行卡片数量，0 表示沿用游戏默认布局。
- `ZoomFill`：放大卡片占画面的比例，默认 0.92。
- `AnchorUnlockKey`：已读文本推断按键，默认 `Y`。
- `AnchorIncludeLoose`：是否同时使用低置信度映射，默认关闭；开启后会多覆盖 1 张，但可能出现误判。

修改配置后建议完全退出并重启游戏。

## 当前版本兼容性

适配版版本号为 `1.1.1`，保留上游插件 GUID `hals2.lom.picturegallery`。编译前已针对当前游戏版本核对：

- 186 个插画资源键全部仍存在于 Addressables catalog。
- 严格与低置信度映射涉及的 2396 个唯一剧情文本 ID 全部仍存在于当前导出文本。
- `LibraryPanel` 回想面板字段，以及 `StoryMainUI.ShowPicture` / `ShowBigPicture` 方法签名与模块预期一致。

若游戏大版本更新后分页消失或图片无法加载，请检查 `BepInEx/LogOutput.log` 中包含 `LOM Picture Gallery` 的记录。

## 来源说明

本模块基于用户本地提供的 `LOM_PictureGallery_1_1_01.zip` 中 `LOM Picture Gallery v1.1.0` 完整源代码适配。改动包括当前中文游戏版本兼容性验证、简体中文界面与日志、整合构建和安装文档；原 GUID、资源清单、剧情锚点表和记录格式均予以保留。上游压缩包未附带单独许可证。
