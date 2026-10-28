# DiceMaster 使用说明

当前版本：`1.3.3`

本模块以当前实际安装的 `骰子大师 v3 修正版（显示选项结果）` 为功能基线，保留原来的独立窗口、配置名称和控骰输入框，并新增剧情屏幕即时显示条件。

## 打开窗口

- 默认按 `Tab` 打开或关闭。
- v3 的行为是启动游戏时窗口处于打开状态。
- 可在 `BepInEx/config/DiceMaster.cfg` 修改 `LogMenuToggleKey`。

窗口保留四个分页：

- `OPTIONS`：显示当前剧本中各选项产生的结果。
- `SWITCH`：显示剧情判定点、判定条件和当前值；绿色表示满足，红色表示不满足。
- `EVENTS`：显示随机养成事件的概率、条件和结果，并可指定下一次事件。
- `MISSIONS`：显示当前时间点各设施可能触发的剧情，并可无视条件指定下一次剧情事件。

## 选项效果预览

v1.3.3 按 Lua 分支层级解析效果，修复多个选项共用同一段剧情时，只有最后一个选项显示效果的问题。嵌套的 `if / elseif / else / end` 会分别处理，内层判断结束后的效果也会继续收录，不会混入相邻选项的效果。

选项文字后的提示和 `OPTIONS` 分页使用同一份结果：

- 无额外判断即可发生的效果优先显示。
- 需要其他判断才可能发生的效果放在 `条件：` 后，不代表这些效果会全部发生。
- 分支汇合后的共同效果会归入所有能走到该处的选项；提前结束的路径不会被算作必定发生。
- 预览在下一次菜单选择或场景、剧本切换处结束，不把后续选择的结果提前算给当前选项。

同一选项 ID 被不同剧本重用时，会使用最近载入该 ID 的剧本结果；同名剧本内容变更也会刷新解析缓存。没有选项标记的辅助 Lua 不会清除已有的选项提示。

`EVENTS` 分页中的“一定触发 / 某些条件下”也使用同一套分支分析，修复内层判断结束后把外层条件效果误标为必定发生的问题。

这是对当前剧本的静态预览，不执行游戏逻辑。动态计算或另一个剧本中的后续效果仍可能无法完整显示。原有选项文字后 30 字的简短提示上限保留，完整结果可在 `OPTIONS` 分页查看。

## 控制骰子

- Roll 点界面右下角会出现输入框。
- 输入 `0` 表示不控制骰点。
- 原 Mod 建议输入 `1` 到 `99`。
- “逆天”按钮可重新掷骰。

如果多功能 Mod 中其他插件也修改骰子，可在配置中设置：

```ini
EnableDiceController = false
```

修改这个配置后需要重启游戏，因为骰子补丁在插件启动时决定是否加载。

## 条件与检查点显示

v1.3.2 适配游戏 v1.0.6001.0 的新回想界面：剧情分支、剧情检查点和任务检查结果改由 `StoryLogData.AddText(..., false)` 写入，剧情场景与养成场景的新回想面板均可显示。原先写入 Fungus `NarrativeLog` 的内容在新版游戏中不再显示。

可以在 `Tab` 窗口顶部即时开关“剧情回想记录分支与任务检查”。关闭后，之后的检查不再写入回想；已经显示的记录不会被该开关删除。对应配置为：

```ini
DisplayConditionInHistory = true
```

这些 MOD 提示保留原有富文本颜色和字号，只在本次运行的回想中显示，不写入存档，读档后会清除。新回想最多保留 300 笔记录，超过时由游戏移除最旧的内容。该开关与下方三个屏幕叠加层开关独立。

本版本提供三个独立的屏幕显示开关：

```ini
DisplayConditionOnScreen = true
DisplayStoryCheckpointOnScreen = false
DisplayMissionCheckOnScreen = false
```

`DisplayConditionOnScreen` 只显示剧情分支条件，包括好感、性情、技能、Flag、心上人及其他由游戏条件系统提供的判断。`DisplayStoryCheckpointOnScreen` 控制普通剧情检查点，`DisplayMissionCheckOnScreen` 控制任务检查，后两项默认关闭。三个设置都可以在 `Tab` 窗口顶部动态切换，不需要重启游戏。

屏幕提示不再调用游戏原版 `FloatingText` 队列，而是使用只读叠加层。最多同时纵向显示三组条件；更多条件会按出现顺序进入 FIFO 队列，当前提示消失后自动补上，因此连续检查不会互相覆盖。完全相同的重复内容会合并并刷新显示时间，避免刷屏。极端情况下待显示队列最多保留 24 组。

叠加层不创建交互控件、不占用键盘焦点，并按真实时间自动消失，因此不需要按住 Ctrl 加速。每组显示时长可通过以下配置调整，实际会限制在 1–15 秒：

```ini
ConditionOverlayDurationSeconds = 4.0
```

这与 `FlagEditor` 的“检查点更新显示”不同：

- DiceMaster 显示的是剧情正在检查哪些条件，以及当前是否满足。
- FlagEditor 显示的是 `SetFlag` / `AddFlag` 后 Flag 变成了什么值。

## 设施与事件

- 鼠标停在门派设施上时，会提示该设施是否存在当前可触发事件。
- `EVENTS` 中的“设置事件”会提高目标养成事件下一次被选中的概率。
- `MISSIONS` 中的“设置事件”会把目标任务加入活动任务并让下一次检查通过。

这些功能会改变事件触发流程，使用前建议备份存档。

## 配置项

配置文件：`BepInEx/config/DiceMaster.cfg`

- `EnableDiceController`：启用控骰与重新掷骰。
- `EnableOptionInfo`：启用选项、分支、事件和任务解析。
- `DisplayConditionOnScreen`：用非阻塞叠加层显示剧情分支条件。
- `DisplayStoryCheckpointOnScreen`：是否显示普通剧情检查点，默认关闭。
- `DisplayMissionCheckOnScreen`：是否同时显示任务检查，默认关闭。
- `ConditionOverlayDurationSeconds`：屏幕条件提示的真实时间秒数，默认 4 秒。
- `DisplayConditionInHistory`：将分支、剧情检查点与任务检查写入新版回想，不写入存档，可在 `Tab` 窗口即时切换。
- `LogMenuToggleKey`：DiceMaster 窗口按键，默认 `Tab`。
- `SpeedUpKey`：保留原 v3 配置项以兼容旧配置。

## 安装提醒

同一时间只能保留一个 `DiceMaster` 插件 DLL。安装本版本时应使用：

```text
BepInEx/plugins/DiceMaster/DiceMaster_Fix.dll
```

不要同时保留其他名字的旧版 `DiceMaster.dll`，否则相同 Harmony 补丁可能执行两次。

功能说明基线参考：[骰子大师 v3 修正版说明](https://forum.gamer.com.tw/Co.php?bsn=73317&sn=5806)。
