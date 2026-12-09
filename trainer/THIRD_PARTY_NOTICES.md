# 来源与许可

菜单生命周期基于 [e8xl/HowToFish-Trainer](https://github.com/e8xl/HowToFish-Trainer)（MIT）。远程 Mono 调用（TLS attach、PE 导出解析、x64 stub、返回值结果槽）参考 [Xocks/how-to-fish-trainer](https://github.com/Xocks/how-to-fish-trainer) 与 [fredwangwang/how-to-fish-trainer](https://github.com/fredwangwang/how-to-fish-trainer)（MIT）。完整许可文本保留在 `licenses/`。

Harmony 使用 `Lib.Harmony` 2.4.2（HarmonyX，MIT，Copyright (c) 2017 Andreas Pardeike）；许可见 `licenses/HarmonyX-MIT.txt`。NuGet 默认引用包内 `lib/net48/0Harmony.dll`；也可用 `-HarmonyDir` 指向使用者自备的 `0Harmony.dll`。

游戏、Unity 程序集、FishNet/网络库和用户配置不随模板分发；只在构建时从使用者本机读取。模板不携带反编译源码、游戏 DLL 或存档。
