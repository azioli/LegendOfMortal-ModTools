# Lua 解析器离线回归测试

测试直接编译生产代码 `LuaParser.cs`、`LuaOptionAnalyzer.cs` 和 `ActionType.cs`。测试替身仅代替 Unity 资源加载和效果名称本地化，不需要启动游戏或引用游戏程序集，也不会执行 Lua。

先运行仓库根目录的 `setup-build-tools.ps1`，再执行：

```powershell
.\tests\run-lua-parser-tests.ps1
```

也可用 `-CompilerPath` 指定现有的 Roslyn C# 编译器。编译输出保存在已忽略的 `.tools/lua-parser-tests/`。

测试覆盖共享选项标记、分支隔离、嵌套判断、分支后的共同效果、提前结束、菜单边界、重复效果、注释与字符串、函数定义、剧本缓存切换和条件提示格式。

若已有自行导出的游戏 Lua 文件，可额外执行整批检查：

```powershell
.\tests\run-lua-parser-tests.ps1 -ScriptDirectory "D:\LocalLuaScripts"
```

整批检查会确认选项 ID 完整收录，及连续共享标记的解析结果一致。游戏脚本和资源不随仓库分发。
