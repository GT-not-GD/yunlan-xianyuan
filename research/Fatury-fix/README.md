# Fatury 模组双修复（Latest-47 实测定罪）

针对 Latest-47 日志里 Fatury 的两类报错，根因均已定罪并修复：

## 报错 A：`pcw.Rework` 的 `InvalidOperationException`（×2）

```
System.InvalidOperationException: Operation is not valid due to the current state of the object.
  at Fatury.pcw.Rework (UnityEngine.GameObject template) [0x0020d]
  at Fatury.zwE.PortraitItem (...) [0x0005b]
  Game/Portrait/Woman/Body/101
```

### 根因（不是 dll 的错，是资源声明错位）

- `Rework` 里 `ImageConversion.LoadImage` 解码失败后会**故意抛
  `InvalidOperationException`**（`PortraitItem` 的 try/catch 会接住：
  销毁半成品模板、记日志——所以不闪退，只刷错误）。
- 解码失败的原因：`_child/sprite/asset.yml` 写着 `file: image.dat`，
  但同目录里**根本没有 `image.dat`，只有 `image.png`**——声明的文件
  不存在 → 拿到空/坏字节 → LoadImage 失败 → 抛。
- 全包扫描（93 处 `file:` 声明）共 **12 处**声明与实际文件不符：

| 位置 | 声明（错） | 实际文件（对） |
|---|---|---|
| `Game/Portrait/Woman/Body/101/_child/sprite` | `image.dat` | `image.png` |
| `Game/Portrait/Woman/Body/161/_child/sprite` | `image.dat` | `image.png` |
| `Effect/Battle/Unit/ql_*`（9 个神途小人特效） | `sprite.png` | `ql_shenti.png` |
| `UI/IntoGameDrama` | `image.png` | `kaijujuqing3.png` |

其余 81 处声明与实际一致（其中 8 个立绘正是「声明 image.png＋实际
image.png」的正常形态——101/161 改成同样形态即可）。

### 修复

`yml-fix/Fatury/...` 内 12 个修正后的 `asset.yml`（只改 `file:` 一行，
其余字节原样），安装脚本会镜像覆盖到 `ModAssets\Fatury\...`，
原文件备份为 `*.before-fix.bak`。

## 报错 B：`ResLoadAsyncPatch.Prefix` 的 `KeyNotFoundException`（×4）

```
System.Collections.Generic.KeyNotFoundException: The given key was not present in the dictionary.
  at Fatury.Reloaded.LazyDict`1[V].get_Item (...)
  at Fatury.ResLoadAsyncPatch.Prefix (...) [0x00024]
```

### 根因（dll 里的字典交叉错位）

`Prefix` 里先用 **`fw0.ContainsKey(path)`** 检查，却紧接着用
**`CwL[path]`** 取值——两个不同的字典：

- `fw0`：全部已知立绘/模板（LazyDict，会被 PrefetchRoot、
  ResLoadPatch、PlayVideo 等**只加 fw0 不加 CwL** 的路径撑大）；
- `CwL`：当前已建立映射的子集。

于是「fw0 有、CwL 没有」是常态 → 查得到、取不到 →
`Dictionary.get_Item` 抛 KeyNotFound → Harmony 记错误、前缀中止。

**同一个错位在 `ResLoadAsyncPatch.Prefix` 有 2 处、
`ResLoadPatch.Prefix` 有 2 处，共 4 处。**

### 修复（4 字节）

把 4 处检查的字典统一换成取值用的 `CwL`：

| 方法 | IL | 改动 |
|---|---|---|
| `ResLoadAsyncPatch.Prefix` | `IL_0016`、`IL_0093` | `ldsfld fw0` → `ldsfld CwL` |
| `ResLoadPatch.Prefix` | `IL_0023`、`IL_0254` | `ldsfld fw0` → `ldsfld CwL` |

字段 token `0x04000066` → `0x04000067`（每个位置恰好 1 字节，
全文件共 4 字节差异，大小/MVID/其余指令全部不动）。
检查与取值同字典后：CwL 有 → 走缓存；CwL 没有 → 走原有重新加载
分支（正是代码本意）。

## 交付物

- `Fatury-fix.zip`（推荐下载）：`Fatury.dll` + `yml-fix/` + `install.ps1`
  + `SHA256.txt` + 本 README。
- `Fatury.dll`：修复版，SHA-256
  `9a6556bfd1c2d4746c2f3e5d973c9e7ba49b0b2b832448de05470caa3ab6e9e0`
  （原版 `35947f542edb3a5d…`）。
- `install.ps1`：哈希校验 → 备份 → 替换 dll → 镜像覆盖 12 个 yml →
  复检。按文件名自动定位（纯 ASCII，PS5.1 安全）。

## 安装

1. 下载 `Fatury-fix.zip` 并解压。
2. 解压目录里打开终端执行：
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
   ```
3. 完全重启游戏。

## 备注

- 立绘整合的 34 个分卷（源包）未重打——文本层修复以本目录 overlay
  交付；后续重新打包时应把这 12 个 yml 一并修正。
- 本修复基于 Latest-47 实测日志定罪；修①（萧炎 OnOpenUI，PR #83）
  已合并且实测归零。
