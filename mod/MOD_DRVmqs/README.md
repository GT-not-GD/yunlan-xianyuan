# 云岚仙缘 · 管线测试模组（MOD_DRVmqs，绑定模组编辑器工程 ModProject_DRVmqs）

你已在游戏里用**模组编辑器 → 编写代码**创建了模组：
- 模组 ID：`DRVmqs`，命名空间：`MOD_DRVmqs`（来自 `ModData.cache` 的 `modNamespace`）
- 编辑器工程：`<安装目录>\Mod_GT\ModProject_DRVmqs\ModProject\`
- 本工具负责：把 VS 工程补进该目录 → 编译 → DLL 落到 `bin\Release\` → 交给游戏导出加载

## 目录关系

```
鬼谷八荒 v1.2.113.259\
├── Mod_GT\ModProject_DRVmqs\ModProject\        ← 编辑器工程（本工具写入）
│   ├── ModProject.cache / ModData.cache         （编辑器生成，勿动）
│   └── ModCode\ModMain\
│       ├── ModMain.cs / AssemblyInfo.cs         （首次运行本工具自动放好）
│       ├── ModMain.csproj / ModMain.sln         （可用 VS 打开，可选）
│       ├── dll\                                 （引用 DLL，自动从游戏拷入）
│       └── bin\Release\MOD_DRVmqs.dll           ← 编译产物（游戏从这里取）
└── Tale of Immortal\                            ← 游戏目录（guigubahuang.exe 在这）
    └── ModExportData\Mod_DRVmqs\                ← 首次「进入游戏调试」后由游戏创建
```

## 使用步骤

1. **双击 `build.bat`**（首次会问游戏目录，之后记住；**窗口不会再自己关闭**——失败原因也会留在 `build_log.txt`，出问题把整个文件发我即可）
   - 自动定位编辑器工程 → 补齐工程文件 → 编译 → `bin\Release\MOD_DRVmqs.dll`
   - 若 `ModExportData\Mod_DRVmqs` 已存在，会顺手把 DLL 拷进去
2. **回游戏 → 模组编辑器 → 「进入游戏调试」**（它负责把 Release 的 DLL 导出进游戏并加载）
3. 验证三件事：
   - 模组列表出现你的模组（name=test）
   - 进游戏右下角弹「云岚仙缘 · 管线测试已加载」
   - 控制台（`--melonloader.showconsole`）有 `[云岚仙缘]` 日志

## 改代码

**改工程侧的副本**：`Mod_GT\...\ModCode\ModMain\ModMain.cs`（build.bat 首次运行后不再覆盖它）。
改完重新双击 `build.bat` 即可。命名空间必须保持 `MOD_DRVmqs`，DLL 名必须保持 `MOD_DRVmqs.dll`。

## 常见问题

- **「进入游戏调试」报错**：把报错原话贴给助手（缺工程/缺 DLL/路径问题都能从原文定位）。
- **模组列表不出现**：确认 `ModExportData\Mod_DRVmqs\ModCode\dll\MOD_DRVmqs.dll` 存在；
  缓存 `ModExportData.cache` 必须由游戏自己生成（手搓无效，`excelEncrypt:true`）。
- **找不到编译器**：装 [VS 2022 Build Tools](https://visualstudio.microsoft.com/zh-hans/downloads/)（勾“.NET 桌面生成工具”）。
- **引用缺失（CS0012）**：把报错里的 DLL 名加进 `build.bat` 的 `:addreq`/`:addopt`。
- **中文路径**：v2 起无 chcp、无 rsp 中转，中文系统/中文路径原生支持。

## 下一步（管线通过后）

云岚内容包：`ModData.cache` 里已确认编辑器可直接配置
`npcAddWorld`(NPC) / `fortuitousEvent`(奇遇) / `dramaDialogue`(对话) / `taskBase`(任务) / `itemProps`(物品)——
配置为主、代码为辅，把柳如烟/玄清子/林越塞进八荒。
