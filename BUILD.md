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

1. 参照 [README 的准备步骤](README.md#开始使用)，从受信任的 v1.0 离线引擎取出四个资源目录和两个文件，放入 `bin/x64/Release/engine/`。
2. 复制仓库内的 `engine/translate.py` 到上述目录。保留许可和通知。不要将设置、日志、凭证、用户目录或第三方资源提交到源码仓库。
3. 新版 ZIP 只提供升级所需的程序、脚本和文档，不能用它代替旧版的模型与运行库。

关键文件及用途如下。

| 相对程序目录的路径 | 用途 |
|---|---|
| `engine\runtime\python.exe` | 独立 Python 解释器，调用时不使用用户环境中的 Python 包 |
| `engine\runtime\packages\` | CTranslate2、SentencePiece 等依赖 |
| `engine\translate.py` | 本地翻译和查词进程 |
| `engine\en_zh\` 和 `engine\zh_en\` | 两个方向的分词器和翻译模型 |
| `engine\words.db` | 英汉离线词典 |

## 验证升级包

v1.1.0 继续采用 v1.0 的模型与运行时。核对来源后使用原始干净的 engine 目录，并以当前源码的 translate.py 为准。默认设置为方向键、离线、只预览。个人配置和测试输出不能进入发行包。

在仓库根目录以本机 MSBuild 构建独立测试入口，传入按上文合并后的 engine 目录和可写测试输出目录。示例路径仅作占位。

```bat
msbuild QuickTranslate.csproj /t:Rebuild /p:Platform=x64 /p:RunTests=true /p:OutputPath=bin\Tests\
bin\Tests\QuickTranslate.Tests.exe "解包位置\engine" "测试结果目录"
```

在线渠道使用内存模拟响应，OCR 使用生成的英文图。只创建隐藏窗体，无全局快捷键、实际输入或剪贴板修改。测试需 Windows 英语 OCR、同一用户下可用的 DPAPI 和可用离线引擎。测试成功后再用常规构建指令生成正式主程序。

另在许可的交互环境验证托盘、方向键、截图框选、富文本及聊天软件操作。不要用私人对话充当测试样本。发行前核对模型、许可、SDK、文件版本、哈希和恢复步骤。
