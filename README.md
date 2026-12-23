# 中英快译

用方向键框选屏幕上的英文，或把输入框中的中文翻译成英文。默认使用本机 OCR、离线词典和双向翻译模型，无需 API 密钥。

**[下载 Windows x64 离线版](https://github.com/lytyjrlj051066-debug/QuickTranslate-ZH-EN/releases/download/v1.0/QuickTranslate-ZH-EN-v1.0-win-x64.zip)**　·　[版本说明和校验值](https://github.com/lytyjrlj051066-debug/QuickTranslate-ZH-EN/releases/tag/v1.0)

## 开始使用

完整解压到可写目录，保留 `中英快译.exe` 和同级的 `engine` 文件夹，再双击程序。建议使用 Windows 10 或 11 x64，需要 .NET Framework 4.8 和 Microsoft Visual C++ x64 运行库。截图查词还需要 Windows 英语 OCR。发布包已包含 Python、词典和 CPU 模型。

| 操作 | 使用方法 |
| --- | --- |
| 截图查英文 | 按住 ↓，在 0.25 秒内按 ←，再拖框选取英文。按 Esc 可取消 |
| 中文转英文 | 先选中输入框中的中文，按住 ↓，在 0.25 秒内按 →。程序不会代你发送 |
| 修改识别结果 | 在结果窗修正原文，按 Ctrl + Enter 重新翻译 |
| 暂停或更改快捷键 | 右击托盘的「译」暂停，双击进入设置。也可切换为 Ctrl + Alt + Q 和 Ctrl + Alt + Y |

没有选区时，程序会尝试读取当前输入框。长文或带格式的内容请先选中目标纯文本。想保留原文，可在设置中启用仅预览。部分游戏、受保护窗口和管理员程序不支持直接替换。

## 隐私与兼容性

- 方向键模式在本机检测快捷键，单按 ↓ 会有短暂等待。在游戏或绘图软件中可以暂停。
- 兼容替换可能临时使用剪贴板。处理敏感内容时请关闭该选项，并保持离线模式。
- 可选本机 Ollama、DeepL、Azure 和 LibreTranslate。网络服务会收到待译文字，可能产生费用。请使用自己的服务配置。
- 请勿分享运行后的 `engine/preferences.json`。分发包使用全新离线设置，不带个人凭据。

## 源码与构建

桌面端位于 `src/`，离线翻译和查词逻辑位于 `engine/translate.py`。完整运行环境随 Release 提供，GitHub 自动生成的源码压缩包不含模型和词典。

[构建说明](BUILD.md)　·　[第三方组件和许可](THIRD-PARTY-NOTICES.md)
