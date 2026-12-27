# 中英快译 1.1.0 第三方组件

v1.1.0 升级包仅提供新版程序、翻译脚本及文档。下列第三方离线资源由已有 v1.0 引擎提供，不在本次升级包内。以下相对路径均指准备好的引擎。请保留各组件原有的作者、版权、许可和通知文件。

| 组件 | 来源和说明 |
| --- | --- |
| 中英双向 OPUS-MT 1.9 | 取自 [Argos Translate 语言包](https://github.com/argosopentech/argospm-index)。原模型作者 Jörg Tiedemann 和 Santhosh Thottingal，2020，OPUS-MT — Building open translation services for the World。[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。使用语言包中的模型和分词器，未重新训练。详见 engine/en_zh/README.md 与 engine/zh_en/README.md |
| ECDICT | [skywind3000/ECDICT](https://github.com/skywind3000/ECDICT)，词条经筛选、合并并建立本地查询索引，MIT 许可见 engine/ECDICT-LICENSE.txt |
| Python 3.12.10 | [Python Windows 嵌入式发行版](https://www.python.org/downloads/release/python-31210/)，详见 engine/runtime/LICENSE.txt |
| CTranslate2 4.9.4 | [OpenNMT/CTranslate2](https://github.com/OpenNMT/CTranslate2)，MIT，详见 engine/notices/CTranslate2-LICENSE.txt。旧版公开 CPU 包不含可选的 NVIDIA cuDNN 动态库 |
| SentencePiece 0.2.3 | [google/sentencepiece](https://github.com/google/sentencepiece)，Apache 2.0，详见 engine/notices/SentencePiece-LICENSE.txt |
| NumPy 2.5.5、PyYAML 6.0.5 | 详见 engine/runtime/packages 中相应的 dist-info/licenses 目录与各组件内的许可文件 |
| Intel OpenMP 运行库 | Copyright Intel Corporation. 旧构建记录注明 libiomp5md.dll 与 [Intel 官方再分发包 2025.3.0.640](https://www.nuget.org/packages/intelopenmp.redist.win/2025.3.0.640) 的 x64 运行库逐字节一致。此次核对该文件与上一发行版及对应包记录一致。许可和第三方通知随附在 engine/notices/openmp-license.txt 和 engine/notices/openmp-third-party-programs.txt |

Intel OpenMP 动态库适用随附的 Intel Simplified Software License（2022 年 10 月版）。请阅读其使用限制及免责声明。

## 旧引擎组件核对

下列信息用于定位组件。实际再分发前仍须核对对应来源和条款。这里的版本记录不能代替原许可。

- `engine/runtime` 中的 `libcrypto-3.dll`、`libssl-3.dll` 标明 OpenSSL 3.0.16，`sqlite3.dll` 标明 SQLite 3.49.1。`libffi-8.dll` 的文件名仅能确认 ABI 号。参见该目录的 `LICENSE.txt`，仍需核对嵌入版所用组件版本与对应通知。
- CPython 包中的 `vcruntime140*.dll` 和 NumPy、SentencePiece 所附 `msvcp140-*.dll`、`vcomp140-*.dll` 由其各自运行库提供。需分别核对各原包的微软组件再分发说明。
- `engine/runtime/packages/numpy-2.5.5.dist-info/licenses/` 中保留了 OpenBLAS、LAPACK、GCC 运行库等许可说明。`pyyaml-6.0.5.dist-info/licenses/` 中有 PyYAML 许可，扩展中所用 LibYAML 的具体版本及通知仍待复核。
- Windows 英语 OCR 由系统提供，没有在包中加入 OCR 模型或 SDK。
- 两个方向的模型、分词文件和词典沿用 v1.0。公开发行前仍需核对上游归档、派生权重和分词文件的条款、词表对应版本及加工记录，保留适用的来源、版权及许可说明。
