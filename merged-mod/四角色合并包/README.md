# 四角色合并包：菱幽、达令、温清璇、萧炎

本包是实验合并版，包含萧炎原版 DLL 及其全局图集加载逻辑。**已做静态校验，尚未在游戏中验证合并包。** 用户曾验证原版萧炎与温清璇同时启用时，温清璇标识可正常显示；这不等同于合并包已实机验证。

## 一次下载（Windows）

本仓库是私有仓库。需要先安装 [GitHub CLI](https://cli.github.com/)，在自己的电脑上用 `gh auth login` 登录有本仓库访问权限的 GitHub 账号。仅下载本目录中的 `download.ps1`（文件页面选择 **Download raw file**），在下载目录的 PowerShell 中运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\download.ps1
```

脚本只下载 13 个分卷，逐个校验后缓存在桌面的 `four-characters-download-parts` 文件夹；网络失败时会自动重试。若多次失败，重新运行脚本即可跳过已验证的分卷。全部完成后会拼接、校验 SHA-256，并将 `four-characters.zip` 放到桌面；确认 ZIP 后可删除缓存文件夹。脚本不会下载整个仓库或自动安装模组。已有同名 ZIP 时会停止，不会覆盖。登录凭据由 GitHub CLI 管理，不要发给任何人。

## 手动下载与安装

1. 将本目录的 `four-characters.zip.part01` 至 `four-characters.zip.part13` **全部下载到同一个文件夹**，并下载 `合并分卷.bat`。GitHub 文件页面请使用 Download raw file，不要另存网页。
2. 双击 `合并分卷.bat`。脚本将生成 `four-characters.zip` 并检查 SHA-256；已有同名 ZIP 时会停止以避免覆盖。
3. 校验通过后，将 ZIP 内的模组文件夹解压到游戏的 `ModExportData` 目录。启用本合并包，停用菱幽、达令、温清璇、萧炎的原版及之前的 Xzb3Fix 实验版；必要前置框架仍需保留。完整重启游戏。
4. 进入捏人界面检查温清璇服装的红色标识，同时检查四角色的资源表现。若异常，禁用本包、恢复原模组即可回退。

合并后的 ZIP 大小 **305481952 字节**，SHA-256：

```text
c92ea0d788336c69b54944f35807bf8dab87d088332b27dcb44d4d470be482b8
```

其他平台可按数字顺序二进制拼接所有分卷，并校验上述 SHA-256 后解压。构建和静态校验详情见仓库 `research/xiaoyan-merge.md`。
