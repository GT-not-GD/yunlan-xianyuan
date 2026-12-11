# 云岚仙缘 · 管线测试模组（MOD_yunlan）

第一个鬼谷八荒模组——目的：把 **「写代码 → 编译 → 拷进 Mods → 游戏内生效」** 整条链跑通。
验证通过后，再往里堆云岚仙缘的内容（NPC／奇遇／对话）。

## 你需要做的（3 步）

1. **把整个 `MOD_yunlan` 文件夹放到纯英文路径**，例如 `C:\yunlan\MOD_yunlan\`
   （中文路径可能让老版编译器读错文件）
2. **双击 `build.bat`**
   - 首次运行会问游戏目录：粘贴 `guigubahuang.exe` 所在的文件夹（之后会记住，存在 `game_path.txt`）
   - 脚本自动找编译器（VS2022/2019 的 Roslyn → 退回 Windows 自带 csc）
   - 自动从游戏目录抓全部 DLL 引用 → 编译 → 拷贝到 `Mods\`
3. **启动游戏验证三件事**：
   | 验证点 | 看哪里 |
|---|---|
| 模组被识别 | 模组列表里有「云岚仙缘-管线测试 v1.0.0.0」 |
| 游戏内生效 | 进游戏后**右下角弹提示**「云岚仙缘 · 管线测试已加载」 |
| 运行日志 | 控制台有 `[云岚仙缘]` 前缀输出 |

控制台打开方式：游戏快捷方式的目标后面加 ` --melonloader.showconsole`

## 文件说明

| 文件 | 作用 |
|---|---|
| `ModMain.cs` | 模组主类（官方入口 `Init/Destroy` ＋ 帧心跳 ＋ 提示） |
| `AssemblyInfo.cs` | 模组名/版本/作者（游戏模组列表显示用） |
| `build.bat` | 一键：定位游戏 → 找编译器 → 引用 → 编译 → 部署 |
| `build.rsp` | 编译参数清单（脚本自动生成，勿手改） |
| `game_path.txt` | 记住的游戏目录（脚本自动生成） |

## 常见问题

- **找不到编译器**：装 [VS 2022 Build Tools](https://visualstudio.microsoft.com/zh-hans/downloads/)（只勾“.NET 桌面生成工具”即可）；
  或走游戏内「模组编辑器 → 编写代码」创建工程，把 `ModMain.cs` 内容贴进去用 VS 编译。
- **找不到 `cpp2il_out\Assembly-CSharp.dll`**：先完整进一次游戏（MelonLoader 首次启动会自动生成），再双击 build.bat。
- **游戏加载失败/模组不出现**：模组命名空间必须与 DLL 名一致（`MOD_yunlan`），改名要两处一起改。
- **编译报 CS0012（类型定义在未引用的程序集）**：把报错里提到的 DLL 名加进 `build.bat` 的 `:addreq` 列表即可。

## 管线验证通过后的下一步

1. **云岚内容包**：柳如烟／玄清子／林越 NPC ＋ 奇遇 ＋ 对话（ModExcel JSON ＋ 入口 DLL）
2. **行踪玩法系统**：把 demo 的打探／行程用 Harmony 打进原版逻辑

> 官方资料都在游戏备份 zip 里：`Mod/modFQA/代码编写教程/`（教程 docx ＋ 模板工程 ＋ GGBH_API.chm 93MB API 手册）
