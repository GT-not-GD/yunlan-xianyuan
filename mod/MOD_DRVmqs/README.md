# MOD_DRVmqs · 云岚管线测试模组（免编辑器）

一条命令＝**编译 → 打包 → 部署**。不需要打开模组编辑器。

## 用法（三步）

1. **双击 `build.bat`**（首次会问游戏目录，粘贴 `guigubahuang.exe` 所在文件夹；窗口不会自己关）
2. 看到 `[DONE] mod package ready` 即成功
3. **开游戏** → 看两处验收信号：
   - 右下角浮动提示：`云岚仙缘 · 管线测试已加载 (...)`
   - 控制台日志：`[云岚仙缘] ... Init 完成`、`帧回调心跳 OK`

出错时把整个 `build_log.txt` 发给助手。

## 脚本做了什么

```
定位游戏目录 → 定位 csc → 收集引用（MelonLoader/游戏 DLL）
→ 编译本目录的 ModMain.cs + AssemblyInfo.cs → bin\Release\MOD_DRVmqs.dll
→ 打包进游戏：Tale of Immortal\ModExportData\Mod_DRVmqs\
     ModExportData.cache          ← 借用样例 Mod_BCtMGR 的加密身份证
     ModCode\dll\MOD_BCtMGR.dll   ← 单一 DLL；文件名与程序集名都对齐借用 cache
     ModCode\dll\ModMain.xml      ← 编译器文档（加载器不看，仅装饰）
```

运行后验收（不看游戏画面，看标记文件；探针会写到**两处**，有一处即可）：

| 文件 | 出现位置 | 含义 |
|---|---|---|
| `YunLan_TypeCreated.txt` | `MelonLoader\` 或 `Mod_DRVmqs\ModCode\dll\` | loader 实例化了哪个命名空间（内容＝它用的 key） |
| `YunLan_Init_Probe.txt` | 同上两处 | `Init()` 是否真的跑了 |
| `GGBH_MOD_LOAD_COMPLETE.txt` | `MelonLoader\` | 加载链源头（GGBH_MOD）是否活着（0 字节属正常） |
| `package_stamp.txt` | `Mod_DRVmqs\` | 本次 build 的时间戳（由 build.bat 写入，证明包是新的） |

两处探针都缺 → 打开游戏启动时的黑色 MelonLoader 控制台窗口截图（报错都在那里）。

## 为什么不需要编辑器（反汇编 GGBH_MOD.dll 的结论）

| 编辑器产物 | 是否必需 | 我们的对策 |
|---|---|---|
| `ModMain.xml` | **否**——它只是编译器 XML 文档；软甜废里是从样例抄的旧文件（名字都没改），照样运行 | 自己写（`template/`） |
| `ModExcel/*.json` 数据表 | **否**——软甜废零数据表纯 DLL 跑通 | 内容全进 DLL（软甜废路线） |
| `ModExportData.cache` | **是**——模组身份证，`1b8bg` 加密，目前无法伪造 | **借**样例 Mod_BCtMGR 的（`template/`），后续破解或一次性用编辑器生成自己的 |
| 代码/命名空间 | 编辑器不管代码 | 自己编译；loader 规则＝`asm.GetType(key + ".ModMain")` → 反射调 `Init()`/`Destroy()`，key 来自 cache |

同一 DLL 内提供 `MOD_DRVmqs.ModMain` 与 `MOD_BCtMGR.ModMain` 两个入口，
无论 loader 从哪拿到 key 都能命中；报错信息会直接写出它找的 key（`找不到Type"...ModMain"`），
下一轮把对应命名空间补上即可。

## 改代码

直接改本目录 `ModMain.cs`（这就是唯一源码，不再有工程侧副本），重新双击 `build.bat`。
命名空间/DLL 名规则见文件头注释。

## 备用通道

MelonLoader 控制台有隐藏命令（反汇编发现）：`LoadDll <路径> <命名空间>`、`InitModMain`、`DestroyModMain`——
自动加载失败时可手动点火。
