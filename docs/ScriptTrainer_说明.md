# ScriptTrainer 安装及来源

仓库现在附带 BepInEx/plugins/ScriptTrainer.dll，以补齐原多功能 Mod 的依赖。新电脑安装 BepInEx 6 Mono 后，复制仓库 BepInEx 目录即可同时获得此组件。

- 插件 GUID：ScriptTrainer.Jim97.Mortal
- 插件版本：1.1.2（本地修正版，版本号沿用原插件）
- 文件大小：18944 字节
- SHA-256：949DDF912FD7A5E09BC45A3ACA345B594B5ED24F77336705CF54A974645E5413
- 来源：用户提供并安装的“3dmmods_活侠传 多功能Mod”中的 ScriptTrainer.dll。

本仓库保存的是已在用户游戏中使用的修正版二进制，包含此前的商店开关兼容改动及普通对决按钮“直接獲勝”文字修正。未附带原作者源码或独立许可证，不将本文件声明为本项目原创或另行授予许可。

## 功能分工

- 四师兄售卖全部物品：ScriptTrainer 执行，FlagEditor 的 F7 窗口控制开关并重建商店。
- 普通对决直接获胜：ScriptTrainer 创建“直接獲勝”按钮；配置中的“开启快速战斗显示”控制是否生成。
- 大规模战役直接获胜：FlagEditor 独立实现。
- 原多功能 Mod 的好感增加倍率、回想解锁、原生测试面板、掷骰干预仍保留。

ScriptTrainer 默认开启回想解锁，默认关闭好感倍率。原生测试面板默认 F9，与 F1 修改器是不同功能。原插件的商店配置默认开启，但配套 FlagEditor 启动后会应用 F7 保存的商店开关（默认关闭）。

## 安装与迁移

只保留一份 GUID 为 ScriptTrainer.Jim97.Mortal 的插件。仓库使用 plugins 根目录，旧插件若也在此位置，覆盖即可；若旧插件位于子目录，先把旧副本移出 plugins 后再安装，以免重复加载。

原有配置位于 BepInEx/config/ScriptTrainer.Jim97.Mortal.cfg，仓库不会覆盖配置。新电脑需要沿用旧设置时单独复制该文件。请完全退出游戏后更新插件，再重新启动。

本 DLL 不通过 build.ps1 重建，编译脚本会保留这份预编译组件；其余自有模块仍按源码编译。
