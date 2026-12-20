# 开发入口

当前源码版本 1.1.4。使用、构建和测试说明统一维护在 [根目录 README](../README.md)。

- src/App.cs：WinForms 入口、托盘、捕获、替换和剪贴板交付。
- src/Core.cs：配置、触发逻辑、文本保护、Ollama 请求及解析校验。
- src/TranslationLayout.cs：多行结构和换行清理。
- src/StartupRegistration.cs / WindowsStartupStore.cs：可测试的开机启动逻辑及当前用户注册表存储。
- src/TranslationMemory.cs / MemoryUi.cs：短句候选、确认、持久化及双退格纠错管理。
- src/Native.cs：Windows 输入钩子和剪贴板实现。
- tests/：基础回归，不操作真实桌面。
- regression/：定向回归；真实模型测试为显式可选模式。

个人配置、短句记忆、日志、模型、编译缓存及本地运行目录不纳入 Git。公开压缩包和校验值位于 [downloads](../downloads/)。
