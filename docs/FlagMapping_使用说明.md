# 活侠传 Flag Mapping

## 已生成文件

- `flag_mapping_static.csv`：从导出的剧情文本汇总出的静态索引。
- `FlagMappingDumper.dll`：运行时只读导出器，不会修改任何 flag。

静态索引包含：

- flag ID
- 官方简体中文名（存在时）
- `SetFlag` / `AddFlag` 操作类型
- 剧情脚本中出现过的整数值
- 引用次数、首次位置及相关文件

## 补齐中文开发备注

导出器已安装到当前游戏的：

`D:\Games\Steam\steamapps\common\LegendOfMortal\BepInEx\plugins\FlagMappingDumper.dll`

操作步骤：

1. 如果游戏正在运行，完全退出后重新启动。
2. 载入任意存档，进入正常游戏画面。
3. 按一次 `F8`。
4. 等待一两秒，然后检查：

   `D:\Games\Steam\steamapps\common\LegendOfMortal\BepInEx\plugins\flag_mapping_runtime.csv`

5. 将 `flag_mapping_runtime.csv` 发回给 Codex，用它与静态索引合并。

插件也会在启动约十秒后自动尝试导出一次；若当时数据尚未就绪，载入存档后按 `F8` 即可。

运行时文件包含：

- flag ID
- 游戏内 `FlagData.DevNote` 开发备注
- 默认值
- 当前存档值
- 所属 flag 集合编号

## 卸载

mapping 导出成功后，可以删除：

`D:\Games\Steam\steamapps\common\LegendOfMortal\BepInEx\plugins\FlagMappingDumper.dll`

导出器仅读取 flag 数据并写出 CSV，不会调用 `SetFlag`、`AddFlag`，也不会改变存档。
