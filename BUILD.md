# 构建中英快译

项目由 Windows 桌面程序和本地翻译引擎组成。源码仓库包含 C# 桌面端和 Python 翻译逻辑。运行时、词典和模型随发布包分发。只想使用软件时，直接解压对应版本的 Windows x64 发布包即可。

## 构建环境

- 64 位 Windows 10 或 11，.NET Framework 4.8 或更高的 4.x 版本。
- Visual Studio 或 Build Tools 的 MSBuild 和 C# 编译器。建议使用 .NET Framework 4.8 目标包。缺少目标包时，项目会尝试引用系统已有的 64 位 .NET Framework 程序集。
- Windows SDK。项目默认读取 `10.0.26100.0` 的 `Windows.winmd`，用于调用 Windows OCR 接口。

## 编译桌面程序

在 Visual Studio 开发者命令提示符中进入仓库根目录，执行以下命令。

```bat
msbuild QuickTranslate.csproj /t:Rebuild /p:Configuration=Release /p:Platform=x64
```

输出文件为 `bin\x64\Release\中英快译.exe`。项目不启动软件，不下载模型，也不自动复制个人配置。

如果 SDK 版本不同，在命令末尾加上 `/p:WindowsSdkVersion=实际版本号`。若 SDK 位于自定义目录，可直接指定元数据文件，例如 `"/p:WinMDPath=D:\Windows Kits\10\UnionMetadata\10.0.26100.0\Windows.winmd"`。

## 配套离线引擎

1. 从本仓库的 Releases 下载与源码版本一致的 Windows x64 成品包。GitHub 自动生成的 Source code 压缩包不含模型和运行库。
2. 把成品包中的整个 `engine` 文件夹复制到 `bin\x64\Release\`，使其与 `中英快译.exe` 同级。保留其中的词典、双向模型、运行时和第三方许可文件。不要使用他人已经运行过的目录或个人配置。
3. 如果修改了仓库内的 `engine\translate.py`，将它复制到 `bin\x64\Release\engine\translate.py`，替换成品包里的同名文件。使用相同版本的原始源码时可以跳过此步。

关键文件及用途如下。

| 相对程序目录的路径 | 用途 |
|---|---|
| `engine\runtime\python.exe` | 独立 Python 解释器，调用时不使用用户环境中的 Python 包 |
| `engine\runtime\packages\` | CTranslate2、SentencePiece 等依赖 |
| `engine\translate.py` | 本地翻译和查词进程 |
| `engine\en_zh\` 和 `engine\zh_en\` | 两个方向的分词器和翻译模型 |
| `engine\words.db` | 英汉离线词典 |

## 运行检查

将程序放在当前用户可以写入的目录。离线模型走 CPU 推理，需要 Windows x64 Visual C++ 运行库。截图识别还依赖系统英语 OCR 组件。只运行桌面程序时不需要构建工具或另装 Python。

打开 `中英快译.exe`，在设置中确认翻译渠道为「仅本机离线」。1.0 发布包预设方向键组合，按住 ↓，在 0.25 秒内按 ← 截图查英文，或按 → 将输入框中的中文转成英文。

如果没有 `engine\preferences.json`，桌面端会使用内置的 `Ctrl + Alt + Q` 和 `Ctrl + Alt + Y`。在设置中选择「方向键组合」并保存即可切换到发布包的快捷键。

用普通文本编辑器测试一段无敏感信息的文字，再框选一段清晰英文验证 OCR。输入框兼容性随应用而异。测试结束后从托盘退出程序。

设置保存在 `engine\preferences.json`。请勿将该文件、其临时副本、密钥、截图或个人输入内容提交到仓库。分发完整程序时，请保留发布包中的第三方声明和许可文件。
