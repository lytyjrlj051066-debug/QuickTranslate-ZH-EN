# 中英快译 1.1.0 第三方组件

以下条款分别适用于对应组件。分发 Windows 成品包时请保留组件随附的作者、版权、许可和通知文件。

| 组件 | 来源和说明 |
| --- | --- |
| 中英双向 OPUS-MT 1.9 | 取自 [Argos Translate 语言包](https://github.com/argosopentech/argospm-index)。原模型作者 Jörg Tiedemann 和 Santhosh Thottingal，2020，OPUS-MT — Building open translation services for the World。[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。使用语言包中的模型和分词器，未重新训练。详见 engine/en_zh/README.md 与 engine/zh_en/README.md |
| ECDICT | [skywind3000/ECDICT](https://github.com/skywind3000/ECDICT)，词条经筛选、合并并建立本地查询索引，MIT 许可见 engine/ECDICT-LICENSE.txt |
| Python 3.12.10 | [Python Windows 嵌入式发行版](https://www.python.org/downloads/release/python-31210/)，详见 engine/runtime/LICENSE.txt |
| CTranslate2 4.9.4 | [OpenNMT/CTranslate2](https://github.com/OpenNMT/CTranslate2)，MIT，详见 engine/notices/CTranslate2-LICENSE.txt。该 CPU 发行包不含可选的 NVIDIA cuDNN 动态库 |
| SentencePiece 0.2.3 | [google/sentencepiece](https://github.com/google/sentencepiece)，Apache 2.0，详见 engine/notices/SentencePiece-LICENSE.txt |
| NumPy 2.5.5、PyYAML 6.0.5 | 详见 engine/runtime/packages 中相应的 dist-info/licenses 目录与各组件内的许可文件 |
| Intel OpenMP 运行库 | Copyright Intel Corporation. 原样保留的 libiomp5md.dll 与 [Intel 官方再分发包 2025.3.0.640](https://www.nuget.org/packages/intelopenmp.redist.win/2025.3.0.640) 的 x64 运行库逐字节一致。许可和第三方通知随附在 engine/notices/openmp-license.txt 和 engine/notices/openmp-third-party-programs.txt |

Intel OpenMP 动态库适用随附的 Intel Simplified Software License（2022 年 10 月版）。请阅读其使用限制及免责声明。
