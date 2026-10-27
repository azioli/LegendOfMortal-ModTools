# LegendOfMortal Mod Tools

《活侠传》BepInEx 辅助工具集。目前包含：

- `FlagEditor` v1.8.2
- `ScriptTrainer` v1.1.2（本地修正版，原多功能 Mod 核心）
- `FlagMappingDumper` v1.0.0
- `DiceMaster` v1.3.3
- `CombatDifficulty` v1.4.4
- `MortalCheat` v2.1.0
- `LOM Picture Gallery` v1.1.4
- `LOM Save Slot Expander` v1.2.0
- `Quick Save Load` v1.1.0

本仓库包含自编写插件及第三方模块；各模块来源与许可说明分别记录。ScriptTrainer 为用户提供的二进制，来源见下文。不包含游戏文件、存档或运行时导出的当前存档数据。

## 安装

1. 确认游戏已经安装与 `Mortal.exe` 位数一致的 BepInEx 6（Mono）。当前 Windows 游戏为 64 位，应使用 `Unity.Mono-win-x64`；旧 32 位游戏使用 `Unity.Mono-win-x86`。游戏切换位数后，原有加载器也需要更换为相应版本。
2. 将仓库中的 `BepInEx` 文件夹复制到游戏根目录并合并。
3. 完全退出并重新启动游戏。

仓库不包含 BepInEx 运行环境（核心库、winhttp.dll 和 doorstop_config.ini），全新游戏需先完成第 1 步。已有原多功能 Mod 时，将其原位置的 ScriptTrainer.dll 替换为仓库版本，并确认 plugins 子目录没有另一份同 GUID 的插件。个人配置和插画阅览记录需单独迁移；快速存读档仍默认禁用。

安装后的主要文件：

```text
LegendOfMortal/
└─ BepInEx/
   └─ plugins/
      ├─ FlagEditor.dll
      ├─ ScriptTrainer.dll
      ├─ FlagMappingDumper.dll
      ├─ DiceMaster/
      │  └─ DiceMaster_Fix.dll
      ├─ CombatDifficulty/
      │  └─ CombatDifficulty.dll
      ├─ MortalCheat/
      │  └─ MortalCheat.dll
      ├─ LOM_PictureGallery/
      │  └─ LOM_PictureGallery.dll
      ├─ LOM_SaveSlotExpander/
      │  ├─ LOM_SaveSlotExpander.dll
      │  └─ LICENSE.txt
      └─ QuickSaveLoad/
         └─ QuickSaveLoad.dll.disabled
```

## FlagEditor

游戏内按 `F7` 打开。

窗口分为 `Flag 编辑`、`功能控制`、`人物技能` 和 `剧情脚本` 四个独立分页；Flag 搜索与数值编辑不再和各类功能开关挤在同一页。

主要功能：

- 搜索并修改游戏 Flag：加减、直接设值、恢复默认、撤销。
- 枚举并修改完整 `PlayerTalent` 人物技能表。
- 搜索和调用游戏内全部剧情 Lua 脚本，并分析关联脚本、TempScript、Flag、检查点和场景切换风险。
- 四师兄“售卖全部物品”开关及商店重建。
- 持久化禁用修罗场系列事件。
- 可选地在剧情屏幕显示 `SetFlag` / `AddFlag` 检查点更新及最终数值。
- 可选地让游戏失去焦点后继续运行，并阻止 Wwise 暂停背景音乐。
- `Battle` 大规模战役直接以友军胜利进入原版结算。
- 将原多功能 Mod 在普通对决菜单中生成的“直接获胜”按钮修正为“直接獲勝”，不改变按钮功能。

四师兄商店开关和普通对决“直接獲勝”按钮依赖 `ScriptTrainer.dll`，现在已随仓库附带。F7 控制商店开关，ScriptTrainer 实现商店扩展和对决按钮；F7 的战役胜利功能独立实现。

ScriptTrainer 还提供好感增加倍率、讲经堂/回想解锁、原生测试面板和掷骰干预。设置保存在首次运行生成的 `BepInEx/config/ScriptTrainer.Jim97.Mortal.cfg`。迁机时可复制旧配置；未复制时会采用原插件默认值，其中回想解锁默认开启。详见 [ScriptTrainer 来源及安装说明](docs/ScriptTrainer_说明.md)。

检查点显示功能参考了 [MortalControlMyDestiny](https://github.com/YaN9Yu96/MortalControlMyDestiny) 的使用体验，并在本插件中独立实现。若两边同时开启 Flag 更新显示，同一次更新会出现两条提示。

详细说明见 [FlagEditor 使用说明](docs/FlagEditor_使用说明.md)。

## FlagMappingDumper

载入存档后按 `F8`，将运行时完整 Flag 表导出到：

```text
BepInEx/plugins/flag_mapping_runtime.csv
```

导出器只读取数据，不修改 Flag。CSV 包含当前存档值，因此已被 `.gitignore` 排除，不应提交。

详细说明见 [Flag Mapping 使用说明](docs/FlagMapping_使用说明.md)。

## DiceMaster

保留骰子大师 v3 修正版的独立 `Tab` 窗口与完整功能：

- 控制骰点及重新掷骰。
- `OPTIONS`、`SWITCH`、`EVENTS`、`MISSIONS` 四个分页。
- 选项结果、分支条件、随机事件和设施剧情解析。
- 选项效果按 Lua 分支归属解析；共用剧情的选项共享预览，额外判断下的效果以“条件：”区分。
- 指定下一次养成事件或剧情任务。
- 使用不调用原版浮字队列的非阻塞叠加层显示条件；分支、剧情检查点、任务检查各自独立控制，后两者默认关闭。
- 可将分支、剧情检查点和任务检查写入新版回想；这些提示不写入存档。

详细说明见 [DiceMaster 使用说明](docs/DiceMaster_使用说明.md)。

## CombatDifficulty

游戏内按 `F6` 打开普通对战难度设置。默认关闭，只作用于 `Mortal.Combat`
普通对战，不影响 `Mortal.Battle` 大规模战役。

- 关闭简单模式的 `T001` 战斗援助，但不会修改或保存难度 Flag。
- 所有普通对战敌人的攻击、体力与轻功都会按 `0–500%` 强度统一强化，不再比较双方强弱。
- 敌方生命使用独立 `100–1000%` 倍率，不再随全体强化强度同步增长。
- 敌方战斗气力使用独立 `50–300%` 倍率，不再随全体强化强度同步增长。
- 可选智能出招会结合双方生命、敌方气力和玩家上一回合行动调整权重。
- 可选减少敌方进攻/防御意图提示。
- 敌人属性只在战斗初始化和生命钳制时短暂修改并立即还原，不写入游戏资源或存档。

详细说明见 [CombatDifficulty 使用说明](docs/CombatDifficulty_使用说明.md)。

## MortalCheat F1 修改器

游戏内按 `F1` 打开独立修改器窗口。该模块从旧版“活侠传内置修改器 v2 fix”迁移，保留与
F7 数据编辑器重复的功能，方便按原来的快捷键使用：

- 修改完整角色属性和人物好感度。
- 修改书籍、消耗品、贵重品和杂物数量。
- 搜索中文物品名称或内部 ID。
- 输入有效整数后立即写入，不再需要点击“应用”或按 Enter。
- 锁定角色属性或好感度，并可随时修改锁定值、解除锁定。

移植版修复了旧版只能加入锁定列表、取消勾选却不会移除，以及 F1 在同一帧重复判定的问题。
锁定只在当前游戏运行期间生效，不会保存为 Mod 配置；被修改的游戏数值会在正常保存时进入存档。

详细说明见 [MortalCheat F1 使用说明](docs/MortalCheat_使用说明.md)。

## LOM Picture Gallery

在游戏原有回想画面中添加“余談畫”分页，集中阅览养成剧情的一枚绘：

- 收录当前版本的 308 张余谈插画（新增 122 张）；未见插画以剪影显示，原有 186 张的顺序与阅览记录保留。
- 剧情中实际显示插画时自动登记为已阅，记录独立于存档槽位。
- 点击已阅卡片可放大，再次点击或按 `Esc` 关闭。
- 默认按 `Y`，可根据账号级已读文本记录推断安装前看过的插画；没有新增时三秒内再按一次可撤销推断结果。
- 不依赖日语 Mod。插画使用游戏 Addressables 资源键，推断表使用稳定的剧情文本 ID；已对当前中文游戏资源完整核对。

本模块基于用户提供的 `LOM Picture Gallery v1.1.0` 完整源代码适配，保留原插件 GUID、配置键名和阅览记录格式。压缩包未附带单独许可证，因此这里只记录来源与改动，不对上游代码的授权范围作额外声明。

详细说明见 [LOM Picture Gallery 使用说明](docs/PictureGallery_使用说明.md)。

## LOM Save Slot Expander

把原版保存/读取界面的 20 个存档位扩展为默认 100 个，可通过配置调整为 `2–999`。模块只修改界面槽位数量，不改变存档格式；移除后额外槽位中的文件仍会保留。

为避免新增不需要的快捷键，整合版默认关闭上游的 F2 存档备注和 F3 最近存档排序，只启用槽位扩展与列表元数据缓存。

本模块基于 [ame-chan/lom_saveslotexpander](https://gitlab.com/ame-chan/lom_saveslotexpander) `v1.2.0`，按照 MIT 许可证导入并保留许可证文本。

详细说明见 [SaveSlotExpander 使用说明](docs/SaveSlotExpander_使用说明.md)。

## Quick Save Load

此模块在整合包中**默认禁用**，文件名为 `QuickSaveLoad.dll.disabled`，因此 BepInEx 不会加载它，也不会占用任何快捷键。需要启用时，将文件改名为 `QuickSaveLoad.dll` 并重启游戏；启用后默认按 `F4` 快速存档、按 `F5` 快速读档，两个按键均可通过 BepInEx 配置修改。

快速存档只能用于游戏原本具备完整可保存状态的场景，不能安全突破剧情演出等原版限制。它使用独立存档位，不会占用或覆盖编号存档位，也不会显示在普通存档列表中。

v1.1.0 跟随剧情脚本更新的原版存档许可，自由活动则检查行动处理状态；不再通过固定菜单名称判断是否允许保存。

模块会阻止在战斗、战役、标题、结局、过场剧情和场景切换期间快速存档；读取流程沿用游戏普通读档界面的任务刷新与场景重载步骤。功能参考 [yu-ituki/Mod_LegendOfMortal QuickSaveLoad](https://github.com/yu-ituki/Mod_LegendOfMortal/releases/tag/QuickSaveLoad) 的行为独立实现，没有打包上游 DLL、通用框架或 Newtonsoft 依赖。

详细说明见 [Quick Save Load 使用说明](docs/QuickSaveLoad_使用说明.md)。

## 从源码编译

需要：

- Windows
- 已安装的《活侠传》
- 游戏目录内的 BepInEx 6（Mono）
- .NET Framework 4.x C# 编译器

在 PowerShell 中执行：

```powershell
.\setup-build-tools.ps1
.\build.ps1 -GameDir "D:\Games\Steam\steamapps\common\LegendOfMortal"
```

首次运行 `setup-build-tools.ps1` 会从 NuGet 官方源下载固定版本的 Roslyn 编译器并校验 SHA-256。编译脚本只引用本机游戏与 BepInEx 程序集，输出到 `BepInEx/plugins`。游戏及 BepInEx DLL 不会复制进仓库。

## 使用提醒

- 修改 Flag、人物技能后，游戏正常保存时会写入存档。
- 使用前建议备份存档。
- 某些 Flag 是计数器或多阶段状态，不一定是简单的 `0/1`。
- 某些 Talent 是负面状态或互斥技能，不建议在不了解用途时批量修改。
- 战役直接获胜只在 `Mortal.Battle.GameLevelManager` 有效的 `Battle` 场景中开放。
