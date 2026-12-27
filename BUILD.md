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

## 验证候选包

v1.1.0 继续采用 v1.0 的模型与运行时。核对来源后使用原始干净的 engine 目录，并以当前源码的 translate.py 为准。默认设置为方向键、离线、只预览。个人配置和测试输出不能进入发行包。

在仓库根目录以本机 MSBuild 构建独立测试入口，传入已解包成品的 engine 目录和可写测试输出目录。示例路径仅作占位。

```bat
msbuild QuickTranslate.csproj /t:Rebuild /p:Platform=x64 /p:RunTests=true /p:OutputPath=bin\Tests\
bin\Tests\QuickTranslate.Tests.exe "解包位置\engine" "测试结果目录"
```

在线渠道使用内存模拟响应，OCR 使用生成的英文图。只创建隐藏窗体，无全局快捷键、实际输入或剪贴板修改。测试需 Windows 英语 OCR、同一用户下可用的 DPAPI 和可用离线引擎。测试成功后再用常规构建指令生成正式主程序。

另在许可的交互环境验证托盘、方向键、截图框选、富文本及聊天软件操作。不要用私人对话充当测试样本。发行前核对模型、许可、SDK、文件版本、哈希和恢复步骤。
