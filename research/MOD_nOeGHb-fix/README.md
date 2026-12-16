# MOD_nOeGHb 传功弹窗 NRE 修复包

## 现象

装上功能整合包 v1.2.00 后，点「传功」弹出**数量选择框**时游戏日志报错（随后可能闪退）：

```
NullReferenceException
  at ModUITool.CreatePropSelectCountUI (...) 
  at MartialActionTransferExp.Proceed (...)
  at UIModMartialGrowth.TransferExp (...)
```

配置缺失类错误（DirectoryNotFound、SaveData/ShenTongUI NRE）已在上一轮修复，与本包无关；
本包只处理上面这一处 `CreatePropSelectCountUI` 空引用。

## 根因

`MOD_nOeGHb.dll`（修仙武学/传功模组）在组装游戏原生的「传功数量选择」对话框时，
按名字 `Find` / 按类型 `GetComponent` 取到的节点、文本、滑条等控件为 null，
直接链式调用产生 NRE。弹窗本身和「确认」回调在崩溃点之前已经注册成功，
所以只要把**节点装配段**做成空值可跳过，弹窗就能正常开、正常提交。

## 修复内容（对原 dll 的全部改动）

- 仅重写 `ModUITool.CreatePropSelectCountUI` 一个方法体（原 575 字节 → 790 字节），
  其余方法、元数据、资源一律未动（字节级 diff 已审计）。
- 22 处空值守卫：每个 `Find`/`GetComponent` 结果判空，null 则跳过该控件的装配；
  滑条/输入框/左右按钮监听块前加 `costText`、`goNum` 总守卫，任一为 null 即整体跳过，
  保证不会带着 null 挂事件。
- 新方法体没有原地空间，重定位到 `.reloc` 段尾部的空闲区
  （段属性改为可执行、清 DISCARDABLE、清 MoreSects，RawSize 扩到 0x400），
  `MethodDef.Rva` 指向新体；原 575 字节留在 `.text` 成为死字节。
- `maxstack` 5→13，开 `InitLocals`；本地签名、EH（本就没有）不变。
- 验证：自带 dncil 反汇编复验 + 全路径栈模拟——
  所有分支汇合点深度一致、无负深度、最终栈深与原体一致（0）。

## 安装

1. 解压 `MOD_nOeGHb-fix.zip` 到任意目录。
2. 在解压目录打开 PowerShell 执行：

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
   ```

   默认游戏目录 `C:\All\Games\Tale-of-Immortal_v1.2.113.259\TaleofImmortal`，
   不在该路径就加参数：`-GameDir "你的\TaleofImmortal 目录"`。
3. 脚本会在游戏目录下**递归查找所有** `MOD_nOeGHb.dll`：
   - 哈希＝原版（`b4ed9399…`）→ 备份为 `*.before-nre-fix.bak` 后替换为补丁版；
   - 哈希＝补丁版（`8d997eb8…`）→ 跳过（已装）；
   - 其他未知版本 → 警告并跳过，不动你的文件。
4. **完全重启游戏**，进游戏点「传功」→ 数量选择框 → 改数量 → 确认。

## 验收标准

- `Latest*.log` 中不再出现 `CreatePropSelectCountUI` 的 NullReferenceException；
- 数量选择框能打开、能改数量、确认能提交（框内标题/描述/消耗文案若个别控件缺失
  会显示为空，属守卫跳过的正常表现，不会再 NRE）。

## 回滚

把 `MOD_nOeGHb.dll.before-nre-fix.bak` 改名回 `MOD_nOeGHb.dll` 覆盖即可
（脚本同目录没有备份时，重新解压功能包也能还原原版 dll）。

## 文件与哈希

见 `SHA256.txt`。补丁构建脚本在仓库 `research/patch_transferexp.py`（含栈模拟验证）。
